using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace Artoria.Cards;

/// <summary>
/// Excalibur 宝具卡（固有遗物 Excalibur 在每场战斗开始时固定加入手牌；使用后立即生成一张新的）。
/// 强化方案（2027-01-01 最新确定）：
///  · 基础：费用 2，每点辉光伤害 2，最低辉光 8；
///  · +：费用 1，每点辉光伤害 2，最低辉光 8；
///  · ++：费用 1，每点辉光伤害 3，最低辉光 8（不再降低最低辉光要求）。
/// 使用时消耗全部辉光，对所有敌人造成每点辉光 X 点伤害；使用后生成一张新的 Excalibur 加入手牌（同样具有保留）。
///
/// 演出与结算时序（2027-01-01 重做）：
///  · ExcaliburCard.OnPlay 现在会 await ArtoriaAnim.PlayNobleAsync，宝具卡牌动作直到完整 NP_actor（17.5 秒）收招结束才完成；
///  · 在 NP_actor 的伤害节点（动画自身 12.2 秒，来自 FGO 原始 USFGOActorBattleActionEvent(Actor/Damage)）才结算：
///    消耗全部辉光 → DamageCmd.Attack(FromCard + WithNoAttackerAnim) 对全体敌人结算 → 生成新的 Excalibur；
///  · 演出期间 ArtoriaNoblePatch 挂起战斗结束判定（即使一击击杀全部敌人也不会提前切场景），
///    Harmony 前缀吞掉受击/普通技能等动画触发，避免覆盖正在播放的 NP_actor；死亡/节点销毁/战斗结束才终止演出；
///  · 17.5 秒完整演出播完后回到 stand 待机；无论动画是否异常中断，消耗/伤害/生成新牌都恰好执行一次。
/// </summary>
public sealed class ExcaliburCard : ArtoriaCard
{
    protected override string ArtKey => "impervious";

    public ExcaliburCard() : base(2, CardType.Attack, CardRarity.Token, TargetType.AllEnemies)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("DamagePerGlow", 2m),
        new DynamicVar("GlowCost", 8m)
    };

    public override IEnumerable<CardKeyword> CanonicalKeywords => new CardKeyword[]
    {
        CardKeyword.Retain,
        CardKeyword.Exhaust
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "Excalibur · 誓约胜利之剑"),
        ("description", "消耗全部辉光，对所有敌人造成每点辉光 {DamagePerGlow:diff()} 点伤害。至少需要 {GlowCost:diff()} 点辉光。\n使用后，将一张新的 Excalibur 加入手牌。\n当前辉光：{GlowNow}（可用：{GlowReady}）")
    };

    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        int glow = Owner != null ? GlowPower.GetAmount(Owner.Creature) : 0;
        int need = (int)DynamicVars["GlowCost"].BaseValue;
        description.Add("GlowNow", glow);
        description.Add("GlowReady", glow >= need ? "是" : "否");
    }

    /// <summary>辉光不足时不可打出。</summary>
    protected override bool IsPlayable =>
        Owner != null && GlowPower.GetAmount(Owner.Creature) >= (int)DynamicVars["GlowCost"].BaseValue;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var player = Owner;
        if (player == null)
        {
            return;
        }
        var me = player.Creature;
        var combatState = me.CombatState;
        if (combatState == null)
        {
            return;
        }

        int need = (int)DynamicVars["GlowCost"].BaseValue;
        int glow = GlowPower.GetAmount(me);
        if (glow < need)
        {
            return;
        }

        int perGlow = (int)DynamicVars["DamagePerGlow"].BaseValue;
        int damage = glow * perGlow;

        // 完整的异步宝具演出：等待 NP_actor 到伤害节点（12.2s）→ 结算 → 等到 17.5s 收招播完 → 回待机。
        // onHit 只在命中节点调用一次；即使动画缺失/被中断，PlayNobleAsync 也保证恰好调用一次，不会丢失宝具效果。
        await ArtoriaAnim.PlayNobleAsync(me, async () =>
        {
            // 消耗全部辉光（清除整个 GlowPower，一次性清空全部层数）。
            await PowerCmd.Remove<GlowPower>(me);

            // 伤害在命中时点通过 AttackCommand 结算（吃力量/易伤等原生修正），但动画由上面的 NP_actor 演出负责，不再触发默认 Attack 动画。
            if (damage > 0)
            {
                await DamageCmd.Attack((decimal)damage)
                    .FromCard(this, cardPlay)
                    .WithNoAttackerAnim()
                    .TargetingAllOpponents(combatState)
                    .Execute(choiceContext);
            }

            // 使用后在命中时点立即生成一张新的 Excalibur 进入手牌（保留效果由卡牌自身关键字提供）。
            CardModel regenerated = combatState.CreateCard<ExcaliburCard>(player);
            await CardPileCmd.AddGeneratedCardToCombat(regenerated, PileType.Hand, player, CardPilePosition.Top);
        });
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            EnergyCost.UpgradeBy(-1); // 费用 2 -> 1；每点辉光伤害仍为 2，最低辉光仍为 8
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["DamagePerGlow"].UpgradeValueBy(1m); // 2 -> 3；费用保持 1，最低辉光仍为 8（不再降低）
        }
    }
}
