using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace Artoria.Powers;

/// <summary>
/// 辉光：Excalibur 固有遗物在每张卡牌结算后按规则累积。Amount = 当前辉光点数。
/// 它是战斗内的 Buff（战斗结束自动清除），每场战斗开始时由遗物确保从 0 开始。
/// </summary>
public sealed class GlowPower : ArtoriaPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override string ArtKey => "radiance_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "辉光"),
        ("description", "每场战斗开始时为 0，通过 Excalibur 遗物获得。\n可用于 Excalibur 和转换牌的消耗。\n当前拥有 {Amount} 点辉光。")
    };

    /// <summary>读取某个生物身上当前的辉光；没有则 0。</summary>
    public static int GetAmount(Creature? creature)
    {
        if (creature == null)
        {
            return 0;
        }
        GlowPower? power = creature.Powers.OfType<GlowPower>().FirstOrDefault();
        return power?.Amount ?? 0;
    }
}
