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
/// 骑士王的加护（能力牌，1 费，稀有；目标自己；不消耗）。
///  · 本场战斗中，每打出一张使自己获得增益状态的牌，获得力量；一张牌给多种增益只触发一次。
///  · 只认本玩家实际打出的牌且本次出牌期间实际获得 Buff 类型 Power（amount &gt; 0）；
///    格挡/抽牌/能量不是 Power，不计入；敌人或其他独立效果施加的增益不触发。
///  · 力量走原版 StrengthPower；每次触发数值由 KnightKingsBlessingPower.Amount 决定（可叠加）。
///  · 强化（+）：费用 1 → 0。
///  · 强化（++）：每次触发力量 1 → 2。
/// </summary>
public sealed class KnightKingsBlessingCard : ArtoriaCard
{
    protected override string ArtKey => "barricade";

    public KnightKingsBlessingCard() : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("StrengthGain", 1m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "骑士王的加护"),
        ("description", "本场战斗中，每打出一张使自己获得增益状态的牌，获得 {StrengthGain:diff()} 点力量。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：举剑赐福（spell02）；不影响下方增益记录/原版力量逻辑。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        int gain = (int)DynamicVars["StrengthGain"].BaseValue;
        await PowerCmd.Apply<KnightKingsBlessingPower>(choiceContext, Owner.Creature, (decimal)gain, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            EnergyCost.UpgradeBy(-1); // + ：1 -> 0
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["StrengthGain"].UpgradeValueBy(1m); // ++ ：1 -> 2
        }
    }
}
