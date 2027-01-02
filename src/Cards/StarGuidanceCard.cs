using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artoria.Anim;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Artoria.Cards;

/// <summary>
/// 星之引导（技能牌，1 费，罕见；目标自己；不消耗）。
///  · 抽 {Draw} 张牌；若本回合此前已打出至少 {Threshold} 张牌，额外抽 1 张牌。
///  · 「此前已打出」直接读原版出牌历史 CombatManager.Instance.History.CardPlaysStarted
///    （同原版 Normality / VelvetChoker 的统计方式）：只数本回合、本玩家、实际开始的 CardPlay；
///    并排除当前这次 CardPlay 自身（星之引导自身不计入此前已打出的牌数）。
///  · 抽牌使用原版 CardPileCmd.Draw（遵守抽牌堆/弃牌堆/洗牌/手牌上限规则，抽牌堆不足不会异常）。
///  · 不消耗辉光、不改变辉光资源。
///  · 强化（+）：基础抽牌数量 2 → 3。
///  · 强化（++）：额外抽牌条件「此前至少 3 张」→「此前至少 2 张」。
/// </summary>
public sealed class StarGuidanceCard : ArtoriaCard
{
    protected override string ArtKey => "second_wind";

    public StarGuidanceCard() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Draw", 2m),
        new DynamicVar("Threshold", 3m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "星之引导"),
        ("description", "抽 {Draw:diff()} 张牌。若本回合此前已打出至少 {Threshold:diff()} 张牌，额外抽 1 张牌。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：星光引导（spell02）；不影响下方原生抽牌逻辑。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        ICombatState? combatState = Owner.Creature.CombatState;
        if (combatState == null)
        {
            return;
        }
        int draw = (int)DynamicVars["Draw"].BaseValue;
        int threshold = (int)DynamicVars["Threshold"].BaseValue;
        // 原版出牌历史在 OnPlay 之前已记录当前 CardPlay，因此排除「这一次」；
        // 同一张卡牌模型在本回合更早的实际打出仍会被计入。
        int playedBefore = CombatManager.Instance.History.CardPlaysStarted.Count(
            e => e.HappenedThisTurn(combatState)
                 && e.CardPlay.Player == Owner
                 && !ReferenceEquals(e.CardPlay, cardPlay));
        if (playedBefore >= threshold)
        {
            draw += 1;
        }
        if (draw > 0)
        {
            await CardPileCmd.Draw(choiceContext, (decimal)draw, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars["Draw"].UpgradeValueBy(1m); // + ：2 -> 3
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["Threshold"].UpgradeValueBy(-1m); // ++ ：3 -> 2
        }
    }
}
