using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Artoria.Cards;

/// <summary>
/// 反击架势（技能牌，1 费，罕见）。
/// 本回合进入反击架势：阿尔托莉雅每次触发反击时，该次反击额外造成 2 点伤害（持续到下一个敌方回合结束）。
/// 强化（+）：每次反击额外伤害 2 -> 4。
/// 强化（++）：保持 +4，并在本回合反击阶段结束（敌方回合结束）时，根据本回合累计实际触发的反击次数，
/// 对所有敌人造成一次额外伤害：每触发 1 次反击造成 2 点伤害（0 次则不造成伤害）。
/// 计数由 CounterPower.Retaliate 在每次实际完成反击后累计，不按动画/伤害段数计。
/// </summary>
public sealed class CounterStanceCard : ArtoriaCard
{
    protected override string ArtKey => "outrage";

    public CounterStanceCard() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("ExtraPerCounter", 2m),
        new DynamicVar("FinishPerTrigger", 2m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "反击架势"),
        ("description", "本回合中，阿尔托莉雅每次触发反击时，该次反击额外造成 {ExtraPerCounter:diff()} 点伤害。{LevelNote}")
    };

    protected override string LevelNote
    {
        get
        {
            if (CurrentUpgradeLevel < 2)
            {
                return "";
            }
            int perTrigger = (int)DynamicVars["FinishPerTrigger"].BaseValue;
            return $"本回合的反击阶段结束时，对所有敌人造成一次额外伤害：本回合每累计触发 1 次反击，造成 {perTrigger} 点伤害。";
        }
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：摆出反击架势 / 蓄势（spell）；不影响架势 Power 与数值。
        ArtoriaAnim.PlaySpell(Owner.Creature);
        int extra = (int)DynamicVars["ExtraPerCounter"].BaseValue;
        await PowerCmd.Apply<CounterStancePower>(choiceContext, Owner.Creature, (decimal)extra, Owner.Creature, this);
        CounterStancePower? stance = Owner.Creature.Powers.OfType<CounterStancePower>().FirstOrDefault();
        if (stance != null && CurrentUpgradeLevel >= 2)
        {
            int perTrigger = (int)DynamicVars["FinishPerTrigger"].BaseValue;
            if (perTrigger > stance.FinishPerTrigger)
            {
                stance.FinishPerTrigger = perTrigger;
            }
        }
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars["ExtraPerCounter"].UpgradeValueBy(2m); // 2 -> 4
        }
        // ++：追加回合结束终结伤害（FinishPerTrigger = 2），每次反击额外伤害保持 + 后的 4。
    }
}
