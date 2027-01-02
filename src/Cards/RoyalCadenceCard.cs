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
/// 王之步调（技能牌，1 费，罕见；目标自己；不消耗）。
///  · 本回合中，此后每打出第 {Interval} 张牌，获得 1 点能量；无每回合触发次数上限。
///  · 只统计此牌生效之后本玩家实际打出的牌（攻击/技能/能力/0 费/生成牌都算，含自动打出的真实出牌）；
///    打出此牌自身不计入；敌方回合与未实际打出的牌不计。
///  · 能量通过原版 PlayerCmd.GainEnergy 增加，不直接改能量字段。
///  · 效果只持续至当前玩家回合结束：RoyalCadencePower 在 AfterSideTurnEnd(side == Player) 移除并清空计数。
///  · 强化（+）：费用 1 → 0。
///  · 强化（++）：触发间隔 3 → 2（每次仍获得 1 点能量）。
/// </summary>
public sealed class RoyalCadenceCard : ArtoriaCard
{
    protected override string ArtKey => "rage";

    public RoyalCadenceCard() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Interval", 3m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "王之步调"),
        ("description", "本回合中，此后每打出第 {Interval:diff()} 张牌，获得 1 点能量。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：举剑蓄势（spell）；不影响下方原生能量/计数逻辑。
        ArtoriaAnim.PlaySpell(Owner.Creature);
        Creature me = Owner.Creature;
        int interval = (int)DynamicVars["Interval"].BaseValue;
        RoyalCadencePower? existing = me.Powers.OfType<RoyalCadencePower>().FirstOrDefault();
        if (existing != null)
        {
            // 同回合再次打出：只刷新间隔，不重置「生效之后已打出牌数」的计数。
            existing.RefreshInterval(interval);
            return;
        }
        await PowerCmd.Apply<RoyalCadencePower>(choiceContext, me, (decimal)interval, me, this);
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
