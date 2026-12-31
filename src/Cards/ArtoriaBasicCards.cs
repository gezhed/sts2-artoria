using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Cards;

/// <summary>阿尔托莉雅的基础攻击牌「打击」：6 伤害；+ 为 9；++ 为 12。</summary>
public sealed class StrikeArtoria : ArtoriaCard
{
    protected override string ArtKey => "strikeironclad";

    public StrikeArtoria() : base(1, CardType.Attack, CardRarity.Basic, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new DamageVar(6m, ValueProp.Move) };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "打击"),
        ("description", "造成 {Damage:diff()} 点伤害。")
    };

    protected override string TierText => CurrentUpgradeLevel switch
    {
        0 => "强化（+）：伤害 +3。强化（++）：伤害再 +3。",
        1 => "已强化一次（+）。强化（++）：伤害再 +3。",
        _ => "已强化两次（++）。"
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null)
        {
            return;
        }
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars.Damage.UpgradeValueBy(3m);
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars.Damage.UpgradeValueBy(3m);
        }
    }
}

/// <summary>阿尔托莉雅的基础防御牌「防御」：5 格挡；+ 为 8；++ 为 11。</summary>
public sealed class DefendArtoria : ArtoriaCard
{
    protected override string ArtKey => "defendironclad";

    public DefendArtoria() : base(1, CardType.Skill, CardRarity.Basic, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new BlockVar(5m, ValueProp.Move) };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "防御"),
        ("description", "获得 {Block:diff()} 点格挡。")
    };

    protected override string TierText => CurrentUpgradeLevel switch
    {
        0 => "强化（+）：格挡 +3。强化（++）：格挡再 +3。",
        1 => "已强化一次（+）。强化（++）：格挡再 +3。",
        _ => "已强化两次（++）。"
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay, false);
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars.Block.UpgradeValueBy(3m);
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars.Block.UpgradeValueBy(3m);
        }
    }
}
