using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artoria.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Powers;

/// <summary>
/// 反击核心（常驻战斗内 Buff）。
/// Amount = 每次反击的基础伤害（由「骑士王的迎击」叠加；只有王之守护时默认为 2）。
/// 每个敌人每回合最多被反击 3 次，计数由本 Power 统一保存，因此「骑士王的迎击」与「王之守护」天然共享上限。
/// 反击伤害通过 CreatureCmd.Damage + ValueProp.Move 结算：吃力量、易伤等常规攻击修正（临时力量可以强化反击），
/// 但不带 CardSource/CardPlay，不算玩家打出的攻击牌，也不会再次触发“阿尔托莉雅受到敌人攻击”的判定。
/// </summary>
public sealed class CounterPower : ArtoriaPower
{
    public const int MaxPerEnemyPerTurn = 3;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override string ArtKey => "flamebarrierpower";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "骑士王的迎击"),
        ("description", "每当阿尔托莉雅受到敌人的攻击，在该次攻击结算后对攻击者造成 {Amount} 点反击伤害（完全格挡时额外增加）。每个敌人每回合最多触发 3 次。")
    };

    /// <summary>「骑士王的迎击」是否已打出（决定阿尔托莉雅自己受击时是否反击）。</summary>
    public bool SelfRetaliateEnabled;

    /// <summary>完全格挡一次敌人攻击时，额外增加的反击伤害。</summary>
    public int FullBlockBonus;

    private readonly Dictionary<Creature, int> _used = new Dictionary<Creature, int>();

    public override async Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target, DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (!SelfRetaliateEnabled)
        {
            return;
        }
        if (target != Owner)
        {
            return;
        }
        if (dealer == null || !dealer.IsMonster)
        {
            return;
        }
        if (!props.IsPoweredAttack())
        {
            return;
        }
        if (!dealer.IsAlive)
        {
            return;
        }
        await Retaliate(choiceContext, dealer, result.WasFullyBlocked);
    }

    /// <summary>
    /// 尝试对 attacker 发动一次反击。超过该敌人本回合 3 次上限时直接返回。
    /// fullyBlocked 为 true 时加上完全格挡的额外伤害（仅阿尔托莉雅自己受击时传入）。
    /// </summary>
    public async Task Retaliate(PlayerChoiceContext choiceContext, Creature attacker, bool fullyBlocked)
    {
        if (attacker == null || !attacker.IsAlive || Owner == null || Owner.IsDead)
        {
            return;
        }
        int used = _used.TryGetValue(attacker, out int n) ? n : 0;
        if (used >= MaxPerEnemyPerTurn)
        {
            return;
        }
        int amount = Amount + (fullyBlocked ? FullBlockBonus : 0);
        if (amount <= 0)
        {
            return;
        }
        _used[attacker] = used + 1;
        Flash();

        // 反击伤害：ValueProp.Move 属于 powered 攻击伤害（吃力量/易伤），dealer 是阿尔托莉雅本人；
        // 不传卡牌来源，不打任何 CardPlay —— 不算打出攻击牌。
        await CreatureCmd.Damage(choiceContext, attacker, (decimal)amount, ValueProp.Move, Owner, null, null);

        // 反击也算“阿尔托莉雅进行一次攻击”，可以触发魔力放出（在攻击结算后获得临时力量）。
        await ManaBurstAuraPower.NotifyAttackCompleted(choiceContext, Owner);
    }

    public override Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        // 新的敌方回合开始：每个敌人的“每回合 3 次”计数清零。
        if (side == CombatSide.Enemy)
        {
            _used.Clear();
        }
        return Task.CompletedTask;
    }
}
