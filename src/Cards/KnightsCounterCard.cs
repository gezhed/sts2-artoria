using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Cards;

/// <summary>
/// 狮心反击（能力牌，1 费，罕见）。
/// 获得格挡；本场战斗中每当阿尔托莉雅受到敌人攻击，在该次攻击结算后对攻击者进行反击。
/// 每个敌人每回合最多触发 3 组反击（与王之守护共享上限，由 CounterPower 统一计数）。
/// 完全格挡该次攻击伤害时反击伤害额外提高。
/// </summary>
public sealed class KnightsCounterCard : ArtoriaCard
{
    protected override string ArtKey => "flame_barrier"; // 占位，见下方资源覆写

    public KnightsCounterCard() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new BlockVar(6m, ValueProp.Move),
        new DynamicVar("CounterDamage", 2m),
        new DynamicVar("FullBlockBonus", 2m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "狮心反击"),
        ("description", "获得 {Block:diff()} 点格挡。\n本场战斗中，你受到敌人攻击后，会在敌方回合结束时的反击阶段对攻击者造成 {CounterDamage:diff()} 点反击伤害。完全格挡该次攻击时，这组反击的每次攻击伤害额外增加 {FullBlockBonus:diff()} 点。\n每名敌人每回合最多触发 3 组反击。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：举剑进入应战/反击架势（spell）；不影响下方数值与 Power。
        ArtoriaAnim.PlaySpell(Owner.Creature);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay, false);

        int counterDamage = (int)DynamicVars["CounterDamage"].BaseValue;
        int bonus = (int)DynamicVars["FullBlockBonus"].BaseValue;

        await PowerCmd.Apply<CounterPower>(choiceContext, Owner.Creature, counterDamage, Owner.Creature, this);
        CounterPower? power = Owner.Creature.Powers.OfType<CounterPower>().FirstOrDefault();
        if (power != null)
        {
            power.SelfRetaliateEnabled = true;
            if (bonus > power.FullBlockBonus)
            {
                power.FullBlockBonus = bonus;
            }
        }
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars.Block.UpgradeValueBy(3m);
            DynamicVars["CounterDamage"].UpgradeValueBy(1m);
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars.Block.UpgradeValueBy(3m);
            DynamicVars["FullBlockBonus"].UpgradeValueBy(1m);
        }
    }
}
