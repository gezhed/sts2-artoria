using System;
using System.Collections.Generic;
using System.Linq;
using Artoria.Character;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;

namespace Artoria.Patches;

/// <summary>
/// 原版商店为每个角色生成 5 张彩色角色卡：Attack×2、Skill×2、Power×1（MerchantInventory._coloredCardTypes），
/// 且同一商店内用 blacklist 去掉已经出现过的卡（MerchantCardEntry.Populate → CardFactory.CreateForMerchant）。
/// Artoria 卡池中「非 Basic、非 Token、可售卖」的 Attack 只有破绽追击（Uncommon）1 张：
/// 第 1 个 Attack 条目生成成功并进入 blacklist；第 2 个 Attack 条目按类型/稀有度找不到任何候选 →
/// 原版 CardFactory.CreateForMerchant 抛 InvalidOperationException（Can't generate valid rarity for merchant card type Attack …）
/// → MerchantInventory.Setup 中断 → MerchantRoom.EnterInternal 在 SetCurrentRoom 之前中断 →
/// 商店界面没有创建（房间状态已是 MerchantRoom，画面黑屏/空白，商人与前进按钮都不存在）。
///
/// 本补丁只在「Artoria 卡池 + Attack 类型 + 按原版前置过滤后确实没有任何可售卖 Attack（已被 blacklist 耗尽）」时兜底：
/// 忽略 blacklist、允许第二张同卡，再次调用原版 rarity 重载（仍经过原版稀有度 hook 与升级 roll）。
/// 其他角色、其他卡池、其他类型、第一张 Attack、以及卡池存在可用 Attack 候选时完全走原版（Prefix 返回 true）；
/// 不修改原版商店库存结构、不改任何卡牌的稀有度或获取方式，也不伪造卡牌。
/// </summary>
[HarmonyPatch(typeof(CardFactory), nameof(CardFactory.CreateForMerchant), new Type[] { typeof(Player), typeof(IEnumerable<CardModel>), typeof(IEnumerable<CardModel>), typeof(CardType) })]
internal static class ArtoriaMerchantAttackFallbackPatch
{
    private static bool Prefix(Player player, IEnumerable<CardModel> options, IEnumerable<CardModel> blacklist, CardType type, ref CardCreationResult __result)
    {
        try
        {
            if (player == null || player.Character == null || !(player.Character.CardPool is ArtoriaCardPool) || type != CardType.Attack)
            {
                return true;
            }
            IEnumerable<CardModel> src = options == null ? Array.Empty<CardModel>() : options;
            List<CardModel> all = src.Where(c => c != null).ToList();
            // 复算原版前置过滤：ModifyMerchantCardPool → 去 Basic（及不可售卖的 Token）→ IsAllowedInRun → 去 blacklist。
            IEnumerable<CardModel> hooked = Hook.ModifyMerchantCardPool(player.RunState, player, all) ?? all;
            List<CardModel> hookedList = hooked.Where(c => c != null).ToList();
            HashSet<CardModel> blocked = new HashSet<CardModel>(blacklist == null ? Array.Empty<CardModel>() : blacklist);
            List<CardModel> available = hookedList
                .Where(c => c.Type == CardType.Attack && IsPurchasableRarity(c.Rarity) && c.IsAllowedInRun(player.RunState) && !blocked.Contains(c))
                .ToList();
            if (available.Count > 0)
            {
                return true; // 原版这次调用能成功，不拦截
            }
            // 兜底：唯一的可售卖 Attack 已被同一商店的另一个 Attack 条目选走（blacklist 耗尽）→ 允许重复同一张卡。
            List<CardModel> fallback = hookedList
                .Where(c => c.Type == CardType.Attack && IsPurchasableRarity(c.Rarity) && c.IsAllowedInRun(player.RunState))
                .ToList();
            if (fallback.Count == 0)
            {
                return true; // 连一张可售卖 Attack 都没有：让原版照常抛错，不伪造卡牌
            }
            CardRarity rarity = fallback[0].Rarity;
            List<CardModel> sameRarity = fallback.Where(c => c.Rarity == rarity).ToList();
            CardCreationResult fallbackResult = CardFactory.CreateForMerchant(player, sameRarity, Array.Empty<CardModel>(), rarity);
            if (fallbackResult == null || fallbackResult.Card == null)
            {
                return true;
            }
            __result = fallbackResult;
            return false;
        }
        catch
        {
            return true; // 任何探测异常都回退原版行为
        }
    }

    private static bool IsPurchasableRarity(CardRarity rarity)
    {
        return rarity == CardRarity.Common || rarity == CardRarity.Uncommon || rarity == CardRarity.Rare;
    }
}
