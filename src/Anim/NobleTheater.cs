using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace Artoria.Anim;

/// <summary>
/// Excalibur 完整宝具演出舞台（表现层：舞台 Actor = 旧 Spine 骨架的原始 NP_actor + 参考模组 np.geom 特效数据；战斗立绘不受影响）。
///
/// 资源依据（2027-01-01 第二轮检查结论）：
///  · 旧 7 段库的 NP_actor 只有 1 个 slot「stance」和 4 个静态网格附件（NP_actor0/30/156/203，在 0/1.0/5.2/6.7667s 切换），
///   163 个 USFGO* 事件只是 FGO 时间线数据，没有任何对应特效节点；所以旧 NP_actor 只能摆出角色姿态，举剑后没有光炮。
///  · 新 Atlas 的 29 段是纯骨骼动画（无事件、无显隐/变形轨道），宝具角色动作只有 4 段：
///    treasureArms1_a（回身举剑）、treasureArms2_a（高举圣剑蓄力）、treasureArms3_a（蓄力微动）、treasureArms4_a（前倾横剑）；
///    参考模组 events.fate 的原始时间线：0.000 wait02 → 0.5836 treasureArms1_a → 1.8784 treasureArms2_a → 4.6398 treasureArms3_a
///    → 8.700 treasureArms4_a →（9.070 之后角色交给 3D 宝具序列网格，Spine Actor 隐藏）→ 12.200 USFGOActorBattleActionEvent 伤害
///    → 13.484 final_ray → 16.350 淡出 → 17.000 收尾 → 17.500 结束。
///  · 真正的“释放/光炮”阶段来自参考模组 assets/saber/mesh/np.geom（17.9MB，30fps×526 帧，raw-Deflate 压缩的 Unity 网格帧：
///    每帧相机参数 x/y/z/f + 若干部件：材质索引、正背面、顶点(屏幕坐标 1280×720)、UV、RGBA、三角形索引）+ materials.fate
///    （9 种材质的贴图/混合模式/gain）+ 100100_tex01/02.png、Start_nf_tex.png。参考模组 FateSkinsRuntime 的 UnityMeshStage
///    正是逐帧渲染这份数据，在 9.07s 之后接管角色并播放光炮（参考模组在此阶段隐藏 Spine Actor）。
///  · 本类移植了 UnityMeshStage 对 Saber 有效的部分：帧解码、逐部件三角形批次绘制（RenderingServer.CanvasItemAddTriangleArray）、
///    mix/add/mul 材质、Saber 专属的 189–212 帧面片淡出与 405+ 帧受光材质切换；Actor 使用旧 Spine 骨架播放原始 NP_actor
///    （参考模组 UnityMeshStage.Actor 即如此，与 np.geom 帧的 x/y/z/f 相机参数配套；新 Atlas 骨架坐标系不兼容，仅用于战斗立绘），
///    Actor.Position=(x,y)、Actor.Scale=(-1,1)*(F/Z)，9.0667s 后隐藏交给网格。其它附加演出（特写 cutin、背景滚动字幕、BGM/语音、伤害数字等）未移植。
/// </summary>
internal sealed class NobleTheater : IDisposable
{
    private const float ActorHideTime = 9.0667f;

    private sealed class MaterialSpec
    {
        [JsonPropertyName("name")] public string Name { get; set; } = "";
        [JsonPropertyName("tex")] public string Tex { get; set; } = "";
        [JsonPropertyName("mode")] public string Mode { get; set; } = "mix";
        [JsonPropertyName("shader")] public string Shader { get; set; } = "";
        [JsonPropertyName("gain")] public float[] Gain { get; set; } = new[] { 1f, 1f, 1f, 1f };
        [JsonPropertyName("cull")] public float Cull { get; set; }
        [JsonPropertyName("cutoff")] public float Cutoff { get; set; }
    }

    private sealed class Part
    {
        public int M;
        public bool Front;
        public Vector2[] Pos = Array.Empty<Vector2>();
        public Vector2[] UV = Array.Empty<Vector2>();
        public Color[] Col = Array.Empty<Color>();
        public int[] Idx = Array.Empty<int>();
    }

    private sealed class FrameData
    {
        public float X, Y, Z, F;
        public Part[] Parts = Array.Empty<Part>();
    }

    /// <summary>一个部件批次：一个 Node2D，在 Draw 时用 RenderingServer 画带纹理/顶点色的三角形数组。</summary>
    private sealed class Batch
    {
        public readonly Node2D Node = new Node2D
        {
            TextureFilter = CanvasItem.TextureFilterEnum.Linear,
            TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled
        };
        public int[] Indices = Array.Empty<int>();
        public Vector2[] Positions = Array.Empty<Vector2>();
        public Vector2[] UV = Array.Empty<Vector2>();
        public Color[] Colors = Array.Empty<Color>();
        public Rid Texture;

        public Batch()
        {
            Node.Draw += () =>
            {
                if (Indices.Length != 0)
                {
                    RenderingServer.CanvasItemAddTriangleArray(Node.GetCanvasItem(), Indices, Positions, Colors, UV, Array.Empty<int>(), Array.Empty<float>(), Texture, -1);
                }
            };
        }
    }

    private readonly CanvasLayer _layer = new CanvasLayer { Layer = 86 };
    private readonly ColorRect _backdrop = new ColorRect();
    private readonly Node2D _stage = new Node2D();
    private readonly Node2D? _actorNode;
    private readonly MegaSprite? _actorSprite;
    private MegaAnimationState? _actorState;
    private bool _actorStarted;
    private readonly GodotObject? _legacySkeleton;
    private static readonly float[] DiagTimes = { 0.5f, 5f, 8.5f, 9.1f, 12.2f };
    private int _diagNext;
    private bool _diagFirst = true;
    private readonly Texture2D[] _textures;
    private readonly Material[] _materials;
    private readonly float[][] _gains;
    private readonly byte[] _geom;
    private readonly long[] _offsets;
    private readonly int _fps;
    private readonly int _frameCount;
    private readonly List<Batch> _batches = new();
    private readonly Action<string> _trace;
    private FrameData? _frame;
    private int _lastFrame = -1;
    private volatile bool _disposed;
    // 释放/计数各一次性：无论走 Render 异常、正常 Dispose 还是构造失败后的清理，都只释放、只递减一次。
    private int _released;
    private int _counted;

    private static int _activeCount;

    /// <summary>
    /// 调试/测试专用故障注入：DebugOnly 命令 `artoria trial uifault noble-render` 打开后，下一次 Render 会在渲染前抛出异常，
    /// 用于复现「渲染异常 → 舞台必须立即释放且计数一致」的路径；抛一次后自动复位。正常游玩恒为 false。
    /// </summary>
    public static bool DebugFaultRender;

    /// <summary>当前仍挂在 SceneTree.Root 下的宝具舞台 CanvasLayer 数量（用于调试探针确认全屏黑底舞台无残留）。</summary>
    public static int ActiveCount => Volatile.Read(ref _activeCount);

    public bool Disposed => _disposed;

    /// <summary>舞台是否仍有效且挂在树内（场景切换/节点被销毁后为 false，演出循环据此立即收尾）。</summary>
    public bool IsAlive
    {
        get
        {
            if (_disposed)
            {
                return false;
            }
            try
            {
                return GodotObject.IsInstanceValid(_layer) && _layer.IsInsideTree();
            }
            catch
            {
                return false;
            }
        }
    }

    private NobleTheater(Creature creature, Action<string> trace)
    {
        _trace = trace;
        string dir = Path.Combine(SaberSpine.ModDirectory(), "assets", "saber", "noble");
        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        MaterialSpec[] specs = JsonSerializer.Deserialize<MaterialSpec[]>(File.ReadAllBytes(Path.Combine(dir, "materials.fate")), opts)
            ?? throw new InvalidDataException("materials.fate empty");
        _gains = new float[specs.Length][];
        _textures = new Texture2D[specs.Length];
        _materials = new Material[specs.Length];
        for (int i = 0; i < specs.Length; i++)
        {
            MaterialSpec s = specs[i];
            _gains[i] = s.Gain is { Length: >= 4 } ? s.Gain : new[] { 1f, 1f, 1f, 1f };
            string texPath = Path.Combine(dir, s.Tex + ".png");
            if (!File.Exists(texPath))
            {
                throw new FileNotFoundException("noble texture missing: " + texPath);
            }
            Image img = Image.LoadFromFile(texPath);
            _textures[i] = ImageTexture.CreateFromImage(img);
            if (s.Mode == "mul")
            {
                _materials[i] = new ShaderMaterial
                {
                    Shader = new Shader
                    {
                        Code = "shader_type canvas_item; render_mode unshaded,blend_mul; void fragment(){COLOR=mix(vec4(1.0),COLOR,COLOR.a);}"
                    }
                };
            }
            else
            {
                _materials[i] = new CanvasItemMaterial
                {
                    BlendMode = s.Mode == "add" ? CanvasItemMaterial.BlendModeEnum.Add : CanvasItemMaterial.BlendModeEnum.Mix,
                    LightMode = CanvasItemMaterial.LightModeEnum.Unshaded
                };
            }
        }
        _geom = File.ReadAllBytes(Path.Combine(dir, "np.geom"));
        _fps = BitConverter.ToInt32(_geom, 0);
        _frameCount = BitConverter.ToInt32(_geom, 4);
        _offsets = new long[_frameCount];
        for (int i = 0; i < _frameCount; i++)
        {
            _offsets[i] = BitConverter.ToInt64(_geom, 8 + i * 8);
        }

        // 舞台根：宝具背景是与 _stage 无关的全屏 ColorRect（锚点铺满视口，不随舞台镜像/缩放）；
        // 再挂部件批次与旧 Spine Actor。舞台变换只作用于 np.geom 网格与 Actor。
        _layer.Name = new StringName("ArtoriaNobleTheaterLayer");
        _stage.Name = new StringName("ArtoriaNobleTheaterStage");
        _backdrop.Name = new StringName("ArtoriaNobleTheaterBackdrop");
        _backdrop.Color = new Color(0.015f, 0.015f, 0.02f, 1f);
        _backdrop.MouseFilter = Control.MouseFilterEnum.Ignore;
        _backdrop.FocusMode = Control.FocusModeEnum.None;
        _backdrop.AnchorLeft = 0f;
        _backdrop.AnchorTop = 0f;
        _backdrop.AnchorRight = 1f;
        _backdrop.AnchorBottom = 1f;
        _backdrop.OffsetLeft = 0f;
        _backdrop.OffsetTop = 0f;
        _backdrop.OffsetRight = 0f;
        _backdrop.OffsetBottom = 0f;
        _layer.AddChild(_backdrop);

        // 宝具 Actor 用旧 Spine 骨架的原始 NP_actor（与 np.geom 相机参数同一坐标系）；战斗立绘仍走新 Atlas。
        GodotObject? data = SaberSpine.LegacySkeletonDataForStage();
        _legacySkeleton = data;
        _trace($"NOBLE-ACTOR-MODE legacy=1 dataLoaded={(data != null ? 1 : 0)}");
        if (data != null)
        {
            GodotObject? actorObj = (GodotObject)ClassDB.Instantiate("SpineSprite");
            if (actorObj is Node2D actor)
            {
                actor.Call("set_skeleton_data_res", (Variant)data);
                actor.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
                _stage.AddChild(actor);
                _actorNode = actor;
                _actorSprite = new MegaSprite((Variant)actor);
                _actorState = _actorSprite.TryGetAnimationState();
            }
        }
        _layer.AddChild(_stage);
        SceneTree? tree = creature.GetCreatureNode()?.GetTree();
        if (tree == null)
        {
            throw new InvalidOperationException("NobleTheater: no scene tree");
        }
        try
        {
            tree.Root.AddChild(_layer);
        }
        catch
        {
            // AddChild 可能已部分挂入：清理节点但不递减计数（此时尚未计数）。
            Release();
            throw;
        }
        // 先登记「已计数」再递增，Release 只对已计数对象递减一次。
        Interlocked.Exchange(ref _counted, 1);
        Interlocked.Increment(ref _activeCount);
    }

    /// <summary>尝试创建舞台；资源缺失或失败时返回 null（调用方回退为只播角色动作）。</summary>
    public static NobleTheater? TryCreate(Creature creature, Action<string> trace)
    {
        try
        {
            return new NobleTheater(creature, trace);
        }
        catch (Exception ex)
        {
            trace("NOBLE-THEATER-CREATE-FAIL " + ex.GetType().Name + ": " + ex.Message);
            return null;
        }
    }

    private FrameData Decode(int fi)
    {
        long start = _offsets[fi];
        long end = fi + 1 < _offsets.Length ? _offsets[fi + 1] : _geom.Length;
        int len = checked((int)(end - start));
        byte[] raw;
        using (var ms = new MemoryStream(_geom, (int)start, len, writable: false))
        using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
        using (var outMs = new MemoryStream())
        {
            ds.CopyTo(outMs);
            raw = outMs.ToArray();
        }
        using var br = new BinaryReader(new MemoryStream(raw, writable: false));
        float x = br.ReadSingle();
        float y = br.ReadSingle();
        float z = br.ReadSingle();
        float f = br.ReadSingle();
        int count = br.ReadInt32();
        if (count < 0 || count > 4096)
        {
            throw new InvalidDataException("np.geom part count " + count);
        }
        var parts = new Part[count];
        for (int j = 0; j < count; j++)
        {
            int m = br.ReadByte();
            bool front = br.ReadBoolean();
            int nv = br.ReadInt32();
            int ni = br.ReadInt32();
            if (m >= _gains.Length || nv < 1 || nv > 65535 || ni < 3 || ni % 3 != 0 || ni > 2000000)
            {
                throw new InvalidDataException("np.geom part header");
            }
            float[] g = _gains[m];
            var p = new Part { M = m, Front = front, Pos = new Vector2[nv], UV = new Vector2[nv], Col = new Color[nv], Idx = new int[ni] };
            for (int k = 0; k < nv; k++)
            {
                p.Pos[k] = new Vector2(br.ReadSingle(), br.ReadSingle());
                p.UV[k] = new Vector2(br.ReadSingle(), br.ReadSingle());
                float r = br.ReadByte() * g[0] / 255f;
                float gg = br.ReadByte() * g[1] / 255f;
                float b = br.ReadByte() * g[2] / 255f;
                float a = br.ReadByte() * g[3] / 255f;
                p.Col[k] = new Color(r, gg, b, a);
            }
            for (int k = 0; k < ni; k++)
            {
                p.Idx[k] = br.ReadUInt16();
            }
            parts[j] = p;
        }
        return new FrameData { X = x, Y = y, Z = z, F = f, Parts = parts };
    }

    /// <summary>按演出时间（动画时间，秒，已经乘以 Fast 倍率、已含 hitstop 放慢）渲染一帧画面。</summary>
    public void Render(float time)
    {
        if (_disposed || !IsAlive)
        {
            if (!_disposed)
            {
                _trace("NOBLE-THEATER-NOT-IN-TREE → dispose");
                Dispose();
            }
            return;
        }
        try
        {
            if (DebugFaultRender)
            {
                DebugFaultRender = false;
                throw new InvalidOperationException("debug noble render fault");
            }
            Vector2 size = _stage.GetViewportRect().Size;
            float k = Mathf.Min(size.X / 1280f, size.Y / 720f);
            _stage.Scale = new Vector2(-k, k);
            _stage.Position = (size - _stage.Scale * new Vector2(1280f, 720f)) * 0.5f;

            int fi = Math.Clamp((int)MathF.Round(time * _fps), 0, _frameCount - 1);
            if (fi != _lastFrame || _frame == null)
            {
                _lastFrame = fi;
                _frame = Decode(fi);
                ApplyFrame(fi, _frame);
            }

            // Actor：旧 Spine 的原始 NP_actor（整段 17.5s 轨道按 showTime 对齐）；位置/缩放跟随 np.geom 帧的相机参数（参考 UnityMeshStage）。
            AdvanceActor(time);
            if (_actorNode != null)
            {
                bool visible = _frame.F > 0f && _frame.Z > 0f && time < ActorHideTime;
                _actorNode.Visible = visible;
                if (visible)
                {
                    _actorNode.Position = new Vector2(_frame.X, _frame.Y);
                    // 参考模组 UnityMeshStage：Actor.Scale = (-1,1) * (F/Z)。旧库 NP_actor 与该公式配套，不加额外倍率。
                    float s = _frame.F / _frame.Z;
                    _actorNode.Scale = new Vector2(-s, s);
                }
            }
            TraceDiag(time);
        }
        catch (Exception ex)
        {
            _trace("NOBLE-THEATER-RENDER-FAIL " + ex.GetType().Name + ": " + ex.Message);
            // 统一走 Release：立即隐藏并脱离 SceneTree.Root、释放节点、幂等递减 _activeCount。
            // 不能只置 _disposed 再 QueueFree：那样 Dispose() 会被 _disposed 提前短路，计数永久少减且节点只依赖帧末释放。
            Release();
        }
    }

    private void AdvanceActor(float time)
    {
        if (_actorNode == null || _actorSprite == null)
        {
            return;
        }
        if (_actorState == null)
        {
            _actorState = _actorSprite.TryGetAnimationState();
        }
        if (_actorState == null)
        {
            return;
        }
        if (!_actorStarted)
        {
            _actorState.SetTimeScale(1f); // 演出时钟本身已按 showTime（含 Fast 倍率）推进；轨道时间 1:1 对齐 showTime
            _actorState.SetAnimation(SaberSpine.LegacyNoble, false, 0); // 旧库原始 NP_actor（17.5s，4 个姿态附件按原关键点切换）
            _actorStarted = true;
            _trace("NOBLE-ACTOR legacy clip=NP_actor");
        }
        using MegaTrackEntry? cur = _actorState.GetCurrent(0);
        if (cur != null)
        {
            cur.SetTrackTime(Mathf.Clamp(time, 0f, cur.GetAnimationEnd() - 0.001f));
        }
    }

    private static string Fmt(Transform2D t)
        => $"[{t.X.X:0.##},{t.X.Y:0.##},{t.Y.X:0.##},{t.Y.Y:0.##},{t.Origin.X:0.##},{t.Origin.Y:0.##}]";

    /// <summary>对照实验诊断：在首帧与 0.5/5/8.5/9.1/12.2s 各输出一次视口/窗口/Stage/Actor 的真实换算数值（仅 ARTORIA_ANIM_TRACE=1）。</summary>
    private void TraceDiag(float time)
    {
        bool fire = _diagFirst;
        if (_diagFirst)
        {
            _diagFirst = false;
        }
        else if (_diagNext < DiagTimes.Length && time >= DiagTimes[_diagNext])
        {
            fire = true;
            _diagNext++;
        }
        if (!fire)
        {
            return;
        }
        try
        {
            Viewport vp = _layer.GetViewport();
            Rect2 vis = vp.GetVisibleRect();
            Rect2 vpr = _stage.GetViewportRect();
            Window? win = _layer.GetWindow();
            string winStr = win != null
                ? $"winSize={win.Size} scaleSize={win.ContentScaleSize} scaleMode={win.ContentScaleMode} scaleAspect={win.ContentScaleAspect} scaleFactor={win.ContentScaleFactor}"
                : "win=null";
            Transform2D ct = vp.GetCanvasTransform();
            Transform2D ft = _layer.GetFinalTransform();
            string actorStr = _actorNode != null
                ? $"actorVis={(_actorNode.Visible ? 1 : 0)} actorPos=({_actorNode.Position.X:0.##},{_actorNode.Position.Y:0.##}) actorScale=({_actorNode.Scale.X:0.###},{_actorNode.Scale.Y:0.###})"
                : "actor=null";
            string camStr = _frame != null
                ? $"cam=({_frame.X:0.##},{_frame.Y:0.##},{_frame.Z:0.###},{_frame.F:0.###})"
                : "cam=null";
            _trace($"NOBLE-DIAG t={time:0.###} visSize=({vis.Size.X:0.##},{vis.Size.Y:0.##}) visPos=({vis.Position.X:0.##},{vis.Position.Y:0.##}) vpRect=({vpr.Size.X:0.##},{vpr.Size.Y:0.##}) {winStr} windowPx={DisplayServer.WindowGetSize()} canvasT={Fmt(ct)} layerFinalT={Fmt(ft)} stagePos=({_stage.Position.X:0.##},{_stage.Position.Y:0.##}) stageScale=({_stage.Scale.X:0.###},{_stage.Scale.Y:0.###}) {camStr} {actorStr}");
        }
        catch (Exception ex)
        {
            _trace("NOBLE-DIAG-FAIL " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private void ApplyFrame(int fi, FrameData frame)
    {
        Part[] parts = frame.Parts;
        for (int j = 0; j < parts.Length; j++)
        {
            Part p = parts[j];
            int m = p.M;
            bool front = p.Front;
            Vector2[] pos = p.Pos;
            Vector2[] uv = p.UV;
            Color[] col = p.Col;
            int[] idx = p.Idx;
            int nv = pos.Length;
            Material mat = _materials[m];
            int z = front ? 1 : -1;

            // Saber 专属：189–212 帧（约 6.30–7.07s）一块背面受光面片淡入淡出（移植自参考 UnityMeshStage.Render）。
            if (fi >= 189 && fi <= 212 && m == 3 && !front && nv == 4
                && Mathf.Abs(uv[0].X - 0.3125f) < 0.001f && Mathf.Abs(uv[0].Y) < 0.001f)
            {
                float a = 1f - Mathf.SmoothStep(189f, 194f, fi) + Mathf.SmoothStep(209f, 212f, fi);
                col = (Color[])col.Clone();
                for (int k = 0; k < nv; k++)
                {
                    col[k] *= a;
                }
            }
            // Saber 专属：405 帧之后（约 13.5s，最终光线的受光面，85 顶点的部件）把 mix 材质换成对应贴图的叠加混合。
            if (fi >= 405 && nv == 85 && (m == 1 || m == 0 || m == 3))
            {
                z = 0;
                mat = _materials[m == 1 ? 6 : 3];
            }

            if (j >= _batches.Count)
            {
                var batch = new Batch();
                _stage.AddChild(batch.Node);
                _batches.Add(batch);
            }
            Batch b = _batches[j];
            b.Node.Visible = true;
            b.Node.ZIndex = z;
            b.Node.Material = mat;
            b.Indices = idx;
            b.Positions = pos;
            b.UV = uv;
            b.Colors = col;
            b.Texture = _textures[m].GetRid();
            b.Node.QueueRedraw();
        }
        for (int j = parts.Length; j < _batches.Count; j++)
        {
            _batches[j].Node.Visible = false;
        }
    }

    public void Dispose()
    {
        Release();
    }

    /// <summary>
    /// 幂等释放：隐藏并立即脱离 SceneTree.Root（不等帧末），QueueFree；同时把计数正好递减一次。
    /// Render 异常分支与 Dispose 共用它，消除「_disposed 已置真 → Dispose 直接 return → 计数/节点不一致」。
    /// </summary>
    private void Release()
    {
        if (Interlocked.Exchange(ref _released, 1) != 0)
        {
            return;
        }
        _disposed = true;
        if (Interlocked.Exchange(ref _counted, 0) != 0)
        {
            Interlocked.Decrement(ref _activeCount);
        }
        try
        {
            if (GodotObject.IsInstanceValid(_layer))
            {
                // 立即停止渲染并脱离 Root（不等帧末 QueueFree）：全屏黑底不会在场景切换后继续盖屏；QueueFree 仍按原版释放节点。
                try
                {
                    _layer.Visible = false;
                }
                catch
                {
                }
                try
                {
                    Node? parent = _layer.GetParent();
                    parent?.RemoveChild(_layer);
                }
                catch
                {
                }
                try
                {
                    _layer.QueueFree();
                }
                catch
                {
                }
            }
        }
        catch
        {
            // 节点已销毁
        }
        try
        {
            _trace("NOBLE-THEATER-RELEASED active=" + Volatile.Read(ref _activeCount));
        }
        catch
        {
            // TRACE 失败不影响释放
        }
    }
}
