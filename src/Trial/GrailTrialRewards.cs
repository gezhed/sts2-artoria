using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Artoria.Trial;

/// <summary>
/// 圣杯试炼第二阶段：即时奖励 + 独立奖励记录 + 逐项幂等回滚 + 失败处理状态机 + 读档恢复。
///
/// 状态字段（GrailTrialState，保存在 grail_trial_state_v1 的 Run 级扩展存档字符串里）：
///   rewards = Base64Url(JSON List&lt;TrialRewardRecord&gt;)   —— 每轮每个奖励项一条独立记录（稳定 ID / 类型 / 具体对象或数量 /
///            是否已发放 / 是否已撤回 / 是否处于中间态 / 定位信息）；
///   failphase = "" | processing | notice | done               —— 失败处理阶段（可中断续做）；
///   streak = 连续失败次数（只用于选择失败台词）；challenge = 本次挑战序号（奖励 ID 前缀）。
/// 每次操作遵循「先改内存状态并落盘 → 执行游戏 API → 立刻改内存状态并落盘」的顺序：
///   pending --(选择/确认)--> granting --(游戏 API)--> granted；
/// 失败：granted --(撤回)--> revoking --> revoked（或 consumed：对象已不可撤回，仅记录边界）。
/// 读档后凭记录里的定位信息（Deck/Relics 索引、药水槽位）重新找到实例，再按同一套流程续做；
/// 奖励项以稳定 ID 查找，已终结项直接跳过，因此不会重复发奖或重复撤回。
/// </summary>
public static partial class GrailTrialManager
{
    // ---------------- 奖励记录模型 ----------------

    public sealed class TrialRewardRecord
    {
        public string Id { get; set; } = "";
        public int Round { get; set; }
        public string Kind { get; set; } = "";
        public string Source { get; set; } = "";
        public string Status { get; set; } = RsPending;
        public string Choice { get; set; } = "";
        public string ModelKey { get; set; } = "";
        public string ModelId { get; set; } = "";
        public int Amount { get; set; }
        public int Index { get; set; } = -1;
        public int BeforeLevel { get; set; }
        public int PickedIndex { get; set; } = -1;
        public List<string> Candidates { get; set; } = new List<string>();
        public string TargetJson { get; set; } = "";
        public int DeckCountAfter { get; set; } = -1;
        /// <summary>若该记录（强化/奖励卡）作用的正是某条删牌记录删掉的那张卡实例，这里存那条删牌记录的稳定 ID；
        /// 删牌恢复后据此把本记录重新关联到恢复出的新实例（不能用会因删牌左移而漂移的 Deck 索引判断同一性）。</summary>
        public string LinkedRemoveId { get; set; } = "";
        public int ActualRevoked { get; set; }
        public string Summary { get; set; } = "";
        public string Detail { get; set; } = "";
    }

    public const string RKGold = "gold";
    public const string RKPotion = "potion";
    public const string RKCard = "card";
    public const string RKRelic = "relic";
    public const string RKUpgrade = "upgrade";
    public const string RKRemove = "remove";
    public const string RKHeal = "heal";
    public const string RKChoice = "choice";

    public const string RsPending = "pending";
    public const string RsGranting = "granting";
    public const string RsGranted = "granted";
    public const string RsSkipped = "skipped";
    public const string RsRevoking = "revoking";
    public const string RsRevoked = "revoked";
    public const string RsConsumed = "consumed";

    // 进程内引用缓存：同一个 run 生命周期里按对象身份定位；切 run（读档/往返验证）时清空，
    // 之后凭存档中的定位信息（Index + 指纹）重新解析为引用。
    private static readonly Dictionary<string, CardModel> _rewardCardRefs = new();
    private static readonly Dictionary<string, RelicModel> _rewardRelicRefs = new();
    private static readonly Dictionary<string, PotionModel> _rewardPotionRefs = new();
    private static bool _rewardFlowRunning;
    private static bool _failureDriveRunning;
    /// <summary>当前正在执行的发放/回滚项所属代际（0=不在单项流程内）。写回记录时若代际已变化（读档/恢复重置）则忽略，绝不污染新代状态。</summary>
    private static int _recordWriteGeneration;

    // ---------------- 编码工具 ----------------

    public static string U64Encode(string? text)
    {
        try
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(text ?? "")).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        }
        catch
        {
            return "";
        }
    }

    public static string U64Decode(string? text)
    {
        try
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }
            string t = text!.Replace('-', '+').Replace('_', '/');
            int pad = (4 - (t.Length % 4)) % 4;
            t += new string('=', pad);
            return Encoding.UTF8.GetString(Convert.FromBase64String(t));
        }
        catch
        {
            return "";
        }
    }

    private static Player? FindLocalPlayer(IRunState? run)
    {
        if (run == null)
        {
            return null;
        }
        try
        {
            Player? me = LocalContext.GetMe(run.Players);
            if (me != null)
            {
                return me;
            }
        }
        catch
        {
        }
        try
        {
            return run.Players.FirstOrDefault(p => IsArtoria(p)) ?? run.Players.FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }

    // ---------------- 奖励记录读写 ----------------

    public static List<TrialRewardRecord> GetRewardRecords()
    {
        if (string.IsNullOrEmpty(_state.RewardsJson))
        {
            return new List<TrialRewardRecord>();
        }
        try
        {
            string json = U64Decode(_state.RewardsJson);
            if (string.IsNullOrEmpty(json))
            {
                return new List<TrialRewardRecord>();
            }
            List<TrialRewardRecord>? list = JsonSerializer.Deserialize<List<TrialRewardRecord>>(json);
            if (list == null)
            {
                return new List<TrialRewardRecord>();
            }
            foreach (TrialRewardRecord r in list)
            {
                r.Candidates ??= new List<string>();
            }
            return list;
        }
        catch (Exception ex)
        {
            Trace("REWARDS-DECODE-ERROR " + ex.GetType().Name + ": " + ex.Message);
            return new List<TrialRewardRecord>();
        }
    }

    private static void StoreRewardRecords(List<TrialRewardRecord> list)
    {
        try
        {
            _state.RewardsJson = U64Encode(JsonSerializer.Serialize(list));
        }
        catch (Exception ex)
        {
            Trace("REWARDS-ENCODE-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    /// <summary>按稳定 ID 把处理后的记录写回（读最新列表 → 替换 → 存回），不会覆盖其它项的状态。</summary>
    private static void ReplaceRewardRecord(TrialRewardRecord item)
    {
        if (_recordWriteGeneration != 0 && _recordWriteGeneration != _flowGeneration)
        {
            Trace("RECORD-WRITE-IGNORED stale generation item=" + item.Id + " recordGen=" + _recordWriteGeneration + " now=" + _flowGeneration);
            return;
        }
        List<TrialRewardRecord> list = GetRewardRecords();
        int idx = list.FindIndex(r => r.Id == item.Id);
        if (idx >= 0)
        {
            list[idx] = item;
        }
        else
        {
            list.Add(item);
        }
        StoreRewardRecords(list);
    }

    private static void ResetRewardRuntimeForReload()
    {
        _rewardCardRefs.Clear();
        _rewardRelicRefs.Clear();
        _rewardPotionRefs.Clear();
        _rewardFlowRunning = false;
        _failureDriveRunning = false;
    }

    private static void ClearRewardRuntimeCaches()
    {
        _rewardCardRefs.Clear();
        _rewardRelicRefs.Clear();
        _rewardPotionRefs.Clear();
    }

    // ---------------- 卡牌快照（完整状态：Id / 强化等级 / 附魔 / [SavedProperty] 属性 / 获得层） ----------------

    private static string CardToJson(CardModel card)
    {
        try
        {
            SerializableCard saved = card.ToSerializable();
            return JsonSerializer.Serialize(saved, JsonSerializationUtility.Options);
        }
        catch (Exception ex)
        {
            Trace("CARD-SNAPSHOT-ERROR " + card.Id.Entry + " " + ex.GetType().Name + ": " + ex.Message);
            return "";
        }
    }

    private static SerializableCard? CardSnapshotFromJson(string json)
    {
        try
        {
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }
            return JsonSerializer.Deserialize<SerializableCard>(json, JsonSerializationUtility.Options);
        }
        catch (Exception ex)
        {
            Trace("CARD-SNAPSHOT-DECODE-ERROR " + ex.GetType().Name + ": " + ex.Message);
            return null;
        }
    }

    private static CardModel? CardFromSnapshot(Player player, SerializableCard? saved)
    {
        if (saved == null)
        {
            return null;
        }
        try
        {
            return player.RunState.LoadCard(saved, player);
        }
        catch (Exception ex)
        {
            Trace("CARD-SNAPSHOT-RESTORE-ERROR " + (saved.Id?.ToString() ?? "?") + " " + ex.GetType().Name + ": " + ex.Message);
            return null;
        }
    }

    private static string CardTitle(CardModel? card)
    {
        if (card == null)
        {
            return "?";
        }
        try
        {
            string t = card.Title;
            if (!string.IsNullOrWhiteSpace(t))
            {
                return t;
            }
        }
        catch
        {
        }
        return card.Id.Entry;
    }

    private static string RelicTitle(RelicModel relic)
    {
        try
        {
            string t = relic.Title.GetFormattedText();
            if (!string.IsNullOrWhiteSpace(t))
            {
                return t;
            }
        }
        catch
        {
        }
        return relic.Id.Entry;
    }

    private static string PotionTitle(PotionModel potion)
    {
        try
        {
            string t = potion.Title.GetFormattedText();
            if (!string.IsNullOrWhiteSpace(t))
            {
                return t;
            }
        }
        catch
        {
        }
        return potion.Id.Entry;
    }

    private static bool CardPropsEqual(SavedProperties? a, SavedProperties? b)
    {
        try
        {
            string ja = a == null ? "" : JsonSerializer.Serialize(a, JsonSerializationUtility.Options);
            string jb = b == null ? "" : JsonSerializer.Serialize(b, JsonSerializationUtility.Options);
            return ja == jb;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>忽略 FloorAddedToDeck 的卡牌指纹（CardPileCmd.Add 会把该字段改成当前层）。</summary>
    private static bool CardFingerprintEquals(CardModel card, SerializableCard saved)
    {
        try
        {
            if (card.Id != saved.Id || card.CurrentUpgradeLevel != saved.CurrentUpgradeLevel)
            {
                return false;
            }
            string? enchA = card.Enchantment?.Id.ToString();
            string? enchB = saved.Enchantment?.Id?.ToString();
            if (enchA != enchB)
            {
                return false;
            }
            int amountA = card.Enchantment?.Amount ?? 0;
            int amountB = saved.Enchantment?.Amount ?? 0;
            if (amountA != amountB)
            {
                return false;
            }
            return CardPropsEqual(card.ToSerializable().Props, saved.Props);
        }
        catch
        {
            return false;
        }
    }

    // ---------------- 定位 / 刷新 ----------------

    private static int DeckIndexOf(Player player, CardModel card)
    {
        IReadOnlyList<CardModel> deck = player.Deck.Cards;
        for (int i = 0; i < deck.Count; i++)
        {
            if (ReferenceEquals(deck[i], card))
            {
                return i;
            }
        }
        return -1;
    }

    private static int IndexOfRelic(Player player, RelicModel relic)
    {
        IReadOnlyList<RelicModel> relics = player.Relics;
        for (int i = 0; i < relics.Count; i++)
        {
            if (ReferenceEquals(relics[i], relic))
            {
                return i;
            }
        }
        return -1;
    }

    private static bool CardMatchesRewardRecord(CardModel c, TrialRewardRecord rec)
    {
        if (rec.Kind == RKCard)
        {
            return c.Id.Entry == rec.ModelId;
        }
        if (rec.Kind == RKUpgrade)
        {
            return c.Id.Entry == rec.ModelId && c.CurrentUpgradeLevel >= rec.BeforeLevel;
        }
        return false;
    }

    /// <summary>解析「奖励卡（RKCard）」或「强化目标卡（RKUpgrade）」的实例：优先进程内引用，读档后按 Index + 指纹。</summary>
    private static CardModel? ResolveCardRef(Player player, TrialRewardRecord rec)
    {
        if (_rewardCardRefs.TryGetValue(rec.Id, out CardModel? cached) && cached != null)
        {
            return cached;
        }
        IReadOnlyList<CardModel> deck = player.Deck.Cards;
        CardModel? found = null;
        if (rec.Index >= 0 && rec.Index < deck.Count && CardMatchesRewardRecord(deck[rec.Index], rec))
        {
            found = deck[rec.Index];
        }
        if (found == null)
        {
            // 兜底：仅当唯一匹配时才认，避免误删/误改同名卡
            List<CardModel> cands = deck.Where(c => CardMatchesRewardRecord(c, rec)).ToList();
            if (cands.Count == 1)
            {
                found = cands[0];
            }
        }
        if (found != null)
        {
            _rewardCardRefs[rec.Id] = found;
        }
        return found;
    }

    private static RelicModel? ResolveRelicRef(Player player, TrialRewardRecord rec)
    {
        if (_rewardRelicRefs.TryGetValue(rec.Id, out RelicModel? cached) && cached != null && player.Relics.Contains(cached))
        {
            return cached;
        }
        IReadOnlyList<RelicModel> relics = player.Relics;
        if (rec.Index >= 0 && rec.Index < relics.Count && relics[rec.Index].Id.Entry == rec.ModelId)
        {
            _rewardRelicRefs[rec.Id] = relics[rec.Index];
            return relics[rec.Index];
        }
        return null;
    }

    private static PotionModel? ResolvePotionRef(Player player, TrialRewardRecord rec)
    {
        if (_rewardPotionRefs.TryGetValue(rec.Id, out PotionModel? cached) && cached != null && player.Potions.Contains(cached))
        {
            return cached;
        }
        if (rec.Index >= 0 && rec.Index < player.MaxPotionCount)
        {
            PotionModel? p = player.GetPotionAtSlotIndex(rec.Index);
            if (p != null && p.Id.Entry == rec.ModelId)
            {
                _rewardPotionRefs[rec.Id] = p;
                return p;
            }
        }
        return null;
    }

    /// <summary>刷新所有奖励记录的定位信息（按进程内引用优先；读档后按原 Index + 指纹解析并缓存引用）。</summary>
    public static void RefreshRewardLocators(Player? player)
    {
        if (player == null)
        {
            return;
        }
        List<TrialRewardRecord> list = GetRewardRecords();
        if (list.Count == 0)
        {
            return;
        }
        bool changed = false;
        foreach (TrialRewardRecord rec in list)
        {
            if (rec.Kind == RKCard || rec.Kind == RKUpgrade)
            {
                if (rec.Status != RsGranted && rec.Status != RsGranting && rec.Status != RsRevoking)
                {
                    continue;
                }
                if (rec.Kind == RKUpgrade && string.IsNullOrEmpty(rec.TargetJson))
                {
                    continue;
                }
                CardModel? card = ResolveCardRef(player, rec);
                if (card != null)
                {
                    int idx = DeckIndexOf(player, card);
                    if (idx >= 0 && idx != rec.Index)
                    {
                        rec.Index = idx;
                        changed = true;
                    }
                }
            }
            else if (rec.Kind == RKRelic)
            {
                if (rec.Status != RsGranted && rec.Status != RsRevoking)
                {
                    continue;
                }
                RelicModel? relic = ResolveRelicRef(player, rec);
                if (relic != null)
                {
                    int idx = IndexOfRelic(player, relic);
                    if (idx >= 0 && idx != rec.Index)
                    {
                        rec.Index = idx;
                        changed = true;
                    }
                }
            }
            else if (rec.Kind == RKPotion)
            {
                if (rec.Status != RsGranted && rec.Status != RsRevoking)
                {
                    continue;
                }
                PotionModel? potion = ResolvePotionRef(player, rec);
                if (potion != null)
                {
                    int slot = player.GetPotionSlotIndex(potion);
                    if (slot >= 0 && slot != rec.Index)
                    {
                        rec.Index = slot;
                        changed = true;
                    }
                }
            }
        }
        if (changed)
        {
            StoreRewardRecords(list);
        }
    }

    /// <summary>回滚开始前把所有可解析的引用都解析一遍并缓存（在读档后第一次操作前调用）。</summary>
    private static void ResolveRewardRefsForRollback(Player player, List<TrialRewardRecord> list)
    {
        foreach (TrialRewardRecord rec in list)
        {
            if (rec.Status != RsGranted && rec.Status != RsRevoking)
            {
                continue;
            }
            if (rec.Kind == RKCard || (rec.Kind == RKUpgrade && !string.IsNullOrEmpty(rec.TargetJson)))
            {
                ResolveCardRef(player, rec);
            }
            else if (rec.Kind == RKRelic)
            {
                ResolveRelicRef(player, rec);
            }
            else if (rec.Kind == RKPotion)
            {
                ResolvePotionRef(player, rec);
            }
        }
    }

    // ---------------- 奖励生成（保持第一阶段配置/概率/候选规则） ----------------

    private static async Task EnsureRoundRewardsAsync(Player player, int round)
    {
        if (GetRewardRecords().Any(r => r.Round == round))
        {
            return;
        }
        int seq = _state.ChallengeSeq;
        int ordinal = 0;
        string NextId(string kind) => $"c{seq}-r{round}-{kind}-{ordinal++}";
        List<TrialRewardRecord> list = GetRewardRecords();
        int gen = _flowGeneration;

        // 1) 基础奖励（复用第一阶段的 RollBaseRewardsAsync：原版奖励部件/原版生成 hooks）
        try
        {
            RewardsSet? set = await RollBaseRewardsAsync(player, round);
            if (gen != _flowGeneration)
            {
                Trace("REWARD-GEN aborted (generation changed after base roll) round=" + round);
                return;
            }
            if (set != null)
            {
                foreach (Reward reward in set.Rewards.ToList())
                {
                    switch (reward)
                    {
                        case GoldReward g:
                            list.Add(new TrialRewardRecord
                            {
                                Id = NextId("gold"), Round = round, Kind = RKGold, Source = "base", Status = RsPending, Amount = g.Amount,
                            });
                            break;
                        case PotionReward p:
                            if (p.Potion != null)
                            {
                                list.Add(new TrialRewardRecord
                                {
                                    Id = NextId("potion"), Round = round, Kind = RKPotion, Source = "base", Status = RsPending,
                                    ModelKey = p.Potion.Id.ToString(), ModelId = p.Potion.Id.Entry, Amount = 1,
                                });
                            }
                            else
                            {
                                Trace("REWARD-GEN potion=none round=" + round);
                            }
                            break;
                        case CardReward c:
                        {
                            List<string> jsons = new List<string>();
                            foreach (CardModel cand in c.Cards.ToList())
                            {
                                string j = CardToJson(cand);
                                if (!string.IsNullOrEmpty(j))
                                {
                                    jsons.Add(j);
                                }
                            }
                            if (jsons.Count > 0)
                            {
                                list.Add(new TrialRewardRecord
                                {
                                    Id = NextId("card"), Round = round, Kind = RKCard, Source = "base", Status = RsPending, Candidates = jsons, PickedIndex = -1,
                                });
                            }
                            break;
                        }
                        case RelicReward rr:
                            if (rr.Relic != null)
                            {
                                string key = rr.Relic.Id.ToString();
                                list.Add(new TrialRewardRecord
                                {
                                    Id = NextId("relic"), Round = round, Kind = RKRelic, Source = "base", Status = RsPending,
                                    ModelKey = key, ModelId = rr.Relic.Id.Entry, Candidates = new List<string> { key }, PickedIndex = 0,
                                });
                            }
                            break;
                        default:
                            Trace("REWARD-GEN unhandled reward type=" + reward.GetType().Name + " round=" + round);
                            break;
                    }
                }
            }
            else
            {
                Trace("REWARD-GEN base-roll-null round=" + round);
            }
        }
        catch (Exception ex)
        {
            Trace("REWARD-GEN-BASE-ERROR round=" + round + " " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
        }

        // 2) 额外奖励（保持第一阶段配置：1/2 二选一；3 罕见三选一；4 单遗物+删牌；5 稀有卡三选一；6 遗物三选一）
        GrailTrialConfig.ExtraRewardKind extra = GrailTrialConfig.ExtraRewardForRound(round);
        try
        {
            switch (extra)
            {
                case GrailTrialConfig.ExtraRewardKind.HealOrUpgrade:
                    list.Add(new TrialRewardRecord
                    {
                        Id = NextId("extra-choice"), Round = round, Kind = RKChoice, Source = "extra", Status = RsPending,
                    });
                    break;
                case GrailTrialConfig.ExtraRewardKind.UncommonCardChoice:
                case GrailTrialConfig.ExtraRewardKind.RareCardChoice:
                {
                    CardRarity rarity = extra == GrailTrialConfig.ExtraRewardKind.UncommonCardChoice ? CardRarity.Uncommon : CardRarity.Rare;
                    List<CardModel> cards = RollRarityCardRewardCards(player, rarity);
                    List<string> jsons = new List<string>();
                    foreach (CardModel c in cards)
                    {
                        string j = CardToJson(c);
                        if (!string.IsNullOrEmpty(j))
                        {
                            jsons.Add(j);
                        }
                    }
                    Trace("REWARD-GEN extra rarity=" + rarity + " round=" + round + " candidates=" + jsons.Count);
                    list.Add(new TrialRewardRecord
                    {
                        Id = NextId("card"), Round = round, Kind = RKCard, Source = "extra", Status = jsons.Count > 0 ? RsPending : RsSkipped,
                        Candidates = jsons, PickedIndex = -1, Summary = jsons.Count > 0 ? "" : "候选为空",
                    });
                    break;
                }
                case GrailTrialConfig.ExtraRewardKind.RelicAndRemoveCard:
                {
                    List<RelicModel> cands = BuildRelicCandidates(player, 1);
                    if (cands.Count > 0)
                    {
                        string key = cands[0].Id.ToString();
                        list.Add(new TrialRewardRecord
                        {
                            Id = NextId("relic"), Round = round, Kind = RKRelic, Source = "extra", Status = RsPending,
                            ModelKey = key, ModelId = cands[0].Id.Entry, Candidates = new List<string> { key }, PickedIndex = 0,
                        });
                    }
                    else
                    {
                        Trace("REWARD-GEN singleRelic no candidates round=" + round);
                    }
                    list.Add(new TrialRewardRecord
                    {
                        Id = NextId("remove"), Round = round, Kind = RKRemove, Source = "extra", Status = RsPending,
                    });
                    break;
                }
                case GrailTrialConfig.ExtraRewardKind.RelicChoice:
                {
                    List<RelicModel> cands = BuildRelicCandidates(player, 3);
                    if (cands.Count > 0)
                    {
                        list.Add(new TrialRewardRecord
                        {
                            Id = NextId("relic"), Round = round, Kind = RKRelic, Source = "extra", Status = RsPending,
                            Candidates = cands.Select(r => r.Id.ToString()).ToList(), PickedIndex = -1,
                        });
                    }
                    else
                    {
                        Trace("REWARD-GEN relicChoice no candidates round=" + round);
                    }
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            Trace("REWARD-GEN-EXTRA-ERROR round=" + round + " " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
        }

        StoreRewardRecords(list);
        await SaveAsync();
        Trace($"REWARD-GEN round={round} count={list.Count(r => r.Round == round)} items=[" + string.Join(" | ", list.Where(r => r.Round == round).Select(r => r.Id + ":" + r.Kind + ":" + r.Status + ":" + RewardBrief(r))) + "]");
    }

    private static string RewardBrief(TrialRewardRecord r)
    {
        switch (r.Kind)
        {
            case RKGold: return "gold=" + r.Amount;
            case RKPotion: return "potion=" + r.ModelId;
            case RKCard: return "card cands=" + r.Candidates.Count + " picked=" + (r.PickedIndex < 0 ? "-" : r.Candidates[r.PickedIndex].Length.ToString());
            case RKRelic: return "relic=" + (r.ModelId.Length > 0 ? r.ModelId : string.Join(",", r.Candidates));
            default: return r.Kind;
        }
    }

    // ---------------- 即时奖励流程（每轮胜利后立即发放；全部处理完才决策） ----------------

    /// <summary>
    /// 驱动当前轮的奖励流程：必要时生成并记录 -> 逐项发放（选牌/二选一/强化/删牌/选遗物即时完成）-> 全部完成后决策/结算。
    /// 任何时刻被中断后，读档再次调用会从记录中的状态继续；已终结（granted/skipped/revoked/consumed）的项不会再处理。
    /// </summary>
    public static async Task RunRewardFlowAsync(Player player)
    {
        if (_rewardFlowRunning)
        {
            Trace("REWARD-FLOW skip (already running)");
            return;
        }
        if (_pendingNotice != null || _pendingDecision != null || _pendingExtra != null || _pendingCardPick != null || _pendingRelicPick != null)
        {
            Trace("REWARD-FLOW skip (pending ui exists) pending=" + DescribePending());
            return;
        }
        int gen = _flowGeneration;
        _rewardFlowRunning = true;
        try
        {
            IRunState run = player.RunState;
            EnsureBound(run);
            if (gen != _flowGeneration)
            {
                Trace("REWARD-FLOW aborted (run changed at entry)");
                return;
            }
            for (int guard = 0; guard < 128; guard++)
            {
                if (gen != _flowGeneration)
                {
                    Trace("REWARD-FLOW aborted (generation changed)");
                    return;
                }
                if (!_state.Active)
                {
                    return;
                }
                int round = _state.Round;
                if (round < 1 || round > GrailTrialConfig.RoundCount)
                {
                    return;
                }
                if (_state.CompletedRounds < round)
                {
                    Trace("REWARD-FLOW waiting combat win round=" + round + " completed=" + _state.CompletedRounds);
                    return;
                }
                await EnsureRoundRewardsAsync(player, round);
                if (gen != _flowGeneration)
                {
                    Trace("REWARD-FLOW aborted (generation changed after ensure)");
                    return;
                }
                List<TrialRewardRecord> list = GetRewardRecords().Where(r => r.Round == round).ToList();
                TrialRewardRecord? next = list.FirstOrDefault(r => r.Status == RsPending || r.Status == RsGranting);
                if (next != null)
                {
                    await ProcessRewardRecordAsync(player, next);
                    if (gen != _flowGeneration)
                    {
                        Trace("REWARD-FLOW aborted (generation changed after item " + next.Id + ")");
                        return;
                    }
                    continue;
                }
                // 本轮所有记录都已终结 -> 继续/结束决策（第 6 轮自动完成）
                await AfterRoundRewardsCompleteAsync(player, round);
                return;
            }
            Trace("REWARD-FLOW guard exceeded → safe-abort");
            await AbortRewardFlowAfterErrorAsync(player, "guard-exceeded");
        }
        catch (Exception ex)
        {
            Trace("REWARD-FLOW-ERROR " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
            if (gen == _flowGeneration && ReferenceEquals(_bound, player.RunState))
            {
                await AbortRewardFlowAfterErrorAsync(player, "exception:" + ex.GetType().Name);
            }
            else
            {
                Trace("REWARD-FLOW-ERROR ignored for old generation");
            }
        }
        finally
        {
            if (gen == _flowGeneration)
            {
                _rewardFlowRunning = false;
            }
            else
            {
                Trace("REWARD-FLOW old-generation exit (generation=" + gen + " now=" + _flowGeneration + ")");
            }
        }
    }

    /// <summary>
    /// 奖励流程异常/保护上限后的安全收尾（绝不重放 granting 项）：
    ///  1) 仍为 pending/granting 的奖励项标 skipped（记录“未发放（避免重复发放）”）——已实际发放但未来得及写回的项也不会被再次发放；
    ///     granted 项保持原样（玩家保留已获得的金币/卡牌/遗物/强化）。
    ///  2) 结束本次挑战（Active=false，清空进度/记录；不增加 ClaimedActs、不宣称六轮全通、不扣血）。
    ///  3) 尽量弹出说明（UI 不可用则跳过），并沿 ReturnToMapAsync 的多级兜底回到地图，保证不留下无法操作的战斗结束界面。
    /// </summary>
    private static async Task AbortRewardFlowAfterErrorAsync(Player player, string reason)
    {
        int gen = _flowGeneration;
        try
        {
            List<TrialRewardRecord> list = GetRewardRecords();
            int skipped = 0;
            foreach (TrialRewardRecord item in list)
            {
                if (item.Status == RsPending || item.Status == RsGranting)
                {
                    item.Status = RsSkipped;
                    item.Summary = (string.IsNullOrEmpty(item.Summary) ? "" : item.Summary + "；") + "奖励流程异常中止：未发放/未确认（避免重复发放）";
                    ReplaceRewardRecord(item);
                    skipped++;
                }
            }
            await SaveAsync();
            if (gen != _flowGeneration)
            {
                Trace("REWARD-ABORT aborted (generation changed)");
                return;
            }
            int round = _state.Round;
            _state.Active = false;
            _state.Claiming = false;
            _state.Round = 0;
            _state.CompletedRounds = 0;
            _state.ClaimTarget = 0;
            _state.ClaimGrantedThrough = 0;
            _state.CurrentAct = "";
            _state.ExtraChoices = "";
            _state.RewardsJson = "";
            await SaveAsync();
            if (gen != _flowGeneration)
            {
                Trace("REWARD-ABORT aborted after save (generation changed)");
                return;
            }
            Trace("REWARD-ABORT round=" + round + " reason=" + reason + " skippedPending=" + skipped + " keptGranted=" + list.Count(r => r.Status == RsGranted));
            UiWaitOutcome notice = await ShowNoticeAsync("奖励流程异常，本次挑战已中止；已经获得的奖励保留。");
            if (notice == UiWaitOutcome.Interrupted || gen != _flowGeneration)
            {
                Trace("REWARD-ABORT notice interrupted (generation changed)");
                return;
            }
            await ReturnToMapAsync();
        }
        catch (Exception ex)
        {
            Trace("REWARD-ABORT-ERROR " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
            try
            {
                await ReturnToMapAsync();
            }
            catch
            {
            }
        }
    }

    private static async Task ProcessRewardRecordAsync(Player player, TrialRewardRecord item)
    {
        int prevGuard = _recordWriteGeneration;
        _recordWriteGeneration = _flowGeneration;
        try
        {
            Trace($"REWARD item id={item.Id} round={item.Round} kind={item.Kind} src={item.Source} status={item.Status}");
            switch (item.Kind)
            {
                case RKGold:
                    await GrantGoldRecordAsync(player, item);
                    break;
                case RKPotion:
                    await GrantPotionRecordAsync(player, item);
                    break;
                case RKCard:
                    await GrantCardRecordAsync(player, item);
                    break;
                case RKRelic:
                    await GrantRelicRecordAsync(player, item);
                    break;
                case RKChoice:
                    await ResolveChoiceRecordAsync(player, item);
                    break;
                case RKHeal:
                    await GrantHealRecordAsync(player, item);
                    break;
                case RKUpgrade:
                    await GrantUpgradeRecordAsync(player, item);
                    break;
                case RKRemove:
                    await GrantRemoveRecordAsync(player, item);
                    break;
                default:
                    item.Status = RsSkipped;
                    item.Summary = "未知奖励类型：" + item.Kind;
                    ReplaceRewardRecord(item);
                    await SaveAsync();
                    break;
            }
        }
        finally
        {
            _recordWriteGeneration = prevGuard;
        }
    }

    private static async Task GrantGoldRecordAsync(Player player, TrialRewardRecord item)
    {
        int gen = _flowGeneration;
        if (item.Status == RsPending)
        {
            item.Status = RsGranting;
            ReplaceRewardRecord(item);
            await SaveAsync();
            if (gen != _flowGeneration)
            {
                Trace("GRANT-STALE gold after pending-save id=" + item.Id);
                return;
            }
        }
        int before = player.Gold;
        await PlayerCmd.GainGold(item.Amount, player);
        if (gen != _flowGeneration)
        {
            Trace("GRANT-STALE gold after gain (old flow exits, new generation keeps its state) id=" + item.Id);
            return;
        }
        int gained = player.Gold - before;
        item.Amount = Math.Max(0, gained);
        item.Status = RsGranted;
        item.Summary = "金币 +" + item.Amount;
        ReplaceRewardRecord(item);
        await SaveAsync();
        Trace($"REWARD gold granted id={item.Id} amount={item.Amount} total={player.Gold}");
    }

    private static async Task GrantPotionRecordAsync(Player player, TrialRewardRecord item)
    {
        int gen = _flowGeneration;
        if (item.Status == RsPending)
        {
            item.Status = RsGranting;
            ReplaceRewardRecord(item);
            await SaveAsync();
            if (gen != _flowGeneration)
            {
                Trace("GRANT-STALE potion after pending-save id=" + item.Id);
                return;
            }
        }
        PotionModel? potion = null;
        try
        {
            potion = ModelDb.GetById<PotionModel>(ModelId.Deserialize(item.ModelKey)).ToMutable();
        }
        catch (Exception ex)
        {
            Trace("REWARD potion model-error key=" + item.ModelKey + " " + ex.GetType().Name + ": " + ex.Message);
        }
        if (potion == null)
        {
            item.Status = RsSkipped;
            item.Summary = "药水生成失败";
            ReplaceRewardRecord(item);
            await SaveAsync();
            return;
        }
        PotionProcureResult result = await PotionCmd.TryToProcure(potion, player);
        if (gen != _flowGeneration)
        {
            Trace("GRANT-STALE potion after procure id=" + item.Id);
            return;
        }
        if (result.success)
        {
            _rewardPotionRefs[item.Id] = potion;
            item.Status = RsGranted;
            item.Index = player.GetPotionSlotIndex(potion);
            item.ModelId = potion.Id.Entry;
            item.Summary = "药水：" + PotionTitle(potion);
            Trace($"REWARD potion granted id={item.Id} potion={potion.Id.Entry} slot={item.Index}");
        }
        else
        {
            // 药水栏已满：按第一阶段口径跳过该药水奖励，不替换已有药水
            item.Status = RsSkipped;
            item.Summary = "药水栏已满，未获得 " + PotionTitle(potion);
            Trace($"REWARD potion skipped id={item.Id} potion={potion.Id.Entry} reason={result.failureReason}");
        }
        ReplaceRewardRecord(item);
        await SaveAsync();
    }

    private static List<CardModel> RebuildCardCandidates(Player player, TrialRewardRecord item)
    {
        List<CardModel> result = new List<CardModel>();
        foreach (string json in item.Candidates)
        {
            CardModel? c = CardFromSnapshot(player, CardSnapshotFromJson(json));
            if (c != null)
            {
                result.Add(c);
            }
        }
        return result;
    }

    private static async Task GrantCardRecordAsync(Player player, TrialRewardRecord item)
    {
        if (item.Status == RsPending)
        {
            List<CardModel> cands = RebuildCardCandidates(player, item);
            if (cands.Count == 0)
            {
                item.Status = RsSkipped;
                item.Summary = "卡牌候选为空";
                ReplaceRewardRecord(item);
                await SaveAsync();
                return;
            }
            Trace("REWARD card candidates=[" + string.Join(",", cands.Select(c => c.Id.Entry)) + "] round=" + item.Round + " src=" + item.Source);
            CardPickResult pick = await PickCardAsync(player, cands);
            if (pick.Outcome == UiWaitOutcome.Interrupted)
            {
                Trace("REWARD card interrupted (run/lifecycle) id=" + item.Id);
                return;
            }
            CardModel? chosen = pick.Outcome == UiWaitOutcome.Completed ? pick.Card : null;
            if (chosen == null)
            {
                item.Status = RsSkipped;
                item.Summary = pick.Outcome == UiWaitOutcome.Unavailable ? "卡牌选择界面不可用，未获得卡牌" : "未选择卡牌";
                ReplaceRewardRecord(item);
                await SaveAsync();
                Trace("REWARD card skipped id=" + item.Id + " outcome=" + pick.Outcome);
                return;
            }
            item.PickedIndex = cands.IndexOf(chosen);
            item.ModelId = chosen.Id.Entry;
            item.Choice = chosen.Id.Entry;
            item.Status = RsGranting;
            ReplaceRewardRecord(item);
            await SaveAsync();
            Trace($"REWARD card chosen id={item.Id} index={item.PickedIndex} card={chosen.Id.Entry} lvl={chosen.CurrentUpgradeLevel}");
        }
        if (item.Status != RsGranting)
        {
            return;
        }
        if (item.PickedIndex < 0)
        {
            item.Status = RsPending;
            ReplaceRewardRecord(item);
            await SaveAsync();
            return;
        }
        List<CardModel> rebuilt = RebuildCardCandidates(player, item);
        if (item.PickedIndex >= rebuilt.Count)
        {
            item.Status = RsSkipped;
            item.Summary = "选中的候选已丢失";
            ReplaceRewardRecord(item);
            await SaveAsync();
            return;
        }
        CardModel chosenCard = rebuilt[item.PickedIndex];
        CardPileAddResult res = await CardPileCmd.Add(chosenCard, PileType.Deck);
        if (!res.success)
        {
            item.Status = RsSkipped;
            item.Summary = "卡牌未能加入牌组";
            ReplaceRewardRecord(item);
            await SaveAsync();
            Trace("REWARD card add failed id=" + item.Id);
            return;
        }
        _rewardCardRefs[item.Id] = chosenCard;
        item.Status = RsGranted;
        item.ModelId = chosenCard.Id.Entry;
        item.Index = DeckIndexOf(player, chosenCard);
        item.Summary = "卡牌：" + CardTitle(chosenCard);
        ReplaceRewardRecord(item);
        await SaveAsync();
        Trace($"REWARD card granted id={item.Id} card={chosenCard.Id.Entry} lvl={chosenCard.CurrentUpgradeLevel} deckIndex={item.Index} deck={player.Deck.Cards.Count}");
    }

    private static async Task GrantRelicRecordAsync(Player player, TrialRewardRecord item)
    {
        if (item.Status == RsPending)
        {
            List<string> keys = item.Candidates ?? new List<string>();
            if (keys.Count == 0)
            {
                item.Status = RsSkipped;
                item.Summary = "遗物候选为空";
                ReplaceRewardRecord(item);
                await SaveAsync();
                return;
            }
            if (keys.Count == 1)
            {
                item.PickedIndex = 0;
                item.ModelKey = keys[0];
            }
            else
            {
                List<RelicModel> models = new List<RelicModel>();
                foreach (string key in keys)
                {
                    try
                    {
                        models.Add(ModelDb.GetById<RelicModel>(ModelId.Deserialize(key)));
                    }
                    catch (Exception ex)
                    {
                        Trace("RELIC-CANDIDATE-ERROR key=" + key + " " + ex.Message);
                    }
                }
                if (models.Count == 0)
                {
                    item.Status = RsSkipped;
                    item.Summary = "遗物候选无效";
                    ReplaceRewardRecord(item);
                    await SaveAsync();
                    return;
                }
                Trace("REWARD relic candidates=[" + string.Join(",", models.Select(r => r.Id.Entry)) + "] round=" + item.Round);
                RelicPickResult relicPick = await PickRelicAsync(player, models);
                if (relicPick.Outcome == UiWaitOutcome.Interrupted)
                {
                    Trace("REWARD relic interrupted (run/lifecycle) id=" + item.Id);
                    return;
                }
                RelicModel? chosen = relicPick.Outcome == UiWaitOutcome.Completed ? relicPick.Relic : null;
                if (chosen == null)
                {
                    item.Status = RsSkipped;
                    item.Summary = relicPick.Outcome == UiWaitOutcome.Unavailable ? "遗物选择界面不可用，未获得遗物" : "未选择遗物";
                    ReplaceRewardRecord(item);
                    await SaveAsync();
                    Trace("REWARD relic skipped id=" + item.Id + " outcome=" + relicPick.Outcome);
                    return;
                }
                int idx = keys.IndexOf(chosen.Id.ToString());
                item.PickedIndex = idx >= 0 ? idx : models.IndexOf(chosen);
            }
            item.Status = RsGranting;
            ReplaceRewardRecord(item);
            await SaveAsync();
            Trace($"REWARD relic chosen id={item.Id} index={item.PickedIndex}");
        }
        if (item.Status != RsGranting)
        {
            return;
        }
        string key2 = "";
        if (item.PickedIndex >= 0 && item.Candidates != null && item.PickedIndex < item.Candidates.Count)
        {
            key2 = item.Candidates[item.PickedIndex];
        }
        if (string.IsNullOrEmpty(key2))
        {
            key2 = item.ModelKey;
        }
        RelicModel? canonical = null;
        try
        {
            canonical = ModelDb.GetById<RelicModel>(ModelId.Deserialize(key2));
        }
        catch (Exception ex)
        {
            Trace("REWARD relic model-error key=" + key2 + " " + ex.Message);
        }
        if (canonical == null)
        {
            item.Status = RsSkipped;
            item.Summary = "遗物不存在";
            ReplaceRewardRecord(item);
            await SaveAsync();
            return;
        }
        if (player.Relics.Any(r => r.Id == canonical.Id))
        {
            item.Status = RsSkipped;
            item.Summary = "已持有同款遗物，跳过：" + canonical.Id.Entry;
            ReplaceRewardRecord(item);
            await SaveAsync();
            return;
        }
        RelicModel obtained = await RelicCmd.Obtain(canonical.ToMutable(), player);
        _rewardRelicRefs[item.Id] = obtained;
        item.Status = RsGranted;
        item.ModelKey = obtained.Id.ToString();
        item.ModelId = obtained.Id.Entry;
        item.Index = IndexOfRelic(player, obtained);
        item.Summary = "遗物：" + RelicTitle(obtained);
        ReplaceRewardRecord(item);
        await SaveAsync();
        Trace($"REWARD relic granted id={item.Id} relic={obtained.Id.Entry} relicIndex={item.Index} owned=[" + string.Join(",", player.Relics.Select(r => r.Id.Entry)) + "]");
    }

    private static async Task ResolveChoiceRecordAsync(Player player, TrialRewardRecord item)
    {
        TrialChoiceResult picked = await AskHealOrUpgradeAsync(item.Round);
        if (picked.Outcome == UiWaitOutcome.Interrupted)
        {
            Trace("REWARD choice interrupted (run/lifecycle) id=" + item.Id);
            return;
        }
        if (picked.Outcome != UiWaitOutcome.Completed)
        {
            // 正常游戏 UI 不可用：跳过该额外奖励（不回血、不强化、不生成强化/删除记录），记录终结，流程继续。
            item.Status = RsSkipped;
            item.Choice = "unavailable";
            item.Summary = "额外奖励选择界面不可用，跳过该额外奖励";
            ReplaceRewardRecord(item);
            await SaveAsync();
            Trace("REWARD choice unavailable → skipped id=" + item.Id);
            return;
        }
        bool heal = picked.Value;
        string chosenKind = heal ? RKHeal : RKUpgrade;
        item.Choice = chosenKind;
        item.Kind = chosenKind;
        item.Status = RsGranting;
        RecordExtraChoice(item.Round, heal ? "heal" : "upgrade");   // 旧 ExtraChoices 字段仅作历史信息
        ReplaceRewardRecord(item);
        await SaveAsync();
        Trace($"REWARD choice id={item.Id} round={item.Round} choice={chosenKind}");
    }

    private static async Task GrantHealRecordAsync(Player player, TrialRewardRecord item)
    {
        int gen = _flowGeneration;
        if (item.Status == RsPending)
        {
            item.Status = RsGranting;
            ReplaceRewardRecord(item);
            await SaveAsync();
            if (gen != _flowGeneration)
            {
                Trace("GRANT-STALE heal after pending-save id=" + item.Id);
                return;
            }
        }
        decimal amount = HealRestSiteOption.GetHealAmount(player);
        int before = player.Creature.CurrentHp;
        await CreatureCmd.Heal(player.Creature, amount);
        if (gen != _flowGeneration)
        {
            Trace("GRANT-STALE heal after heal id=" + item.Id);
            return;
        }
        await Hook.AfterRestSiteHeal(player.RunState, player, false);
        if (gen != _flowGeneration)
        {
            Trace("GRANT-STALE heal after hook id=" + item.Id);
            return;
        }
        item.Amount = Math.Max(0, player.Creature.CurrentHp - before);
        item.Status = RsGranted;
        item.Summary = "恢复生命 +" + item.Amount + "（" + before + "→" + player.Creature.CurrentHp + "/" + player.Creature.MaxHp + "）";
        ReplaceRewardRecord(item);
        await SaveAsync();
        Trace($"REWARD heal granted id={item.Id} round={item.Round} hp={before}->{player.Creature.CurrentHp}/{player.Creature.MaxHp} amount={amount}");
    }

    /// <summary>测试选择器（ICardSelector）完成后的统一判定：被取消/不可用返回对应 Outcome，否则返回 Completed + 选中项。</summary>
    private static CardPickResult FinishSelectorCardPick(CardModel? chosen, string label)
    {
        PendingCardPick? sp = _pendingCardPick;
        UiWaitOutcome outcome = UiWaitOutcome.Completed;
        if (sp != null && (sp.LastOutcome != UiWaitOutcome.Completed || sp.CancelledByLifecycle))
        {
            outcome = sp.CancelledByLifecycle || sp.LastOutcome == UiWaitOutcome.Interrupted ? UiWaitOutcome.Interrupted : UiWaitOutcome.Unavailable;
        }
        if (sp != null && ReferenceEquals(_pendingCardPick, sp))
        {
            _pendingCardPick = null;
        }
        if (outcome != UiWaitOutcome.Completed)
        {
            Trace(label + " outcome=" + outcome);
            return new CardPickResult(outcome, null);
        }
        return new CardPickResult(UiWaitOutcome.Completed, chosen);
    }

    private static async Task<CardPickResult> SelectCardForUpgradeAsync(Player player)
    {
        int gen = _flowGeneration;
        for (int attempt = 0; attempt < 2; attempt++)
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
                if (gen != _flowGeneration)
                {
                    return new CardPickResult(UiWaitOutcome.Interrupted, null);
                }
                CardPickResult r = FinishSelectorCardPick(selection?.FirstOrDefault(), "UPGRADE-SELECT");
                if (r.Outcome == UiWaitOutcome.Interrupted && attempt == 0)
                {
                    Trace("UPGRADE-SELECT lifecycle-interrupted → retry attempt=1");
                    await Task.Delay(120);
                    continue;
                }
                return r.Outcome == UiWaitOutcome.Interrupted ? new CardPickResult(UiWaitOutcome.Unavailable, null) : r;
            }
            catch (Exception ex)
            {
                PendingCardPick? sp = _pendingCardPick;
                bool interrupted = ex is OperationCanceledException || (sp != null && (sp.CancelledByLifecycle || sp.Generation != _flowGeneration)) || gen != _flowGeneration;
                if (sp != null && ReferenceEquals(_pendingCardPick, sp))
                {
                    _pendingCardPick = null;
                }
                Trace("UPGRADE-SELECT-ERROR " + ex.GetType().Name + ": " + ex.Message + " attempt=" + attempt);
                if (gen != _flowGeneration)
                {
                    return new CardPickResult(UiWaitOutcome.Interrupted, null);
                }
                if (interrupted && attempt == 0)
                {
                    await Task.Delay(120);
                    continue;
                }
                return new CardPickResult(UiWaitOutcome.Unavailable, null);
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
        return new CardPickResult(UiWaitOutcome.Unavailable, null);
    }

    private static async Task<CardPickResult> SelectCardForRemovalAsync(Player player)
    {
        int gen = _flowGeneration;
        for (int attempt = 0; attempt < 2; attempt++)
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
                if (gen != _flowGeneration)
                {
                    return new CardPickResult(UiWaitOutcome.Interrupted, null);
                }
                CardPickResult r = FinishSelectorCardPick(selection.FirstOrDefault(), "REMOVE-SELECT");
                if (r.Outcome == UiWaitOutcome.Interrupted && attempt == 0)
                {
                    Trace("REMOVE-SELECT lifecycle-interrupted → retry attempt=1");
                    await Task.Delay(120);
                    continue;
                }
                return r.Outcome == UiWaitOutcome.Interrupted ? new CardPickResult(UiWaitOutcome.Unavailable, null) : r;
            }
            catch (Exception ex)
            {
                PendingCardPick? sp = _pendingCardPick;
                bool interrupted = ex is OperationCanceledException || (sp != null && (sp.CancelledByLifecycle || sp.Generation != _flowGeneration)) || gen != _flowGeneration;
                if (sp != null && ReferenceEquals(_pendingCardPick, sp))
                {
                    _pendingCardPick = null;
                }
                Trace("REMOVE-SELECT-ERROR " + ex.GetType().Name + ": " + ex.Message + " attempt=" + attempt);
                if (gen != _flowGeneration)
                {
                    return new CardPickResult(UiWaitOutcome.Interrupted, null);
                }
                if (interrupted && attempt == 0)
                {
                    await Task.Delay(120);
                    continue;
                }
                return new CardPickResult(UiWaitOutcome.Unavailable, null);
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
        return new CardPickResult(UiWaitOutcome.Unavailable, null);
    }

    private static async Task GrantUpgradeRecordAsync(Player player, TrialRewardRecord item)
    {
        if (item.Status == RsPending)
        {
            item.Status = RsGranting;
            ReplaceRewardRecord(item);
            await SaveAsync();
        }
        if (string.IsNullOrEmpty(item.TargetJson))
        {
            CardPickResult pick = await SelectCardForUpgradeAsync(player);
            if (pick.Outcome == UiWaitOutcome.Interrupted)
            {
                Trace("REWARD upgrade interrupted (run/lifecycle) id=" + item.Id);
                return;
            }
            CardModel? target = pick.Outcome == UiWaitOutcome.Completed ? pick.Card : null;
            if (target == null)
            {
                item.Status = RsSkipped;
                item.Summary = pick.Outcome == UiWaitOutcome.Unavailable ? "强化选择界面不可用，跳过强化" : "未选择强化卡牌";
                ReplaceRewardRecord(item);
                await SaveAsync();
                Trace("REWARD upgrade skipped id=" + item.Id + " outcome=" + pick.Outcome);
                return;
            }
            item.TargetJson = CardToJson(target);
            item.ModelId = target.Id.Entry;
            item.BeforeLevel = target.CurrentUpgradeLevel;
            item.Index = DeckIndexOf(player, target);
            _rewardCardRefs[item.Id] = target;
            ReplaceRewardRecord(item);
            await SaveAsync();
            Trace($"REWARD upgrade target id={item.Id} card={target.Id.Entry} beforeLevel={item.BeforeLevel} index={item.Index}");
        }
        CardModel? card = ResolveCardRef(player, item);
        if (card == null)
        {
            item.Status = RsSkipped;
            item.Summary = "强化目标已不在牌组";
            ReplaceRewardRecord(item);
            await SaveAsync();
            return;
        }
        if (card.CurrentUpgradeLevel > item.BeforeLevel)
        {
            // 已强化（中间态重放）——不重复强化
            item.Status = RsGranted;
            item.Index = DeckIndexOf(player, card);
            item.Summary = "强化：" + CardTitle(card);
            ReplaceRewardRecord(item);
            await SaveAsync();
            return;
        }
        CardCmd.Upgrade(card, CardPreviewStyle.None);
        if (card.CurrentUpgradeLevel <= item.BeforeLevel)
        {
            // 战斗结束流程中 IsEnding 可能为 true 导致 CardCmd.Upgrade 跳过：走卡牌自身的强化入口
            card.UpgradeInternal();
            card.FinalizeUpgradeInternal();
        }
        if (card.CurrentUpgradeLevel > item.BeforeLevel)
        {
            item.Status = RsGranted;
            item.Index = DeckIndexOf(player, card);
            item.Summary = "强化：" + CardTitle(card) + "（" + item.BeforeLevel + "→" + card.CurrentUpgradeLevel + "）";
        }
        else
        {
            item.Status = RsSkipped;
            item.Summary = "强化未生效：" + CardTitle(card);
        }
        ReplaceRewardRecord(item);
        await SaveAsync();
        Trace($"REWARD upgrade granted id={item.Id} card={card.Id.Entry} level={card.CurrentUpgradeLevel} status={item.Status}");
    }

    private static CardModel? ResolveRemoveTargetForDeletion(Player player, TrialRewardRecord item)
    {
        if (_rewardCardRefs.TryGetValue(item.Id, out CardModel? cached) && cached != null && cached.Pile != null && cached.Pile.Type == PileType.Deck)
        {
            return cached;
        }
        IReadOnlyList<CardModel> deck = player.Deck.Cards;
        if (item.Index >= 0 && item.Index < deck.Count)
        {
            CardModel c = deck[item.Index];
            if (c.Id.Entry == item.ModelId && c.CurrentUpgradeLevel == item.BeforeLevel)
            {
                _rewardCardRefs[item.Id] = c;
                return c;
            }
        }
        return null;
    }

    private static async Task GrantRemoveRecordAsync(Player player, TrialRewardRecord item)
    {
        if (item.Status == RsPending)
        {
            CardPickResult pick = await SelectCardForRemovalAsync(player);
            if (pick.Outcome == UiWaitOutcome.Interrupted)
            {
                Trace("REWARD remove interrupted (run/lifecycle) id=" + item.Id);
                return;
            }
            CardModel? target = pick.Outcome == UiWaitOutcome.Completed ? pick.Card : null;
            if (target == null)
            {
                item.Status = RsSkipped;
                item.Summary = pick.Outcome == UiWaitOutcome.Unavailable ? "删牌选择界面不可用，跳过删牌" : "未删除卡牌";
                ReplaceRewardRecord(item);
                await SaveAsync();
                Trace("REWARD remove skipped id=" + item.Id + " outcome=" + pick.Outcome);
                return;
            }
            item.TargetJson = CardToJson(target);
            item.ModelId = target.Id.Entry;
            item.BeforeLevel = target.CurrentUpgradeLevel;
            item.Index = DeckIndexOf(player, target);
            _rewardCardRefs[item.Id] = target;
            item.Status = RsGranting;
            ReplaceRewardRecord(item);
            await SaveAsync();
            Trace($"REWARD remove target id={item.Id} card={target.Id.Entry} lvl={item.BeforeLevel} index={item.Index} deckCount={player.Deck.Cards.Count}");
        }
        if (item.Status != RsGranting)
        {
            return;
        }
        CardModel? target2 = ResolveRemoveTargetForDeletion(player, item);
        if (target2 == null)
        {
            item.Status = RsSkipped;
            item.Summary = "删牌目标已不在牌组";
            ReplaceRewardRecord(item);
            await SaveAsync();
            return;
        }
        string title = CardTitle(target2);
        // 在删除之前按对象引用确定「同一张卡」上的其它奖励记录（强化/奖励卡）：删除会让其它记录的 Deck 索引左移，
        // 事后用索引比较会把另一张同 Id 的卡误认成被删卡。这里记下它们的稳定 ID，写进各自的 LinkedRemoveId。
        List<string> linkedIds = new List<string>();
        foreach (TrialRewardRecord other in GetRewardRecords())
        {
            if (other.Id == item.Id || other.Status != RsGranted || (other.Kind != RKUpgrade && other.Kind != RKCard))
            {
                continue;
            }
            CardModel? linkedCard = ResolveCardRef(player, other);
            if (linkedCard != null && ReferenceEquals(linkedCard, target2))
            {
                linkedIds.Add(other.Id);
            }
        }
        await CardPileCmd.RemoveFromDeck(target2);
        item.DeckCountAfter = player.Deck.Cards.Count;
        item.Status = RsGranted;
        // 保留删除前索引（仅作诊断信息；回滚重关联只认 LinkedRemoveId）
        item.Summary = "删除卡牌：" + title;
        _rewardCardRefs.Remove(item.Id);
        ReplaceRewardRecord(item);
        foreach (string linkedId in linkedIds)
        {
            List<TrialRewardRecord> allNow = GetRewardRecords();
            TrialRewardRecord? linkedRec = allNow.FirstOrDefault(r => r.Id == linkedId);
            if (linkedRec != null)
            {
                linkedRec.LinkedRemoveId = item.Id;
                StoreRewardRecords(allNow);
            }
        }
        await SaveAsync();
        Trace($"REWARD remove granted id={item.Id} removed={target2.Id.Entry} beforeIndex={item.Index} lvl={item.BeforeLevel} deckCountAfter={item.DeckCountAfter} linked=[" + string.Join(",", linkedIds) + "]");
    }

    // ---------------- 全部奖励完成后的决策 / 结束 / 全通 ----------------

    private static async Task AfterRoundRewardsCompleteAsync(Player player, int round)
    {
        int gen = _flowGeneration;
        IRunState run = player.RunState;
        if (round >= GrailTrialConfig.RoundCount)
        {
            await CompleteTrialSuccessAsync(player, round);
            return;
        }
        string cat = VictoryLineCategory(round);
        string rawLine = PickLine(player, cat);
        _state.LastVictoryLine = rawLine;
        await SaveAsync();
        if (gen != _flowGeneration)
        {
            Trace("DECISION aborted before ask (generation changed) round=" + round);
            return;
        }
        TrialChoiceResult decision = await AskContinueOrClaimAsync(round);
        if (decision.Outcome == UiWaitOutcome.Interrupted)
        {
            // run 已切换/读档/恢复重置：旧流程中止（不继续下一轮、不结束）；活跃状态保持不变，由新场景的恢复驱动接管。
            Trace("DECISION interrupted (generation changed) round=" + round);
            return;
        }
        // 正常游戏 UI 不可用：保守回退为「结束试炼，保留奖励」——不再进入下一轮、不再发放任何奖励、返回地图，避免卡在战斗结束界面。
        bool end = decision.Outcome == UiWaitOutcome.Unavailable || decision.Value;
        if (decision.Outcome == UiWaitOutcome.Unavailable)
        {
            Trace("DECISION-FALLBACK end-retain-rewards round=" + round + " (decision UI unavailable)");
        }
        Trace($"DECISION round={round} end={end} cat={cat} line=[{rawLine}] outcome={decision.Outcome}");
        if (end)
        {
            await FinishTrialSuccessAsync(player, round, true);
            return;
        }
        int next = round + 1;
        _state.Round = next;
        await SaveAsync();
        if (gen != _flowGeneration)
        {
            Trace("CONTINUE aborted after save (generation changed)");
            return;
        }
        Trace("CONTINUE next=" + next);
        string tauntRaw = PickLine(player, CatStartTaunt);
        _state.LastStartLine = tauntRaw;
        await SaveAsync();
        if (gen != _flowGeneration)
        {
            Trace("CONTINUE aborted before notice (generation changed)");
            return;
        }
        UiWaitOutcome notice = await ShowNoticeAsync(RoundStartText(next, tauntRaw, player));
        if (notice == UiWaitOutcome.Interrupted || gen != _flowGeneration)
        {
            Trace("CONTINUE notice interrupted (generation changed) — old flow stops");
            return;
        }
        await SaveAsync();
        if (gen != _flowGeneration)
        {
            return;
        }
        await LaunchRoundAsync(player, next);
    }

    /// <summary>玩家选择「结束试炼，保留奖励」（第 1~5 轮）：不重复发放、保留已得奖励、标记本幕成功、重置连败计数、返回地图。</summary>
    private static async Task FinishTrialSuccessAsync(Player player, int round, bool abandoned)
    {
        int gen = _flowGeneration;
        IRunState run = player.RunState;
        string rawLine = PickLine(player, CatAbandon);
        _state.ClaimedActs = AddClaimedAct(_state.ClaimedActs, ActKey(run));
        _state.Active = false;
        _state.Claiming = false;
        _state.Round = 0;
        _state.CompletedRounds = 0;
        _state.ClaimTarget = 0;
        _state.ClaimGrantedThrough = 0;
        _state.CurrentAct = "";
        _state.ExtraChoices = "";
        _state.ConsecutiveFailures = 0;
        _state.RewardsJson = "";
        _state.LastEndLine = rawLine;
        await SaveAsync();
        if (gen != _flowGeneration)
        {
            Trace("TRIAL-END aborted after save (generation changed)");
            return;
        }
        Trace($"TRIAL-END round={round} claimedActs=[{_state.ClaimedActs}] streak={_state.ConsecutiveFailures} line=[{rawLine}]");
        UiWaitOutcome notice = await ShowNoticeAsync(EndTrialText(rawLine, player));
        if (notice == UiWaitOutcome.Interrupted || gen != _flowGeneration)
        {
            Trace("TRIAL-END notice interrupted (generation changed) — old flow stops");
            return;
        }
        await SaveAsync();
        if (gen != _flowGeneration)
        {
            return;
        }
        await ReturnToMapAsync();
    }

    /// <summary>第 6 轮全部奖励处理完成后自动结算成功：标记本幕成功、重置连败计数、显示全通彩蛋提示并返回地图。</summary>
    private static async Task CompleteTrialSuccessAsync(Player player, int round)
    {
        int gen = _flowGeneration;
        IRunState run = player.RunState;
        string rawLine = PickLine(player, CatAllClear);
        _state.ClaimedActs = AddClaimedAct(_state.ClaimedActs, ActKey(run));
        _state.Active = false;
        _state.Claiming = false;
        _state.Round = 0;
        _state.CompletedRounds = 0;
        _state.ClaimTarget = 0;
        _state.ClaimGrantedThrough = 0;
        _state.CurrentAct = "";
        _state.ExtraChoices = "";
        _state.ConsecutiveFailures = 0;
        _state.RewardsJson = "";
        _state.LastFinalLine = rawLine;
        await SaveAsync();
        if (gen != _flowGeneration)
        {
            Trace("FINAL-PASS aborted after save (generation changed)");
            return;
        }
        Trace($"FINAL-PASS claimedActs=[{_state.ClaimedActs}] streak={_state.ConsecutiveFailures} line=[{rawLine}]");
        UiWaitOutcome notice = await ShowNoticeAsync(FinalVictoryText(rawLine, player));
        if (notice == UiWaitOutcome.Interrupted || gen != _flowGeneration)
        {
            Trace("FINAL-PASS notice interrupted (generation changed) — old flow stops");
            return;
        }
        await SaveAsync();
        if (gen != _flowGeneration)
        {
            return;
        }
        await ReturnToMapAsync();
    }

    // ---------------- 失败处理（回滚 -> 扣最大生命 -> 回满 -> 保存最终失败状态 -> 地图 -> 失败台词） ----------------

    /// <summary>失败回滚驱动（后台执行；读档后也可由 TryResumeAfterLoadAsync 重新驱动）。</summary>
    public static async Task DriveFailureAsync(Player player)
    {
        if (_failureDriveRunning)
        {
            Trace("FAILURE-DRIVE skip (already running)");
            return;
        }
        _failureDriveRunning = true;
        int gen = _flowGeneration;
        try
        {
            IRunState run = player.RunState;
            EnsureBound(run);
            if (gen != _flowGeneration)
            {
                Trace("FAILURE-DRIVE aborted (run changed at entry)");
                return;
            }
            if (_state.FailPhase == "notice")
            {
                await ShowFailureNoticeAsync(player);
                return;
            }
            if (_state.FailPhase != "processing")
            {
                return;
            }
            int round = _state.FailRound;
            await Task.Yield();
            await Task.Delay(120);
            if (gen != _flowGeneration)
            {
                Trace("FAILURE-DRIVE aborted after delay (generation changed)");
                return;
            }
            // 回滚期间保证玩家处于存活态（IsDead = CurrentHp<=0 会让 CardPileCmd.Add 拒绝加牌）；最终会回满
            if (player.Creature.CurrentHp < 1)
            {
                try
                {
                    await CreatureCmd.SetCurrentHp(player.Creature, 1m);
                }
                catch (Exception ex)
                {
                    Trace("FAILED-HP-PRE-ERROR " + ex.GetType().Name + ": " + ex.Message);
                }
            }
            // 1) 逐项撤回奖励（中途每项落盘；有未完成项则停在这里，等待下次驱动继续）
            bool allDone = await RevokeAllRewardsAsync(player, gen);
            if (gen != _flowGeneration)
            {
                Trace("FAILURE-DRIVE aborted after rollback (generation changed)");
                return;
            }
            if (!allDone)
            {
                Trace("FAILED-DRIVE rollback incomplete; stop before penalty");
                await SaveAsync();
                return;
            }
            // 2) 按失败轮次扣最大生命（最低 1），再把当前生命恢复到扣除后的新最大生命值
            int penalty = GrailTrialConfig.MaxHpPenaltyForRound(round);
            int oldMax = player.Creature.MaxHp;
            int oldHp = player.Creature.CurrentHp;
            int targetMax = Math.Max(GrailTrialConfig.MinMaxHp, oldMax - penalty);
            try
            {
                await CreatureCmd.SetMaxHp(player.Creature, targetMax);
            }
            catch (Exception ex)
            {
                Trace("SET-MAXHP-ERROR " + ex.GetType().Name + ": " + ex.Message);
            }
            try
            {
                await CreatureCmd.SetCurrentHp(player.Creature, player.Creature.MaxHp);
            }
            catch (Exception ex)
            {
                Trace("SET-HP-ERROR " + ex.GetType().Name + ": " + ex.Message);
            }
            if (player.Creature.CurrentHp < player.Creature.MaxHp)
            {
                try
                {
                    await CreatureCmd.Heal(player.Creature, (decimal)(player.Creature.MaxHp - player.Creature.CurrentHp), false);
                }
                catch (Exception ex)
                {
                    Trace("FAILED-HP-HEAL-ERROR " + ex.GetType().Name + ": " + ex.Message);
                }
            }
            if (player.Creature.CurrentHp > player.Creature.MaxHp)
            {
                try
                {
                    await CreatureCmd.SetCurrentHp(player.Creature, player.Creature.MaxHp);
                }
                catch
                {
                }
            }
            if (player.Creature.MaxHp >= 1 && player.Creature.CurrentHp < 1)
            {
                try
                {
                    await CreatureCmd.SetCurrentHp(player.Creature, 1m);
                }
                catch
                {
                }
            }
            if (gen != _flowGeneration)
            {
                Trace("FAILURE-DRIVE aborted after hp restore (generation changed)");
                return;
            }
            // 3) 保存最终失败状态（进度清零、奖励记录清空、当前篝火坐标）
            _state.Round = 0;
            _state.CompletedRounds = 0;
            _state.ClaimTarget = 0;
            _state.ClaimGrantedThrough = 0;
            _state.CurrentAct = "";
            _state.ExtraChoices = "";
            _state.Active = false;
            _state.Claiming = false;
            _state.RewardsJson = "";
            _state.FailedAt = CoordKey(run);
            _state.FailPhase = "notice";
            await SaveAsync();
            if (gen != _flowGeneration)
            {
                Trace("FAILURE-DRIVE aborted after final save (generation changed)");
                return;
            }
            Trace($"FAILED round={round} penalty={penalty} hp={oldHp}->{player.Creature.CurrentHp}/{player.Creature.MaxHp} max={oldMax}->{player.Creature.MaxHp} streak={_state.ConsecutiveFailures} failedAt={_state.FailedAt} state={_state.Serialize()}");
            // 4) 结束战斗并返回地图流程、显示失败台词与惩罚说明
            try
            {
                await RunManager.Instance.EnterRoom(new MapRoom());
                if (gen != _flowGeneration)
                {
                    Trace("FAILURE-DRIVE aborted after room change (generation changed)");
                    return;
                }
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
            await ShowFailureNoticeAsync(player);
        }
        catch (Exception ex)
        {
            Trace("FAILED-DRIVE-ERROR " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
            if (gen == _flowGeneration)
            {
                // 回滚未完成（failphase 仍为 processing）时不能扣血/清进度；但至少保证界面回到可操作的地图，等待读档/下次恢复继续回滚。
                try
                {
                    await ReturnToMapAsync();
                }
                catch (Exception ex2)
                {
                    Trace("FAILED-DRIVE-EXIT-ERROR " + ex2.GetType().Name + ": " + ex2.Message);
                }
            }
        }
        finally
        {
            if (gen == _flowGeneration)
            {
                _failureDriveRunning = false;
            }
            else
            {
                Trace("FAILURE-DRIVE old-generation exit (generation=" + gen + " now=" + _flowGeneration + ")");
            }
        }
    }

    private static async Task ShowFailureNoticeAsync(Player player)
    {
        if (_state.FailPhase != "notice")
        {
            return;
        }
        int gen = _flowGeneration;
        int round = _state.FailRound;
        int penalty = GrailTrialConfig.MaxHpPenaltyForRound(round);
        string text = FailureText(round, penalty, player.Creature.MaxHp) + "\n\n「" + ResolveUser(_state.FailLine, player) + "」";
        _state.LastFailureText = text;
        Trace("FAILED-NOTICE round=" + round + " text=[" + text.Replace("\n", " / ") + "]");
        await SaveAsync();
        if (gen != _flowGeneration)
        {
            return;
        }
        UiWaitOutcome notice = await ShowNoticeAsync(text);
        if (notice == UiWaitOutcome.Interrupted || gen != _flowGeneration)
        {
            // 读档/场景切换打断了提示：保持 failphase=notice，新场景的恢复驱动会重新显示；旧流程不写新状态。
            Trace("FAILED-NOTICE interrupted (generation changed) — keep failphase=notice");
            return;
        }
        if (notice == UiWaitOutcome.Unavailable)
        {
            // 正常游戏 UI 不可用：不能永远停在 notice（否则所有篝火永久禁用）；提示跳过并记 done。
            Trace("FAILED-NOTICE UI unavailable → mark done");
        }
        _state.FailPhase = "done";
        await SaveAsync();
        Trace("FAILED-DONE");
    }

    /// <summary>逐项逆序撤回已发奖励。返回 true 表示所有记录都已终结（没有仍为 granted/revoking 的项）。</summary>
    private static async Task<bool> RevokeAllRewardsAsync(Player player, int gen)
    {
        List<TrialRewardRecord> list = GetRewardRecords();
        if (list.Count == 0)
        {
            return true;
        }
        ResolveRewardRefsForRollback(player, list);
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (gen != _flowGeneration)
            {
                Trace("REVOKE aborted (generation changed) before item index=" + i);
                return false;
            }
            TrialRewardRecord item = list[i];
            if (item.Status == RsRevoked || item.Status == RsConsumed || item.Status == RsSkipped)
            {
                continue;
            }
            if (item.Status == RsPending || item.Status == RsGranting)
            {
                // 失败时尚未发放完成（或从未发放）的奖励：没有东西可撤回，直接标记
                item.Status = RsRevoked;
                item.Summary = (string.IsNullOrEmpty(item.Summary) ? "" : item.Summary + "；") + "未发放，无需撤回";
                ReplaceRewardRecord(item);
                await SaveAsync();
                continue;
            }
            if (item.Status != RsGranted && item.Status != RsRevoking)
            {
                continue;
            }
            try
            {
                await RevokeRecordAsync(player, item, gen);
            }
            catch (Exception ex)
            {
                Trace("REVOKE-ERROR id=" + item.Id + " kind=" + item.Kind + " " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
            }
        }
        List<TrialRewardRecord> after = GetRewardRecords();
        return !after.Any(r => r.Status == RsGranted || r.Status == RsRevoking);
    }

    private static async Task RevokeRecordAsync(Player player, TrialRewardRecord item, int gen)
    {
        int prevGuard = _recordWriteGeneration;
        _recordWriteGeneration = gen;
        try
        {
            switch (item.Kind)
            {
                case RKHeal:
                    // 回血不单独撤销：失败结算会按新最大生命值回满，回血奖励的临时收益自然被覆盖
                    item.Status = RsRevoked;
                    item.Summary = (string.IsNullOrEmpty(item.Summary) ? "恢复生命" : item.Summary) + "；回血收益由失败后回满覆盖，不单独撤销";
                    ReplaceRewardRecord(item);
                    await SaveAsync();
                    break;
                case RKGold:
                    await RevokeGoldAsync(player, item);
                    break;
                case RKPotion:
                    await RevokePotionAsync(player, item);
                    break;
                case RKCard:
                    await RevokeCardRewardAsync(player, item);
                    break;
                case RKRelic:
                    await RevokeRelicAsync(player, item);
                    break;
                case RKUpgrade:
                    await RevokeUpgradeAsync(player, item);
                    break;
                case RKRemove:
                    await RevokeRemoveCardAsync(player, item);
                    break;
                default:
                    item.Status = RsRevoked;
                    item.Summary = (string.IsNullOrEmpty(item.Summary) ? "" : item.Summary + "；") + "无需撤回";
                    ReplaceRewardRecord(item);
                    await SaveAsync();
                    break;
            }
        }
        finally
        {
            _recordWriteGeneration = prevGuard;
        }
    }

    private static async Task RevokeGoldAsync(Player player, TrialRewardRecord item)
    {
        item.Status = RsRevoking;
        ReplaceRewardRecord(item);
        await SaveAsync();
        int amount = Math.Max(0, item.Amount);
        int before = player.Gold;
        if (amount > 0)
        {
            await PlayerCmd.LoseGold(amount, player, GoldLossType.Lost);
        }
        int lost = before - player.Gold;
        item.ActualRevoked = lost;
        item.Status = RsRevoked;
        item.Summary = $"金币 +{item.Amount} 已撤回 -{lost}" + (lost < amount ? "（金币不足，未能全额撤回）" : "");
        item.Detail = "gold requested=" + amount + " actual=" + lost;
        ReplaceRewardRecord(item);
        await SaveAsync();
        Trace($"REVOKE gold id={item.Id} requested={amount} actual={lost} gold={player.Gold}");
    }

    private static async Task RevokePotionAsync(Player player, TrialRewardRecord item)
    {
        item.Status = RsRevoking;
        ReplaceRewardRecord(item);
        await SaveAsync();
        PotionModel? potion = ResolvePotionRef(player, item);
        if (potion == null)
        {
            item.Status = RsConsumed;
            item.Summary = (string.IsNullOrEmpty(item.Summary) ? "药水" : item.Summary) + "；已使用或已丢弃，不撤回（不逆转已产生的效果）";
            ReplaceRewardRecord(item);
            await SaveAsync();
            Trace($"REVOKE potion id={item.Id} not-held (consumed) model={item.ModelId}");
            return;
        }
        string entry = potion.Id.Entry;
        await PotionCmd.Discard(potion);
        item.Status = RsRevoked;
        item.Summary = "药水 " + entry + " 已撤回";
        ReplaceRewardRecord(item);
        await SaveAsync();
        Trace($"REVOKE potion id={item.Id} discarded={entry} remaining=[" + string.Join(",", player.Potions.Select(p => p.Id.Entry)) + "]");
    }

    private static List<CardPile> AllPiles(Player player)
    {
        List<CardPile> piles = new List<CardPile>();
        try
        {
            piles.Add(player.Deck);
            if (player.PlayerCombatState != null)
            {
                foreach (CardPile pile in player.PlayerCombatState.AllPiles)
                {
                    if (pile != null && !piles.Contains(pile))
                    {
                        piles.Add(pile);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Trace("ALL-PILES-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        return piles;
    }

    private static async Task RevokeCardRewardAsync(Player player, TrialRewardRecord item)
    {
        item.Status = RsRevoking;
        ReplaceRewardRecord(item);
        await SaveAsync();
        CardModel? card = null;
        if (_rewardCardRefs.TryGetValue(item.Id, out CardModel? cached) && cached != null)
        {
            card = cached;
        }
        else
        {
            IReadOnlyList<CardModel> deck = player.Deck.Cards;
            if (item.Index >= 0 && item.Index < deck.Count && deck[item.Index].Id.Entry == item.ModelId)
            {
                card = deck[item.Index];
                _rewardCardRefs[item.Id] = card;
            }
        }
        bool removed = false;
        if (card != null)
        {
            // 1) 长期牌组中的那张奖励卡
            try
            {
                if (card.Pile != null && card.Pile.Type == PileType.Deck)
                {
                    await CardPileCmd.RemoveFromDeck(card, showPreview: false);
                    removed = true;
                }
            }
            catch (Exception ex)
            {
                Trace("REVOKE-CARD-DECK-ERROR id=" + item.Id + " " + ex.GetType().Name + ": " + ex.Message);
            }
            // 2) 战斗中可能被移到其他牌堆的同一实例 / 由它生成的战斗克隆 / 复制牌
            foreach (CardPile pile in AllPiles(player))
            {
                if (!pile.IsCombatPile)
                {
                    continue;
                }
                foreach (CardModel c in pile.Cards.ToList())
                {
                    bool related;
                    try
                    {
                        related = ReferenceEquals(c, card) || ReferenceEquals(c.CloneOf, card) || ReferenceEquals(c.DupeOf, card);
                    }
                    catch
                    {
                        related = false;
                    }
                    if (!related)
                    {
                        continue;
                    }
                    try
                    {
                        await CardPileCmd.RemoveFromCombat(c, skipVisuals: false);
                        removed = true;
                        Trace($"REVOKE card combat pile={pile.Type} card={c.Id.Entry} tracked={item.Id}");
                    }
                    catch (Exception ex)
                    {
                        Trace("REVOKE-CARD-COMBAT-ERROR id=" + item.Id + " pile=" + pile.Type + " " + ex.GetType().Name + ": " + ex.Message);
                    }
                }
            }
        }
        if (removed)
        {
            item.Status = RsRevoked;
            item.Summary = (string.IsNullOrEmpty(item.Summary) ? "卡牌" : item.Summary) + " 已撤回（只移除本次试炼添加的那张）";
            item.Index = -1;
            _rewardCardRefs.Remove(item.Id);
        }
        else
        {
            item.Status = RsConsumed;
            item.Summary = (string.IsNullOrEmpty(item.Summary) ? "卡牌" : item.Summary) + "；奖励卡已不在牌组（未找到），未撤回";
            item.Index = -1;
            _rewardCardRefs.Remove(item.Id);
        }
        ReplaceRewardRecord(item);
        await SaveAsync();
        Trace($"REVOKE card id={item.Id} status={item.Status} model={item.ModelId} deckCount={player.Deck.Cards.Count}");
    }

    private static async Task RevokeRelicAsync(Player player, TrialRewardRecord item)
    {
        item.Status = RsRevoking;
        ReplaceRewardRecord(item);
        await SaveAsync();
        RelicModel? relic = ResolveRelicRef(player, item);
        if (relic == null)
        {
            item.Status = RsConsumed;
            item.Summary = (string.IsNullOrEmpty(item.Summary) ? "遗物" : item.Summary) + "；已不在身上（未找到奖励实例），未撤回";
            ReplaceRewardRecord(item);
            await SaveAsync();
            Trace($"REVOKE relic id={item.Id} not-found model={item.ModelId}");
            return;
        }
        string entry = relic.Id.Entry;
        await RelicCmd.Remove(relic);
        item.Status = RsRevoked;
        item.Summary = "遗物 " + entry + " 已撤回（只移除本次试炼添加的那个实例）";
        item.Index = -1;
        _rewardRelicRefs.Remove(item.Id);
        ReplaceRewardRecord(item);
        await SaveAsync();
        Trace($"REVOKE relic id={item.Id} removed={entry} owned=[" + string.Join(",", player.Relics.Select(r => r.Id.Entry)) + "]");
    }

    private static async Task RevokeUpgradeAsync(Player player, TrialRewardRecord item)
    {
        item.Status = RsRevoking;
        ReplaceRewardRecord(item);
        await SaveAsync();
        CardModel? card = ResolveCardRef(player, item);
        if (card == null)
        {
            item.Status = RsConsumed;
            item.Summary = (string.IsNullOrEmpty(item.Summary) ? "强化" : item.Summary) + "；目标卡已不在牌组，无法撤销";
            ReplaceRewardRecord(item);
            await SaveAsync();
            Trace($"REVOKE upgrade id={item.Id} target-not-found model={item.ModelId}");
            return;
        }
        int before = card.CurrentUpgradeLevel;
        string note;
        if (before > item.BeforeLevel)
        {
            // 只撤销本次试炼增加的那一级（不重置到试炼开始时的整卡状态）
            card.DowngradeInternal(1);
            note = $"强化 {card.Id.Entry} 撤销一级（{before}→{card.CurrentUpgradeLevel}，强化前等级 {item.BeforeLevel}）";
        }
        else
        {
            note = $"强化 {card.Id.Entry} 当前等级 {before} 不高于强化前等级 {item.BeforeLevel}，无需撤销";
        }
        item.Status = RsRevoked;
        item.Summary = (string.IsNullOrEmpty(item.Summary) ? "" : item.Summary + "；") + note;
        item.Index = DeckIndexOf(player, card);
        ReplaceRewardRecord(item);
        await SaveAsync();
        Trace($"REVOKE upgrade id={item.Id} card={card.Id.Entry} level={before}->{card.CurrentUpgradeLevel} beforeLevel={item.BeforeLevel}");
    }

    /// <summary>
    /// 删牌回滚恢复成功后，把「同一张被删卡」上的其它奖励记录（奖励卡 / 强化）重新关联到恢复出的新实例：
    /// 回滚逆序执行时先恢复被删卡，再撤销同一张卡上的奖励或强化；若不重关联，旧引用指向已移除的旧对象，
    /// 会导致恢复出的卡仍带着试炼强化（或应撤回的奖励卡留在牌组）。匹配条件：同一 Id、同一删除前索引。
    /// </summary>
    private static void RelinkRecordsToRestoredCard(Player player, CardModel restored, TrialRewardRecord removeItem, int deletedIndex, int restoredIndex)
    {
        if (restoredIndex < 0)
        {
            return;
        }
        List<TrialRewardRecord> all = GetRewardRecords();
        bool changed = false;
        foreach (TrialRewardRecord rec in all)
        {
            if (rec.Id == removeItem.Id)
            {
                continue;
            }
            if (rec.Status != RsGranted && rec.Status != RsRevoking)
            {
                continue;
            }
            // 只有删牌当下按对象引用确认「同一张卡」的记录才会带 LinkedRemoveId——绝不能用删除后刷新过的 Deck 索引判断
            bool sameDeletedCard = (rec.Kind == RKUpgrade || rec.Kind == RKCard) && rec.LinkedRemoveId == removeItem.Id;
            if (!sameDeletedCard)
            {
                continue;
            }
            _rewardCardRefs[rec.Id] = restored;
            rec.Index = restoredIndex;
            changed = true;
            Trace($"REVOKE relink id={rec.Id} kind={rec.Kind} -> restoredIndex={restoredIndex}");
        }
        if (changed)
        {
            StoreRewardRecords(all);
        }
    }

    private static bool DeletedCardAlreadyRestored(Player player, TrialRewardRecord item)
    {
        try
        {
            SerializableCard? saved = CardSnapshotFromJson(item.TargetJson);
            if (saved == null)
            {
                return false;
            }
            IReadOnlyList<CardModel> deck = player.Deck.Cards;
            if (item.DeckCountAfter >= 0 && deck.Count == item.DeckCountAfter + 1 && deck.Count > 0)
            {
                return CardFingerprintEquals(deck[deck.Count - 1], saved);
            }
        }
        catch
        {
        }
        return false;
    }

    private static async Task RevokeRemoveCardAsync(Player player, TrialRewardRecord item)
    {
        item.Status = RsRevoking;
        ReplaceRewardRecord(item);
        await SaveAsync();
        if (string.IsNullOrEmpty(item.TargetJson))
        {
            item.Status = RsConsumed;
            item.Summary = "删除卡牌：缺少卡牌快照，无法恢复";
            ReplaceRewardRecord(item);
            await SaveAsync();
            return;
        }
        // 中间态：恢复卡已加入但状态还停在 revoking（极窄窗口）——防重复生成
        if (DeletedCardAlreadyRestored(player, item))
        {
            int deletedIndexMid = item.Index;
            int restoredMidIndex = player.Deck.Cards.Count - 1;
            CardModel restoredMidCard = restoredMidIndex >= 0 ? player.Deck.Cards[restoredMidIndex] : null;
            item.Status = RsRevoked;
            item.Summary = (string.IsNullOrEmpty(item.Summary) ? "删除卡牌" : item.Summary) + "；卡牌已恢复（跳过重复生成）";
            item.Index = restoredMidIndex;
            ReplaceRewardRecord(item);
            if (restoredMidCard != null)
            {
                RelinkRecordsToRestoredCard(player, restoredMidCard, item, deletedIndexMid, restoredMidIndex);
            }
            await SaveAsync();
            Trace("REVOKE remove already-restored id=" + item.Id + " restoredIndex=" + restoredMidIndex);
            return;
        }
        SerializableCard? saved = CardSnapshotFromJson(item.TargetJson);
        if (saved == null)
        {
            item.Status = RsConsumed;
            item.Summary = "删除卡牌：卡牌快照无法解析，无法恢复";
            ReplaceRewardRecord(item);
            await SaveAsync();
            return;
        }
        CardModel? restored = CardFromSnapshot(player, saved);
        if (restored == null)
        {
            throw new InvalidOperationException("restore card from snapshot failed: " + (saved.Id?.ToString() ?? "?"));
        }
        CardPileAddResult res = await CardPileCmd.Add(restored, PileType.Deck);
        if (!res.success)
        {
            throw new InvalidOperationException("add restored card to deck failed: " + restored.Id.Entry);
        }
        // 完整恢复原有获得层信息（CardPileCmd.Add 会把它写成当前层）
        try
        {
            restored.FloorAddedToDeck = saved.FloorAddedToDeck;
        }
        catch
        {
        }
        int deletedIndex = item.Index;
        item.Status = RsRevoked;
        int restoredNewIndex = DeckIndexOf(player, restored);
        item.Index = restoredNewIndex;
        item.Summary = "已恢复被删除的卡牌：" + CardTitle(restored) + "（强化等级 " + restored.CurrentUpgradeLevel + "）";
        ReplaceRewardRecord(item);
        // 同一张被删卡上若还有奖励卡记录或强化记录，重新关联到恢复出的新实例（回滚随后会继续撤销它们）
        RelinkRecordsToRestoredCard(player, restored, item, deletedIndex, restoredNewIndex);
        await SaveAsync();
        Trace($"REVOKE remove restored id={item.Id} card={restored.Id.Entry} lvl={restored.CurrentUpgradeLevel} deletedIndex={deletedIndex} deckIndex={item.Index} deckCount={player.Deck.Cards.Count}");
    }

    // ---------------- 读档恢复 ----------------

    /// <summary>
    /// 真实读档（NGame.LoadRun）完成后调用：等待界面就绪，再按持久化状态自动恢复未完成的发奖/回滚/失败提示。
    /// </summary>
    public static async Task AfterGameLoadRunAsync(IRunState? run, Task? loadTask)
    {
        try
        {
            if (loadTask != null)
            {
                await loadTask;
            }
        }
        catch (Exception ex)
        {
            Trace("LOADRUN-AWAIT-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        try
        {
            await Task.Delay(200);
        }
        catch
        {
        }
        try
        {
            await TryResumeAfterLoadAsync();
        }
        catch (Exception ex)
        {
            Trace("LOADRUN-RESUME-ERROR " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
        }
    }

    /// <summary>
    /// 恢复驱动：若处于回滚中则继续回滚；若处于失败提示阶段则重新显示提示；若本轮已胜利、处于奖励/决策阶段则继续发奖或显示决策。
    /// 回滚/失败处理中 IsRestSiteOptionEnabled 返回 false，不能绕过回滚直接开新挑战。
    /// </summary>
    public static async Task TryResumeAfterLoadAsync()
    {
        try
        {
            Initialize();
            IRunState? run = null;
            try
            {
                run = RunManager.Instance?.DebugOnlyGetState();
            }
            catch
            {
            }
            if (run == null)
            {
                return;
            }
            Player? player = FindLocalPlayer(run);
            if (player == null || !IsArtoria(player))
            {
                return;
            }
            EnsureBound(run);
            if (_state.FailPhase == "processing")
            {
                Trace("RECOVER failure-processing round=" + _state.FailRound + " streak=" + _state.ConsecutiveFailures);
                await DriveFailureAsync(player);
                return;
            }
            if (_state.FailPhase == "notice")
            {
                Trace("RECOVER failure-notice round=" + _state.FailRound);
                await ShowFailureNoticeAsync(player);
                return;
            }
            if (_state.Active && _state.Round >= 1 && _state.Round <= GrailTrialConfig.RoundCount && _state.CompletedRounds >= _state.Round)
            {
                Trace($"RECOVER reward-flow round={_state.Round} completed={_state.CompletedRounds} records={GetRewardRecords().Count}");
                await RunRewardFlowAsync(player);
                return;
            }
            Trace($"RECOVER noop active={_state.Active} round={_state.Round} completed={_state.CompletedRounds} failPhase={_state.FailPhase} recordCount={GetRewardRecords().Count}");
        }
        catch (Exception ex)
        {
            Trace("RECOVER-ERROR " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
        }
    }

    /// <summary>调试/测试：模拟进程重启后的恢复（清空运行时挂起界面与引用缓存，再从反序列化后的状态继续）。</summary>
    public static void DebugResetRuntimeForRecover()
    {
        // 模拟进程重启/读档：递增代际并用统一机制解除所有旧挂起 UI 任务（完成 TCS 为 Interrupted，旧异步链醒来后自行退出）。
        _flowGeneration++;
        InterruptPendingUi("recover-reset");
        _deathSettled = false;
        ResetRewardRuntimeForReload();
    }

    /// <summary>调试/测试：当前是否处于失败处理中（任何篝火都不能开新挑战）。</summary>
    public static bool IsFailureProcessing(IRunState run)
    {
        EnsureBound(run);
        return _state.FailPhase == "processing" || _state.FailPhase == "notice";
    }

    /// <summary>调试/测试：模拟「已确认失败并保存（failphase=processing）后立刻退出」——只做状态切换与保存，不启动后台回滚。</summary>
    public static async Task<bool> DebugBeginFailureStopAsync(Player player)
    {
        IRunState run = player.RunState;
        EnsureBound(run);
        if (!_state.Active || _state.FailPhase == "processing" || _state.FailPhase == "notice")
        {
            return false;
        }
        int round = Math.Clamp(_state.Round, 1, GrailTrialConfig.RoundCount);
        _state.ConsecutiveFailures += 1;
        _state.FailPhase = "processing";
        _state.FailRound = round;
        _state.FailLine = PickFailureLine(player, round, _state.ConsecutiveFailures);
        _state.Active = false;
        _state.Claiming = false;
        _state.Round = 0;
        _state.CompletedRounds = 0;
        _state.ClaimTarget = 0;
        _state.ClaimGrantedThrough = 0;
        _state.CurrentAct = "";
        _state.ExtraChoices = "";
        _state.FailedAt = CoordKey(run);
        if (player.Creature.CurrentHp < 1)
        {
            try
            {
                await CreatureCmd.SetCurrentHp(player.Creature, 1m);
            }
            catch
            {
            }
        }
        await SaveAsync();
        Trace($"DEBUG-FAIL-STOP round={round} streak={_state.ConsecutiveFailures} records={GetRewardRecords().Count} line=[{_state.FailLine}]");
        return true;
    }

    /// <summary>调试/测试：在 failphase=processing 状态下只撤回（逆序）一个仍为 granted 的奖励项，然后停住（模拟撤回多项途中退出）。</summary>
    public static async Task<int> DebugRevokeOneAsync(Player player)
    {
        IRunState run = player.RunState;
        EnsureBound(run);
        if (_state.FailPhase != "processing")
        {
            return -1;
        }
        List<TrialRewardRecord> list = GetRewardRecords();
        ResolveRewardRefsForRollback(player, list);
        for (int i = list.Count - 1; i >= 0; i--)
        {
            TrialRewardRecord item = list[i];
            if (item.Status == RsGranted)
            {
                await RevokeRecordAsync(player, item, _flowGeneration);
                Trace("DEBUG-REVOKE-ONE id=" + item.Id + " status=" + item.Status);
                return i;
            }
        }
        return -2;
    }

    /// <summary>调试/测试：扣除玩家金币（模拟试炼期间其它来源的花费），用于验证金币回滚不是快照恢复。</summary>
    public static async Task<int> DebugSpendGoldAsync(Player player, int amount)
    {
        int before = player.Gold;
        if (amount > 0)
        {
            await PlayerCmd.LoseGold(amount, player, GoldLossType.Spent);
        }
        await SaveAsync();
        Trace($"DEBUG-SPEND-GOLD before={before} spent={amount} after={player.Gold}");
        return player.Gold;
    }

    /// <summary>调试/测试：设置连续失败计数（只用于验证失败台词池与读档保留）。</summary>
    public static void DebugSetStreak(IRunState run, int streak)
    {
        Initialize();
        EnsureBound(run);
        _state.ConsecutiveFailures = Math.Max(0, streak);
    }

    /// <summary>调试/测试：当前内部状态序列化（与 Snapshot(run).Serialize() 等价）。</summary>
    public static string DebugSerializeState(IRunState run)
    {
        return Snapshot(run).Serialize();
    }

    /// <summary>本轮已发放奖励的记录摘要（用于胜利弹窗/调试输出）。</summary>
    public static List<string> RoundRewardSummaries(int round)
    {
        return GetRewardRecords()
            .Where(r => r.Round == round && r.Status == RsGranted && !string.IsNullOrEmpty(r.Summary))
            .Select(r => r.Summary)
            .ToList();
    }
}
