using System;
using System.Collections.Generic;
using Artoria.Audio;
using Artoria.Character;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace Artoria.Patches;

/// <summary>
/// 战斗胜利语音（纯表现层，2027-01-01 第三轮新增）：
/// 在 Hook.AfterCombatVictory 返回后检查本局是否有阿尔托莉雅玩家，有则播放 voice.json 的 victory 类别语音。
///  · 只在胜利时触发一次（失败走 AfterCombatEnd，不会播胜利语音）；多人局任一阿尔托莉雅玩家都算。
///  · 不标 [HarmonyPatch]（不随 PatchAll 安装），由 ModEntry 单独 try/catch 安装：即便目标签名变化也不影响其它补丁。
///  · 战斗开始语音在 SaberSpine.Attach（首次创建立绘）里播放，不在这里处理。
/// </summary>
internal static class ArtoriaCombatVoicePatch
{
    public static void Install(Harmony harmony)
    {
        try
        {
            var target = AccessTools.Method(typeof(Hook), nameof(Hook.AfterCombatVictory));
            if (target == null)
            {
                ModEntry.Logger.Warn("[Artoria] victory voice hook skipped: Hook.AfterCombatVictory not found");
                return;
            }
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(ArtoriaCombatVoicePatch), nameof(AfterCombatVictoryPostfix)));
        }
        catch (Exception ex)
        {
            ModEntry.Logger.Warn("[Artoria] victory voice hook install failed: " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private static void AfterCombatVictoryPostfix(IRunState runState, ICombatState? combatState, CombatRoom room)
    {
        try
        {
            if (runState == null)
            {
                return;
            }
            IReadOnlyList<Player> players = runState.Players;
            if (players == null)
            {
                return;
            }
            for (int i = 0; i < players.Count; i++)
            {
                Player? p = players[i];
                if (p != null && p.Character is ArtoriaCharacter)
                {
                    ArtoriaVoice.Play(ArtoriaVoice.Victory);
                    return;
                }
            }
        }
        catch
        {
            // 表现层异常不得影响战斗流程。
        }
    }
}
