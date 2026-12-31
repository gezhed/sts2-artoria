using System;
using System.IO;
using System.Threading;
using Artoria.Character;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;

namespace Artoria.Visuals;

/// <summary>
/// 阿尔托莉雅的选人界面与头像美术（纯表现层）。
/// 图片来自参考模组「Fate · 阿爾托莉雅 0.7.44」（3858259764）的 assets/saber（FGO 提取资源，版权归原权利人，仅本地个人使用）：
///   selection.png  1936x1119 选人界面背景 CG
///   portrait.png   512x724   选人界面角色立绘（角色选择按钮）
///   face.png       128x128   顶栏 / 面板小头像
///   face_outline.png         头像轮廓（由 face.png 本地生成）
/// 以散装 PNG 随模组目录部署（assets/saber/ui/），运行时用 Image.LoadFromFile + ImageTexture 加载，
/// 不改原版资源、不影响其他角色；缺文件时回退到原版占位（铁甲战士）图，不报错。
/// </summary>
internal static class ArtoriaUiArt
{
    public const string BgNodeName = "ArtoriaSaberBg";

    private static string ModDirectory()
    {
        try
        {
            return Path.GetDirectoryName(typeof(ArtoriaUiArt).Assembly.Location) ?? "";
        }
        catch
        {
            return "";
        }
    }

    private static bool _warned;

    private static Texture2D? Load(string fileName)
    {
        try
        {
            string path = Path.Combine(ModDirectory(), "assets", "saber", "ui", fileName);
            if (!File.Exists(path))
            {
                if (!_warned)
                {
                    _warned = true;
                    ModEntry.Logger.Warn("[Artoria] Saber UI art not found: " + path + " (falls back to vanilla placeholder art)");
                }
                return null;
            }
            Image? img = Image.LoadFromFile(path);
            if (img == null)
            {
                ModEntry.Logger.Warn("[Artoria] Saber UI art failed to decode: " + fileName);
                return null;
            }
            return ImageTexture.CreateFromImage(img);
        }
        catch (Exception ex)
        {
            ModEntry.Logger.Warn("[Artoria] Saber UI art load failed (" + fileName + "): " + ex.GetType().Name + ": " + ex.Message);
            return null;
        }
    }

    private static Texture2D? _face;
    private static Texture2D? _faceOutline;
    private static Texture2D? _portrait;
    private static Texture2D? _selection;
    private static int _iconShotDone;
    private static int _outlineShotDone;
    private static int _iconSceneShotDone;

    /// <summary>测试开关：仅当环境变量 ARTORIA_UI_AUTOSHOT=1 时，在 UI 应用/启动各阶段把游戏视口存成 PNG。</summary>
    public static bool AutoShotEnabled
    {
        get
        {
            try
            {
                return System.Environment.GetEnvironmentVariable("ARTORIA_UI_AUTOSHOT") == "1";
            }
            catch
            {
                return false;
            }
        }
    }

    private static string ShotDir()
    {
        string? dir = null;
        try
        {
            dir = System.Environment.GetEnvironmentVariable("ARTORIA_UI_SHOTDIR");
        }
        catch
        {
        }
        if (string.IsNullOrEmpty(dir))
        {
            dir = @"D:\AI\work\ArtoriaTests\ui_shots";
        }
        return dir!;
    }

    /// <summary>延时抓取根视口的画面并保存为 PNG（仅测试用）。</summary>
    public static void ScheduleShot(string label, double delay = 1.5)
    {
        if (!AutoShotEnabled)
        {
            return;
        }
        try
        {
            if (Engine.GetMainLoop() is not SceneTree tree)
            {
                return;
            }
            string dir = ShotDir();
            Directory.CreateDirectory(dir);
            SceneTreeTimer timer = tree.CreateTimer(delay);
            timer.Timeout += () =>
            {
                try
                {
                    Image? img = tree.Root.GetTexture().GetImage();
                    if (img != null)
                    {
                        string file = Path.Combine(dir, label + ".png");
                        img.SavePng(file);
                        ModEntry.Logger.Info("[Artoria] ARTORIA_UI_SHOT " + file, 1);
                    }
                }
                catch (Exception ex)
                {
                    ModEntry.Logger.Warn("[Artoria] UI shot failed: " + ex.Message);
                }
            };
        }
        catch (Exception ex)
        {
            ModEntry.Logger.Warn("[Artoria] ScheduleShot failed: " + ex.Message);
        }
    }

    private static void ShotOnce(string label, double delay, ref int flag)
    {
        if (AutoShotEnabled && Interlocked.Exchange(ref flag, 1) == 0)
        {
            ScheduleShot(label, delay);
        }
    }

    public static void NoteIconTextureUsed() => ShotOnce("icon_texture_used", 1.2, ref _iconShotDone);
    public static void NoteIconOutlineUsed() => ShotOnce("icon_outline_used", 1.2, ref _outlineShotDone);
    public static void NoteIconSceneUsed() => ShotOnce("icon_scene_used", 1.2, ref _iconSceneShotDone);

    /// <summary>模组初始化时（测试开启）安排几次延时截图，用于观察启动/主菜单/选人界面。</summary>
    public static void ScheduleStartupShots()
    {
        if (!AutoShotEnabled)
        {
            return;
        }
        for (double t = 6; t <= 150; t += 3)
        {
            ScheduleShot("tick_" + ((int)t).ToString("000") + "s", t);
        }
    }

    /// <summary>128x128 头像（原版 ui/top_panel/character_icon_*.png 位置）。</summary>
    public static Texture2D? Face => _face ??= Load("face.png");

    /// <summary>头像轮廓（原版 ui/top_panel/character_icon_*_outline.png 位置）。</summary>
    public static Texture2D? FaceOutline => _faceOutline ??= Load("face_outline.png");

    /// <summary>选人界面的角色立绘（原版 images/packed/character_select/char_select_*.png 位置）。</summary>
    public static Texture2D? Portrait => _portrait ??= Load("portrait.png");

    /// <summary>选人界面背景 CG（原版 screens/char_select/char_select_bg_* 场景位置）。</summary>
    public static Texture2D? Selection => _selection ??= Load("selection.png");

    /// <summary>把角色选择按钮里的角色立绘换成 Saber（只在未锁定时；锁定态保留原版锁定图）。</summary>
    public static void ApplySelectIcon(NCharacterSelectButton button, bool locked)
    {
        try
        {
            if (locked || !GodotObject.IsInstanceValid(button))
            {
                return;
            }
            Texture2D? tex = Portrait;
            if (tex == null)
            {
                return;
            }
            TextureRect? icon = button.GetNodeOrNull<TextureRect>("%Icon");
            if (icon != null && GodotObject.IsInstanceValid(icon))
            {
                icon.Texture = tex;
            }
        }
        catch (Exception ex)
        {
            ModEntry.Logger.Warn("[Artoria] ApplySelectIcon failed: " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    /// <summary>
    /// 在角色选择界面选中阿尔托莉雅时：隐藏原版铁甲战士的选人背景场景，并在同一容器里放上 Saber 的选人背景 CG。
    /// 切到其他角色时游戏会清空该容器（AnimatedBg）的子节点，原版背景随之恢复，不留下痕迹。
    /// </summary>
    public static void ApplySelectBackground(Node screen)
    {
        try
        {
            if (!GodotObject.IsInstanceValid(screen))
            {
                return;
            }
            Control? bg = screen.GetNodeOrNull<Control>("AnimatedBg");
            if (bg == null || !GodotObject.IsInstanceValid(bg))
            {
                return;
            }
            bool hasOwn = false;
            foreach (Node child in bg.GetChildren())
            {
                if (!GodotObject.IsInstanceValid(child))
                {
                    continue;
                }
                if (child.Name == BgNodeName && child is TextureRect)
                {
                    hasOwn = true;
                    continue;
                }
                if (child is CanvasItem item)
                {
                    item.Visible = false;
                }
            }
            if (hasOwn)
            {
                return;
            }
            Texture2D? tex = Selection;
            if (tex == null)
            {
                return;
            }
            var rect = new TextureRect
            {
                Name = BgNodeName,
                Texture = tex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            bg.AddChild(rect);
            rect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            ModEntry.Logger.Info("[Artoria] ARTORIA_UI_APPLIED select_background", 1);
            ScheduleShot("select_artoria", 1.6);
        }
        catch (Exception ex)
        {
            ModEntry.Logger.Warn("[Artoria] ApplySelectBackground failed: " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    /// <summary>CharacterModel.Icon 场景（统计 / 多人 / 角色信息里的角色图标）：以 Saber 头像构造一个 TextureRect 返回。</summary>
    public static Control? CreateIconScene()
    {
        Texture2D? tex = Face;
        if (tex == null)
        {
            return null;
        }
        var rect = new TextureRect
        {
            Name = "ArtoriaSaberIcon",
            Texture = tex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        rect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        ModEntry.Logger.Info("[Artoria] ARTORIA_UI_APPLIED icon_scene", 1);
        return rect;
    }

    /// <summary>调试：把已加载的 UI 资源大小与原版 ironclad 占位图导出，供测试/对比。</summary>
    public static string DumpForTest(string outDir)
    {
        try
        {
            Directory.CreateDirectory(outDir);
            var sb = new System.Text.StringBuilder();
            sb.Append("self: face=").Append(Desc(Face))
              .Append(" outline=").Append(Desc(FaceOutline))
              .Append(" portrait=").Append(Desc(Portrait))
              .Append(" selection=").Append(Desc(Selection));
            foreach (string rel in new[]
                     {
                         "ui/top_panel/character_icon_ironclad.png",
                         "ui/top_panel/character_icon_ironclad_outline.png",
                         "packed/character_select/char_select_ironclad.png",
                     })
            {
                try
                {
                    var tex = ResourceLoader.Load<Texture2D>("res://images/" + rel);
                    string safe = rel.Replace('/', '_');
                    sb.Append(" | vanilla ").Append(rel).Append("=").Append(tex == null ? "<null>" : (tex.GetWidth() + "x" + tex.GetHeight()));
                    Image? img = tex?.GetImage();
                    if (img != null)
                    {
                        img.SavePng(Path.Combine(outDir, safe));
                    }
                }
                catch (Exception ex)
                {
                    sb.Append(" | vanilla ").Append(rel).Append("=ERR ").Append(ex.GetType().Name);
                }
            }
            sb.Append(" | assets ").Append(CheckAssets());
            string line = sb.ToString();
            ModEntry.Logger.Info("[Artoria] ARTORIA_UI " + line, 1);
            File.WriteAllText(Path.Combine(outDir, "ui_dump.txt"), line);
            return line;
        }
        catch (Exception ex)
        {
            return "ARTORIA_UI dump failed: " + ex.Message;
        }
    }

    private static string Desc(Texture2D? t) => t == null ? "<null>" : (t.GetWidth() + "x" + t.GetHeight());

    // 当前所有卡牌 / 能力 / 遗物图标使用的原版占位资源键（用于检查这些资源是否真的存在）。
    private static readonly string[] CardKeys =
    {
        "strike_ironclad", "defend_ironclad", "outrage", "impervious", "rage", "shrug_it_off",
        "barricade", "taunt", "flame_barrier", "inflame", "body_slam", "unmovable",
    };

    private static readonly string[] PowerKeys =
    {
        "flame_barrier_power", "thorns_power", "radiance_power", "well_laid_plans_power",
        "barricade_power", "afterimage_power", "strength_power", "vigor_power",
    };

    private static readonly string[] RelicKeys =
    {
        "burning_blood", "anchor", "runic_pyramid",
    };

    /// <summary>逐项检查卡图/能力/遗物占位资源是否存在（Y=存在，N=缺失）。仅测试命令调用。</summary>
    public static string CheckAssets()
    {
        var s = new System.Text.StringBuilder();
        foreach (string k in CardKeys)
        {
            bool atlas = ResourceLoader.Exists("res://images/atlases/card_atlas.sprites/ironclad/" + k + ".tres");
            bool png = ResourceLoader.Exists("res://images/packed/card_portraits/ironclad/" + k + ".png");
            s.Append(" card:").Append(k).Append('=').Append(atlas ? "Y" : "N").Append(png ? "Y" : "N");
        }
        foreach (string k in PowerKeys)
        {
            bool atlas = ResourceLoader.Exists("res://images/atlases/power_atlas.sprites/" + k + ".tres");
            bool png = ResourceLoader.Exists("res://images/powers/" + k + ".png");
            s.Append(" power:").Append(k).Append('=').Append(atlas ? "Y" : "N").Append(png ? "Y" : "N");
        }
        foreach (string k in RelicKeys)
        {
            bool atlas = ResourceLoader.Exists("res://images/atlases/relic_atlas.sprites/" + k + ".tres");
            bool outline = ResourceLoader.Exists("res://images/atlases/relic_outline_atlas.sprites/" + k + ".tres");
            bool png = ResourceLoader.Exists("res://images/relics/" + k + ".png");
            s.Append(" relic:").Append(k).Append('=').Append(atlas ? "Y" : "N").Append(outline ? "Y" : "N").Append(png ? "Y" : "N");
        }
        return s.ToString();
    }
}

// ---- 头像 / 头像轮廓（所有地方统一走 CharacterModel.IconTexture / IconOutlineTexture） ----

[HarmonyPatch(typeof(CharacterModel), nameof(CharacterModel.IconTexture), MethodType.Getter)]
internal static class ArtoriaIconTexturePatch
{
    private static void Postfix(CharacterModel __instance, ref Texture2D __result)
    {
        if (__instance is ArtoriaCharacter && ArtoriaUiArt.Face is { } tex)
        {
            __result = tex;
            ArtoriaUiArt.NoteIconTextureUsed();
        }
    }
}

[HarmonyPatch(typeof(CharacterModel), nameof(CharacterModel.IconOutlineTexture), MethodType.Getter)]
internal static class ArtoriaIconOutlineTexturePatch
{
    private static void Postfix(CharacterModel __instance, ref Texture2D __result)
    {
        if (__instance is ArtoriaCharacter && ArtoriaUiArt.FaceOutline is { } tex)
        {
            __result = tex;
            ArtoriaUiArt.NoteIconOutlineUsed();
        }
    }
}

[HarmonyPatch(typeof(CharacterModel), nameof(CharacterModel.Icon), MethodType.Getter)]
internal static class ArtoriaIconScenePatch
{
    private static void Postfix(CharacterModel __instance, ref Control __result)
    {
        if (!(__instance is ArtoriaCharacter))
        {
            return;
        }
        Control? custom = ArtoriaUiArt.CreateIconScene();
        if (custom == null)
        {
            return;
        }
        Control? original = __result;
        __result = custom;
        ArtoriaUiArt.NoteIconSceneUsed();
        try
        {
            original?.QueueFree();
        }
        catch
        {
            // 原占位场景可能还没入树，忽略。
        }
    }
}

// ---- 选人界面：角色选择按钮立绘 ----

[HarmonyPatch(typeof(NCharacterSelectButton), nameof(NCharacterSelectButton.Init))]
internal static class ArtoriaSelectButtonInitPatch
{
    private static void Postfix(NCharacterSelectButton __instance, CharacterModel character)
    {
        if (character is ArtoriaCharacter)
        {
            ArtoriaUiArt.ApplySelectIcon(__instance, __instance.IsLocked);
            ModEntry.Logger.Info("[Artoria] ARTORIA_UI_APPLIED select_icon", 1);
            ArtoriaUiArt.ScheduleShot("select_artoria_icons", 1.6);
        }
    }
}

[HarmonyPatch(typeof(NCharacterSelectButton), nameof(NCharacterSelectButton.InitAsRotating))]
internal static class ArtoriaSelectButtonRotatingPatch
{
    private static void Postfix(NCharacterSelectButton __instance, CharacterModel resolved)
    {
        if (resolved is ArtoriaCharacter)
        {
            ArtoriaUiArt.ApplySelectIcon(__instance, __instance.IsLocked);
        }
    }
}

// ---- 选人界面：选中角色后的背景 CG ----

[HarmonyPatch(typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen.SelectCharacter))]
internal static class ArtoriaSelectBackgroundPatch
{
    private static void Postfix(NCharacterSelectScreen __instance, NCharacterSelectButton charSelectButton)
    {
        if (charSelectButton == null)
        {
            return;
        }
        if (charSelectButton.Character is ArtoriaCharacter && !charSelectButton.IsLocked)
        {
            ArtoriaUiArt.ApplySelectBackground(__instance);
        }
    }
}
