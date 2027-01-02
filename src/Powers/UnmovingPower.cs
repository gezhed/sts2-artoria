using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace Artoria.Powers;

/// <summary>
/// 寸步不让（本回合的「下一次完全格挡」哨兵）。
/// Amount = 剩余可触发次数（每次打出「寸步不让」施加 1 层；触发后消耗 1 层，归零即移除）。
/// 触发条件（按整个攻击动作判断，在 AttackCommand 全部命中结束后的 AfterAttack 里由 CounterPhase 统一评估）：
/// 敌人一次 AttackCommand 对阿尔托莉雅造成的所有伤害段中，没有任何一段造成实际生命伤害（所有命中结果 UnblockedDamage 之和为 0，且至少有一段命中）。
/// 一次 AttackCommand 只在整个攻击结束时进入一次收集流程，因此多段攻击不会逐段重复触发；
/// 触发后消耗 1 层，并额外产生一组反击请求（extraDamage = BonusDamage），进入统一反击阶段（CounterPhase），
/// 与狮心反击 / 王之守护共享每敌每回合 3 组上限、集火、反击架势加成与风王结界反击模式。
/// 反击伤害来自 CreatureCmd.Damage（不是 AttackCommand），不会再次进入本钩子，因此不会被反击自身触发。
/// 本 Power 的 AfterSideTurnEnd 不再自行清除：剩余层数在统一反击阶段末尾（所有已收集请求结算之后）由 CounterPhase 清除。
/// </summary>
public sealed class UnmovingPower : ArtoriaPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override string ArtKey => "vigor_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "寸步不让"),
        ("description", "直到敌方回合结束，敌人下一次攻击未对你造成生命伤害时，会在反击阶段额外触发 1 组反击。")
    };

    /// <summary>++ 的额外伤害：这次额外反击（的每一击）额外增加的伤害（0 = 基础 / +）。</summary>
    public int BonusDamage;

    /// <summary>
    /// AttackCommand 结束（整次攻击完成）后的统一收集入口：由 CounterPhase 评估完全格挡并在符合条件时消耗层数、额外入队一组请求。
    /// 幂等由 CounterPhase 按 AttackCommand 保证；本 Power 不直接结算伤害。
    /// </summary>
    public override Task AfterAttack(PlayerChoiceContext choiceContext, AttackCommand command)
    {
        return CounterPhase.CollectFromAttackAsync(choiceContext, Owner, command);
    }

    public override Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        // 敌方回合结束 = 统一反击阶段入口（幂等）。未触发的剩余层数由 CounterPhase 在阶段末尾清除。
        if (side != CombatSide.Enemy || Owner == null)
        {
            return Task.CompletedTask;
        }
        return CounterPhase.RunIfNeededAsync(choiceContext, Owner);
    }
}
