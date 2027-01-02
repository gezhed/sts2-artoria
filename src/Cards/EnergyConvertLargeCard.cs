using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Artoria.Cards;

/// <summary>
/// 大型转换牌（能量转换牌 · 大；0 费技能，消耗，Token）。
/// 消耗全部辉光，每消耗 3 点辉光获得 1 点能量（向下取整，例如 10 点辉光 → 消耗 10 点、获得 3 点能量）。
/// 由「龙之炉心」三选一生成，不进入永久牌组。
/// </summary>
public sealed class EnergyConvertLargeCard : GlowConvertCard
{
    protected override string ArtKey => "demon_form";

    protected override bool ConsumesAllGlow => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("GlowPerEnergy", 3m),
        new DynamicVar("GainEnergy", 1m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "大型转换牌"),
        ("description", "消耗全部辉光，每消耗 {GlowPerEnergy} 点辉光获得 {GainEnergy} 点能量（向下取整）。")
    };

    protected override async Task GrantRewardAsync(PlayerChoiceContext choiceContext, Player player, int consumedGlow)
    {
        int per = (int)DynamicVars["GlowPerEnergy"].BaseValue;
        int gainPer = (int)DynamicVars["GainEnergy"].BaseValue;
        if (per <= 0)
        {
            return;
        }
        int gain = (consumedGlow / per) * gainPer; // 整数除法 = 向下取整
        if (gain > 0)
        {
            await PlayerCmd.GainEnergy((decimal)gain, player);
        }
    }
}
