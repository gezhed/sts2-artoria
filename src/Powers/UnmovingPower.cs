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
/// 不动如山（本回合的「下一次完全格挡」哨兵）。
/// Amount = 剩余可触发次数（每次打出「不动如山」施加 1 层；触发后消耗 1 层，归零即移除）。
/// 触发条件（按整个攻击动作判断）：敌人一次 AttackCommand 对阿尔托莉雅造成的所有伤害段中，
/// 没有任何一段造成实际生命伤害（所有命中结果 UnblockedDamage 之和为 0）。
/// 一次 AttackCommand 只在整个攻击结束时触发一次 AfterAttack，因此多段攻击不会逐段重复触发；
/// 只要其中任意一段打掉了生命，整次攻击动作就不算完全格挡，本 Power 保留到下一次符合条件的攻击。
/// 触发后通过 CounterPower.Retaliate(..., extraDamage: BonusDamage) 进入现有反击结算系统，
/// 完全共享每敌每回合 3 次上限、集火、反击架势加成与反击动画（Flash）。
/// 反击伤害来自 CreatureCmd.Damage（不是 AttackCommand），不会再次进入本钩子，因此不会被反击自身触发。
/// 敌方回合结束时若仍未触发则过期清除。
/// </summary>
public sealed class UnmovingPower : ArtoriaPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override string ArtKey => "vigor_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "不动如山"),
        ("description", "本回合中，阿尔托莉雅下一次完全格挡敌人攻击时，额外触发一次反击。")
    };

    /// <summary>++ 的额外伤害：这次额外反击额外增加的伤害（0 = 基础 / +）。</summary>
    public int BonusDamage;

    public override async Task AfterAttack(PlayerChoiceContext choiceContext, AttackCommand command)
    {
        if (command == null || Owner == null || !Owner.IsAlive || Amount <= 0)
        {
            return;
        }
        Creature? attacker = command.Attacker;
        if (attacker == null || !attacker.IsMonster || attacker.Side == Owner.Side)
        {
            return;
        }

        // 只统计这次攻击动作打在阿尔托莉雅本人身上的伤害结果：只要有一段造成了实际生命伤害，就不算完全格挡。
        bool hitOwner = false;
        int hpDamage = 0;
        foreach (List<DamageResult> hit in command.Results)
        {
            foreach (DamageResult result in hit)
            {
                if (result.Receiver != Owner)
                {
                    continue;
                }
                hitOwner = true;
                hpDamage += result.UnblockedDamage;
            }
        }
        if (!hitOwner || hpDamage > 0)
        {
            return;
        }

        // 完全格挡：先消耗一层（单次打出即触发后移除），再走共享的反击结算系统额外触发一次反击。
        int bonus = BonusDamage;
        if (Amount <= 1)
        {
            await PowerCmd.Remove(this);
        }
        else
        {
            await PowerCmd.Decrement(this);
        }

        CounterPower? counter = Owner.Powers.OfType<CounterPower>().FirstOrDefault();
        if (counter == null)
        {
            // 没有「骑士王的迎击」/「王之守护」时，按共享反击核心的既有约定以基础反击伤害 2 建立结算能力
            // （不开启受击自动反击：SelfRetaliateEnabled 保持 false；只在这次完全格挡时额外反击一次）。
            await PowerCmd.Apply<CounterPower>(choiceContext, Owner, 2m, Owner, null);
            counter = Owner.Powers.OfType<CounterPower>().FirstOrDefault();
        }
        if (counter != null)
        {
            await counter.Retaliate(choiceContext, attacker, false, bonus);
        }
    }

    public override Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        // 敌方回合结束：本回合到期，未触发的层数一并清除。
        if (side == CombatSide.Enemy && Owner != null && Owner.Powers.OfType<UnmovingPower>().Contains(this))
        {
            return PowerCmd.Remove(this);
        }
        return Task.CompletedTask;
    }
}
