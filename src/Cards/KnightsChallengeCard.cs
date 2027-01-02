using System;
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
/// 决斗宣告（技能牌，1 费，罕见，选择一名敌人）。
/// 指定一名敌人为集火目标：在接下来的反击阶段（到下一个敌方回合结束）中，
/// 阿尔托莉雅造成的所有反击伤害（狮心反击 / 王之守护 / 寸步不让）都集中攻击该目标，而不再攻击触发反击的敌人。
/// 集火状态保存在共享的 CounterPower 上。
/// 「决斗宣告」还会在本回合临时提高反击组数上限：每名敌人每回合上限变为 3 × 敌方攻击者数量
/// （= 打出时场上存活的敌人数），在本次反击阶段结束时恢复基础 3 组（由 CounterPhase.CleanupAsync 清除）。
/// 强化（+）：集火期间每次反击额外造成 2 点伤害。
/// 强化（++）：保持 +2 的额外伤害，集火效果延续至下一次反击阶段（共 2 个敌方回合；基础 / + 仅 1 个）。
/// </summary>
public sealed class KnightsChallengeCard : ArtoriaCard
{
    protected override string ArtKey => "taunt";

    public KnightsChallengeCard() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("FocusBonus", 2m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "决斗宣告"),
        ("description", "选择一名敌人。{LevelNote}")
    };

    protected override string LevelNote
    {
        get
        {
            string stages = CurrentUpgradeLevel >= 2 ? "2" : "1";
            string text = $"接下来的 {stages} 个反击阶段（敌方回合结束后）中，你的反击均攻击该敌人。";
            if (CurrentUpgradeLevel >= 1)
            {
                int bonus = (int)DynamicVars["FocusBonus"].BaseValue;
                text += $"每次反击攻击额外造成 {bonus} 点伤害。";
            }
            text += "本回合中，每名敌人每回合的反击次数上限临时提高至 3×敌方攻击者数量。";
            return text;
        }
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：举剑下达挑战（spell）；不影响集火目标、阶段与数值。
        ArtoriaAnim.PlaySpell(Owner.Creature);
        Creature? target = cardPlay.Target;
        var me = Owner.Creature;
        if (target == null || !target.IsAlive || target.Side == me.Side)
        {
            return;
        }

        // 集火是共享反击核心（CounterPower）的一部分：没有迎击 / 王之守护时，按既有约定以基础反击伤害 2 建立核心
        // （SelfRetaliateEnabled=false：集火本身不会让阿尔托莉雅获得“受击自动反击”）。
        if (!me.Powers.OfType<CounterPower>().Any())
        {
            await PowerCmd.Apply<CounterPower>(choiceContext, me, 2m, me, this);
        }
        CounterPower? counter = me.Powers.OfType<CounterPower>().FirstOrDefault();
        if (counter == null)
        {
            return;
        }

        int stages = CurrentUpgradeLevel >= 2 ? 2 : 1;
        int bonus = CurrentUpgradeLevel >= 1 ? (int)DynamicVars["FocusBonus"].BaseValue : 0;
        counter.SetFocus(target, stages, bonus);

        // 本回合临时提高反击组数上限：每名敌人每回合 3 × 敌方攻击者数量（打出时场上存活的敌人数）。
        // 仅本次反击阶段有效，阶段结束时由 CounterPhase.CleanupAsync 清除并恢复基础 3 组。
        int attackerCount = me.CombatState?.Enemies.Count(e => e != null && e.IsAlive) ?? 0;
        counter.SetTempMaxPerEnemyPerTurn(CounterPower.MaxPerEnemyPerTurn * Math.Max(1, attackerCount));
    }

    protected override void OnUpgrade()
    {
        // 两次强化的效果由 CurrentUpgradeLevel 在 OnPlay（额外伤害 / 阶段数）与 LevelNote 中体现；
        // FocusBonus 的数值 2 只在 + / ++ 时读取。这里没有需要修改的 DynamicVar。
    }
}
