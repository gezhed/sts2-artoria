using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Artoria.Anim;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Powers;

/// <summary>一组反击请求：敌方一次攻击（AttackCommand.Results 的一个命中段）最多产生一组基础请求 + 一组寸步不让额外请求。</summary>
public sealed class CounterRequest
{
    /// <summary>触发这次请求的敌人（AttackCommand 的 Attacker）。</summary>
    public Creature Attacker = null!;

    /// <summary>整次 AttackCommand 对阿尔托莉雅本人的每一段都被格挡（WasFullyBlocked）→ 迎击的完全格挡加伤。</summary>
    public bool FullyBlocked;

    /// <summary>整次 AttackCommand 对阿尔托莉雅本人没有造成任何实际生命伤害（且至少有一段命中）→ 寸步不让判定。</summary>
    public bool NoLifeDamage;

    /// <summary>寸步不让 ++ 的额外伤害（仅 FromUnmoving 请求非 0）。</summary>
    public int ExtraDamage;

    /// <summary>是否由寸步不让额外产生。</summary>
    public bool FromUnmoving;

    /// <summary>本敌方回合第几组请求（入队序号）。</summary>
    public int Sequence;
}

/// <summary>
/// 统一的反击阶段管理器（2027-01-01 重做）。
///
/// 概念严格区分：
///  · 反击请求次数（组）：敌方每次攻击（AttackCommand.Results 的每个命中段，多段攻击逐段计算）依据该段结果产生的反击事件；
///    每名敌人每回合最多 3 组（CounterPower.TryReserve 计数），打出「决斗宣告」后本回合临时为 3 × 打出时场上存活的敌人数。
///    王之守护 / 狮心反击对同一命中段合并为一组；寸步不让的额外反击（按整次 AttackCommand 判定）单独成一组。
///  · 独立攻击次数（击）：一组请求按当前风王结界反击模式造成 1 / 3 / 4 次独立伤害（InvisibleAirPower.CounterHits），
///    每一击都单独走 CreatureCmd.Damage，各自吃力量（含本组前面各击触发的临时力量）/易伤等修正。
///  · 动画次数（剑）：每击对应一段剑击动画与一个命中时点（attack_b → spell02 → spell → fsm_attack_ex），由 ArtoriaAnim 串行播放、等待命中。
///
/// 阶段流程（在 Hook.AfterSideTurnEnd(side == Enemy) 内完成，位于敌方所有行动之后、SwitchSides 进入玩家回合之前）：
///  1. 敌人完成全部行动（每个 AttackCommand 结束时由 CollectFromAttackAsync 按命中段收集请求并占用组数上限）；
///  2. RunIfNeededAsync 取走队列，按入队顺序依次处理所有请求；
///  3. 每组播放对应剑击动画（ArtoriaAnim.PerformCounterAsync）；
///  4. 每次剑击命中时结算该击的独立伤害，随后触发魔力放出（每击一次）——反击不是 AttackCommand，不会产生新请求；
///  5. 所有请求完成后，结算反击架势 ++ 的全体追加伤害（fsm_attack_ex 命中时点结算）；
///  6. 统一清理：反击架势、剩余寸步不让、集火阶段 -1、魔力放出光环、临时力量（扣回力量）；
///  7. 返回后游戏原流程继续：CheckWinCondition → SwitchSides → 正常玩家回合开始。
///  整个阶段不抽牌、不恢复能量、不触发任何玩家回合开始效果（这些仍只由游戏正常 StartTurn 执行）。
/// </summary>
public static class CounterPhase
{
    public sealed class PhaseState
    {
        public readonly List<CounterRequest> Queue = new List<CounterRequest>();

        public bool Running;
        public bool CompletedThisEnemyTurn;
        public AttackCommand? LastCollectedCommand;
        public int EnemyTurnSerial;
        public int RequestsCollected;
        public int RequestsResolved;
        public int HitsDealt;
        public int GroupsStoppedEarly;
        public string LastNote = "-";

        /// <summary>正在进行的这次反击阶段里，实际受到未被格挡反击生命伤害的目标。</summary>
        public HashSet<Creature> CurrentCounterTargets = new HashSet<Creature>(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// 上一反击阶段的实际受击目标（只含 ResolveRequestAsync 的独立反击伤害；不含反击架势 ++ 的终结伤害；
        /// 只含真正被扣了生命的目标；每次反击阶段结束时整体替换；新战斗为空）。
        /// </summary>
        public HashSet<Creature> LastCounterTargets = new HashSet<Creature>(ReferenceEqualityComparer.Instance);

        /// <summary>正在运行的反击阶段的完成信号；并发调用 RunIfNeededAsync 的其它 Power 等待它，而不是提前返回。</summary>
        public TaskCompletionSource<bool>? PhaseCompletion;
    }

    private static readonly ConditionalWeakTable<Creature, PhaseState> States = new();

    private static PhaseState Of(Creature owner) => States.GetValue(owner, _ => new PhaseState());

    public static PhaseState StateOf(Creature owner) => Of(owner);

    /// <summary>仅供 DebugOnly 测试命令：只清除「本回合阶段已完成」标记，便于在同一玩家回合内多次模拟收集→阶段（不动队列与收集去重记录）。</summary>
    public static void DebugResetForTest(Creature? owner)
    {
        if (owner == null)
        {
            return;
        }
        PhaseState st = Of(owner);
        st.CompletedThisEnemyTurn = false;
    }

    private static void Trace(Creature owner, string message)
    {
        if (!ArtoriaAnim.TraceEnabled)
        {
            return;
        }
        try
        {
            ModEntry.Logger.Info("[ArtoriaPhase][+ms=" + Time.GetTicksMsec() + "] " + message);
        }
        catch
        {
            // 日志失败不影响战斗。
        }
    }

    private static string Name(Creature? creature)
    {
        if (creature == null)
        {
            return "-";
        }
        try
        {
            return creature.Monster?.Id.Entry ?? (creature.IsPlayer ? "PLAYER" : "?");
        }
        catch
        {
            return "?";
        }
    }

    // ---- 敌方回合开始：新一轮 ----

    public static void NotifyEnemyTurnStarted(Creature? owner)
    {
        if (owner == null)
        {
            return;
        }
        PhaseState st = Of(owner);
        st.CompletedThisEnemyTurn = false;
        st.LastCollectedCommand = null;
        st.Queue.Clear();
        st.EnemyTurnSerial++;
        Trace(owner, $"ENEMY-TURN-START serial={st.EnemyTurnSerial}");
    }

    // ---- 1) 请求收集：每次敌方 AttackCommand 结束后（AfterAttack 只触发一次） ----

    /// <summary>
    /// 依据整次 AttackCommand 的完整结果收集反击请求（同一 command 幂等，只收集一次）。
    /// 敌方 "1 次攻击" = AttackCommand.Results 的一个命中段（多段攻击逐段计算）：
    ///  · 该段命中阿尔托莉雅本人 → 狮心反击（若已启用）产生一组基础请求，保存该段的完全格挡状态；
    ///  · 该段命中盟友（powered）且王之守护生效 → 与迎击合并为同一组基础请求（同一命中段不重复记录）；
    ///  · 寸步不让：仍按整次攻击判定——阿尔托莉雅至少有一段命中且全部命中段无任何实际生命伤害 → 消耗 1 层并额外产生一组请求（extraDamage = BonusDamage）；
    ///  · 每组请求入队前都经 CounterPower.TryReserve 按敌人计数（每名敌人每回合上限：基础 3 组，
    ///    「决斗宣告」后本回合临时为 3 × 打出时场上存活的敌人数；满则不入队）。
    /// </summary>
    public static async Task CollectFromAttackAsync(PlayerChoiceContext? choiceContext, Creature? owner, AttackCommand? command)
    {
        if (command == null || owner == null)
        {
            return;
        }
        try
        {
            ICombatState? cs = owner.CombatState;
            Creature? attacker = command.Attacker;
            if (cs == null || attacker == null || !attacker.IsMonster || attacker.CombatState != cs || attacker.Side == owner.Side)
            {
                return; // 只收集敌方怪物的攻击；玩家自己打出的 AttackCommand 不产生反击请求
            }
            PhaseState st = Of(owner);
            if (ReferenceEquals(st.LastCollectedCommand, command))
            {
                return; // 同一 AttackCommand 只收集一次（CounterPower / UnmovingPower 的 AfterAttack 都可能调用本方法）
            }
            st.LastCollectedCommand = command;

            CounterPower? counter = owner.Powers.OfType<CounterPower>().FirstOrDefault();
            KingsGuardPower? guard = owner.Powers.OfType<KingsGuardPower>().FirstOrDefault();

            // 整次 AttackCommand 的汇总（寸步不让仍按整次攻击判定：多段之中只要有一段破防就不触发）。
            bool anyHitOwner = false;
            int ownerUnblockedTotal = 0;
            int hitIndex = 0;
            foreach (List<DamageResult> hitList in command.Results)
            {
                if (hitList == null)
                {
                    continue;
                }
                hitIndex++;
                bool hitOwner = false;
                bool ownerAllFullyBlocked = true;
                int ownerUnblocked = 0;
                bool allyHit = false;
                bool anyResult = false;
                foreach (DamageResult r in hitList)
                {
                    if (r == null || r.Receiver == null)
                    {
                        continue;
                    }
                    anyResult = true;
                    if (r.Receiver == owner)
                    {
                        hitOwner = true;
                        ownerUnblocked += r.UnblockedDamage;
                        if (!r.WasFullyBlocked)
                        {
                            ownerAllFullyBlocked = false;
                        }
                    }
                    else if (guard != null && guard.Amount > 0 && r.Receiver.Side == owner.Side)
                    {
                        if (r.Props.IsPoweredAttack())
                        {
                            allyHit = true;
                        }
                    }
                }
                if (!anyResult)
                {
                    continue;
                }
                if (hitOwner)
                {
                    anyHitOwner = true;
                    ownerUnblockedTotal += ownerUnblocked;
                }

                bool selfTrigger = hitOwner && counter != null && counter.SelfRetaliateEnabled;
                bool guardTrigger = allyHit && guard != null && guard.Amount > 0;
                bool fullyBlocked = hitOwner && ownerAllFullyBlocked;
                bool noLifeDamage = hitOwner && ownerUnblocked == 0;

                if ((selfTrigger || guardTrigger) && counter != null)
                {
                    if (counter.TryReserve(attacker))
                    {
                        var req = new CounterRequest
                        {
                            Attacker = attacker,
                            FullyBlocked = fullyBlocked,
                            NoLifeDamage = noLifeDamage,
                            Sequence = ++st.RequestsCollected
                        };
                        st.Queue.Add(req);
                        Trace(owner, $"COLLECT-BASE seq={req.Sequence} hit={hitIndex} attacker={Name(attacker)} self={selfTrigger} guard={guardTrigger} hitOwner={hitOwner} allFullyBlocked={fullyBlocked} ownerUnblocked={ownerUnblocked} allyHit={allyHit} queue={st.Queue.Count} used={counter.UsedCountText()} limit={counter.CurrentMaxPerEnemyPerTurn}");
                    }
                    else
                    {
                        Trace(owner, $"COLLECT-REJECT hit={hitIndex} attacker={Name(attacker)} reason=max-used={counter.UsedCountText()} limit={counter.CurrentMaxPerEnemyPerTurn}");
                    }
                }
            }

            // 寸步不让：整次攻击对阿尔托莉雅至少有一段且没有造成任何实际生命伤害才算完全格挡；触发后消耗一层（满 3 组上限也消耗）。
            UnmovingPower? unmoving = owner.Powers.OfType<UnmovingPower>().FirstOrDefault();
            if (unmoving != null && unmoving.Amount > 0 && anyHitOwner && ownerUnblockedTotal == 0)
            {
                int bonus = unmoving.BonusDamage;
                if (unmoving.Amount <= 1)
                {
                    await PowerCmd.Remove(unmoving);
                }
                else
                {
                    await PowerCmd.Decrement(unmoving);
                }
                counter = owner.Powers.OfType<CounterPower>().FirstOrDefault();
                if (counter == null)
                {
                    await PowerCmd.Apply<CounterPower>(choiceContext ?? new ThrowingPlayerChoiceContext(), owner, 2m, owner, null);
                    counter = owner.Powers.OfType<CounterPower>().FirstOrDefault();
                }
                if (counter != null)
                {
                    if (counter.TryReserve(attacker))
                    {
                        var extra = new CounterRequest
                        {
                            Attacker = attacker,
                            FullyBlocked = false,
                            NoLifeDamage = true,
                            ExtraDamage = bonus,
                            FromUnmoving = true,
                            Sequence = ++st.RequestsCollected
                        };
                        st.Queue.Add(extra);
                        Trace(owner, $"COLLECT-UNMOVING seq={extra.Sequence} attacker={Name(attacker)} bonus={bonus} queue={st.Queue.Count} used={counter.UsedCountText()} limit={counter.CurrentMaxPerEnemyPerTurn}");
                    }
                    else
                    {
                        Trace(owner, $"COLLECT-UNMOVING-REJECT attacker={Name(attacker)} reason=max-used={counter.UsedCountText()} limit={counter.CurrentMaxPerEnemyPerTurn}");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Trace(owner, "COLLECT-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    // ---- 2) 反击阶段入口：在 Hook.AfterSideTurnEnd(side == Enemy) 中被任一相关 Power 调用（幂等） ----

    public static async Task RunIfNeededAsync(PlayerChoiceContext? choiceContext, Creature? owner)
    {
        if (owner == null)
        {
            return;
        }
        PhaseState st = Of(owner);
        if (st.Running)
        {
            // 统一反击阶段正在由另一个 Power 的 AfterSideTurnEnd 运行：等它彻底结束后再返回，
            // 这样「永恒的卡美洛」等依赖阶段结束状态的 Power 看到的必然是最终格挡值。
            TaskCompletionSource<bool>? running = st.PhaseCompletion;
            if (running != null)
            {
                try
                {
                    await running.Task;
                }
                catch
                {
                    // 阶段内部的异常已在阶段自身捕获，这里只需继续。
                }
            }
            return;
        }
        if (st.CompletedThisEnemyTurn)
        {
            return;
        }
        st.Running = true;
        st.PhaseCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        HashSet<Creature> currentTargets = new HashSet<Creature>(ReferenceEqualityComparer.Instance);
        st.CurrentCounterTargets = currentTargets;
        PlayerChoiceContext ctx = choiceContext ?? new ThrowingPlayerChoiceContext();
        try
        {
            int energyBefore = owner.Player?.PlayerCombatState?.Energy ?? -1;
            int handBefore = owner.Player != null ? PileType.Hand.GetPile(owner.Player).Cards.Count : -1;
            int turnBefore = owner.Player?.PlayerCombatState?.TurnNumber ?? -1;
            Trace(owner, $"PHASE-START turn={turnBefore} energy={energyBefore} hand={handBefore} queue={st.Queue.Count} powers=[{DescribePowers(owner)}]");

            ICombatState? cs = owner.CombatState;
            List<CounterRequest> pending = st.Queue.ToList();
            st.Queue.Clear();

            if (cs != null && owner.IsAlive)
            {
                foreach (CounterRequest req in pending)
                {
                    if (!owner.IsAlive || !CombatManager.Instance.IsInProgress)
                    {
                        break;
                    }
                    st.RequestsResolved++;
                    try
                    {
                        await ResolveRequestAsync(ctx, owner, req);
                    }
                    catch (Exception ex)
                    {
                        st.LastNote = "request-error:" + ex.GetType().Name;
                        Trace(owner, $"REQUEST-ERROR seq={req.Sequence} {ex.GetType().Name}: {ex.Message}");
                    }
                }
                // 5) 所有反击请求完成后，才结算反击架势 ++ 的全体追加伤害（与 fsm_attack_ex 命中同步）。
                if (owner.IsAlive && CombatManager.Instance.IsInProgress)
                {
                    try
                    {
                        await ResolveStanceFinishAsync(ctx, owner);
                    }
                    catch (Exception ex)
                    {
                        st.LastNote = "finish-error:" + ex.GetType().Name;
                        Trace(owner, $"FINISH-ERROR {ex.GetType().Name}: {ex.Message}");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            st.LastNote = "phase-error:" + ex.GetType().Name;
            Trace(owner, $"PHASE-ERROR {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            // 6) 无论成功/异常，都必须清理本回合结束的状态，保证不会卡在反击阶段。
            try
            {
                await CleanupAsync(ctx, owner);
            }
            catch (Exception ex)
            {
                Trace(owner, $"CLEANUP-ERROR {ex.GetType().Name}: {ex.Message}");
            }
            // 阶段结束：本次阶段的实际受击目标整体替换旧记录（本次没有有效反击 → 替换为空集）；
            // 乘势而起未用完的触发额度在本阶段结束时清除，不延续到下一轮。
            try
            {
                st.LastCounterTargets = currentTargets;
                st.CurrentCounterTargets = new HashSet<Creature>(ReferenceEqualityComparer.Instance);
                CounterAftermathState.ClearQuota(owner);
            }
            catch (Exception ex)
            {
                Trace(owner, $"PHASE-FINISH-ERROR {ex.GetType().Name}: {ex.Message}");
            }
            st.CompletedThisEnemyTurn = true;
            st.Running = false;
            int energyAfter = owner.Player?.PlayerCombatState?.Energy ?? -1;
            int handAfter = owner.Player != null ? PileType.Hand.GetPile(owner.Player).Cards.Count : -1;
            int turnAfter = owner.Player?.PlayerCombatState?.TurnNumber ?? -1;
            Trace(owner, $"PHASE-END turn={turnAfter} energy={energyAfter} hand={handAfter} collected={st.RequestsCollected} resolved={st.RequestsResolved} hits={st.HitsDealt} stoppedEarly={st.GroupsStoppedEarly} note={st.LastNote} powers=[{DescribePowers(owner)}]");
            TaskCompletionSource<bool>? completion = st.PhaseCompletion;
            st.PhaseCompletion = null;
            completion?.TrySetResult(true);
        }
    }

    private static string DescribePowers(Creature owner)
    {
        try
        {
            return string.Join(",", owner.Powers.Select(p =>
            {
                string extra = p switch
                {
                    CounterPower cp => $"{{amt={cp.Amount},self={cp.SelfRetaliateEnabled},fbb={cp.FullBlockBonus},used={cp.UsedCountText()},limit={cp.CurrentMaxPerEnemyPerTurn},focus={(cp.FocusTarget == null ? "-" : Name(cp.FocusTarget))},stages={cp.FocusStagesRemaining},focusBonus={cp.FocusDamageBonus}}}",
                    CounterStancePower sp => $"{{retaliates={sp.RetaliateCount},finish={sp.FinishPerTrigger}}}",
                    UnmovingPower up => $"{{bonus={up.BonusDamage}}}",
                    InvisibleAirPower ip => $"{{level={ip.BestLevel},hits={ip.Hits}}}",
                    _ => ""
                };
                return $"{p.Id.Entry}:{p.Amount}{extra}";
            }));
        }
        catch
        {
            return "ERR";
        }
    }

    // ---- 3/4) 处理一组请求：每组 1/3/4 击，逐击命中时结算独立伤害 ----

    private static async Task ResolveRequestAsync(PlayerChoiceContext ctx, Creature owner, CounterRequest req)
    {
        PhaseState st = Of(owner);
        CounterPower? counter = owner.Powers.OfType<CounterPower>().FirstOrDefault();
        if (counter == null)
        {
            st.LastNote = "no-counter-core";
            Trace(owner, $"RESOLVE-SKIP seq={req.Sequence} reason=no-counter-core");
            return;
        }
        Creature? target = ResolveTarget(owner, counter, req);
        if (target == null)
        {
            st.LastNote = "no-target";
            Trace(owner, $"RESOLVE-SKIP seq={req.Sequence} attacker={Name(req.Attacker)} reason=no-alive-target");
            return;
        }
        int hits = InvisibleAirPower.CounterHits(owner);
        int stanceBonus = CounterStancePower.GetBonusDamage(owner);
        int focusBonus = counter.FocusStagesRemaining > 0 && counter.FocusTarget == target ? counter.FocusDamageBonus : 0;
        int perHitBase = counter.Amount + (req.FullyBlocked ? counter.FullBlockBonus : 0) + focusBonus + stanceBonus + req.ExtraDamage;
        if (perHitBase <= 0)
        {
            st.LastNote = "nonpositive-base";
            Trace(owner, $"RESOLVE-SKIP seq={req.Sequence} reason=nonpositive perHitBase={perHitBase}");
            return;
        }

        Trace(owner, $"GROUP-START seq={req.Sequence} attacker={Name(req.Attacker)} target={Name(target)} hits={hits} perHitBase={perHitBase} fullyBlocked={req.FullyBlocked} extra={req.ExtraDamage} unmoving={req.FromUnmoving} stanceBonus={stanceBonus} focusBonus={focusBonus} counterAmount={counter.Amount} fullBlockBonus={counter.FullBlockBonus} source=InvisibleAir:hits");

        int delivered = 0;
        int groupUnblocked = 0;
        bool counted = false;
        await ArtoriaAnim.PerformCounterAsync(owner, target, hits, async hitIndex =>
        {
            if (!owner.IsAlive || !target.IsAlive || !CombatManager.Instance.IsInProgress)
            {
                return false;
            }
            ICombatState? cs = owner.CombatState;
            if (cs == null || target.CombatState != cs)
            {
                return false;
            }
            // 每击独立伤害 = 基础 + 完全格挡加成 + 集火加成 + 架势加成 + 寸步不让额外加成。
            // ValueProp.Move → 原版 powered 攻击伤害：吃力量（含本组前面各击通过魔力放出新获得的临时力量）、易伤等修正。
            // dealer = 阿尔托莉雅本人、无 CardSource → 不算打出攻击牌；且不是 AttackCommand → 不会产生新的反击请求。
            int amount = perHitBase;
            int hpBefore = target.CurrentHp;
            int blockBefore = target.Block;
            counter.FlashNow();
            if (!counted)
            {
                counted = true;
                // 反击架势 ++ 的 RetaliateCount 按「实际发生一次反击（一组请求）」计一次，与这一组有几击无关。
                CounterStancePower.NotifyRetaliate(owner);
            }
            IEnumerable<DamageResult> damageResults = await CreatureCmd.Damage(ctx, target, (decimal)amount, ValueProp.Move, owner, null, null);
            int hitUnblocked = 0;
            if (damageResults != null)
            {
                foreach (DamageResult result in damageResults)
                {
                    if (result != null)
                    {
                        hitUnblocked += result.UnblockedDamage;
                    }
                }
            }
            groupUnblocked += hitUnblocked;
            delivered++;
            st.HitsDealt++;
            Trace(owner, $"COUNTER-HIT seq={req.Sequence} hit={hitIndex + 1}/{hits} target={Name(target)} amount={amount} hpBefore={hpBefore} blockBefore={blockBefore} hpAfter={target.CurrentHp} blockAfter={target.Block} unblocked={hitUnblocked} alive={target.IsAlive}");
            // 魔力放出：反击阶段中每一次实际攻击（每一击）命中结算后都可以获得临时力量；本组后面的击会立即吃到这份力量。
            await ManaBurstAuraPower.NotifyAttackCompleted(ctx, owner);
            return target.IsAlive && owner.IsAlive;
        });

        // 乘势而起 / 乘胜追击历史：只有整组请求的全部独立攻击都结算完成之后，才统一判定这组是否「实际造成过伤害」。
        // 直接伤害结算的返回结果里 UnblockedDamage 之和 > 0 才算有效组：被格挡完全吸收、无目标、无核心、非正伤害都不会计入；
        // 多连击（3/4 击）只在这里通知一次；集火后的实际目标 target 才被记录（不是触发反击的攻击者）；架势 ++ 的终结伤害不经过这里。
        if (groupUnblocked > 0)
        {
            try
            {
                st.CurrentCounterTargets.Add(target);
                await CounterAftermathState.NotifyGroupCompletedAsync(ctx, owner);
            }
            catch (Exception ex)
            {
                Trace(owner, $"AFTERMATH-ERROR seq={req.Sequence} {ex.GetType().Name}: {ex.Message}");
            }
            Trace(owner, $"GROUP-EFFECTIVE seq={req.Sequence} target={Name(target)} unblocked={groupUnblocked}");
        }

        if (delivered < hits)
        {
            st.GroupsStoppedEarly++;
            Trace(owner, $"GROUP-STOPPED seq={req.Sequence} delivered={delivered}/{hits} targetAlive={target.IsAlive} ownerAlive={owner.IsAlive}");
        }
        else
        {
            Trace(owner, $"GROUP-DONE seq={req.Sequence} delivered={delivered}/{hits}");
        }
    }

    /// <summary>
    /// 每组请求处理时的目标决策：集火仍有效 → 集火目标；否则触发者（仍存活）→ 否则任一存活敌人。
    /// 集火目标在本阶段开始前或处理中死亡：安全清除集火并回退，不报错不丢失请求。
    /// </summary>
    private static Creature? ResolveTarget(Creature owner, CounterPower counter, CounterRequest req)
    {
        ICombatState? cs = owner.CombatState;
        if (cs == null)
        {
            return null;
        }
        if (counter.FocusStagesRemaining > 0 && counter.FocusTarget != null)
        {
            if (counter.IsValidFocusTarget(counter.FocusTarget))
            {
                return counter.FocusTarget;
            }
            Trace(owner, $"FOCUS-INVALID target={Name(counter.FocusTarget)} → clear & fallback attacker={Name(req.Attacker)}");
            counter.ClearFocus();
        }
        if (req.Attacker != null && req.Attacker.IsAlive && req.Attacker.CombatState == cs && req.Attacker.Side != owner.Side)
        {
            return req.Attacker;
        }
        return cs.Enemies.FirstOrDefault(e => e != null && e.IsAlive);
    }

    // ---- 5) 反击架势 ++：所有请求完成后才结算；全体追加伤害与 fsm_attack_ex 的命中同步 ----

    private static async Task ResolveStanceFinishAsync(PlayerChoiceContext ctx, Creature owner)
    {
        CounterStancePower? stance = owner.Powers.OfType<CounterStancePower>().FirstOrDefault();
        if (stance == null)
        {
            return;
        }
        int perTrigger = stance.FinishPerTrigger;
        int count = stance.RetaliateCount;
        if (perTrigger <= 0 || count <= 0)
        {
            return;
        }
        ICombatState? cs = owner.CombatState;
        if (cs == null)
        {
            return;
        }
        List<Creature> alive = cs.Enemies.Where(e => e != null && e.IsAlive).ToList();
        if (alive.Count == 0)
        {
            return;
        }
        int damage = count * perTrigger;
        // 重击动画朝最近的存活敌人施放；命中时点对当时仍存活的全部敌人各结算一次「已触发组数 × 每触发伤害」。
        Creature focus = alive.OrderBy(e => DistanceX(owner, e)).First();
        Trace(owner, $"FINISH-START count={count} perTrigger={perTrigger} damage={damage} targets={alive.Count} focus={Name(focus)}");
        await ArtoriaAnim.PerformAttackAsync(owner, focus, heavy: true, onHit: async () =>
        {
            if (!owner.IsAlive || !CombatManager.Instance.IsInProgress)
            {
                return;
            }
            ICombatState? now = owner.CombatState;
            if (now == null)
            {
                return;
            }
            foreach (Creature enemy in now.Enemies.Where(e => e != null && e.IsAlive).ToList())
            {
                if (!enemy.IsAlive || !owner.IsAlive || !CombatManager.Instance.IsInProgress)
                {
                    break;
                }
                if (enemy.CombatState != now)
                {
                    continue;
                }
                stance.FlashNow();
                int hpBefore = enemy.CurrentHp;
                await CreatureCmd.Damage(ctx, enemy, (decimal)damage, ValueProp.Move, owner, null, null);
                Trace(owner, $"FINISH-HIT target={Name(enemy)} amount={damage} hpBefore={hpBefore} hpAfter={enemy.CurrentHp} blockAfter={enemy.Block} alive={enemy.IsAlive}");
            }
        });
        Trace(owner, $"FINISH-END count={count} damage={damage}");
    }

    private static float DistanceX(Creature owner, Creature other)
    {
        try
        {
            var a = owner.GetCreatureNode();
            var b = other.GetCreatureNode();
            if (a == null || b == null)
            {
                return float.MaxValue;
            }
            return Math.Abs(b.GlobalPosition.X - a.GlobalPosition.X);
        }
        catch
        {
            return float.MaxValue;
        }
    }

    // ---- 6) 统一清理：所有请求与追加伤害结束之后 ----

    private static async Task CleanupAsync(PlayerChoiceContext ctx, Creature owner)
    {
        // 反击架势：无论是否触发过，都在阶段末尾移除（++ 的终结已在上面先结算）。
        CounterStancePower? stance = owner.Powers.OfType<CounterStancePower>().FirstOrDefault();
        if (stance != null)
        {
            await PowerCmd.Remove(stance);
        }
        // 寸步不让：未触发的剩余层数在本回合结束时过期清除（已触发的层数在收集时已消耗）。
        foreach (UnmovingPower unmoving in owner.Powers.OfType<UnmovingPower>().ToList())
        {
            await PowerCmd.Remove(unmoving);
        }
        // 集火：必须等本轮全部反击完成之后才扣减剩余阶段；用尽后清除。
        CounterPower? counter = owner.Powers.OfType<CounterPower>().FirstOrDefault();
        if (counter != null)
        {
            // 「决斗宣告」的临时上限只在本回合（本次反击阶段）有效，阶段结束即恢复基础 3 组。
            counter.ClearTempMaxPerEnemyPerTurn();
            if (counter.FocusStagesRemaining > 0)
            {
                counter.FocusStagesRemaining--;
                if (counter.FocusStagesRemaining <= 0)
                {
                    counter.ClearFocus();
                }
            }
        }
        // 魔力放出的攻击监听持续到反击阶段结束，阶段结束后移除。
        foreach (ManaBurstAuraPower aura in owner.Powers.OfType<ManaBurstAuraPower>().ToList())
        {
            await PowerCmd.Remove(aura);
        }
        // 临时力量：持续到整个敌方回合与反击阶段结束，阶段结束后统一移除并扣回对应的力量。
        foreach (ManaBurstStrengthPower strength in owner.Powers.OfType<ManaBurstStrengthPower>().ToList())
        {
            await strength.ExpireAsync(ctx);
        }
    }

    /// <summary>测试状态输出：artoria state 中的 phase={...} 摘要。</summary>
    public static string Describe(Creature? owner)
    {
        if (owner == null)
        {
            return "phase=-";
        }
        try
        {
            PhaseState s = Of(owner);
            return $"phase={{serial={s.EnemyTurnSerial},collected={s.RequestsCollected},resolved={s.RequestsResolved},hits={s.HitsDealt},queue={s.Queue.Count},running={s.Running},completed={s.CompletedThisEnemyTurn},stoppedEarly={s.GroupsStoppedEarly},note={s.LastNote},lastTargets=[{DescribeTargets(s.LastCounterTargets)}],aftermathQuota={CounterAftermathState.GetQuota(owner)}}}";
        }
        catch
        {
            return "phase=ERR";
        }
    }

    private static string DescribeTargets(IEnumerable<Creature> targets)
    {
        try
        {
            return string.Join(",", targets.Select(t => $"{Name(t)}:{t.CurrentHp}"));
        }
        catch
        {
            return "ERR";
        }
    }

    /// <summary>乘胜追击：目标是否在「上一个反击阶段」里实际受到过未被格挡的反击生命伤害。</summary>
    public static bool WasTargetHitInLastCounterPhase(Creature? owner, Creature? target)
    {
        if (owner == null || target == null)
        {
            return false;
        }
        try
        {
            return Of(owner).LastCounterTargets.Contains(target);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>测试/调试：上一反击阶段实际受击目标摘要。</summary>
    public static string DescribeLastCounterTargets(Creature? owner)
    {
        if (owner == null)
        {
            return "-";
        }
        try
        {
            return DescribeTargets(Of(owner).LastCounterTargets);
        }
        catch
        {
            return "ERR";
        }
    }
}
