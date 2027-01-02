using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Patches.Localization;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Artoria.Powers;

/// <summary>
/// 王者威仪（本场战斗持续能力；Single；Amount = 触发阈值）。
///  · 只听原版 AfterPowerAmountChanged 中 GlowPower 的正增量：即打出本牌之后玩家新获得的辉光；
///    消耗辉光（负增量）不改变累计进度，也不读取当前持有量，不依赖特定获取来源。
///  · _progress 保存尚未达到阈值的剩余进度；单次获得量超过阈值时循环结算为等量原版力量。
///  · 施加力量时 cardSource = null：这不是某张牌直接给予的增益，避免污染遗物/骑士王的加护的按牌判定。
/// </summary>
public sealed class RoyalMajestyPower : ArtoriaPower, IAddDumbVariablesToPowerDescription
{
    /// <summary>尚未达到阈值的累计辉光进度。</summary>
    private int _progress;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    protected override string ArtKey => "demon_form_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "王者威仪"),
        ("description", "本场战斗中，此后你每累计获得 {Threshold} 点辉光，获得 1 点力量。")
    };

    /// <summary>把当前触发阈值注入悬浮说明：规范模型显示基础值 8，战斗中显示当前阈值（8/7/6）。</summary>
    public void AddDumbVariablesToPowerDescription(LocString description)
    {
        description.Add("Threshold", IsCanonical ? 8 : Threshold);
    }

    /// <summary>当前触发阈值。</summary>
    public int Threshold => Math.Max(1, Amount);

    /// <summary>供测试/诊断：尚未兑换成力量的剩余累计进度。</summary>
    public int Progress => _progress;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _progress = 0;
        return Task.CompletedTask;
    }

    public override async Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (Owner == null || power is not GlowPower || power.Owner != Owner || amount <= 0m)
        {
            return; // 只统计本玩家新获得的辉光；消耗/扣除以及其它 Power 的变化不计入。
        }
        _progress += (int)amount;
        int threshold = Threshold;
        int gained = 0;
        while (_progress >= threshold)
        {
            _progress -= threshold;
            gained++;
        }
        if (gained > 0 && Owner.IsAlive)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, (decimal)gained, Owner, null, false);
        }
    }
}
