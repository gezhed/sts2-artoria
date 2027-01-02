using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artoria.Cards;
using BaseLib.Patches.Localization;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;

namespace Artoria.Powers;

/// <summary>
/// 反击核心（常驻战斗内 Buff）。
/// Amount = 每次反击攻击的基础伤害（由「狮心反击」叠加；只有王之守护 / 寸步不让 / 决斗宣告时默认为 2）。
///
/// 从 2027-01-01 起，本 Power 不再在 AfterDamageReceived / AfterDamageGiven 中即时反击：
///  · 敌方每次攻击（AttackCommand.Results 的每个命中段，多段攻击逐段计算）由 CounterPhase.CollectFromAttackAsync
///    依据该段结果生成「反击请求」（一组）；同一命中段的狮心反击/王之守护合并为一组，寸步不让的额外请求单独成组；
///  · 每名敌人每回合最多入队 3 组（_used 按敌人计数；基础上限 MaxPerEnemyPerTurn）；
///    打出「决斗宣告」后，本回合（本次反击阶段结束前）每名敌人的上限临时提高至 3 × 打出时场上存活的敌人数（TempMaxPerEnemyPerTurn）；
///  · 所有请求进入统一的反击阶段（CounterPhase.RunIfNeededAsync，在敌方回合结束、玩家回合开始之前执行），
///    按队列顺序逐组播放剑击动画并在每一击的命中时点结算独立伤害。
/// 反击伤害通过 CreatureCmd.Damage + ValueProp.Move 结算：吃力量、易伤等常规攻击修正（临时力量可以强化反击），
/// 但不带 CardSource/CardPlay，不算玩家打出的攻击牌；反击不是 AttackCommand，因此不会再次产生反击请求。
/// </summary>
public sealed class CounterPower : ArtoriaPower, IAddDumbVariablesToPowerDescription
{
    public const int MaxPerEnemyPerTurn = 3;

    /// <summary>
    /// 「决斗宣告」带来的本回合临时每敌每回合上限（0 表示使用基础 MaxPerEnemyPerTurn）。
    /// 打出「决斗宣告」时设置为 3 × 打出时场上存活的敌人数，在本次反击阶段结束时由
    /// CounterPhase.CleanupAsync 清零，恢复基础上限。
    /// </summary>
    public int TempMaxPerEnemyPerTurn;

    /// <summary>本回合当前生效的每名敌人每回合最多可入队的反击请求组数。</summary>
    public int CurrentMaxPerEnemyPerTurn => TempMaxPerEnemyPerTurn > MaxPerEnemyPerTurn ? TempMaxPerEnemyPerTurn : MaxPerEnemyPerTurn;

    /// <summary>设置本回合临时每敌上限（不低于基础上限 MaxPerEnemyPerTurn；阶段结束时清零）。</summary>
    public void SetTempMaxPerEnemyPerTurn(int limit)
    {
        TempMaxPerEnemyPerTurn = limit < MaxPerEnemyPerTurn ? MaxPerEnemyPerTurn : limit;
    }

    /// <summary>阶段结束/恢复基础规则：清除「决斗宣告」的临时上限。</summary>
    public void ClearTempMaxPerEnemyPerTurn()
    {
        TempMaxPerEnemyPerTurn = 0;
    }

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override string ArtKey => "flame_barrier_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "狮心反击"),
        ("description", "敌方回合结束后的反击阶段中，你的反击对攻击者造成 {Amount} 点伤害。{FullBlockLine}\n每名敌人每回合最多触发 {MaxGroups} 组反击；一组反击中的多次攻击只计为 1 组。")
    };

    /// <summary>
    /// 把「完全格挡额外伤害」与「当前每敌每回合反击组数上限」注入 Power 悬浮说明（游戏默认只注入 Amount）。
    /// 只有拥有「狮心反击」时 FullBlockBonus 才大于 0；仅由王之守护 / 决斗宣告 / 寸步不让建立的共享反击核心
    /// 不启用完全格挡加成（值为 0），这时不显示该句，避免出现「额外增加 0 点」。
    /// MaxGroups 每次生成悬浮说明时读取 CurrentMaxPerEnemyPerTurn：基础 3，决斗宣告生效的本回合为 3 × 打出时场上存活的敌人数（6 / 9 …）。
    /// </summary>
    public void AddDumbVariablesToPowerDescription(LocString description)
    {
        description.Add("FullBlockLine", FullBlockBonus > 0 ? $"完全格挡一次攻击时，这组反击的每次攻击伤害额外增加 {FullBlockBonus} 点。" : "");
        description.Add("MaxGroups", CurrentMaxPerEnemyPerTurn);
    }

    /// <summary>「狮心反击」是否已打出（决定阿尔托莉雅自己受击时是否产生反击请求）。</summary>
    public bool SelfRetaliateEnabled;

    /// <summary>完全格挡一次敌人攻击时，每次反击攻击额外增加的反击伤害。</summary>
    public int FullBlockBonus;

    /// <summary>「决斗宣告」指定的集火目标；null 表示当前没有集火。</summary>
    public Creature? FocusTarget;

    /// <summary>集火效果剩余的敌人回合数（= 反击阶段数）：基础 1、++ 2；0 表示没有集火。</summary>
    public int FocusStagesRemaining;

    /// <summary>集火期间每次反击攻击额外增加的伤害（「决斗宣告+ / ++」）。</summary>
    public int FocusDamageBonus;

    /// <summary>指定集火目标与持续的反击阶段数（由「决斗宣告」调用）。</summary>
    public void SetFocus(Creature target, int stages, int bonusDamage)
    {
        FocusTarget = target;
        FocusStagesRemaining = stages < 0 ? 0 : stages;
        FocusDamageBonus = bonusDamage < 0 ? 0 : bonusDamage;
    }

    /// <summary>清除集火状态（阶段用尽、目标死亡/离场或战斗结束）。</summary>
    public void ClearFocus()
    {
        FocusTarget = null;
        FocusStagesRemaining = 0;
        FocusDamageBonus = 0;
    }

    /// <summary>集火目标仍然可以被这次反击命中：存活、仍在同一战斗的敌方一侧且未被移出战斗。</summary>
    public bool IsValidFocusTarget(Creature? target)
    {
        if (target == null || !target.IsAlive || Owner == null)
        {
            return false;
        }
        ICombatState? state = Owner.CombatState;
        if (state == null || target.CombatState != state)
        {
            return false;
        }
        return target.Side != Owner.Side && state.Enemies.Contains(target);
    }

    /// <summary>本回合各敌人已入队的反击请求组数（= 已触发反击组数）。</summary>
    private readonly Dictionary<Creature, int> _used = new Dictionary<Creature, int>();

    /// <summary>测试/调试用：某敌人本回合已入队的反击请求组数。</summary>
    public int GetUsed(Creature attacker)
    {
        return attacker != null && _used.TryGetValue(attacker, out int n) ? n : 0;
    }

    /// <summary>为 attacker 预占一组反击请求（上限 CurrentMaxPerEnemyPerTurn：基础 3，决斗宣告后本回合临时为 3 × 敌方攻击者数量）；已满返回 false（不入队、不占位）。</summary>
    internal bool TryReserve(Creature attacker)
    {
        if (attacker == null)
        {
            return false;
        }
        int used = GetUsed(attacker);
        if (used >= CurrentMaxPerEnemyPerTurn)
        {
            return false;
        }
        _used[attacker] = used + 1;
        return true;
    }

    /// <summary>仅供 DebugOnly 测试命令：模拟新敌方回合开始，清空每敌每回合的请求组数计数。</summary>
    internal void ResetUsedForTest()
    {
        _used.Clear();
    }

    /// <summary>
    /// 收集点：敌方每次 AttackCommand 结束后（AfterAttack 只触发一次，多段攻击不会逐段触发）。
    /// 本方法内部按 command 幂等：同一 AttackCommand 即使被 CounterPower 与 UnmovingPower 的 AfterAttack 各调用一次，
    /// 也只会按完整结果收集一次请求。
    /// </summary>
    public override Task AfterAttack(PlayerChoiceContext choiceContext, AttackCommand command)
    {
        return CounterPhase.CollectFromAttackAsync(choiceContext, Owner, command);
    }

    public override Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        // 新的敌方回合开始：每个敌人的「每回合 3 组」计数清零，并开启新一轮请求收集。
        if (side == CombatSide.Enemy)
        {
            _used.Clear();
            if (Owner != null)
            {
                CounterPhase.NotifyEnemyTurnStarted(Owner);
            }
        }
        return Task.CompletedTask;
    }

    public override Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        // 敌方回合结束 = 统一反击阶段入口（幂等：同一回合只运行一次，由所有相关 Power 共同调用）。
        if (side != CombatSide.Enemy || Owner == null)
        {
            return Task.CompletedTask;
        }
        return CounterPhase.RunIfNeededAsync(choiceContext, Owner);
    }

    /// <summary>测试状态输出用：当前各敌人的已用反击请求组数（仅供 artoria state 调试/测试，不影响任何游戏规则）。</summary>
    public string UsedCountText()
    {
        if (_used.Count == 0)
        {
            return "-";
        }
        return string.Join("/", _used.Where(kv => kv.Value > 0).Select(kv => (kv.Key.Monster?.Id.Entry ?? "?") + "=" + kv.Value));
    }

    /// <summary>闪烁反馈（供统一反击阶段 CounterPhase 在命中时调用；PowerModel.Flash 为 protected）。</summary>
    public void FlashNow()
    {
        Flash();
    }
}
