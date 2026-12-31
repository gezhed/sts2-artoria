using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artoria.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Powers;

/// <summary>
/// 王之守护：Amount = 当前伤害分担比例（百分比，由「王之守护」叠加上限 40%）。
/// 盟友（与阿尔托莉雅同侧的其他友方生物：多人队友及其召唤物）受到敌人的攻击伤害时：
///  · 伤害降低 Amount%，被减免的伤害部分（向下取整）转移给阿尔托莉雅；
///  · 转移的伤害以 ValueProp.Unpowered 直接对阿尔托莉雅结算：正常经过她自己的格挡判定，
///    不再算作一次新的敌人攻击（不会重复触发减伤/反击），也不会被重复计算；
///  · 盟友承担剩余伤害（由游戏原生伤害结算施加给盟友）；
///  · 同时对攻击者触发一次反击，计数走 CounterPower（与骑士王的迎击共享每敌人每回合 3 次上限）。
/// </summary>
public sealed class KingsGuardPower : ArtoriaPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override string ArtKey => "barricade_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "王之守护"),
        ("description", "你的盟友受到的攻击伤害降低 {Amount}%，被减免的部分转移给你（经过你的格挡判定）。盟友受到敌人攻击时，对攻击者触发一次反击（与骑士王的迎击共享每个敌人每回合 3 次的上限）。")
    };

    private readonly Dictionary<Creature, int> _pendingTransfer = new Dictionary<Creature, int>();

    private bool IsAlly(Creature c) => c != null && c != Owner && c.Side == Owner.Side;

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (target == null || target == Owner)
        {
            return 0m;
        }
        if (!IsAlly(target))
        {
            return 0m;
        }
        if (dealer == null || !dealer.IsMonster || !props.IsPoweredAttack())
        {
            return 0m;
        }
        if (amount <= 0m || Amount <= 0)
        {
            return 0m;
        }

        // 转移量 = floor(当前伤害值 × 分担比例%)，向下取整；盟友承担剩余伤害。
        decimal transfer = Math.Floor(amount * (decimal)Amount / 100m);
        if (transfer <= 0m)
        {
            return 0m;
        }
        _pendingTransfer[target] = (int)transfer;
        return -transfer;
    }

    public override async Task AfterDamageGiven(PlayerChoiceContext choiceContext, Creature? dealer, DamageResult result, ValueProp props, Creature target, CardModel? cardSource)
    {
        if (dealer == null || !dealer.IsMonster || !props.IsPoweredAttack())
        {
            return;
        }
        if (target == null || target == Owner || !IsAlly(target) || Owner == null)
        {
            return;
        }

        // 1) 把被减免的那部分伤害转移给阿尔托莉雅：正常经过她的格挡判定。
        if (_pendingTransfer.TryGetValue(target, out int transfer) && transfer > 0)
        {
            _pendingTransfer.Remove(target);
            if (Owner.IsAlive)
            {
                Flash();
                await CreatureCmd.Damage(choiceContext, Owner, (decimal)transfer, ValueProp.Unpowered, null, null, null);
            }
        }

        // 2) 盟友受到敌人攻击时，对攻击者触发一次反击（CounterPower 统一检查共享上限）。
        if (dealer.IsAlive)
        {
            CounterPower? counter = Owner.Powers.OfType<CounterPower>().FirstOrDefault();
            if (counter != null)
            {
                await counter.Retaliate(choiceContext, dealer, false);
            }
        }
    }

    public override Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == CombatSide.Enemy)
        {
            _pendingTransfer.Clear();
        }
        return Task.CompletedTask;
    }
}
