using System;
using System.IO;
using Artoria.Audio;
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
    // ---- 旧库（参考模组 saber.spine-json，7 段；仅作新库缺失时的回退）----
    public const string LegacyIdle = "stand";
    public const string LegacyHurt = "hurt";
    public const string LegacyAttack = "attack_b";
    public const string LegacySpell = "spell";
    public const string LegacySpell02 = "spell02";
    public const string LegacyAttackEx = "fsm_attack_ex";
    public const string LegacyNoble = "NP_actor";

    // ---- 新 Atlas 库（research atlas_saber → model-maker 转出的 Spine 4.2.40 工程，29 段真实骨骼动画）----
    public const string AtlasDir = "atlas";
    public const string AtlasBaseName = "100100";
    public const string Wait = "wait";
    public const string Wait02 = "wait02";
    public const string Damage01 = "damage_01";
    public const string Damage02 = "damage_02";
    public const string StepFront = "step_front";
    public const string StepBack = "step_back";
    public const string StepFront02 = "step_front02";
    public const string StepBack02 = "step_back02";
    public const string AttackA = "attack_a";
    public const string AttackA02 = "attack_a02";
    public const string AttackA03 = "attack_a03";
    public const string AttackB = "attack_b";
    public const string AttackB02 = "attack_b02";
    public const string AttackB03 = "attack_b03";
    public const string AttackQ = "attack_q";
    public const string AttackQ02 = "attack_q02";
    public const string AttackEx = "attack_ex";
    public const string AttackEx02 = "attack_ex02";
    public const string AttackEx03 = "attack_ex03";
    public const string AttackEx04 = "attack_ex04";
    public const string Spell = "spell";
    public const string Spell02 = "spell02";
    public const string Spell03 = "spell03";
    public const string TreasureArms1 = "treasureArms1_a";
    public const string TreasureArms2 = "treasureArms2_a";
    public const string TreasureArms3 = "treasureArms3_a";
    public const string TreasureArms4 = "treasureArms4_a";

    /// <summary>新 Atlas 库文件是否就位（两个资源文件都在即启用新库；加载失败会自动回退旧库）。</summary>
    public static bool AtlasFilesPresent
    {
        get
        {
            try
            {
                string b = Path.Combine(ModDirectory(), "assets", "saber", AtlasDir, AtlasBaseName);
                return File.Exists(b + ".atlas") && File.Exists(b + ".spine-json");
            }
            catch
            {
                return false;
            }
        }
    }

    private static bool _usingAtlas = AtlasFilesPresent;

    /// <summary>当前实际加载的动画库：true = 新 Atlas 29 段；false = 旧库回退。</summary>
    public static bool UsingAtlas => _usingAtlas;

    // 兼容名：按当前库给出动画名（新库：wait / damage_01 / attack_b / spell / spell02 / attack_ex / treasureArms…）
    public static string Idle => _usingAtlas ? Wait : LegacyIdle;
    public static string Hurt => _usingAtlas ? Damage01 : LegacyHurt;
    public static string Attack => _usingAtlas ? AttackB : LegacyAttack;
    public static string SpellName => _usingAtlas ? Spell : LegacySpell;
    public static string Spell02Name => _usingAtlas ? Spell02 : LegacySpell02;
    public static string Heavy => _usingAtlas ? AttackEx : LegacyAttackEx;
    public static string Noble => _usingAtlas ? TreasureArms1 : LegacyNoble;

    /// <summary>参考模组对 Saber 战斗立绘使用的缩放（其 SpineBattle.Attach 用 0.5）。</summary>
    public static float SpriteScale => _usingAtlas ? AtlasSpriteScale : LegacySpriteScale;

    public const float LegacySpriteScale = 0.5f;
    /// <summary>
    /// 新 Atlas 工程为 Unity 模型转换的 Spine 4.2.40 骨架（坐标单位与旧库不同）。
    /// 原值 1.3（与旧版 0.5 立绘高度相当）；2027-01-01 第三轮按用户反馈“角色模型过小”，在 1.3 基础上再乘 1.5 → 1.95。
    /// </summary>
    public const float AtlasSpriteScale = 1.95f;

    /// <summary>
    /// 水平朝向系数：新 Atlas 骨架在转换后的坐标系里角色面朝 -X（向左），而本作战斗中我方在左、敌方在右，
    /// 因此战斗立绘需要水平镜像（Scale.X 取负）才能面向右侧的敌人；旧库回退保持原样。
    /// （宝具舞台 NobleTheater 里的 Actor/网格由原始演出数据自带镜像，不经过这里，保持原版朝左举剑。）
    /// </summary>
    public static float FacingX => _usingAtlas ? -1f : 1f;

    /// <summary>立绘节点的实际缩放向量（含朝向镜像）。</summary>
    public static Vector2 SpriteScaleVector => new Vector2(SpriteScale * FacingX, SpriteScale);

    /// <summary>
    /// 新 Atlas 立绘相对 NCreatureVisuals 的基准站位（实测：脚落在血条上方）；旧库为 (0,0)。
    /// 镜像后面向右侧，脚/身体中心相对节点原点左移，站位 X 由 -20 调到 +36 让脚仍落在血条上方（窗口实测标定）。
    /// </summary>
    public static Vector2 HomePosition => _usingAtlas ? new Vector2(36f, -30f) : Vector2.Zero;

    private const string NodeName = "ArtoriaSaberSpine";
    private const string AtlasNodeName = "ArtoriaSaberAtlas";

    private static GodotObject? _skeletonData;
    private static bool _loadAttempted;

    internal static string ModDirectory()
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

    /// <summary>加载一套 Spine 工程（atlas + spine-json）；失败返回 null 并记录原因。</summary>
    internal static GodotObject? LoadSkeleton(string basePath)
    {
        try
        {
            if (!File.Exists(basePath + ".atlas") || !File.Exists(basePath + ".spine-json"))
            {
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
                ModEntry.Logger.Warn("[Artoria] Saber spine skeleton data not ready: " + basePath);
                return null;
            }
            return data;
        }
        catch (Exception ex)
        {
            ModEntry.Logger.Warn("[Artoria] Saber spine load failed: " + basePath + " " + ex.GetType().Name + ": " + ex.Message);
            return null;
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
            if (_usingAtlas)
            {
                string atlasBase = Path.Combine(ModDirectory(), "assets", "saber", AtlasDir, AtlasBaseName);
                GodotObject? atlasData = LoadSkeleton(atlasBase);
                if (atlasData != null)
                {
                    _skeletonData = atlasData;
                    ModEntry.Logger.Info("[Artoria] Saber animation library = Atlas (100100, 29 clips)");
                    return atlasData;
                }
                ModEntry.Logger.Warn("[Artoria] Atlas animation library failed to load, falling back to legacy 7-clip spine");
                _usingAtlas = false;
            }
            string basePath = Path.Combine(ModDirectory(), "assets", "saber", "spine", "saber");
            GodotObject? legacy = LoadSkeleton(basePath);
            if (legacy == null)
            {
                ModEntry.Logger.Warn("[Artoria] Saber spine assets not found: " + basePath);
                return null;
            }
            _skeletonData = legacy;
            return legacy;
        }
        catch (Exception ex)
        {
            ModEntry.Logger.Warn("[Artoria] Saber spine load failed: " + ex.GetType().Name + ": " + ex.Message);
            return null;
        }
    }

    /// <summary>供 NobleTheater 复用已加载的新 Atlas 骨架数据（不重复解析 47MB JSON）。</summary>
    internal static GodotObject? SkeletonDataForStage()
    {
        if (!_usingAtlas)
        {
            return null;
        }
        return SkeletonData();
    }

    /// <summary>
    /// 宝具舞台专用：独立加载旧库（saber.spine-json，含原始 NP_actor），不影响战斗立绘使用的 Atlas 骨架。
    /// 参考模组 UnityMeshStage 的 Actor 就是旧库 + NP_actor，与 np.geom 相机参数配套（3.32 起宝具舞台固定使用）。
    /// </summary>
    internal static GodotObject? LegacySkeletonDataForStage()
    {
        return LoadSkeleton(Path.Combine(ModDirectory(), "assets", "saber", "spine", "saber"));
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
            actor.Scale = SpriteScaleVector;
            actor.Position = HomePosition;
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
            // 战斗开始语音：Attach 只在本角色进入战斗、首次创建 Attach 立绘节点时走一次（同一场战斗复用已有节点）。
            ArtoriaVoice.Play(ArtoriaVoice.BattleStart);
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
