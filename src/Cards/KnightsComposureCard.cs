using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Cards;

/// <summary>
/// 骑士的从容（技能牌，1 费，罕见；目标自己；不消耗）。
///  · 获得 6 点格挡；若本回合此前已打出至少 3 张牌，抽 1 张牌。
///  · 格挡走原版 CreatureCmd.GainBlock（BlockVar Move，正常受敏捷/虚弱规则修正）；
///    抽牌走原版 CardPileCmd.Draw（遵守抽牌堆/弃牌堆洗牌与手牌上限，抽牌堆不足不会异常）。
///  · 「此前已打出」统一口径：原版 CardPlaysStarted、本回合、本玩家、排除当前这张牌自身；
///    攻击/技能/能力/0 费/生成牌都正常计数，不跨回合累计，不因多段或 Hook 重复计算。
///  · 不修改能量或辉光，不生成其他牌。
///  · 强化（+）：格挡 6 → 9，抽牌条件仍为此前至少 3 张。
///  · 强化（++）：格挡保持 9，抽牌条件从此前至少 3 张降为至少 2 张。
/// </summary>
public sealed class KnightsComposureCard : ArtoriaCard
{
    protected override string ArtKey => "impervious";

    public KnightsComposureCard() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new BlockVar(6m, ValueProp.Move),
        new DynamicVar("Threshold", 3m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "骑士的从容"),
        ("description", "获得 {Block:diff()} 点格挡。若本回合此前已打出至少 {Threshold:diff()} 张牌，抽 1 张牌。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：守护与格挡姿态（spell02）；不影响下方原生格挡/抽牌逻辑。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        var me = Owner.Creature;
        var combatState = me.CombatState;
        if (combatState == null)
        {
            return;
        }
        int threshold = (int)DynamicVars["Threshold"].BaseValue;
        // 在格挡/抽牌之前读取一次「此前已打出」：排除当前这次 CardPlay 自身，不跨回合。
        int playedBefore = PlayedEarlierThisTurn(combatState, cardPlay);
        await CreatureCmd.GainBlock(me, DynamicVars.Block, cardPlay, false);
        if (playedBefore >= threshold)
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars.Block.UpgradeValueBy(3m); // + ：6 -> 9（阈值仍为 3）
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["Threshold"].UpgradeValueBy(-1m); // ++ ：阈值 3 -> 2（格挡保持 9）
        }
    }
}
