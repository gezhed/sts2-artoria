using System.Collections.Generic;
using System.Linq;
using Artoria.Character;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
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
    protected virtual string ArtKey => "strike_ironclad";

    public override string PortraitPath =>
        ImageHelper.GetImagePath("atlases/card_atlas.sprites/ironclad/" + ArtKey + ".tres");

    public override string BetaPortraitPath => PortraitPath;

    protected override string PortraitPngPath =>
        ImageHelper.GetImagePath("packed/card_portraits/ironclad/" + ArtKey + ".png");

    /// <summary>向卡面描述注入 {LevelNote}（按当前强化等级给出的机制补充，只描述当前等级已经生效的内容）。</summary>
    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        description.Add("LevelNote", LevelNote);
    }

    /// <summary>
    /// 当前强化等级下已经生效的机制补充说明（纯文本，不含 SmartFormat 占位符）。
    /// 卡面只显示“当前等级的效果”，不显示“强化后会怎样”：
    /// 数值部分由描述里的 {X:diff()} 随当前强化等级（DynamicVars 当前值）自动变化；
    /// 只有机制随等级变化（例如 ++ 改为全体生效）时才覆写本属性。
    /// 升级预览时游戏会克隆卡牌并 UpgradeInternal 到下一档再取描述，因此预览卡读到的是下一等级的 LevelNote。
    /// </summary>
    protected virtual string LevelNote => "";

    /// <summary>
    /// 本回合此前已由当前玩家实际开始的 CardPlay 次数（不含当前这一次）。
    /// 统一口径（星之引导 / 破阵突击 / 骑士的从容共用）：直接读原版出牌历史
    /// CombatManager.Instance.History.CardPlaysStarted，只数本回合、本玩家、实际开始的 CardPlay。
    /// 原版在 OnPlay 之前已把当前 CardPlay 记入历史，所以必须排除当前这次；同一张牌模型
    /// 在本回合更早的实际打出仍会计入。卡牌类型（攻击/技能/能力）、费用、是否生成牌都不筛选。
    /// </summary>
    protected int PlayedEarlierThisTurn(ICombatState combatState, CardPlay currentPlay)
    {
        return CombatManager.Instance.History.CardPlaysStarted.Count(
            e => e.HappenedThisTurn(combatState)
                 && e.CardPlay.Player == Owner
                 && !ReferenceEquals(e.CardPlay, currentPlay));
    }
}
