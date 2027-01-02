using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Cards;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Relics;

/// <summary>
/// 阿尔托莉雅的固有遗物 Excalibur。
///  · 每场战斗开始时：重置辉光，固定将一张 Excalibur 加入手牌（宝具卡自带保留）。
///  · 每当玩家打出一张卡牌：获得 1 点辉光；若该牌没有对敌人造成实际生命伤害，额外 +1；
///    若该牌给予玩家正面状态增益（Buff 类型的 Power），再额外 +1。
///  · 奖励按“打出的卡牌”结算一次（多段攻击不会重复）；Excalibur 自身不触发辉光获取。
/// </summary>
public sealed class ExcaliburRelic : ArtoriaRelic
{
    public override RelicRarity Rarity => RelicRarity.Starter;

    protected override string IconKey => "burning_blood";

    private sealed class CardStats
    {
        public bool DealtHp;
        public bool GaveBuff;
    }

    private readonly Dictionary<CardModel, CardStats> _stats =
        new Dictionary<CardModel, CardStats>(ReferenceEqualityComparer.Instance);

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "Excalibur"),
        ("description", "每场战斗开始时，辉光归零，并将一张 Excalibur 加入手牌。\n每打出 1 张牌，获得 1 点辉光；若该牌未对敌人造成生命伤害，额外获得 1 点；若该牌使你获得增益状态，再额外获得 1 点。\n辉光可用于打出 Excalibur。")
    };

    private CardStats StatFor(CardModel card)
    {
        if (!_stats.TryGetValue(card, out CardStats stats))
        {
            stats = new CardStats();
            _stats[card] = stats;
        }
        return stats;
    }

    public override async Task BeforeCombatStart()
    {
        _stats.Clear();
        Player? player = Owner;
        if (player == null)
        {
            return;
        }
        Creature? creature = player.Creature;
        ICombatState? combatState = creature?.CombatState;
        if (creature == null || combatState == null)
        {
            return;
        }

        // 每场战斗辉光从 0 开始。
        if (GlowPower.GetAmount(creature) > 0)
        {
            await PowerCmd.Remove<GlowPower>(creature);
        }

        // 固定将一张 Excalibur 加入手牌。
        CardModel card = combatState.CreateCard<ExcaliburCard>(player);
        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player, CardPilePosition.Top);
    }

    /// <summary>记录：该卡牌是否对敌人造成了实际生命伤害（UnblockedDamage 即实际扣血）。</summary>
    public override Task AfterDamageGiven(PlayerChoiceContext choiceContext, Creature? dealer, DamageResult result, ValueProp props, Creature target, CardModel? cardSource)
    {
        if (Owner != null && dealer == Owner.Creature && cardSource != null && cardSource.Owner == Owner
            && result != null && result.UnblockedDamage > 0 && target != null && target.IsMonster)
        {
            StatFor(cardSource).DealtHp = true;
        }
        return Task.CompletedTask;
    }

    /// <summary>记录：该卡牌是否给予玩家（阿尔托莉雅）正面状态增益（Buff 类型的 Power）。格挡不是 Power，不计入。</summary>
    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (Owner != null && power != null && power.Owner == Owner.Creature && power.Type == PowerType.Buff
            && amount > 0m && cardSource != null && cardSource.Owner == Owner)
        {
            StatFor(cardSource).GaveBuff = true;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner == null || cardPlay == null)
        {
            return;
        }
        CardModel card = cardPlay.Card;
        if (card == null || card.Owner != Owner)
        {
            return;
        }

        // Excalibur 宝具自身不触发辉光获取。
        if (card is ExcaliburCard)
        {
            _stats.Remove(card);
            return;
        }

        bool dealt = false;
        bool buffed = false;
        if (_stats.TryGetValue(card, out CardStats stats))
        {
            dealt = stats.DealtHp;
            buffed = stats.GaveBuff;
            _stats.Remove(card);
        }

        // 基础 1 点；没有造成实际生命伤害 +1；给予正面状态增益 +1（可叠加，最多 3 点）。
        int gain = 1;
        if (!dealt)
        {
            gain += 1;
        }
        if (buffed)
        {
            gain += 1;
        }

        await PowerCmd.Apply<GlowPower>(choiceContext, Owner.Creature, (decimal)gain, Owner.Creature, card, false);
    }
}
