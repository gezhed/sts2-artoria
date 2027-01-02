using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Cards;

/// <summary>
/// 王之宣言（攻击牌，1 费，罕见；目标一名敌人；不消耗）。
///  · 造成 7 点伤害，获得 1 点力量。
///  · 伤害走原版 DamageCmd.Attack（FromCard(this, cardPlay)）：正常受力量、易伤等攻击修正。
///  · 造成伤害后由本牌直接施加原版 StrengthPower（cardSource = 本牌）：不依赖命中或造成实际生命伤害，
///    即使伤害被完全格挡也照常获得力量。
///  · 「人理的守护者」按现有规则结算：基础 1 点辉光；实际造成生命伤害则无「未造成伤害」奖励；
///    给予增益（力量，Buff Power）再额外 +1。
///  · 不额外加入易伤、虚弱或其他未要求的效果。
///  · 强化（+）：伤害 7 → 10（力量保持 1）。
///  · 强化（++）：力量 1 → 2（伤害保持 10）。
/// </summary>
public sealed class KingsDeclarationCard : ArtoriaCard
{
    protected override string ArtKey => "pommel_strike";

    public KingsDeclarationCard() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(7m, ValueProp.Move),
        new PowerVar<StrengthPower>(1m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "王之宣言"),
        ("description", "造成 {Damage:diff()} 点伤害，获得 {StrengthPower:diff()} 点力量。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var me = Owner.Creature;
        var target = cardPlay.Target;
        if (target == null)
        {
            return;
        }
        decimal baseDamage = DynamicVars.Damage.BaseValue;
        decimal strength = DynamicVars["StrengthPower"].BaseValue;
        // 复用阿尔托莉雅普通剑击动画：命中帧先结算一次原版攻击，再施加原版力量。
        await ArtoriaAnim.PerformAttackAsync(me, target, heavy: false, onHit: async () =>
        {
            if (baseDamage > 0m)
            {
                await DamageCmd.Attack(baseDamage)
                    .FromCard(this, cardPlay)
                    .WithNoAttackerAnim()
                    .Targeting(target)
                    .Execute(choiceContext);
            }
            // 力量独立于命中/实际生命伤害结果：无论是否完全格挡，伤害结算后照常获得。
            if (strength > 0m && me.IsAlive)
            {
                await PowerCmd.Apply<StrengthPower>(choiceContext, me, strength, me, this);
            }
        });
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars.Damage.UpgradeValueBy(3m); // + ：伤害 7 -> 10（力量保持 1）
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["StrengthPower"].UpgradeValueBy(1m); // ++ ：力量 1 -> 2（伤害保持 10）
        }
    }
}
