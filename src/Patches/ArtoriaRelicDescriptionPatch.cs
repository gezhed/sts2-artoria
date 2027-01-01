using Artoria.Relics;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;

namespace Artoria.Patches;

/// <summary>
/// 阿瓦隆遗物动态描述补丁。
/// RelicModel.DynamicDescription 每次访问都会 new LocString + DynamicVars.AddTo(description)。
/// 读档后（RelicModel.FromSerializable → SavedSpireField 导入能量）DynamicVars["Energy"].BaseValue 还是默认 3，
/// 直到 CurrentEnergy 被访问才会同步；若玩家/UI 第一次读的是悬浮描述，会短暂显示旧的 3/5。
/// 这里在 getter 之后用 AvalonRelic.CurrentEnergy（内部会同步 DynamicVars）把 {Energy} 变量再次覆盖为真实持久化值，
/// 保证读档后第一次读取描述就已经是当前能量（例如 2/5），不依赖任何 UI 的刷新先后顺序。
/// </summary>
[HarmonyPatch(typeof(RelicModel), "get_DynamicDescription")]
internal static class ArtoriaRelicDescriptionPatch
{
    private static void Postfix(RelicModel __instance, LocString __result)
    {
        try
        {
            if (__instance is AvalonRelic avalon && __result != null)
            {
                __result.Add("Energy", (decimal)avalon.CurrentEnergy);
            }
        }
        catch
        {
            // 仅显示层：失败不影响遗物逻辑。
        }
    }
}
