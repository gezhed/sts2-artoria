using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Cards;

/// <summary>
/// 风王连舞（攻击牌，1 费，罕见；目标一名敌人；不消耗）。
///  · 对一名敌人造成 3 次 3 点伤害（基础）；+ 每次 4 点；++ 保持每次 4 点。
///  · 一次 AttackCommand 携带 WithHitCount(3)：三次伤害是原版独立伤害结算，
///    正常受力量/易伤等修正，目标死亡后原版循环自动停止，不会对死亡目标继续结算。
///  · 整张牌只产生一次 CardPlay（三次伤害段不计入出牌历史）；不生成卡牌、不消耗/不获得辉光。
///  · 与魔力放出的互动遵循现有规则：一个 AttackCommand 的 AfterAttack 只触发一次临时力量，
///    本牌不额外手动触发。
///  · 动画复用阿尔托莉雅现有普通剑击（PerformAttackAsync），在其命中帧结算整次多段攻击。
///  · 强化（+）：每次伤害 3 → 4。
///  · 强化（++）：不追加其他效果（保持每次 4 点，共 3 次）。
/// </summary>
public sealed class WindKingDanceCard : ArtoriaCard
{
    protected override string ArtKey => "twin_strike";

    public WindKingDanceCard() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(3m, ValueProp.Move),
        new HitCountVar(3)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "风王连舞"),
        ("description", "对一名敌人造成 {HitCount:diff()} 次 {Damage:diff()} 点伤害。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null)
        {
            return;
        }
        var me = Owner.Creature;
        var target = cardPlay.Target;
        decimal baseDamage = DynamicVars.Damage.BaseValue;
        int hits = DynamicVars.HitCount.IntValue;
        // 动画与伤害同步：先播 attack_b 并靠近目标 → 命中帧通过一个 AttackCommand（WithHitCount=3）
        // 逐段独立结算三次伤害 → 收招回位。WithNoAttackerAnim：不再由 AttackCommand 重复播攻击动画。
        await ArtoriaAnim.PerformAttackAsync(me, target, heavy: false, onHit: async () =>
        {
            if (hits <= 0 || baseDamage <= 0)
            {
                return;
            }
            await DamageCmd.Attack(baseDamage)
                .WithHitCount(hits)
                .FromCard(this, cardPlay)
                .WithNoAttackerAnim()
                .Targeting(target)
                .Execute(choiceContext);
        });
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars.Damage.UpgradeValueBy(1m); // + ：每次 3 -> 4
        }
        // ++：保持每次 4 点，不追加其他效果。
    }
}
