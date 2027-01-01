using System;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace Artoria;

/// <summary>
/// 模组入口。加载时先向游戏注册全部自定义模型（角色 / 卡牌 / 遗物 / 能力），
/// 再安装 Harmony 补丁（两次强化显示、王之守护附伤、遥远理想城额外锻造等）。
/// </summary>
[ModInitializer(nameof(Initialize))]
public static class ModEntry
{
    public const string ModId = "Artoria";

    public static Logger Logger { get; } = new Logger("Artoria", (LogType)0);

    public static void Initialize()
    {
        try
        {
            Assembly assembly = typeof(ModEntry).Assembly;
            var harmony = new Harmony("Artoria");
            harmony.PatchAll(assembly);
            // 圣杯试炼：注册 run 级扩展存档 + 本地化文本（必须在任何存档读写前完成注册）。
            Artoria.Trial.GrailTrialManager.Initialize();
            // 胜利语音钩子单独安装：失败不影响其它补丁。
            Artoria.Patches.ArtoriaCombatVoicePatch.Install(harmony);
            Logger.Info("[Artoria] V0.1 loaded: 防御反击流 prototype registered.", 1);
            // 仅当测试环境变量 ARTORIA_UI_AUTOSHOT=1 时安排启动阶段的视口截图；正常游玩为空操作。
            Artoria.Visuals.ArtoriaUiArt.ScheduleStartupShots();
        }
        catch (Exception ex)
        {
            Logger.Error("[Artoria] Initialize failed: " + ex, 1);
        }
    }
}
