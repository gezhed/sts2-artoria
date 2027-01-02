using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Artoria.Cards;

/// <summary>
/// 辉光回响（技能牌，1 费，稀有；目标自己；不消耗）。
///  · 本回合中，此后每打出第 {Interval} 张牌，额外获得 1 点辉光；无每回合触发次数上限。
///  · 只统计此牌生效之后本玩家实际打出的牌；打出此牌自身不计入；敌方回合与未实际打出的牌不计。
///  · 额外辉光走已有 GlowPower：PowerCmd.Apply&lt;GlowPower&gt;(..., cardSource: null) 增加 1 点，
///    不创建第二套辉光资源；Apply 只触发 Power 变化钩子，不是一次 CardPlay，不会反过来触发本 Power 或遗物计数。
///  · 与初始遗物「人理的守护者」按现有规则叠加：打出辉光回响自身时，遗物仍按当前规则判断
///    是否造成生命伤害 / 是否给予增益状态；本 Power 触发追加的辉光是独立于遗物基础奖励的额外收益。
///  · 效果只持续至当前玩家回合结束：GlowEchoPower 在 AfterSideTurnEnd(side == Player) 移除并清空计数。
///  · 强化（+）：费用 1 → 0。
///  · 强化（++）：触发间隔 3 → 2（每次仍额外获得 1 点辉光）。
/// </summary>
public sealed class GlowEchoCard : ArtoriaCard
{
    protected override string ArtKey => "inflame";

    public GlowEchoCard() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Interval", 3m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "辉光回响"),
        ("description", "本回合中，此后每打出第 {Interval:diff()} 张牌，额外获得 1 点辉光。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：辉光绽放（spell02）；不影响下方原生辉光/计数逻辑。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        Creature me = Owner.Creature;
        int interval = (int)DynamicVars["Interval"].BaseValue;
        GlowEchoPower? existing = me.Powers.OfType<GlowEchoPower>().FirstOrDefault();
        if (existing != null)
        {
            // 同回合再次打出：只刷新间隔，不重置「生效之后已打出牌数」的计数。
            existing.RefreshInterval(interval);
            return;
        }
        await PowerCmd.Apply<GlowEchoPower>(choiceContext, me, (decimal)interval, me, this);
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            EnergyCost.UpgradeBy(-1); // 1 -> 0
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["Interval"].UpgradeValueBy(-1m); // 3 -> 2
        }
    }
}
