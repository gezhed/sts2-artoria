using System.Collections.Generic;
using Artoria.Character;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;

namespace Artoria.Cards;

/// <summary>
/// 阿尔托莉雅卡牌基类。
/// 亚瑟王传奇：所有卡牌都可以强化两次。
/// 游戏原生 CardModel 已提供 CurrentUpgradeLevel / MaxUpgradeLevel / 存档读写 / 升级重放，
/// 这里只需把 MaxUpgradeLevel 覆写为 2，并在每张卡的 OnUpgrade() 中按 CurrentUpgradeLevel 分支。
/// 卡牌标题按等级显示为 名称 / 名称+ / 名称++。
/// </summary>
[Pool(typeof(ArtoriaCardPool))]
public abstract class ArtoriaCard : CustomCardModel
{
    protected ArtoriaCard(int baseCost, CardType type, CardRarity rarity, TargetType target)
        : base(baseCost, type, rarity, target)
    {
    }

    /// <summary>亚瑟王传奇：可强化两次。</summary>
    public override int MaxUpgradeLevel => 2;

    /// <summary>+1 显示为 “+”，+2 显示为 “++”。</summary>
    public override string Title
    {
        get
        {
            string t = TitleLocString.GetFormattedText();
            if (CurrentUpgradeLevel <= 0)
            {
                return t;
            }
            return CurrentUpgradeLevel == 1 ? t + "+" : t + "++";
        }
    }

    // ---- 占位卡图：复用原版铁甲战士的卡图，保证无 pck 资源的情况下也能正常显示 ----
    protected virtual string ArtKey => "strikeironclad";

    public override string PortraitPath =>
        ImageHelper.GetImagePath("atlases/card_atlas.sprites/ironclad/" + ArtKey + ".tres");

    public override string BetaPortraitPath => PortraitPath;

    protected override string PortraitPngPath =>
        ImageHelper.GetImagePath("packed/card_portraits/ironclad/" + ArtKey + ".png");

    /// <summary>向卡面描述注入 {TierText}（按当前强化等级给出机制说明）。</summary>
    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        description.Add("TierText", TierText);
    }

    protected virtual string TierText => CurrentUpgradeLevel switch
    {
        0 => "强化（+）与强化（++）各有不同的成长。",
        1 => "已强化一次（+），可再次强化至（++）。",
        _ => "已强化两次（++）。"
    };
}
