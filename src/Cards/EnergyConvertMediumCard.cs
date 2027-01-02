using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Artoria.Cards;

/// <summary>
/// 中型转换牌（能量转换牌 · 中；0 费技能，消耗，Token）。
/// 消耗 9 点辉光，获得 3 点能量。由「龙之炉心」三选一生成，不进入永久牌组。
/// </summary>
public sealed class EnergyConvertMediumCard : GlowConvertCard
{
    protected override string ArtKey => "inflame";

    protected override bool ConsumesAllGlow => false;

    protected override int GlowCost => (int)DynamicVars["GlowCost"].BaseValue;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("GlowCost", 9m),
        new DynamicVar("GainEnergy", 3m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "中型转换牌"),
        ("description", "消耗 {GlowCost} 点辉光，获得 {GainEnergy} 点能量。")
    };

    protected override async Task GrantRewardAsync(PlayerChoiceContext choiceContext, Player player, int consumedGlow)
    {
        int gain = (int)DynamicVars["GainEnergy"].BaseValue;
        if (gain > 0)
        {
            await PlayerCmd.GainEnergy((decimal)gain, player);
        }
    }
}
