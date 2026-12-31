using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace Artoria.Anim;

/// <summary>
/// 阿尔托莉雅动画表现层入口（纯表现，不参与任何伤害/反击/牌效数值与流程）。
/// 所有方法都是同步的、只切换 NCreature 的动画状态与 Saber 立绘的位移；不 await、不改 Creature/Power/卡牌状态。
/// 场景没有真实视觉节点（如 headless 或 TestMode）时安全地什么也不做。
/// </summary>
public static class ArtoriaAnim
{
    // CreatureAnimator 的触发名（已注册在 ArtoriaAnimator 中）
    public const string TriggerIdle = "Idle";
    public const string TriggerSpell = "ArtoriaSpell";         // spell
    public const string TriggerSpell02 = "ArtoriaSpell02";     // spell02
    public const string TriggerHeavy = "ArtoriaHeavy";         // fsm_attack_ex
    public const string TriggerNoble = "ArtoriaNoble";         // NP_actor
    public const string TriggerCounter = "ArtoriaCounter";     // attack_b -> spell02 -> spell
    public const string TriggerCounterEx = "ArtoriaCounterEx"; // attack_b -> spell02 -> spell -> fsm_attack_ex

    /// <summary>
    /// NP_actor 完整时长 17.5 秒（参考模组 saber.spine-json 中 NP_actor 的最大关键帧时间）。
    /// 宝具演出**完整播放**，不再提前截断；到完整时长后清除「演出中」标记并回到 stand。
    /// </summary>
    public const double NobleFullSeconds = 17.5;

    // ---- 攻击靠近敌人再回位（纯表现）----
    // FGO 的旧 Spine 动作本身不含位移（attack_b / fsm_attack_ex 的 root 骨骼位移为 0），
    // 而原版铁甲战士的「靠近后攻击」来自其自己的 Spine 动画位移；所以这里给 Saber 立绘加一段位移补间。
    // 时序以各动画的时长为基准：前冲 → 在敌人面前停留完成剑击 → 收招回到原位。
    private const string SaberNodeName = "ArtoriaSaberSpine";
    private const float LungeApproachSeconds = 0.22f;   // 前冲到位时间
    private const float LungeReturnSeconds = 0.42f;     // 收招回位时间
    private const float LungeStandOffPx = 165f;         // 停在敌人中心前方多少（逻辑像素，约等于两个立绘不重叠）
    private const float AttackLungeSpan = 2.00f;        // attack_b 总时长 1.90s：挥击在约 1.5s 完成，随后回位
    private const float HeavyLungeSpan = 2.95f;         // fsm_attack_ex 总时长 3.167s
    private const float Counter3LungeSpan = 5.70f;      // attack_b 1.90 + spell02 2.30 + spell 1.967 = 6.167s
    private const float Counter4LungeSpan = 8.85f;      // 上面 + fsm_attack_ex 3.167 = 9.334s

    private sealed class State
    {
        /// <summary>本场战斗中「风王结界++」的第二次强化已生效（纯表现标记：反击动画追加第四击）。</summary>
        public bool WindBlessed;

        /// <summary>宝具演出播放中：让 AttackCommand 的默认攻击动画不覆盖它。</summary>
        public bool PlayingNoble;

        /// <summary>宝具演出的编号：每次重新播放/被打断都会增加，旧计时器到点后不会误清新演出的标记。</summary>
        public int NobleToken;

        /// <summary>下一次 Attack 触发改用强力剑击（fsm_attack_ex）的截止时刻（毫秒）；0 表示无。</summary>
        public ulong HeavyUntilMs;

        /// <summary>当前攻击位移补间（纯表现）；同一时刻只保留一个。</summary>
        public Tween? LungeTween;

        /// <summary>本次攻击的目标（由攻击牌 OnPlay 在 AttackCommand 前设置；用于决定冲向哪个敌人）。</summary>
        public Creature? PendingTarget;

        /// <summary>PendingTarget 的有效期（毫秒）。</summary>
        public ulong PendingTargetUntilMs;
    }

    private static readonly ConditionalWeakTable<Creature, State> States = new ConditionalWeakTable<Creature, State>();

    private static State Of(Creature creature) => States.GetValue(creature, _ => new State());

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

    // ---- 供卡牌 OnPlay 调用的表现层入口 ----

    /// <summary>魔力放出 / 直感 / 骑士的挑战 / 反击架势 / 骑士王的迎击：举剑、蓄力、应战（spell）。</summary>
    public static void PlaySpell(Creature? creature)
    {
        CancelLunge(creature);
        Play(creature, TriggerSpell);
    }

    /// <summary>风王结界 / 王之守护 / 不动如山 / 防御：守护与格挡姿态（spell02）。</summary>
    public static void PlaySpell02(Creature? creature)
    {
        CancelLunge(creature);
        Play(creature, TriggerSpell02);
    }

    /// <summary>
    /// 在 AttackCommand 触发 Attack 动画前调用：记录本次攻击选择的目标（敌人），
    /// 供攻击时的位移补间决定冲向哪个敌人；未设置或已过期时退回「最近的存活敌人」。
    /// 纯表现，不改变伤害目标、数值与结算。
    /// </summary>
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

    /// <summary>风王铁槌：让紧随其后的 AttackCommand 的「Attack」触发改用 fsm_attack_ex（有力量感的终结剑击）。</summary>
    public static void RequestHeavyAttack(Creature? creature)
    {
        if (creature == null)
        {
            return;
        }
        Of(creature).HeavyUntilMs = Time.GetTicksMsec() + 1500;
    }

    /// <summary>风王结界第二次强化（++）已打出：本场战斗内反击画面追加第四击（只影响表现）。</summary>
    public static void NotifyWindBlessing(Creature? creature)
    {
        if (creature != null)
        {
            Of(creature).WindBlessed = true;
        }
    }

    /// <summary>
    /// Excalibur：完整播放 NP_actor（宝具解放演出，17.5 秒）。
    /// 期间忽略 AttackCommand 的默认攻击动画（不让后续普通攻击打断演出）；演出完整播完后由动画状态机自然回到 stand。
    /// 若被受击/死亡/其它技能动画打断，NotifyExternalTrigger 会清除「演出中」标记。
    /// </summary>
    public static void PlayNoble(Creature? creature)
    {
        if (creature == null)
        {
            return;
        }
        try
        {
            NCreature? node = creature.GetCreatureNode();
            if (node == null)
            {
                return;
            }
            State state = Of(creature);
            CancelLunge(creature);
            state.PlayingNoble = true;
            int token = ++state.NobleToken;
            node.SetAnimationTrigger(TriggerNoble);
            SceneTree? tree = node.GetTree();
            if (tree == null)
            {
                state.PlayingNoble = false;
                return;
            }
            // 完整演出（17.5 秒）结束后清除「演出中」标记并回到 stand 待机循环。
            // 不再使用旧的 2.4 秒截断：NP_actor 的后续动作（举剑蓄力 → 后倾解放 → 收招）会完整播放。
            SceneTreeTimer timer = tree.CreateTimer(NobleFullSeconds);
            timer.Timeout += () =>
            {
                try
                {
                    if (state.NobleToken != token)
                    {
                        return; // 演出已被受击/死亡/其它动作打断，或已开始新一次宝具演出。
                    }
                    state.PlayingNoble = false;
                    if (GodotObject.IsInstanceValid(node) && node.IsInsideTree())
                    {
                        node.SetAnimationTrigger(TriggerIdle);
                    }
                }
                catch
                {
                    // 忽略计时器回调时的状态异常。
                }
            };
        }
        catch
        {
            // 表现层失败不得影响战斗结算。
        }
    }

    /// <summary>
    /// 一次实际反击完成后的剑技表现：三连击；风王结界++ 已生效时追加第四击（四连击）。纯表现，不计入任何触发次数。
    /// target 为这次反击实际打到的敌人（集火目标或攻击者），立绘在整段剑技期间靠近该敌人，收招时回到原位。
    /// </summary>
    public static void PlayCounter(Creature? creature, Creature? target = null)
    {
        if (creature == null)
        {
            return;
        }
        State state = Of(creature);
        bool ex = state.WindBlessed;
        Creature? tgt = target ?? ResolveAttackTarget(creature, state);
        BeginLunge(creature, tgt, ex ? Counter4LungeSpan : Counter3LungeSpan);
        Play(creature, ex ? TriggerCounterEx : TriggerCounter);
    }

    /// <summary>反击架势++ 回合结束的终结伤害表现（fsm_attack_ex），靠近最近的存活敌人施放。</summary>
    public static void PlayCounterFinish(Creature? creature)
    {
        if (creature == null)
        {
            return;
        }
        State state = Of(creature);
        Creature? target = ResolveAttackTarget(creature, state);
        BeginLunge(creature, target, HeavyLungeSpan);
        Play(creature, TriggerHeavy);
    }

    /// <summary>
    /// 由 ArtoriaDeathPatch 在每次 NCreature.SetAnimationTrigger 之后调用：
    /// 遇到非攻击型触发（Idle/Hit/Dead/Revive/Cast/PowerUp/自定义技能等）时取消攻击位移并把立绘归位，
    /// 同时清除宝具「演出中」标记；攻击型触发（Attack / 反击 / 重击）的位移由对应的动画分支或 PlayCounter 自己启动。
    /// 只对挂载了 Saber Spine 的角色生效。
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
            if (trigger == "Attack" || trigger == TriggerCounter || trigger == TriggerCounterEx || trigger == TriggerHeavy)
            {
                // 攻击类：位移在动画状态机条件分支或 PlayCounter/PlayCounterFinish 中启动，此处不动。
                return;
            }
            State state = Of(creature);
            if (trigger == TriggerNoble)
            {
                // 宝具演出刚开始：PlayingNoble 已由 PlayNoble 设置，保留标记，仅确保不在位移途中。
                CancelLunge(creature);
                return;
            }
            // 其他任何触发都会替换/打断当前动画：取消宝具标记与残留位移。
            state.NobleToken++;
            state.PlayingNoble = false;
            CancelLunge(creature);
        }
        catch
        {
            // 表现层异常不得影响战斗流程。
        }
    }

    // ---- 供 ArtoriaAnimator 的条件分支使用 ----

    internal static bool IsPlayingNoble(Creature creature) => Of(creature).PlayingNoble;

    /// <summary>Attack 触发：若本次是风王铁槌（记录了强力剑击请求）则改用 fsm_attack_ex 并靠近目标；返回 true 表示选这个分支。</summary>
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
        BeginAttackLunge(creature, heavy: true);
        return true;
    }

    /// <summary>Attack 触发（默认 attack_b）：宝具演出期间返回 false（不覆盖宝具）；否则靠近目标后播放普通剑击。</summary>
    internal static bool TryDefaultAttack(Creature creature)
    {
        State state = Of(creature);
        if (state.PlayingNoble)
        {
            return false;
        }
        BeginAttackLunge(creature, heavy: false);
        return true;
    }

    private static void BeginAttackLunge(Creature creature, bool heavy)
    {
        State state = Of(creature);
        Creature? target = ResolveAttackTarget(creature, state);
        BeginLunge(creature, target, heavy ? HeavyLungeSpan : AttackLungeSpan);
    }

    // ---- 位移实现（纯表现）----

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

    /// <summary>
    /// 决定这次攻击该靠近哪个敌人：优先用攻击牌通过 SetAttackTarget 记录的目标（仍存活且未过期），
    /// 否则取距离阿尔托莉雅最近的存活敌人。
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
            tween.TweenProperty(sabre, "position", localDelta, LungeApproachSeconds)
                .SetTrans(Tween.TransitionType.Sine)
                .SetEase(Tween.EaseType.Out);
            float hold = spanSeconds - LungeApproachSeconds - LungeReturnSeconds;
            if (hold > 0.01f)
            {
                tween.TweenInterval(hold);
            }
            tween.TweenProperty(sabre, "position", Vector2.Zero, LungeReturnSeconds)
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
            if (sabre != null && GodotObject.IsInstanceValid(sabre) && sabre.Position != Vector2.Zero)
            {
                sabre.Position = Vector2.Zero;
            }
        }
        catch
        {
            // 节点销毁时忽略。
        }
    }
}
