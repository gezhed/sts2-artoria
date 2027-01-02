using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Artoria.Powers;

/// <summary>
/// 骑士王的加护（本场战斗持续能力；Counter；Amount = 每次触发获得的力量点数）。
///  · 复用遗物「人理的守护者」的判定口径：AfterPowerAmountChanged 记录「哪张本玩家牌让玩家实际获得了
///    Buff 类型 Power（amount &gt; 0）」；AfterCardPlayed 只结算本玩家实际打出的那张牌。
///  · 一张牌同时给予多种增益只记录一次（HashSet），AfterCardPlayed 只触发一次。
///  · BeforeCardPlayed 先清掉该牌可能残留的历史记录，保证只认本次实际出牌期间获得的增益；
///    格挡/抽牌/能量不是 Power，不计入；敌人或独立效果施加的增益不落到实际打出的牌上。
///  · 触发时施加原版 StrengthPower，cardSource = null：这不是当前牌直接给予的增益。
/// </summary>
public sealed class KnightKingsBlessingPower : ArtoriaPower
{
    /// <summary>本次实际出牌期间让玩家获得了 Buff Power 的玩家牌。</summary>
    private readonly HashSet<CardModel> _buffedCards = new HashSet<CardModel>(ReferenceEqualityComparer.Instance);

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override string ArtKey => "strength_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "骑士王的加护"),
        ("description", "本场战斗中，每打出一张使你获得增益状态的牌，获得 {Amount} 点力量。")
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
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, (decimal)Amount, Owner, null, false);
    }
}
