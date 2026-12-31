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
/// 并在**敌方回合结束时**（side == Enemy 且持有者在参与者中）移除并扣回等量力量。
/// 之所以不复用原版 TemporaryStrengthPower：原版在持有者自己所在方回合结束时就会清除（即玩家回合结束），
/// 不符合“持续至敌方回合结束”的规则。
/// </summary>
public sealed class ManaBurstStrengthPower : ArtoriaPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override string ArtKey => "strength_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "临时力量"),
        ("description", "阿尔托莉雅获得 {Amount} 点临时力量。敌方回合结束时失去。")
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
        // 注意：side == Enemy 时 Hook 传入的 participants 只含敌方一侧的生物，不包含玩家（Owner）。
        // 所以这里只判断 side == Enemy：敌方回合结束时，清除阿尔托莉雅身上的全部临时力量。
        if (side == CombatSide.Enemy)
        {
            Flash();
            int amount = Amount;
            await PowerCmd.Remove(this);
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, (decimal)(-amount), Owner, null, true);
        }
    }
}
