using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace Artoria.Anim;

/// <summary>
/// 用原版 CreatureAnimator / AnimState 状态机驱动 Saber Spine 动画（沿用现有动画播放框架，不重写）。
/// 由 ArtoriaCharacter.GenerateAnimator 返回：
///  - Idle / Relaxed / Revive → stand（循环）
///  - Hit → hurt → stand
///  - Dead → hurt 停在最后一帧（Saber 没有 die 动画；见 README 说明）
///  - Attack → attack_b → stand；风王铁槌等 RequestHeavyAttack 时改用 fsm_attack_ex → stand
///  - Cast → spell → stand；PowerUp → spell02 → stand（原版通用触发）
///  - 自定义触发：ArtoriaSpell / ArtoriaSpell02 / ArtoriaHeavy / ArtoriaNoble / ArtoriaCounter / ArtoriaCounterEx
/// 动画只负责显示：所有触发都由现有卡牌/反击/伤害流程同步调用，不 await、不产生伤害或额外反击事件。
/// </summary>
internal static class ArtoriaAnimator
{
    public static CreatureAnimator Create(MegaSprite originalController, Creature creature)
    {
        MegaSprite controller = originalController;
        MegaSprite? sabre = SaberSpine.Attach(originalController);
        if (sabre != null)
        {
            controller = sabre;
        }

        var idle = new AnimState(SaberSpine.Idle, isLooping: true);
        var hurt = new AnimState(SaberSpine.Hurt);
        hurt.AddNextState(idle);
        var attack = new AnimState(SaberSpine.Attack);
        attack.AddNextState(idle);
        var heavy = new AnimState(SaberSpine.AttackEx);
        heavy.AddNextState(idle);
        var spell = new AnimState(SaberSpine.Spell);
        spell.AddNextState(idle);
        var spell02 = new AnimState(SaberSpine.Spell02);
        spell02.AddNextState(idle);
        var noble = new AnimState(SaberSpine.Noble);
        noble.AddNextState(idle);
        var dead = new AnimState(SaberSpine.Hurt); // 无后继：受伤姿势定格（无 die 动画时的替代）

        // 反击剑技：三连击 = attack_b → spell02 → spell；四连击 = + fsm_attack_ex（仅风王结界++ 已生效时）。
        AnimState counter3 = Chain(idle, SaberSpine.Attack, SaberSpine.Spell02, SaberSpine.Spell);
        AnimState counter4 = Chain(idle, SaberSpine.Attack, SaberSpine.Spell02, SaberSpine.Spell, SaberSpine.AttackEx);

        var animator = new CreatureAnimator(idle, controller);
        animator.AddAnyState("Idle", idle);
        animator.AddAnyState("Relaxed", idle);
        animator.AddAnyState("Revive", idle);
        animator.AddAnyState("Hit", hurt);
        animator.AddAnyState("Dead", dead);
        // Attack：宝具演出期间不覆盖动画；优先消耗「强力剑击」请求，否则默认 attack_b。
        // 两个条件分支在命中时都会启动「靠近目标再回原位」的纯表现位移（见 ArtoriaAnim.BeginAttackLunge）。
        animator.AddAnyState("Attack", heavy, () => ArtoriaAnim.ConsumeHeavyAttack(creature));
        animator.AddAnyState("Attack", attack, () => ArtoriaAnim.TryDefaultAttack(creature));
        animator.AddAnyState("Cast", spell);
        animator.AddAnyState("PowerUp", spell02);
        animator.AddAnyState(ArtoriaAnim.TriggerSpell, spell);
        animator.AddAnyState(ArtoriaAnim.TriggerSpell02, spell02);
        animator.AddAnyState(ArtoriaAnim.TriggerHeavy, heavy);
        animator.AddAnyState(ArtoriaAnim.TriggerNoble, noble);
        animator.AddAnyState(ArtoriaAnim.TriggerCounter, counter3);
        animator.AddAnyState(ArtoriaAnim.TriggerCounterEx, counter4);
        return animator;
    }

    /// <summary>建立一段按顺序播放、结束后回到 stand 的动画链（由原版 AnimState.AddNextState / CreatureAnimator 排队播放）。</summary>
    private static AnimState Chain(AnimState idle, params string[] clips)
    {
        AnimState first = new AnimState(clips[0]);
        AnimState previous = first;
        for (int i = 1; i < clips.Length; i++)
        {
            var next = new AnimState(clips[i]);
            previous.AddNextState(next);
            previous = next;
        }
        previous.AddNextState(idle);
        return first;
    }
}
