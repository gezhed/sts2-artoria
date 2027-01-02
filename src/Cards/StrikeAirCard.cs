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
/// 风王铁槌（攻击牌，1 费，Token，由风王结界生成；不进入正常随机卡牌奖励）。
/// 对一名敌人造成相当于当前格挡 75% 的伤害（向下取整）；不消耗格挡；
/// 将一张「风王结界」加入抽牌堆；消耗。
/// 强化（+）：伤害倍率 75% -> 90%。
/// 强化（++）：伤害倍率 90% -> 100%，并额外降低 1 点费用（费用 1 -> 0）。
/// 伤害按“打出时的格挡值”计算，然后作为一次普通的攻击伤害（DamageCmd.Attack）结算：
/// 会照常吃力量、易伤等原生攻击修正，不会在此基础上再乘第二遍倍率；不消耗格挡。
/// 动画与伤害同步（2027-01-01）：播放 fsm_attack_ex 并靠近所选目标 → 等待 Spine 的 ATTACK_HIT 事件（@1.5s，轨道时间兜底）
/// 在命中帧才结算伤害（上条伤害值作为 AttackCommand 的数值）→ 等片段播完收招回位 → 再生成风王结界。
/// </summary>
public sealed class StrikeAirCard : ArtoriaCard
{
    protected override string ArtKey => "body_slam";

    public StrikeAirCard() : base(1, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy)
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
        ("description", "对一名敌人造成相当于当前格挡 {Percent:diff()}% 的伤害（向下取整）。将一张「风王结界」加入抽牌堆底。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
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
            var target = cardPlay.Target;
            // 重击（fsm_attack_ex）与伤害同步：靠近所选中敌人 → 等到命中事件 ATTACK_HIT（@1.5s）→ 在命中帧结算 → 收招回位。
            await ArtoriaAnim.PerformAttackAsync(me, target, heavy: true, onHit: async () =>
            {
                await DamageCmd.Attack((decimal)damage)
                    .FromCard(this, cardPlay)
                    .WithNoAttackerAnim()
                    .Targeting(target)
                    .Execute(choiceContext);
            });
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
