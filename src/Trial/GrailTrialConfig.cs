using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Rooms;

namespace Artoria.Trial;

/// <summary>
/// 圣杯试炼的集中配置（全部固定表都在这里，方便以后调整）：
///  · 六轮遭遇（按当前幕选择）：第 1、2 轮为当前幕原版普通遭遇（强于普通小怪、弱于精英）；
///    第 3-5 轮为当前幕原版怪物的合法组合（强于普通精英、弱于 Boss；见 GrailTrialCompositeEncounters）；
///    第 6 轮为当前幕原版合法 Boss 遭遇（层底 Boss 强度；仅作遭遇数据，试炼流程接管奖励与进度，不走 Boss 房间结算）；
///  · 基础奖励档位：第 1、2 轮普通小怪档；第 3-6 轮 Boss 档（刻意按 Boss 档，不回退为精英档）；
///  · 额外奖励：第 1、2 轮强化/回血二选一；第 3 轮罕见卡牌三选一；第 4 轮一个遗物 + 删除一张卡牌；
///    第 5 轮稀有卡牌三选一；第 6 轮遗物三选一；
///  · 失败轮次的最大生命扣除表（沿用旧版数值，本阶段不改）。
/// </summary>
public static class GrailTrialConfig
{
    public const int RoundCount = 6;

    /// <summary>最大生命值允许的最低值（失败惩罚不会把最大生命值降到这个值以下）。</summary>
    public const int MinMaxHp = 1;

    /// <summary>每轮失败一次性扣除的最大生命值（索引 = 失败轮次 - 1，不累加）。</summary>
    public static readonly int[] MaxHpPenaltyByRound = { 3, 5, 7, 10, 13, 16 };

    /// <summary>奖励类型（额外奖励）。</summary>
    public enum ExtraRewardKind
    {
        None = 0,
        HealOrUpgrade = 1,       // 强化卡牌、恢复生命，二选一
        UncommonCardChoice = 2,  // 罕见卡牌三选一
        RelicAndRemoveCard = 3,  // 获得一个遗物，并删除一张卡牌
        RareCardChoice = 4,      // 稀有卡牌三选一
        RelicChoice = 5          // 遗物三选一
    }

    /// <summary>基础奖励档位（按轮次）：第 1、2 轮普通小怪档；第 3-6 轮 Boss 档。</summary>
    public static RoomType BaseRewardRoomType(int round)
        => round >= 1 && round <= 2 ? RoomType.Monster : RoomType.Boss;

    public static ExtraRewardKind ExtraRewardForRound(int round) => round switch
    {
        1 or 2 => ExtraRewardKind.HealOrUpgrade,
        3 => ExtraRewardKind.UncommonCardChoice,
        4 => ExtraRewardKind.RelicAndRemoveCard,
        5 => ExtraRewardKind.RareCardChoice,
        6 => ExtraRewardKind.RelicChoice,
        _ => ExtraRewardKind.None,
    };

    public static string BaseRewardDescription(int round)
        => BaseRewardRoomType(round) == RoomType.Monster
            ? "普通战斗档：金币、药水（按原版普通战概率）、卡牌三选一"
            : "Boss 档：金币、药水（按原版 Boss 档规则）、卡牌三选一";

    public static string ExtraRewardDescription(int round) => ExtraRewardForRound(round) switch
    {
        ExtraRewardKind.HealOrUpgrade => "强化卡牌或恢复生命（二选一）",
        ExtraRewardKind.UncommonCardChoice => "罕见卡牌三选一",
        ExtraRewardKind.RelicAndRemoveCard => "获得一个遗物，并删除一张卡牌",
        ExtraRewardKind.RareCardChoice => "稀有卡牌三选一",
        ExtraRewardKind.RelicChoice => "遗物三选一",
        _ => "",
    };

    public static int MaxHpPenaltyForRound(int round)
        => round >= 1 && round <= MaxHpPenaltyByRound.Length ? MaxHpPenaltyByRound[round - 1] : MaxHpPenaltyByRound[^1];

    /// <summary>第 round 轮（1..6）在当前幕使用的遭遇（canonical，未 mutable）。</summary>
    public static EncounterModel GetEncounter(ActModel act, int round)
    {
        round = System.Math.Clamp(round, 1, RoundCount);
        switch (act)
        {
            case Overgrowth:
                return OvergrowthEncounter(round);
            case Hive:
                return HiveEncounter(round);
            case Underdocks:
                return UnderdocksEncounter(round);
            case Glory:
                return GloryEncounter(round);
        }
        return FallbackEncounter(act, round);
    }

    // 第一幕 Overgrowth：R1 FLYCONID_NORMAL（原版普通双怪 ~81HP）、R2 OVERGROWTH_CRAWLERS（原版普通双怪 ~95HP）
    private static EncounterModel OvergrowthEncounter(int round) => round switch
    {
        1 => ModelDb.Encounter<FlyconidNormal>(),
        2 => ModelDb.Encounter<OvergrowthCrawlers>(),
        3 => ModelDb.Encounter<GrailTrialOvergrowthR3>(),
        4 => ModelDb.Encounter<GrailTrialOvergrowthR4>(),
        5 => ModelDb.Encounter<GrailTrialOvergrowthR5>(),
        _ => ModelDb.Encounter<TheKinBoss>(),
    };

    // 第二幕 Hive：R1 BOWLBUGS_NORMAL（原版普通三怪 ~108HP）、R2 CHOMPERS_NORMAL（原版普通双怪 ~124HP）
    private static EncounterModel HiveEncounter(int round) => round switch
    {
        1 => ModelDb.Encounter<BowlbugsNormal>(),
        2 => ModelDb.Encounter<ChompersNormal>(),
        3 => ModelDb.Encounter<GrailTrialHiveR3>(),
        4 => ModelDb.Encounter<GrailTrialHiveR4>(),
        5 => ModelDb.Encounter<GrailTrialHiveR5>(),
        _ => ModelDb.Encounter<KaiserCrabBoss>(),
    };

    // 第三幕 Underdocks：R1 CORPSE_SLUGS_NORMAL（原版普通三怪 ~78HP）、R2 CULTISTS_NORMAL（原版普通双怪 ~91HP）
    private static EncounterModel UnderdocksEncounter(int round) => round switch
    {
        1 => ModelDb.Encounter<CorpseSlugsNormal>(),
        2 => ModelDb.Encounter<CultistsNormal>(),
        3 => ModelDb.Encounter<GrailTrialUnderdocksR3>(),
        4 => ModelDb.Encounter<GrailTrialUnderdocksR4>(),
        5 => ModelDb.Encounter<GrailTrialUnderdocksR5>(),
        _ => ModelDb.Encounter<WaterfallGiantBoss>(),
    };

    // 第四幕 Glory：R1 SCROLLS_OF_BITING_NORMAL（原版普通四怪 ~132HP）、R2 CONSTRUCT_MENAGERIE_NORMAL（原版普通三怪 ~185HP）
    private static EncounterModel GloryEncounter(int round) => round switch
    {
        1 => ModelDb.Encounter<ScrollsOfBitingNormal>(),
        2 => ModelDb.Encounter<ConstructMenagerieNormal>(),
        3 => ModelDb.Encounter<GrailTrialGloryR3>(),
        4 => ModelDb.Encounter<GrailTrialGloryR4>(),
        5 => ModelDb.Encounter<GrailTrialGloryR5>(),
        _ => ModelDb.Encounter<QueenBoss>(),
    };

    /// <summary>
    /// 未知 / 模组新增 Act 的兜底：第 6 轮优先取该 Act 自己的 Boss 遭遇，其余轮次从该 Act 的
    /// 弱普通 → 普通 → 精英 列表按顺序尽量凑 6 个不同遭遇（不跨幕）。
    /// </summary>
    private static EncounterModel FallbackEncounter(ActModel act, int round)
    {
        List<EncounterModel> all = act.AllEncounters.Where(e => e != null).ToList();
        if (round == RoundCount)
        {
            EncounterModel? boss = all.FirstOrDefault(e => e.RoomType == RoomType.Boss);
            if (boss != null)
            {
                return boss;
            }
        }
        List<EncounterModel> weak = all.Where(e => e.RoomType == RoomType.Monster && e.IsWeak).ToList();
        List<EncounterModel> regular = all.Where(e => e.RoomType == RoomType.Monster && !e.IsWeak).ToList();
        List<EncounterModel> elite = all.Where(e => e.RoomType == RoomType.Elite).ToList();
        List<EncounterModel> picks = new();
        AddRange(picks, weak);
        AddRange(picks, regular);
        AddRange(picks, elite);
        if (picks.Count == 0)
        {
            List<EncounterModel> boss = all.Where(e => e.RoomType == RoomType.Boss).ToList();
            AddRange(picks, boss);
        }
        if (picks.Count == 0)
        {
            throw new System.InvalidOperationException($"GrailTrial: act {act.Id.Entry} has no usable encounter.");
        }
        return picks[(round - 1 + picks.Count) % picks.Count];
    }

    private static void AddRange(List<EncounterModel> picks, List<EncounterModel> source)
    {
        foreach (EncounterModel e in source)
        {
            if (picks.Count >= RoundCount)
            {
                return;
            }
            if (!picks.Any(p => p.Id == e.Id))
            {
                picks.Add(e);
            }
        }
    }
}
