using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Cards;

/// <summary>
/// 风王铁槌（攻击牌，1 费，罕见，由风王结界生成）。
/// 对一名敌人造成相当于当前格挡 75% 的伤害（向下取整）；不消耗格挡；
/// 将一张「风王结界」加入抽牌堆；消耗。
/// 强化（+）：伤害倍率 75% -> 90%。
/// 强化（++）：伤害倍率 90% -> 100%，并额外降低 1 点费用（费用 1 -> 0）。
/// 伤害按“打出时的格挡值”计算，然后作为一次普通的攻击伤害（DamageCmd.Attack）结算：
/// 会照常吃力量、易伤等原生攻击修正，不会在此基础上再乘第二遍倍率；不消耗格挡。
/// </summary>
public sealed class StrikeAirCard : ArtoriaCard
{
    protected override string ArtKey => "body_slam";

    public StrikeAirCard() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Percent", 75m)
    };

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        new CardKeyword[] { CardKeyword.Exhaust };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "风王铁槌"),
        ("description", "对一名敌人造成相当于当前格挡 {Percent:diff()}% 的伤害（向下取整）。将一张「风王结界」加入抽牌堆。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：让随后 AttackCommand 的「Attack」触发改用 fsm_attack_ex（有力量感的挥剑）；
        // 只设置一个短时的表现标记，不改变伤害、倍率、费用与结算顺序。
        ArtoriaAnim.RequestHeavyAttack(Owner.Creature);
        // 纯表现：记录本次攻击目标，让随后 fsm_attack_ex 的靠近位移冲向所选敌人（不影响伤害目标/数值）。
        ArtoriaAnim.SetAttackTarget(Owner.Creature, cardPlay.Target);
        var me = Owner.Creature;
        var combatState = me.CombatState;
        if (combatState == null)
        {
            return;
        }

        // 按“打出时的格挡值”计算，向下取整。
        decimal percent = DynamicVars["Percent"].BaseValue;
        int block = Math.Max(0, me.Block);
        int damage = (int)Math.Floor(block * percent / 100m);

        if (cardPlay.Target != null && damage > 0)
        {
            await DamageCmd.Attack((decimal)damage)
                .FromCard(this, cardPlay)
                .Targeting(cardPlay.Target)
                .Execute(choiceContext);
        }

        // 不消耗格挡：这里不调用任何 LoseBlock。

        // 生成一张风王结界加入抽牌堆。
        CardModel generated = combatState.CreateCard<InvisibleAirCard>(Owner);
        await CardPileCmd.AddGeneratedCardToCombat(generated, PileType.Draw, Owner, CardPilePosition.Bottom);
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars["Percent"].UpgradeValueBy(15m); // 75% -> 90%
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["Percent"].UpgradeValueBy(10m); // 90% -> 100%
            EnergyCost.UpgradeBy(-1); // 1 -> 0
        }
    }
}
