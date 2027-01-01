using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artoria.Character;
using Artoria.Trial;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace Artoria.Patches;

/// <summary>篝火选项生成（RestSiteOption.Generate）后置：给阿尔托莉雅追加独立的「圣杯试炼」选项。</summary>
[HarmonyPatch(typeof(RestSiteOption), nameof(RestSiteOption.Generate))]
internal static class GrailTrialRestSiteOptionPatch
{
    [HarmonyPostfix]
    private static void Postfix(Player player, List<RestSiteOption> __result)
    {
        try
        {
            if (__result == null || player == null)
            {
                return;
            }
            // 本地化表在游戏启动早期可能尚未就绪：每次生成篝火选项时确保标题/描述/禁用文本已注入。
            GrailTrialManager.EnsureLoc();
            if (!GrailTrialManager.ShouldAddRestSiteOption(player))
            {
                return;
            }
            if (__result.Any(o => o is GrailTrialRestSiteOption))
            {
                return;
            }
            __result.Add(new GrailTrialRestSiteOption(player));
            GrailTrialManager.Trace("OPTION added enabled=" + GrailTrialManager.IsRestSiteOptionEnabled(player) + " coord=" + GrailTrialManager.CoordKey(player.RunState));
        }
        catch (Exception ex)
        {
            GrailTrialManager.Trace("PATCH-GENERATE-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }
}

/// <summary>
/// 战斗胜利后接管原版房间奖励（CombatRoom.OfferRoomEndRewards）：只对进行中的圣杯试炼战斗生效，
/// 普通战斗完全走原版流程（prefix 返回 true）。
/// </summary>
[HarmonyPatch(typeof(CombatRoom), nameof(CombatRoom.OfferRoomEndRewards))]
internal static class GrailTrialRoundRewardPatch
{
    [HarmonyPrefix]
    private static bool Prefix(CombatRoom __instance, ref Task __result)
    {
        try
        {
            if (!GrailTrialManager.IsTrialCombat(__instance))
            {
                return true;
            }
            GrailTrialManager.Trace("PATCH-REWARDS take-over round=" + GrailTrialManager.Snapshot(__instance.CombatState.RunState).Round);
            __result = GrailTrialManager.OnRoundWonAsync(__instance);
            return false;
        }
        catch (Exception ex)
        {
            GrailTrialManager.Trace("PATCH-REWARDS-ERROR " + ex.GetType().Name + ": " + ex.Message);
            return true;
        }
    }
}

/// <summary>
/// Hook.ShouldDie 的等价实现（原版遍历逻辑逐字保留）+ 圣杯试炼最后的失败保护：
///  1) 先按原版顺序让所有 listener 的 ShouldDie 询问（阿瓦隆的合法复活因此优先：它返回 false 时直接成为 preventer）；
///  2) 再按原版顺序询问 ShouldDieLate；
///  3) 只有当以上所有正常死亡预防机制都无法阻止死亡（结果仍为 true）且当前是进行中的试炼战斗时，
///     才由试炼保护接管：__result=false，preventer = 玩家角色模型（ArtoriaCharacter.AfterPreventingDeath 执行失败结算）。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.ShouldDie))]
internal static class GrailTrialDeathGuardPatch
{
    [HarmonyPrefix]
    private static bool Prefix(IRunState runState, ICombatState? combatState, Creature creature, ref AbstractModel? preventer, ref bool __result)
    {
        try
        {
            foreach (AbstractModel item in runState.IterateHookListeners(combatState))
            {
                bool allow;
                try
                {
                    allow = item.ShouldDie(creature);
                }
                catch (Exception ex)
                {
                    GrailTrialManager.Trace("SHOULDDIE-LISTENER-ERROR " + item.GetType().Name + ": " + ex.Message);
                    allow = true;
                }
                if (!allow)
                {
                    preventer = item;
                    __result = false;
                    return false;
                }
            }
            foreach (AbstractModel item in runState.IterateHookListeners(combatState))
            {
                bool allow;
                try
                {
                    allow = item.ShouldDieLate(creature);
                }
                catch (Exception ex)
                {
                    GrailTrialManager.Trace("SHOULDDIELATE-LISTENER-ERROR " + item.GetType().Name + ": " + ex.Message);
                    allow = true;
                }
                if (!allow)
                {
                    preventer = item;
                    __result = false;
                    return false;
                }
            }
            if (GrailTrialManager.ShouldSaveFromTrialDeath(runState, creature, out AbstractModel? guard))
            {
                GrailTrialManager.Trace("DEATH-GUARD take-over (no other prevention) creature=" + creature.Player?.Character?.Id.Entry + " hp=" + creature.CurrentHp);
                preventer = guard;
                __result = false;
                return false;
            }
            preventer = null;
            __result = true;
            return false;
        }
        catch (Exception ex)
        {
            GrailTrialManager.Trace("PATCH-SHOULDDIE-ERROR " + ex.GetType().Name + ": " + ex.Message);
            // 异常时退回“允许死亡”的保守结果（不会凭空阻止普通游戏死亡流程）。
            preventer = null;
            __result = true;
            return false;
        }
    }
}

/// <summary>
/// Hook.AfterPreventingDeath 的后置接管：原版只会在 preventer 属于 IterateHookListeners(combatState) 时才调用
/// preventer.AfterPreventingDeath；角色模型（ArtoriaCharacter）不在该 listener 列表里，因此当 Preventer 正是
/// 我们在 Hook.ShouldDie 里设置的试炼防线（ArtoriaCharacter）时，直接执行圣杯试炼失败结算。
/// 其它 preventer（阿瓦隆、原版遗物/能力等）一律走原版逻辑（prefix 返回 true）。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterPreventingDeath))]
internal static class GrailTrialDeathPreventedPatch
{
    [HarmonyPrefix]
    private static bool Prefix(IRunState runState, ICombatState? combatState, AbstractModel preventer, Creature creature, ref Task __result)
    {
        try
        {
            if (preventer is ArtoriaCharacter && GrailTrialManager.ShouldSaveFromTrialDeath(runState, creature, out _))
            {
                GrailTrialManager.Trace("AFTER-PREVENTING-DEATH trial guard -> failure settlement");
                __result = GrailTrialManager.OnDeathPreventedAsync(creature);
                return false;
            }
        }
        catch (Exception ex)
        {
            GrailTrialManager.Trace("PATCH-AFTERPREVENT-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        return true;
    }
}

/// <summary>
/// 读档后（RunState.FromSerializable 之后）确保本模组的 run 级状态与新的 RunState 实例绑定：
/// 若 BaseLib 的扩展存档 Load 已经恢复了字段（setter 已绑定），这里不做任何事；
/// 若存档里没有本模组字段（旧存档 / 新 run），重置为该 RunState 的默认状态（无已成功完成的幕 / 无失败标记 / 无进行中挑战）。
/// </summary>
[HarmonyPatch(typeof(RunState), nameof(RunState.FromSerializable))]
internal static class GrailTrialRunLoadedPatch
{
    [HarmonyPostfix]
    private static void Postfix(RunState __result)
    {
        try
        {
            if (__result != null)
            {
                GrailTrialManager.OnRunStateLoaded(__result);
            }
        }
        catch (Exception ex)
        {
            GrailTrialManager.Trace("PATCH-RUNLOADED-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }
}

/// <summary>
/// 试炼战斗（包括第 6 轮使用当前幕原版 Boss 遭遇）不写入原版遭遇统计、Boss 解锁 Epoch 等进度。
/// 原版 SaveManager.UpdateProgressAfterCombatWon → ProgressSaveManager.UpdateAfterCombatWon 的 Boss 分支
/// 会对自定义角色 ArtoriaCharacter 抛出 ArgumentOutOfRangeException（CheckFifteenBossesDefeatedEpoch 只认识原版角色），
/// 并可能解锁角色 Epoch。因此试炼战斗直接跳过这次进度更新；普通战斗不受影响（Prefix 返回 true）。
/// </summary>
[HarmonyPatch(typeof(SaveManager), nameof(SaveManager.UpdateProgressAfterCombatWon))]
internal static class GrailTrialCombatProgressPatch
{
    [HarmonyPrefix]
    private static bool Prefix(CombatRoom combatRoom)
    {
        try
        {
            return !GrailTrialManager.IsTrialCombat(combatRoom);
        }
        catch
        {
            return true;
        }
    }
}
