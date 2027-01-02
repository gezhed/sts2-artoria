using System.Collections.Generic;
using System.Linq;
using BaseLib.Patches.Localization;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Localization;

namespace Artoria.Powers;

/// <summary>
/// 风王结界（战斗内持续状态，Buff，常驻本场战斗）。
/// 由「风王结界」打出时施加；BestLevel 记录已打出的最高强化等级（0=基础 / 1=+ / 2=++），多张取最高。
/// 反击模式（由 CounterPhase 统一读取，不由任何动画标记承担）：
///  · 没有本 Power 或 BestLevel = 0（未强化）：每组反击 1 次独立攻击；
///  · BestLevel = 1（+）：每组反击 3 次独立攻击（三连剑击）；
///  · BestLevel = 2（++）：每组反击 4 次独立攻击（三连剑击 + 第四击收尾）。
/// 卡牌本身的格挡、敏捷、生成风王铁槌等效果仍在 InvisibleAirCard.OnPlay 中结算，本 Power 只承载反击模式。
/// </summary>
public sealed class InvisibleAirPower : ArtoriaPower, IAddDumbVariablesToPowerDescription
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override string ArtKey => "shrug_it_off_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "风王结界"),
        ("description", "本场战斗中，你的每组反击改为造成 {Hits} 次独立攻击伤害。")
    };

    /// <summary>已生效的最高强化等级：0 基础 / 1 + / 2 ++。</summary>
    public int BestLevel;

    /// <summary>当前每组反击的独立攻击次数（= 动画剑击段数）：1 / 3 / 4。</summary>
    public int Hits => HitsForLevel(BestLevel);

    public static int HitsForLevel(int level)
    {
        if (level >= 2)
        {
            return 4;
        }
        if (level == 1)
        {
            return 3;
        }
        return 1;
    }

    public static int LevelForCardUpgrade(int cardUpgradeLevel)
    {
        if (cardUpgradeLevel >= 2)
        {
            return 2;
        }
        if (cardUpgradeLevel == 1)
        {
            return 1;
        }
        return 0;
    }

    public void AddDumbVariablesToPowerDescription(LocString description)
    {
        description.Add("Hits", Hits);
    }

    /// <summary>某角色当前反击模式下每组独立攻击次数（没有风王结界 Power → 1）。</summary>
    public static int CounterHits(Creature? owner)
    {
        if (owner == null)
        {
            return 1;
        }
        InvisibleAirPower? power = owner.Powers.OfType<InvisibleAirPower>().FirstOrDefault();
        return power?.Hits ?? 1;
    }
}
