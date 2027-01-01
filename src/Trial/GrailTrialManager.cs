using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Artoria.Character;
using BaseLib.Patches.Saves;
using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;

namespace Artoria.Trial;

/// <summary>
/// 圣杯试炼（Grail Trial）核心管理器。
///
/// 入口：阿尔托莉雅在篝火界面新增的独立选项「圣杯试炼」（GrailTrialRestSiteOption，不替换休息/锻造）。
/// 挑战：最多六轮真实战斗，每轮使用当前幕的原版遭遇（集中配置见 GrailTrialConfig）。
///   第一轮开始 → 每轮胜利后由 <see cref="OnRoundWonAsync"/> 接管原版战斗奖励流程（第二阶段）：
///   - 每轮胜利后立即生成本轮基础+额外奖励并逐项发放；选牌/选遗物/强化/删牌/二选一全部处理完后，
///     才显示「继续挑战 / 结束试炼，保留奖励」决策弹窗（附本轮实际已获奖励与本轮胜利台词）；
///   - 继续挑战：进入下一轮（先有开始挑衅提示）；结束试炼：保留已得全部奖励、标记本幕成功、重置连败、返回地图；
///   - 第六轮胜利：发完本轮奖励与最终遗物三选一后自动结算成功（附全通彩蛋台词提示），不再要求选择是否领取。
/// 奖励记录（GrailTrialRewards.cs）：每轮每个奖励项一条独立记录（稳定 ID / 轮次 / 类型 / 具体对象或数量 /
///   状态 pending→granting→granted、回滚 granted→revoking→revoked/consumed / 定位信息），存 run 级扩展存档。
/// 失败：由 Hook.ShouldDie + ArtoriaCharacter.AfterPreventingDeath 接管（仅在包括阿瓦隆复活在内的
///   所有正常死亡预防都无法阻止死亡时）：真正失败 +1 连续失败计数、选定失败台词、六轮进度清零并置
///   failphase=processing 落盘 → 后台逐项撤回奖励（金币/卡牌/药水/遗物/强化/删牌恢复；回血不单独撤）→
///   按失败轮次扣最大生命（3/5/7/10/13/16，最低 1）→ 当前生命回满至新最大生命值 → 保存最终失败状态 →
///   返回地图显示失败惩罚说明与台词。不触发普通游戏结束；失败不增加 ClaimedActs。
/// 可用性：用 RunState.Act 的真实 Act 标识（ActModel.Id.Entry）记录「本幕已领取」；
///   每幕最多成功领取一次；失败不算领取，后续篝火可重新挑战；同一处篝火失败后不可再次开启。
/// 存档：状态字符串通过 BaseLib ExtendedSaveHandlers&lt;IRunState, SerializableRun&gt; 写入 run 级扩展存档
///   （save_dict_String 内的 grail_trial_state_v1 键），读档时由 BaseLib 的 Load 回调恢复。
///   读档恢复：NGame.LoadRun 完成后（GrailTrialLoadPatches）自动续做未完成的发奖/决策/回滚/失败提示。
/// </summary>
public static partial class GrailTrialManager
{
    private const string SaveId = "grail_trial_state_v1";
    private const string TableRest = "rest_site_ui";
    private const string TableGame = "gameplay_ui";
    private const string KeyDynamicDecision = "GRAIL_TRIAL_DYNAMIC_DECISION";
    private const string KeyDynamicNotice = "GRAIL_TRIAL_DYNAMIC_NOTICE";
    private const string KeyDynamicExtra = "GRAIL_TRIAL_DYNAMIC_EXTRA";

    private static bool _initialized;
    private static bool _registerAttempted;

    private static GrailTrialState _state = new();
    private static IRunState? _bound;

    /// <summary>测试模式：由调试命令打开后，奖励流程里的卡牌选择走 ICardSelector 测试选择器，由 `artoria trial pick` 驱动。</summary>
    public static bool UseTestSelectors;

    /// <summary>
    /// 统一 UI 等待结果分类。
    ///  · Completed：原版 UI 正常完成（按钮/选择/跳过）。
    ///  · Unavailable：正常游戏模式下 UI 创建失败、挂载被拒绝或重试后仍无法显示 → 调用方必须走业务回退。
    ///  · Interrupted：UI 生命周期被外部终止（节点销毁/场景切换/读档/run 变更）→ 旧流程必须中止，由新场景恢复接管。
    /// </summary>
    public enum UiWaitOutcome
    {
        Completed,
        Unavailable,
        Interrupted,
    }

    /// <summary>弹窗类 UI 的等待结果：Outcome 为 Completed 时 Value 有意义（decision: true=结束并保留；extra: true=回血）。</summary>
    public readonly struct TrialChoiceResult
    {
        public UiWaitOutcome Outcome { get; }
        public bool Value { get; }

        public TrialChoiceResult(UiWaitOutcome outcome, bool value)
        {
            Outcome = outcome;
            Value = value;
        }
    }

    /// <summary>选牌/选遗物结果：Outcome 为 Completed 且 Card/Relic 为 null 表示玩家跳过/空选择。</summary>
    public readonly struct CardPickResult
    {
        public UiWaitOutcome Outcome { get; }
        public CardModel? Card { get; }

        public CardPickResult(UiWaitOutcome outcome, CardModel? card)
        {
            Outcome = outcome;
            Card = card;
        }
    }

    public readonly struct RelicPickResult
    {
        public UiWaitOutcome Outcome { get; }
        public RelicModel? Relic { get; }

        public RelicPickResult(UiWaitOutcome outcome, RelicModel? relic)
        {
            Outcome = outcome;
            Relic = relic;
        }
    }

    private sealed class PendingBool
    {
        public string Kind = "";
        public int Generation;
        public NGenericPopup? Popup;
        public readonly TaskCompletionSource<TrialChoiceResult> Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Complete(UiWaitOutcome outcome, bool value) => Tcs.TrySetResult(new TrialChoiceResult(outcome, value));
    }

    /// <summary>
    /// 正在等待的确认/选择弹窗。_activePopup 始终指向当前挂起的 NGenericPopup；
    /// 三个字段互斥（同一时刻只有一个 UI 等待）。
    /// </summary>
    private static PendingBool? _pendingDecision;
    private static PendingBool? _pendingNotice;
    private static PendingBool? _pendingExtra;
    private static NGenericPopup? _activePopup;
    private static PendingCardPick? _pendingCardPick;
    private static PendingRelicPick? _pendingRelicPick;
    private static NChooseARelicSelection? _pendingRelicScreen;

    private static bool _deathSettled;

    /// <summary>
    /// 流程代际：每次 run 绑定切换（读档/新 run）或 recover 重置时递增。
    /// 旧代的奖励/失败/回退异步链在 await 醒来后据此立刻退出，不触碰新代的状态、不重复发奖。
    /// </summary>
    private static int _flowGeneration;

    /// <summary>测试专用故障注入（只由 DebugOnly 命令 `artoria trial uifault` 或测试环境变量设置；正常游玩恒为空）。</summary>
    private static string _debugUiFault = "";

    public static string DebugUiFault => _debugUiFault;

    public static void DebugSetUiFault(string fault)
    {
        string f = (fault ?? "").Trim().ToLowerInvariant();
        if (f == "noble-render")
        {
            // 诊断注入：下一次 NobleTheater.Render 抛异常，验证「异常 → 立即释放 → 计数一致 → 后续进商店不黑屏」。
            Artoria.Anim.NobleTheater.DebugFaultRender = true;
            _debugUiFault = f;
            Trace("DEBUG-UI-FAULT " + f);
            return;
        }
        Artoria.Anim.NobleTheater.DebugFaultRender = false;
        if (f != "popup-create" && f != "popup-add-reject" && f != "relic-create" && f != "card-create")
        {
            f = "";
        }
        _debugUiFault = f;
        Trace("DEBUG-UI-FAULT " + (f.Length == 0 ? "none" : f));
    }

    /// <summary>测试用途：立即按原版方式销毁当前挂起的弹窗（模拟外部清理/节点被销毁）。</summary>
    public static bool DebugKillActivePopup(bool viaModalClear)
    {
        NGenericPopup? popup = _activePopup;
        if (popup == null || !GodotObject.IsInstanceValid(popup))
        {
            return false;
        }
        if (viaModalClear)
        {
            try
            {
                NModalContainer.Instance?.Clear();
                Trace("DEBUG-UI-POPUP cleared via NModalContainer.Clear");
                return true;
            }
            catch (Exception ex)
            {
                Trace("DEBUG-UI-POPUP clear-error " + ex.GetType().Name + ": " + ex.Message);
                return false;
            }
        }
        try
        {
            // 故意绕过 NModalContainer：模拟外部直接 QueueFree 节点（用于验证失效 OpenModal 的清理与重建）。
            popup.QueueFree();
            Trace("DEBUG-UI-POPUP queued-free directly");
            return true;
        }
        catch (Exception ex)
        {
            Trace("DEBUG-UI-POPUP kill-error " + ex.GetType().Name + ": " + ex.Message);
            return false;
        }
    }

    /// <summary>测试用途：立即按原版 Overlay 生命周期移除当前挂起的选牌/选遗物屏幕（模拟节点被销毁）。</summary>
    public static bool DebugKillActiveOverlay()
    {
        NChooseARelicSelection? relic = _pendingRelicPick?.Screen;
        if (relic != null && GodotObject.IsInstanceValid(relic))
        {
            CloseOverlayScreen(relic);
            Trace("DEBUG-UI-RELIC-OVERLAY removed");
            return true;
        }
        NChooseACardSelectionScreen? card = _pendingCardPick?.Screen;
        if (card != null && GodotObject.IsInstanceValid(card))
        {
            CloseOverlayScreen(card);
            Trace("DEBUG-UI-CARD-OVERLAY removed");
            return true;
        }
        return false;
    }

    public sealed class GrailTrialState
    {
        public bool Active;
        public int Round;                // 当前轮次 1..6
        public int CompletedRounds;      // 本轮挑战已胜利完成的轮次 0..6
        public string CurrentAct = "";   // 挑战进行时绑定的 Act 标识（Act.Id.Entry）
        public string ClaimedActs = "";  // 已成功领取过奖励的 Act 标识（逗号分隔）
        public string FailedAt = "";     // 最近一次失败所在篝火："<ActEntry>@<col>,<row>"
        public bool Claiming;            // 领奖流程进行中（可中断恢复；已发放轮次记录在 ClaimGrantedThrough）
        public int ClaimTarget;          // 本次领奖目标轮次（放弃时=已完成轮次；第六轮=6）
        public int ClaimGrantedThrough;  // 已发放到第几轮（按轮次顺序，0 表示尚未发放）
        /// <summary>每轮额外奖励的选择记录，如 "1:heal,2:upgrade"（为第二阶段回滚/续发预留；本阶段只记录第 1、2 轮的二选一）。</summary>
        public string ExtraChoices = "";
        // ---------------- 第二阶段（即时奖励 / 独立奖励记录 / 失败处理 / 连续失败 / 台词） ----------------
        public int ChallengeSeq;              // 本次挑战序号（新挑战递增；奖励稳定 ID 的前缀）
        public int ConsecutiveFailures;       // Run 级连续失败计数（真正触发试炼失败 +1；成功结束/全通重置；读档保留）
        public string FailPhase = "";         // "" | "processing"（回滚/扣血中）| "notice"（待显示失败提示）| "done"
        public int FailRound;                 // 失败轮次（用于扣血表与失败台词选择）
        public string FailLine = "";          // 失败台词原文（含 {user} 占位符；显示时替换）
        public string RewardsJson = "";       // Base64Url(JSON List<TrialRewardRecord>)
        public string LinesJson = "";         // Base64Url(JSON LineState 台词轮换队列)
        public string LastVictoryLine = "";   // 最近一次胜利决策弹窗选用的台词原文
        public string LastStartLine = "";     // 最近一次开始/轮次挑衅选用的台词原文
        public string LastEndLine = "";       // 最近一次主动结束试炼选用的台词原文
        public string LastFinalLine = "";     // 最近一次六轮全通选用的彩蛋台词原文
        public string LastFailureText = "";   // 最近一次失败提示完整文本（调试/测试核对）

        public string Serialize()
        {
            return string.Join(";",
                "v=2",
                "active=" + (Active ? "1" : "0"),
                "round=" + Round,
                "completed=" + CompletedRounds,
                "act=" + Sanitize(CurrentAct),
                "claimed=" + Sanitize(ClaimedActs),
                "failed=" + Sanitize(FailedAt),
                "claiming=" + (Claiming ? "1" : "0"),
                "target=" + ClaimTarget,
                "granted=" + ClaimGrantedThrough,
                "extras=" + Sanitize(ExtraChoices),
                "challenge=" + ChallengeSeq,
                "streak=" + ConsecutiveFailures,
                "failphase=" + Sanitize(FailPhase),
                "failround=" + FailRound,
                "failline=" + U64Encode(FailLine),
                "rewards=" + RewardsJson,
                "lines=" + LinesJson,
                "lastvictory=" + U64Encode(LastVictoryLine),
                "laststart=" + U64Encode(LastStartLine),
                "lastend=" + U64Encode(LastEndLine),
                "lastfinal=" + U64Encode(LastFinalLine),
                "lastfailtext=" + U64Encode(LastFailureText));
        }

        public static GrailTrialState Deserialize(string? text)
        {
            GrailTrialState s = new();
            if (string.IsNullOrEmpty(text))
            {
                return s;
            }
            Dictionary<string, string> map = new();
            foreach (string part in text.Split(';'))
            {
                int eq = part.IndexOf('=');
                if (eq > 0)
                {
                    map[part.Substring(0, eq)] = part.Substring(eq + 1);
                }
            }
            s.Active = map.TryGetValue("active", out string? a) && a == "1";
            s.Round = ParseInt(map, "round");
            s.CompletedRounds = ParseInt(map, "completed");
            s.CurrentAct = map.TryGetValue("act", out string? act) ? act : "";
            s.ClaimedActs = map.TryGetValue("claimed", out string? claimed) ? claimed : "";
            s.FailedAt = map.TryGetValue("failed", out string? failed) ? failed : "";
            s.Claiming = map.TryGetValue("claiming", out string? c) && c == "1";
            s.ClaimTarget = ParseInt(map, "target");
            s.ClaimGrantedThrough = ParseInt(map, "granted");
            s.ExtraChoices = map.TryGetValue("extras", out string? extras) ? extras : "";
            s.ChallengeSeq = ParseInt(map, "challenge");
            s.ConsecutiveFailures = ParseInt(map, "streak");
            s.FailPhase = map.TryGetValue("failphase", out string? fp) ? fp : "";
            s.FailRound = ParseInt(map, "failround");
            s.FailLine = map.TryGetValue("failline", out string? fl) ? U64Decode(fl) : "";
            s.RewardsJson = map.TryGetValue("rewards", out string? rw) ? rw : "";
            s.LinesJson = map.TryGetValue("lines", out string? ln) ? ln : "";
            s.LastVictoryLine = map.TryGetValue("lastvictory", out string? lv) ? U64Decode(lv) : "";
            s.LastStartLine = map.TryGetValue("laststart", out string? ls) ? U64Decode(ls) : "";
            s.LastEndLine = map.TryGetValue("lastend", out string? le) ? U64Decode(le) : "";
            s.LastFinalLine = map.TryGetValue("lastfinal", out string? lf) ? U64Decode(lf) : "";
            s.LastFailureText = map.TryGetValue("lastfailtext", out string? ft) ? U64Decode(ft) : "";
            int version = ParseInt(map, "v");
            if (version < 2)
            {
                // 旧（第一阶段）存档兼容：第一阶段「领奖中途」的旧流程状态不能直接沿用（没有独立奖励记录）。
                // 清掉旧的 Claim 进度字段；ExtraChoices / ClaimedActs / FailedAt 作为历史信息保留。
                s.Claiming = false;
                s.ClaimTarget = 0;
                s.ClaimGrantedThrough = 0;
                s.FailPhase = "";
                s.FailRound = 0;
            }
            return s;
        }

        private static int ParseInt(Dictionary<string, string> map, string key)
        {
            return map.TryGetValue(key, out string? v) && int.TryParse(v, out int n) ? n : 0;
        }

        private static string Sanitize(string v)
            => string.IsNullOrEmpty(v) ? "" : v.Replace(";", "").Replace("=", "").Replace("\n", "").Replace("\r", "");

        public GrailTrialState Clone() => Deserialize(Serialize());
    }

    private sealed class PendingCardPick
    {
        public List<CardModel> Options = new();
        public TaskCompletionSource<CardPickResult> Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Generation;
        public bool CancelledByLifecycle;
        public UiWaitOutcome LastOutcome = UiWaitOutcome.Completed;
        /// <summary>真实原版选牌屏（正常游戏路径）；null 表示测试选择器（ICardSelector）或 TestMode 无屏等待。</summary>
        public NChooseACardSelectionScreen? Screen;
    }

    private sealed class PendingRelicPick
    {
        public List<RelicModel> Candidates = new();
        public TaskCompletionSource<RelicPickResult> Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Generation;
        public bool CancelledByLifecycle;
        public NChooseARelicSelection? Screen;
    }

    private sealed class TrialCardSelector : ICardSelector
    {
        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            PendingCardPick pending = new() { Options = options.ToList(), Generation = _flowGeneration };
            _pendingCardPick = pending;
            Trace($"CARD-SELECT pending count={pending.Options.Count} min={minSelect} max={maxSelect}");
            return WaitSelectorPickAsync(pending);
        }

        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> alternatives)
            => default;
    }

    /// <summary>测试选择器（ICardSelector）路径：等待 `artoria trial pick &lt;idx&gt;` 或生命周期解除；取消/不可用返回空集合并留下标记供上层判断。</summary>
    private static async Task<IEnumerable<CardModel>> WaitSelectorPickAsync(PendingCardPick pending)
    {
        CardPickResult r = await pending.Tcs.Task;
        pending.LastOutcome = r.Outcome;
        pending.CancelledByLifecycle = r.Outcome == UiWaitOutcome.Interrupted;
        if (r.Outcome == UiWaitOutcome.Completed)
        {
            Trace("CARD-SELECT completed=" + (r.Card?.Id.Entry ?? "none"));
            if (ReferenceEquals(_pendingCardPick, pending))
            {
                _pendingCardPick = null;
            }
            return r.Card != null ? new[] { r.Card } : Array.Empty<CardModel>();
        }
        Trace("CARD-SELECT cancelled outcome=" + r.Outcome);
        return Array.Empty<CardModel>();
    }

    // ---------------- 初始化 / 存档 ----------------

    public static void Initialize()
    {
        if (_initialized)
        {
            return;
        }
        _initialized = true;
        EnsureLoc();
        try
        {
            if (!_registerAttempted)
            {
                _registerAttempted = true;
                ExtendedSaveHandlers<IRunState, SerializableRun>.RegisterSave<string>(
                    SaveId,
                    GetSave,
                    SetSave,
                    (string value, PacketWriter writer) => writer.WriteString(value ?? ""),
                    (PacketReader reader) => reader.ReadString());
                Trace("SAVE-REGISTERED id=" + SaveId);
            }
        }
        catch (Exception ex)
        {
            Trace("SAVE-REGISTER-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    public static void Trace(string msg)
    {
        try
        {
            ModEntry.Logger.Info("[GrailTrial] " + msg, 1);
        }
        catch
        {
        }
    }

    private static void EnsureBound(IRunState run)
    {
        if (!ReferenceEquals(_bound, run))
        {
            // 读档 / 新 run：递增代际并解除所有旧挂起 UI 任务（不完成旧 TCS 会让旧异步链永远挂起）。
            _flowGeneration++;
            InterruptPendingUi("run-changed");
            _bound = run;
            _state = new GrailTrialState();
            ClearRewardRuntimeCaches();
            _rewardFlowRunning = false;
            _failureDriveRunning = false;
            _deathSettled = false;
        }
    }

    private static string GetSave(IRunState run)
    {
        Initialize();
        EnsureBound(run);
        try
        {
            // 每次存档（包括游戏自动存档）都刷新奖励记录的定位信息，保证记录与玩家牌组/遗物/药水槽位同版本落盘。
            RefreshRewardLocators(FindLocalPlayer(run));
        }
        catch (Exception ex)
        {
            Trace("GETSAVE-REFRESH-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        return _state.Serialize();
    }

    private static void SetSave(IRunState run, string? value)
    {
        Initialize();
        _bound = run;
        _state = GrailTrialState.Deserialize(value);
        ClearRewardRuntimeCaches();
        Trace("SAVE-LOADED state=" + _state.Serialize());
    }

    /// <summary>读档后（BaseLib Load 已执行）由 Harmony postfix 调用：若本次读档没有恢复出本模组字段，则重置为该 RunState 的默认状态。</summary>
    public static void OnRunStateLoaded(IRunState run)
    {
        Initialize();
        if (!ReferenceEquals(_bound, run))
        {
            EnsureBound(run);
            Trace("SAVE-DEFAULT state=" + _state.Serialize());
        }
    }

    /// <summary>测试用：roundtrip 验证后把状态重新绑定回当前真实的 RunState（避免 FromSerializable 产生的新实例占住绑定）。</summary>
    public static void DebugRebind(IRunState run, string serializedState)
    {
        _bound = run;
        _state = GrailTrialState.Deserialize(serializedState);
        DebugResetRuntimeForRecover();
    }

    private static async Task SaveAsync()
    {
        try
        {
            try
            {
                RefreshRewardLocators(FindLocalPlayer(_bound));
            }
            catch (Exception ex)
            {
                Trace("SAVE-REFRESH-ERROR " + ex.GetType().Name + ": " + ex.Message);
            }
            await SaveManager.Instance.SaveRun(null, saveProgress: false);
        }
        catch (Exception ex)
        {
            Trace("SAVING-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    // ---------------- 文本注入（本地化） ----------------

    public static void EnsureLoc()
    {
        try
        {
            if (LocManager.Instance == null)
            {
                return;
            }
            LocTable? rest = LocManager.Instance.GetTable(TableRest);
            rest?.MergeWith(new Dictionary<string, string>
            {
                ["OPTION_GRAIL_TRIAL.name"] = "圣杯试炼",
                ["OPTION_GRAIL_TRIAL.description"] =
                    "六轮连续挑战。每轮胜利后立即获得本轮奖励；全部奖励处理完后可继续挑战，或结束试炼并保留已得奖励。失败将撤回本次试炼获得的奖励并扣除最大生命值。",
                ["OPTION_GRAIL_TRIAL.descriptionDisabled"] =
                    "本次篝火已无法进行圣杯试炼（本处已失败，或上一场失败仍在结算中）。",
            });
            LocTable? game = LocManager.Instance.GetTable(TableGame);
            game?.MergeWith(new Dictionary<string, string>
            {
                ["GRAIL_TRIAL_HEADER"] = "圣杯试炼",
                ["GRAIL_TRIAL_OK"] = "确认",
                ["GRAIL_TRIAL_START"] = "开始挑战",
                ["GRAIL_TRIAL_CONTINUE"] = "继续挑战",
                ["GRAIL_TRIAL_CLAIM"] = "结束试炼，保留奖励",
                ["GRAIL_TRIAL_HEAL"] = "恢复生命",
                ["GRAIL_TRIAL_UPGRADE"] = "强化卡牌",
                [KeyDynamicExtra] = "圣杯试炼",
                [KeyDynamicDecision] = "圣杯试炼",
                [KeyDynamicNotice] = "圣杯试炼",
            });
            LocTable? tips = LocManager.Instance.GetTable("static_hover_tips");
            tips?.MergeWith(new Dictionary<string, string>
            {
                ["GRAIL_TRIAL_REST.title"] = "圣杯试炼",
                ["GRAIL_TRIAL_REST.description"] = "篝火。阿尔托莉雅可在此接受圣杯试炼；休息与锻造仍可使用。",
            });
        }
        catch (Exception ex)
        {
            Trace("LOC-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private static LocString DynamicText(string key, string text)
    {
        EnsureLoc();
        try
        {
            LocManager.Instance?.GetTable(TableGame)?.MergeWith(new Dictionary<string, string> { [key] = text });
        }
        catch (Exception ex)
        {
            Trace("LOC-DYNAMIC-ERROR " + ex.Message);
        }
        return new LocString(TableGame, key);
    }

    // ---------------- 查询 / 标识 ----------------

    public static string ActKey(IRunState run) => run.Act.Id.Entry;

    public static string CoordKey(IRunState run)
    {
        string act = ActKey(run);
        var coord = run.CurrentMapCoord;
        return coord.HasValue ? $"{act}@{coord.Value.col},{coord.Value.row}" : $"{act}@?,?";
    }

    public static bool IsArtoria(Player? player) => player != null && player.Character is ArtoriaCharacter;

    private static bool HasClaimedAct(GrailTrialState s, string actKey)
    {
        if (string.IsNullOrEmpty(s.ClaimedActs) || string.IsNullOrEmpty(actKey))
        {
            return false;
        }
        return s.ClaimedActs.Split(',').Any(a => a == actKey);
    }

    private static string AddClaimedAct(string claimed, string actKey)
    {
        List<string> list = string.IsNullOrEmpty(claimed) ? new List<string>() : claimed.Split(',').ToList();
        if (!list.Contains(actKey))
        {
            list.Add(actKey);
        }
        return string.Join(",", list);
    }

    public static GrailTrialState Snapshot(IRunState run)
    {
        Initialize();
        EnsureBound(run);
        return _state.Clone();
    }

    public static bool IsActive(IRunState run)
    {
        Initialize();
        EnsureBound(run);
        return _state.Active && _state.CurrentAct == ActKey(run) && _state.Round >= 1 && _state.Round <= GrailTrialConfig.RoundCount;
    }

    public static bool IsClaimedThisAct(IRunState run)
    {
        Initialize();
        EnsureBound(run);
        return HasClaimedAct(_state, ActKey(run));
    }

    public static bool IsFailedAtThisRestSite(IRunState run)
    {
        Initialize();
        EnsureBound(run);
        return !string.IsNullOrEmpty(_state.FailedAt) && _state.FailedAt == CoordKey(run);
    }

    /// <summary>
    /// 仅当本地玩家是阿尔托莉雅、且当前幕尚未成功完成过试炼时，篝火外观（名称/图标/背景/试炼选项图标）
    /// 才改为圣杯试炼样式。只用于表现层，不改地图生成/节点类型；不会影响其他角色或其他模组。
    /// </summary>
    public static bool ShouldShowTrialRestSkin(IRunState run)
    {
        if (run == null)
        {
            return false;
        }
        Initialize();
        EnsureBound(run);
        if (HasClaimedAct(_state, ActKey(run)))
        {
            return false;
        }
        Player? me = LocalContext.GetMe(run.Players);
        return IsArtoria(me);
    }

    /// <summary>篝火选项是否出现（本幕已领取奖励 → 后续篝火不再出现该选项）。</summary>
    public static bool ShouldAddRestSiteOption(Player? player)
    {
        if (!IsArtoria(player))
        {
            return false;
        }
        IRunState run = player!.RunState;
        Initialize();
        EnsureBound(run);
        if (HasClaimedAct(_state, ActKey(run)))
        {
            return false;
        }
        return true;
    }

    /// <summary>篝火选项当前是否可用（同一处篝火失败过 → 禁用；读档回同一篝火同样保持禁用）。</summary>
    public static bool IsRestSiteOptionEnabled(Player? player)
    {
        if (!IsArtoria(player))
        {
            return false;
        }
        IRunState run = player!.RunState;
        Initialize();
        EnsureBound(run);
        if (HasClaimedAct(_state, ActKey(run)))
        {
            return false;
        }
        if (IsFailedAtThisRestSite(run))
        {
            return false;
        }
        if (_state.FailPhase == "processing" || _state.FailPhase == "notice")
        {
            // 失败结算（回滚/扣血/提示确认）尚未完成：任何篝火都不能绕过回滚直接开新挑战
            return false;
        }
        return true;
    }

    /// <summary>当前房间是否是一场进行中的圣杯试炼战斗（用于接管胜利奖励、失败保护）。</summary>
    public static bool IsTrialCombat(CombatRoom? room)
    {
        if (room?.CombatState == null)
        {
            return false;
        }
        IRunState run = room.CombatState.RunState;
        Initialize();
        EnsureBound(run);
        if (!_state.Active || _state.CurrentAct != ActKey(run))
        {
            return false;
        }
        int round = _state.Round;
        if (round < 1 || round > GrailTrialConfig.RoundCount)
        {
            return false;
        }
        try
        {
            string expected = GrailTrialConfig.GetEncounter(run.Act, round).Id.Entry;
            return room.Encounter.Id.Entry == expected;
        }
        catch
        {
            return false;
        }
    }

    // ---------------- 文案 ----------------

    public static string RewardsSummary(int throughRound)
    {
        List<string> lines = new();
        for (int r = 1; r <= throughRound && r <= GrailTrialConfig.RoundCount; r++)
        {
            List<string> got = RoundRewardSummaries(r);
            lines.Add($"  {r}. " + (got.Count > 0 ? string.Join("；", got) : "无已发放奖励"));
        }
        return string.Join("\n", lines);
    }

    public static string VictoryText(int round)
    {
        round = Math.Clamp(round, 1, GrailTrialConfig.RoundCount);
        List<string> got = RoundRewardSummaries(round);
        StringBuilder sb = new();
        sb.Append($"第 {round} / {GrailTrialConfig.RoundCount} 轮胜利！\n\n");
        if (got.Count > 0)
        {
            sb.Append("本轮已获得奖励：\n");
            foreach (string g in got)
            {
                sb.Append("  · " + g + "\n");
            }
        }
        else
        {
            sb.Append("本轮奖励：\n");
            sb.Append($"  基础：{GrailTrialConfig.BaseRewardDescription(round)}\n");
            sb.Append($"  额外：{GrailTrialConfig.ExtraRewardDescription(round)}\n");
        }
        if (round < GrailTrialConfig.RoundCount)
        {
            sb.Append("\n继续挑战：下一轮的敌人正等着你。\n结束试炼，保留奖励：已获得的全部奖励归你，本次挑战结束。");
        }
        return sb.ToString();
    }

    public static string FinalVictoryText()
        => "圣杯试炼完成！六轮全过！\n\n你已通过全部六轮考验，包括最终遗物三选一在内的全部奖励均已领取。";

    public static string FinalVictoryText(string rawLine, Player? player)
        => FinalVictoryText() + "\n\n「" + ResolveUser(rawLine, player) + "」";

    public static string FailureText(int round, int penalty)
        => $"圣杯试炼失败。本次试炼获得的奖励已撤回；最大生命值 -{penalty}。";

    public static string FailureText(int round, int penalty, int maxHpAfter)
        => $"圣杯试炼失败。本次试炼获得的奖励已撤回；最大生命值 -{penalty}（当前上限 {maxHpAfter}），当前生命已恢复至 {maxHpAfter}/{maxHpAfter}。";

    public static string EndTrialText(string rawLine, Player? player)
        => "试炼结束。你选择结束挑战，已经获得的全部奖励均已保留。\n\n「" + ResolveUser(rawLine, player) + "」";

    public static string RoundStartText(int next, string rawLine, Player? player)
        => $"圣杯试炼 · 第 {next} / {GrailTrialConfig.RoundCount} 轮即将开始。\n\n「" + ResolveUser(rawLine, player) + "」";

    /// <summary>胜利决策弹窗的完整文本：本轮已获奖励 + 继续/结束说明 + 本轮胜利台词。</summary>
    public static string VictoryDialogText(int round)
        => VictoryText(round) + "\n\n「" + ResolveUser(_state.LastVictoryLine, FindLocalPlayer(_bound)) + "」";

    // ---------------- 弹窗 / 测试驱动 ----------------

    /// <summary>
    /// 释放一个原版 NGenericPopup：严格遵循原版关闭顺序——
    /// 先经 NModalContainer.ClearIfOpen（它负责把 OpenModal 置空、移除 hotkey 阻断、更新 ActiveScreenContext、隐藏 backstop 并按原版 QueueFreeSafely 释放子节点），
    /// 只有在它已经不归模态容器管理时才自行释放节点。绝不在 ClearIfOpen 之前把 popup 从树里摘掉/释放。
    /// </summary>
    private static void ReleasePopupNode(NGenericPopup? popup)
    {
        if (popup == null)
        {
            return;
        }
        try
        {
            NModalContainer? mc = NModalContainer.Instance;
            if (mc != null)
            {
                bool valid = GodotObject.IsInstanceValid(popup);
                if (valid)
                {
                    mc.ClearIfOpen(popup);
                }
                else
                {
                    // 节点已被外部释放但 OpenModal 仍指向它：原版 Add 会因「another modal already open」拒绝新弹窗，
                    // 这里按原版 Clear() 把失效的 OpenModal/hotkey/backstop 一并复位。
                    var open = mc.OpenModal;
                    if (open == null || open is not GodotObject go || !GodotObject.IsInstanceValid(go))
                    {
                        mc.Clear();
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Trace("POPUP-CLEAR-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        try
        {
            if (GodotObject.IsInstanceValid(popup))
            {
                popup.QueueFree();
            }
        }
        catch
        {
            // 节点已随场景释放。
        }
    }

    /// <summary>清理“OpenModal 指向已失效节点”的悬挂状态（只清失效的；有效且不属于本模组的模态不抢占）。</summary>
    private static void ClearStaleModalIfNeeded(string kind)
    {
        try
        {
            NModalContainer? mc = NModalContainer.Instance;
            if (mc == null)
            {
                return;
            }
            var open = mc.OpenModal;
            if (open == null)
            {
                return;
            }
            if (open is not GodotObject go || !GodotObject.IsInstanceValid(go))
            {
                Trace(kind + "-MODAL-STALE open=" + open.GetType().Name + " -> Clear");
                mc.Clear();
            }
        }
        catch (Exception ex)
        {
            Trace(kind + "-MODAL-STALE-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    /// <summary>等待结束时清理本次弹窗：先按原版生命周期从模态容器解除并释放节点，再清挂起引用（只清仍属于本次等待的引用）。</summary>
    private static void CleanupPendingPopup(string kind, PendingBool pending)
    {
        switch (kind)
        {
            case "NOTICE":
                if (ReferenceEquals(_pendingNotice, pending)) _pendingNotice = null;
                break;
            case "DECISION":
                if (ReferenceEquals(_pendingDecision, pending)) _pendingDecision = null;
                break;
            case "EXTRA":
                if (ReferenceEquals(_pendingExtra, pending)) _pendingExtra = null;
                break;
        }
        NGenericPopup? popup = pending.Popup;
        if (ReferenceEquals(_activePopup, popup))
        {
            _activePopup = null;
        }
        ReleasePopupNode(popup);
    }

    /// <summary>
    /// 统一解除所有挂起的 UI 任务（生命周期结束 / 场景切换 / 读档 / recover 重置）：
    ///  1) 先按原版生命周期清理弹窗/Overlay；
    ///  2) 再把所有尚未完成的 TCS 置为 Interrupted，等待方据此中止旧流程，不再永久挂起。
    /// 已由按钮/选择正常完成的 TCS 不会被覆盖（TrySetResult 幂等）。
    /// </summary>
    private static void InterruptPendingUi(string reason)
    {
        PendingBool? notice = _pendingNotice;
        PendingBool? decision = _pendingDecision;
        PendingBool? extra = _pendingExtra;
        PendingCardPick? card = _pendingCardPick;
        PendingRelicPick? relic = _pendingRelicPick;
        NGenericPopup? popup = _activePopup;
        _pendingNotice = null;
        _pendingDecision = null;
        _pendingExtra = null;
        _pendingCardPick = null;
        _pendingRelicPick = null;
        _pendingRelicScreen = null;
        _activePopup = null;
        Trace("UI-INTERRUPT reason=" + reason + " notice=" + (notice != null ? 1 : 0) + " decision=" + (decision != null ? 1 : 0) + " extra=" + (extra != null ? 1 : 0) + " card=" + (card != null ? 1 : 0) + " relic=" + (relic != null ? 1 : 0));
        if (popup != null)
        {
            ReleasePopupNode(popup);
        }
        try
        {
            if (relic?.Screen != null && GodotObject.IsInstanceValid(relic.Screen))
            {
                CloseOverlayScreen(relic.Screen);
            }
        }
        catch (Exception ex)
        {
            Trace("UI-INTERRUPT-RELIC-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        try
        {
            if (card?.Screen != null && GodotObject.IsInstanceValid(card.Screen))
            {
                CloseOverlayScreen(card.Screen);
            }
        }
        catch (Exception ex)
        {
            Trace("UI-INTERRUPT-CARD-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        notice?.Complete(UiWaitOutcome.Interrupted, false);
        decision?.Complete(UiWaitOutcome.Interrupted, false);
        extra?.Complete(UiWaitOutcome.Interrupted, false);
        if (card != null)
        {
            card.CancelledByLifecycle = true;
            card.LastOutcome = UiWaitOutcome.Interrupted;
            card.Tcs.TrySetResult(new CardPickResult(UiWaitOutcome.Interrupted, null));
        }
        if (relic != null)
        {
            relic.CancelledByLifecycle = true;
            relic.Tcs.TrySetResult(new RelicPickResult(UiWaitOutcome.Interrupted, null));
        }
    }

    private static void SetPending(string kind, PendingBool pending)
    {
        switch (kind)
        {
            case "NOTICE":
                _pendingNotice = pending;
                break;
            case "DECISION":
                _pendingDecision = pending;
                break;
            case "EXTRA":
                _pendingExtra = pending;
                break;
        }
    }

    private static void OnPopupTreeExiting(PendingBool pending, NGenericPopup popup)
    {
        if (pending.Tcs.Task.IsCompleted)
        {
            return;
        }
        Trace(pending.Kind + "-UI TreeExiting（节点退出树/被移出模态容器）→ Interrupted");
        pending.Complete(UiWaitOutcome.Interrupted, false);
    }

    /// <summary>每帧核对弹窗节点仍存活且在树内；外部清理/场景切换导致节点消失时解除等待（TreeExiting 的信号兜底）。</summary>
    private static async Task WatchPopupAsync(PendingBool pending, NGenericPopup popup)
    {
        try
        {
            SceneTree? tree = popup.IsInsideTree() ? popup.GetTree() : null;
            while (tree != null && !pending.Tcs.Task.IsCompleted)
            {
                if (pending.Generation != _flowGeneration)
                {
                    pending.Complete(UiWaitOutcome.Interrupted, false);
                    return;
                }
                if (!GodotObject.IsInstanceValid(popup) || !popup.IsInsideTree())
                {
                    pending.Complete(UiWaitOutcome.Interrupted, false);
                    return;
                }
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            }
        }
        catch
        {
            pending.Complete(UiWaitOutcome.Interrupted, false);
        }
    }

    /// <summary>
    /// 尝试呈现一个原版 NGenericPopup 并挂上任务/节点/生命周期监听。
    /// 返回 false 时：TestMode 下保持待命等待 `artoria trial ok/continue/claim/extra` 调试命令；
    /// 正常游戏模式下创建失败/挂载被拒绝会立即 Complete(Unavailable)（绝不停留在永远无法完成的 TCS 上）。
    /// </summary>
    private static bool TryPresentPopup(PendingBool pending, string kind, Func<NGenericPopup, Task<bool>> init)
    {
        ClearStaleModalIfNeeded(kind);
        NGenericPopup? popup = null;
        if (_debugUiFault != "popup-create")
        {
            try
            {
                popup = NGenericPopup.Create();
            }
            catch (Exception ex)
            {
                Trace(kind + "-UI-CREATE-ERROR " + ex.GetType().Name + ": " + ex.Message);
            }
        }
        else
        {
            Trace(kind + "-UI-CREATE injected-failure");
        }
        if (popup == null)
        {
            if (TestMode.IsOn)
            {
                // 原版 TestMode 下 NGenericPopup.Create() 恒为 null：保留既有约定，等待调试命令完成 TCS。
                Trace(kind + "-UI testmode-wait (popup=null)");
                return false;
            }
            Trace(kind + "-UI-UNAVAILABLE create-null(TestMode=off)");
            pending.Complete(UiWaitOutcome.Unavailable, false);
            return false;
        }
        NModalContainer? mc = NModalContainer.Instance;
        if (mc == null)
        {
            Trace(kind + "-UI-UNAVAILABLE no-modal-container");
            try
            {
                if (GodotObject.IsInstanceValid(popup))
                {
                    popup.QueueFree();
                }
            }
            catch
            {
            }
            pending.Complete(UiWaitOutcome.Unavailable, false);
            return false;
        }
        pending.Popup = popup;
        _activePopup = popup;
        try
        {
            if (_debugUiFault == "popup-add-reject")
            {
                // 注入：模拟已有其它模态时 NModalContainer.Add 的静默拒绝（不调用 Add，直接清理该节点）。
                Trace(kind + "-UI-UNAVAILABLE add-rejected(injected)");
                ReleasePopupNode(popup);
                pending.Popup = null;
                if (ReferenceEquals(_activePopup, popup)) _activePopup = null;
                pending.Complete(UiWaitOutcome.Unavailable, false);
                return false;
            }
            mc.Add(popup);
            // 原版 Add 在「已有别的模态」时会直接 return（不抛异常）：必须核对是否真的挂上了，
            // 否则会出现创建“成功”但 WaitForConfirmation 永远收不到按钮的永久等待。
            bool mounted = GodotObject.IsInstanceValid(popup) && popup.IsInsideTree() && ReferenceEquals(mc.OpenModal, popup);
            if (!mounted)
            {
                Trace(kind + "-UI-UNAVAILABLE add-rejected open=" + (mc.OpenModal?.GetType().Name ?? "none"));
                ReleasePopupNode(popup);
                pending.Popup = null;
                if (ReferenceEquals(_activePopup, popup)) _activePopup = null;
                pending.Complete(UiWaitOutcome.Unavailable, false);
                return false;
            }
            // 生命周期解除：节点退出树（NModalContainer.Clear / 外部 QueueFree / 场景销毁）时仍未完成 → Interrupted。
            popup.TreeExiting += () => OnPopupTreeExiting(pending, popup);
            Task<bool> ui = init(popup);
            // 成功 / 异常 / 取消都必须得到处理；ExecuteSynchronously 保证正常按钮回调里 SetResult 后先写入我们的结果，
            // 随后的 QueueFree/TreeExiting 不会把已成功的结果覆盖成 Interrupted。
            _ = ui.ContinueWith(t =>
            {
                try
                {
                    if (t.IsCompletedSuccessfully)
                    {
                        pending.Complete(UiWaitOutcome.Completed, t.Result);
                    }
                    else if (t.IsCanceled)
                    {
                        Trace(kind + "-UI task-canceled");
                        pending.Complete(UiWaitOutcome.Interrupted, false);
                    }
                    else
                    {
                        string msg = t.Exception?.GetBaseException().Message ?? "unknown";
                        Trace(kind + "-UI-TASK-ERROR " + msg);
                        pending.Complete(UiWaitOutcome.Unavailable, false);
                    }
                }
                catch (Exception ex)
                {
                    Trace(kind + "-UI-CONTINUATION-ERROR " + ex.GetType().Name + ": " + ex.Message);
                    pending.Complete(UiWaitOutcome.Unavailable, false);
                }
            }, TaskContinuationOptions.ExecuteSynchronously);
            _ = WatchPopupAsync(pending, popup);
            Trace(kind + "-UI shown");
            return true;
        }
        catch (Exception ex)
        {
            Trace(kind + "-UI-SHOW-ERROR " + ex.GetType().Name + ": " + ex.Message);
            ReleasePopupNode(popup);
            pending.Popup = null;
            if (ReferenceEquals(_activePopup, popup)) _activePopup = null;
            pending.Complete(UiWaitOutcome.Unavailable, false);
            return false;
        }
    }

    /// <summary>
    /// 弹窗等待统一入口：
    ///  · 正常完成 → Completed + 值；
    ///  · 正常游戏 UI 创建失败/挂载被拒绝 → 至多重试一次；仍失败 → Unavailable（调用方业务回退，绝不无限等待）；
    ///  · 节点被销毁/外部清理但 run 未切换 → 至多重试一次重建；仍不可用 → 降级为 Unavailable 走回退；
    ///  · run 切换/读档/recover 重置（代际变化）→ Interrupted，旧流程必须直接中止；
    ///  · TestMode 下 popup 恒为 null → 保持等待 `artoria trial ok/continue/claim/extra` 调试命令。
    /// </summary>
    private static async Task<TrialChoiceResult> RunPopupCoreAsync(string kind, Func<NGenericPopup, Task<bool>> init)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            PendingBool pending = new() { Kind = kind, Generation = _flowGeneration };
            SetPending(kind, pending);
            bool shown = TryPresentPopup(pending, kind, init);
            TrialChoiceResult r = await pending.Tcs.Task;
            CleanupPendingPopup(kind, pending);
            if (r.Outcome == UiWaitOutcome.Interrupted)
            {
                if (pending.Generation != _flowGeneration)
                {
                    Trace(kind + "-UI interrupted by generation change");
                    return r;
                }
                if (attempt == 0)
                {
                    Trace(kind + "-UI-LIFECYCLE-RETRY attempt=1");
                    await Task.Delay(120);
                    continue;
                }
                Trace(kind + "-UI-LIFECYCLE-EXHAUSTED → Unavailable");
                return new TrialChoiceResult(UiWaitOutcome.Unavailable, r.Value);
            }
            if (r.Outcome == UiWaitOutcome.Unavailable)
            {
                if (pending.Generation != _flowGeneration)
                {
                    return new TrialChoiceResult(UiWaitOutcome.Interrupted, false);
                }
                if (attempt == 0)
                {
                    Trace(kind + "-UI-UNAVAILABLE-RETRY attempt=1");
                    await Task.Delay(120);
                    continue;
                }
                return r;
            }
            return r;
        }
        return new TrialChoiceResult(UiWaitOutcome.Unavailable, false);
    }

    /// <summary>
    /// 显示一条确认提示（原版 NGenericPopup）。
    /// 返回 Completed=确认；Unavailable=正常游戏 UI 不可用（提示可跳过、继续后续流程）；Interrupted=run 已切换/重置（旧流程应中止）。
    /// TestMode 下 popup 为 null 仍保持等待，由 `artoria trial ok` 或点击确认完成（保留既有 headless 测试驱动方式）。
    /// </summary>
    public static async Task<UiWaitOutcome> ShowNoticeAsync(string text)
    {
        TrialChoiceResult r = await RunPopupCoreAsync("NOTICE", popup => popup.WaitForConfirmation(
            DynamicText(KeyDynamicNotice, text),
            new LocString(TableGame, "GRAIL_TRIAL_HEADER"),
            null,
            new LocString(TableGame, "GRAIL_TRIAL_OK")));
        Trace("NOTICE-UI result=" + r.Outcome);
        return r.Outcome;
    }

    /// <summary>
    /// 显示本轮胜利选择（原版 NGenericPopup：否=继续挑战，是=结束试炼并保留奖励）。文本含本轮已获奖励与本轮胜利台词。
    /// 返回 Completed(bool=是否结束并保留) / Unavailable(正常游戏 UI 不可用→调用方回退为结束并保留已得奖励) / Interrupted(旧流程中止)。
    /// </summary>
    public static async Task<TrialChoiceResult> AskContinueOrClaimAsync(int round)
    {
        TrialChoiceResult r = await RunPopupCoreAsync("DECISION", popup => popup.WaitForConfirmation(
            DynamicText(KeyDynamicDecision, VictoryDialogText(round)),
            new LocString(TableGame, "GRAIL_TRIAL_HEADER"),
            new LocString(TableGame, "GRAIL_TRIAL_CONTINUE"),
            new LocString(TableGame, "GRAIL_TRIAL_CLAIM")));
        Trace("DECISION-UI result=" + r.Outcome + " value=" + r.Value + " round=" + round);
        return r;
    }

    /// <summary>
    /// 第 1、2 轮额外奖励二选一：强化卡牌（no 按钮，false）或恢复生命（yes 按钮，true）。
    /// 返回 Completed(bool=是否回血) / Unavailable(正常游戏 UI 不可用→调用方跳过该额外奖励、不发放) / Interrupted(旧流程中止)。
    /// </summary>
    public static async Task<TrialChoiceResult> AskHealOrUpgradeAsync(int round)
    {
        string text = $"第 {round} 轮额外奖励（二选一）：\n\n恢复生命：恢复相当于最大生命值 30% 的生命（受原版篝火回血加成影响）。\n强化卡牌：选择一张牌组中的卡牌进行一次强化。";
        TrialChoiceResult r = await RunPopupCoreAsync("EXTRA", popup => popup.WaitForConfirmation(
            DynamicText(KeyDynamicExtra, text),
            new LocString(TableGame, "GRAIL_TRIAL_HEADER"),
            new LocString(TableGame, "GRAIL_TRIAL_UPGRADE"),
            new LocString(TableGame, "GRAIL_TRIAL_HEAL")));
        Trace("EXTRA-UI result=" + r.Outcome + " value=" + r.Value + " round=" + round);
        return r;
    }

    /// <summary>通过原版弹窗按钮的私有回调（OnYesButtonPressed / OnNoButtonPressed）来完成确认，保证 NModalContainer 的模态栈被正常关闭。</summary>
    private static bool PressPopupButton(NGenericPopup popup, string methodName)
    {
        try
        {
            if (!Godot.GodotObject.IsInstanceValid(popup))
            {
                return false;
            }
            MethodInfo? m = typeof(NGenericPopup).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (m == null)
            {
                return false;
            }
            m.Invoke(popup, new object?[] { null });
            // 原版按钮的第二个信号回调 NVerticalPopup.Close 会清除 modal 容器；这里同样清理，
            // 否则 OpenModal 仍指向已释放的 NGenericPopup（屏幕不变量违反）。
            try
            {
                NModalContainer.Instance?.ClearIfOpen(popup);
            }
            catch (Exception ex)
            {
                Trace("POPUP-CLEAR-ERROR " + ex.Message);
            }
            return true;
        }
        catch (Exception ex)
        {
            Trace("POPUP-PRESS-ERROR " + methodName + ": " + ex.Message);
            return false;
        }
    }

    /// <summary>测试命令：完成当前胜利选择。true = 结束试炼并保留奖励；false = 继续挑战。</summary>
    public static bool TryCompleteDecision(bool claim)
    {
        NGenericPopup? popup = _activePopup;
        if (popup != null && PressPopupButton(popup, claim ? "OnYesButtonPressed" : "OnNoButtonPressed"))
        {
            return true;
        }
        PendingBool? t = _pendingDecision;
        return t != null && t.Tcs.TrySetResult(new TrialChoiceResult(UiWaitOutcome.Completed, claim));
    }

    public static bool TryCompleteNotice()
    {
        NGenericPopup? popup = _activePopup;
        if (popup != null && PressPopupButton(popup, "OnYesButtonPressed"))
        {
            return true;
        }
        PendingBool? t = _pendingNotice;
        return t != null && t.Tcs.TrySetResult(new TrialChoiceResult(UiWaitOutcome.Completed, true));
    }

    /// <summary>测试命令：完成第 1、2 轮额外奖励的二选一。true = 恢复生命（弹窗 yes 按钮）；false = 强化卡牌（弹窗 no 按钮）。</summary>
    public static bool TryCompleteExtraChoice(bool heal)
    {
        NGenericPopup? popup = _activePopup;
        if (popup != null && PressPopupButton(popup, heal ? "OnYesButtonPressed" : "OnNoButtonPressed"))
        {
            return true;
        }
        PendingBool? t = _pendingExtra;
        return t != null && t.Tcs.TrySetResult(new TrialChoiceResult(UiWaitOutcome.Completed, heal));
    }

    public static bool HasPendingNotice => _pendingNotice != null;
    public static bool HasPendingDecision => _pendingDecision != null;
    public static bool HasPendingCardPick => _pendingCardPick != null;
    public static bool HasPendingRelicPick => _pendingRelicPick != null;

    public static string DescribePending()
    {
        List<string> parts = new();
        if (_pendingNotice != null) parts.Add("notice");
        if (_pendingDecision != null) parts.Add("decision");
        if (_pendingExtra != null) parts.Add("extra");
        if (_pendingCardPick != null)
        {
            parts.Add("cardpick[" + string.Join(",", _pendingCardPick.Options.Select(c => c.Id.Entry)) + "]");
        }
        if (_pendingRelicPick != null)
        {
            parts.Add("relicpick[" + string.Join(",", _pendingRelicPick.Candidates.Select(r => r.Id.Entry)) + "]");
        }
        return parts.Count == 0 ? "none" : string.Join("+", parts);
    }

    /// <summary>调试/测试探针：输出当前原版 UI 栈（模态、Overlay、地图）、试炼挂起任务、流程标志与宝具舞台计数。</summary>
    public static string DescribeUiProbe(IRunState? run)
    {
        string modalName = "none";
        bool modalValid = false;
        try
        {
            var open = NModalContainer.Instance?.OpenModal;
            if (open != null)
            {
                modalName = open.GetType().Name;
                modalValid = open is GodotObject go && GodotObject.IsInstanceValid(go);
            }
        }
        catch
        {
        }
        int overlays = -1;
        string overlayTop = "none";
        try
        {
            overlays = NOverlayStack.Instance?.ScreenCount ?? -1;
            overlayTop = NOverlayStack.Instance?.Peek()?.GetType().Name ?? "none";
        }
        catch
        {
        }
        bool mapOpen = false;
        bool mapVisible = false;
        bool mapInTree = false;
        try
        {
            NMapScreen? map = NMapScreen.Instance;
            if (map != null && GodotObject.IsInstanceValid(map))
            {
                mapOpen = map.IsOpen;
                mapVisible = map.Visible;
                mapInTree = map.IsInsideTree();
            }
        }
        catch
        {
        }
        string room = "null";
        try
        {
            room = run?.CurrentRoom?.GetType().Name ?? "null";
        }
        catch
        {
        }
        string saberVisible = "na";
        try
        {
            Player? probePlayer = FindLocalPlayer(run);
            NCreature? probeCreature = probePlayer?.Creature.GetCreatureNode();
            Node2D? probeSabre = probeCreature?.Visuals?.FindChild("ArtoriaSaberSpine", true, false) as Node2D;
            if (probeSabre != null && GodotObject.IsInstanceValid(probeSabre))
            {
                saberVisible = probeSabre.Visible ? "1" : "0";
            }
        }
        catch
        {
        }
        // 行尾追加真实场景树摘要（Root 子节点、可见全屏 CanvasItem/CanvasLayer、MouseFilter Stop、焦点、商店按钮/面板状态）。
        // 旧字段顺序保持不变（r7/r8 断言依赖 nobleActive=… nobleTheaters=… saberVisible=… 连续片段）。
        string sceneProbe = "";
        try
        {
            sceneProbe = Artoria.Testing.ArtoriaUiProbe.Summary();
        }
        catch (Exception ex)
        {
            sceneProbe = "sceneProbe=err:" + ex.GetType().Name;
        }
        return $"ARTORIA_UI modal={modalName} modalValid={(modalValid ? 1 : 0)} activePopup={(_activePopup != null ? 1 : 0)} overlays={overlays} overlayTop={overlayTop} mapOpen={(mapOpen ? 1 : 0)} mapVisible={(mapVisible ? 1 : 0)} mapInTree={(mapInTree ? 1 : 0)} pending={DescribePending()} rewardFlow={(_rewardFlowRunning ? 1 : 0)} failureDrive={(_failureDriveRunning ? 1 : 0)} gen={_flowGeneration} room={room} uiFault=[{_debugUiFault}] nobleActive={Artoria.Anim.ArtoriaAnim.ActiveNobleCount} nobleTheaters={Artoria.Anim.NobleTheater.ActiveCount} saberVisible={saberVisible} {sceneProbe}";
    }

    /// <summary>按原版 Overlay 生命周期关闭选遗物屏：NOverlayStack.Remove → AfterOverlayClosed（fade tween Kill + QueueFreeSafely）→ _ExitTree 取消内部 TCS。</summary>
    private static void CloseOverlayScreen(NChooseARelicSelection? screen)
    {
        if (screen == null || !GodotObject.IsInstanceValid(screen))
        {
            return;
        }
        try
        {
            if (screen.IsInsideTree())
            {
                NOverlayStack.Instance?.Remove(screen);
            }
        }
        catch (Exception ex)
        {
            Trace("CLOSE-RELIC-OVERLAY-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        try
        {
            if (GodotObject.IsInstanceValid(screen))
            {
                screen.QueueFree();
            }
        }
        catch
        {
        }
    }

    private static void CloseOverlayScreen(NChooseACardSelectionScreen? screen)
    {
        if (screen == null || !GodotObject.IsInstanceValid(screen))
        {
            return;
        }
        try
        {
            if (screen.IsInsideTree())
            {
                NOverlayStack.Instance?.Remove(screen);
            }
        }
        catch (Exception ex)
        {
            Trace("CLOSE-CARD-OVERLAY-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        try
        {
            if (GodotObject.IsInstanceValid(screen))
            {
                screen.QueueFree();
            }
        }
        catch
        {
        }
    }

    /// <summary>测试命令：在当前挂起的卡牌/遗物选择里选第 idx 项（同时支持测试选择器、TestMode 无屏模式与真实原版选牌/选遗物屏）。</summary>
    public static bool TryPick(int idx)
    {
        PendingCardPick? card = _pendingCardPick;
        if (card != null)
        {
            if (idx < 0 || idx >= card.Options.Count)
            {
                return false;
            }
            CardModel option = card.Options[idx];
            NChooseACardSelectionScreen? cardScreen = card.Screen;
            if (cardScreen != null && GodotObject.IsInstanceValid(cardScreen))
            {
                bool invoked = false;
                try
                {
                    FieldInfo? rowField = typeof(NChooseACardSelectionScreen).GetField("_cardRow", BindingFlags.Instance | BindingFlags.NonPublic);
                    Control? row = rowField?.GetValue(cardScreen) as Control;
                    List<Control> holders = row?.GetChildren().Where(c => c.GetType().Name == "NGridCardHolder").Cast<Control>().ToList() ?? new List<Control>();
                    if (idx < holders.Count)
                    {
                        MethodInfo? select = typeof(NChooseACardSelectionScreen).GetMethod("SelectHolder", BindingFlags.Instance | BindingFlags.NonPublic);
                        if (select != null)
                        {
                            select.Invoke(cardScreen, new object[] { holders[idx] });
                            invoked = true;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Trace("CARD-PICK-REFLECT-ERROR " + ex.Message);
                }
                if (invoked && card.Tcs.Task.IsCompleted)
                {
                    // 原版 SelectHolder → 内部 TCS.SetResult → CardsSelected() 恢复后自行 NOverlayStack.Remove + QueueFree。
                    return true;
                }
                // 原版 SelectHolder 在屏幕打开 350ms 内会忽略点击/或反射失败：直接完成我们的等待，再按原版 Overlay 生命周期关闭屏幕。
                Trace("CARD-PICK fallback-direct invoked=" + (invoked ? 1 : 0));
                if (ReferenceEquals(_pendingCardPick, card))
                {
                    _pendingCardPick = null;
                }
                card.Tcs.TrySetResult(new CardPickResult(UiWaitOutcome.Completed, option));
                CloseOverlayScreen(cardScreen);
                return true;
            }
            // 测试选择器（ICardSelector）或 TestMode 无屏：直接完成等待，由 `artoria trial pick` 驱动。
            if (ReferenceEquals(_pendingCardPick, card))
            {
                _pendingCardPick = null;
            }
            return card.Tcs.TrySetResult(new CardPickResult(UiWaitOutcome.Completed, option));
        }
        PendingRelicPick? relic = _pendingRelicPick;
        if (relic != null)
        {
            if (idx < 0 || idx >= relic.Candidates.Count)
            {
                return false;
            }
            RelicModel chosen = relic.Candidates[idx];
            NChooseARelicSelection? screen = relic.Screen ?? _pendingRelicScreen;
            bool invoked = false;
            if (screen != null && GodotObject.IsInstanceValid(screen))
            {
                try
                {
                    FieldInfo? rowField = typeof(NChooseARelicSelection).GetField("_relicRow", BindingFlags.Instance | BindingFlags.NonPublic);
                    Control? row = rowField?.GetValue(screen) as Control;
                    List<NRelicBasicHolder> holders = row?.GetChildren().OfType<NRelicBasicHolder>().ToList() ?? new List<NRelicBasicHolder>();
                    if (idx < holders.Count)
                    {
                        MethodInfo? select = typeof(NChooseARelicSelection).GetMethod("SelectHolder", BindingFlags.Instance | BindingFlags.NonPublic);
                        if (select != null)
                        {
                            select.Invoke(screen, new object[] { holders[idx] });
                            invoked = true;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Trace("RELIC-PICK-REFLECT-ERROR " + ex.Message);
                }
            }
            if (invoked && relic.Tcs.Task.IsCompleted)
            {
                // 屏幕的 TCS 在 SelectHolder 内同步完成（ContinueWith ExecuteSynchronously 写入我们的结果），
                // RelicsSelected() 随后按原版流程 NOverlayStack.Remove + QueueFree。
                return true;
            }
            Trace("RELIC-PICK fallback-direct invoked=" + (invoked ? 1 : 0));
            if (ReferenceEquals(_pendingRelicPick, relic))
            {
                _pendingRelicPick = null;
                _pendingRelicScreen = null;
            }
            relic.Tcs.TrySetResult(new RelicPickResult(UiWaitOutcome.Completed, chosen));
            if (screen != null)
            {
                CloseOverlayScreen(screen);
            }
            return true;
        }
        return false;
    }

    // ---------------- 篝火选项入口 ----------------

    /// <summary>玩家在篝火选择「圣杯试炼」：开始新挑战，或继续读档遗留的进行中挑战。</summary>
    public static async Task<bool> OnOptionSelectedAsync(Player player)
    {
        IRunState run = player.RunState;
        Initialize();
        EnsureBound(run);
        if (!IsRestSiteOptionEnabled(player))
        {
            Trace("SELECT rejected (disabled) player=" + player.NetId);
            return false;
        }
        if (IsActive(run))
        {
            Trace("SELECT resume active round=" + _state.Round);
            await ResumeActiveChallengeAsync(player);
            return true;
        }
        // 开始新挑战：只重置挑战进度，保留已领取的 Act 记录与失败标记（用于当前篝火的禁用判断）。
        _state = new GrailTrialState
        {
            Active = true,
            Round = 1,
            CompletedRounds = 0,
            CurrentAct = ActKey(run),
            ClaimedActs = _state.ClaimedActs,
            FailedAt = _state.FailedAt,
            ChallengeSeq = _state.ChallengeSeq + 1,
            ConsecutiveFailures = _state.ConsecutiveFailures,
            LinesJson = _state.LinesJson,
        };
        Trace("SELECT start act=" + ActKey(run) + " coord=" + CoordKey(run) + " challenge=" + _state.ChallengeSeq + " streak=" + _state.ConsecutiveFailures);
        string startTaunt = PickLine(player, CatStartTaunt);
        _state.LastStartLine = startTaunt;
        await SaveAsync();
        UiWaitOutcome notice = await ShowNoticeAsync("圣杯试炼开始。第 1 / 6 轮挑战即将开始。\n\n「" + ResolveUser(startTaunt, player) + "」\n\n每轮胜利后立即获得本轮奖励；全部奖励处理完后可选择继续挑战，或结束试炼并保留奖励。");
        if (notice == UiWaitOutcome.Interrupted)
        {
            Trace("SELECT start aborted (run changed while notice pending)");
            return false;
        }
        await LaunchRoundAsync(player, 1);
        return true;
    }

    /// <summary>
    /// 读档后遗留的进行中挑战：若本轮已胜利（CompletedRounds &gt;= Round），说明处于奖励/决策阶段，继续驱动奖励流程；
    /// 否则直接从记录的当前轮重新开始战斗（不重置已完成轮次）。
    /// </summary>
    private static async Task ResumeActiveChallengeAsync(Player player)
    {
        IRunState run = player.RunState;
        EnsureBound(run);
        int round = Math.Clamp(_state.Round, 1, GrailTrialConfig.RoundCount);
        Trace("RESUME round=" + round + " completed=" + _state.CompletedRounds);
        if (_state.CompletedRounds >= round)
        {
            await RunRewardFlowAsync(player);
            return;
        }
        await LaunchRoundAsync(player, round);
    }

    /// <summary>启动第 round 轮真实战斗（原版 CombatRoom + 当前幕原版遭遇）。</summary>
    private static async Task LaunchRoundAsync(Player player, int round)
    {
        IRunState run = player.RunState;
        EnsureBound(run);
        int gen = _flowGeneration;
        _state.Active = true;
        _state.Round = round;
        _state.CurrentAct = ActKey(run);
        if (_state.CompletedRounds >= round)
        {
            _state.CompletedRounds = round - 1;
        }
        EncounterModel canonical = GrailTrialConfig.GetEncounter(run.Act, round);
        EncounterModel mutable = canonical.ToMutable();
        await SaveAsync();
        if (gen != _flowGeneration)
        {
            Trace("LAUNCH aborted (generation changed) round=" + round);
            return;
        }
        Trace($"LAUNCH round={round} encounter={canonical.Id.Entry} hp={player.Creature.CurrentHp}/{player.Creature.MaxHp} floor={run.ActFloor} coord={CoordKey(run)}");
        CombatRoom room = new(mutable, run);
        // 与原生 EnterMapPointInternal / EnterRoomDebug 一致：进入战斗前记录战斗录像初始状态
        // （正常游玩 CombatReplayWriter.IsEnabled=true，缺少这一步时战斗胜利结算的 WriteReplay 会抛
        //  "RecordInitialState must be called first"）。
        try
        {
            if (RunManager.Instance.CombatReplayWriter.IsEnabled)
            {
                RunManager.Instance.CombatReplayWriter.RecordInitialState(RunManager.Instance.ToSave(null));
            }
        }
        catch (Exception ex)
        {
            Trace("REPLAY-INIT-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        await RunManager.Instance.EnterRoom(room);
        if (gen != _flowGeneration)
        {
            Trace("LAUNCH entered old room after generation changed round=" + round);
            return;
        }
        await SaveAsync();
    }

    // ---------------- 胜利结算（由 CombatRoom.OfferRoomEndRewards 的 Harmony Prefix 接管） ----------------

    public static async Task OnRoundWonAsync(CombatRoom room)
    {
        bool aborted = false;
        int gen = 0;
        Player? player = null;
        try
        {
            IRunState run = room.CombatState.RunState;
            if (_bound != null && !ReferenceEquals(_bound, run))
            {
                Trace("WON ignored (bound run already changed)");
                return;
            }
            EnsureBound(run);
            gen = _flowGeneration;
            player = LocalContext.GetMe(run.Players);
            if (player == null)
            {
                Trace("WON no-local-player -> return-to-map");
                await ReturnToMapAsync();
                return;
            }
            if (!_state.Active || _state.CurrentAct != ActKey(run))
            {
                // 奖励入口已被本模组 Prefix 接管（原版奖励被跳过）：即使状态已不是进行中试炼，也必须给出返回地图的出口，不能把玩家留在战斗结束画面。
                Trace("WON ignored (not an active trial challenge) -> return-to-map");
                await ReturnToMapAsync();
                return;
            }
            int round = Math.Clamp(_state.Round, 1, GrailTrialConfig.RoundCount);
            // 1) 记录本轮胜利进度并保存
            _state.CompletedRounds = Math.Max(_state.CompletedRounds, round);
            Trace($"WON round={round} completed={_state.CompletedRounds} state={_state.Serialize()}");
            await SaveAsync();
            if (gen != _flowGeneration)
            {
                Trace("WON aborted (generation changed) after save");
                return;
            }
            // 2) 立即生成并发放本轮基础+额外奖励；全部处理完才显示继续/结束决策（第 6 轮自动完成）
            await RunRewardFlowAsync(player);
        }
        catch (Exception ex)
        {
            Trace("WON-ERROR " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
            aborted = true;
        }
        if (aborted && gen == _flowGeneration)
        {
            try
            {
                if (player != null)
                {
                    await AbortRewardFlowAfterErrorAsync(player, "on-round-won-exception");
                }
                else
                {
                    await ReturnToMapAsync();
                }
            }
            catch (Exception ex2)
            {
                Trace("WON-ABORT-ERROR " + ex2.GetType().Name + ": " + ex2.Message);
                await ReturnToMapAsync();
            }
        }
    }

    /// <summary>测试/恢复入口（保留旧命令名）：按持久化状态续做未完成的奖励发放或失败回滚。</summary>
    public static async Task<bool> ResumePendingClaimAsync(Player player)
    {
        IRunState run = player.RunState;
        EnsureBound(run);
        Trace($"RESUME-PENDING phase={_state.FailPhase} active={_state.Active} round={_state.Round} completed={_state.CompletedRounds} records={GetRewardRecords().Count}");
        await TryResumeAfterLoadAsync();
        return true;
    }

    /// <summary>
    /// 按轮次生成基础奖励：复用原版奖励部件（GoldReward / PotionReward / CardReward / CardCreationOptions.ForRoom），
    /// 由原版 RewardsSet.GenerateWithoutOffering 运行 Populate 与奖励修改 hooks；不调用原版 OfferRoomEndRewards，
    /// 不会离开试炼战斗、不推进地图，也不会触发原版 Boss 房间的结算。
    /// 档位按 GrailTrialConfig.BaseRewardRoomType(round)：第 1、2 轮普通小怪档；第 3-6 轮 Boss 档。
    /// </summary>
    private static async Task<RewardsSet?> RollBaseRewardsAsync(Player player, int round)
    {
        try
        {
            IRunState run = player.RunState;
            CombatRoom? room = run.CurrentRoom as CombatRoom;
            if (room == null && player.Creature.CombatState is CombatState combatState)
            {
                room = new CombatRoom(combatState);
            }
            if (room == null)
            {
                // 读档恢复（玩家回到篝火，不在战斗房间）时重新生成本轮奖励：用本轮配置的原版遭遇构造同型 CombatRoom，
                // 让原版奖励生成 hooks / RewardsSet 按同一类型房间运行（奖励档位仍只由 round 决定）。
                try
                {
                    EncounterModel enc = GrailTrialConfig.GetEncounter(run.Act, round).ToMutable();
                    room = new CombatRoom(enc, run);
                    Trace("BASE-ROLL virtual-room round=" + round + " encounter=" + enc.Id.Entry + " roomType=" + room.RoomType);
                }
                catch (Exception ex)
                {
                    Trace("BASE-ROLL virtual-room-error " + ex.GetType().Name + ": " + ex.Message);
                }
            }
            if (room == null)
            {
                Trace("BASE-ROLL no-room round=" + round);
                return null;
            }
            RoomType tier = GrailTrialConfig.BaseRewardRoomType(round);
            List<Reward> rewards = new();
            if (!Hook.TryReplaceDefaultRoomRewards(run, player, rewards, room))
            {
                rewards.AddRange(BuildTierRewards(player, run, tier, round));
            }
            // room 是领取时仍在进行的最后一轮战斗房间；ExtraRewards 只属于该轮，不能对每个历史轮次重复附加。
            if (round == _state.Round && room.ExtraRewards.TryGetValue(player, out List<Reward>? extraRewards) && extraRewards != null)
            {
                rewards.AddRange(extraRewards);
            }
            RewardsSet set = new RewardsSet(player).EmptyForRoom(room).WithCustomRewards(rewards);
            await set.GenerateWithoutOffering();
            Trace($"BASE-ROLL round={round} tier={tier} count={set.Rewards.Count} rewards=[{DescribeRewardSet(set)}]");
            return set;
        }
        catch (Exception ex)
        {
            Trace("BASE-ROLL-ERROR " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
            return null;
        }
    }

    /// <summary>与 RewardsSet.GenerateRewardsFor 的普通/Boss 分支同一套原版奖励部件，只是档位由轮次决定。</summary>
    private static List<Reward> BuildTierRewards(Player player, IRunState run, RoomType tier, int round)
    {
        List<Reward> list = new();
        if (tier == RoomType.Monster)
        {
            // 普通档：用「该轮次配置的原版普通遭遇」的金币数值（默认 10-20），而不是领取时当前房间（可能是最后一轮）。
            // 所选普通遭遇都无逃跑机制，原版 GoldProportion 为 1。
            EncounterModel normalEncounter = GrailTrialConfig.GetEncounter(run.Act, round);
            list.Add(new GoldReward(normalEncounter.MinGoldReward, normalEncounter.MaxGoldReward, player));
            if (player.PlayerOdds.PotionReward.Roll(player, RoomType.Monster))
            {
                list.Add(new PotionReward(player));
            }
            list.Add(new CardReward(CardCreationOptions.ForRoom(player, RoomType.Monster).WithFlags(CardCreationFlags.IsFromCombat), 3, player));
        }
        else
        {
            // Boss 档：金币/药水概率/卡牌稀有度规则全部取自原版 Boss 档（CardCreationOptions.ForRoom(Boss) 为全稀有卡；
            // 金币区间取当前幕第 6 轮原版 Boss 遭遇的 MinGoldReward/MaxGoldReward，原版为 100-100）。
            EncounterModel bossEncounter = GrailTrialConfig.GetEncounter(run.Act, GrailTrialConfig.RoundCount);
            list.Add(new GoldReward(bossEncounter.MinGoldReward, bossEncounter.MaxGoldReward, player));
            if (player.PlayerOdds.PotionReward.Roll(player, RoomType.Boss))
            {
                list.Add(new PotionReward(player));
            }
            list.Add(new CardReward(CardCreationOptions.ForRoom(player, RoomType.Boss).WithFlags(CardCreationFlags.IsFromCombat), 3, player));
        }
        return list;
    }

    private static string DescribeRewardSet(RewardsSet set)
    {
        List<string> parts = new();
        foreach (Reward r in set.Rewards)
        {
            switch (r)
            {
                case GoldReward g:
                    parts.Add("Gold:" + g.Amount);
                    break;
                case PotionReward p:
                    parts.Add("Potion:" + (p.Potion?.Id.Entry ?? "?"));
                    break;
                case CardReward c:
                    List<CardModel> cards = c.Cards?.ToList() ?? new();
                    parts.Add("Card[" + string.Join(",", cards.Select(x => x.Id.Entry + ":" + x.Rarity)) + "]");
                    break;
                case RelicReward rr:
                    parts.Add("Relic:" + (rr.Relic?.Id.Entry ?? "?"));
                    break;
                default:
                    parts.Add(r.GetType().Name);
                    break;
            }
        }
        return string.Join(" | ", parts);
    }

    private static async Task GrantBaseRewardsAsync(Player player, int round)
    {
        RewardsSet? set = await RollBaseRewardsAsync(player, round);
        if (set == null)
        {
            return;
        }
        foreach (Reward reward in set.Rewards.ToList())
        {
            try
            {
                switch (reward)
                {
                    case GoldReward gold:
                    {
                        await PlayerCmd.GainGold(gold.Amount, player);
                        Trace("REWARD base round=" + round + " gold=+" + gold.Amount + " total=" + player.Gold);
                        break;
                    }
                    case PotionReward potionReward:
                    {
                        PotionModel? potion = potionReward.Potion;
                        if (potion == null)
                        {
                            Trace("REWARD base round=" + round + " potion=none");
                            break;
                        }
                        PotionProcureResult result = await PotionCmd.TryToProcure(potion, player);
                        Trace("REWARD base round=" + round + " potion=" + potion.Id.Entry + " success=" + (result.success ? 1 : 0) + " reason=" + result.failureReason);
                        break;
                    }
                    case CardReward cardReward:
                    {
                        List<CardModel> cards = cardReward.Cards.ToList();
                        if (cards.Count == 0)
                        {
                            Trace("REWARD base round=" + round + " card: no candidates");
                            break;
                        }
                        CardPickResult pickBase = await PickCardAsync(player, cards);
                        CardModel? chosen = pickBase.Outcome == UiWaitOutcome.Completed ? pickBase.Card : null;
                        if (chosen != null)
                        {
                            await CardPileCmd.Add(chosen, PileType.Deck);
                            Trace("REWARD base round=" + round + " card chosen=" + chosen.Id.Entry + ":" + chosen.Rarity + " deck=" + PileType.Deck.GetPile(player).Cards.Count);
                        }
                        else
                        {
                            Trace("REWARD base round=" + round + " card skipped");
                        }
                        break;
                    }
                    case RelicReward relicReward:
                    {
                        RelicModel? relic = relicReward.Relic;
                        if (relic != null)
                        {
                            RelicModel obtained = await RelicCmd.Obtain(relic.ToMutable(), player);
                            Trace("REWARD base round=" + round + " relic=" + obtained.Id.Entry);
                        }
                        break;
                    }
                    default:
                    {
                        Trace("REWARD base round=" + round + " unhandled=" + reward.GetType().Name);
                        try
                        {
                            await reward.SelectUnsynchronized();
                        }
                        catch (Exception ex)
                        {
                            Trace("REWARD base select-unsync error " + ex.GetType().Name + ": " + ex.Message);
                        }
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                Trace("REWARD base item error round=" + round + " " + reward.GetType().Name + ": " + ex.GetType().Name + ": " + ex.Message);
            }
        }
    }

    private static async Task GrantExtraRewardAsync(Player player, int round, GrailTrialConfig.ExtraRewardKind extra)
    {
        switch (extra)
        {
            case GrailTrialConfig.ExtraRewardKind.HealOrUpgrade:
            {
                TrialChoiceResult extraChoice = await AskHealOrUpgradeAsync(round);
                bool heal = extraChoice.Outcome == UiWaitOutcome.Completed && extraChoice.Value;
                RecordExtraChoice(round, heal ? "heal" : "upgrade");
                Trace("EXTRA round=" + round + " choice=" + (heal ? "heal" : "upgrade"));
                if (heal)
                {
                    await GrantHealAsync(player, round);
                }
                else
                {
                    await GrantUpgradeAsync(player);
                }
                break;
            }
            case GrailTrialConfig.ExtraRewardKind.UncommonCardChoice:
            {
                await GrantRarityCardChoiceAsync(player, round, CardRarity.Uncommon);
                break;
            }
            case GrailTrialConfig.ExtraRewardKind.RareCardChoice:
            {
                await GrantRarityCardChoiceAsync(player, round, CardRarity.Rare);
                break;
            }
            case GrailTrialConfig.ExtraRewardKind.RelicAndRemoveCard:
            {
                await GrantSingleRelicAsync(player, round);
                await GrantRemoveCardAsync(player, round);
                break;
            }
            case GrailTrialConfig.ExtraRewardKind.RelicChoice:
            {
                await GrantRelicAsync(player, round);
                break;
            }
            default:
            {
                Trace("EXTRA round=" + round + " none");
                break;
            }
        }
    }

    private static void RecordExtraChoice(int round, string choice)
    {
        List<string> parts = string.IsNullOrEmpty(_state.ExtraChoices)
            ? new List<string>()
            : _state.ExtraChoices.Split(',').ToList();
        string prefix = round + ":";
        parts.RemoveAll(p => p.StartsWith(prefix, StringComparison.Ordinal));
        parts.Add(prefix + choice);
        _state.ExtraChoices = string.Join(",", parts);
    }

    /// <summary>第 1、2 轮额外奖励：恢复生命。复用原版篝火回血数值（最大生命 30% 并由原版 hooks 修正）与 AfterRestSiteHeal 钩子。</summary>
    private static async Task GrantHealAsync(Player player, int round)
    {
        try
        {
            decimal amount = HealRestSiteOption.GetHealAmount(player);
            int before = player.Creature.CurrentHp;
            await CreatureCmd.Heal(player.Creature, amount);
            await Hook.AfterRestSiteHeal(player.RunState, player, false);
            Trace("REWARD extra round=" + round + " heal hp=" + before + "->" + player.Creature.CurrentHp + "/" + player.Creature.MaxHp + " amount=" + amount);
        }
        catch (Exception ex)
        {
            Trace("HEAL-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    /// <summary>第 3、5 轮额外奖励：指定稀有度卡牌三选一（罕见 = Uncommon，稀有 = Rare；原版 CardFactory 生成，原版选牌界面）。</summary>
    private static async Task GrantRarityCardChoiceAsync(Player player, int round, CardRarity rarity)
    {
        List<CardModel> cards = RollRarityCardRewardCards(player, rarity);
        if (cards.Count == 0)
        {
            Trace("REWARD extra round=" + round + " rarityCard: no candidates rarity=" + rarity);
            return;
        }
        Trace("REWARD extra round=" + round + " rarity=" + rarity + " candidates=[" + string.Join(",", cards.Select(c => c.Id.Entry + ":" + c.Rarity)) + "]");
        CardPickResult pickRarity = await PickCardAsync(player, cards);
        CardModel? chosen = pickRarity.Outcome == UiWaitOutcome.Completed ? pickRarity.Card : null;
        if (chosen != null)
        {
            await CardPileCmd.Add(chosen, PileType.Deck);
            Trace("REWARD extra round=" + round + " rarityCard chosen=" + chosen.Id.Entry + ":" + chosen.Rarity + " deck=" + PileType.Deck.GetPile(player).Cards.Count);
        }
        else
        {
            Trace("REWARD extra round=" + round + " rarityCard skipped");
        }
    }

    /// <summary>原版 CardFactory 生成指定稀有度三选一：直接复用原版工厂（含遗物等修改 hooks）。</summary>
    private static List<CardModel> RollRarityCardRewardCards(Player player, CardRarity rarity)
    {
        try
        {
            CardCreationOptions options = new CardCreationOptions(
                    new CardPoolModel[] { player.Character.CardPool },
                    CardCreationSource.Other,
                    CardRarityOddsType.Uniform,
                    c => c.Rarity == rarity)
                .WithFlags(CardCreationFlags.NoUpgradeRoll | CardCreationFlags.NoRarityModification);
            return CardFactory.CreateForReward(player, 3, options).Select(c => c.Card).ToList();
        }
        catch (Exception ex)
        {
            Trace("RARITY-CARD-ROLL-ERROR rarity=" + rarity + " " + ex.GetType().Name + ": " + ex.Message);
            return new List<CardModel>();
        }
    }

    /// <summary>第 4 轮额外奖励：获得一个遗物（个人遗物优先，BuildRelicCandidates(player,1)；不足时用共享池合法遗物补足）。</summary>
    private static async Task GrantSingleRelicAsync(Player player, int round)
    {
        List<RelicModel> candidates = BuildRelicCandidates(player, 1);
        if (candidates.Count == 0)
        {
            Trace("REWARD extra round=" + round + " singleRelic: no candidates");
            return;
        }
        RelicModel chosen = candidates[0];
        try
        {
            RelicModel obtained = await RelicCmd.Obtain(chosen.ToMutable(), player);
            Trace("REWARD extra round=" + round + " singleRelic obtained=" + obtained.Id.Entry + " owned=[" + string.Join(",", player.Relics.Select(r => r.Id.Entry)) + "]");
        }
        catch (Exception ex)
        {
            Trace("SINGLE-RELIC-OBTAIN-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    /// <summary>第 4 轮额外奖励：删除一张卡牌（原版牌组删牌选择界面）。</summary>
    private static async Task GrantRemoveCardAsync(Player player, int round)
    {
        IDisposable? scope = PushTestSelector(player);
        try
        {
            CardSelectorPrefs prefs = new(CardSelectorPrefs.RemoveSelectionPrompt, 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true,
            };
            List<CardModel> selection = (await CardSelectCmd.FromDeckForRemoval(player, prefs)).ToList();
            if (selection.Count == 0)
            {
                Trace("REWARD extra round=" + round + " removeCard skipped");
                return;
            }
            foreach (CardModel card in selection)
            {
                await CardPileCmd.RemoveFromDeck(card);
                Trace("REWARD extra round=" + round + " removeCard removed=" + card.Id.Entry + " deck=" + PileType.Deck.GetPile(player).Cards.Count);
            }
        }
        catch (Exception ex)
        {
            Trace("REMOVE-CARD-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        finally
        {
            try
            {
                scope?.Dispose();
            }
            catch
            {
            }
        }
    }

    private static IDisposable? PushTestSelector(Player player)
    {
        if (!UseTestSelectors)
        {
            return null;
        }
        try
        {
            return RunManager.Instance.CardSelectorStack.PushSelector(player, new TrialCardSelector());
        }
        catch (Exception ex)
        {
            Trace("SELECTOR-PUSH-ERROR " + ex.Message);
            return null;
        }
    }

    /// <summary>监听真实 UI 节点的生命周期：节点被销毁/移出树或流程代际变化时通知等待方（与原版节点自身的 TCS 取消互为兜底）。</summary>
    private static async Task WatchNodeLifecycleAsync(Node node, int generation, Func<bool> isDone, Action interrupt)
    {
        try
        {
            SceneTree? tree = node.IsInsideTree() ? node.GetTree() : null;
            while (tree != null && !isDone())
            {
                if (generation != _flowGeneration)
                {
                    interrupt();
                    return;
                }
                if (!GodotObject.IsInstanceValid(node) || !node.IsInsideTree())
                {
                    interrupt();
                    return;
                }
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            }
        }
        catch
        {
            interrupt();
        }
    }

    /// <summary>
    /// 三选一卡牌奖励：原版选牌界面（NChooseACardSelectionScreen，可跳过）。
    ///  · UseTestSelectors：走原版 CardSelectCmd，由 ICardSelector 测试选择器等待 `artoria trial pick`（保留测试模式）；
    ///  · 正常游戏：真实原版选牌屏，支持原版点击与 `artoria trial pick` 驱动的原版 SelectHolder/Overlay 生命周期；
    ///  · 创建失败 → Unavailable（调用方跳过该奖励，不挂起）；节点被销毁/取消 → 同代重试一次，仍失败 → Unavailable；
    ///  · run 切换/读档/recover（代际变化）→ Interrupted，旧流程中止。
    /// </summary>
    private static async Task<CardPickResult> PickCardAsync(Player player, List<CardModel> cards)
    {
        if (UseTestSelectors)
        {
            int selectorGen = _flowGeneration;
            IDisposable? scope = PushTestSelector(player);
            try
            {
                BlockingPlayerChoiceContext ctx = new();
                CardModel? chosen = await CardSelectCmd.FromChooseACardScreen(ctx, cards, player, canSkip: true);
                if (selectorGen != _flowGeneration)
                {
                    // run 切换/读档/recover 重置：旧选择链必须中止，不能把“被中断”误当作玩家跳过而写回新代奖励记录。
                    Trace("PICK-CARD selector interrupted by generation change");
                    return new CardPickResult(UiWaitOutcome.Interrupted, null);
                }
                PendingCardPick? sp = _pendingCardPick;
                UiWaitOutcome outcome = UiWaitOutcome.Completed;
                if (chosen == null && sp != null && (sp.LastOutcome != UiWaitOutcome.Completed || sp.CancelledByLifecycle))
                {
                    outcome = sp.CancelledByLifecycle || sp.LastOutcome == UiWaitOutcome.Interrupted
                        ? UiWaitOutcome.Interrupted
                        : UiWaitOutcome.Unavailable;
                }
                if (sp != null && ReferenceEquals(_pendingCardPick, sp))
                {
                    _pendingCardPick = null;
                }
                if (outcome != UiWaitOutcome.Completed)
                {
                    Trace("PICK-CARD selector outcome=" + outcome);
                    return new CardPickResult(outcome, null);
                }
                Trace("PICK-CARD selector selected=" + (chosen?.Id.Entry ?? "none"));
                return new CardPickResult(UiWaitOutcome.Completed, chosen);
            }
            catch (Exception ex)
            {
                PendingCardPick? sp = _pendingCardPick;
                bool interrupted = ex is OperationCanceledException || (sp != null && sp.CancelledByLifecycle) || (sp != null && sp.Generation != _flowGeneration);
                if (sp != null && ReferenceEquals(_pendingCardPick, sp))
                {
                    _pendingCardPick = null;
                }
                Trace("PICK-CARD-ERROR " + ex.GetType().Name + ": " + ex.Message);
                return new CardPickResult(interrupted ? UiWaitOutcome.Interrupted : UiWaitOutcome.Unavailable, null);
            }
            finally
            {
                try
                {
                    scope?.Dispose();
                }
                catch
                {
                }
            }
        }
        if (TestMode.IsOn)
        {
            // 保留既有 TestMode 语义：未打开 UseTestSelectors 时原版选牌屏为空，卡牌奖励直接跳过（不挂起）。
            Trace("CARD-SCREEN skipped (TestMode without selector)");
            return new CardPickResult(UiWaitOutcome.Completed, null);
        }
        for (int attempt = 0; attempt < 2; attempt++)
        {
            PendingCardPick pending = new() { Options = cards, Generation = _flowGeneration };
            _pendingCardPick = pending;
            NChooseACardSelectionScreen? screen = null;
            if (_debugUiFault == "card-create")
            {
                Trace("CARD-SCREEN injected-failure");
            }
            else
            {
                try
                {
                    screen = NChooseACardSelectionScreen.ShowScreen(cards, canSkip: true);
                }
                catch (Exception ex)
                {
                    Trace("CARD-SCREEN-SHOW-ERROR " + ex.GetType().Name + ": " + ex.Message);
                }
            }
            if (screen == null)
            {
                if (ReferenceEquals(_pendingCardPick, pending))
                {
                    _pendingCardPick = null;
                }
                Trace("CARD-SCREEN null (show failed) attempt=" + attempt);
                if (attempt == 0)
                {
                    await Task.Delay(120);
                    continue;
                }
                return new CardPickResult(UiWaitOutcome.Unavailable, null);
            }
            pending.Screen = screen;
            Trace("CARD-SCREEN shown count=" + cards.Count + " overlays=" + (NOverlayStack.Instance?.ScreenCount ?? -1));
            try
            {
                Task<IEnumerable<CardModel>> ui = screen.CardsSelected();
                _ = ui.ContinueWith(t =>
                {
                    try
                    {
                        if (t.IsCompletedSuccessfully)
                        {
                            pending.Tcs.TrySetResult(new CardPickResult(UiWaitOutcome.Completed, t.Result?.FirstOrDefault()));
                        }
                        else if (t.IsCanceled)
                        {
                            pending.CancelledByLifecycle = true;
                            Trace("CARD-SCREEN canceled (node exited) → Interrupted");
                            pending.Tcs.TrySetResult(new CardPickResult(UiWaitOutcome.Interrupted, null));
                        }
                        else
                        {
                            string msg = t.Exception?.GetBaseException().Message ?? "unknown";
                            Trace("CARD-SCREEN-TASK-ERROR " + msg);
                            pending.Tcs.TrySetResult(new CardPickResult(UiWaitOutcome.Unavailable, null));
                        }
                    }
                    catch (Exception ex)
                    {
                        Trace("CARD-SCREEN-CONTINUATION-ERROR " + ex.GetType().Name + ": " + ex.Message);
                        pending.Tcs.TrySetResult(new CardPickResult(UiWaitOutcome.Unavailable, null));
                    }
                }, TaskContinuationOptions.ExecuteSynchronously);
                _ = WatchNodeLifecycleAsync(screen, pending.Generation, () => pending.Tcs.Task.IsCompleted, () =>
                {
                    pending.CancelledByLifecycle = true;
                    pending.Tcs.TrySetResult(new CardPickResult(UiWaitOutcome.Interrupted, null));
                });
            }
            catch (Exception ex)
            {
                Trace("CARD-SCREEN-AWAIT-ERROR " + ex.GetType().Name + ": " + ex.Message);
                pending.Tcs.TrySetResult(new CardPickResult(UiWaitOutcome.Unavailable, null));
            }
            CardPickResult r = await pending.Tcs.Task;
            if (ReferenceEquals(_pendingCardPick, pending))
            {
                _pendingCardPick = null;
            }
            if (r.Outcome != UiWaitOutcome.Completed)
            {
                CloseOverlayScreen(screen);
            }
            if (r.Outcome == UiWaitOutcome.Interrupted)
            {
                if (pending.Generation != _flowGeneration)
                {
                    Trace("CARD-SCREEN interrupted by generation change");
                    return r;
                }
                if (attempt == 0)
                {
                    await Task.Delay(120);
                    continue;
                }
                return new CardPickResult(UiWaitOutcome.Unavailable, null);
            }
            if (r.Outcome == UiWaitOutcome.Unavailable)
            {
                if (attempt == 0)
                {
                    await Task.Delay(120);
                    continue;
                }
                return r;
            }
            Trace("CARD-SCREEN selected=" + (r.Card?.Id.Entry ?? "none"));
            return r;
        }
        return new CardPickResult(UiWaitOutcome.Unavailable, null);
    }

    /// <summary>强化奖励：原版牌组升级选择界面（CardSelectCmd.FromDeckForUpgrade）。</summary>
    private static async Task GrantUpgradeAsync(Player player)
    {
        IDisposable? scope = PushTestSelector(player);
        try
        {
            CardSelectorPrefs prefs = new(CardSelectorPrefs.UpgradeSelectionPrompt, 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true,
            };
            IEnumerable<CardModel> selection = await CardSelectCmd.FromDeckForUpgrade(player, prefs);
            if (selection == null || !selection.Any())
            {
                Trace("REWARD upgrade skipped");
                return;
            }
            foreach (CardModel card in selection)
            {
                CardCmd.Upgrade(card, CardPreviewStyle.None);
                Trace("REWARD upgrade card=" + card.Id.Entry + " level=" + card.CurrentUpgradeLevel);
            }
        }
        catch (Exception ex)
        {
            Trace("UPGRADE-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        finally
        {
            try
            {
                scope?.Dispose();
            }
            catch
            {
            }
        }
    }

    /// <summary>
    /// 个人遗物优先的三选一候选：
    ///  1) 先取当前角色专属遗物池（ArtoriaRelicPool）中未持有、当前合法可获得的遗物（排除 Starter 与已持有）；
    ///  2) 不足三个时，用普通共享池（SharedRelicPool）中同样合法的遗物补足；
    ///  3) 选项不重复、不出现已持有遗物、不把其他角色专属遗物放入个人池、不改任何遗物稀有度。
    /// </summary>
    public static List<RelicModel> BuildRelicCandidates(Player player, int count = 3)
    {
        IRunState run = player.RunState;
        HashSet<ModelId> owned = player.Relics.Select(r => r.Id).ToHashSet();
        List<RelicModel> picked = new();

        bool Legal(RelicModel r)
            => r != null
               && !owned.Contains(r.Id)
               && (r.Rarity == RelicRarity.Common || r.Rarity == RelicRarity.Uncommon || r.Rarity == RelicRarity.Rare || r.Rarity == RelicRarity.Shop)
               && r.IsAllowed(run);

        try
        {
            RelicPoolModel personalPool = player.Character.RelicPool;
            List<RelicModel> personal = personalPool.GetUnlockedRelics(player.UnlockState)
                .Where(Legal)
                .GroupBy(r => r.Id)
                .Select(g => g.First())
                .ToList();
            Shuffle(personal, player);
            foreach (RelicModel r in personal)
            {
                if (picked.Count >= count)
                {
                    break;
                }
                picked.Add(r);
            }
            Trace("RELIC-CAND personalPool=" + personalPool.GetType().Name + " legal=" + personal.Count + " picked=" + picked.Count);
        }
        catch (Exception ex)
        {
            Trace("RELIC-CAND-PERSONAL-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }

        if (picked.Count < count)
        {
            try
            {
                RelicPoolModel sharedPool = ModelDb.RelicPool<SharedRelicPool>();
                List<RelicModel> normal = sharedPool.GetUnlockedRelics(player.UnlockState)
                    .Where(Legal)
                    .Where(r => !picked.Any(p => p.Id == r.Id))
                    .GroupBy(r => r.Id)
                    .Select(g => g.First())
                    .ToList();
                Shuffle(normal, player);
                foreach (RelicModel r in normal)
                {
                    if (picked.Count >= count)
                    {
                        break;
                    }
                    picked.Add(r);
                }
                Trace("RELIC-CAND shared legal=" + normal.Count + " picked=" + picked.Count);
            }
            catch (Exception ex)
            {
                Trace("RELIC-CAND-SHARED-ERROR " + ex.GetType().Name + ": " + ex.Message);
            }
        }
        return picked;
    }

    private static void Shuffle<T>(List<T> list, Player player)
    {
        try
        {
            Rng rng = player.PlayerRng.Rewards;
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.NextInt(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
        catch
        {
            // 没有可用 RNG 时保持原顺序（仍是合法候选）。
        }
    }

    private static async Task GrantRelicAsync(Player player, int round)
    {
        List<RelicModel> candidates = BuildRelicCandidates(player, 3);
        if (candidates.Count == 0)
        {
            Trace("REWARD relic: no candidates round=" + round);
            return;
        }
        RelicPickResult relicPick = await PickRelicAsync(player, candidates);
        RelicModel? chosen = relicPick.Outcome == UiWaitOutcome.Completed ? relicPick.Relic : null;
        if (chosen == null)
        {
            Trace("REWARD relic skipped round=" + round);
            return;
        }
        try
        {
            RelicModel obtained = await RelicCmd.Obtain(chosen.ToMutable(), player);
            Trace("REWARD relic round=" + round + " obtained=" + obtained.Id.Entry + " owned=[" + string.Join(",", player.Relics.Select(r => r.Id.Entry)) + "]");
        }
        catch (Exception ex)
        {
            Trace("RELIC-OBTAIN-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    /// <summary>
    /// 原版遗物三选一界面（NChooseARelicSelection）；测试由 `artoria trial pick` 驱动（走原版 SelectHolder）。
    ///  · TestMode：保留既有约定（UI 恒为 null），等待 `artoria trial pick` 命令完成挂起的 TCS；
    ///  · 正常游戏：UI 创建失败/ShowScreen 返回 null 或抛异常 → 至多重试一次后返回 Unavailable（调用方把遗物奖励标 skipped，不发放、不挂起）；
    ///  · 成功/异常/取消（节点退出 _ExitTree → SetCanceled）全部得到处理；节点被销毁/移除但 run 未切换 → 重试重建一次，仍失败 → Unavailable；
    ///  · run 切换/读档/recover（代际变化）→ Interrupted，旧流程中止。
    /// </summary>
    private static async Task<RelicPickResult> PickRelicAsync(Player player, List<RelicModel> candidates)
    {
        if (TestMode.IsOn)
        {
            PendingRelicPick pendingTm = new() { Candidates = candidates, Generation = _flowGeneration };
            _pendingRelicPick = pendingTm;
            _pendingRelicScreen = null;
            Trace("RELIC-UI testmode-wait candidates=" + candidates.Count);
            try
            {
                return await pendingTm.Tcs.Task;
            }
            finally
            {
                if (ReferenceEquals(_pendingRelicPick, pendingTm))
                {
                    _pendingRelicPick = null;
                    _pendingRelicScreen = null;
                }
            }
        }
        for (int attempt = 0; attempt < 2; attempt++)
        {
            PendingRelicPick pending = new() { Candidates = candidates, Generation = _flowGeneration };
            _pendingRelicPick = pending;
            _pendingRelicScreen = null;
            NChooseARelicSelection? screen = null;
            if (_debugUiFault == "relic-create")
            {
                Trace("RELIC-UI injected-failure");
            }
            else
            {
                try
                {
                    screen = NChooseARelicSelection.ShowScreen(candidates);
                }
                catch (Exception ex)
                {
                    Trace("RELIC-UI-ERROR " + ex.GetType().Name + ": " + ex.Message);
                }
            }
            if (screen == null)
            {
                if (ReferenceEquals(_pendingRelicPick, pending))
                {
                    _pendingRelicPick = null;
                    _pendingRelicScreen = null;
                }
                Trace("RELIC-UI-UNAVAILABLE create-failed attempt=" + attempt);
                if (attempt == 0)
                {
                    await Task.Delay(120);
                    continue;
                }
                return new RelicPickResult(UiWaitOutcome.Unavailable, null);
            }
            pending.Screen = screen;
            _pendingRelicScreen = screen;
            try
            {
                Task<IEnumerable<RelicModel>> ui = screen.RelicsSelected();
                _ = ui.ContinueWith(t =>
                {
                    try
                    {
                        if (t.IsCompletedSuccessfully)
                        {
                            pending.Tcs.TrySetResult(new RelicPickResult(UiWaitOutcome.Completed, t.Result?.FirstOrDefault()));
                        }
                        else if (t.IsCanceled)
                        {
                            pending.CancelledByLifecycle = true;
                            Trace("RELIC-UI canceled (node exited) → Interrupted");
                            pending.Tcs.TrySetResult(new RelicPickResult(UiWaitOutcome.Interrupted, null));
                        }
                        else
                        {
                            string msg = t.Exception?.GetBaseException().Message ?? "unknown";
                            Trace("RELIC-UI-TASK-ERROR " + msg);
                            pending.Tcs.TrySetResult(new RelicPickResult(UiWaitOutcome.Unavailable, null));
                        }
                    }
                    catch (Exception ex)
                    {
                        Trace("RELIC-UI-CONTINUATION-ERROR " + ex.GetType().Name + ": " + ex.Message);
                        pending.Tcs.TrySetResult(new RelicPickResult(UiWaitOutcome.Unavailable, null));
                    }
                }, TaskContinuationOptions.ExecuteSynchronously);
                _ = WatchNodeLifecycleAsync(screen, pending.Generation, () => pending.Tcs.Task.IsCompleted, () =>
                {
                    pending.CancelledByLifecycle = true;
                    pending.Tcs.TrySetResult(new RelicPickResult(UiWaitOutcome.Interrupted, null));
                });
            }
            catch (Exception ex)
            {
                Trace("RELIC-UI-AWAIT-ERROR " + ex.GetType().Name + ": " + ex.Message);
                pending.Tcs.TrySetResult(new RelicPickResult(UiWaitOutcome.Unavailable, null));
            }
            RelicPickResult r = await pending.Tcs.Task;
            if (ReferenceEquals(_pendingRelicPick, pending))
            {
                _pendingRelicPick = null;
                _pendingRelicScreen = null;
            }
            if (r.Outcome != UiWaitOutcome.Completed)
            {
                CloseOverlayScreen(screen);
            }
            if (r.Outcome == UiWaitOutcome.Interrupted)
            {
                if (pending.Generation != _flowGeneration)
                {
                    Trace("RELIC-UI interrupted by generation change");
                    return r;
                }
                if (attempt == 0)
                {
                    await Task.Delay(120);
                    continue;
                }
                Trace("RELIC-UI-LIFECYCLE-EXHAUSTED → Unavailable");
                return new RelicPickResult(UiWaitOutcome.Unavailable, null);
            }
            if (r.Outcome == UiWaitOutcome.Unavailable)
            {
                if (attempt == 0)
                {
                    await Task.Delay(120);
                    continue;
                }
                return r;
            }
            Trace("RELIC-UI selected=" + (r.Relic?.Id.Entry ?? "none"));
            return r;
        }
        return new RelicPickResult(UiWaitOutcome.Unavailable, null);
    }

    /// <summary>
    /// 返回地图：优先走原版 ProceedFromTerminalRewardsScreenAsync（正常战斗/试炼结束后的结算屏之后）。
    /// 异常时按层级兜底：先按原版生命周期清掉本模组残留弹窗/失效模态，再 Proceed() 直接打开地图；
    /// 仍失败则 EnterRoom(new MapRoom()) 强制切换房间——保证奖励流程异常后不会留下无法操作的战斗结束界面。
    /// </summary>
    private static async Task ReturnToMapAsync()
    {
        try
        {
            await RunManager.Instance.ProceedFromTerminalRewardsScreenAsync();
            Trace("RETURN-MAP ok");
            return;
        }
        catch (Exception ex)
        {
            Trace("RETURN-MAP-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        try
        {
            // 清理本模组仍挂起的弹窗（先 ClearIfOpen 再释放，遵循原版生命周期）；若没有挂起弹窗则只清理失效的 OpenModal。
            NGenericPopup? popup = _activePopup;
            if (popup != null)
            {
                _activePopup = null;
                ReleasePopupNode(popup);
            }
            else
            {
                ClearStaleModalIfNeeded("RETURN-MAP");
            }
        }
        catch (Exception ex)
        {
            Trace("RETURN-MAP-CLEAN-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        try
        {
            RunManager.Instance.Proceed();
            Trace("RETURN-MAP proceed-fallback");
            return;
        }
        catch (Exception ex)
        {
            Trace("RETURN-MAP-PROCEED-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        try
        {
            await RunManager.Instance.EnterRoom(new MapRoom());
            Trace("RETURN-MAP enter-room-fallback");
        }
        catch (Exception ex)
        {
            Trace("RETURN-MAP-ENTER-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    // ---------------- 失败保护（Hook.ShouldDie + ArtoriaCharacter.AfterPreventingDeath） ----------------

    /// <summary>
    /// 由 Hook.ShouldDie 的 Harmony postfix 调用：当原版与所有其它预防机制（例如阿瓦隆的合法复活）
    /// 都无法阻止死亡时，由圣杯试炼保护接管（返回 true 表示试炼保护成为 preventer）。
    /// </summary>
    public static bool ShouldSaveFromTrialDeath(IRunState? runState, Creature? creature, out AbstractModel? guard)
    {
        guard = null;
        try
        {
            if (runState == null || creature == null || !creature.IsPlayer || creature.Player == null)
            {
                return false;
            }
            Player player = creature.Player;
            if (!ReferenceEquals(player.RunState, runState))
            {
                return false;
            }
            Initialize();
            EnsureBound(runState);
            if (!IsArtoria(player) || !_state.Active || _state.Claiming)
            {
                return false;
            }
            if (_state.CurrentAct != ActKey(runState))
            {
                return false;
            }
            int round = _state.Round;
            if (round < 1 || round > GrailTrialConfig.RoundCount)
            {
                return false;
            }
            if (runState.CurrentRoom is not CombatRoom room || !IsTrialCombat(room))
            {
                return false;
            }
            if (!ReferenceEquals(player.Creature, creature))
            {
                return false;
            }
            guard = player.Character;
            return guard != null;
        }
        catch (Exception ex)
        {
            Trace("SHOULD-SAVE-ERROR " + ex.GetType().Name + ": " + ex.Message);
            return false;
        }
    }

    /// <summary>
    /// 由 ArtoriaCharacter.AfterPreventingDeath 调用（仅当上面所有正常死亡预防都失败、试炼保护成为 preventer 时才会到这里）：
    /// 第二阶段把失败结算做成可中断的状态机：
    ///   确认失败 -> 置「失败处理中」并保存（真正失败 +1 连败、选定失败台词、清空六轮进度）
    ///   -> 后台 DriveFailureAsync：逐项撤回奖励 -> 扣最大生命（不低于 1）-> 回满至新最大生命值
    ///   -> 保存最终失败状态（记录当前篝火坐标）-> 返回地图并显示失败台词与惩罚说明。
    /// 伤害/死亡调用链内不 await 弹窗或房间切换（只做状态切换与保存，随后立即返回），其余放到后台任务。
    /// 不触发普通游戏结束；失败不增加 ClaimedActs。
    /// </summary>
    public static async Task OnDeathPreventedAsync(Creature? creature)
    {
        try
        {
            if (creature == null || !creature.IsPlayer || creature.Player == null)
            {
                return;
            }
            Player player = creature.Player;
            IRunState run = player.RunState;
            Initialize();
            EnsureBound(run);
            if (!IsArtoria(player) || !_state.Active || _state.Claiming)
            {
                return;
            }
            if (_state.CurrentAct != ActKey(run))
            {
                return;
            }
            int round = Math.Clamp(_state.Round, 1, GrailTrialConfig.RoundCount);
            if (run.CurrentRoom is not CombatRoom room || !IsTrialCombat(room))
            {
                return;
            }
            if (_state.FailPhase == "processing" || _state.FailPhase == "notice")
            {
                return;
            }
            if (_deathSettled)
            {
                return;
            }
            _deathSettled = true;
            try
            {
                // 1) 真正触发试炼失败：连续失败 +1（阿瓦隆等正常复活不会走到这里），并选定失败台词（第 3 轮从前期/后期池随机）
                _state.ConsecutiveFailures += 1;
                _state.FailPhase = "processing";
                _state.FailRound = round;
                _state.FailLine = PickFailureLine(player, round, _state.ConsecutiveFailures);
                // 2) 六轮进度清零、本次挑战结束（不增加 ClaimedActs）；奖励记录保留给回滚用
                _state.Active = false;
                _state.Claiming = false;
                _state.Round = 0;
                _state.CompletedRounds = 0;
                _state.ClaimTarget = 0;
                _state.ClaimGrantedThrough = 0;
                _state.CurrentAct = "";
                _state.ExtraChoices = "";
                _state.FailedAt = CoordKey(run);
                // 死亡被阻止后当前生命可能为 0：先临时置 1 让玩家处于存活态（CardPileCmd.Add 等要求 IsDead=false），最终会回满。
                if (player.Creature.CurrentHp < 1)
                {
                    try
                    {
                        await CreatureCmd.SetCurrentHp(player.Creature, 1m);
                    }
                    catch (Exception ex)
                    {
                        Trace("FAILED-PRE-HP-ERROR " + ex.GetType().Name + ": " + ex.Message);
                    }
                }
                // 3) 「失败处理中」落盘：读档后凭 failphase=processing 继续回滚，不能绕过回滚开新挑战
                await SaveAsync();
                Trace($"FAILED-BEGIN round={round} streak={_state.ConsecutiveFailures} line=[{_state.FailLine}] hp={player.Creature.CurrentHp}/{player.Creature.MaxHp} failedAt={_state.FailedAt}");
                // 4) 回滚/扣最大生命/回满/提示放后台：不在伤害调用链内 await 弹窗或房间切换
                _ = TaskHelper.RunSafely(DriveFailureAsync(player));
            }
            finally
            {
                _deathSettled = false;
            }
        }
        catch (Exception ex)
        {
            Trace("FAILED-ERROR " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
        }
    }
}
