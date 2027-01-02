using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Afflictions;

namespace Artoria.Powers;

/// <summary>
/// 星之加护（本场战斗持续能力，Single，不叠加）。
///  · 费用：通过原版全局费用修正钩子 TryModifyEnergyCostInCombat 给本玩家打出的卡牌费用 -1。
///    不修改任何卡牌的基础费用/升级数据；X 费牌与负费用牌不经过该钩子（原版 CardEnergyCost.GetWithModifiers 直接返回）；
///    最终最低 0 由原版 GetWithModifiers 的 Math.Max(0, num) 与这里显式的 Math.Max 共同保证，不会出现负费用。
///  · 魂缚：在 Hook.AfterCardPlayed 里对本玩家实际打出的牌调用原版 CardCmd.Afflict&lt;Bound&gt;（Amount=1）。
///    原版魂缚（BOUND Affliction）只有在玩家身上有 ChainsOfBindingPower（魂缚锁链）时才会被
///    「每回合只能打出 1 张」「回合结束清除」；没有魂缚锁链时它只是留在牌上的标记，会跨回合保留 → 可被下回合识别。
///    每张牌只施加一次（不叠加层数）。
///  · 消耗：通过原版 ModifyCardPlayResultLocation 钩子，把本玩家打出的、原本会进入弃牌堆的牌改为进入消耗堆。
///    能力牌/复制牌（原版结果位置为 None）、被其它效果送回手牌的牌、自带消耗（已是 Exhaust）的牌、已有其它 Affliction 的牌保持原版位置。
///  · 回收：玩家下一回合正常抽牌之前（Hook.BeforeHandDraw，位于 CombatManager.SetupPlayerTurn 内、CardPileCmd.Draw 之前）：
///    把消耗堆中所有带魂缚的牌按消耗堆原始顺序（先进先出）放回抽牌堆顶，然后移除这些牌的魂缚。
///  · 辅助标记：若玩家身上有魂缚锁链，原版会在回合结束时清掉 Bound；本 Power 同时记录由自己成功施加过魂缚的卡牌引用
///    （_boundCards），回收时同时识别「Bound 仍在」与「辅助标记命中」，因此仍能收回。不改变原版魂缚/魂缚锁链的预期玩法。
/// </summary>
public sealed class StarBlessingPower : ArtoriaPower
{
    /// <summary>费用降低量（固定 1 点）。</summary>
    public const decimal CostReduction = 1m;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    protected override string ArtKey => "demon_form_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "星之加护"),
        ("description", "本场战斗中，你的卡牌费用降低 {Amount} 点（最低为 0）。\n每打出 1 张牌，使其获得[gold]魂缚[/gold]；该牌结算后进入消耗堆（能力牌除外）。\n下回合开始时（抽牌前），将消耗堆中所有带有魂缚的牌移至抽牌堆顶，然后移除其魂缚。")
    };

    /// <summary>由本 Power 成功施加过魂缚的卡牌（辅助标记，防原版魂缚锁链在回合结束清除 Bound 后无法识别）。</summary>
    private readonly List<CardModel> _boundCards = new List<CardModel>();

    /// <summary>供测试/诊断：当前辅助标记数量。</summary>
    public int BoundMarkerCount => _boundCards.Count;

    /// <summary>该牌是否应被本 Power 回收（原版魂缚仍在，或辅助标记命中）。</summary>
    public bool IsBoundForRecycle(CardModel card)
    {
        return card.Affliction is Bound || _boundCards.Contains(card);
    }

    /// <summary>
    /// 原版全局费用修正钩子（早于 TryModifyEnergyCostInCombatLate 的「设为 0」类修正）。
    /// X 费牌（CostsX）与无费用/负费用牌不会进入这里（CardEnergyCost.GetWithModifiers 提前返回）；这里再显式防御一次。
    /// </summary>
    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (Owner?.Player == null || card.Owner != Owner.Player)
        {
            return false;
        }
        if (card.EnergyCost.CostsX || originalCost <= 0m)
        {
            return false;
        }
        modifiedCost = System.Math.Max(0m, originalCost - CostReduction);
        return modifiedCost != originalCost;
    }

    /// <summary>
    /// 打出结果位置：星之加护生效时，本玩家打出的普通牌由「弃牌堆」改为「消耗堆」。
    /// 仅改原本就进弃牌堆的牌（Discard）；能力牌/复制牌（None）、自带消耗（Exhaust）、
    /// 被其它效果送回手牌/抽牌堆（Hand/Draw 等）以及已有其它 Affliction 无法获得魂缚的牌都不动。
    /// </summary>
    public override CardLocation ModifyCardPlayResultLocation(CardModel card, bool isAutoPlay, ResourceInfo resources, CardLocation location)
    {
        if (Owner?.Player == null || card.Owner != Owner.Player)
        {
            return location;
        }
        if (card.Type == CardType.Power || card.IsDupe)
        {
            return location;
        }
        if (location.pileType != PileType.Discard)
        {
            return location;
        }
        if (card.Affliction != null && !(card.Affliction is Bound))
        {
            return location;
        }
        location.pileType = PileType.Exhaust;
        return location;
    }

    /// <summary>
    /// 实际打出后：给该牌施加原版魂缚（Bound，Amount=1）；成功则记入辅助标记。
    /// 触发时卡牌仍在 Play 堆（Hook.AfterCardPlayed 早于结算结果牌堆），随后按结果位置进入消耗堆。
    /// </summary>
    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner?.Player == null || cardPlay.Card == null || cardPlay.Card.Owner != Owner.Player)
        {
            return;
        }
        CardModel card = cardPlay.Card;
        if (card.IsDupe)
        {
            return; // 复制牌打出后原版直接移出战斗（不进入牌堆循环），不回收；保持原版行为。
        }
        if (card.Affliction is Bound)
        {
            if (card.Type != CardType.Power)
            {
                MarkBound(card); // 原版魂缚锁链已经先给了 Bound：不重复施加，仅记入辅助标记。
            }
            return;
        }
        if (card.Affliction != null)
        {
            return; // 已有其它 Affliction（原版每张牌只能有一个 Affliction），不覆盖。
        }
        Bound? applied = await CardCmd.Afflict<Bound>(card, 1m);
        if (applied != null && card.Type != CardType.Power)
        {
            // 能力牌打出后离开战斗（不进入任何牌堆），不会出现在消耗堆里，无需记入回收辅助标记。
            MarkBound(card);
        }
    }

    private void MarkBound(CardModel card)
    {
        if (!_boundCards.Contains(card))
        {
            _boundCards.Add(card);
        }
    }

    /// <summary>
    /// 玩家下一回合抽牌前（BeforeHandDraw，位于 SetupPlayerTurn 内、CardPileCmd.Draw 之前）：
    /// 把消耗堆中带魂缚的牌按消耗堆原始顺序放回抽牌堆顶并清除魂缚。
    /// 消耗堆中 Cards[0] 最早进入；倒序遍历逐张插到 Top（index 0），使最早进入消耗堆的牌位于抽牌堆最顶 → 下回合最先抽到。
    /// 每张牌只处理一次（快照后逐张移出消耗堆），不会重复加入或丢失。
    /// </summary>
    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (Owner?.Player == null || player != Owner.Player)
        {
            return;
        }
        PlayerCombatState? pcs = player.PlayerCombatState;
        if (pcs == null)
        {
            return;
        }
        List<CardModel> toRecycle = pcs.ExhaustPile.Cards
            .Where(c => c.Affliction is Bound || _boundCards.Contains(c))
            .ToList();
        if (toRecycle.Count == 0)
        {
            return;
        }
        for (int i = toRecycle.Count - 1; i >= 0; i--)
        {
            CardModel card = toRecycle[i];
            if (card.Pile == null || card.Pile.Type != PileType.Exhaust)
            {
                _boundCards.Remove(card);
                continue; // 已不在消耗堆（被其它效果移走）：不处理。
            }
            await CardPileCmd.Add(card, PileType.Draw, CardPilePosition.Top);
            if (card.Affliction is Bound)
            {
                CardCmd.ClearAffliction(card);
            }
            _boundCards.Remove(card);
        }
    }
}
