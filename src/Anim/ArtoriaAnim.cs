using System;
using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace Artoria.Anim;

/// <summary>
/// 阿尔托莉雅动画表现层入口（纯表现，不参与任何伤害/反击/牌效数值与流程）。
/// 所有方法都是同步的、只切换 NCreature 的动画状态；不 await、不改 Creature/Power/卡牌状态。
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

    /// <summary>NP_actor 完整约 17.5 秒：战斗中只展示开头约 2.4 秒，然后回到 stand，避免长时间占用表现。</summary>
    public const double NoblePreviewSeconds = 2.4;

    private sealed class State
    {
        /// <summary>本场战斗中「风王结界++」的第二次强化已生效（纯表现标记：反击动画追加第四击）。</summary>
        public bool WindBlessed;

        /// <summary>宝具演出播放中：让 AttackCommand 的默认攻击动画不覆盖它。</summary>
        public bool PlayingNoble;

        /// <summary>下一次 Attack 触发改用强力剑击（fsm_attack_ex）的截止时刻（毫秒）；0 表示无。</summary>
        public ulong HeavyUntilMs;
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
    public static void PlaySpell(Creature? creature) => Play(creature, TriggerSpell);

    /// <summary>风王结界 / 王之守护 / 不动如山 / 防御：守护与格挡姿态（spell02）。</summary>
    public static void PlaySpell02(Creature? creature) => Play(creature, TriggerSpell02);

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

    /// <summary>Excalibur：播放 NP_actor（宝具解放），约 2.4 秒后切回 stand；期间忽略 AttackCommand 的默认攻击动画。</summary>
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
            state.PlayingNoble = true;
            node.SetAnimationTrigger(TriggerNoble);
            SceneTree? tree = node.GetTree();
            if (tree == null)
            {
                state.PlayingNoble = false;
                return;
            }
            SceneTreeTimer timer = tree.CreateTimer(NoblePreviewSeconds);
            timer.Timeout += () =>
            {
                try
                {
                    state.PlayingNoble = false;
                    if (GodotObject.IsInstanceValid(node) && node.IsInsideTree())
                    {
                        node.SetAnimationTrigger(TriggerIdle);
                    }
                }
                catch
                {
                    // 节点销毁时忽略。
                }
            };
        }
        catch
        {
            // 表现层失败不得影响战斗结算。
        }
    }

    /// <summary>一次实际反击完成后的剑技表现：三连击；风王结界++ 已生效时追加第四击（四连击）。纯表现，不计入任何触发次数。</summary>
    public static void PlayCounter(Creature? creature)
    {
        if (creature == null)
        {
            return;
        }
        State state = Of(creature);
        Play(creature, state.WindBlessed ? TriggerCounterEx : TriggerCounter);
    }

    /// <summary>反击架势++ 回合结束的终结伤害表现（fsm_attack_ex）。</summary>
    public static void PlayCounterFinish(Creature? creature) => Play(creature, TriggerHeavy);

    // ---- 供 ArtoriaAnimator 的条件分支使用 ----

    internal static bool IsPlayingNoble(Creature creature) => Of(creature).PlayingNoble;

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
        return true;
    }
}
