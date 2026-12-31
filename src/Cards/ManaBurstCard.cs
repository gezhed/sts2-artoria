using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Artoria.Cards;

/// <summary>
/// 魔力放出（技能牌，1 费，罕见）。
/// 获得 1 点能量（游戏原生的能量）；本回合中每当阿尔托莉雅完成一次攻击，攻击结算后获得 1 点临时力量。
/// 临时力量持续至敌方回合结束。一次多段攻击只算“进行一次攻击”（按 AttackCommand 计），自动反击也会触发。
/// 强化（+）：每次攻击后获得的临时力量 1 -> 2。
/// 强化（++）：获得的能量 1 -> 2。
/// </summary>
public sealed class ManaBurstCard : ArtoriaCard
{
    protected override string ArtKey => "inflame";

    public ManaBurstCard() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new EnergyVar(1),
        new DynamicVar("TempStrength", 1m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "魔力放出"),
        ("description", "获得 {Energy:diff()} 点能量。本回合中，每当阿尔托莉雅进行一次攻击，攻击结算后获得 {TempStrength:diff()} 点临时力量。临时力量持续至敌方回合结束。\n{TierText}")
    };

    protected override string TierText => CurrentUpgradeLevel switch
    {
        0 => "强化（+）：每次攻击后获得的临时力量 +1。强化（++）：获得的能量 +1。",
        1 => "已强化一次（+）。强化（++）：获得的能量 +1。",
        _ => "已强化两次（++）。"
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);

        int perAttack = (int)DynamicVars["TempStrength"].BaseValue;
        // 每回合可重复打出叠加本回合的"攻击后获得临时力量"效果。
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
            DynamicVars.Energy.UpgradeValueBy(1m); // 1 -> 2
        }
    }
}
