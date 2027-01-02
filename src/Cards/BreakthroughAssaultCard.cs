using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Cards;

/// <summary>
/// 破阵突击（攻击牌，1 费，罕见；目标一名敌人；不消耗）。
///  · 造成 7 点伤害；若本回合此前已打出至少 4 张牌，对目标施加 2 层虚弱。
///  · 先结算攻击，再对仍然存活的目标施加原版 WeakPower（不自行实现减伤）。
///  · 「此前已打出」统一口径：原版 CardPlaysStarted、本回合、本玩家、排除当前这张牌自身；
///    攻击/技能/能力/0 费/生成牌都正常计数，不跨回合累计，不因多段或 Hook 重复计算。
///  · 不消耗/不获得辉光，不生成其他卡牌。
///  · 强化（+）：伤害 7 → 10，虚弱仍为 2 层。
///  · 强化（++）：伤害保持 10，满足条件时虚弱 2 → 3 层。
/// </summary>
public sealed class BreakthroughAssaultCard : ArtoriaCard
{
    protected override string ArtKey => "uppercut";

    public BreakthroughAssaultCard() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(7m, ValueProp.Move),
        new PowerVar<WeakPower>(2m),
        new DynamicVar("Threshold", 4m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "破阵突击"),
        ("description", "造成 {Damage:diff()} 点伤害。若本回合此前已打出至少 {Threshold:diff()} 张牌，对目标施加 {WeakPower:diff()} 层虚弱。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var me = Owner.Creature;
        var target = cardPlay.Target;
        if (target == null)
        {
            return;
        }
        var combatState = me.CombatState;
        if (combatState == null)
        {
            return;
        }
        int threshold = (int)DynamicVars["Threshold"].BaseValue;
        int weakAmount = (int)DynamicVars.Weak.BaseValue;
        // 在攻击结算前读取一次「此前已打出」：排除当前这次 CardPlay 自身，不跨回合。
        bool applyWeak = PlayedEarlierThisTurn(combatState, cardPlay) >= threshold;
        decimal baseDamage = DynamicVars.Damage.BaseValue;
        // 复用阿尔托莉雅普通剑击动画，在命中帧先结算一次原生攻击，再对仍然有效的目标施加虚弱。
        await ArtoriaAnim.PerformAttackAsync(me, target, heavy: false, onHit: async () =>
        {
            if (baseDamage > 0)
            {
                await DamageCmd.Attack(baseDamage)
                    .FromCard(this, cardPlay)
                    .WithNoAttackerAnim()
                    .Targeting(target)
                    .Execute(choiceContext);
            }
            if (applyWeak && weakAmount > 0 && target.IsAlive)
            {
                await PowerCmd.Apply<WeakPower>(choiceContext, target, (decimal)weakAmount, me, this);
            }
        });
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars.Damage.UpgradeValueBy(3m); // + ：7 -> 10（虚弱仍为 2 层）
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars.Weak.UpgradeValueBy(1m); // ++ ：虚弱 2 -> 3（伤害保持 10）
        }
    }
}
