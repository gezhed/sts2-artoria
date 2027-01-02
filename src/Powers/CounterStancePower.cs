using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace Artoria.Powers;

/// <summary>
/// 反击架势（本回合光环）。
/// Amount = 本回合每次反击攻击额外增加的伤害（「反击架势」打出时施加；多次打出按 Counter 叠层累加）。
/// 额外伤害由 CounterPhase 在处理每组反击请求时读取并加入每一击的伤害，不在这里重复实现反击逻辑。
/// ++ 追加终结效果：RetaliateCount 记录本回合实际触发的反击组数（一组请求 = 一次反击事件，与这组有几击无关），
/// 在统一反击阶段里、所有请求都处理完之后（CounterPhase.ResolveStanceFinishAsync），若 FinishPerTrigger &gt; 0 且 RetaliateCount &gt; 0，
/// 播放 fsm_attack_ex 并在命中时点对所有敌人造成 RetaliateCount × FinishPerTrigger 的一次额外伤害，然后清除本 Power。
/// 本 Power 的 AfterSideTurnEnd 不再自行结算/清除，只作为统一反击阶段的入口之一（幂等）。
/// </summary>
public sealed class CounterStancePower : ArtoriaPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override string ArtKey => "thorns_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "反击架势"),
        ("description", "你的每次反击攻击额外造成 {Amount} 点伤害，持续至下个反击阶段结束。")
    };

    /// <summary>++ 的终结倍率：本回合每累计触发 1 次反击，结束时对每名敌人造成的伤害；0 = 没有终结效果。</summary>
    public int FinishPerTrigger;

    /// <summary>本回合累计实际触发的反击组数（由 CounterPhase 在每组实际造成第一击时调用 NotifyRetaliate 计数一次）。</summary>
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

    /// <summary>CounterPhase 每实际开始结算一组反击后调用：累计一次反击触发（一组只计一次）。</summary>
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

    /// <summary>闪烁反馈（供统一反击阶段在架势终结命中时调用；PowerModel.Flash 为 protected）。</summary>
    public void FlashNow()
    {
        Flash();
    }

    public override Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        // 敌方回合结束 = 统一反击阶段入口（幂等）。终结伤害、清除时机统一由 CounterPhase 决定。
        if (side != CombatSide.Enemy || Owner == null)
        {
            return Task.CompletedTask;
        }
        return CounterPhase.RunIfNeededAsync(choiceContext, Owner);
    }
}
