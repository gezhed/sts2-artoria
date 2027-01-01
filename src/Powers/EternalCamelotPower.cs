using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Artoria.Powers;

/// <summary>
/// 永恒的卡美洛的敏捷成长 Power（独立 Power；不负责格挡保留——格挡保留仍由原版 BarricadePower 提供）。
///  · 只在敌方回合结束时（side == Enemy）检查，不在玩家回合结束时检查。
///  · 检查时机在统一反击阶段（CounterPhase.RunIfNeededAsync）完成之后：若本 Power 是第一个进入的，
///    该方法会运行完整阶段后才返回；若别的 Power 已经先进入并正在运行，则这里会等待同一阶段完成才返回
///    （CounterPhase 的并发调用等待机制），因此看到的格挡一定是本轮敌方行动与反击全部结束后的最终值。
///  · 每个敌方回合只检查一次（_readyToCheck 在每个敌方回合开始时由 AfterSideTurnStart(Enemy) 重置，检查后立即置 false，
///    同回合其它 Power 再次调用阶段入口或 Hook 重复进入都不会让它多加敏捷）。
///  · 当前格挡 >= 1 时获得 1 点原版敏捷（DexterityPower，持续本场战斗）；格挡为 0 时不加。
///  · PowerStackType.Single：多个永恒的卡美洛只保留一个实例，Amount 不参与计算。
/// </summary>
public sealed class EternalCamelotPower : ArtoriaPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    protected override string ArtKey => "barricade_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "永恒的卡美洛"),
        ("description", "本场战斗中，你的格挡不会在回合结束时清除。\n\n敌方回合结束时，若你仍有至少 1 点格挡，获得 1 点敏捷。")
    };

    /// <summary>本敌方回合是否还允许执行检查（每个敌方回合最多一次）。</summary>
    private bool _readyToCheck = true;

    /// <summary>测试/调试：本敌方回合是否已检查过。</summary>
    public bool CheckedThisEnemyTurn => !_readyToCheck;

    public override Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == CombatSide.Enemy)
        {
            _readyToCheck = true;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Enemy || Owner == null)
        {
            return; // 玩家回合结束不检查（也不消耗本回合的检查机会）。
        }
        if (!_readyToCheck)
        {
            return; // 本敌方回合已经检查过：不重复增加敏捷。
        }
        _readyToCheck = false;

        // 统一反击阶段：如果别的 Power 已经开始运行，这里会等到阶段完成才返回；如果没有其它调用者，这里运行完整阶段。
        await CounterPhase.RunIfNeededAsync(choiceContext, Owner);

        if (Owner.IsAlive && Owner.CombatState != null && Owner.Block >= 1)
        {
            await PowerCmd.Apply<DexterityPower>(choiceContext, Owner, 1m, Owner, null);
        }
    }
}
