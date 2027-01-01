using System;
using System.Collections.Generic;
using System.Text;
using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;

namespace Artoria.Testing;

/// <summary>
/// 只读 UI / 场景树诊断探针（DebugOnly：`artoria uiscene`、`artoria trial uiscene`、`artoria trial uistate` 的扩展段）。
/// 目的：商店黑屏时区分「宝具舞台全屏黑底 CanvasLayer 残留在 SceneTree.Root」「Modal/Overlay 残留」「商店 UI 未建成/按钮被禁用」
/// 「全屏 Control 以 MouseFilter=Stop 吃掉鼠标」这几类问题；不修改任何节点、不清理任何栈。
/// 输出全部来自运行时真实节点（Node.GetChildren 遍历 SceneTree.Root），不依赖 NobleTheater.ActiveCount 等静态计数。
/// 说明：CanvasItem.GetViewportRect() 返回视口矩形而不是节点自身矩形，因此全屏/命中判定只对 Control 用 GetGlobalRect()；
/// Node2D 不是 Control、没有 MouseFilter，不参与 GUI 命中，仅作为 NobleTheater 舞台子节点（名称 ArtoriaNoble*）被记录。
/// </summary>
internal static class ArtoriaUiProbe
{
    public static string DescribeFull()
    {
        try
        {
            Prober p = new Prober();
            return p.Run();
        }
        catch (Exception ex)
        {
            return "ARTORIA_UISCENE error=" + ex.GetType().Name + ":" + ex.Message;
        }
    }

    public static string Summary()
    {
        try
        {
            Prober p = new Prober();
            p.Run();
            return p.Summary;
        }
        catch (Exception ex)
        {
            return "sceneProbe=err:" + ex.GetType().Name;
        }
    }

    private sealed class Prober
    {
        private const int MaxNodes = 20000;
        private const int MaxDepth = 32;
        private const int MaxNodeLines = 160;
        private const int MaxLayerLines = 60;
        private const int MaxHitLines = 60;
        private const int MaxFullStopLines = 40;
        private const int MaxFocusLines = 30;
        private const int MaxSuspiciousLines = 60;

        private SceneTree? _tree;
        private Window? _window;
        private Node? _root;
        private Rect2 _viewRect;
        private bool _hasViewRect;
        private Vector2 _globalMouse;
        private Vector2 _localMouse;
        private bool _hasMouse;
        private int _rootKids;
        private int _visited;
        private int _skippedSpine;
        private bool _truncated;

        private int _canvasVisible;
        private int _nobleLayerCount;
        private int _fullCount;
        private int _fullStopCount;
        private int _stopCount;
        private int _stopHitCount;
        private int _focusCount;
        private int _visibleInTreeCount;
        private int _controlCount;
        private int _shopNodesInTree;
        private int _shopNodesVisible;
        private string _firstFocus = "-";

        private readonly List<string> _rootLines = new List<string>();
        private readonly List<string> _candLines = new List<string>();
        private readonly List<string> _layerLines = new List<string>();
        private readonly List<string> _shopLines = new List<string>();
        private readonly List<string> _modalLines = new List<string>();
        private readonly List<string> _focusLines = new List<string>();
        private readonly List<string> _hitLines = new List<string>();
        private readonly List<string> _fullStopLines = new List<string>();
        private readonly List<string> _suspiciousLines = new List<string>();

        private int _emittedNodeLines;
        private int _emittedLayerLines;
        private int _emittedHitLines;
        private int _emittedFullStopLines;
        private int _emittedFocusLines;
        private int _emittedSuspiciousLines;

        private string _shopSummary = "shopPresent=0";
        private string _summary = "sceneProbe=na";

        public string Summary => _summary;

        public string Run()
        {
            _tree = FindTree();
            StringBuilder sb = new StringBuilder();
            if (_tree == null)
            {
                _summary = "sceneProbe=tree-null";
                sb.Append("ARTORIA_UISCENE ver=1 tree=null");
                return sb.ToString();
            }
            try
            {
                _window = _tree.Root;
            }
            catch
            {
                _window = null;
            }
            _root = _window;
            if (_root == null || !GodotObject.IsInstanceValid(_root))
            {
                _summary = "sceneProbe=root-invalid";
                sb.Append("ARTORIA_UISCENE ver=1 tree=ok root=invalid");
                return sb.ToString();
            }
            try
            {
                _viewRect = _window.GetVisibleRect();
                _hasViewRect = true;
            }
            catch
            {
                _hasViewRect = false;
            }
            Walk(_root, 1);
            ProbeShop();
            ProbeModalOverlay();

            string room = RoomName();
            sb.Append($"ARTORIA_UISCENE ver=2 room={room} testMode={(TestMode.IsOn ? 1 : 0)} rootKids={_rootKids} visited={_visited} skippedSpine={_skippedSpine} truncated={(_truncated ? 1 : 0)} ");
            if (_hasViewRect)
            {
                sb.Append($"viewPos=({_viewRect.Position.X:0.###},{_viewRect.Position.Y:0.###}) viewSize=({_viewRect.Size.X:0.###}x{_viewRect.Size.Y:0.###}) ");
            }
            else
            {
                sb.Append("view=na ");
            }
            if (_hasMouse)
            {
                sb.Append($"gMouse=({_globalMouse.X:0.###},{_globalMouse.Y:0.###}) lMouse=({_localMouse.X:0.###},{_localMouse.Y:0.###}) ");
            }
            else
            {
                sb.Append("mouse=na ");
            }
            sb.Append($"canvasVisible={_canvasVisible} nobleLayers={_nobleLayerCount} controls={_controlCount} visibleInTree={_visibleInTreeCount} fullControls={_fullCount} stopFullControls={_fullStopCount} stopControls={_stopCount} stopHitMouse={_stopHitCount} focus={_focusCount} focusFirst={_firstFocus} shopNodes={_shopNodesInTree} shopNodesInTree={_shopNodesVisible}");
            AppendList(sb, "\n--ROOT--", _rootLines);
            AppendList(sb, "\n--CANDIDATES--", _candLines);
            AppendList(sb, "\n--LAYERS--", _layerLines);
            AppendList(sb, "\n--SUSPICIOUS--", _suspiciousLines);
            AppendList(sb, "", _shopLines);
            AppendList(sb, "", _modalLines);
            AppendList(sb, "\n--FOCUS--", _focusLines);
            AppendList(sb, "\n--HIT--", _hitLines);
            AppendList(sb, "\n--STOP-FULL--", _fullStopLines);
            _summary = BuildSummary();
            sb.Append($"\nARTORIA_UISCENE_END " + _summary + "\n");
            return sb.ToString();
        }

        private static SceneTree? FindTree()
        {
            try
            {
                object? loop = Engine.GetMainLoop();
                return loop as SceneTree;
            }
            catch
            {
                return null;
            }
        }

        private static string RoomName()
        {
            try
            {
                var run = RunManager.Instance?.DebugOnlyGetState();
                return run?.CurrentRoom?.GetType().Name ?? "null";
            }
            catch
            {
                return "error";
            }
        }

        private static void AppendList(StringBuilder sb, string header, List<string> list)
        {
            if (list.Count == 0)
            {
                return;
            }
            if (header.Length != 0)
            {
                sb.Append(header);
            }
            foreach (string line in list)
            {
                sb.Append("\n" + line);
            }
        }

        private string BuildSummary()
        {
            string focus = _focusCount == 0 ? "none" : _firstFocus;
            return $"sceneProbe=1 testMode={(TestMode.IsOn ? 1 : 0)} sceneRootKids={_rootKids} sceneVisited={_visited} sceneSkippedSpine={_skippedSpine} sceneTruncated={(_truncated ? 1 : 0)} sceneCanvasLayers={_canvasVisible} sceneNobleLayers={_nobleLayerCount} sceneControls={_controlCount} sceneFullControls={_fullCount} sceneStopFullControls={_fullStopCount} sceneStopControls={_stopCount} sceneStopHitMouse={_stopHitCount} sceneFocusCount={_focusCount} sceneFocusFirst={focus} sceneShopNodes={_shopNodesInTree} sceneShopNodesInTree={_shopNodesVisible} {_shopSummary}";
        }

        private void Walk(Node parent, int depth)
        {
            if (depth > MaxDepth)
            {
                _truncated = true;
                return;
            }
            try
            {
                foreach (Node child in parent.GetChildren())
                {
                    if (_visited >= MaxNodes)
                    {
                        _truncated = true;
                        return;
                    }
                    _visited++;
                    if (depth == 1)
                    {
                        _rootKids++;
                    }
                    string name = NameOf(child);
                    if (name.StartsWith("@SpineMesh") || name.StartsWith("@Spine"))
                    {
                        // Spine 网格节点数量巨大（单个角色可上万），与 UI/输入无关：只计数、不递归。
                        _skippedSpine++;
                        continue;
                    }
                    try
                    {
                        Dump(child, depth);
                    }
                    catch (Exception ex)
                    {
                        if (depth == 1)
                        {
                            _rootLines.Add($"ARTORIA_UISCENE_NODE depth=1 dumpErr={ex.GetType().Name}");
                        }
                    }
                    if (_visited >= MaxNodes)
                    {
                        _truncated = true;
                        return;
                    }
                    Walk(child, depth + 1);
                }
            }
            catch (Exception ex)
            {
                if (depth <= 2)
                {
                    _candLines.Add($"ARTORIA_UISCENE_CHILDREN-ERR depth={depth} {ex.GetType().Name}");
                }
            }
        }

        private static string TypeOf(Node n)
        {
            try
            {
                return n.GetType().Name ?? "?";
            }
            catch
            {
                return "?";
            }
        }

        private static string NameOf(Node n)
        {
            try
            {
                object? nameObj = n.Name;
                return nameObj == null ? "" : nameObj.ToString();
            }
            catch
            {
                return "";
            }
        }

        private static string F(string s) => string.IsNullOrEmpty(s) ? "-" : s;

        private static int Kids(Node n)
        {
            try
            {
                return n.GetChildCount();
            }
            catch
            {
                return -1;
            }
        }

        private static string RectText(Rect2 r) => $"({r.Position.X:0},{r.Position.Y:0},{r.Size.X:0}x{r.Size.Y:0})";

        private static string MouseName(Control ctl, out long mouseValue)
        {
            long v = -1;
            try
            {
                v = (long)ctl.MouseFilter;
            }
            catch
            {
                v = -1;
            }
            mouseValue = v;
            switch (v)
            {
                case 0:
                    return "Stop";
                case 1:
                    return "Pass";
                case 2:
                    return "Ignor";
                default:
                    return "na" + v;
            }
        }

        private bool IsFull(Rect2 r)
        {
            if (!_hasViewRect)
            {
                return false;
            }
            try
            {
                return r.Size.X >= _viewRect.Size.X * 0.9f && r.Size.Y >= _viewRect.Size.Y * 0.9f;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsNobleLayer(string name, int layer)
        {
            if (name.StartsWith("ArtoriaNoble"))
            {
                return true;
            }
            return layer == 86 && name.Length == 0;
        }

        private static bool IsSuspiciousNode(string type, string name)
        {
            if (name.StartsWith("ArtoriaNoble") || name.Equals("ProceedButton") || name.Equals("MerchantButton") || name.Equals("Inventory") || name.Equals("CharacterContainer"))
            {
                return true;
            }
            if (type.StartsWith("NMerchant") || type.StartsWith("NRewardsScreen") || type.Equals("NMapScreen") || type.StartsWith("NRestSite") || type.StartsWith("NChooseA") || type.StartsWith("NGenericPopup"))
            {
                return true;
            }
            return false;
        }

        private static bool IsShopNode(string type, string name)
        {
            return type.StartsWith("NMerchant") || type.Equals("MerchantRoom") || name.Contains("Merchant") || name.Contains("Shop");
        }

        private bool ParentIsNoble(Node n)
        {
            try
            {
                Node p = n.GetParent();
                return p != null && NameOf(p).StartsWith("ArtoriaNoble");
            }
            catch
            {
                return false;
            }
        }

        private void TakeMouse(Node n)
        {
            if (_hasMouse)
            {
                return;
            }
            try
            {
                CanvasItem? ci = n as CanvasItem;
                if (ci == null)
                {
                    return;
                }
                _globalMouse = ci.GetGlobalMousePosition();
                _localMouse = ci.GetLocalMousePosition();
                _hasMouse = true;
            }
            catch
            {
                // 鼠标坐标探针失败不影响其余输出。
            }
        }

        private void AddSuspicious(string body)
        {
            if (_emittedSuspiciousLines >= MaxSuspiciousLines)
            {
                return;
            }
            _emittedSuspiciousLines++;
            _suspiciousLines.Add("ARTORIA_UISCENE_SUSPICIOUS " + body);
        }

        private void Dump(Node n, int depth)
        {
            if (!GodotObject.IsInstanceValid(n))
            {
                return;
            }
            string type = TypeOf(n);
            string name = NameOf(n);
            bool inTree = false;
            try
            {
                inTree = n.IsInsideTree();
            }
            catch
            {
                inTree = false;
            }
            TakeMouse(n);
            if (IsShopNode(type, name))
            {
                _shopNodesInTree++;
                if (inTree)
                {
                    _shopNodesVisible++;
                }
            }

            CanvasLayer? cl = n as CanvasLayer;
            if (cl != null)
            {
                int layer = -1;
                bool lvis = false;
                try
                {
                    layer = cl.Layer;
                }
                catch
                {
                }
                try
                {
                    lvis = cl.Visible;
                }
                catch
                {
                }
                int kids = Kids(n);
                bool noble = IsNobleLayer(name, layer);
                string line = $"ARTORIA_UISCENE_LAYER depth={depth} type={F(type)} name={F(name)} tag={(noble ? "noble-theater" : "-")} layer={layer} vis={(lvis ? 1 : 0)} inTree={(inTree ? 1 : 0)} children={kids}";
                if (depth == 1)
                {
                    if (_rootLines.Count < 80)
                    {
                        _rootLines.Add(line);
                    }
                }
                else if (_emittedLayerLines < MaxLayerLines)
                {
                    _emittedLayerLines++;
                    _layerLines.Add(line);
                }
                if (inTree && lvis)
                {
                    _canvasVisible++;
                    if (noble)
                    {
                        _nobleLayerCount++;
                    }
                }
                if (noble)
                {
                    AddSuspicious($"kind=canvasLayer depth={depth} type={F(type)} name={F(name)} tag=noble-theater layer={layer} vis={(lvis ? 1 : 0)} inTree={(inTree ? 1 : 0)} children={kids}");
                }
                return;
            }

            Control? ctl = n as Control;
            CanvasItem? ci = n as CanvasItem;
            bool visible = false;
            bool visInTree = false;
            int z = -999;
            if (ci != null)
            {
                try
                {
                    visible = ci.Visible;
                }
                catch
                {
                }
                try
                {
                    visInTree = ci.IsVisibleInTree();
                }
                catch
                {
                }
                try
                {
                    z = ci.ZIndex;
                }
                catch
                {
                }
                if (inTree && visible && visInTree)
                {
                    _visibleInTreeCount++;
                }
            }
            if (ctl == null)
            {
                bool nobleChild = name.StartsWith("ArtoriaNoble") || ParentIsNoble(n) || type == "SpineSprite";
                bool susp = IsSuspiciousNode(type, name);
                if (depth == 1)
                {
                    if (_rootLines.Count < 80)
                    {
                        _rootLines.Add($"ARTORIA_UISCENE_NODE depth=1 kind={(ci == null ? "node" : "node2d")} type={F(type)} name={F(name)} inTree={(inTree ? 1 : 0)} children={Kids(n)}");
                    }
                }
                else if ((ci != null && nobleChild) || (ci == null && susp))
                {
                    if (_emittedNodeLines < MaxNodeLines)
                    {
                        _emittedNodeLines++;
                        _candLines.Add($"ARTORIA_UISCENE_NODE depth={depth} kind={(ci == null ? "node" : "node2d")} type={F(type)} name={F(name)} tag={(nobleChild ? "noble-theater" : "-")} inTree={(inTree ? 1 : 0)} vis={(ci != null ? (visible ? 1 : 0) : 0)} visInTree={(ci != null ? (visInTree ? 1 : 0) : 0)} z={z} mouse=na full=na rect=na hitG=0 hitL=0");
                    }
                }
                if (nobleChild || susp)
                {
                    AddSuspicious($"kind=node depth={depth} type={F(type)} name={F(name)} inTree={(inTree ? 1 : 0)} vis={(visible ? 1 : 0)} tag={(nobleChild ? "noble-theater" : "-")}");
                }
                return;
            }

            _controlCount++;
            Rect2 rect = default(Rect2);
            bool hasRect = false;
            try
            {
                rect = ctl.GetGlobalRect();
                hasRect = true;
            }
            catch
            {
                hasRect = false;
            }
            bool full = hasRect && IsFull(rect);
            string mouse = MouseName(ctl, out long mf);
            bool focus = false;
            try
            {
                focus = ctl.HasFocus();
            }
            catch
            {
            }
            bool isClickable = false;
            bool ena = true;
            NClickableControl? ck = ctl as NClickableControl;
            if (ck != null)
            {
                isClickable = true;
                try
                {
                    ena = ck.IsEnabled;
                }
                catch
                {
                    ena = false;
                }
            }
            bool hitG = false;
            bool hitL = false;
            if (hasRect && _hasMouse)
            {
                try
                {
                    hitG = rect.HasPoint(_globalMouse);
                    hitL = _localMouse.X >= 0 && _localMouse.Y >= 0 && _localMouse.X <= rect.Size.X && _localMouse.Y <= rect.Size.Y;
                }
                catch
                {
                }
            }
            if (inTree && visible && full)
            {
                _fullCount++;
            }
            if (inTree && visible && mf == 0)
            {
                _stopCount++;
                if (full)
                {
                    _fullStopCount++;
                }
                if (hitG || hitL)
                {
                    _stopHitCount++;
                }
            }
            bool nobleCtl = name.StartsWith("ArtoriaNoble");
            bool suspCtl = IsSuspiciousNode(type, name);
            bool show = depth == 1 || nobleCtl || suspCtl || focus || (mf == 0 && inTree && visible && (full || hitG || hitL));
            if (show)
            {
                string line = $"ARTORIA_UISCENE_NODE depth={depth} kind=control type={F(type)} name={F(name)} inTree={(inTree ? 1 : 0)} vis={(visible ? 1 : 0)} visInTree={(visInTree ? 1 : 0)} z={z} full={(full ? 1 : 0)} mouse={mouse} focus={(focus ? 1 : 0)} ena={(isClickable ? (ena ? "1" : "0") : "-")} rect={(hasRect ? RectText(rect) : "na")} hitG={(hitG ? 1 : 0)} hitL={(hitL ? 1 : 0)} children={Kids(n)}";
                if (depth == 1)
                {
                    if (_rootLines.Count < 80)
                    {
                        _rootLines.Add(line);
                    }
                }
                else if (_emittedNodeLines < MaxNodeLines)
                {
                    _emittedNodeLines++;
                    _candLines.Add(line);
                }
            }
            if (inTree && visible && mf == 0)
            {
                string hl = $"ARTORIA_UISCENE_STOP depth={depth} type={F(type)} name={F(name)} full={(full ? 1 : 0)} mouse={mouse} focus={(focus ? 1 : 0)} rect={(hasRect ? RectText(rect) : "na")} hitG={(hitG ? 1 : 0)} hitL={(hitL ? 1 : 0)} children={Kids(n)}";
                if (hitG || hitL)
                {
                    if (_emittedHitLines < MaxHitLines)
                    {
                        _emittedHitLines++;
                        _hitLines.Add(hl);
                    }
                }
                else if (full && _emittedFullStopLines < MaxFullStopLines)
                {
                    _emittedFullStopLines++;
                    _fullStopLines.Add(hl);
                }
            }
            if (focus)
            {
                _focusCount++;
                if (_firstFocus == "-")
                {
                    _firstFocus = $"{F(type)}:{F(name)}(d{depth})";
                }
                if (_emittedFocusLines < MaxFocusLines)
                {
                    _emittedFocusLines++;
                    _focusLines.Add($"ARTORIA_UISCENE_FOCUS depth={depth} type={F(type)} name={F(name)} inTree={(inTree ? 1 : 0)} vis={(visible ? 1 : 0)} mouse={mouse} rect={(hasRect ? RectText(rect) : "na")} hitG={(hitG ? 1 : 0)} hitL={(hitL ? 1 : 0)}");
                }
            }
            if (suspCtl || nobleCtl)
            {
                AddSuspicious($"kind=item depth={depth} type={F(type)} name={F(name)} inTree={(inTree ? 1 : 0)} vis={(visible ? 1 : 0)} full={(full ? 1 : 0)} mouse={mouse} z={z} rect={(hasRect ? RectText(rect) : "na")} tag={(nobleCtl ? "noble-theater" : "-")}");
            }
        }

        private string DescribeNode(string tag, Node? n)
        {
            if (n == null)
            {
                return $" {tag}=null";
            }
            string type = TypeOf(n);
            bool valid = false;
            bool inTree = false;
            bool visible = false;
            bool focus = false;
            string mouse = "na";
            Rect2 rect = default(Rect2);
            bool hasRect = false;
            try
            {
                valid = GodotObject.IsInstanceValid(n);
            }
            catch
            {
            }
            Control? ctl = n as Control;
            if (valid)
            {
                try
                {
                    inTree = n.IsInsideTree();
                }
                catch
                {
                }
                CanvasItem? ci = n as CanvasItem;
                if (ci != null)
                {
                    try
                    {
                        visible = ci.Visible;
                    }
                    catch
                    {
                    }
                }
                if (ctl != null)
                {
                    mouse = MouseName(ctl, out long mf);
                    try
                    {
                        focus = ctl.HasFocus();
                    }
                    catch
                    {
                    }
                    try
                    {
                        rect = ctl.GetGlobalRect();
                        hasRect = true;
                    }
                    catch
                    {
                    }
                }
            }
            bool full = ctl != null && hasRect && IsFull(rect);
            bool hitG = false;
            bool hitL = false;
            if (ctl != null && hasRect && _hasMouse)
            {
                try
                {
                    hitG = rect.HasPoint(_globalMouse);
                    hitL = _localMouse.X >= 0 && _localMouse.Y >= 0 && _localMouse.X <= rect.Size.X && _localMouse.Y <= rect.Size.Y;
                }
                catch
                {
                }
            }
            return $" {tag}=1 {tag}Type={F(type)} {tag}Valid={(valid ? 1 : 0)} {tag}InTree={(inTree ? 1 : 0)} {tag}Vis={(visible ? 1 : 0)} {tag}Mouse={mouse} {tag}Focus={(focus ? 1 : 0)} {tag}Rect={(hasRect ? RectText(rect) : "na")} {tag}Full={(full ? 1 : 0)} {tag}HitG={(hitG ? 1 : 0)} {tag}HitL={(hitL ? 1 : 0)} {tag}Name=[{F(NameOf(n))}]";
        }

        private string ProbeClickable(string tag, Control? c)
        {
            if (c == null)
            {
                return $" {tag}=null";
            }
            string type = TypeOf(c);
            string name = NameOf(c);
            bool valid = false;
            bool inTree = false;
            bool visible = false;
            bool visInTree = false;
            bool focus = false;
            bool isClickable = false;
            bool ena = true;
            string mouse = MouseName(c, out long mf);
            try
            {
                valid = GodotObject.IsInstanceValid(c);
            }
            catch
            {
            }
            if (valid)
            {
                try
                {
                    inTree = c.IsInsideTree();
                }
                catch
                {
                }
                try
                {
                    visible = c.Visible;
                }
                catch
                {
                }
                try
                {
                    visInTree = c.IsVisibleInTree();
                }
                catch
                {
                }
                try
                {
                    focus = c.HasFocus();
                }
                catch
                {
                }
                NClickableControl? ck = c as NClickableControl;
                if (ck != null)
                {
                    isClickable = true;
                    try
                    {
                        ena = ck.IsEnabled;
                    }
                    catch
                    {
                        ena = false;
                    }
                }
            }
            Rect2 rect = default(Rect2);
            bool hasRect = false;
            try
            {
                rect = c.GetGlobalRect();
                hasRect = true;
            }
            catch
            {
                hasRect = false;
            }
            bool full = hasRect && IsFull(rect);
            bool hitG = false;
            bool hitL = false;
            if (hasRect && _hasMouse)
            {
                try
                {
                    hitG = rect.HasPoint(_globalMouse);
                    hitL = _localMouse.X >= 0 && _localMouse.Y >= 0 && _localMouse.X <= rect.Size.X && _localMouse.Y <= rect.Size.Y;
                }
                catch
                {
                }
            }
            return $" {tag}=1 {tag}Type={F(type)} {tag}Valid={(valid ? 1 : 0)} {tag}InTree={(inTree ? 1 : 0)} {tag}Vis={(visible ? 1 : 0)} {tag}VisInTree={(visInTree ? 1 : 0)} {tag}Enabled={(isClickable ? (ena ? "1" : "0") : "-")} {tag}Mouse={mouse} {tag}Focus={(focus ? 1 : 0)} {tag}Rect={(hasRect ? RectText(rect) : "na")} {tag}Full={(full ? 1 : 0)} {tag}HitG={(hitG ? 1 : 0)} {tag}HitL={(hitL ? 1 : 0)} {tag}Name=[{F(name)}]";
        }

        private void ProbeShop()
        {
            NMerchantRoom? shop = null;
            try
            {
                shop = NMerchantRoom.Instance;
            }
            catch
            {
                shop = null;
            }
            if (shop == null)
            {
                _shopSummary = "shopPresent=0";
                _shopLines.Add("ARTORIA_UISCENE_SHOP present=0");
                return;
            }
            StringBuilder sb = new StringBuilder();
            sb.Append("ARTORIA_UISCENE_SHOP present=1");
            sb.Append($" roomIsShop={(RoomName() == "MerchantRoom" ? 1 : 0)}");
            sb.Append(DescribeNode("shop", shop));
            NProceedButton? proceed = null;
            try
            {
                proceed = shop.ProceedButton;
            }
            catch
            {
                proceed = null;
            }
            sb.Append(ProbeClickable("proceed", proceed));
            NMerchantButton? merchet = null;
            try
            {
                merchet = shop.MerchantButton;
            }
            catch
            {
                merchet = null;
            }
            sb.Append(ProbeClickable("merchant", merchet));
            NMerchantInventory? inv = null;
            try
            {
                inv = shop.Inventory;
            }
            catch
            {
                inv = null;
            }
            int slots = -1;
            int slotVis = -1;
            int slotClick = -1;
            int entries = -1;
            bool invOpen = false;
            if (inv != null)
            {
                sb.Append(DescribeNode("inv", inv));
                try
                {
                    invOpen = inv.IsOpen;
                }
                catch
                {
                }
                sb.Append($" invOpen={(invOpen ? 1 : 0)}");
                try
                {
                    slots = 0;
                    slotVis = 0;
                    slotClick = 0;
                    foreach (var slot in inv.GetAllSlots())
                    {
                        slots++;
                        try
                        {
                            if (GodotObject.IsInstanceValid(slot) && slot.Visible && slot.IsInsideTree())
                            {
                                slotVis++;
                            }
                        }
                        catch
                        {
                        }
                        try
                        {
                            if (GodotObject.IsInstanceValid(slot) && slot.IsInsideTree() && slot.Visible && (long)slot.MouseFilter == 0)
                            {
                                slotClick++;
                            }
                        }
                        catch
                        {
                        }
                    }
                }
                catch
                {
                }
                try
                {
                    entries = inv.Inventory == null ? -1 : inv.Inventory.AllEntries.Count;
                }
                catch
                {
                    entries = -2;
                }
                sb.Append($" invSlots={slots} invSlotsVisible={slotVis} invSlotsEnabled={slotClick} invEntries={entries}");
                try
                {
                    sb.Append($" invHand={(inv.MerchantHand != null ? 1 : 0)}");
                }
                catch
                {
                }
            }
            else
            {
                sb.Append(" inv=null");
            }
            int pCount = -1;
            int pInTree = -1;
            int pVisible = -1;
            try
            {
                pCount = 0;
                pInTree = 0;
                pVisible = 0;
                foreach (var mc in shop.PlayerVisuals)
                {
                    pCount++;
                    try
                    {
                        if (GodotObject.IsInstanceValid(mc) && mc.IsInsideTree())
                        {
                            pInTree++;
                        }
                        if (GodotObject.IsInstanceValid(mc) && mc.Visible)
                        {
                            pVisible++;
                        }
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
            sb.Append($" shopPlayers={pCount} shopPlayersInTree={pInTree} shopPlayersVisible={pVisible}");
            Control? defFocus = null;
            try
            {
                defFocus = shop.DefaultFocusedControl;
            }
            catch
            {
                defFocus = null;
            }
            if (defFocus != null)
            {
                string dt = TypeOf(defFocus);
                bool dIn = false;
                try
                {
                    dIn = defFocus.IsInsideTree();
                }
                catch
                {
                }
                sb.Append($" shopDefFocus={F(dt)} shopDefFocusInTree={(dIn ? 1 : 0)}");
            }
            _shopLines.Add(sb.ToString());

            string pMouse = "na";
            bool pEna = false;
            bool pIn = false;
            bool pVis = false;
            bool pOk = false;
            if (proceed != null)
            {
                pMouse = MouseName(proceed, out long pmv);
                try
                {
                    pEna = proceed.IsEnabled;
                }
                catch
                {
                }
                try
                {
                    pIn = GodotObject.IsInstanceValid(proceed) && proceed.IsInsideTree();
                }
                catch
                {
                }
                try
                {
                    pVis = GodotObject.IsInstanceValid(proceed) && proceed.Visible;
                }
                catch
                {
                }
                try
                {
                    pOk = pIn && pVis && pEna && pMouse != "Ignor";
                }
                catch
                {
                }
            }
            string mMouse = "na";
            bool mEna = false;
            bool mIn = false;
            bool mVis = false;
            if (merchet != null)
            {
                mMouse = MouseName(merchet, out long mmv);
                try
                {
                    mEna = merchet.IsEnabled;
                }
                catch
                {
                }
                try
                {
                    mIn = GodotObject.IsInstanceValid(merchet) && merchet.IsInsideTree();
                }
                catch
                {
                }
                try
                {
                    mVis = GodotObject.IsInstanceValid(merchet) && merchet.Visible;
                }
                catch
                {
                }
            }
            bool sIn = false;
            bool sVis = false;
            try
            {
                sIn = shop.IsInsideTree();
                sVis = shop.Visible;
            }
            catch
            {
            }
            _shopSummary = $"shopPresent=1 shopRoom={(RoomName() == "MerchantRoom" ? 1 : 0)} shopInTree={(sIn ? 1 : 0)} shopVis={(sVis ? 1 : 0)} shopProceed={(proceed != null ? 1 : 0)} proceedEnabled={(pEna ? 1 : 0)} proceedInTree={(pIn ? 1 : 0)} proceedVis={(pVis ? 1 : 0)} proceedMouse={pMouse} proceedOk={(pOk ? 1 : 0)} shopMerchant={(merchet != null ? 1 : 0)} merchetEnabled={(mEna ? 1 : 0)} merchetInTree={(mIn ? 1 : 0)} merchetVis={(mVis ? 1 : 0)} merchetMouse={mMouse} shopInvOpen={(invOpen ? 1 : 0)} shopSlots={slots} shopSlotsVisible={slotVis} shopSlotsEnabled={slotClick} shopPlayers={pCount} shopPlayersInTree={pInTree} shopPlayersVisible={pVisible}";
        }

        private void ProbeModalOverlay()
        {
            NModalContainer? mc = null;
            try
            {
                mc = NModalContainer.Instance;
            }
            catch
            {
                mc = null;
            }
            if (mc == null)
            {
                _modalLines.Add("ARTORIA_UISCENE_MODAL present=0");
            }
            else
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("ARTORIA_UISCENE_MODAL present=1");
                sb.Append(DescribeNode("modalContainer", mc));
                try
                {
                    var open = mc.OpenModal;
                    if (open == null)
                    {
                        sb.Append(" openModal=none");
                    }
                    else
                    {
                        string ot = "";
                        try
                        {
                            ot = open.GetType().Name;
                        }
                        catch
                        {
                        }
                        sb.Append($" openModal={F(ot)}");
                        Node? on = open as Node;
                        if (on != null)
                        {
                            sb.Append(DescribeNode("openModalNode", on));
                        }
                        else
                        {
                            GodotObject? go = open as GodotObject;
                            bool openValid = go != null && GodotObject.IsInstanceValid(go);
                            sb.Append($" openModalValid={(openValid ? 1 : 0)} openModalIsNode=0");
                        }
                    }
                }
                catch (Exception ex)
                {
                    sb.Append(" openModalErr=" + ex.GetType().Name);
                }
                _modalLines.Add(sb.ToString());
            }

            NOverlayStack? ov = null;
            try
            {
                ov = NOverlayStack.Instance;
            }
            catch
            {
                ov = null;
            }
            if (ov == null)
            {
                _modalLines.Add("ARTORIA_UISCENE_OVERLAY present=0");
                return;
            }
            StringBuilder osb = new StringBuilder();
            osb.Append("ARTORIA_UISCENE_OVERLAY present=1");
            try
            {
                osb.Append($" overlays={ov.ScreenCount}");
            }
            catch
            {
            }
            osb.Append(DescribeNode("overlayStack", ov));
            try
            {
                var top = ov.Peek();
                if (top == null)
                {
                    osb.Append(" overlayTop=none");
                }
                else
                {
                    string tt = "";
                    try
                    {
                        tt = top.GetType().Name;
                    }
                    catch
                    {
                    }
                    osb.Append($" overlayTop={F(tt)}");
                    Node? tn = top as Node;
                    if (tn != null)
                    {
                        osb.Append(DescribeNode("overlayTopNode", tn));
                    }
                    else
                    {
                        GodotObject? tg = top as GodotObject;
                        osb.Append($" overlayTopValid={(tg != null && GodotObject.IsInstanceValid(tg) ? 1 : 0)}");
                    }
                }
            }
            catch (Exception ex)
            {
                osb.Append(" overlayTopErr=" + ex.GetType().Name);
            }
            _modalLines.Add(osb.ToString());
        }
    }
}
