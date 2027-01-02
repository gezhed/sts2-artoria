using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace Artoria.Cards;

/// <summary>
/// 领袖气质（技能牌，2 费，稀有；目标自己；附带消耗）。
///  · 强化当前战斗中所有已存在的卡牌，持续至战斗结束。
///    直接参照原版「神化」Apotheosis 的实现：遍历 Owner.PlayerCombatState.AllCards
///    （手牌 / 抽牌堆 / 弃牌堆 / 消耗堆 / 出牌堆），对除自身外所有可升级的牌调用 CardCmd.Upgrade(card)。
///  · PlayCombatState 里的牌都是本场战斗的副本；升级只作用在这些副本上，战斗结束即丢弃，不写回 Run 牌组。
///  · 只在本次 OnPlay 时一次性遍历已经存在的牌：之后新生成的牌不会自动获得这次强化。
///  · 已满级/不可升级的牌按原版 IsUpgradable / CardCmd.Upgrade 规则自动跳过，不会重复强化到异常等级。
///  · 强化（+）：费用 2 -&gt; 1。
///  · 强化（++）：保持 1 费与消耗（任务只指定「费用降低为 1」，未擅自新增其它效果）。
/// </summary>
public sealed class KingsGraceCard : ArtoriaCard
{
    protected override string ArtKey => "second_wind";

    public KingsGraceCard() : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        new CardKeyword[] { CardKeyword.Exhaust };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "领袖气质"),
        ("description", "强化本场战斗中当前已存在的所有可升级卡牌（本牌除外），持续至战斗结束。")
    };

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：王恩降临（spell02）；不影响下方全牌临时强化。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        var pcs = Owner.PlayerCombatState;
        if (pcs == null)
        {
            return Task.CompletedTask;
        }
        // 与原版神化完全相同：遍历战斗内五个牌堆（AllCards），一次性强化当时已经存在、且可升级的牌；排除自身。
        // CardCmd.Upgrade 同步执行 UpgradeInternal + FinalizeUpgradeInternal；已满级/不可升级的牌由 IsUpgradable 跳过。
        foreach (CardModel allCard in pcs.AllCards)
        {
            if (allCard != this && allCard.IsUpgradable)
            {
                CardCmd.Upgrade(allCard);
            }
        }
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            EnergyCost.UpgradeBy(-1); // 2 -> 1
        }
        // ++：保持 1 费与消耗。
    }
}
