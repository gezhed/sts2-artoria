using Artoria.Anim;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Hooks;

namespace Artoria.Patches;

/// <summary>
/// 宝具演出期间挂起战斗结束判定（纯流程同步，不改任何伤害/数值）：
/// Hook.ShouldStopCombatFromEnding 的返回值在 ArtoriaAnim.ShouldProtectCombat(combatState) 为真时改为 true，
/// 使 CombatManager.IsCombatEnding 在“敌人全部死亡”时仍返回 false。
/// 效果：Excalibur 在 NP_actor 命中节点（12.2s）一击击杀全部敌人后，战斗不会提前 EndCombatInternal 切场景/清空节点，
///      NP_actor 继续播放到 17.5s 收招完成、回到 stand 待机；卡牌 OnPlay 返回后，
///      ActionExecutor 照常调用 CheckWinCondition → 战斗正常结束。
/// 演出结束（含死亡/节点销毁等异常终止）时保护计数清零，本补丁不再影响判定。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.ShouldStopCombatFromEnding))]
internal static class ArtoriaNoblePatch
{
    [HarmonyPostfix]
    private static void Postfix(ICombatState combatState, ref bool __result)
    {
        try
        {
            if (!__result && ArtoriaAnim.ShouldProtectCombat(combatState))
            {
                __result = true;
            }
        }
        catch
        {
            // 表现层保护失败不得影响战斗流程。
        }
    }
}
