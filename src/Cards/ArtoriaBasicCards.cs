using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Cards;

/// <summary>阿尔托莉雅的基础攻击牌「打击」：6 伤害；+ 为 9；++ 为 12。</summary>
public sealed class StrikeArtoria : ArtoriaCard
{
    protected override string ArtKey => "strike_ironclad";

    public StrikeArtoria() : base(1, CardType.Attack, CardRarity.Basic, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new DamageVar(6m, ValueProp.Move) };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "打击"),
        ("description", "造成 {Damage:diff()} 点伤害。")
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
        // 攻击动画与伤害同步：先播放 attack_b 并靠近目标 → 等到 Spine 命中事件（ATTACK_HIT @0.933s，轨道时间兜底）
        // 才在命中帧通过 AttackCommand 结算伤害（WithNoAttackerAnim：不再由 AttackCommand 提前触发默认攻击动画）→ 收招回位。
        await ArtoriaAnim.PerformAttackAsync(me, target, heavy: false, onHit: async () =>
        {
            await DamageCmd.Attack(baseDamage)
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
            DynamicVars.Damage.UpgradeValueBy(3m);
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars.Damage.UpgradeValueBy(3m);
        }
    }
}

/// <summary>阿尔托莉雅的基础防御牌「防御」：5 格挡；+ 为 8；++ 为 11。</summary>
public sealed class DefendArtoria : ArtoriaCard
{
    protected override string ArtKey => "defend_ironclad";

    public DefendArtoria() : base(1, CardType.Skill, CardRarity.Basic, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new BlockVar(5m, ValueProp.Move) };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "防御"),
        ("description", "获得 {Block:diff()} 点格挡。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay, false);
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars.Block.UpgradeValueBy(3m);
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars.Block.UpgradeValueBy(3m);
        }
    }
}
