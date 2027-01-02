using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Powers;

/// <summary>
/// 坚守王座（本场战斗持续能力；Counter；Amount = 每次触发获得的格挡点数）。
///  · 完全复用「骑士王的加护」的增益判定口径：AfterPowerAmountChanged 记录
///    「哪张本玩家牌让玩家实际获得了 Buff 类型 Power（amount &gt; 0）」；
///    AfterCardPlayed 只结算本玩家实际打出的那张牌。
///  · 一张牌同时给予多种增益只记录一次（HashSet），AfterCardPlayed 只触发一次格挡。
///  · BeforeCardPlayed 先清掉该牌可能残留的历史记录，保证只认本次实际出牌期间获得的增益；
///    格挡/抽牌/能量等非 Power 效果不经过 AfterPowerAmountChanged，不计入；
///    敌人或其他独立效果施加的增益不落到实际打出的牌上。
///  · 重复打出「坚守王座」由原版 PowerCmd.Apply 的 Counter/Amount 叠加（Amount 相加），
///    每次符合条件的出牌获得的格挡 = 当前叠加后的 Amount。
///  · 格挡走原版 CreatureCmd.GainBlock（ValueProp.Move，正常受敏捷/虚弱等原版格挡修正）。
/// </summary>
public sealed class HoldThronePower : ArtoriaPower
{
    /// <summary>本次实际出牌期间让玩家获得了 Buff Power 的玩家牌。</summary>
    private readonly HashSet<CardModel> _buffedCards = new HashSet<CardModel>(ReferenceEqualityComparer.Instance);

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override string ArtKey => "afterimage_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "坚守王座"),
        ("description", "本场战斗中，每当你打出一张使你获得增益状态的牌，获得 {Amount} 点格挡。")
    };

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (Owner?.Player != null && cardPlay?.Card != null && cardPlay.Card.Owner == Owner.Player)
        {
            // 清掉该牌可能残留的历史记录：只认本次实际出牌期间获得的增益。
            _buffedCards.Remove(cardPlay.Card);
        }
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (Owner?.Player == null || power == null || cardSource == null || amount <= 0m)
        {
            return Task.CompletedTask;
        }
        if (power.Owner != Owner || power.Type != PowerType.Buff)
        {
            return Task.CompletedTask; // 只认给玩家自己的 Buff 类型 Power 增益。
        }
        if (cardSource.Owner != Owner.Player)
        {
            return Task.CompletedTask; // 只记录本玩家牌带来的增益。
        }
        _buffedCards.Add(cardSource);
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner?.Player == null || cardPlay?.Card == null || cardPlay.Card.Owner != Owner.Player)
        {
            return; // 只响应本玩家实际打出的牌。
        }
        if (!_buffedCards.Remove(cardPlay.Card))
        {
            return; // 这张牌本次没有让玩家实际获得增益。
        }
        if (!Owner.IsAlive)
        {
            return;
        }
        if (Amount > 0)
        {
            await CreatureCmd.GainBlock(Owner, (decimal)Amount, ValueProp.Move, null, fast: true);
        }
    }
}
