using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Cards;

/// <summary>
/// 不列颠的誓约（技能牌，1 费，普通；目标自己；不消耗）。
///  · 获得 1 点力量和 7 点格挡；力量走原版 StrengthPower（cardSource = 本牌），
///    格挡走原版 CreatureCmd.GainBlock（BlockVar Move，正常受敏捷等修正）。
///  · 两项各自独立结算，互不以对方成功为前提；格挡不是 Power，不计入增益种类，
///    也不会让「骑士王的加护」重复触发（该能力本就按卡牌去重）。
///  · 不消耗/不获得辉光，不生成其他牌。
///  · 强化（+）：格挡 7 → 10（力量保持 1）。
///  · 强化（++）：力量 1 → 2（格挡保持 10）。
/// </summary>
public sealed class OathOfBritainCard : ArtoriaCard
{
    protected override string ArtKey => "second_wind";

    public OathOfBritainCard() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new BlockVar(7m, ValueProp.Move),
        new PowerVar<StrengthPower>(1m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "不列颠的誓约"),
        ("description", "获得 {StrengthPower:diff()} 点力量和 {Block:diff()} 点格挡。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：立誓（spell02）；不影响下方原版力量/格挡逻辑。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        var me = Owner.Creature;
        decimal strength = DynamicVars["StrengthPower"].BaseValue;
        if (strength > 0m)
        {
            // 力量：本牌直接给予的增益，cardSource = this。
            await PowerCmd.Apply<StrengthPower>(choiceContext, me, strength, me, this);
        }
        // 格挡：原版结算，与力量各自独立调用，不依赖彼此的结果。
        await CreatureCmd.GainBlock(me, DynamicVars.Block, cardPlay, false);
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars.Block.UpgradeValueBy(3m); // + ：格挡 7 -> 10（力量保持 1）
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["StrengthPower"].UpgradeValueBy(1m); // ++ ：力量 1 -> 2（格挡保持 10）
        }
    }
}
