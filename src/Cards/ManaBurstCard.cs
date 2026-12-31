using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Artoria.Cards;

/// <summary>
/// 魔力放出（技能牌，0 费，罕见）。
/// 设计（2027-01-01 第二轮修正：恢复此前误删的能量恢复效果）：
///  · 基础费用 0；打出时恢复 1 点能量（GainEnergy=1）；每次攻击后获得 1 点临时力量（TempStrength=1）。
///  · `+` 强化：只强化临时力量 1 -> 2；能量恢复仍为 1。
///  · `++` 强化：能量恢复 1 -> 2；临时力量保持 2（不再升到 3）。
/// 费用为 0 不影响能量恢复：OnPlay 里显式调用 PlayerCmd.GainEnergy(GainEnergy, Owner)，实打实地把能量加上去。
/// 攻击后获得临时力量的触发保持原样：
///  · 主动攻击：整次 AttackCommand 结束后触发一次（多段攻击只一次）；
///  · 反击：统一反击阶段中每一击命中结算后触发一次（三连击/四连击各击均可获得，后续击立即吃到新力量）；
///  · 临时力量持续至整个敌方回合与随后的反击阶段结束，阶段末尾统一移除并扣回力量。
/// </summary>
public sealed class ManaBurstCard : ArtoriaCard
{
    protected override string ArtKey => "inflame";

    public ManaBurstCard() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("TempStrength", 1m),
        new DynamicVar("GainEnergy", 1m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "魔力放出"),
        ("description", "打出时恢复 {GainEnergy:diff()} 点能量。\n本回合中，每当你攻击后，获得 {TempStrength:diff()} 点临时力量，持续至反击阶段结束。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：魔力强化 / 举剑蓄力（spell）；不影响下方数值。
        ArtoriaAnim.PlaySpell(Owner.Creature);
        int perAttack = (int)DynamicVars["TempStrength"].BaseValue;
        int gain = (int)DynamicVars["GainEnergy"].BaseValue;
        // 费用为 0 也要真实恢复能量：GainEnergy 直接加在当前战斗能量上（基础/+ 1 点，++ 2 点）。
        await PlayerCmd.GainEnergy((decimal)gain, Owner);
        // 每回合可重复打出叠加本回合的"攻击后获得临时力量"效果。
        await PowerCmd.Apply<ManaBurstAuraPower>(choiceContext, Owner.Creature, perAttack, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars["TempStrength"].UpgradeValueBy(1m); // + ：1 -> 2（能量恢复仍 1）
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["GainEnergy"].UpgradeValueBy(1m);   // ++ ：能量恢复 1 -> 2；临时力量保持 2
        }
    }
}
