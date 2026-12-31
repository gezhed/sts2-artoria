using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Artoria.Cards;

/// <summary>
/// 魔力放出（技能牌，0 费，罕见）。
/// 打出后不再获得/返还能量（旧版「1 费、打出返还 1 点能量」的抵消式设计已移除；费用 0、无 EnergyVar/GainEnergy）。
/// 本回合中每当阿尔托莉雅完成一次攻击，在攻击结算后获得临时力量：
///  · 主动攻击：整次 AttackCommand 结束后触发一次（多段攻击只一次）；
///  · 反击：统一反击阶段中每一击命中结算后触发一次（三连击/四连击各击均可获得，后续击立即吃到新力量）。
/// 临时力量持续至整个敌方回合与随后的反击阶段结束，阶段末尾统一移除并扣回力量。
/// 强化（+）：每次攻击后获得的临时力量 1 -> 2。
/// 强化（++）：每次攻击后获得的临时力量 2 -> 3（旧版 ++ 的能量收益随 0 费化一起移除）。
/// </summary>
public sealed class ManaBurstCard : ArtoriaCard
{
    protected override string ArtKey => "inflame";

    public ManaBurstCard() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("TempStrength", 1m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "魔力放出"),
        ("description", "本回合中，每当你攻击后，获得 {TempStrength:diff()} 点临时力量，持续至反击阶段结束。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：魔力强化 / 举剑蓄力（spell）；不影响下方数值。
        ArtoriaAnim.PlaySpell(Owner.Creature);
        int perAttack = (int)DynamicVars["TempStrength"].BaseValue;
        // 每回合可重复打出叠加本回合的"攻击后获得临时力量"效果。费用为 0、不返还能量、不产生额外能量收益。
        await PowerCmd.Apply<ManaBurstAuraPower>(choiceContext, Owner.Creature, perAttack, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars["TempStrength"].UpgradeValueBy(1m); // 1 -> 2
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["TempStrength"].UpgradeValueBy(1m); // 2 -> 3
        }
    }
}
