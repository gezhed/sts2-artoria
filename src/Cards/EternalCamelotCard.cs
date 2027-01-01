using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Cards;

/// <summary>
/// 永恒的卡美洛（能力牌，3 费，稀有；不消耗；目标自己）。
///  · 基础：本场战斗中，你的格挡不会在回合结束时清除（复用原版 BarricadePower）；
///    敌方回合结束时，若你仍有至少 1 点格挡，获得 1 点敏捷（EternalCamelotPower）。
///  · +：费用 3 -> 2，效果文本不变。
///  · ++：费用 2，打出时额外获得 9 点格挡（正常 CreatureCmd.GainBlock，只有 ++ 的卡面追加这句文本）。
/// 不建立第二套格挡保留逻辑，也不建立第二套反击阶段：EternalCamelotPower 在敌方回合结束时只等待/调用统一反击阶段。
/// </summary>
public sealed class EternalCamelotCard : ArtoriaCard
{
    protected override string ArtKey => "barricade";

    public EternalCamelotCard() : base(3, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("ExtraBlock", 9m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "永恒的卡美洛"),
        ("description", "本场战斗中，你的格挡不会在回合结束时清除。\n\n敌方回合结束时，若你仍有至少 1 点格挡，获得 1 点敏捷。{LevelNote}")
    };

    /// <summary>只有 ++ 阶段才显示「打出时，额外获得 9 点格挡」。</summary>
    protected override string LevelNote =>
        CurrentUpgradeLevel >= 2 ? $"\n\n打出时，额外获得 {(int)DynamicVars["ExtraBlock"].BaseValue} 点格挡。" : "";

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：举剑展开理想城的守护（spell02）；不影响下方原生壁垒与自定义 Power。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        var me = Owner.Creature;

        // 复用原版壁垒（ShouldClearBlock 返回 false），不重复实现一套格挡保留逻辑；已存在时不重复施加。
        if (!me.Powers.OfType<BarricadePower>().Any())
        {
            await PowerCmd.Apply<BarricadePower>(choiceContext, me, 1m, me, this);
        }
        // 独立的敏捷成长 Power：只在敌方回合结束（统一反击阶段结束后）检查剩余格挡一次。
        if (!me.Powers.OfType<EternalCamelotPower>().Any())
        {
            await PowerCmd.Apply<EternalCamelotPower>(choiceContext, me, 1m, me, this);
        }
        if (CurrentUpgradeLevel >= 2)
        {
            // ++ 打出时额外获得 9 点格挡：正常的卡牌格挡（吃原版格挡修正），只属于 ++。
            await CreatureCmd.GainBlock(me, DynamicVars["ExtraBlock"].BaseValue, ValueProp.Move, cardPlay, false);
        }
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            EnergyCost.UpgradeBy(-1); // 3 -> 2
        }
        // ++：费用保持 2，额外 9 点格挡由 CurrentUpgradeLevel >= 2 在 OnPlay 与 LevelNote 中体现。
    }
}
