using System;
using System.IO;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes;

namespace Artoria.Patches;

/// <summary>
/// 测试辅助（默认不启用）：正式版游戏的 NGame.IsReleaseGame() 硬编码返回 true，
/// 从而屏蔽了游戏自带的 ScenarioRunner / AutoSlay 命令行入口。
/// 仅当环境变量 ARTORIA_TEST_SCENARIO=1，或模组目录下存在 test_scenario.flag 文件时，把该返回值改为 false，
/// 让游戏可以用 --scenario=... 跑自动化实机测试脚本。正常游玩时条件不成立，行为完全不变。
/// </summary>
[HarmonyPatch(typeof(NGame), nameof(NGame.IsReleaseGame))]
internal static class TestScenarioGatePatch
{
    private static void Postfix(ref bool __result)
    {
        if (__result == false)
        {
            return;
        }
        bool envOn = Environment.GetEnvironmentVariable("ARTORIA_TEST_SCENARIO") == "1";
        if (envOn)
        {
            __result = false;
            return;
        }
        try
        {
            string? dir = Path.GetDirectoryName(typeof(TestScenarioGatePatch).Assembly.Location);
            if (!string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "test_scenario.flag")))
            {
                __result = false;
            }
        }
        catch
        {
            // ignore
        }
    }
}
