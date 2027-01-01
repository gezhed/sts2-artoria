using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Artoria.Powers;

/// <summary>
/// 「守势的余波」的独立战斗内触发状态（不显示为 Power，每名角色一个实例，随战斗结束丢弃）。
///  · PendingQuota：本回合结束后的那个统一反击阶段里，还剩余的触发额度（每组有效反击消耗 1 点并获得 1 点敏捷）。
///  · 打出「守势的余波」时累加额度：基础 / + 为 3，++ 为 5；多次打出可以累加。
///  · 只在统一反击阶段（CounterPhase.ResolveRequestAsync 的整组请求结算完成后）由 CounterPhase 统一调用
///    NotifyGroupCompletedAsync：每一组只调用一次，所以无论一组有 1 / 3 / 4 次独立攻击、也无论打出过几张余波，
///    同一组最多获得 1 点敏捷。
///  · 统一反击阶段全部结束后由 CounterPhase 调用 ClearQuota 清除未用完的额度，不延续到下一轮。
/// </summary>
public sealed class CounterAftermathState
{
    private static readonly ConditionalWeakTable<Creature, CounterAftermathState> States = new();

    private int _quota;

    private static CounterAftermathState Of(Creature owner) => States.GetValue(owner, _ => new CounterAftermathState());

    public static int GetQuota(Creature? owner) => owner == null ? 0 : Of(owner)._quota;

    /// <summary>打出一张「守势的余波」时累加本次即将到来的反击阶段的触发额度。</summary>
    public static void AddQuota(Creature? owner, int amount)
    {
        if (owner == null || amount <= 0)
        {
            return;
        }
        CounterAftermathState st = Of(owner);
        st._quota += amount;
    }

    /// <summary>
    /// 由 CounterPhase 在一组请求的全部独立攻击结算完成、且该组至少实际造成了一次未被格挡反击生命伤害后调用一次。
    /// 每调用一次最多消耗 1 点额度并获得 1 点永久敏捷（原版 DexterityPower，持续本场战斗）；额度为 0 时不做任何事。
    /// </summary>
    public static async Task NotifyGroupCompletedAsync(PlayerChoiceContext choiceContext, Creature owner)
    {
        if (owner == null)
        {
            return;
        }
        CounterAftermathState st = Of(owner);
        if (st._quota <= 0)
        {
            return;
        }
        st._quota--;
        await PowerCmd.Apply<DexterityPower>(choiceContext, owner, 1m, owner, null);
    }

    /// <summary>反击阶段全部结束后调用：清除本次未用完的额度（不延续到下一轮）。</summary>
    public static void ClearQuota(Creature? owner)
    {
        if (owner == null)
        {
            return;
        }
        Of(owner)._quota = 0;
    }
}
