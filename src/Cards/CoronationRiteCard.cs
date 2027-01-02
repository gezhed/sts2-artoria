using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Artoria.Cards;

/// <summary>
/// 加冕仪式（技能牌，1 费，普通；目标自己；不消耗）。
///  · 获得 2 点力量；力量由本牌直接施加，走原版 StrengthPower，cardSource = 本牌。
///  · 能正常触发「人理的守护者」的增益判定与「骑士王的加护」的出牌触发。
///  · 不增加额外机制；不消耗/不获得辉光。
///  · 强化（+）：力量 2 → 3。
///  · 强化（++）：费用 1 → 0（力量保持 3）。
/// </summary>
public sealed class CoronationRiteCard : ArtoriaCard
{
    protected override string ArtKey => "inflame";

    public CoronationRiteCard() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<StrengthPower>(2m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "加冕仪式"),
        ("description", "获得 {StrengthPower:diff()} 点力量。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：举剑加冕（spell02）；不影响下方原版力量逻辑。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        var me = Owner.Creature;
        decimal strength = DynamicVars["StrengthPower"].BaseValue;
        if (strength > 0m)
        {
            // cardSource = this：本牌直接给予的增益结算到本牌上。
            await PowerCmd.Apply<StrengthPower>(choiceContext, me, strength, me, this);
        }
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars["StrengthPower"].UpgradeValueBy(1m); // + ：力量 2 -> 3
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            EnergyCost.UpgradeBy(-1); // ++ ：费用 1 -> 0（力量保持 3）
        }
    }
}
