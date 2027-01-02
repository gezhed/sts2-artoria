using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace Artoria.Cards;

/// <summary>
/// 星之加护（能力牌，3 费，稀有；目标自己；不消耗）。
///  · 本场战斗中，你打出的所有卡牌费用降低 1 点，最低为 0（由 StarBlessingPower 的全局费用修正钩子实现，
///    只在本场战斗生效，不修改卡牌基础费用/升级数据）。
///  · 每当你实际打出一张牌，该牌获得原版「魂缚」（Bound），并在结算后进入消耗堆（未打出的牌不附加魂缚）。
///  · 你的下个回合开始时（正常抽牌之前），把消耗堆中所有带有魂缚的牌按原顺序放回抽牌堆顶，然后移除这些牌的魂缚。
///    原本自带消耗属性的牌同样会被回收。
///  · 强化（+）：费用 3 -&gt; 2。
///  · 强化（++）：费用 2 -&gt; 1。
/// </summary>
public sealed class StarBlessingCard : ArtoriaCard
{
    protected override string ArtKey => "demon_form";

    public StarBlessingCard() : base(3, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "星之加护"),
        ("description", "本场战斗中，你的卡牌费用降低 1 点（最低为 0）。\n每打出 1 张牌，使其获得[gold]魂缚[/gold]；该牌结算后进入消耗堆（能力牌除外）。\n下回合开始时（抽牌前），将消耗堆中所有带有魂缚的牌移至抽牌堆顶，然后移除其魂缚。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：举剑展开星之守护（spell02）；不影响下方原生费用/魂缚/回收逻辑。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        Creature me = Owner.Creature;
        if (me.Powers.OfType<StarBlessingPower>().Any())
        {
            return; // 不叠加：已生效时不重复施加（与模组其它本场能力牌一致）。
        }
        await PowerCmd.Apply<StarBlessingPower>(choiceContext, me, 1m, me, this);
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            EnergyCost.UpgradeBy(-1); // 3 -> 2
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            EnergyCost.UpgradeBy(-1); // 2 -> 1
        }
    }
}
