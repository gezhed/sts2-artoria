using BaseLib.Abstracts;
using Godot;
using MegaCrit.Sts2.Core.Helpers;

namespace Artoria.Character;

public sealed class ArtoriaCardPool : CustomCardPoolModel
{
    public override string Title => "Artoria";

    // 无 pck 的美术占位：能量图标复用原版铁甲战士的能量图标，避免缺失资源加载失败。
    public override string? BigEnergyIconPath =>
        ImageHelper.GetImagePath("atlases/ui_atlas.sprites/card/energy_ironclad.tres");

    public override string? TextEnergyIconPath =>
        ImageHelper.GetImagePath("packed/energy_icons/energy_ironclad.png");

    public override Color ShaderColor => new Color("2d5fae");

    public override Color DeckEntryCardColor => new Color("2d5fae");

    public override Color EnergyOutlineColor => new Color("16345f");

    public override float H => 0.60f;

    public override float S => 0.58f;

    public override float V => 0.68f;

    public override bool IsColorless => false;
}
