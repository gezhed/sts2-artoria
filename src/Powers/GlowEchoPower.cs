using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Patches.Localization;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;

namespace Artoria.Powers;

/// <summary>
/// 辉光回响（本回合光环；Single；Amount = 触发间隔）。
///  · 由辉光回响在 OnPlay 里施加，cardSource = 触发牌自身；AfterApplied 记录来源卡牌，
///    AfterCardPlayed 跳过来源牌自身那一次（打出此牌本身不计入触发计数）。
///  · 只统计本玩家实际打出的牌；每次实际 CardPlay 只调用本 Power 一次，只用这一个钩子计数。
///  · 生效之后累计打出数每达到「间隔」的整数倍（3、6、9… 或 ++ 的 2、4、6…）触发一次并继续累计，
///    无每回合触发次数上限；每次触发通过原版 PowerCmd.Apply&lt;GlowPower&gt; 增加 1 点辉光
///    （cardSource 传 null：不把这次额外辉光记成任何卡牌「给予增益状态」，也不会产生新的 CardPlay）。
///  · 不创建第二套辉光资源；不改变遗物「人理的守护者」的辉光获取规则。
///  · 玩家回合结束（AfterSideTurnEnd，side == Player）移除本 Power 并清空计数。
///  · 同回合再次打出辉光回响时由卡牌调用 RefreshInterval 只刷新间隔，不重置本回合的累计数。
/// </summary>
public sealed class GlowEchoPower : ArtoriaPower, IAddDumbVariablesToPowerDescription
{
    /// <summary>生效之后累计实际打出的牌数（不含触发牌自身）。</summary>
    private int _playedAfterActivation;

    /// <summary>施加本 Power 的那张牌（第一次 AfterCardPlayed 跳过它）。</summary>
    private CardModel? _sourceCard;

    /// <summary>来源牌自身那一次是否已跳过。</summary>
    private bool _sourceSkipped;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    protected override string ArtKey => "inflame";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "辉光回响"),
        ("description", "本回合中，此后每打出第 {Interval} 张牌，额外获得 1 点辉光。")
    };

    /// <summary>
    /// 把当前触发间隔注入悬浮说明（{Interval}）：基础/规范模型显示 3，++ 生效时显示 2；
    /// 不直接用 {Amount}，避免规范模型下默认注入的 Amount=1 显示成「第 1 张牌」。
    /// </summary>
    public void AddDumbVariablesToPowerDescription(LocString description)
    {
        description.Add("Interval", IsCanonical ? 3 : Interval);
    }

    /// <summary>供测试/诊断：生效之后累计已打出的牌数。</summary>
    public int PlayedAfterActivation => _playedAfterActivation;

    /// <summary>供测试/诊断：当前触发间隔。</summary>
    public int Interval => Math.Max(1, Amount);

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _sourceCard = cardSource;
        _sourceSkipped = false;
        _playedAfterActivation = 0;
        return Task.CompletedTask;
    }

    /// <summary>同回合再次打出时刷新触发间隔（不重置累计数）。</summary>
    public void RefreshInterval(int interval)
    {
        SetAmount(Math.Max(1, interval));
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner?.Player == null || cardPlay?.Card == null || cardPlay.Card.Owner != Owner.Player)
        {
            return; // 只监听本玩家实际打出的牌。
        }
        if (!_sourceSkipped && ReferenceEquals(cardPlay.Card, _sourceCard))
        {
            _sourceSkipped = true;
            return; // 打出辉光回响自身不计入生效之后的出牌数。
        }
        _playedAfterActivation++;
        int interval = Interval;
        if (_playedAfterActivation % interval != 0)
        {
            return; // 尚未达到下一轮间隔。
        }
        if (!Owner.IsAlive)
        {
            return;
        }
        // 通过原版 Power 命令给已有 GlowPower 增加 1 点；不创建第二套辉光资源，
        // 也不会产生新的 CardPlay（不会反过来触发本 Power 或遗物的 AfterCardPlayed）。
        await PowerCmd.Apply<GlowPower>(choiceContext, Owner, 1m, Owner, null, false);
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player)
        {
            return; // 只在本（玩家）回合结束时失效。
        }
        _playedAfterActivation = 0;
        _sourceCard = null;
        _sourceSkipped = false;
        await PowerCmd.Remove(this);
    }
}
