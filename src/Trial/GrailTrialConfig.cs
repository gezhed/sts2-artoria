using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Rooms;

namespace Artoria.Trial;

/// <summary>
/// 圣杯试炼的集中配置（全部固定表都在这里，方便以后调整）：
///  · 六轮遭遇（按当前幕选择，全部复用当前幕的原版 Encounter，不使用 Boss 遭遇以免误触发 Boss 进度/解锁）；
///  · 第一至第五轮的累积待领取奖励 + 第六轮最终遗物三选一；
///  · 各失败轮次一次性扣除的最大生命值；
///  · 第六轮的敌人力量加成（在最强精英之上再加一点强度，接近 Boss 级别）。
/// </summary>
public static class GrailTrialConfig
{
    public const int RoundCount = 6;

    /// <summary>最大生命值允许的最低值（失败惩罚不会把最大生命值降到这个值以下）。</summary>
    public const int MinMaxHp = 1;

    /// <summary>第六轮额外给所有敌人的力量（其余轮次为 0）。</summary>
    public const int FinalRoundStrengthBonus = 2;

    /// <summary>每轮失败一次性扣除的最大生命值（索引 = 失败轮次 - 1，不累加）。</summary>
    public static readonly int[] MaxHpPenaltyByRound = { 3, 5, 7, 10, 13, 16 };

    /// <summary>奖励类型。</summary>
    public enum RewardKind
    {
        None = 0,
        CardReward = 1,   // 原版选牌界面：三选一卡牌奖励
        Gold = 2,         // 金币
        Upgrade = 3,      // 原版牌组升级选择界面：一次卡牌强化机会
        RelicReward = 4,  // 原版遗物三选一（个人遗物优先 + 普通池补足）
        FinalRelic = 5    // 第六轮：最终遗物固定三选一（规则同 RelicReward）
    }

    /// <summary>一轮奖励的定义。</summary>
    public readonly record struct RewardDef(RewardKind Kind, int Amount, string Description);

    /// <summary>
    /// 第一至第六轮胜利后「积累」的待领取奖励（索引 = 轮次 - 1）。
    /// 这些奖励在玩家选择继续挑战时都不会真正发放，只有领取时才依次结算。
    /// </summary>
    public static readonly RewardDef[] Rewards =
    {
        new(RewardKind.CardReward, 1, "一次普通卡牌奖励（三选一）"),
        new(RewardKind.Gold, 25, "25 金币"),
        new(RewardKind.Upgrade, 1, "一次卡牌强化机会"),
        new(RewardKind.RelicReward, 1, "一次遗物奖励（三选一）"),
        new(RewardKind.Gold, 50, "50 金币"),
        new(RewardKind.FinalRelic, 1, "最终遗物奖励（固定三选一）"),
    };

    public static int MaxHpPenaltyForRound(int round)
        => round >= 1 && round <= MaxHpPenaltyByRound.Length ? MaxHpPenaltyByRound[round - 1] : MaxHpPenaltyByRound[^1];

    public static int StrengthBonusForRound(int round)
        => round == RoundCount ? FinalRoundStrengthBonus : 0;

    /// <summary>第 round 轮（1..6）在当前幕使用的原版遭遇（canonical，未 mutable）。</summary>
    public static EncounterModel GetEncounter(ActModel act, int round)
    {
        EncounterModel[]? table = EncounterTable(act);
        if (table != null && round >= 1 && round <= table.Length)
        {
            return table[round - 1];
        }
        return FallbackEncounter(act, round);
    }

    /// <summary>
    /// 六轮难度梯度（按当前幕）：
    ///  1 当前幕适合的普通战斗（弱普通） → 2 更强的普通战斗 → 3 普通战斗中的高难度组合
    ///  → 4 精英级战斗 → 5 更强的精英级战斗 → 6 当前幕最强的精英（+ 全体敌人 2 点力量，接近 Boss 级别）。
    /// 全部为当前幕原版遭遇，不含 Boss RoomType（避免误触发 Boss 进度 / 解锁）。
    /// </summary>
    private static EncounterModel[]? EncounterTable(ActModel act) => act switch
    {
        // 第一幕 Overgrowth（22 个原版遭遇）
        Overgrowth => new EncounterModel[]
        {
            ModelDb.Encounter<SlimesWeak>(),            // 1 弱普通：史莱姆群
            ModelDb.Encounter<InkletsNormal>(),         // 2 普通：墨滴群
            ModelDb.Encounter<SlitheringStranglerNormal>(), // 3 高难普通：混合史莱姆 + 蛇藤
            ModelDb.Encounter<ByrdonisElite>(),         // 4 精英
            ModelDb.Encounter<PhrogParasiteElite>(),    // 5 更强的精英
            ModelDb.Encounter<BygoneEffigyElite>(),     // 6 最强精英（+ 力量）
        },
        // 第二幕 Hive（20 个原版遭遇）
        Hive => new EncounterModel[]
        {
            ModelDb.Encounter<BowlbugsWeak>(),          // 1 弱普通
            ModelDb.Encounter<ExoskeletonsNormal>(),    // 2 普通
            ModelDb.Encounter<SlumberingBeetleNormal>(), // 3 高难普通
            ModelDb.Encounter<EntomancerElite>(),       // 4 精英
            ModelDb.Encounter<InfestedPrismsElite>(),   // 5 更强的精英
            ModelDb.Encounter<DecimillipedeElite>(),    // 6 最强精英（+ 力量）
        },
        // 第三幕 Underdocks（20 个原版遭遇）
        Underdocks => new EncounterModel[]
        {
            ModelDb.Encounter<ToadpolesWeak>(),         // 1 弱普通
            ModelDb.Encounter<CultistsNormal>(),        // 2 普通
            ModelDb.Encounter<GremlinMercNormal>(),     // 3 高难普通：三只格雷姆林
            ModelDb.Encounter<TerrorEelElite>(),        // 4 精英
            ModelDb.Encounter<SkulkingColonyElite>(),   // 5 更强的精英
            ModelDb.Encounter<PhantasmalGardenersElite>(), // 6 最强精英（+ 力量）
        },
        // 第四幕 Glory（18 个原版遭遇）
        Glory => new EncounterModel[]
        {
            ModelDb.Encounter<ScrollsOfBitingWeak>(),   // 1 弱普通
            ModelDb.Encounter<AxebotsNormal>(),         // 2 普通
            ModelDb.Encounter<TheLostAndForgottenNormal>(), // 3 高难普通
            ModelDb.Encounter<MechaKnightElite>(),      // 4 精英
            ModelDb.Encounter<KnightsElite>(),          // 5 更强的精英（三骑士）
            ModelDb.Encounter<SoulNexusElite>(),        // 6 最强精英（+ 力量）
        },
        _ => null,
    };

    /// <summary>
    /// 未知 / 模组新增 Act 的兜底：从该 Act 自己的遭遇里按 弱普通 → 普通 → 精英 的次序尽量凑出 6 个不同遭遇。
    /// </summary>
    private static EncounterModel FallbackEncounter(ActModel act, int round)
    {
        List<EncounterModel> all = act.AllEncounters.Where(e => e != null).ToList();
        List<EncounterModel> weak = all.Where(e => e.RoomType == RoomType.Monster && e.IsWeak).ToList();
        List<EncounterModel> regular = all.Where(e => e.RoomType == RoomType.Monster && !e.IsWeak).ToList();
        List<EncounterModel> elite = all.Where(e => e.RoomType == RoomType.Elite).ToList();
        List<EncounterModel> boss = all.Where(e => e.RoomType == RoomType.Boss).ToList();

        List<EncounterModel> picks = new();
        AddRange(picks, weak);
        AddRange(picks, regular);
        AddRange(picks, elite);
        AddRange(picks, boss);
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
