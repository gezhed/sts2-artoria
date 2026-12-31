using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Artoria.Powers;

/// <summary>
/// 临时力量：施加时把等量力量加给持有者（原生 StrengthPower），
/// 并在统一反击阶段结束时（所有反击请求与反击架势 ++ 的追加伤害都结算完毕之后）移除并扣回等量力量。
/// 之所以不复用原版 TemporaryStrengthPower：原版在持有者所在方回合结束时清除（玩家回合结束触发），
/// 而魔力放出还要覆盖整个敌方回合与随后的反击阶段，因此由 CounterPhase 统一清理。
/// </summary>
public sealed class ManaBurstStrengthPower : ArtoriaPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override string ArtKey => "strength_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "临时力量"),
        ("description", "获得 {Amount} 点临时力量。反击阶段结束时失去。")
    };

    public override async Task BeforeApplied(Creature target, decimal amount, Creature? applier, CardModel? cardSource)
    {
        await PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(), target, amount, applier, cardSource, true);
    }

    public override async Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (power == this && (decimal)Amount != amount)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, amount, applier, cardSource, true);
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        // 不再在钩子里自行清除：敌方回合结束时进入统一反击阶段，阶段末尾由 CounterPhase 调用 ExpireAsync。
        if (side == CombatSide.Enemy && Owner != null)
        {
            await CounterPhase.RunIfNeededAsync(choiceContext, Owner);
        }
    }

    /// <summary>
    /// 反击阶段结束后统一移除本 Power 并扣回对应的力量（仅由 CounterPhase.CleanupAsync 调用，可重复调用安全）。
    /// </summary>
    public async Task ExpireAsync(PlayerChoiceContext choiceContext)
    {
        Creature? owner = Owner;
        if (owner == null || !owner.Powers.OfType<ManaBurstStrengthPower>().Contains(this))
        {
            return;
        }
        Flash();
        int amount = Amount;
        await PowerCmd.Remove(this);
        if (amount != 0)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, owner, (decimal)(-amount), owner, null, true);
        }
    }
}
