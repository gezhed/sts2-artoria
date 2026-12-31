using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace Artoria.Relics;

/// <summary>
/// 特殊遗物 遥远的理想城。
/// 在篝火处，额外获得一次卡牌强化机会：持有该遗物时，原生“锻造”选项被替换为
/// FarAvalonSmithOption —— 仍然走原生的升级选择（CardSelectCmd.FromDeckForUpgrade）与
/// 原生升级逻辑（CardCmd.Upgrade），只是连续执行两次，因此可以在同一张牌上连续强化两次
/// （未强化 -> + -> ++），也可以分别强化两张牌；受 MaxUpgradeLevel=2（亚瑟王传奇）限制，不会超过两次。
/// 两次锻造都触发 Hook.AfterRestSiteSmith，阿瓦隆的复活机会因此同样恢复。
/// </summary>
public sealed class FarAvalonRelic : ArtoriaRelic
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override string IconKey => "runic_pyramid";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "遥远的理想城"),
        ("description", "在篝火处锻造时，额外获得一次卡牌强化机会。两次强化可以用于同一张卡牌，也可以分别强化两张卡牌（每张牌最多强化两次）。")
    };

    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (player != Owner)
        {
            return false;
        }
        bool replaced = false;
        List<RestSiteOption> snapshot = options.ToList();
        foreach (RestSiteOption option in snapshot)
        {
            if (option is SmithRestSiteOption && option is not FarAvalonSmithOption)
            {
                options.Remove(option);
                options.Add(new FarAvalonSmithOption(player));
                replaced = true;
            }
        }
        return replaced;
    }
}

/// <summary>
/// 持有「遥远的理想城」时替换原生锻造的篝火选项：OptionId 仍为 SMITH（复用原版标题/图标/描述），
/// 但选中后连续进行两次原生的卡牌升级流程。
/// </summary>
public sealed class FarAvalonSmithOption : CustomRestSiteOption
{
    public FarAvalonSmithOption(Player owner) : base(owner)
    {
    }

    public override string OptionId => "SMITH";

    public override bool IsEnabled => Owner.Deck.UpgradableCardCount != 0;

    public override async Task<bool> OnSelect()
    {
        bool upgradedAny = false;

        // 两次机会分别走原生的“从牌组选择一张可升级牌 -> CardCmd.Upgrade”流程。
        // 第一次强化后该牌仍是可升级状态（CurrentUpgradeLevel=1 < MaxUpgradeLevel=2），
        // 第二次仍然可以选它升到 ++；已经是 ++ 的牌不会再出现在可选列表中。
        for (int round = 0; round < 2; round++)
        {
            CardSelectorPrefs prefs = new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true
            };
            IEnumerable<CardModel> selection = await CardSelectCmd.FromDeckForUpgrade(Owner, prefs);
            if (selection == null || !selection.Any())
            {
                break;
            }
            foreach (CardModel card in selection)
            {
                CardCmd.Upgrade(card, CardPreviewStyle.None);
            }
            await Hook.AfterRestSiteSmith(Owner.RunState, Owner);
            upgradedAny = true;
        }
        return upgradedAny;
    }
}
