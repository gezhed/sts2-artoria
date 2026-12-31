using BaseLib.Abstracts;
using Godot;

namespace Artoria.Character;

public sealed class ArtoriaPotionPool : CustomPotionPoolModel
{
    public override Color LabOutlineColor => ArtoriaCharacter.ThemeColor;
}
