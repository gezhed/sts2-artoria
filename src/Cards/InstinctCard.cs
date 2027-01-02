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
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Cards;

/// <summary>
/// 直感（技能牌，1 费，普通）。
/// 选择一名敌人，根据其当前意图产生对应效果：
///  · 攻击意图：获得 6 点格挡；
///  · 防御或强化意图：获得 1 点临时力量（持续至敌方回合结束）；
///  · 施加减益意图：获得 1 层神器；
///  · 添加负面牌意图：阻止该敌人本次行动添加的一张负面牌（在其添加负面牌的实际结算过程中拦截）。
/// 无法识别或不适用于上述类别的意图不会触发任何效果。
/// 强化（+）：各项效果数值提高（9 格挡 / 2 临时力量 / 2 层神器 / 阻止 2 张）。
/// 强化（++）：目标从“选择一名敌人”变为“对所有敌人分别生效”，每个敌人按各自当前意图独立结算。
/// </summary>
public sealed class InstinctCard : ArtoriaCard
{
    protected override string ArtKey => "rage";

    public InstinctCard() : base(1, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    /// <summary>++ 之后目标变为所有敌人（按各自意图分别结算）。</summary>
    public override TargetType TargetType =>
        CurrentUpgradeLevel >= 2 ? TargetType.AllEnemies : TargetType.AnyEnemy;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new BlockVar(6m, ValueProp.Move),
        new DynamicVar("TempStrength", 1m),
        new DynamicVar("Artifact", 1m),
        new DynamicVar("NegateCards", 1m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "直感"),
        ("description", "{LevelNote}\n- 攻击：获得 {Block:diff()} 点格挡。\n- 防御或强化：获得 {TempStrength:diff()} 点临时力量，持续至反击阶段结束。\n- 施加减益：获得 {Artifact:diff()} 层神器。\n- 添加负面牌：阻止其本次行动添加 {NegateCards:diff()} 张负面牌。")
    };

    /// <summary>++ 起改为对所有敌人分别生效；未强化与 + 仍是选择一名敌人。</summary>
    protected override string LevelNote => CurrentUpgradeLevel >= 2 ? "对所有敌人分别生效，根据各自当前意图获得对应效果：" : "选择一名敌人，根据其当前意图获得对应效果：";

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：短暂警觉 / 准备（spell）；不影响下方意图判定与数值。
        ArtoriaAnim.PlaySpell(Owner.Creature);
        var me = Owner.Creature;
        var combatState = me.CombatState;
        if (combatState == null)
        {
            return;
        }

        if (CurrentUpgradeLevel >= 2)
        {
            foreach (Creature enemy in combatState.GetOpponentsOf(me).Where(e => e.IsAlive).ToList())
            {
                await ResolveForEnemy(choiceContext, enemy, cardPlay);
            }
        }
        else if (cardPlay.Target != null)
        {
            await ResolveForEnemy(choiceContext, cardPlay.Target, cardPlay);
        }
    }

    private async Task ResolveForEnemy(PlayerChoiceContext choiceContext, Creature enemy, CardPlay cardPlay)
    {
        var me = Owner.Creature;
        if (enemy == null || enemy.IsDead)
        {
            return;
        }
        var monster = enemy.Monster;
        if (monster == null)
        {
            return;
        }
        var intents = monster.NextMove?.Intents;
        if (intents == null || intents.Count == 0)
        {
            return;
        }

        bool attack = false;
        bool defendOrBuff = false;
        bool debuff = false;
        bool statusCards = false;

        foreach (AbstractIntent intent in intents)
        {
            switch (intent.IntentType)
            {
                case IntentType.Attack:
                case IntentType.DeathBlow:
                    attack = true;
                    break;
                case IntentType.Defend:
                case IntentType.Buff:
                    defendOrBuff = true;
                    break;
                case IntentType.Debuff:
                case IntentType.DebuffStrong:
                case IntentType.CardDebuff:
                    debuff = true;
                    break;
                case IntentType.StatusCard:
                    statusCards = true;
                    break;
                default:
                    // Unknown / Hidden / Stun / Sleep / Escape / Heal / Summon 等无法识别或不适用：不触发任何效果。
                    break;
            }
        }

        if (attack)
        {
            await CreatureCmd.GainBlock(me, DynamicVars.Block, cardPlay, false);
        }
        if (defendOrBuff)
        {
            await PowerCmd.Apply<ManaBurstStrengthPower>(choiceContext, me, DynamicVars["TempStrength"].BaseValue, me, this);
        }
        if (debuff)
        {
            await PowerCmd.Apply<ArtifactPower>(choiceContext, me, DynamicVars["Artifact"].BaseValue, me, this);
        }
        if (statusCards)
        {
            await InsightGuardPower.AddBlock(choiceContext, me, enemy, (int)DynamicVars["NegateCards"].BaseValue, this);
        }
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars.Block.UpgradeValueBy(3m);              // 6 -> 9
            DynamicVars["TempStrength"].UpgradeValueBy(1m);     // 1 -> 2
            DynamicVars["Artifact"].UpgradeValueBy(1m);         // 1 -> 2
            DynamicVars["NegateCards"].UpgradeValueBy(1m);      // 1 -> 2
        }
        // CurrentUpgradeLevel >= 2：范围变化由 TargetType 与 OnPlay 的分支处理，数值保持 + 之后的水平。
    }
}
