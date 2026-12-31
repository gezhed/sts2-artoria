using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Artoria.Cards;

/// <summary>
/// 王之守护（能力牌，1 费，罕见）。
/// 本场战斗中，阿尔托莉雅的盟友受到的攻击伤害按分担比例降低，被减免的部分转移给阿尔托莉雅
/// （转移的伤害照常经过阿尔托莉雅自己的格挡判定）；盟友受到敌人攻击时对攻击者反击一次，
/// 与骑士王的迎击共享“每个敌人每回合 3 次”的反击上限。
/// 基础版：每次打出分担比例 +10%（上限 40%），消耗。
/// 强化（+）：每次打出分担比例 +15%，仍消耗。
/// 强化（++）：移除消耗，可在战斗中再次打出并继续叠加分担比例（上限 40%）。
/// </summary>
public sealed class KingsGuardCard : ArtoriaCard
{
    protected override string ArtKey => "barricade";

    public KingsGuardCard() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("SharePerPlay", 10m),
        new DynamicVar("ShareCap", 40m)
    };

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        new CardKeyword[] { CardKeyword.Exhaust };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "王之守护"),
        ("description", "本场战斗中，你的盟友受到的攻击伤害降低，被减免的伤害转移给你（经过你的格挡判定）。盟友受到敌人攻击时，对攻击者反击一次（与骑士王的迎击共享每个敌人每回合 3 次的上限）。每次打出使分担比例提高 {SharePerPlay:diff()}%，最高 {ShareCap:diff()}%。{LevelNote}")
    };

    /// <summary>++ 移除了消耗；只有 ++ 的卡面才写出“可重复打出、继续叠加”这一已生效的机制。</summary>
    protected override string LevelNote => CurrentUpgradeLevel >= 2 ? "可重复打出，继续叠加分担比例。" : "";

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：守护姿态（spell02）；不影响下方数值与 Power。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        KingsGuardPower? existing = Owner.Creature.Powers.OfType<KingsGuardPower>().FirstOrDefault();
        int currentShare = existing?.Amount ?? 0;
        int gain = (int)DynamicVars["SharePerPlay"].BaseValue;
        int cap = (int)DynamicVars["ShareCap"].BaseValue;

        int newShare = Math.Min(cap, currentShare + gain);
        int delta = newShare - currentShare;

        if (existing == null || delta > 0)
        {
            await PowerCmd.Apply<KingsGuardPower>(choiceContext, Owner.Creature, delta, Owner.Creature, this);
        }

        // 反击是共享系统：没有骑士王的迎击时，王之守护也要保证反击核心存在（基础反击伤害 2 点）。
        if (!Owner.Creature.Powers.OfType<CounterPower>().Any())
        {
            await PowerCmd.Apply<CounterPower>(choiceContext, Owner.Creature, 2m, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars["SharePerPlay"].UpgradeValueBy(5m); // 10% -> 15%
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            RemoveKeyword(CardKeyword.Exhaust);
        }
    }
}
