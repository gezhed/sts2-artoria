using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Artoria.Cards;

/// <summary>
/// 坚守王座（能力牌，1 费，罕见；目标自己；不消耗）。
///  · 本场战斗中，每打出一张使自己获得增益状态的牌，获得 3 点格挡；判定口径与「骑士王的加护」一致
///    （HoldThronePower 复用其 BeforeCardPlayed / AfterPowerAmountChanged / AfterCardPlayed 记录与结算方式）。
///  · 一张牌多种增益只触发一次格挡；格挡/抽牌/能量等非 Power 效果不计入；攻击牌造成伤害并给增益也能触发。
///  · 重复打出本牌时按原版 Counter/Amount 叠加，每次符合条件的出牌获得的格挡为当前叠加后的 Amount。
///  · 强化（+）：每次触发格挡 3 → 4。
///  · 强化（++）：每次触发格挡 4 → 5。
/// </summary>
public sealed class HoldThroneCard : ArtoriaCard
{
    protected override string ArtKey => "barricade";

    public HoldThroneCard() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<HoldThronePower>(3m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "坚守王座"),
        ("description", "本场战斗中，每当你打出一张使你获得增益状态的牌，获得 {HoldThronePower:diff()} 点格挡。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：守护王座（spell02）；不影响下方增益监听与原版格挡逻辑。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        var me = Owner.Creature;
        decimal blockGain = DynamicVars["HoldThronePower"].BaseValue;
        if (blockGain > 0m)
        {
            // cardSource = this；重复打出时由原版 PowerCmd.Apply 走 Counter 叠加（Amount 相加）。
            await PowerCmd.Apply<HoldThronePower>(choiceContext, me, blockGain, me, this);
        }
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars["HoldThronePower"].UpgradeValueBy(1m); // + ：每次触发格挡 3 -> 4
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["HoldThronePower"].UpgradeValueBy(1m); // ++ ：每次触发格挡 4 -> 5
        }
    }
}
