using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Artoria.Cards;

/// <summary>
/// 饭团（食物转换牌；0 费技能，消耗，Token）。
/// 消耗 8 点辉光，抽 4 张牌。由「先吃饭吧」三选一生成，不进入永久牌组。
/// </summary>
public sealed class OnigiriCard : GlowConvertCard
{
    protected override string ArtKey => "taunt";

    protected override bool ConsumesAllGlow => false;

    protected override int GlowCost => (int)DynamicVars["GlowCost"].BaseValue;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("GlowCost", 8m),
        new DynamicVar("DrawCards", 4m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "饭团"),
        ("description", "消耗 {GlowCost} 点辉光，抽 {DrawCards} 张牌。")
    };

    protected override async Task GrantRewardAsync(PlayerChoiceContext choiceContext, Player player, int consumedGlow)
    {
        int draw = (int)DynamicVars["DrawCards"].BaseValue;
        if (draw > 0)
        {
            await CardPileCmd.Draw(choiceContext, (decimal)draw, player);
        }
    }
}
