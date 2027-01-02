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
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Cards;

/// <summary>
/// 不列颠壁垒（技能牌，1 费，普通；目标自己；不消耗）。
///  · 获得 7 点格挡；每拥有 5 点力量，额外获得 2 点格挡（向下取整，力量不足一个完整阈值或负力量不产生额外格挡）。
///  · 力量用原版 Creature.GetPowerAmount&lt;StrengthPower&gt;() 在打出时读取一次；不建立持续监听，
///    之后力量变化不追溯修改本次格挡；不创建自定义 Power。
///  · 格挡走原版 CreatureCmd.GainBlock（BlockVar Move，正常受敏捷/虚弱等原版格挡修正）。
///  · 强化（+）：基础格挡 7 → 9（仍每 5 点力量额外 2 点格挡）。
///  · 强化（++）：基础格挡保持 9，阈值由每 5 点力量降为每 3 点力量（每达到阈值仍额外 2 点格挡）。
/// </summary>
public sealed class BritainBulwarkCard : ArtoriaCard
{
    protected override string ArtKey => "impervious";

    public BritainBulwarkCard() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new BlockVar(7m, ValueProp.Move),
        new DynamicVar("StrengthThreshold", 5m),
        new DynamicVar("ExtraBlock", 2m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "不列颠壁垒"),
        ("description", "获得 {Block:diff()} 点格挡。每拥有 {StrengthThreshold:diff()} 点力量，额外获得 {ExtraBlock:diff()} 点格挡。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：立起壁垒（spell02）；不影响下方原版力量读取/格挡逻辑。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        Creature me = Owner.Creature;
        int strength = me.GetPowerAmount<StrengthPower>(); // 原版读取方式：没有力量时为 0，负力量为负值。
        int threshold = Math.Max(1, (int)DynamicVars["StrengthThreshold"].BaseValue);
        int extraBlock = (int)DynamicVars["ExtraBlock"].BaseValue;
        int bonus = 0;
        if (strength > 0 && extraBlock > 0)
        {
            bonus = (strength / threshold) * extraBlock; // 整数除法 = 向下取整；不足一个阈值得 0。
        }
        decimal total = DynamicVars.Block.BaseValue + (decimal)bonus;
        await CreatureCmd.GainBlock(me, total, DynamicVars.Block.Props, cardPlay, false);
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars.Block.UpgradeValueBy(2m); // + ：基础格挡 7 -> 9（阈值仍为 5）
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["StrengthThreshold"].UpgradeValueBy(-2m); // ++ ：阈值 5 -> 3（基础格挡保持 9）
        }
    }
}
