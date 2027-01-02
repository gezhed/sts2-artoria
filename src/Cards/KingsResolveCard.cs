using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Artoria.Cards;

/// <summary>
/// 王者的决意（技能牌，1 费，罕见；目标自己；不消耗）。
///  · 抽 2 张牌；如果当前力量至少为 5 点，额外抽 1 张牌。
///  · 力量用原版 Creature.GetPowerAmount&lt;StrengthPower&gt;() 在打出时读取一次；不建立持续效果，也不修改力量。
///  · 抽牌走原版 CardPileCmd.Draw（遵守抽牌堆/弃牌堆洗牌与手牌上限等原版抽牌规则）。
///  · 强化（+）：基础抽牌 2 → 3（条件额外抽 1 张牌仍然保留）。
///  · 强化（++）：基础抽牌保持 3，额外抽牌的力量要求由 5 点降低至 3 点。
/// </summary>
public sealed class KingsResolveCard : ArtoriaCard
{
    protected override string ArtKey => "second_wind";

    public KingsResolveCard() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Draw", 2m),
        new DynamicVar("StrengthThreshold", 5m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "王者的决意"),
        ("description", "抽 {Draw:diff()} 张牌。如果当前力量至少为 {StrengthThreshold:diff()} 点，额外抽 1 张牌。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：坚定决意（spell02）；不影响下方原版力量读取/抽牌逻辑。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        Creature me = Owner.Creature;
        int draw = Math.Max(0, (int)DynamicVars["Draw"].BaseValue);
        int threshold = (int)DynamicVars["StrengthThreshold"].BaseValue;
        int strength = me.GetPowerAmount<StrengthPower>(); // 原版读取方式：没有力量时为 0。
        if (strength >= threshold)
        {
            draw += 1; // 达到阈值才额外抽 1 张。
        }
        if (draw > 0)
        {
            await CardPileCmd.Draw(choiceContext, (decimal)draw, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars["Draw"].UpgradeValueBy(1m); // + ：基础抽牌 2 -> 3（条件仍为力量至少 5 点）
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["StrengthThreshold"].UpgradeValueBy(-2m); // ++ ：阈值 5 -> 3（基础抽牌保持 3）
        }
    }
}
