using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artoria.Anim;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Powers;

/// <summary>
/// 反击架势（本回合光环）。
/// Amount = 本回合每次反击额外增加的伤害（「反击架势」打出时施加；多次打出按 Counter 叠层累加）。
/// 额外伤害由 CounterPower.Retaliate 统一读取并加入反击伤害，不在这里重复实现反击逻辑。
/// ++ 追加终结效果：RetaliateCount 记录本回合实际触发的反击事件次数，
/// 敌方回合结束时（= 本回合的反击阶段结束），若 FinishPerTrigger > 0 且 RetaliateCount > 0，
/// 对所有敌人造成 RetaliateCount × FinishPerTrigger 的一次额外伤害，然后清除本 Power。
/// 计数发生在 CounterPower.Retaliate 真正完成一次反击之后 —— 一次反击事件只计 1 次，
/// 与该次反击的动画段数或伤害段数无关。
/// </summary>
public sealed class CounterStancePower : ArtoriaPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override string ArtKey => "thorns_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "反击架势"),
        ("description", "本回合中，阿尔托莉雅每次触发反击时，该次反击额外造成 {Amount} 点伤害。敌方回合结束时清除。")
    };

    /// <summary>++ 的终结倍率：本回合每累计触发 1 次反击，结束时对每名敌人造成的伤害；0 = 没有终结效果。</summary>
    public int FinishPerTrigger;

    /// <summary>本回合累计实际触发的反击次数（由 CounterPower 在每次反击造成伤害后调用 NotifyRetaliate 计数）。</summary>
    public int RetaliateCount;

    /// <summary>读取当前每次反击的架势额外伤害；没有架势时为 0。</summary>
    public static int GetBonusDamage(Creature owner)
    {
        if (owner == null)
        {
            return 0;
        }
        CounterStancePower? stance = owner.Powers.OfType<CounterStancePower>().FirstOrDefault();
        return stance?.Amount ?? 0;
    }

    /// <summary>CounterPower.Retaliate 每实际完成一次反击后调用：累计一次反击触发。</summary>
    public static void NotifyRetaliate(Creature owner)
    {
        if (owner == null)
        {
            return;
        }
        CounterStancePower? stance = owner.Powers.OfType<CounterStancePower>().FirstOrDefault();
        if (stance != null)
        {
            stance.RetaliateCount++;
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        // 敌方回合结束 = 本回合的反击阶段结束。注意 side == Enemy 时 participants 只含敌方一侧，不含 Owner。
        if (side != CombatSide.Enemy || Owner == null)
        {
            return;
        }

        ICombatState? combatState = Owner.CombatState;
        int finishPerTrigger = FinishPerTrigger;
        int count = RetaliateCount;

        if (finishPerTrigger > 0 && count > 0 && Owner.IsAlive && combatState != null)
        {
            int damage = count * finishPerTrigger;
            // 表现层：终结伤害的强力剑击（fsm_attack_ex）；只切换动画。
            ArtoriaAnim.PlayCounterFinish(Owner);
            foreach (Creature enemy in combatState.Enemies.Where(e => e.IsAlive).ToList())
            {
                if (!enemy.IsAlive || Owner.IsDead || enemy.CombatState != combatState)
                {
                    continue;
                }
                if (!CombatManager.Instance.IsInProgress)
                {
                    break;
                }
                Flash();
                await CreatureCmd.Damage(choiceContext, enemy, (decimal)damage, ValueProp.Move, Owner, null, null);
            }
        }

        // 结算完毕（或本回合没有触发反击 / 没有终结效果）后清除架势状态。
        if (Owner.Powers.OfType<CounterStancePower>().Contains(this))
        {
            await PowerCmd.Remove(this);
        }
    }
}
