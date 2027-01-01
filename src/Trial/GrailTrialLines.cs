using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace Artoria.Trial;

/// <summary>
/// 圣杯试炼台词系统（第二阶段）：原句照抄任务要求第六节，不润色、不删减、不修正个别特殊写法。
/// 按场景分类成池；每个分类维护一个可持久化的轮换队列（状态存入 Run 级扩展存档的 lines 字段）：
/// 随机洗牌后依次取用，同一分类抽完一轮才重新洗牌，且洗牌后首句不会与上次相同 ——
/// 满足「随机抽取、同一分类内轮换、避免连续重复」，跨读档仍然保持。
/// {user} 用当前玩家的显示名替换（平台玩家名，非角色名）；无可靠来源时回退「御主」。
/// </summary>
public static partial class GrailTrialManager
{
    public const string CatEarlyWin = "early_win";     // 前期胜利后（第 1~2 轮）
    public const string CatMidWin = "mid_win";         // 中期胜利后（第 3~4 轮）
    public const string CatFinalWin = "final_win";     // 临门一脚（第 5 轮胜利后，面对第 6 轮）
    public const string CatFailEarly = "fail_early";   // 失败嘲讽（第 1~2 轮）
    public const string CatFailLate = "fail_late";     // 失败嘲讽（第 4~6 轮）
    public const string CatFailStreak = "fail_streak"; // 连续失败
    public const string CatStartTaunt = "start_taunt"; // 开始挑战、普通轮次的挑衅
    public const string CatAbandon = "abandon";        // 主动结束（放弃）挑战后的惋惜或嘲讽
    public const string CatAllClear = "all_clear";     // 第六轮全通彩蛋

    public static readonly string[] LinesEarlyWin =
    {
        "这点小打小闹就想走？你平时玩牌也这么省吗？",
        "前两轮赢了不算本事，敢继续才算。",
        "才拿这点就满足，你对得起自己这身装备吗？",
        "现在收手，纯属白忙活。",
        "才刚热身呢，这就喘上了？",
        "杂鱼～杂鱼～不会真的怕下一轮了吧？",
        "不要逃避，不要逃避，不要逃避！",
    };

    public static readonly string[] LinesMidWin =
    {
        "想成功，先发疯，继续往前冲。",
        "都打到这儿了，你不贪，我都有点替你可惜。",
        "再往前一步，奖励可就不是这个量级了。",
        "你手里的东西挺不错了——但你不想要更多吗？",
        "风险越大，回报越香，道理你都懂。",
        "停下来很简单，但你肯定会后悔没再打一轮。",
        "无名小卒，还是名扬天下？",
        "你不过是生在没有我的时代的凡夫",
        "绝对的强者，由此而生的孤独，教会你爱的是——",
    };

    public static readonly string[] LinesFinalWin =
    {
        "就差最后一轮了，你不会这时候怂了吧？",
        "五轮都扛过来了，最后一哆嗦你还怕？",
        "赢了全拿，输了归零，刺激的才刚刚开始。",
        "多打一轮，干掉千人！",
        "前面五轮的胆量呢？全用在刚才那一局了？",
        "再咬咬牙，最后一关过完，今天就能横着走了。",
        "会赢的！",
        "这一把，你可是要把一切都押上哦？不会手抖了吧，杂口杂口～",
        "不要逃避，不要逃避，不要逃避！",
    };

    public static readonly string[] LinesFailEarly =
    {
        "这就没了？我还以为你要发力了。",
        "第一二轮都能翻车，我是真没绷住。",
        "这操作，搁谁看了都得沉默两秒。",
        "没事，反正本来也没攒下什么东西。",
        "速通失败也是速通，算你有点东西。",
        "连一刻都没有为{user}的死感到悲伤，接下来登场的是…",
        "很抱歉没让{user}大人使用全力",
    };

    public static readonly string[] LinesFailLate =
    {
        "攒了半天，一局回到解放前。",
        "刚才不是挺顺的吗？怎么这就全没了？",
        "赢的时候有多嚣张，清零的时候就有多安详。",
        "你但凡早一轮收手，也不至于现在两手空空。",
        "这就是‘我全都要’的下场。",
        "差一点就成赢家了，可惜差一点等于零。",
        "辛苦半天，结果全给空气打工了。",
    };

    public static readonly string[] LinesFailStreak =
    {
        "又输了，你这手气是跟谁借的？",
        "怎么越打越顺手……指输得顺手。",
        "别硬撑了，真不行就歇会儿再战。",
        "输一次是意外，连着输就是实力了。",
        "你每次点开始的时候，是不是都觉得这把能赢？",
    };

    public static readonly string[] LinesStartTaunt =
    {
        "你才是挑战者",
        "我打{user}，真的假的？",
    };

    public static readonly string[] LinesAbandon =
    {
        "行吧，总比全输光强。",
        "你挺懂见好就收的，就是少了点意思。",
        "这点东西就让你知足了？看来也就这样。",
        "本来还挺看好你打下去的，可惜。",
        "保命要紧，我理解，真的。",
        "退得这么果断，前面赢那几轮算你运气好。",
    };

    public static readonly string[] LinesAllClear =
    {
        "六轮全过，算你狠。",
        "行，这次是我小看你了，奖励全归你。",
        "真让你把这局通吃了……下次别想这么轻松。",
        "{user}，希望你喜欢你这几轮以来的全部戏份",
    };

    public static readonly (string Category, string[] Pool)[] LinePoolTable =
    {
        (CatEarlyWin, LinesEarlyWin),
        (CatMidWin, LinesMidWin),
        (CatFinalWin, LinesFinalWin),
        (CatFailEarly, LinesFailEarly),
        (CatFailLate, LinesFailLate),
        (CatFailStreak, LinesFailStreak),
        (CatStartTaunt, LinesStartTaunt),
        (CatAbandon, LinesAbandon),
        (CatAllClear, LinesAllClear),
    };

    public sealed class LineBag
    {
        public List<int> Remaining { get; set; } = new List<int>();
        public int Last { get; set; } = -1;
    }

    public sealed class LineState
    {
        public Dictionary<string, LineBag> Bags { get; set; } = new Dictionary<string, LineBag>();
    }

    public static string[] LinePoolFor(string category)
    {
        foreach ((string Category, string[] Pool) item in LinePoolTable)
        {
            if (item.Category == category)
            {
                return item.Pool;
            }
        }
        return Array.Empty<string>();
    }

    private static LineState LoadLineState()
    {
        try
        {
            if (!string.IsNullOrEmpty(_state.LinesJson))
            {
                string json = U64Decode(_state.LinesJson);
                LineState? parsed = JsonSerializer.Deserialize<LineState>(json);
                if (parsed?.Bags != null)
                {
                    return parsed;
                }
            }
        }
        catch (Exception ex)
        {
            Trace("LINES-DECODE-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        return new LineState();
    }

    private static void StoreLineState(LineState st)
    {
        try
        {
            _state.LinesJson = U64Encode(JsonSerializer.Serialize(st));
        }
        catch (Exception ex)
        {
            Trace("LINES-ENCODE-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    /// <summary>当前玩家的显示名：优先平台玩家名（原始文本，不做 BBCode 转义）；无可靠来源时回退「御主」。</summary>
    public static string ResolveUserName(Player? player)
    {
        try
        {
            if (player != null && RunManager.Instance?.NetService != null)
            {
                string? name = PlatformUtil.GetPlayerNameRaw(RunManager.Instance.NetService.Platform, player.NetId);
                name = (name ?? "").Trim();
                if (name.Length > 0 && name != "{user}" && !name.Contains("Playername", StringComparison.OrdinalIgnoreCase))
                {
                    return name;
                }
            }
        }
        catch (Exception ex)
        {
            Trace("LINE-USERNAME-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        return "御主";
    }

    /// <summary>把台词里的 {user} 替换为玩家显示名（「{user}大人」自然拼接，不增空格）。</summary>
    public static string ResolveUser(string? text, Player? player)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }
        return text.Replace("{user}", ResolveUserName(player));
    }

    /// <summary>
    /// 从指定分类的台词池里抽一句：每类维护洗牌后的轮换队列（Remaining），取队首；
    /// 队列空时重新洗牌，且（池子长度大于 1 时）保证新队列首句不等于上一次的索引，避免连续重复。
    /// 抽完后把队列写回状态（由调用方负责落盘）。
    /// </summary>
    public static string PickLine(Player? player, string category)
    {
        string[] pool = LinePoolFor(category);
        if (pool.Length == 0)
        {
            return "";
        }
        LineState st = LoadLineState();
        if (!st.Bags.TryGetValue(category, out LineBag? bag) || bag == null)
        {
            bag = new LineBag();
            st.Bags[category] = bag;
        }
        bag.Remaining ??= new List<int>();
        bag.Remaining.RemoveAll(i => i < 0 || i >= pool.Length);
        if (bag.Remaining.Count == 0)
        {
            List<int> fresh = Enumerable.Range(0, pool.Length).ToList();
            // Fisher-Yates 洗牌（独立随机源，不消耗游戏 RNG 状态）
            for (int i = fresh.Count - 1; i > 0; i--)
            {
                int j = Random.Shared.Next(i + 1);
                (fresh[i], fresh[j]) = (fresh[j], fresh[i]);
            }
            if (pool.Length > 1 && fresh[0] == bag.Last)
            {
                int swapWith = 1 + Random.Shared.Next(pool.Length - 1);
                (fresh[0], fresh[swapWith]) = (fresh[swapWith], fresh[0]);
            }
            bag.Remaining = fresh;
        }
        int idx = bag.Remaining[0];
        bag.Remaining.RemoveAt(0);
        bag.Last = idx;
        StoreLineState(st);
        return pool[idx];
    }

    /// <summary>
    /// 真正触发试炼失败后的台词选择（streakAfter = 已经 +1 后的连续失败计数）：
    ///  · 连续失败（streakAfter &gt;= 2）优先使用连续失败池；
    ///  · 第 1~2 轮：前期失败池；
    ///  · 第 4~6 轮：后期失败池；
    ///  · 第 3 轮没有独立池：从前期或后期池随机选一个再抽。
    /// </summary>
    public static string PickFailureLine(Player? player, int round, int streakAfter)
    {
        if (streakAfter >= 2)
        {
            return PickLine(player, CatFailStreak);
        }
        if (round <= 2)
        {
            return PickLine(player, CatFailEarly);
        }
        if (round >= 4)
        {
            return PickLine(player, CatFailLate);
        }
        string cat = Random.Shared.Next(2) == 0 ? CatFailEarly : CatFailLate;
        return PickLine(player, cat);
    }

    /// <summary>胜利决策弹窗的台词分类（按轮次）。</summary>
    public static string VictoryLineCategory(int round)
        => round <= 2 ? CatEarlyWin : (round <= 4 ? CatMidWin : CatFinalWin);

    /// <summary>调试/测试：逐类输出台词池与轮换状态。</summary>
    public static string DescribeLines()
    {
        LineState st = LoadLineState();
        StringBuilder sb = new StringBuilder();
        foreach ((string Category, string[] Pool) item in LinePoolTable)
        {
            st.Bags.TryGetValue(item.Category, out LineBag? bag);
            string state = bag == null
                ? "last=-1 remaining=" + item.Pool.Length
                : "last=" + bag.Last + " remaining=" + string.Join(",", bag.Remaining ?? new List<int>());
            sb.Append($"{item.Category}:count={item.Pool.Length}:{state} ");
        }
        return sb.ToString().TrimEnd();
    }
}
