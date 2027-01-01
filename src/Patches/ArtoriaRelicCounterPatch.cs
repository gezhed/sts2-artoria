using System.Reflection;
using Artoria.Relics;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.addons.mega_text;

namespace Artoria.Patches;

/// <summary>
/// 阿瓦隆遗物的顶栏计数显示层补丁。
/// 原版 NRelicInventoryHolder.RefreshAmount 在 ShowCounter 为 true 时把计数写入 MegaLabel：
///   _amountLabel.SetTextAutoSize(_relic.Model.DisplayAmount.ToString());
/// 原生的 DisplayAmount 只能是 int（只会显示当前值本身），无法显示「当前能量/上限」。这里完全复用原版的
/// 显示时机（ShowCounter / DisplayAmount / DisplayAmountChanged → RefreshAmount），只把阿瓦隆的计数文本
/// 额外格式化为「当前能量/上限」（例如 3/5）。能量每次消耗或篝火恢复时 AvalonRelic 调用
/// InvokeDisplayAmountChanged() → 原版 RefreshAmount → 本 Postfix 立即刷新文本，不缓存旧值。
/// </summary>
[HarmonyPatch(typeof(NRelicInventoryHolder), "RefreshAmount")]
internal static class ArtoriaRelicCounterPatch
{
    private static readonly FieldInfo? RelicField =
        typeof(NRelicInventoryHolder).GetField("_relic", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly FieldInfo? AmountLabelField =
        typeof(NRelicInventoryHolder).GetField("_amountLabel", BindingFlags.Instance | BindingFlags.NonPublic);

    private static void Postfix(NRelicInventoryHolder __instance)
    {
        try
        {
            if (!RunManager.Instance.IsInProgress)
            {
                return;
            }
            var relic = RelicField?.GetValue(__instance) as NRelic;
            var label = AmountLabelField?.GetValue(__instance) as MegaLabel;
            if (relic == null || label == null)
            {
                return;
            }
            if (relic.Model is AvalonRelic avalon)
            {
                label.Visible = true;
                label.SetTextAutoSize(avalon.DisplayCounterText);
            }
        }
        catch
        {
            // 仅显示层：任何异常都不影响遗物逻辑。
        }
    }
}
