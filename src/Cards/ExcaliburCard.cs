using System.Collections.Generic;
using System.Threading.Tasks;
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
/// 费用 2；最低辉光要求 8 点；使用时消耗全部辉光，对所有敌人造成每点辉光 2 点伤害；
/// 使用后立即生成一张新的 Excalibur 加入手牌（同样具有保留效果）。
/// 不能触发自身的辉光获取；不足 8 点辉光时不可打出。
/// 强化（+）：每点辉光的伤害 2 -> 3。
/// 强化（++）：最低辉光要求 8 -> 6。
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
        ("description", "保留。消耗全部辉光，对所有敌人造成每点辉光 {DamagePerGlow:diff()} 点伤害。最低需要 {GlowCost:diff()} 点辉光。使用后生成一张新的 Excalibur 加入手牌。\n当前辉光：{GlowNow}（可用：{GlowReady}）\n{TierText}")
    };

    protected override string TierText => CurrentUpgradeLevel switch
    {
        0 => "强化（+）：每点辉光的伤害 +1。强化（++）：最低辉光要求降低 2 点。",
        1 => "已强化一次（+）。强化（++）：最低辉光要求降低 2 点。",
        _ => "已强化两次（++）。"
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
        var combatState = player.Creature.CombatState;
        if (combatState == null)
        {
            return;
        }

        int need = (int)DynamicVars["GlowCost"].BaseValue;
        int glow = GlowPower.GetAmount(player.Creature);
        if (glow < need)
        {
            return;
        }

        int perGlow = (int)DynamicVars["DamagePerGlow"].BaseValue;
        int damage = glow * perGlow;

        // 使用：消耗全部辉光。
        await PowerCmd.Remove<GlowPower>(player.Creature);

        if (damage > 0)
        {
            await DamageCmd.Attack((decimal)damage)
                .FromCard(this, cardPlay)
                .TargetingAllOpponents(combatState)
                .Execute(choiceContext);
        }

        // 使用后立即生成一张新的 Excalibur 进入手牌（保留效果由卡牌自身关键字提供）。
        CardModel regenerated = combatState.CreateCard<ExcaliburCard>(player);
        await CardPileCmd.AddGeneratedCardToCombat(regenerated, PileType.Hand, player, CardPilePosition.Top);
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars["DamagePerGlow"].UpgradeValueBy(1m); // 2 -> 3
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["GlowCost"].UpgradeValueBy(-2m); // 8 -> 6
        }
    }
}
