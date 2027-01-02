using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Artoria.Cards;

/// <summary>
/// 王者威仪（能力牌，2 费，稀有；目标自己；不消耗）。
///  · 本场战斗中，此后每累计获得 {Threshold} 点辉光，获得 1 点力量；
///    累计进度达到阈值后扣除阈值并保留余数，单次获得超过阈值时按倍数结算。
///  · 只统计打出本牌之后新获得的辉光（监听原版 GlowPower 正增量）；消耗辉光不影响累计进度。
///  · 力量走原版 StrengthPower（RoyalMajestyPower 内施加）。
///  · 重复打出时只允许降低当前生效的阈值（不能提高），保留累计进度；
///    降低后已有进度达到/超过新阈值时立即结算力量并保留余数（见 RoyalMajestyPower.TryLowerThresholdAsync）。
///  · 强化（+）：阈值 8 → 7。
///  · 强化（++）：阈值 7 → 6，并在打出时额外获得 1 点力量（即使已有阈值为 6 也照常给予）。
/// </summary>
public sealed class RoyalMajestyCard : ArtoriaCard
{
    protected override string ArtKey => "demon_form";

    public RoyalMajestyCard() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Threshold", 8m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "王者威仪"),
        ("description", "本场战斗中，此后你每累计获得 {Threshold:diff()} 点辉光，获得 1 点力量。{LevelNote}")
    };

    /// <summary>只有 ++ 阶段才显示「打出时，额外获得 1 点力量」。</summary>
    protected override string LevelNote =>
        CurrentUpgradeLevel >= 2 ? "\n打出时，额外获得 1 点力量。" : "";

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：举剑展开王威（spell02）；不影响下方辉光累计/原版力量逻辑。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        Creature me = Owner.Creature;
        int threshold = (int)DynamicVars["Threshold"].BaseValue;
        RoyalMajestyPower? existing = me.Powers.OfType<RoyalMajestyPower>().FirstOrDefault();
        if (existing != null)
        {
            // 重复打出：只允许降低阈值（只降不升），保留累计进度；降低后由 Power 按新阈值立即结算溢出进度。
            await existing.TryLowerThresholdAsync(choiceContext, threshold);
        }
        else
        {
            await PowerCmd.Apply<RoyalMajestyPower>(choiceContext, me, (decimal)threshold, me, this);
        }
        if (CurrentUpgradeLevel >= 2)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, me, 1m, me, this, false);
        }
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars["Threshold"].UpgradeValueBy(-1m); // + ：8 -> 7
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            DynamicVars["Threshold"].UpgradeValueBy(-1m); // ++ ：7 -> 6
        }
    }
}
