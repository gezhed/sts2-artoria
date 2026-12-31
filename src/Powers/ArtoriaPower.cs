using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Helpers;

namespace Artoria.Powers;

/// <summary>
/// 自定义 Power 基类：图标先复用原版 Power 的图集/大图（占位美术，无 pck 也能显示）。
/// </summary>
public abstract class ArtoriaPower : CustomPowerModel
{
    protected virtual string ArtKey => "strength_power";

    public override string CustomPackedIconPath =>
        ImageHelper.GetImagePath("atlases/power_atlas.sprites/" + ArtKey + ".tres");

    public override string CustomBigIconPath =>
        ImageHelper.GetImagePath("powers/" + ArtKey + ".png");
}
