using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Powers;

/// <summary>
/// 疾风架势（本回合光环；Counter 叠层：Amount = 每张后续打出的牌获得的格挡）。
/// 参考原版 AfterimagePower（余像）的「BeforeCardPlayed 记录当前层数 → AfterCardPlayed 发格挡」写法：
///  · 疾风架势自身在 OnPlay 里才施加本 Power，所以它自己的 BeforeCardPlayed 执行时本 Power 尚不存在、不会被记录
///    → 疾风架势自身不触发自身效果。
///  · 只记录本玩家（cardPlay.Card.Owner.Creature == Owner）实际打出的牌；敌人打出的牌或其它非出牌行为不触发。
///  · 每张牌按它「开始打出时」的层数结算（第一张疾风架势给的 2 点不会因后来叠加第二张而被追溯加成）。
///  · 玩家回合结束时（AfterSideTurnEnd，side == Player）移除本 Power：本回合结束后效果失效。
///  · 无触发次数上限；格挡走正常 CreatureCmd.GainBlock(ValueProp.Move) → 正常受敏捷/虚弱等原版格挡修正，
///    随后按原版规则在回合开始时清空。
/// </summary>
public sealed class GaleStancePower : ArtoriaPower
{
    /// <summary>已开始打出、尚未结算的牌 → 它开始打出时本 Power 的层数。</summary>
    private readonly Dictionary<CardModel, int> _pendingAmounts = new Dictionary<CardModel, int>();

    /// <summary>供测试/诊断：尚未结算的已开始打出的牌数量。</summary>
    public int PendingCount => _pendingAmounts.Count;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override string ArtKey => "afterimage_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "疾风架势"),
        ("description", "本回合中，每当你打出另一张牌，获得 {Amount} 点格挡。")
    };

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (Owner?.Player == null || cardPlay.Card == null || cardPlay.Card.Owner.Creature != Owner)
        {
            return Task.CompletedTask;
        }
        // 同一张牌可能被多次重放：用索引器覆盖，避免字典重复添加异常。
        _pendingAmounts[cardPlay.Card] = Amount;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner?.Player == null || cardPlay.Card == null || cardPlay.Card.Owner.Creature != Owner)
        {
            return;
        }
        if (_pendingAmounts.Remove(cardPlay.Card, out int value) && value > 0 && Owner.IsAlive && Owner.CombatState != null)
        {
            await CreatureCmd.GainBlock(Owner, value, ValueProp.Move, null, fast: true);
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player)
        {
            return; // 只在本（玩家）回合结束时失效。
        }
        _pendingAmounts.Clear();
        await PowerCmd.Remove(this);
    }
}
