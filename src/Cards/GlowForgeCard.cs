using System;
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

namespace Artoria.Cards;

/// <summary>
/// 辉光铸王（技能牌，1 费，稀有；目标自己；不消耗）。
///  · 按打出时当前持有的辉光计算：每拥有 {Threshold} 点辉光获得 1 点力量，向下取整。
///  · 不消耗辉光（只读取 GlowPower.GetAmount，不修改 GlowPower），辉光仍可留给 Excalibur。
///  · 力量走原版 StrengthPower；无额外持续效果或计数系统。
///  · 强化（+）：阈值 12 → 10。
///  · 强化（++）：阈值 10 → 8。
/// </summary>
public sealed class GlowForgeCard : ArtoriaCard
{
    protected override string ArtKey => "impervious";

    public GlowForgeCard() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Threshold", 12m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "辉光铸王"),
        ("description", "每拥有 {Threshold:diff()} 点辉光，获得 1 点力量（向下取整），不消耗辉光。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：举剑铸造（spell02）；不影响下方当前辉光读取/原版力量逻辑。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        Creature me = Owner.Creature;
        int threshold = Math.Max(1, (int)DynamicVars["Threshold"].BaseValue);
        int glow = GlowPower.GetAmount(me);
        int gain = glow / threshold; // 向下取整；不修改 GlowPower。
        if (gain > 0)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, me, (decimal)gain, me, this, false);
        }
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars["Threshold"].UpgradeValueBy(-2m); // + ：12 -> 10
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["Threshold"].UpgradeValueBy(-2m); // ++ ：10 -> 8
        }
    }
}
