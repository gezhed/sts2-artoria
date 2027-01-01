using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Artoria.Audio;
using BaseLib.Extensions;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace Artoria.Anim;

/// <summary>
/// 阿尔托莉雅战斗演出驱动器（表现层，但带可等待的命中事件）。
///
/// 设计：
///  · 动作与命中时点集中在 <see cref="ArtoriaClips"/>（ClipSpec：Spine 动画名 / 命中事件 / 命中秒数 / 总时长）。
///    战斗逻辑（卡牌、CounterPhase）只调用本类的异步原语，不直接依赖 Spine 细节，后续替换动作库只改目录表。
///  · 每次剑击：SetAnimation(clip, loop=false) → 等待 Spine 的 animation_event("ATTACK_HIT") 或动画自身时间轴到达命中时点
///    → 由调用方在此时结算伤害 → 继续等待片段播完 → 下一击 / 回待机。
///  · 时间基准一律取 Spine 轨道的 track_time（动画自身时钟），不用固定 wall-clock 延迟：
///    进度以轨道时间推进为准，游戏暂停（SceneTree.Paused 或 CombatManager.IsPaused）时轨道不走、等待也不走，恢复后继续；
///    FastMode=Instant（跳过所有动画的设置）时直接跳过动画、由调用方即时结算。
///  · 异常兜底：轨道停滞超过 StallLimitMs（且非暂停）、活跃等待超过硬上限、动画被别的 trigger 中断、目标/自身死亡、
///    节点销毁或离开场景树、战斗结束，任何一条都会让等待立即结束并返回（调用方在 finally 中仍结算尚未结算的命中），
///    因此战斗结算永远不会永久等待。
///  · 宝具保护：PlayNobleAsync 期间 PlayingNoble=true；Harmony 前缀（ArtoriaDeathPatch）会吞掉除 Death 外的所有
///    NCreature.SetAnimationTrigger，避免普通技能/受击/攻击覆盖 NP_actor。死亡（Dead）、玩家死亡、节点销毁、战斗结束
///    仍会终止演出；战斗结束判定被 Patch 在宝具期间挂起（ShouldStopCombatFromEnding），避免“击杀全部敌人导致提前切场景”。
/// </summary>
public static class ArtoriaAnim
{
    // CreatureAnimator 的触发名（已注册在 ArtoriaAnimator 中）
    public const string TriggerIdle = "Idle";
    public const string TriggerSpell = "ArtoriaSpell";         // spell
    public const string TriggerSpell02 = "ArtoriaSpell02";     // spell02
    public const string TriggerHeavy = "ArtoriaHeavy";         // fsm_attack_ex
    public const string TriggerNoble = "ArtoriaNoble";         // NP_actor
    public const string TriggerCounter = "ArtoriaCounter";     // 兼容旧触发器名（不再由 animator 排队）
    public const string TriggerCounterEx = "ArtoriaCounterEx"; // 兼容旧触发器名（不再由 animator 排队）

    /// <summary>NP_actor 完整时长 17.5 秒（与 ArtoriaClips.Noble.Duration 一致）。</summary>
    public const double NobleFullSeconds = 17.5;

    // 位移参数（纯表现：只移动 SaberSpine 节点，不动 NCreature 本体）
    private const string SaberNodeName = "ArtoriaSaberSpine";
    private const float LungeApproachSeconds = 0.22f;   // 前冲到位时间
    private const float LungeReturnSeconds = 0.42f;     // 收招回位时间
    private const float LungeStandOffPx = 165f;         // 停在敌人中心前方多少（逻辑像素）

    // 等待兜底（毫秒）
    private const ulong StallLimitMs = 1500;            // 轨道时间连续这么久未推进（且非暂停）视为动画卡住

    private sealed class State
    {
        public bool PlayingNoble;
        public int NobleToken;

        /// <summary>兼容 ArtoriaAnimator 条件分支的「强力剑击请求」（攻击命令直接驱动后不再使用）。</summary>
        public ulong HeavyUntilMs;

        /// <summary>当前攻击位移补间；同一时刻只保留一个。</summary>
        public Tween? LungeTween;

        /// <summary>本次攻击的目标（Animator fallback 分支使用）。</summary>
        public Creature? PendingTarget;
        public ulong PendingTargetUntilMs;

        // ---- Spine 直控状态 ----
        public MegaSprite? Sprite;
        public bool EventHooked;
        public string LastEventName = "";
        public int AttackHitEvents;
        public AnimRun? CurrentClip;
        public int ClipToken;
        public int SequenceToken;
        public int EventsTotal;
    }

    private sealed class AnimRun
    {
        public ClipSpec Spec = null!;
        public int Token;
        public int EventBase;
        public bool Live;
        public bool Skipped;
        public bool NoVisual;
        public bool Interrupted;
        public bool Stalled;
    }

    private static readonly ConditionalWeakTable<Creature, State> States = new();

    private static State Of(Creature creature) => States.GetValue(creature, _ => new State());

    // ---- 宝具期间挂起战斗结束判定 ----
    private static ICombatState? _nobleCombat;
    private static int _nobleActive;

    private static void RegisterNoble(Creature creature)
    {
        // 上一场战斗的演出若因场景切换/异常未正常收尾：允许其计数失效，绝不让旧战斗的宝具保护/计数拖住新战斗。
        if (_nobleCombat != null && !ReferenceEquals(_nobleCombat, creature.CombatState))
        {
            Trace("NOBLE-STALE-RESET oldCombat=" + _nobleCombat.GetHashCode() + " active=" + _nobleActive);
            _nobleActive = 0;
            _nobleCombat = null;
        }
        _nobleCombat = creature.CombatState;
        _nobleActive++;
    }

    private static void UnregisterNoble(Creature creature)
    {
        if (_nobleActive > 0)
        {
            _nobleActive--;
        }
        if (_nobleActive == 0)
        {
            _nobleCombat = null;
        }
    }

    /// <summary>由 ArtoriaNoblePatch 在 Hook.ShouldStopCombatFromEnding 之后调用：宝具演出期间阻止战斗提前结束。</summary>
    public static bool ShouldProtectCombat(ICombatState? combatState)
    {
        try
        {
            return _nobleActive > 0
                   && combatState != null
                   && ReferenceEquals(_nobleCombat, combatState)
                   && CombatManager.Instance.IsInProgress;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>当前仍有宝具演出保护计数的数量（调试探针用；正常应回到 0）。</summary>
    public static int ActiveNobleCount => _nobleActive;

    public static bool IsPlayingNoble(Creature? creature)
    {
        if (creature == null)
        {
            return false;
        }
        return Of(creature).PlayingNoble;
    }

    // ---- 调试追踪（仅当环境变量 ARTORIA_ANIM_TRACE=1 时输出到 godot.log；正常游玩无输出）----

    private static bool? _traceEnabled;

    public static bool TraceEnabled
    {
        get
        {
            if (_traceEnabled == null)
            {
                try
                {
                    _traceEnabled = System.Environment.GetEnvironmentVariable("ARTORIA_ANIM_TRACE") == "1";
                }
                catch
                {
                    _traceEnabled = false;
                }
            }
            return _traceEnabled.Value;
        }
    }

    public static void Trace(string message)
    {
        if (!TraceEnabled)
        {
            return;
        }
        try
        {
            ModEntry.Logger.Info("[ArtoriaAnim][+ms=" + Time.GetTicksMsec() + "] " + message);
        }
        catch
        {
            // 日志失败不得影响战斗。
        }
    }

    // ---- 供卡牌/反击阶段调用的表现层入口 ----

    /// <summary>魔力放出 / 直感 / 骑士的挑战 / 反击架势 / 骑士王的迎击：举剑、蓄力、应战（spell）。</summary>
    public static void PlaySpell(Creature? creature)
    {
        CancelLunge(creature);
        if (creature != null && !Of(creature).PlayingNoble)
        {
            ArtoriaVoice.Play(ArtoriaVoice.Skill);
        }
        Play(creature, TriggerSpell);
    }

    /// <summary>风王结界 / 王之守护 / 不动如山 / 防御：守护与格挡姿态（spell02）。</summary>
    public static void PlaySpell02(Creature? creature)
    {
        CancelLunge(creature);
        if (creature != null && !Of(creature).PlayingNoble)
        {
            ArtoriaVoice.Play(ArtoriaVoice.Skill);
        }
        Play(creature, TriggerSpell02);
    }

    private static void Play(Creature? creature, string trigger)
    {
        if (creature == null)
        {
            return;
        }
        try
        {
            NCreature? node = creature.GetCreatureNode();
            node?.SetAnimationTrigger(trigger);
        }
        catch
        {
            // 表现层失败不得影响战斗结算。
        }
    }

    /// <summary>记录本次攻击选择的目标（Animator fallback 分支决定冲向哪个敌人时使用）。</summary>
    public static void SetAttackTarget(Creature? creature, Creature? target)
    {
        if (creature == null || target == null)
        {
            return;
        }
        State state = Of(creature);
        state.PendingTarget = target;
        state.PendingTargetUntilMs = Time.GetTicksMsec() + 2500;
    }

    /// <summary>兼容旧接口：让紧随其后的 Attack 触发改用 fsm_attack_ex（正常路径已由卡牌直接驱动，不走此标记）。</summary>
    public static void RequestHeavyAttack(Creature? creature)
    {
        if (creature == null)
        {
            return;
        }
        Of(creature).HeavyUntilMs = Time.GetTicksMsec() + 1500;
    }

    // ---- 普通攻击 / 风王铁槌：先播动画 → 靠近 → 命中帧结算 → 收招回位 ----

    /// <summary>
    /// 播放一次普通剑击（attack_b）或风王铁槌重击（fsm_attack_ex）并驱动整段演出：
    /// 启动动画并靠近目标 → 等待 Spine 命中事件/时间轴命中点 → 调用 onHit 结算伤害 → 等待片段播完 → 回待机。
    /// onHit 保证恰好被调用一次：即使动画被中断、停滞、跳过或没有视觉节点，也会执行。
    /// </summary>
    public static async Task PerformAttackAsync(Creature? creature, Creature? target, bool heavy, Func<Task>? onHit)
    {
        if (onHit == null)
        {
            return;
        }
        ClipSpec spec = heavy ? ArtoriaClips.AttackEx : ArtoriaClips.Attack;
        if (creature == null)
        {
            await onHit();
            return;
        }
        State state = Of(creature);
        if (state.PlayingNoble || IsInstant() || GetSprite(creature) == null)
        {
            await onHit();
            return;
        }
        int seq = ++state.SequenceToken;
        bool hitDone = false;
        bool controlled = true;
        try
        {
            ArtoriaVoice.Play(ArtoriaVoice.Attack);
            BeginLunge(creature, target, spec.Duration);
            Trace($"ATTACK-START clip={spec.Clip} target={DescribeCreature(target)}");
            (AnimRun run, bool reached) = await PlayToHitAsync(creature, spec);
            controlled = !run.Interrupted;
            hitDone = true;
            Trace($"ATTACK-HIT clip={spec.Clip} reached={reached} runLive={run.Live}");
            await onHit();
            if (reached)
            {
                bool ended = await WaitEndAsync(creature, run);
                controlled = !run.Interrupted;
                Trace($"ATTACK-END clip={spec.Clip} ended={ended} interrupted={run.Interrupted} stalled={run.Stalled}");
            }
        }
        finally
        {
            if (!hitDone)
            {
                hitDone = true;
                await onHit();
            }
            if (state.SequenceToken == seq)
            {
                CancelLunge(creature);
                if (controlled)
                {
                    state.CurrentClip = null;
                    BackToIdle(creature);
                }
            }
        }
    }

    // ---- 反击：一组可包含 1 / 3 / 4 次独立剑击，每一击各自等待命中后由回调结算 ----

    /// <summary>
    /// 播放一组反击剑技：totalHits = 1（基础 attack_b）/ 3（attack_b → spell02 → spell）/ 4（+ fsm_attack_ex）。
    /// 每一击：播放该段 → 等待该段命中时点 → 调用 onHit(hitIndex) 结算这一击的独立伤害 → 等该段播完。
    /// onHit 返回 false 表示停止（目标已死亡/自身死亡等），剩余击不再播放也不再造成伤害。
    /// 整组期间只保留一段动画在播（后一段只在前一段结束后开始），不会重叠或覆盖。
    /// onHit 在动画异常时仍会被依次调用（保证伤害不丢、不永久等待）。
    /// </summary>
    public static async Task PerformCounterAsync(Creature? creature, Creature? target, int totalHits, Func<int, Task<bool>>? onHit)
    {
        if (onHit == null)
        {
            return;
        }
        if (totalHits < 1)
        {
            totalHits = 1;
        }
        if (totalHits > 4)
        {
            totalHits = 4;
        }
        if (creature == null)
        {
            for (int i = 0; i < totalHits; i++)
            {
                if (!await onHit(i))
                {
                    break;
                }
            }
            return;
        }
        State state = Of(creature);
        if (state.PlayingNoble || IsInstant() || GetSprite(creature) == null)
        {
            for (int i = 0; i < totalHits; i++)
            {
                if (!creature.IsAlive)
                {
                    break;
                }
                if (!await onHit(i))
                {
                    break;
                }
            }
            return;
        }
        int seq = ++state.SequenceToken;
        bool controlled = true;
        try
        {
            ArtoriaVoice.Play(ArtoriaVoice.Counter);
            BeginLunge(creature, target, ArtoriaClips.CounterDuration(totalHits));
            Trace($"COUNTER-START hits={totalHits} target={DescribeCreature(target)} duration={ArtoriaClips.CounterDuration(totalHits):0.###}");
            for (int i = 0; i < totalHits; i++)
            {
                if (!creature.IsAlive)
                {
                    break;
                }
                ClipSpec clip = ArtoriaClips.CounterClip(i, totalHits);
                (AnimRun run, bool reached) = await PlayToHitAsync(creature, clip);
                controlled = !run.Interrupted;
                Trace($"COUNTER-HIT hits={totalHits} hit={i + 1} clip={clip.Clip} reached={reached} runLive={run.Live}");
                bool continueNext = await onHit(i);
                if (reached)
                {
                    bool ended = await WaitEndAsync(creature, run);
                    controlled = !run.Interrupted;
                    Trace($"COUNTER-END hit={i + 1} clip={clip.Clip} ended={ended} interrupted={run.Interrupted} stalled={run.Stalled}");
                }
                if (!reached && run.Interrupted)
                {
                    // 当前片段被外部动画打断：后续击不再依赖动画，直接由 onHit 结算（不等待、不覆盖外部动画）。
                    for (int j = i + 1; j < totalHits && continueNext; j++)
                    {
                        if (!creature.IsAlive)
                        {
                            break;
                        }
                        Trace($"COUNTER-HIT-FALLBACK hit={j + 1}");
                        continueNext = await onHit(j);
                    }
                    break;
                }
                if (!continueNext)
                {
                    break;
                }
            }
        }
        finally
        {
            if (state.SequenceToken == seq)
            {
                CancelLunge(creature);
                if (controlled)
                {
                    state.CurrentClip = null;
                    BackToIdle(creature);
                }
            }
        }
    }

    // ---- 宝具：完整 17.5s NP_actor，伤害在 12.2s 的 FGO 结算事件节点结算 ----

    /// <summary>
    /// 完整播放 NP_actor（17.5 秒）：在动画真正到达伤害节点（12.2s，FGO 原始 Damage 事件时点）时调用 onHit；
    /// 继续等待到 17.5 秒收招演出结束才返回；结束后回 stand 待机。onHit 保证恰好调用一次（动画缺失/被中断时立即补调用）。
    /// 演出期间由 ArtoriaNoblePatch 挂起战斗结束判定、由前缀拦截其它动画触发覆盖宝具（见 ShouldSwallowTrigger）。
    /// 返回 true 表示 17.5 秒演出完整播完；false 表示跳过/中断/超时（调用方仍已完成 onHit）。
    /// </summary>
    public static async Task<bool> PlayNobleAsync(Creature? creature, Func<Task>? onHit)
    {
        if (onHit == null)
        {
            return false;
        }
        if (creature == null)
        {
            await onHit();
            return false;
        }
        if (SaberSpine.UsingAtlas)
        {
            // 新 Atlas 库：完整宝具 = 新 Atlas treasureArms1..4 角色动作（0–9.07s，NobleTheater 舞台 Actor）
            // + np.geom 逐帧网格（参考模组完整 Saber 宝具序列：释放/光炮/最终光线在 9.07s 之后由网格呈现）。
            return await PlayNobleAtlasAsync(creature, onHit);
        }
        State state = Of(creature);
        ClipSpec spec = ArtoriaClips.Noble;
        int token = ++state.NobleToken;
        state.PlayingNoble = true;
        RegisterNoble(creature);
        bool hitDone = false;
        bool completed = false;
        try
        {
            bool hasVisual = !IsInstant() && GetSprite(creature) != null;
            Trace($"NOBLE-START visual={hasVisual} token={token}");
            if (hasVisual)
            {
                ArtoriaVoice.Play(ArtoriaVoice.Noble);
                AnimRun run = StartClip(creature, spec);
                if (run.Live)
                {
                    bool reached = await WaitCoreAsync(creature, run, spec.HitSeconds, null, token);
                    Trace($"NOBLE-HITPOINT reached={reached} live={run.Live} stalled={run.Stalled} interrupted={run.Interrupted}");
                }
            }
            if (!hitDone)
            {
                hitDone = true;
                if (CanSettleNoble(creature))
                {
                    Trace("NOBLE-DAMAGE-NODE onHit");
                    await onHit();
                }
                else
                {
                    Trace("NOBLE-SETTLE-SKIPPED battle/scene gone (old lib)");
                }
            }
            if (hasVisual && state.NobleToken == token && state.PlayingNoble)
            {
                AnimRun? run = state.CurrentClip;
                if (run != null && run.Live)
                {
                    completed = await WaitCoreAsync(creature, run, spec.Duration, null, token);
                    Trace($"NOBLE-COMPLETE reachedEnd={completed} interrupted={run.Interrupted} stalled={run.Stalled} tokenNow={state.NobleToken}");
                }
            }
        }
        finally
        {
            if (!hitDone)
            {
                hitDone = true;
                try
                {
                    if (CanSettleNoble(creature))
                    {
                        Trace("NOBLE-DAMAGE-NODE onHit (finally, old lib)");
                        await onHit();
                    }
                    else
                    {
                        Trace("NOBLE-SETTLE-SKIPPED battle/scene gone (old lib finally)");
                    }
                }
                catch (Exception ex)
                {
                    Trace("NOBLE-ONHIT-FINALLY-ERROR " + ex.GetType().Name + ": " + ex.Message);
                }
            }
            UnregisterNoble(creature);
            if (state.NobleToken == token)
            {
                state.PlayingNoble = false;
                state.NobleToken++;
                Trace($"NOBLE-END completed={completed}");
                if (creature.IsAlive)
                {
                    state.CurrentClip = null;
                    BackToIdle(creature);
                }
            }
        }
        return completed;
    }

    /// <summary>新 Atlas 宝具演出（含光炮）的关键时间线（参考模组 events.fate 的原始事件秒数）。</summary>
    public const float NobleAtlasHitSeconds = 12.2f;   // USFGOActorBattleActionEvent(Actor/Damage) @12.2s
    public const float NobleAtlasEndSeconds = 17.5f;   // events.fate duration / np.geom 526 帧 @30fps

    /// <summary>
    /// 新 Atlas 版 Excalibur 完整演出：
    ///  · 创建一个覆盖战斗画面的宝具舞台（NobleTheater）：0–9.07s 由新 Atlas 的 wait02 → treasureArms1_a → 2_a → 3_a → 4_a
    ///    按 events.fate 时间线（0 / 0.5836 / 1.8784 / 4.6398 / 8.7s）驱动角色；同时逐帧绘制 np.geom 网格（1.3s 起的法阵/粒子、
    ///    9.07s 后的 3D 角色与光炮、12.2s 命中、13.48s final_ray、16.35s 淡出、17.0s 收尾）。
    ///  · 演出时钟 showTime 以“游戏时间 × Fast 倍率”推进（游戏时间 = 墙钟 × Engine.TimeScale，含 NHitStop 命中停顿）；
    ///    暂停时时钟停住。Spine Actor 的轨道以 1:1 跟随 showTime（state timeScale=1）。
    ///  · 命中节点 12.2s（光炮已经发射并命中敌人的原始伤害事件）才调用 onHit：消耗辉光 → 伤害 → 生成新 Excalibur；
    ///    之后继续到 17.5s 收招结束才返回，游戏此时才检查战斗结束。onHit 用 hitDone + finally 保证恰好一次。
    ///  · 中止条件：token 失效（再次宝具）、死亡、战斗不再进行、节点销毁/离树、舞台渲染失败；中止时立即在 finally 补结算并释放舞台。
    /// </summary>
    private static async Task<bool> PlayNobleAtlasAsync(Creature creature, Func<Task> onHit)
    {
        State state = Of(creature);
        int token = ++state.NobleToken;
        state.PlayingNoble = true;
        RegisterNoble(creature);
        bool hitDone = false;
        bool completed = false;
        NobleTheater? theater = null;
        Node2D? sabre = null;
        bool hidSabre = false;
        bool sabreWasVisible = true;
        try
        {
            bool hasVisual = !IsInstant() && GetSprite(creature) != null;
            Trace($"NOBLE-START visual={hasVisual} token={token} lib=atlas");
            if (hasVisual)
            {
                ArtoriaVoice.Play(ArtoriaVoice.Noble);
                sabre = FindSaberNode(creature);
                SceneTree? tree = sabre?.GetTree();
                if (sabre != null && tree != null)
                {
                    theater = NobleTheater.TryCreate(creature, Trace);
                }
                if (theater != null && sabre != null && tree != null)
                {
                    // 战斗中原来的 Saber 立绘节点先藏起来；舞台内 Actor 与 np.geom 网格接管画面。记录原可见性，收尾时恢复。
                    sabreWasVisible = sabre.Visible;
                    sabre.Visible = false;
                    hidSabre = true;
                    float speed = PlaybackSpeed();
                    float show = 0f;
                    ulong lastTick = Time.GetTicksMsec();
                    ulong lastProgressMs = lastTick;
                    ulong activeWallMs = 0;
                    ulong wallStartMs = lastTick;
                    ulong hardActiveLimitMs = 90000UL;     // 非暂停活跃墙钟硬上限（Normal 约 19s / Fast 约 6s，留足余量）
                    ulong stallLimitMs = 3000UL;           // 非暂停但演出时钟连续 3s 不推进 → 视为卡住
                    ulong wallHardCapMs = 600000UL;        // 含暂停的总墙钟硬上限（防 timeScale=0 / 永久冻结导致舞台永不释放）
                    bool valid = true;
                    bool stalled = false;
                    bool wallCapped = false;
                    Trace($"NOBLE-THEATER start speed={speed:0.###}");
                    while (show < NobleAtlasHitSeconds)
                    {
                        if (!NobleStillValid(creature, state, token, sabre, theater))
                        {
                            valid = false;
                            break;
                        }
                        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                        ulong now = Time.GetTicksMsec();
                        ulong elapsed = now - lastTick;
                        lastTick = now;
                        bool active = !tree.Paused && !CombatManager.Instance.IsPaused;
                        if (active)
                        {
                            activeWallMs += elapsed;
                            float before = show;
                            show += (elapsed / 1000f) * (float)Engine.TimeScale * speed;
                            if (show > before + 0.0001f)
                            {
                                lastProgressMs = now;
                            }
                            if (now - lastProgressMs > stallLimitMs)
                            {
                                stalled = true;
                                valid = false;
                                Trace($"NOBLE-ATLAS-STALL phase=hit show={show:0.###} activeMs={activeWallMs}");
                                break;
                            }
                            if (activeWallMs > hardActiveLimitMs)
                            {
                                valid = false;
                                Trace($"NOBLE-ATLAS-ACTIVE-LIMIT phase=hit show={show:0.###} activeMs={activeWallMs}");
                                break;
                            }
                        }
                        if (now - wallStartMs > wallHardCapMs)
                        {
                            wallCapped = true;
                            valid = false;
                            Trace($"NOBLE-ATLAS-WALL-CAP phase=hit show={show:0.###}");
                            break;
                        }
                        theater.Render(show);
                    }
                    Trace($"NOBLE-HITPOINT reached={valid && show >= NobleAtlasHitSeconds} live={valid} show={show:0.###} stalled={stalled} wallCapped={wallCapped} interrupted={!valid}");
                    if (!hitDone)
                    {
                        hitDone = true;
                        if (CanSettleNoble(creature))
                        {
                            Trace("NOBLE-DAMAGE-NODE onHit");
                            await onHit();
                        }
                        else
                        {
                            Trace("NOBLE-SETTLE-SKIPPED battle/scene gone at hit");
                        }
                    }
                    if (valid && state.NobleToken == token && state.PlayingNoble)
                    {
                        lastTick = Time.GetTicksMsec();
                        lastProgressMs = lastTick;
                        activeWallMs = 0;
                        wallStartMs = lastTick;
                        while (show < NobleAtlasEndSeconds)
                        {
                            if (!NobleStillValid(creature, state, token, sabre, theater))
                            {
                                valid = false;
                                break;
                            }
                            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                            ulong now = Time.GetTicksMsec();
                            ulong elapsed = now - lastTick;
                            lastTick = now;
                            bool active = !tree.Paused && !CombatManager.Instance.IsPaused;
                            if (active)
                            {
                                activeWallMs += elapsed;
                                float before = show;
                                show += (elapsed / 1000f) * (float)Engine.TimeScale * speed;
                                if (show > before + 0.0001f)
                                {
                                    lastProgressMs = now;
                                }
                                if (now - lastProgressMs > stallLimitMs)
                                {
                                    stalled = true;
                                    valid = false;
                                    Trace($"NOBLE-ATLAS-STALL phase=end show={show:0.###} activeMs={activeWallMs}");
                                    break;
                                }
                                if (activeWallMs > hardActiveLimitMs)
                                {
                                    valid = false;
                                    Trace($"NOBLE-ATLAS-ACTIVE-LIMIT phase=end show={show:0.###} activeMs={activeWallMs}");
                                    break;
                                }
                            }
                            if (now - wallStartMs > wallHardCapMs)
                            {
                                wallCapped = true;
                                valid = false;
                                Trace($"NOBLE-ATLAS-WALL-CAP phase=end show={show:0.###}");
                                break;
                            }
                            theater.Render(Mathf.Min(show, NobleAtlasEndSeconds));
                        }
                        completed = valid && show >= NobleAtlasEndSeconds;
                        Trace($"NOBLE-COMPLETE reachedEnd={completed} show={show:0.###} stalled={stalled} wallCapped={wallCapped} interrupted={!valid}");
                    }
                }
            }
            if (!hitDone)
            {
                hitDone = true;
                if (CanSettleNoble(creature))
                {
                    Trace("NOBLE-DAMAGE-NODE onHit (no theater)");
                    await onHit();
                }
                else
                {
                    Trace("NOBLE-SETTLE-SKIPPED battle/scene gone (no theater)");
                }
            }
        }
        finally
        {
            if (!hitDone)
            {
                hitDone = true;
                try
                {
                    if (CanSettleNoble(creature))
                    {
                        Trace("NOBLE-DAMAGE-NODE onHit (finally, atlas)");
                        await onHit();
                    }
                    else
                    {
                        Trace("NOBLE-SETTLE-SKIPPED battle/scene gone (finally atlas)");
                    }
                }
                catch
                {
                    // 异常兜底：保证结算调用恰好一次，不掩盖原始异常；舞台释放与立绘恢复仍必须执行。
                }
            }
            if (theater != null)
            {
                try
                {
                    theater.Dispose();
                }
                catch
                {
                    // 节点可能已随场景释放。
                }
                Trace("NOBLE-THEATER-DISPOSED");
            }
            if (hidSabre && sabre != null)
            {
                try
                {
                    if (GodotObject.IsInstanceValid(sabre))
                    {
                        sabre.Visible = sabreWasVisible;
                        Trace("NOBLE-RESTORE sabreVisible=" + (sabre.Visible ? 1 : 0));
                    }
                }
                catch
                {
                    // 节点销毁时忽略。
                }
            }
            UnregisterNoble(creature);
            if (state.NobleToken == token)
            {
                state.PlayingNoble = false;
                state.NobleToken++;
                Trace($"NOBLE-END completed={completed}");
                if (creature.IsAlive)
                {
                    state.CurrentClip = null;
                    BackToIdle(creature);
                }
            }
        }
        return completed;
    }

    private static bool NobleStillValid(Creature creature, State state, int token, Node2D sabre, NobleTheater theater)
    {
        if (state.NobleToken != token || !state.PlayingNoble)
        {
            return false;
        }
        if (!creature.IsAlive || !CombatManager.Instance.IsInProgress)
        {
            return false;
        }
        if (!GodotObject.IsInstanceValid(sabre) || !sabre.IsInsideTree())
        {
            return false;
        }
        if (!theater.IsAlive)
        {
            return false;
        }
        try
        {
            NCreature? node = creature.GetCreatureNode();
            if (node == null || !GodotObject.IsInstanceValid(node) || !node.IsInsideTree())
            {
                return false;
            }
            // 场景切换：当前房间已不是这场战斗（返回地图/事件/读档/进入新战斗）→ 立即让舞台收尾。
            IRunState? run = RunManager.Instance?.DebugOnlyGetState();
            if (run == null || run.CurrentRoom is not CombatRoom current || !ReferenceEquals(current.CombatState, creature.CombatState))
            {
                return false;
            }
        }
        catch
        {
            return false;
        }
        return true;
    }

    /// <summary>
    /// 中断时是否仍应补调用 onHit（保证宝具效果恰好一次且只在原战斗内）：
    /// 仅当玩家存活、同一场战斗仍在进行且当前房间仍是这场战斗时才结算；
    /// 场景已切换（返回地图/事件/读档/新战斗）或战斗已结束时不补结算，避免在新场景重复发放/伤害。
    /// </summary>
    private static bool CanSettleNoble(Creature creature)
    {
        try
        {
            if (!creature.IsAlive)
            {
                return false;
            }
            ICombatState? cs = creature.CombatState;
            if (cs == null || !CombatManager.Instance.IsInProgress)
            {
                return false;
            }
            IRunState? run = RunManager.Instance?.DebugOnlyGetState();
            if (run == null || run.CurrentRoom is not CombatRoom current || !ReferenceEquals(current.CombatState, cs))
            {
                return false;
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    // ---- 外部触发 / 宝具保护（由 ArtoriaDeathPatch 的 Harmony Prefix/Postfix 调用）----

    /// <summary>
    /// Harmony Prefix（NCreature.SetAnimationTrigger 之前）：宝具演出进行中时吞掉除 Dead / 宝具自身触发之外的所有动画触发，
    /// 避免受击、普通技能（Cast/PowerUp/自定义 spell/spell02）或攻击动画覆盖 NP_actor。只对挂载 Saber Spine 的角色生效。
    /// </summary>
    public static bool ShouldSwallowTrigger(NCreature? node, string trigger)
    {
        try
        {
            if (node == null || trigger == "Dead" || trigger == TriggerNoble)
            {
                return false;
            }
            Creature? creature = node.Entity;
            if (creature == null)
            {
                return false;
            }
            State state = Of(creature);
            if (!state.PlayingNoble)
            {
                return false;
            }
            if (FindSaberNode(creature) == null)
            {
                return false;
            }
            Trace($"SWALLOW-TRIGGER trigger={trigger}");
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 由 ArtoriaDeathPatch 在每次 NCreature.SetAnimationTrigger 之后调用：
    ///  · Dead / Revive 等真正的终止：清除宝具状态、终止任何正在等待的演出并取消位移（死亡补间随后自行设置倒下位置）。
    ///  · 宝具演出期间：不清理（普通触发已被 ShouldSwallowTrigger 拦截）。
    ///  · 其它普通触发（Idle/Hit/Cast/PowerUp/自定义技能等）：取消位移、把立绘归位；正在等待的片段会因轨道名改变而自行中断。
    /// 攻击型触发的位移由 ArtoriaAnimator 条件分支或本类驱动。
    /// </summary>
    public static void NotifyExternalTrigger(NCreature node, string trigger)
    {
        try
        {
            if (node == null)
            {
                return;
            }
            Creature? creature = node.Entity;
            if (creature == null)
            {
                return;
            }
            if (FindSaberNode(creature) == null)
            {
                return;
            }
            State state = Of(creature);
            if (trigger == "Dead")
            {
                ArtoriaVoice.Play(ArtoriaVoice.Death);
                state.PlayingNoble = false;
                state.NobleToken++;
                state.SequenceToken++;
                state.CurrentClip = null;
                CancelLunge(creature);
                return;
            }
            if (state.PlayingNoble)
            {
                // 宝具演出进行中：普通动画已被吞掉；此处不清演出状态，由 PlayNobleAsync 自己收尾。
                return;
            }
            // 非宝具期间：原版 CreatureAnimator 驱动的动画（Hit/Cast/PowerUp/spell/spell02/Attack 兜底…）与
            // 直接驱动的片段共用同一个 SpineAnimationState，统一在此把 state.timeScale 同步成游戏 Fast Mode 倍率。
            SyncPlaybackSpeed(creature);
            if (trigger == "Hit")
            {
                ArtoriaVoice.Play(ArtoriaVoice.Hit);
            }
            if (trigger == "Attack" || trigger == TriggerCounter || trigger == TriggerCounterEx || trigger == TriggerHeavy)
            {
                // 攻击类：位移由 ArtoriaAnimator 条件分支或 PlayCounter/PerformAttack 驱动，此处不动。
                return;
            }
            // 其它任何触发都会替换/打断当前动画：清掉当前直控片段标记并取消残留位移。
            state.CurrentClip = null;
            CancelLunge(creature);
        }
        catch
        {
            // 表现层异常不得影响战斗流程。
        }
    }

    // ---- 供 ArtoriaAnimator 条件分支使用的兼容 fallback ----

    internal static bool IsPlayingNobleForAnimator(Creature creature) => Of(creature).PlayingNoble;

    /// <summary>Attack 触发（Animator fallback）：风王铁槌请求 → fsm_attack_ex 并靠近目标。</summary>
    internal static bool ConsumeHeavyAttack(Creature creature)
    {
        State state = Of(creature);
        if (state.PlayingNoble || state.HeavyUntilMs == 0)
        {
            return false;
        }
        if (Time.GetTicksMsec() > state.HeavyUntilMs)
        {
            state.HeavyUntilMs = 0;
            return false;
        }
        state.HeavyUntilMs = 0;
        ArtoriaVoice.Play(ArtoriaVoice.Attack);
        BeginAttackLunge(creature, heavy: true);
        return true;
    }

    /// <summary>Attack 触发（Animator fallback）：宝具演出期间返回 false（不覆盖宝具）；否则靠近目标后播放普通剑击。</summary>
    internal static bool TryDefaultAttack(Creature creature)
    {
        State state = Of(creature);
        if (state.PlayingNoble)
        {
            return false;
        }
        ArtoriaVoice.Play(ArtoriaVoice.Attack);
        BeginAttackLunge(creature, heavy: false);
        return true;
    }

    private static void BeginAttackLunge(Creature creature, bool heavy)
    {
        State state = Of(creature);
        Creature? target = ResolveAttackTarget(creature, state);
        BeginLunge(creature, target, heavy ? ArtoriaClips.AttackEx.Duration : ArtoriaClips.Attack.Duration);
    }

    // ---- Spine 直控：启动片段 / 等待命中 / 等待结束 ----

    private static bool IsInstant()
    {
        try
        {
            return SaveManager.Instance?.PrefsSave?.FastMode == FastModeType.Instant;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 自定义 Spine 动画的播放速度倍率（与游戏 Fast Mode 对齐）：
    ///  · Normal：1x；
    ///  · Fast：直接复用当前版本 BaseLib（游戏兼容库）的 <c>FloatExtensions.OrFast()</c> 时间换算——
    ///    它把“1 秒动画时间”压缩为 0.3 秒（Fast），所以播放速度 = 1 / 0.3 ≈ 3.333x；不自行拍一个倍率；
    ///  · Instant：不播放动画（调用方走直接跳过分支），这里仍返回 OrFast 的 0.01 换算值仅作防御。
    /// 时间基准仍是 Spine 轨道自身的 track_time 与 ClipSpec.HitSeconds/Duration（动画时间），
    /// 因此速度越快，轨道时间到命中秒数越早，伤害随动画一起提前，命中始终落在同一个动画关键帧上。
    /// （游戏原版 NHitStop 通过 Engine.TimeScale 下调全局时间，Spine 轨道同样被其减速，与 hitstop 保持同步。）
    /// 说明：sts2 自身的 CreatureAnimator 并不按 FastMode 调 Spine 速度，原版只是用 Cmd.CustomScaledWait 缩短等待；
    /// 本模组需要完整播放 FGO 较长动作，因此把 Fast 的时间压缩真正应用在 SpineAnimationState.timeScale 上。
    /// </summary>
    public static float PlaybackSpeed()
    {
        try
        {
            FastModeType mode = SaveManager.Instance?.PrefsSave?.FastMode ?? FastModeType.Normal;
            if (mode == FastModeType.Fast)
            {
                float compressed = 1f.OrFast(); // Fast → 0.3（动画时间被压缩为 0.3 倍）
                return 1f / Mathf.Max(0.01f, compressed);
            }
            if (mode == FastModeType.Instant)
            {
                return 1f / Mathf.Max(0.01f, 1f.OrFast()); // 0.01 → 100x（正常不会走到，Instant 由 IsInstant 直接跳过）
            }
            return 1f;
        }
        catch
        {
            return 1f;
        }
    }

    /// <summary>把当前播放速度倍率同步到 Saber 的 SpineAnimationState（状态级：直接驱动的片段与 CreatureAnimator 驱动的片段都生效）。</summary>
    private static void SyncPlaybackSpeed(Creature creature)
    {
        try
        {
            MegaSprite? sprite = GetSprite(creature);
            MegaAnimationState? st = sprite?.TryGetAnimationState();
            st?.SetTimeScale(PlaybackSpeed());
        }
        catch
        {
            // 表现层失败不得影响战斗结算。
        }
    }

    private static bool IsNodeUsable(MegaSprite sprite)
    {
        try
        {
            GodotObject bound = sprite.BoundObject;
            return GodotObject.IsInstanceValid(bound) && bound is Node node && node.IsInsideTree();
        }
        catch
        {
            return false;
        }
    }

    private static Node2D? FindSaberNode(Creature creature)
    {
        try
        {
            NCreature? node = creature.GetCreatureNode();
            if (node == null || node.Visuals == null)
            {
                return null;
            }
            return node.Visuals.FindChild(SaberNodeName, true, false) as Node2D;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>取（并缓存）Saber SpineSprite 的 MegaSprite 包装；第一次成功时订阅 animation_event（ATTACK_HIT 计数）。</summary>
    private static MegaSprite? GetSprite(Creature creature)
    {
        try
        {
            State state = Of(creature);
            if (state.Sprite != null && IsNodeUsable(state.Sprite))
            {
                return state.Sprite;
            }
            state.Sprite = null;
            state.EventHooked = false;
            NCreature? node = creature.GetCreatureNode();
            if (node == null || node.Visuals == null)
            {
                return null;
            }
            Node2D? sabre = node.Visuals.FindChild(SaberNodeName, true, false) as Node2D;
            if (sabre == null || !GodotObject.IsInstanceValid(sabre) || !sabre.IsInsideTree())
            {
                return null;
            }
            var sprite = new MegaSprite((Variant)sabre);
            state.Sprite = sprite;
            if (!state.EventHooked)
            {
                state.EventHooked = true;
                try
                {
                    sprite.ConnectAnimationEvent(Callable.From<GodotObject, GodotObject, GodotObject, GodotObject>(
                        (_, _, _, spineEvent) => OnSpineAnimationEvent(creature, spineEvent)));
                }
                catch
                {
                    // 事件订阅失败时仍可凭轨道时间轴等待命中。
                }
            }
            return sprite;
        }
        catch
        {
            return null;
        }
    }

    private static void OnSpineAnimationEvent(Creature creature, GodotObject spineEvent)
    {
        try
        {
            if (spineEvent == null || !GodotObject.IsInstanceValid(spineEvent))
            {
                return;
            }
            string eventName = new MegaEvent(spineEvent).GetData().GetEventName();
            State state = Of(creature);
            state.LastEventName = eventName;
            state.EventsTotal++;
            if (eventName == ArtoriaClips.EventAttackHit)
            {
                state.AttackHitEvents++;
            }
            if (eventName == ArtoriaClips.EventAttackHit || eventName == "ATTACK_START" || eventName == "ATTACK_END")
            {
                Trace($"SPINE-EVENT {eventName} count={state.AttackHitEvents}");
            }
        }
        catch
        {
            // 事件回调解码失败忽略。
        }
    }

    /// <summary>启动一个 Spine 片段（不循环）并记录事件基线。播放速度 = 游戏 Fast Mode 倍率（Normal 1x / Fast 1/0.3x），
    /// entry.timeScale 固定为 1，实际速度由 state.timeScale 决定；轨道时间仍按动画时间计，命中/结束判定不变。</summary>
    private static AnimRun StartClip(Creature creature, ClipSpec spec)
    {
        State state = Of(creature);
        int token = ++state.ClipToken;
        var run = new AnimRun { Spec = spec, Token = token };
        if (IsInstant())
        {
            run.Skipped = true;
            return run;
        }
        MegaSprite? sprite = GetSprite(creature);
        MegaAnimationState? st = sprite?.TryGetAnimationState();
        if (st == null)
        {
            run.NoVisual = true;
            return run;
        }
        try
        {
            st.SetTimeScale(PlaybackSpeed());
            st.SetAnimation(spec.Clip, false, 0);
            using (MegaTrackEntry? cur = st.GetCurrent(0))
            {
                if (cur != null)
                {
                    cur.SetTimeScale(1f);
                }
            }
            run.EventBase = state.AttackHitEvents;
            run.Live = true;
            state.CurrentClip = run;
        }
        catch
        {
            run.NoVisual = true;
            run.Live = false;
        }
        return run;
    }

    private static async Task<(AnimRun run, bool reached)> PlayToHitAsync(Creature creature, ClipSpec spec)
    {
        AnimRun run = StartClip(creature, spec);
        if (!run.Live)
        {
            return (run, false);
        }
        bool reached = await WaitCoreAsync(creature, run, spec.HitSeconds, spec.HitEvent, 0);
        return (run, reached);
    }

    private static async Task<bool> WaitEndAsync(Creature creature, AnimRun run)
    {
        if (!run.Live)
        {
            return false;
        }
        return await WaitCoreAsync(creature, run, run.Spec.Duration, null, 0);
    }

    /// <summary>
    /// 等待当前片段到达 targetSeconds（或先收到 hitEvent 事件 / 轨道完成）。时间基准为 Spine 轨道自身时间。
    /// 返回 true 表示到达；false 表示跳过/无动画/被打断/停滞/死亡/战斗结束（调用方应继续结算，不可再等待）。
    /// </summary>
    private static async Task<bool> WaitCoreAsync(Creature creature, AnimRun run, float targetSeconds, string? hitEvent, int nobleToken)
    {
        State state = Of(creature);
        MegaSprite? sprite = GetSprite(creature);
        SceneTree? tree = (sprite?.BoundObject as Node)?.GetTree();
        if (sprite == null || tree == null)
        {
            run.Live = false;
            run.NoVisual = true;
            return false;
        }
        ulong now = Time.GetTicksMsec();
        ulong lastNow = now;
        ulong lastProgress = now;
        ulong activeMs = 0;
        double lastT = -1;
        double hardLimitMs = Math.Max(4000.0, targetSeconds * 3000.0 + 4000.0);
        while (true)
        {
            if (nobleToken != 0 && (state.NobleToken != nobleToken || !state.PlayingNoble))
            {
                run.Live = false;
                run.Interrupted = true;
                return false;
            }
            if (!creature.IsAlive || !CombatManager.Instance.IsInProgress)
            {
                run.Live = false;
                run.Interrupted = true;
                return false;
            }
            if (state.CurrentClip != run)
            {
                run.Live = false;
                run.Interrupted = true;
                return false;
            }
            if (!IsNodeUsable(sprite))
            {
                run.Live = false;
                run.Interrupted = true;
                return false;
            }
            double t;
            try
            {
                MegaAnimationState? st = sprite.TryGetAnimationState();
                if (st == null)
                {
                    run.Live = false;
                    run.Interrupted = true;
                    return false;
                }
                using (MegaTrackEntry? cur = st.GetCurrent(0))
                {
                    if (cur == null)
                    {
                        run.Live = false;
                        run.Interrupted = true;
                        return false;
                    }
                    string name = cur.GetAnimationName();
                    t = cur.GetTrackTime();
                    if (!string.Equals(name, run.Spec.Clip, StringComparison.Ordinal))
                    {
                        // 被别的动画（受击 / 外部触发）覆盖：本片段已被打断。
                        run.Live = false;
                        run.Interrupted = true;
                        Trace($"WAIT-INTERRUPTED expect={run.Spec.Clip} got={name} t={t:0.###}");
                        return false;
                    }
                    bool reached = t >= (double)targetSeconds - 0.0005 || cur.IsComplete();
                    if (!reached && hitEvent != null && state.AttackHitEvents > run.EventBase)
                    {
                        reached = true; // Spine animation_event（ATTACK_HIT）优先
                    }
                    if (reached)
                    {
                        return true;
                    }
                }
            }
            catch
            {
                run.Live = false;
                run.Interrupted = true;
                return false;
            }
            now = Time.GetTicksMsec();
            bool paused = tree.Paused || CombatManager.Instance.IsPaused;
            if (!paused)
            {
                activeMs += now - lastNow;
                if (t > lastT + 0.0005)
                {
                    lastT = t;
                    lastProgress = now;
                }
                if (now - lastProgress > StallLimitMs || activeMs > (ulong)hardLimitMs)
                {
                    // 轨道时间长时间不推进（动画回调/节点更新异常）或活跃等待超限：立即放弃等待，由调用方结算，避免卡死。
                    run.Live = false;
                    run.Stalled = true;
                    if (state.CurrentClip == run)
                    {
                        state.CurrentClip = null;
                    }
                    Trace($"WAIT-STALL clip={run.Spec.Clip} target={targetSeconds:0.###} t={t:0.###} activeMs={activeMs}");
                    return false;
                }
            }
            lastNow = now;
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }
    }

    private static void BackToIdle(Creature creature)
    {
        try
        {
            State state = Of(creature);
            if (state.PlayingNoble)
            {
                return;
            }
            MegaSprite? sprite = GetSprite(creature);
            MegaAnimationState? st = sprite?.TryGetAnimationState();
            if (st != null)
            {
                st.SetTimeScale(PlaybackSpeed());
                st.SetAnimation(SaberSpine.Idle, true, 0);
            }
        }
        catch
        {
            // 节点销毁时忽略。
        }
    }

    private static string DescribeCreature(Creature? creature)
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

    // ---- 位移实现（纯表现）----

    /// <summary>
    /// 决定这次攻击该靠近哪个敌人：优先用 SetAttackTarget 记录的目标（仍存活且未过期），否则取最近的存活敌人。
    /// </summary>
    private static Creature? ResolveAttackTarget(Creature creature, State state)
    {
        try
        {
            if (state.PendingTarget != null && state.PendingTarget.IsAlive && Time.GetTicksMsec() <= state.PendingTargetUntilMs)
            {
                Creature pending = state.PendingTarget;
                state.PendingTarget = null;
                state.PendingTargetUntilMs = 0;
                return pending;
            }
            state.PendingTarget = null;
            state.PendingTargetUntilMs = 0;

            ICombatState? combatState = creature.CombatState;
            NCreature? meNode = creature.GetCreatureNode();
            if (combatState == null || meNode == null)
            {
                return null;
            }
            float myX = meNode.GlobalPosition.X;
            Creature? best = null;
            float bestDist = float.MaxValue;
            foreach (Creature enemy in combatState.Enemies)
            {
                if (enemy == null || !enemy.IsAlive)
                {
                    continue;
                }
                NCreature? enemyNode = enemy.GetCreatureNode();
                if (enemyNode == null)
                {
                    continue;
                }
                float d = Mathf.Abs(enemyNode.GlobalPosition.X - myX);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = enemy;
                }
            }
            return best;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 让 Saber 立绘从原位前冲靠近目标、停留到 spanSeconds 前再回位。
    /// 只改 SaberSpine 节点的 position（相对 NCreatureVisuals），不移动 NCreature 本体、不改布局/点击区域/数值。
    /// </summary>
    private static void BeginLunge(Creature? creature, Creature? target, float spanSeconds)
    {
        if (creature == null)
        {
            return;
        }
        CancelLunge(creature);
        if (target == null)
        {
            return;
        }
        try
        {
            Node2D? sabre = FindSaberNode(creature);
            if (sabre == null || !GodotObject.IsInstanceValid(sabre))
            {
                return;
            }
            NCreature? meNode = creature.GetCreatureNode();
            NCreature? targetNode = target.GetCreatureNode();
            if (meNode == null || targetNode == null)
            {
                return;
            }
            // 用全局坐标计算目标方向与距离（逻辑像素），再换算成 Saber 节点父级的局部坐标。
            float dx = targetNode.GlobalPosition.X - meNode.GlobalPosition.X;
            float distance = Mathf.Abs(dx) - LungeStandOffPx;
            if (distance < 8f)
            {
                return; // 已经站在目标面前（或目标就在身旁），无需位移。
            }
            Vector2 deltaGlobal = new Vector2(Mathf.Sign(dx) * distance, 0f);
            Vector2 localDelta = deltaGlobal;
            if (sabre.GetParent() is Node2D parent)
            {
                localDelta = parent.GlobalTransform.AffineInverse().BasisXform(deltaGlobal);
            }
            Tween tween = sabre.CreateTween();
            // 位移必须与 Spine 动画按同一倍率加速（Fast Mode 下动画 3.33x，位移 Tween 也 3.33x），否则会脱节。
            // 注意：Godot Tween 已自动受 Engine.TimeScale（游戏 hitstop）影响，这里只叠加 Fast Mode 倍率。
            tween.SetSpeedScale(PlaybackSpeed());
            Vector2 home = SaberSpine.HomePosition; // 新 Atlas 立绘基准站位 (-20,-30)；旧库为 (0,0)
            tween.TweenProperty(sabre, "position", home + localDelta, LungeApproachSeconds)
                .SetTrans(Tween.TransitionType.Sine)
                .SetEase(Tween.EaseType.Out);
            float hold = spanSeconds - LungeApproachSeconds - LungeReturnSeconds;
            if (hold > 0.01f)
            {
                tween.TweenInterval(hold);
            }
            tween.TweenProperty(sabre, "position", home, LungeReturnSeconds)
                .SetTrans(Tween.TransitionType.Sine)
                .SetEase(Tween.EaseType.InOut);
            Of(creature).LungeTween = tween;
        }
        catch
        {
            // 表现层失败不得影响战斗结算。
        }
    }

    /// <summary>取消当前攻击位移补间并把 Saber 立绘放回原位（不改变死亡补间：死亡时调用方随后自行设置倒下位置）。</summary>
    private static void CancelLunge(Creature? creature)
    {
        if (creature == null)
        {
            return;
        }
        try
        {
            State state = Of(creature);
            if (state.LungeTween != null)
            {
                try
                {
                    state.LungeTween.Kill();
                }
                catch
                {
                    // 补间已结束/已随节点销毁时忽略。
                }
                state.LungeTween = null;
            }
            Node2D? sabre = FindSaberNode(creature);
            Vector2 home = SaberSpine.HomePosition;
            if (sabre != null && GodotObject.IsInstanceValid(sabre) && sabre.Position != home)
            {
                sabre.Position = home;
            }
        }
        catch
        {
            // 节点销毁时忽略。
        }
    }

    /// <summary>测试状态输出：当前演出/事件计数摘要（仅供 artoria state 调试，不影响规则）。</summary>
    public static string Describe(Creature? creature)
    {
        if (creature == null)
        {
            return "-";
        }
        try
        {
            State s = Of(creature);
            return $"noble={s.PlayingNoble},clip={s.CurrentClip?.Spec.Clip ?? "-"},hitEvents={s.AttackHitEvents},events={s.EventsTotal},lastEvent={s.LastEventName},tokens={{n:{s.NobleToken},c:{s.ClipToken},s:{s.SequenceToken}}},nobleActive={_nobleActive}";
        }
        catch
        {
            return "ERR";
        }
    }
}
