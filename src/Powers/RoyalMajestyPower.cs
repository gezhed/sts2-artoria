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
///  · 重复打出王者威仪时通过 TryLowerThresholdAsync 原地降低阈值（只降不升）：用原版 SetAmount 更新
///    Amount（同步刷新 {Threshold} 描述与显示），不删除/不重新施加 Power，保留 _progress；
///    降低后若已有进度达到/超过新阈值，立即按新阈值连续结算力量并保留余数。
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
        await SettleAsync(choiceContext);
    }

    /// <summary>
    /// 重复打出王者威仪时的阈值更新（只允许降低，不能提高）。
    ///  · 新阈值不低于当前阈值时不做任何事（阈值不变/提高都保持原状，也不清算进度）。
    ///  · 降低时用原版 SetAmount 原地更新 Amount：不删除/不重新施加 Power、不重置 _progress；
    ///    SetAmount 会触发 DisplayAmountChanged / InvokePowerModified，悬浮描述的 {Threshold} 随 Amount 同步更新。
    ///  · 更新后用新阈值立即结算已有进度：达到/超过新阈值时按新阈值连续结算力量并保留余数。
    /// </summary>
    public async Task<bool> TryLowerThresholdAsync(PlayerChoiceContext choiceContext, int newThreshold)
    {
        newThreshold = Math.Max(1, newThreshold);
        if (newThreshold >= Threshold)
        {
            return false; // 只降不升：基础(8)打到已有 7/6、+ (7)打到已有 6 都不改变任何东西。
        }
        SetAmount(newThreshold);
        await SettleAsync(choiceContext);
        return true;
    }

    /// <summary>按当前阈值结算累计进度：每达到一个阈值获得 1 点原版力量，保留余数；一次性只施加一次力量。</summary>
    private async Task SettleAsync(PlayerChoiceContext choiceContext)
    {
        int threshold = Threshold;
        int gained = 0;
        while (_progress >= threshold)
        {
            _progress -= threshold;
            gained++;
        }
        if (gained > 0 && Owner != null && Owner.IsAlive)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, (decimal)gained, Owner, null, false);
        }
    }
}
