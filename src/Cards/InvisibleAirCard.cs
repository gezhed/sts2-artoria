using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Cards;

/// <summary>
/// 风王结界（能力牌，1 费，稀有；++ 移除消耗）。
/// 获得 1 点敏捷；获得 6 点格挡；将一张「风王铁槌」加入抽牌堆。
/// 同时施加战斗内持续状态 InvisibleAirPower，记录风王结界的反击模式（真实战斗机制，不再用动画标记）：
///  · 未强化：每组反击 1 次独立攻击（普通单剑）；
///  · +：每组反击 3 次独立攻击（三连剑击动画）；
///  · ++：每组反击 4 次独立攻击（三连剑击 + 第四击收尾动画），并移除消耗。
/// 强化（+）：格挡 +3（6 -> 9），反击模式变为三连击。
/// 强化（++）：额外获得 1 点敏捷（共 2 点）；生成的风王铁槌自带一次强化（+）；反击模式变为四连击；移除消耗（本牌打出后不进入消耗堆）。
/// </summary>
public sealed class InvisibleAirCard : ArtoriaCard
{
    protected override string ArtKey => "shrug_it_off";

    public InvisibleAirCard() : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new BlockVar(6m, ValueProp.Move),
        new DynamicVar("Dexterity", 1m),
        new DynamicVar("GeneratedLevel", 0m),
        new DynamicVar("CounterHits", 1m)
    };

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        new CardKeyword[] { CardKeyword.Exhaust };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "风王结界"),
        ("description", "获得 {Dexterity:diff()} 点敏捷和 {Block:diff()} 点格挡。将一张「风王铁槌」加入抽牌堆底。\n本场战斗中，你的每组反击改为造成 {CounterHits:diff()} 次独立攻击伤害。{LevelNote}")
    };

    /// <summary>++ 生成的风王铁槌自带一次强化（+），只有 ++ 的卡面写出这一已生效的机制。</summary>
    protected override string LevelNote => CurrentUpgradeLevel >= 2 ? "生成的「风王铁槌」获得一次强化。" : "";

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：风压展开 / 守护姿态（spell02）。反击模式由 InvisibleAirPower 承载，不用动画标记决定机制。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        var me = Owner.Creature;
        var combatState = me.CombatState;
        if (combatState == null)
        {
            return;
        }

        // 风王结界的反击模式：本场战斗内持续生效；多次打出时取最高强化等级（基础 1 击 / + 3 击 / ++ 4 击）。
        int level = InvisibleAirPower.LevelForCardUpgrade(CurrentUpgradeLevel);
        await PowerCmd.Apply<InvisibleAirPower>(choiceContext, me, 1m, me, this, true);
        InvisibleAirPower? air = me.Powers.OfType<InvisibleAirPower>().FirstOrDefault();
        if (air != null && level > air.BestLevel)
        {
            air.BestLevel = level;
        }

        // 先获得格挡，再获得敏捷：本张牌给的 6 点格挡不受自身新获得的敏捷影响。
        await CreatureCmd.GainBlock(me, DynamicVars.Block, cardPlay, false);
        await PowerCmd.Apply<DexterityPower>(choiceContext, me, DynamicVars["Dexterity"].BaseValue, me, this);

        // 生成一张风王铁槌加入抽牌堆（不是复制现有牌；每次打出只生成一张）。
        CardModel generated = combatState.CreateCard<StrikeAirCard>(Owner);
        int generatedLevel = (int)DynamicVars["GeneratedLevel"].BaseValue;
        for (int i = 0; i < generatedLevel && generated.IsUpgradable; i++)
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
            DynamicVars["CounterHits"].UpgradeValueBy(2m); // 1 -> 3（每组三连击）
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["Dexterity"].UpgradeValueBy(1m); // 1 -> 2
            DynamicVars["GeneratedLevel"].UpgradeValueBy(1m); // 生成的风王铁槌 +1
            DynamicVars["CounterHits"].UpgradeValueBy(1m); // 3 -> 4（三连击 + 第四击收尾）
            RemoveKeyword(CardKeyword.Exhaust); // ++ 移除消耗
        }
    }
}
