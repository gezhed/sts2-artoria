using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Artoria.Cards;

/// <summary>
/// 湖中仙女的加护（技能牌，1 费，罕见；目标自己；不消耗）。
///  · 获得 1 点敏捷和 1 层神器；三种增益都由本牌直接施加，走原版
///    DexterityPower / ArtifactPower / StrengthPower，cardSource = 本牌。
///  · 一张牌给予多个增益只触发一次「骑士王的加护」与一次「人理的守护者」增益奖励
///    （两处判定均按卡牌去重，本牌只把 cardSource 传成本牌）。
///  · 基础版与 + 版不施加力量（力量变量为 0，跳过施加）；只有 ++ 版获得 1 点力量。
///  · 已有同类 Power 时由原版 PowerCmd.Apply 走原版叠加规则。
///  · 强化（+）：敏捷 1 → 2（神器保持 1）。
///  · 强化（++）：额外获得 1 点力量（敏捷 2、神器 1）。
/// </summary>
public sealed class LadyOfTheLakeBlessingCard : ArtoriaCard
{
    protected override string ArtKey => "shrug_it_off";

    public LadyOfTheLakeBlessingCard() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new PowerVar<DexterityPower>(1m),
        new PowerVar<ArtifactPower>(1m),
        new PowerVar<StrengthPower>(0m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "湖中仙女的加护"),
        ("description", "获得 {DexterityPower:diff()} 点敏捷和 {ArtifactPower:diff()} 层神器。{LevelNote}")
    };

    /// <summary>只有 ++ 版已生效的「获得 1 点力量」写进卡面；基础版与 + 版不显示。</summary>
    protected override string LevelNote => CurrentUpgradeLevel >= 2 ? "获得 1 点力量。" : "";

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：湖中祝福（spell02）；不影响下方原版 Power 施加逻辑。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        var me = Owner.Creature;
        decimal dexterity = DynamicVars["DexterityPower"].BaseValue;
        decimal artifact = DynamicVars["ArtifactPower"].BaseValue;
        decimal strength = DynamicVars["StrengthPower"].BaseValue;
        if (dexterity > 0m)
        {
            // cardSource = this：本牌直接给予的增益结算到本牌上。
            await PowerCmd.Apply<DexterityPower>(choiceContext, me, dexterity, me, this);
        }
        if (artifact > 0m)
        {
            await PowerCmd.Apply<ArtifactPower>(choiceContext, me, artifact, me, this);
        }
        // 基础版与 + 版力量变量为 0：不施加力量，只有 ++ 版才施加 1 点力量。
        if (strength > 0m)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, me, strength, me, this);
        }
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars["DexterityPower"].UpgradeValueBy(1m); // + ：敏捷 1 -> 2（神器仍为 1）
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["StrengthPower"].UpgradeValueBy(1m); // ++ ：力量 0 -> 1（敏捷保持 2）
        }
    }
}
