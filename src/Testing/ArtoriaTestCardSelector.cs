using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;

namespace Artoria.Testing;

/// <summary>
/// DebugOnly 测试用卡牌选择器（原版 ICardSelector 接口，挂在原版 CardSelectorStack 上）。
/// 仅当执行 `artoria picker on` 时才安装；安装后原版 CardSelectCmd.FromChooseACardScreen /
/// FromSimpleGrid 等选择调用会优先取到本选择器：按 `picker &lt;idx&gt;` 设定的索引自动选一张，
/// 并把最近一次候选清单 / 索引 / min / max 记录到 LastOptions/LastIndex，由 `artoria picker` 输出到场景日志。
/// 不安装时（正常游玩）不存在本选择器，完全走原版选牌屏；测试之间也不残留（场景进程结束即清）。
/// </summary>
public sealed class ArtoriaTestCardSelector : ICardSelector
{
    private static ArtoriaTestCardSelector? _installed;
    private static IDisposable? _scope;

    /// <summary>选第几项（0 起）；越界时钳到合法范围（空列表则返回空集合，不崩溃）。</summary>
    public static int SelectIndex { get; set; }

    public static bool IsInstalled => _installed != null;
    public static int Calls { get; private set; }
    public static int LastIndex { get; private set; } = -1;
    public static int LastMin { get; private set; }
    public static int LastMax { get; private set; }
    public static int LastOptionCount { get; private set; }
    public static string LastOptions { get; private set; } = "";
    public static string LastPicked { get; private set; } = "none";

    public static void ResetLog()
    {
        Calls = 0;
        LastIndex = -1;
        LastMin = 0;
        LastMax = 0;
        LastOptionCount = 0;
        LastOptions = "";
        LastPicked = "none";
    }

    /// <summary>安装测试选择器（原版 PushSelector，栈为空时直接压入；可在场景中一直生效直到 off）。</summary>
    public static string Install(Player player)
    {
        if (_installed != null)
        {
            return "already-installed";
        }
        var selector = new ArtoriaTestCardSelector();
        _scope = RunManager.Instance.CardSelectorStack.PushSelector(player, selector);
        _installed = selector;
        ResetLog();
        return "installed";
    }

    /// <summary>卸载测试选择器（恢复原版选牌屏路径）。</summary>
    public static string Uninstall()
    {
        if (_installed == null)
        {
            return "not-installed";
        }
        _scope?.Dispose();
        _scope = null;
        _installed = null;
        return "removed";
    }

    public static string Describe()
        => $"ARTORIA_PICKER installed={(IsInstalled ? 1 : 0)} index={SelectIndex} calls={Calls} optionCount={LastOptionCount} min={LastMin} max={LastMax} options=[{LastOptions}] picked={LastPicked}";

    public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
    {
        List<CardModel> list = options.ToList();
        Calls++;
        LastIndex = SelectIndex;
        LastMin = minSelect;
        LastMax = maxSelect;
        LastOptionCount = list.Count;
        LastOptions = string.Join(";", list.Select(DescribeCard));
        CardModel? picked = list.Count == 0 ? null : list[Math.Clamp(SelectIndex, 0, list.Count - 1)];
        LastPicked = picked == null ? "none" : picked.Id.Entry;
        IEnumerable<CardModel> result = picked == null ? Array.Empty<CardModel>() : new[] { picked };
        return Task.FromResult(result);
    }

    public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> alternatives)
        => default;

    private static string DescribeCard(CardModel c)
        => $"{c.Id.Entry}|{c.Title}|type={c.Type}|rarity={c.Rarity}|cost={c.EnergyCost.GetResolved()}|kw={{{string.Join(",", c.Keywords)}}}";
}
