using Artoria.Character;
using BaseLib.Abstracts;
using BaseLib.Utils;

namespace Artoria.Relics;

/// <summary>
/// 阿尔托莉雅遗物基类。IconKey 复用原版遗物图标资源（占位美术，无 pck 也能显示）；
/// 遗物模型在构造时自动通过 [Pool] 注册到 ArtoriaRelicPool。
/// </summary>
[Pool(typeof(ArtoriaRelicPool))]
public abstract class ArtoriaRelic : CustomRelicModel
{
    protected ArtoriaRelic() : base(true)
    {
    }

    /// <summary>原版遗物图标基础名（类名小写），作为占位美术。</summary>
    protected virtual string IconKey => "burning_blood";

    protected override string IconBaseName => IconKey;
}
