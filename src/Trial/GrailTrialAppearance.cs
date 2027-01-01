using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Artoria.Trial;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.sts2.Core.Nodes.TopBar;

namespace Artoria.Trial;

/// <summary>
/// 圣杯试炼的篝火外观（仅当本地玩家是阿尔托莉雅、且当前幕尚未成功完成试炼时生效）：
///  · 篝火名称：篝火界面 Header、顶栏房间图标悬停、地图节点历史悬停等处显示「圣杯试炼」；
///  · 篝火图标：地图上的篝火节点图标（map_rest）替换为圣杯试炼图标；试炼选项按钮图标替换为自定义图标；
///  · 篝火背景：篝火界面原背景被自定义背景覆盖（仅该次进入、仅阿尔托莉雅未完成本幕试炼时）；
///  · 保留原版地图生成权重/路线/房间类型，不新增地图节点；原版休息、锻造选项仍正常显示和使用。
/// 所有改动都只在显示层、并且以 ShouldShowTrialRestSkin 为条件，不影响其他角色或其他模组。
/// </summary>
public static class GrailTrialAppearance
{
    public const string RestSiteTitle = "圣杯试炼";

    public static string ModDir
        => Path.GetDirectoryName(typeof(GrailTrialAppearance).Assembly.Location) ?? "";

    public static string AssetDir => Path.Combine(ModDir, "assets", "grail_trial");

    public static string RestBackgroundPath => Path.Combine(AssetDir, "rest_bg.png");
    public static string MapIconPath => Path.Combine(AssetDir, "map_rest_trial.png");
    public static string MapOutlinePath => Path.Combine(AssetDir, "map_rest_trial_outline.png");
    public static string OptionIconPath => Path.Combine(AssetDir, "option_grail_trial.png");

    public static bool AssetsPresent()
        => File.Exists(RestBackgroundPath) && File.Exists(MapIconPath) && File.Exists(MapOutlinePath) && File.Exists(OptionIconPath);

    public static Texture2D? LoadTexture(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                GrailTrialManager.Trace("APPEARANCE missing asset " + path);
                return null;
            }
            Image? img = Image.LoadFromFile(path);
            if (img == null)
            {
                GrailTrialManager.Trace("APPEARANCE load failed " + path);
                return null;
            }
            return ImageTexture.CreateFromImage(img);
        }
        catch (Exception ex)
        {
            GrailTrialManager.Trace("APPEARANCE-LOAD-ERROR " + ex.GetType().Name + ": " + ex.Message + " path=" + path);
            return null;
        }
    }

    public static object? Field(object target, Type type, string name)
    {
        try
        {
            FieldInfo? f = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return f?.GetValue(target);
        }
        catch
        {
            return null;
        }
    }

    public static IRunState? CurrentRun()
    {
        try
        {
            object? rm = RunManager.Instance;
            if (rm == null)
            {
                return null;
            }
            PropertyInfo? p = typeof(RunManager).GetProperty("State", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return p?.GetValue(rm) as IRunState;
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>篝火界面（NRestSiteRoom._Ready 之后）：保留原版休息/锻造选项，只改阿尔托莉雅未完成试炼时的标题与背景。</summary>
[HarmonyPatch(typeof(NRestSiteRoom), "_Ready")]
internal static class GrailTrialRestRoomAppearancePatch
{
    [HarmonyPostfix]
    private static void Postfix(NRestSiteRoom __instance)
    {
        try
        {
            IRunState? run = GrailTrialAppearance.Field(__instance, typeof(NRestSiteRoom), "_runState") as IRunState;
            if (run == null || !GrailTrialManager.ShouldShowTrialRestSkin(run))
            {
                return;
            }
            MegaLabel? header = __instance.GetNodeOrNull<MegaLabel>("%Header");
            if (header != null)
            {
                header.SetTextAutoSize(GrailTrialAppearance.RestSiteTitle);
            }
            Control? bg = __instance.GetNodeOrNull<Control>("BgContainer");
            if (bg != null && bg.GetNodeOrNull<Control>("GrailTrialRestBg") == null)
            {
                Texture2D? tex = GrailTrialAppearance.LoadTexture(GrailTrialAppearance.RestBackgroundPath);
                if (tex != null)
                {
                    TextureRect rect = new()
                    {
                        Name = "GrailTrialRestBg",
                        Texture = tex,
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                        MouseFilter = Control.MouseFilterEnum.Ignore,
                    };
                    bg.AddChild(rect);
                    // BgContainer 及其子节点的 Control.Size 在 _Ready 时为 0（依赖后续布局/锚点），
                    // 因此给背景显式 1920x1080 设计尺寸；放在原背景（index 0）之后、角色容器之前，不遮挡角色。
                    rect.Position = Vector2.Zero;
                    rect.Size = new Vector2(1920f, 1080f);
                    bg.MoveChild(rect, bg.GetChildCount() > 1 ? 1 : 0);
                    List<string> names = new();
                    foreach (Node c in bg.GetChildren())
                    {
                        string vis = c is CanvasItem ci ? (ci.Visible ? "v" : "h") : "?";
                        string sz = c is Control cc ? $":sz={cc.Size.X}x{cc.Size.Y}@{cc.Position.X},{cc.Position.Y}" : "";
                        names.Add(c.Name + ":" + c.GetType().Name + ":" + vis + sz);
                    }
                    GrailTrialManager.Trace($"APPEARANCE rest bg childs n={bg.GetChildCount()} rectIdx={rect.GetIndex()} rectSize={rect.Size.X}x{rect.Size.Y} rectPos={rect.Position.X},{rect.Position.Y} tex={tex.GetWidth()}x{tex.GetHeight()} list=[{string.Join(" | ", names)}]");
                }
            }
            GrailTrialManager.Trace("APPEARANCE rest applied title=" + GrailTrialAppearance.RestSiteTitle + " bg=" + (bg?.GetNodeOrNull<Control>("GrailTrialRestBg") != null ? 1 : 0));
        }
        catch (Exception ex)
        {
            GrailTrialManager.Trace("APPEARANCE-REST-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }
}

/// <summary>地图篝火节点图标：条件成立时替换为圣杯图标/轮廓（不改 MapPointType、不参与地图生成）。</summary>
[HarmonyPatch(typeof(NNormalMapPoint), "UpdateIcon")]
internal static class GrailTrialMapIconPatch
{
    [HarmonyPostfix]
    private static void Postfix(NNormalMapPoint __instance)
    {
        try
        {
            MapPoint? pt = __instance.Point;
            if (pt == null || pt.PointType != MapPointType.RestSite)
            {
                return;
            }
            IRunState? run = GrailTrialAppearance.Field(__instance, typeof(NMapPoint), "_runState") as IRunState;
            if (run == null || !GrailTrialManager.ShouldShowTrialRestSkin(run))
            {
                return;
            }
            TextureRect? icon = GrailTrialAppearance.Field(__instance, typeof(NNormalMapPoint), "_icon") as TextureRect;
            TextureRect? outline = GrailTrialAppearance.Field(__instance, typeof(NNormalMapPoint), "_outline") as TextureRect;
            Texture2D? t = GrailTrialAppearance.LoadTexture(GrailTrialAppearance.MapIconPath);
            if (icon != null && t != null)
            {
                icon.Texture = t;
            }
            Texture2D? o = GrailTrialAppearance.LoadTexture(GrailTrialAppearance.MapOutlinePath);
            if (outline != null && o != null)
            {
                outline.Texture = o;
            }
            GrailTrialManager.Trace("APPEARANCE map icon applied");
        }
        catch (Exception ex)
        {
            GrailTrialManager.Trace("APPEARANCE-MAP-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }
}

/// <summary>顶栏房间图标的悬停提示：篝火在条件成立时显示圣杯试炼名称/说明（不修改全局原版文本）。</summary>
[HarmonyPatch(typeof(NTopBarRoomIcon), "GetHoverTipPrefixForRoomType")]
internal static class GrailTrialTopBarHoverPatch
{
    [HarmonyPostfix]
    private static void Postfix(NTopBarRoomIcon __instance, ref string __result)
    {
        try
        {
            if (__result != "ROOM_REST")
            {
                return;
            }
            IRunState? run = GrailTrialAppearance.Field(__instance, typeof(NTopBarRoomIcon), "_runState") as IRunState;
            if (run != null && GrailTrialManager.ShouldShowTrialRestSkin(run))
            {
                __result = "GRAIL_TRIAL_REST";
            }
        }
        catch
        {
        }
    }
}

/// <summary>地图节点的历史悬停（NMapPointHistoryHoverTip._Ready 后）：条件成立且为篝火节点时把房间类型名替换为「圣杯试炼」。</summary>
[HarmonyPatch(typeof(NMapPointHistoryHoverTip), "_Ready")]
internal static class GrailTrialHistoryHoverPatch
{
    [HarmonyPostfix]
    private static void Postfix(NMapPointHistoryHoverTip __instance)
    {
        try
        {
            MapPointHistoryEntry? entry = GrailTrialAppearance.Field(__instance, typeof(NMapPointHistoryHoverTip), "_entry") as MapPointHistoryEntry;
            if (entry == null || entry.MapPointType != MapPointType.RestSite)
            {
                return;
            }
            IRunState? run = GrailTrialAppearance.CurrentRun();
            if (run == null || !GrailTrialManager.ShouldShowTrialRestSkin(run))
            {
                return;
            }
            RichTextLabel? roomStats = GrailTrialAppearance.Field(__instance, typeof(NMapPointHistoryHoverTip), "_roomStats") as RichTextLabel;
            if (roomStats != null)
            {
                string orig = new LocString("static_hover_tips", "ROOM_REST.title").GetFormattedText();
                if (!string.IsNullOrEmpty(orig) && roomStats.Text.Contains(orig))
                {
                    roomStats.Text = roomStats.Text.Replace(orig, GrailTrialAppearance.RestSiteTitle);
                    GrailTrialManager.Trace("APPEARANCE history hover replaced");
                }
            }
        }
        catch (Exception ex)
        {
            GrailTrialManager.Trace("APPEARANCE-HOVER-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }
}

/// <summary>篝火界面选项按钮图标：仅替换圣杯试炼选项的图标为自定义图标（休息/锻造按钮不变）。
/// 注意 NRestSiteButton 的 _icon 在 _Ready→Reload 才赋值，所以必须在 _Ready 之后替换，不能在 Create 后替换。</summary>
[HarmonyPatch(typeof(NRestSiteButton), "_Ready")]
internal static class GrailTrialButtonIconPatch
{
    [HarmonyPostfix]
    private static void Postfix(NRestSiteButton __instance)
    {
        try
        {
            if (__instance == null)
            {
                return;
            }
            RestSiteOption? option = null;
            try
            {
                option = __instance.Option;
            }
            catch
            {
            }
            if (option is not GrailTrialRestSiteOption)
            {
                return;
            }
            TextureRect? icon = GrailTrialAppearance.Field(__instance, typeof(NRestSiteButton), "_icon") as TextureRect;
            Texture2D? t = GrailTrialAppearance.LoadTexture(GrailTrialAppearance.OptionIconPath);
            if (icon != null && t != null)
            {
                icon.Texture = t;
                GrailTrialManager.Trace("APPEARANCE option icon applied");
            }
        }
        catch (Exception ex)
        {
            GrailTrialManager.Trace("APPEARANCE-OPTION-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }
}
