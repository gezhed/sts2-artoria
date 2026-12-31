using System;
using System.IO;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;

namespace Artoria.Anim;

/// <summary>
/// Saber（FGO）Spine 战斗资源的加载与挂载（纯表现层）。
/// 资源来自参考模组「Fate · 阿爾托莉雅 0.7.44」（3858259764）的 assets/saber/spine：
/// saber.atlas / saber.spine-json / saber.png（FGO 提取资源，版权归原权利人，仅本地个人使用）。
/// 使用游戏内置的 Spine 运行时（ClassDB 的 SpineSprite / SpineAtlasResource / SpineSkeletonFileResource /
/// SpineSkeletonDataResource），与参考模组 SpineBattle.Data 的加载方式一致；本模组不依赖 FateSkinsRuntime.dll。
/// 只在阿尔托莉雅自己的 NCreatureVisuals 上新增 SpineSprite 并隐藏原铁甲战士视觉节点，不改动铁甲战士资源，
/// 也不影响其他角色。
/// </summary>
internal static class SaberSpine
{
    // FGO Saber 的 7 个 Spine 动画名（来自参考模组的 saber.spine-json）
    public const string Idle = "stand";          // 持剑站立（循环，约 5.17s）
    public const string Hurt = "hurt";           // 受击（约 0.53s）
    public const string Attack = "attack_b";     // 剑击（约 1.9s）
    public const string Spell = "spell";         // 举剑/蓄力/施放（约 1.97s）
    public const string Spell02 = "spell02";     // 第二种技能/守护姿态（约 2.3s）
    public const string AttackEx = "fsm_attack_ex"; // 强力连斩/终结剑击（约 3.17s）
    public const string Noble = "NP_actor";      // 宝具解放演出（完整约 17.5s）

    /// <summary>参考模组对 Saber 战斗立绘使用的缩放（其 SpineBattle.Attach 用 0.5）。</summary>
    public const float SpriteScale = 0.5f;

    private const string NodeName = "ArtoriaSaberSpine";
    private const string AtlasNodeName = "ArtoriaSaberAtlas";

    private static GodotObject? _skeletonData;
    private static bool _loadAttempted;

    private static string ModDirectory()
    {
        try
        {
            return Path.GetDirectoryName(typeof(SaberSpine).Assembly.Location) ?? "";
        }
        catch
        {
            return "";
        }
    }

    private static GodotObject? SkeletonData()
    {
        if (_loadAttempted)
        {
            return _skeletonData;
        }
        _loadAttempted = true;
        try
        {
            string basePath = Path.Combine(ModDirectory(), "assets", "saber", "spine", "saber");
            if (!File.Exists(basePath + ".atlas") || !File.Exists(basePath + ".spine-json"))
            {
                ModEntry.Logger.Warn("[Artoria] Saber spine assets not found: " + basePath);
                return null;
            }
            var atlas = (GodotObject)ClassDB.Instantiate("SpineAtlasResource");
            var file = (GodotObject)ClassDB.Instantiate("SpineSkeletonFileResource");
            if (atlas.Call("load_from_atlas_file", basePath + ".atlas").AsInt32() != 0)
            {
                ModEntry.Logger.Warn("[Artoria] Saber spine atlas load failed: " + basePath + ".atlas");
                return null;
            }
            if (file.Call("load_from_file", basePath + ".spine-json").AsInt32() != 0)
            {
                ModEntry.Logger.Warn("[Artoria] Saber spine skeleton load failed: " + basePath + ".spine-json");
                return null;
            }
            var data = (GodotObject)ClassDB.Instantiate("SpineSkeletonDataResource");
            data.Set("atlas_res", (Variant)atlas);
            data.Set("skeleton_file_res", (Variant)file);
            if (!data.Call("is_skeleton_data_loaded").AsBool())
            {
                ModEntry.Logger.Warn("[Artoria] Saber spine skeleton data not ready");
                return null;
            }
            _skeletonData = data;
            return data;
        }
        catch (Exception ex)
        {
            ModEntry.Logger.Warn("[Artoria] Saber spine load failed: " + ex.GetType().Name + ": " + ex.Message);
            return null;
        }
    }

    /// <summary>
    /// 在铁甲战士原本的视觉容器（NCreatureVisuals）里挂上 Saber SpineSprite，并隐藏原铁甲战士视觉节点。
    /// 返回包装 Saber 节点的 MegaSprite（供原版 CreatureAnimator 驱动）；失败时返回 null，调用方回退到原 controller。
    /// </summary>
    public static MegaSprite? Attach(MegaSprite? originalController)
    {
        try
        {
            if (originalController == null)
            {
                return null;
            }
            Node? original = originalController.BoundObject as Node;
            if (original == null || !GodotObject.IsInstanceValid(original))
            {
                return null;
            }
            Node? parent = original.GetParent();
            if (parent == null)
            {
                return null;
            }

            Node2D? existingActor = parent.GetNodeOrNull<Node2D>(NodeName);
            if (existingActor != null && GodotObject.IsInstanceValid(existingActor))
            {
                return new MegaSprite((Variant)existingActor);
            }

            GodotObject? data = SkeletonData();
            if (data == null)
            {
                return null;
            }

            GodotObject? actorObj = (GodotObject)ClassDB.Instantiate("SpineSprite");
            if (actorObj is not Node2D actor)
            {
                return null;
            }
            actor.Name = NodeName;
            actor.Call("set_skeleton_data_res", (Variant)data);
            actor.Scale = Vector2.One * SpriteScale;
            actor.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
            parent.AddChild(actor);

            // 隐藏铁甲战士原视觉节点（仍保留其节点与骨架，只是不显示）；并持续压住它的可见性，
            // 防止原版某些流程（如恐惧模式切换 / UpdatePhobiaMode）再次把它显示出来。
            HideNode(original);
            Node? phobia = parent.GetNodeOrNull<Node>("%PhobiaModeVisuals");
            if (phobia != null)
            {
                HideNode(phobia);
            }
            return new MegaSprite((Variant)actor);
        }
        catch (Exception ex)
        {
            ModEntry.Logger.Warn("[Artoria] Saber spine attach failed: " + ex.GetType().Name + ": " + ex.Message);
            return null;
        }
    }

    private static void HideNode(Node node)
    {
        if (node is not CanvasItem item)
        {
            return;
        }
        item.Hide();
        item.VisibilityChanged += () =>
        {
            try
            {
                if (GodotObject.IsInstanceValid(item) && item.Visible)
                {
                    item.Hide();
                }
            }
            catch
            {
                // 节点正在销毁时忽略。
            }
        };
    }
}
