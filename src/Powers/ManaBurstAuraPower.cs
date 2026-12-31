using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace Artoria.Powers;

/// <summary>
/// 魔力放出的本回合监听：Amount = 阿尔托莉雅每完成一次攻击后获得的临时力量点数。
///  · 主动攻击牌：由原生 Hook.AfterAttack 在每个 AttackCommand 结算完成后触发一次；
///    多段攻击是一个 AttackCommand，因此只获得一次临时力量。
///  · 自动反击：反击不使用 AttackCommand，由 CounterPower 在反击伤害结算后调用 NotifyAttackCompleted。
/// 本 Power 在玩家侧回合结束时移除（效果仅限本回合）。
/// </summary>
public sealed class ManaBurstAuraPower : ArtoriaPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override string ArtKey => "afterimage_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "魔力放出"),
        ("description", "本回合中，每当阿尔托莉雅完成一次攻击，攻击结算后获得 {Amount} 点临时力量（持续至敌方回合结束）。")
    };

    public override async Task AfterAttack(PlayerChoiceContext choiceContext, AttackCommand command)
    {
        if (command == null || command.Attacker != Owner || Owner == null)
        {
            return;
        }
        // 一次 AttackCommand = 一次攻击（多段也只在整次攻击结束时触发这里一次）。
        await PowerCmd.Apply<ManaBurstStrengthPower>(choiceContext, Owner, (decimal)Amount, Owner, null, false);
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player)
        {
            await PowerCmd.Remove(this);
        }
    }

    /// <summary>自动反击等不走 AttackCommand 的攻击结算完成后，由反击逻辑显式调用。</summary>
    public static async Task NotifyAttackCompleted(PlayerChoiceContext choiceContext, Creature owner)
    {
        if (owner == null)
        {
            return;
        }
        ManaBurstAuraPower? aura = owner.Powers.OfType<ManaBurstAuraPower>().FirstOrDefault();
        if (aura == null)
        {
            return;
        }
        await PowerCmd.Apply<ManaBurstStrengthPower>(choiceContext, owner, (decimal)aura.Amount, owner, null, false);
    }
}
