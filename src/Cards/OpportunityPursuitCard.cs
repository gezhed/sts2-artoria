using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Cards;

/// <summary>
/// 乘胜追击（攻击牌，1 费，罕见；不消耗；单体目标）。
/// 造成基础伤害；若目标在上一个反击阶段中实际受到过你的反击生命伤害（CounterPhase.LastCounterTargets），
/// 则基础伤害与条件额外伤害合并为同一次 AttackCommand 伤害结算，随后施加对应层数的原版易伤。
///  · 基础：7 +（条件 7）伤害，易伤 1 层；
///  · +：9 +（条件 7）伤害，易伤 1 层；
///  · ++：9 +（条件 9）伤害，易伤 2 层。
/// 受击目标历史只记录 ResolveRequestAsync 中真正造成未格挡生命伤害的每组实际目标（集火后目标、不含架势 ++ 终结伤害）。
/// </summary>
public sealed class OpportunityPursuitCard : ArtoriaCard
{
    protected override string ArtKey => "pommel_strike";

    public OpportunityPursuitCard() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(7m, ValueProp.Move),
        new DynamicVar("BonusDamage", 7m),
        new DynamicVar("Vulnerable", 1m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "乘胜追击"),
        ("description", "造成 {Damage:diff()} 点伤害。若目标在上一个反击阶段中受到过你的反击造成的未被格挡伤害，则额外造成 {BonusDamage:diff()} 点伤害，并施加 {Vulnerable:diff()} 层易伤。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var me = Owner.Creature;
        Creature? target = cardPlay.Target;
        if (target == null)
        {
            return;
        }

        // 是否命中过上一个反击阶段：在开始本次攻击之前读取一次结果，之后不再改变。
        bool exposed = CounterPhase.WasTargetHitInLastCounterPhase(me, target);
        int baseDamage = (int)DynamicVars.Damage.BaseValue;
        int bonusDamage = exposed ? (int)DynamicVars["BonusDamage"].BaseValue : 0;
        int vulnerable = exposed ? (int)DynamicVars["Vulnerable"].BaseValue : 0;
        // 基础伤害 + 条件额外伤害合并为一次攻击伤害（不是两次独立 AttackCommand）；正常吃力量、易伤等原版修正。
        int damage = baseDamage + bonusDamage;

        await ArtoriaAnim.PerformAttackAsync(me, target, heavy: false, onHit: async () =>
        {
            if (damage > 0)
            {
                await DamageCmd.Attack((decimal)damage)
                    .FromCard(this, cardPlay)
                    .WithNoAttackerAnim()
                    .Targeting(target)
                    .Execute(choiceContext);
            }
            // 伤害结算之后再施加原版易伤（不会反过来放大本次合并伤害）；未被记录命中过则不施加。
            if (exposed && vulnerable > 0 && target.IsAlive)
            {
                await PowerCmd.Apply<VulnerablePower>(choiceContext, target, (decimal)vulnerable, me, this);
            }
        });
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars.Damage.UpgradeValueBy(2m); // 7 -> 9
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["BonusDamage"].UpgradeValueBy(2m); // 7 -> 9
            DynamicVars["Vulnerable"].UpgradeValueBy(1m); // 1 -> 2
        }
    }
}
