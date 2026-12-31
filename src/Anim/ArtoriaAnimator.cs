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
///  - Attack → attack_b → stand；风王铁槌等 RequestHeavyAttack 时改用 fsm_attack_ex → stand（兜底分支）
///  - Cast → spell → stand；PowerUp → spell02 → stand（原版通用触发）
///  - 自定义触发：ArtoriaSpell / ArtoriaSpell02 / ArtoriaHeavy / ArtoriaNoble
/// 说明：普通攻击/风王铁槌/反击/宝具由 ArtoriaAnim 直接驱动 Spine 动画并按命中时点结算（可等待，见 ArtoriaClips/CounterPhase）；
/// 这里的分支只服务非攻击技能牌的同步表现，以及别处直接触发 Attack 时的兜底。宝具期间条件返回 false，不覆盖 NP_actor。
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
        var heavy = new AnimState(SaberSpine.Heavy);
        heavy.AddNextState(idle);
        var spell = new AnimState(SaberSpine.SpellName);
        spell.AddNextState(idle);
        var spell02 = new AnimState(SaberSpine.Spell02Name);
        spell02.AddNextState(idle);
        var noble = new AnimState(SaberSpine.Noble);
        noble.AddNextState(idle);
        var dead = new AnimState(SaberSpine.Hurt); // 无后继：受伤姿势定格（无 die 动画时的替代）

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
        return animator;
    }
}
