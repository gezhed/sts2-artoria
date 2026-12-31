using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Cards;
using BaseLib.Patches.Localization;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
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
public sealed class CounterPower : ArtoriaPower, IAddDumbVariablesToPowerDescription
{
    public const int MaxPerEnemyPerTurn = 3;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override string ArtKey => "flame_barrier_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "骑士王的迎击"),
        ("description", "你的反击造成 {Amount} 点伤害。{FullBlockLine}\n每名敌人每回合最多触发 3 次。")
    };

    /// <summary>
    /// 把「完全格挡额外伤害」注入 Power 悬浮说明（游戏默认只注入 Amount）。
    /// 只有拥有「骑士王的迎击」时 FullBlockBonus 才大于 0；仅由王之守护 / 骑士的挑战 / 不动如山建立的共享反击核心
    /// 不启用完全格挡加成（值为 0），这时不显示该句，避免出现「额外增加 0 点」。
    /// </summary>
    public void AddDumbVariablesToPowerDescription(LocString description)
    {
        description.Add("FullBlockLine", FullBlockBonus > 0 ? $"完全格挡时，反击伤害额外增加 {FullBlockBonus} 点。" : "");
    }

    /// <summary>「骑士王的迎击」是否已打出（决定阿尔托莉雅自己受击时是否反击）。</summary>
    public bool SelfRetaliateEnabled;

    /// <summary>完全格挡一次敌人攻击时，额外增加的反击伤害。</summary>
    public int FullBlockBonus;

    /// <summary>「骑士的挑战」指定的集火目标；null 表示当前没有集火。</summary>
    public Creature? FocusTarget;

    /// <summary>集火效果剩余的敌人回合数（= 反击阶段数）：基础 1、++ 2；0 表示没有集火。</summary>
    public int FocusStagesRemaining;

    /// <summary>集火期间每次反击额外增加的伤害（「骑士的挑战+ / ++」）。</summary>
    public int FocusDamageBonus;

    /// <summary>指定集火目标与持续的反击阶段数（由「骑士的挑战」调用）。</summary>
    public void SetFocus(Creature target, int stages, int bonusDamage)
    {
        FocusTarget = target;
        FocusStagesRemaining = stages < 0 ? 0 : stages;
        FocusDamageBonus = bonusDamage < 0 ? 0 : bonusDamage;
    }

    /// <summary>清除集火状态（阶段用尽、目标死亡/离场或战斗结束）。</summary>
    public void ClearFocus()
    {
        FocusTarget = null;
        FocusStagesRemaining = 0;
        FocusDamageBonus = 0;
    }

    /// <summary>集火目标仍然可以被这次反击命中：存活、仍在同一战斗的敌方一侧且未被移出战斗。</summary>
    private bool IsValidFocusTarget(Creature target)
    {
        if (target == null || !target.IsAlive || Owner == null)
        {
            return false;
        }
        ICombatState? state = Owner.CombatState;
        if (state == null || target.CombatState != state)
        {
            return false;
        }
        return target.Side != Owner.Side && state.Enemies.Contains(target);
    }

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
    /// extraDamage 为「不动如山++」这种一次性额外反击附加的伤害（默认 0）。
    /// 集火（「骑士的挑战」）在这里统一生效：所有反击（迎击 / 王之守护 / 不动如山）都走本方法，
    /// 因此都集中在同一个集火目标上；集火目标已死亡/离场时安全回退为原本的触发者，这次反击不会丢失。
    /// 「反击架势」的每次反击额外伤害、以及实际反击触发次数统计也在这里统一处理。
    /// </summary>
    public async Task Retaliate(PlayerChoiceContext choiceContext, Creature attacker, bool fullyBlocked, int extraDamage = 0)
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

        // 集火目标仍然有效时改打集火目标；否则安全回退到触发这次反击的敌人（不报错、不丢失这次反击）。
        Creature target = attacker;
        int focusBonus = 0;
        if (FocusStagesRemaining > 0 && FocusTarget != null)
        {
            if (IsValidFocusTarget(FocusTarget))
            {
                target = FocusTarget;
                focusBonus = FocusDamageBonus;
            }
            else
            {
                ClearFocus();
            }
        }

        int stanceBonus = CounterStancePower.GetBonusDamage(Owner);
        int amount = Amount + (fullyBlocked ? FullBlockBonus : 0) + focusBonus + stanceBonus + extraDamage;
        if (amount <= 0)
        {
            return;
        }
        _used[attacker] = used + 1;
        Flash();

        // 反击伤害：ValueProp.Move 属于 powered 攻击伤害（吃力量/易伤），dealer 是阿尔托莉雅本人；
        // 不传卡牌来源，不打任何 CardPlay —— 不算打出攻击牌。
        await CreatureCmd.Damage(choiceContext, target, (decimal)amount, ValueProp.Move, Owner, null, null);

        // 表现层：一次实际反击 = 一段 FGO 剑技组合（attack_b → spell02 → spell；风王结界++ 生效时追加 fsm_attack_ex）。
        // 只切换动画队列并让立绘靠近这次反击实际打到的目标，不 await、不产生伤害/反击事件，也不参与下面的触发计数。
        ArtoriaAnim.PlayCounter(Owner, target);

        // 「反击架势」++：按实际发生的反击事件计一次（一次 Retaliate = 一次反击，与伤害动画段数无关）。
        CounterStancePower.NotifyRetaliate(Owner);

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

    public override Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        // 敌方回合结束 = 一个反击阶段结束：消耗一个集火阶段；用尽后清除集火状态。
        if (side == CombatSide.Enemy && FocusStagesRemaining > 0)
        {
            FocusStagesRemaining--;
            if (FocusStagesRemaining <= 0)
            {
                ClearFocus();
            }
        }
        return Task.CompletedTask;
    }

    /// <summary>测试状态输出用：当前各敌人的已用反击次数（仅供 artoria state 调试/测试，不影响任何游戏规则）。</summary>
    public string UsedCountText()
    {
        if (_used.Count == 0)
        {
            return "-";
        }
        return string.Join("/", _used.Where(kv => kv.Value > 0).Select(kv => (kv.Key.Monster?.Id.Entry ?? "?") + "=" + kv.Value));
    }
}
