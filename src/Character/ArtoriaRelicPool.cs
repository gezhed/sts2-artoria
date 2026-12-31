using BaseLib.Abstracts;
using Godot;

namespace Artoria.Character;

public sealed class ArtoriaRelicPool : CustomRelicPoolModel
{
    public override Color LabOutlineColor => ArtoriaCharacter.ThemeColor;
}
