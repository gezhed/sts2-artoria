using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Artoria.Cards;

/// <summary>
/// 茶泡饭（食物转换牌；0 费技能，消耗，Token）。
/// 消耗全部辉光，每消耗 2 点辉光抽 1 张牌（向下取整，例如 11 点辉光 → 消耗 11 点、抽 5 张牌）。
/// 由「先吃饭吧」三选一生成，不进入永久牌组。
/// </summary>
public sealed class OchazukeCard : GlowConvertCard
{
    protected override string ArtKey => "second_wind";

    protected override bool ConsumesAllGlow => true;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("GlowPerDraw", 2m),
        new DynamicVar("DrawCards", 1m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "茶泡饭"),
        ("description", "消耗全部辉光，每消耗 {GlowPerDraw} 点辉光抽 {DrawCards} 张牌（向下取整）。")
    };

    protected override async Task GrantRewardAsync(PlayerChoiceContext choiceContext, Player player, int consumedGlow)
    {
        int per = (int)DynamicVars["GlowPerDraw"].BaseValue;
        int drawPer = (int)DynamicVars["DrawCards"].BaseValue;
        if (per <= 0)
        {
            return;
        }
        int draw = (consumedGlow / per) * drawPer; // 整数除法 = 向下取整
        if (draw > 0)
        {
            await CardPileCmd.Draw(choiceContext, (decimal)draw, player);
        }
    }
}
