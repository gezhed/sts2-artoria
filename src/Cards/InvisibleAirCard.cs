using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Cards;

/// <summary>
/// 风王结界（能力牌，1 费，罕见）。
/// 获得 1 点敏捷；获得 6 点格挡；将一张「风王铁槌」加入抽牌堆；消耗。
/// 强化（+）：格挡 +3（6 -> 9）。
/// 强化（++）：额外获得 1 点敏捷（共 2 点）；生成的风王铁槌自带一次强化（+）。
/// </summary>
public sealed class InvisibleAirCard : ArtoriaCard
{
    protected override string ArtKey => "shrug_it_off";

    public InvisibleAirCard() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new BlockVar(6m, ValueProp.Move),
        new DynamicVar("Dexterity", 1m),
        new DynamicVar("GeneratedLevel", 0m)
    };

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        new CardKeyword[] { CardKeyword.Exhaust };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "风王结界"),
        ("description", "获得 {Dexterity:diff()} 点敏捷和 {Block:diff()} 点格挡。将一张「风王铁槌」加入抽牌堆。{LevelNote}")
    };

    /// <summary>++ 生成的风王铁槌自带一次强化（+），只有 ++ 的卡面写出这一已生效的机制。</summary>
    protected override string LevelNote => CurrentUpgradeLevel >= 2 ? "生成的「风王铁槌」获得一次强化。" : "";

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：风压展开 / 守护姿态（spell02）。
        // ++ 的第二次强化已生效时，记一个纯表现标记：之后的反击剑技动画追加第四击（不改变任何数值或触发次数）。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        if (CurrentUpgradeLevel >= 2)
        {
            ArtoriaAnim.NotifyWindBlessing(Owner.Creature);
        }
        var me = Owner.Creature;
        var combatState = me.CombatState;
        if (combatState == null)
        {
            return;
        }

        // 先获得格挡，再获得敏捷：本张牌给的 6 点格挡不受自身新获得的敏捷影响。
        await CreatureCmd.GainBlock(me, DynamicVars.Block, cardPlay, false);
        await PowerCmd.Apply<DexterityPower>(choiceContext, me, DynamicVars["Dexterity"].BaseValue, me, this);

        // 生成一张风王铁槌加入抽牌堆（不是复制现有牌；每次打出只生成一张，且本牌消耗，不会无限循环）。
        CardModel generated = combatState.CreateCard<StrikeAirCard>(Owner);
        int level = (int)DynamicVars["GeneratedLevel"].BaseValue;
        for (int i = 0; i < level && generated.IsUpgradable; i++)
        {
            generated.UpgradeInternal();
            generated.FinalizeUpgradeInternal();
        }
        await CardPileCmd.AddGeneratedCardToCombat(generated, PileType.Draw, Owner, CardPilePosition.Bottom);
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars.Block.UpgradeValueBy(3m); // 6 -> 9
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["Dexterity"].UpgradeValueBy(1m); // 1 -> 2
            DynamicVars["GeneratedLevel"].UpgradeValueBy(1m); // 生成的风王铁槌 +1
        }
    }
}
