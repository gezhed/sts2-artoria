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
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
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
///   第一轮开始 → 每轮胜利后由 <see cref="OnRoundWonAsync"/> 接管原版战斗奖励流程：
///   - 第一至第五轮：显示「第 X / 6 轮挑战胜利！」+ 当前累计待领取奖励 + 继续挑战 / 放弃挑战领取奖励；
///   - 选择继续：启动下一轮（敌人更强）；选择放弃：按已完成轮次依次发放待领取奖励并结束；
///   - 第六轮胜利：自动完成，先发放第一至第五轮奖励，再进入最终遗物三选一。
/// 奖励：只由「已完成轮次」推导（不提前发放）；金币 25 + 50 分两轮发放、卡牌三选一、强化一次、
///   遗物三选一（个人遗物池 ArtoriaRelicPool 优先，普通共享池补足）、最终遗物三选一。
/// 失败：由 Hook.ShouldDie + ArtoriaCharacter.AfterPreventingDeath 接管（仅在包括阿瓦隆复活在内的
///   所有正常死亡预防都无法阻止死亡时）：清空待领取奖励、按失败轮次一次性扣除最大生命值、
///   当前生命限制到新上限并至少保留 1 点、标记本篝火已失败、返回地图，不触发普通游戏结束。
/// 可用性：用 RunState.Act 的真实 Act 标识（ActModel.Id.Entry）记录「本幕已领取」；
///   每幕最多成功领取一次；失败不算领取，后续篝火可重新挑战；同一处篝火失败后不可再次开启。
/// 存档：状态字符串通过 BaseLib ExtendedSaveHandlers&lt;IRunState, SerializableRun&gt; 写入 run 级扩展存档
///   （save_dict_String 内的 grail_trial_state_v1 键），读档时由 BaseLib 的 Load 回调恢复。
/// </summary>
public static class GrailTrialManager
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

    private static TaskCompletionSource<bool>? _pendingDecision;
    private static TaskCompletionSource<bool>? _pendingNotice;
    private static TaskCompletionSource<bool>? _pendingExtra;
    private static NGenericPopup? _activePopup;
    private static PendingCardPick? _pendingCardPick;
    private static PendingRelicPick? _pendingRelicPick;
    private static NChooseARelicSelection? _pendingRelicScreen;

    private static bool _claimInProgress;
    private static bool _deathSettled;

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

        public string Serialize()
        {
            return string.Join(";",
                "v=1",
                "active=" + (Active ? "1" : "0"),
                "round=" + Round,
                "completed=" + CompletedRounds,
                "act=" + Sanitize(CurrentAct),
                "claimed=" + Sanitize(ClaimedActs),
                "failed=" + Sanitize(FailedAt),
                "claiming=" + (Claiming ? "1" : "0"),
                "target=" + ClaimTarget,
                "granted=" + ClaimGrantedThrough,
                "extras=" + Sanitize(ExtraChoices));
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
        public TaskCompletionSource<IEnumerable<CardModel>> Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class PendingRelicPick
    {
        public List<RelicModel> Candidates = new();
        public TaskCompletionSource<RelicModel?> Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class TrialCardSelector : ICardSelector
    {
        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            PendingCardPick pending = new() { Options = options.ToList() };
            _pendingCardPick = pending;
            Trace($"CARD-SELECT pending count={pending.Options.Count} min={minSelect} max={maxSelect}");
            return pending.Tcs.Task;
        }

        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> alternatives)
            => default;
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
            _bound = run;
            _state = new GrailTrialState();
            _pendingDecision = null;
            _pendingNotice = null;
            _pendingCardPick = null;
            _pendingRelicPick = null;
            _pendingRelicScreen = null;
            _claimInProgress = false;
            _deathSettled = false;
        }
    }

    private static string GetSave(IRunState run)
    {
        Initialize();
        EnsureBound(run);
        return _state.Serialize();
    }

    private static void SetSave(IRunState run, string? value)
    {
        Initialize();
        _bound = run;
        _state = GrailTrialState.Deserialize(value);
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
    }

    private static async Task SaveAsync()
    {
        try
        {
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
                    "六轮连续挑战。每轮胜利后可选择继续或领取奖励；失败则失去未领取的奖励。",
                ["OPTION_GRAIL_TRIAL.descriptionDisabled"] =
                    "本次篝火无法再次进行圣杯试炼。",
            });
            LocTable? game = LocManager.Instance.GetTable(TableGame);
            game?.MergeWith(new Dictionary<string, string>
            {
                ["GRAIL_TRIAL_HEADER"] = "圣杯试炼",
                ["GRAIL_TRIAL_OK"] = "确认",
                ["GRAIL_TRIAL_START"] = "开始挑战",
                ["GRAIL_TRIAL_CONTINUE"] = "继续挑战",
                ["GRAIL_TRIAL_CLAIM"] = "放弃挑战，领取奖励",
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
            lines.Add($"  {r}. 基础：{GrailTrialConfig.BaseRewardDescription(r)}；额外：{GrailTrialConfig.ExtraRewardDescription(r)}");
        }
        return string.Join("\n", lines);
    }

    public static string VictoryText(int round)
    {
        round = Math.Clamp(round, 1, GrailTrialConfig.RoundCount);
        StringBuilder sb = new();
        sb.Append($"第 {round} / {GrailTrialConfig.RoundCount} 轮胜利。\n\n本轮奖励：\n");
        sb.Append($"  基础：{GrailTrialConfig.BaseRewardDescription(round)}\n");
        sb.Append($"  额外：{GrailTrialConfig.ExtraRewardDescription(round)}");
        if (round < GrailTrialConfig.RoundCount)
        {
            sb.Append("\n\n继续挑战下一轮，或结束试炼并领取已获得的奖励。");
        }
        return sb.ToString();
    }

    public static string FinalVictoryText()
        => "圣杯试炼完成。你已通过六轮考验，请领取全部奖励并选择一件最终遗物。";

    public static string FailureText(int round, int penalty)
        => $"圣杯试炼失败。失去 {penalty} 点最大生命值，所有未领取奖励已作废。";

    // ---------------- 弹窗 / 测试驱动 ----------------

    private static void CleanupPopup()
    {
        NGenericPopup? popup = _activePopup;
        _activePopup = null;
        if (popup != null)
        {
            try
            {
                if (Godot.GodotObject.IsInstanceValid(popup))
                {
                    popup.QueueFree();
                }
            }
            catch
            {
            }
        }
    }

    /// <summary>显示一条确认提示（原版 NGenericPopup）。无可用 UI（TestMode）时不等待；由 `artoria trial ok` 或点击确认完成。</summary>
    public static async Task ShowNoticeAsync(string text)
    {
        TaskCompletionSource<bool> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingNotice = tcs;
        try
        {
            NGenericPopup? popup = null;
            try
            {
                popup = NGenericPopup.Create();
            }
            catch (Exception ex)
            {
                Trace("NOTICE-UI-ERROR " + ex.Message);
            }
            if (popup != null && NModalContainer.Instance != null)
            {
                _activePopup = popup;
                NModalContainer.Instance.Add(popup);
                Task<bool> ui = popup.WaitForConfirmation(
                    DynamicText(KeyDynamicNotice, text),
                    new LocString(TableGame, "GRAIL_TRIAL_HEADER"),
                    null,
                    new LocString(TableGame, "GRAIL_TRIAL_OK"));
                _ = ui.ContinueWith(t =>
                {
                    try
                    {
                        if (t.IsCompletedSuccessfully)
                        {
                            tcs.TrySetResult(true);
                        }
                    }
                    catch
                    {
                    }
                });
                await tcs.Task;
            }
        }
        finally
        {
            _pendingNotice = null;
            _activePopup = null;
        }
    }

    /// <summary>显示本轮胜利选择（原版 NGenericPopup：否=继续挑战，是=放弃挑战并领取奖励）。</summary>
    public static async Task<bool> AskContinueOrClaimAsync(int round)
    {
        TaskCompletionSource<bool> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingDecision = tcs;
        try
        {
            NGenericPopup? popup = null;
            try
            {
                popup = NGenericPopup.Create();
            }
            catch (Exception ex)
            {
                Trace("DECISION-UI-ERROR " + ex.Message);
            }
            if (popup != null && NModalContainer.Instance != null)
            {
                _activePopup = popup;
                NModalContainer.Instance.Add(popup);
                Task<bool> ui = popup.WaitForConfirmation(
                    DynamicText(KeyDynamicDecision, VictoryText(round)),
                    new LocString(TableGame, "GRAIL_TRIAL_HEADER"),
                    new LocString(TableGame, "GRAIL_TRIAL_CONTINUE"),
                    new LocString(TableGame, "GRAIL_TRIAL_CLAIM"));
                _ = ui.ContinueWith(t =>
                {
                    try
                    {
                        if (t.IsCompletedSuccessfully)
                        {
                            tcs.TrySetResult(t.Result);
                        }
                    }
                    catch
                    {
                    }
                });
                Trace("DECISION-UI shown round=" + round);
            }
            return await tcs.Task;
        }
        finally
        {
            if (ReferenceEquals(_pendingDecision, tcs))
            {
                _pendingDecision = null;
                _activePopup = null;
            }
        }
    }

    /// <summary>第 1、2 轮额外奖励二选一：强化卡牌（no 按钮，false）或恢复生命（yes 按钮，true）。</summary>
    public static async Task<bool> AskHealOrUpgradeAsync(int round)
    {
        TaskCompletionSource<bool> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingExtra = tcs;
        try
        {
            NGenericPopup? popup = null;
            try
            {
                popup = NGenericPopup.Create();
            }
            catch (Exception ex)
            {
                Trace("EXTRA-UI-ERROR " + ex.Message);
            }
            if (popup != null && NModalContainer.Instance != null)
            {
                _activePopup = popup;
                NModalContainer.Instance.Add(popup);
                string text = $"第 {round} 轮额外奖励（二选一）：\n\n恢复生命：恢复相当于最大生命值 30% 的生命（受原版篝火回血加成影响）。\n强化卡牌：选择一张牌组中的卡牌进行一次强化。";
                Task<bool> ui = popup.WaitForConfirmation(
                    DynamicText(KeyDynamicExtra, text),
                    new LocString(TableGame, "GRAIL_TRIAL_HEADER"),
                    new LocString(TableGame, "GRAIL_TRIAL_UPGRADE"),
                    new LocString(TableGame, "GRAIL_TRIAL_HEAL"));
                _ = ui.ContinueWith(t =>
                {
                    try
                    {
                        if (t.IsCompletedSuccessfully)
                        {
                            tcs.TrySetResult(t.Result);
                        }
                    }
                    catch
                    {
                    }
                });
                Trace("EXTRA-UI shown round=" + round);
            }
            return await tcs.Task;
        }
        finally
        {
            if (ReferenceEquals(_pendingExtra, tcs))
            {
                _pendingExtra = null;
                _activePopup = null;
            }
        }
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

    /// <summary>测试命令：完成当前胜利选择。true = 放弃挑战并领取奖励；false = 继续挑战。</summary>
    public static bool TryCompleteDecision(bool claim)
    {
        NGenericPopup? popup = _activePopup;
        if (popup != null && PressPopupButton(popup, claim ? "OnYesButtonPressed" : "OnNoButtonPressed"))
        {
            return true;
        }
        TaskCompletionSource<bool>? t = _pendingDecision;
        if (t == null)
        {
            return false;
        }
        return t.TrySetResult(claim);
    }

    public static bool TryCompleteNotice()
    {
        NGenericPopup? popup = _activePopup;
        if (popup != null && PressPopupButton(popup, "OnYesButtonPressed"))
        {
            return true;
        }
        TaskCompletionSource<bool>? t = _pendingNotice;
        if (t == null)
        {
            return false;
        }
        return t.TrySetResult(true);
    }

    /// <summary>测试命令：完成第 1、2 轮额外奖励的二选一。true = 恢复生命（弹窗 yes 按钮）；false = 强化卡牌（弹窗 no 按钮）。</summary>
    public static bool TryCompleteExtraChoice(bool heal)
    {
        NGenericPopup? popup = _activePopup;
        if (popup != null && PressPopupButton(popup, heal ? "OnYesButtonPressed" : "OnNoButtonPressed"))
        {
            return true;
        }
        TaskCompletionSource<bool>? t = _pendingExtra;
        if (t == null)
        {
            return false;
        }
        return t.TrySetResult(heal);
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

    /// <summary>测试命令：在当前挂起的卡牌/遗物选择里选第 idx 项。</summary>
    public static bool TryPick(int idx)
    {
        PendingCardPick? card = _pendingCardPick;
        if (card != null)
        {
            if (idx < 0 || idx >= card.Options.Count)
            {
                return false;
            }
            _pendingCardPick = null;
            return card.Tcs.TrySetResult(new[] { card.Options[idx] });
        }
        PendingRelicPick? relic = _pendingRelicPick;
        if (relic != null)
        {
            if (idx < 0 || idx >= relic.Candidates.Count)
            {
                return false;
            }
            NChooseARelicSelection? screen = _pendingRelicScreen;
            bool invoked = false;
            if (screen != null)
            {
                try
                {
                    FieldInfo? rowField = typeof(NChooseARelicSelection).GetField("_relicRow", BindingFlags.Instance | BindingFlags.NonPublic);
                    Control? row = rowField?.GetValue(screen) as Control;
                    List<NRelicBasicHolder> holders = row?.GetChildren().OfType<NRelicBasicHolder>().ToList() ?? new List<NRelicBasicHolder>();
                    if (idx < holders.Count)
                    {
                        MethodInfo? select = typeof(NChooseARelicSelection).GetMethod("SelectHolder", BindingFlags.Instance | BindingFlags.NonPublic);
                        select?.Invoke(screen, new object[] { holders[idx] });
                        invoked = select != null;
                    }
                }
                catch (Exception ex)
                {
                    Trace("RELIC-PICK-REFLECT-ERROR " + ex.Message);
                }
            }
            if (!invoked)
            {
                try
                {
                    if (screen != null)
                    {
                        NOverlayStack.Instance?.Remove(screen);
                    }
                }
                catch
                {
                }
                relic.Tcs.TrySetResult(relic.Candidates[idx]);
            }
            else
            {
                // 屏幕的 TCS 在 SelectHolder 内同步完成，ContinueWith 会写入结果；这里再兜底一次（幂等）。
                relic.Tcs.TrySetResult(relic.Candidates[idx]);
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
        };
        Trace("SELECT start act=" + ActKey(run) + " coord=" + CoordKey(run));
        await ShowNoticeAsync("圣杯试炼开始。第 1 / 6 轮挑战即将开始。\n\n每轮胜利后可选择继续挑战，或结束试炼并领取已获得的奖励。");
        await SaveAsync();
        await LaunchRoundAsync(player, 1);
        return true;
    }

    /// <summary>读档后遗留的进行中挑战：若不在试炼战斗，则直接从记录的当前轮开始（不重置已完成轮次）。</summary>
    private static async Task ResumeActiveChallengeAsync(Player player)
    {
        IRunState run = player.RunState;
        EnsureBound(run);
        int round = Math.Clamp(_state.Round, 1, GrailTrialConfig.RoundCount);
        Trace("RESUME round=" + round + " completed=" + _state.CompletedRounds);
        await LaunchRoundAsync(player, round);
    }

    /// <summary>启动第 round 轮真实战斗（原版 CombatRoom + 当前幕原版遭遇）。</summary>
    private static async Task LaunchRoundAsync(Player player, int round)
    {
        IRunState run = player.RunState;
        EnsureBound(run);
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
        await SaveAsync();
    }

    // ---------------- 胜利结算（由 CombatRoom.OfferRoomEndRewards 的 Harmony Prefix 接管） ----------------

    public static async Task OnRoundWonAsync(CombatRoom room)
    {
        try
        {
            IRunState run = room.CombatState.RunState;
            Player? player = LocalContext.GetMe(run.Players);
            if (player == null)
            {
                Trace("WON no-local-player");
                return;
            }
            EnsureBound(run);
            int round = Math.Clamp(_state.Round, 1, GrailTrialConfig.RoundCount);
            _state.CompletedRounds = Math.Max(_state.CompletedRounds, round);
            Trace($"WON round={round} completed={_state.CompletedRounds} state={_state.Serialize()}");
            await SaveAsync();

            if (round >= GrailTrialConfig.RoundCount)
            {
                await ShowNoticeAsync(FinalVictoryText());
                await ClaimRewardsAsync(player, GrailTrialConfig.RoundCount);
                return;
            }

            bool claim = await AskContinueOrClaimAsync(round);
            Trace("DECISION claim=" + claim + " round=" + round);
            if (claim)
            {
                await ClaimRewardsAsync(player, round);
                return;
            }
            int next = round + 1;
            _state.Round = next;
            await SaveAsync();
            Trace("CONTINUE next=" + next);
            await LaunchRoundAsync(player, next);
        }
        catch (Exception ex)
        {
            Trace("WON-ERROR " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
        }
    }

    /// <summary>测试/恢复入口：若状态里记录着进行中的领奖（Claiming），继续发放剩余轮次。</summary>
    public static async Task<bool> ResumePendingClaimAsync(Player player)
    {
        IRunState run = player.RunState;
        EnsureBound(run);
        if (!_state.Claiming || _claimInProgress)
        {
            return false;
        }
        int target = _state.ClaimTarget > 0 ? _state.ClaimTarget : Math.Max(_state.CompletedRounds, 1);
        Trace("RESUME-CLAIM target=" + target + " granted=" + _state.ClaimGrantedThrough);
        await ClaimRewardsAsync(player, target);
        return true;
    }

    private static async Task ClaimRewardsAsync(Player player, int throughRound)
    {
        IRunState run = player.RunState;
        EnsureBound(run);
        if (_claimInProgress)
        {
            Trace("CLAIM skip (already in progress)");
            return;
        }
        _claimInProgress = true;
        try
        {
            _state.Claiming = true;
            _state.ClaimTarget = throughRound;
            if (_state.ClaimGrantedThrough < 0 || _state.ClaimGrantedThrough > throughRound)
            {
                _state.ClaimGrantedThrough = 0;
            }
            await SaveAsync();
            for (int r = _state.ClaimGrantedThrough + 1; r <= throughRound; r++)
            {
                Trace("CLAIM round=" + r + " extra=" + GrailTrialConfig.ExtraRewardForRound(r));
                await GrantRoundRewardAsync(player, r);
                _state.ClaimGrantedThrough = r;
                await SaveAsync();
                Trace("CLAIM granted through=" + r);
            }
            _state.ClaimedActs = AddClaimedAct(_state.ClaimedActs, ActKey(run));
            _state.Active = false;
            _state.Claiming = false;
            _state.Round = 0;
            _state.CompletedRounds = 0;
            _state.ClaimTarget = 0;
            _state.ClaimGrantedThrough = 0;
            _state.CurrentAct = "";
            await SaveAsync();
            Trace("CLAIM finished claimedActs=" + _state.ClaimedActs + " gold=" + player.Gold + " hp=" + player.Creature.CurrentHp + "/" + player.Creature.MaxHp);
        }
        catch (Exception ex)
        {
            Trace("CLAIM-ERROR " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
        }
        finally
        {
            _claimInProgress = false;
        }
        await ReturnToMapAsync();
    }

    private static async Task GrantRoundRewardAsync(Player player, int round)
    {
        GrailTrialConfig.ExtraRewardKind extra = GrailTrialConfig.ExtraRewardForRound(round);
        Trace($"REWARD round={round} baseTier={GrailTrialConfig.BaseRewardRoomType(round)} extra={extra}");
        await GrantBaseRewardsAsync(player, round);
        await GrantExtraRewardAsync(player, round, extra);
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
                        CardModel? chosen = await PickCardAsync(player, cards);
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
                bool heal = await AskHealOrUpgradeAsync(round);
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
        CardModel? chosen = await PickCardAsync(player, cards);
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

    /// <summary>三选一卡牌奖励：原版选牌界面（NChooseACardSelectionScreen，可跳过）。</summary>
    private static async Task<CardModel?> PickCardAsync(Player player, List<CardModel> cards)
    {
        IDisposable? scope = PushTestSelector(player);
        try
        {
            if (UseTestSelectors)
            {
                // 测试选择器路径：走原版 CardSelectCmd，但由 selector 替代 UI。
                BlockingPlayerChoiceContext ctx = new();
                return await CardSelectCmd.FromChooseACardScreen(ctx, cards, player, canSkip: true);
            }
            // 正式游玩（单人）：直接显示原版三选一选牌界面 NChooseACardSelectionScreen 并等待玩家选择。
            // 不走 PlayerChoiceSynchronizer（单人无需同步）；选择结果由屏幕的 CardsSelected() 返回。
            NChooseACardSelectionScreen? screen = null;
            if (!TestMode.IsOn)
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
                Trace("CARD-SCREEN null (TestMode or show failed)");
                return null;
            }
            Trace("CARD-SCREEN shown count=" + cards.Count + " overlays=" + (NOverlayStack.Instance?.ScreenCount ?? -1));
            IEnumerable<CardModel>? result = await screen.CardsSelected();
            CardModel? chosen = result?.FirstOrDefault();
            Trace("CARD-SCREEN selected=" + (chosen?.Id.Entry ?? "none"));
            return chosen;
        }
        catch (Exception ex)
        {
            string extra = "";
            try
            {
                extra = " overlays=" + (NOverlayStack.Instance?.ScreenCount ?? -1);
            }
            catch
            {
            }
            Trace("PICK-CARD-ERROR " + ex.GetType().Name + ": " + ex.Message + extra + "\n" + ex.StackTrace);
            return null;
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
        RelicModel? chosen = await PickRelicAsync(player, candidates);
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

    /// <summary>原版遗物三选一界面（NChooseARelicSelection）；测试由 `artoria trial pick` 驱动。</summary>
    private static async Task<RelicModel?> PickRelicAsync(Player player, List<RelicModel> candidates)
    {
        PendingRelicPick pending = new() { Candidates = candidates };
        _pendingRelicPick = pending;
        NChooseARelicSelection? screen = null;
        try
        {
            if (!TestMode.IsOn)
            {
                screen = NChooseARelicSelection.ShowScreen(candidates);
            }
        }
        catch (Exception ex)
        {
            Trace("RELIC-UI-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        if (screen != null)
        {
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
                            pending.Tcs.TrySetResult(t.Result?.FirstOrDefault());
                        }
                        else
                        {
                            pending.Tcs.TrySetResult(null);
                        }
                    }
                    catch
                    {
                    }
                });
            }
            catch (Exception ex)
            {
                Trace("RELIC-UI-AWAIT-ERROR " + ex.Message);
            }
        }
        try
        {
            return await pending.Tcs.Task;
        }
        finally
        {
            if (ReferenceEquals(_pendingRelicPick, pending))
            {
                _pendingRelicPick = null;
                _pendingRelicScreen = null;
            }
        }
    }

    private static async Task ReturnToMapAsync()
    {
        try
        {
            await RunManager.Instance.ProceedFromTerminalRewardsScreenAsync();
        }
        catch (Exception ex)
        {
            Trace("RETURN-MAP-ERROR " + ex.GetType().Name + ": " + ex.Message);
            try
            {
                RunManager.Instance.Proceed();
            }
            catch
            {
            }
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
    /// 由 ArtoriaCharacter.AfterPreventingDeath 调用（仅当上面的试炼保护成为 preventer 时才会到这里）：
    /// 执行失败结算——清空待领取奖励、按失败轮次扣除最大生命值（不低于最小值）、当前生命限制并至少 1 点、
    /// 标记当前篝火已尝试失败（不标记本幕已领取）、返回地图、显示失败提示。不触发普通游戏结束。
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
            if (_deathSettled)
            {
                return;
            }
            _deathSettled = true;
            try
            {
                int penalty = GrailTrialConfig.MaxHpPenaltyForRound(round);
                int oldMax = creature.MaxHp;
                int oldHp = creature.CurrentHp;
                string failedAt = CoordKey(run);

                // 1) 清空本次挑战的所有待领取奖励（已完成轮次 / 当前轮 / 领奖进度），标记当前篝火已失败（不标记本幕已领取）。
                _state.Active = false;
                _state.Claiming = false;
                _state.Round = 0;
                _state.CompletedRounds = 0;
                _state.ClaimTarget = 0;
                _state.ClaimGrantedThrough = 0;
                _state.CurrentAct = "";
                _state.ExtraChoices = "";
                _state.FailedAt = failedAt;

                // 2) 扣除对应最大生命值（一次性，按失败轮次；最低不低于游戏允许的最小值 1）。
                // 直接 SetMaxHp 而不用 CreatureCmd.LoseMaxHp：后者在“新上限低于当前生命”时会先结算一次伤害；
                // 此刻玩家生命为 0 且试炼状态已清空，额外伤害会再次进入死亡流程（可能误触普通游戏结束）。
                int targetMaxHp = Math.Max(GrailTrialConfig.MinMaxHp, oldMax - penalty);
                try
                {
                    await CreatureCmd.SetMaxHp(creature, targetMaxHp);
                }
                catch (Exception ex)
                {
                    Trace("SET-MAXHP-ERROR " + ex.GetType().Name + ": " + ex.Message);
                }

                // 3) 当前生命超过新最大生命值时限制到新最大生命值以内；被击败的玩家至少保留 1 点生命。
                if (creature.CurrentHp > creature.MaxHp)
                {
                    await CreatureCmd.SetCurrentHp(creature, creature.MaxHp);
                }
                if (creature.CurrentHp < 1)
                {
                    await CreatureCmd.SetCurrentHp(creature, 1m);
                }
                if (creature.MaxHp >= 1 && creature.CurrentHp < 1)
                {
                    await CreatureCmd.Heal(creature, 1m, false);
                }

                // 4) 立即落盘（失败状态 + 新最大生命值 + 当前生命值），读档后不能绕过“本篝火已失败”。
                await SaveAsync();
                Trace($"FAILED round={round} penalty={penalty} hp={oldHp}->{creature.CurrentHp} max={oldMax}->{creature.MaxHp} failedAt={failedAt} state={_state.Serialize()}");

                // 5)+6) 结束战斗并返回地图流程、显示失败提示：放到后台任务。
                // 不能在这里 await 弹窗确认或房间切换——当前仍在伤害/死亡调用链内，await 弹窗会让触发致命伤害的
                // 调用者（真实敌方动作 / artoria hit 等）一直等待；而玩家/测试要等调用返回后才能操作确认弹窗。
                TaskHelper.RunSafely(FinishFailureAsync(round, penalty));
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

    /// <summary>失败结算的收尾（后台执行）：退出试炼战斗回到地图流程（MapRoom，不推进层数/路线），再显示失败提示。</summary>
    private static async Task FinishFailureAsync(int round, int penalty)
    {
        try
        {
            await Task.Yield();
            try
            {
                await RunManager.Instance.EnterRoom(new MapRoom());
                Trace("FAILED-ROOM entered");
            }
            catch (Exception ex)
            {
                Trace("FAILED-EXIT-ERROR " + ex.GetType().Name + ": " + ex.Message);
                try
                {
                    RunManager.Instance.Proceed();
                }
                catch
                {
                }
            }
            await ShowNoticeAsync(FailureText(round, penalty));
            Trace("FAILED-DONE");
        }
        catch (Exception ex)
        {
            Trace("FINISH-FAILED-ERROR " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
        }
    }
}
