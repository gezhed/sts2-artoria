using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Cards;

/// <summary>
/// 寸步不让（技能牌，1 费，普通）。
/// 获得 8 点格挡；本回合中（持续到下一个敌方回合结束），阿尔托莉雅下一次完全格挡敌人攻击时，额外触发一次反击。
/// 「完全格挡」按整次攻击动作判断：该次攻击对阿尔托莉雅没有造成任何实际生命伤害（多段攻击需所有段都无伤）。
/// 触发后消耗本效果（只触发一次）；额外反击进入共享 CounterPower.Retaliate（遵循 3 次上限、集火与反击架势等）。
/// 强化（+）：格挡 8 -> 11。
/// 强化（++）：这次额外反击的伤害额外提高 3 点（保持 + 的 11 格挡）。
/// </summary>
public sealed class UnmovingCard : ArtoriaCard
{
    protected override string ArtKey => "unmovable";

    public UnmovingCard() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new BlockVar(8m, ValueProp.Move),
        new DynamicVar("ExtraCounterDamage", 3m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "寸步不让"),
        ("description", "获得 {Block:diff()} 点格挡。直到敌方回合结束，敌人下一次攻击未对你造成生命伤害时，会在反击阶段额外触发 1 组反击。{LevelNote}")
    };

    protected override string LevelNote
    {
        get
        {
            if (CurrentUpgradeLevel < 2)
            {
                return "";
            }
            int bonus = (int)DynamicVars["ExtraCounterDamage"].BaseValue;
            return $"这次额外反击的每次攻击伤害提高 {bonus} 点。";
        }
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：持剑格挡 / 守护姿态（spell02）；不影响格挡数值与哨兵 Power。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay, false);
        await PowerCmd.Apply<UnmovingPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        UnmovingPower? power = Owner.Creature.Powers.OfType<UnmovingPower>().FirstOrDefault();
        if (power != null && CurrentUpgradeLevel >= 2)
        {
            int bonus = (int)DynamicVars["ExtraCounterDamage"].BaseValue;
            if (bonus > power.BonusDamage)
            {
                power.BonusDamage = bonus;
            }
        }
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars.Block.UpgradeValueBy(3m); // 8 -> 11
        }
        // ++：额外的反击伤害提高（ExtraCounterDamage = 3），只在 CurrentUpgradeLevel >= 2 时读取。
    }
}
