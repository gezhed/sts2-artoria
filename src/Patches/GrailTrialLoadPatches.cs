using System;
using System.Threading.Tasks;
using Artoria.Trial;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Runs;

namespace Artoria.Patches;

/// <summary>
/// 第二阶段读档恢复入口：真实读档流程（主菜单「继续」）在 NGame.LoadRun 完成后，
/// 由 GrailTrialManager.AfterGameLoadRunAsync 等待界面就绪并自动续做：
///   · failphase=processing：继续逐项回滚奖励 -> 扣最大生命 -> 回满 -> 保存最终失败状态 -> 返回地图/显示失败提示；
///   · failphase=notice：重新显示失败提示并等待确认；
///   · 本轮已胜利、奖励/决策阶段未完成（Active 且 CompletedRounds &gt;= Round）：继续发放或重新显示继续/结束选择；
///   · 战斗中未胜利（CompletedRounds &lt; Round）：保持原有行为，玩家在篝火点「圣杯试炼」继续本轮战斗。
/// 由 Harmony Postfix 在 LoadRun 返回 Task 时挂一个延续；不改变原方法行为。
/// </summary>
[HarmonyPatch(typeof(NGame), nameof(NGame.LoadRun))]
internal static class GrailTrialGameRunLoadedPatch
{
    [HarmonyPostfix]
    private static void Postfix(RunState runState, ref Task __result)
    {
        try
        {
            Task loadTask = __result;
            _ = TaskHelper.RunSafely(GrailTrialManager.AfterGameLoadRunAsync(runState, loadTask));
        }
        catch (Exception ex)
        {
            GrailTrialManager.Trace("PATCH-LOADRUN-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }
}
