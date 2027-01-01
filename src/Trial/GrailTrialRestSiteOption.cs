using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;

namespace Artoria.Trial;

/// <summary>
/// 阿尔托莉雅在篝火界面新增的独立选项「圣杯试炼」（不替换原生休息 / 锻造）。
///  · OptionId = GRAIL_TRIAL；标题 / 描述 / 禁用描述来自运行时注入到 rest_site_ui 表的 OPTION_GRAIL_TRIAL.* 键；
///  · 图标复用原版篝火选项图标（ui/rest_site/option_smith.png），美术占位；
///  · IsEnabled：本幕已领取奖励 / 同一处篝火失败过 → false；被禁用后选中也不会开始试炼；
///  · OnSelect：交给 GrailTrialManager 启动第一轮真实战斗（或继续读档遗留的进行中挑战）。
/// </summary>
public sealed class GrailTrialRestSiteOption : CustomRestSiteOption
{
    public const string TrialOptionId = "GRAIL_TRIAL";

    public GrailTrialRestSiteOption(Player owner) : base(owner)
    {
    }

    public override string OptionId => TrialOptionId;

    public override string? CustomIconPath => ImageHelper.GetImagePath("ui/rest_site/option_smith.png");

    public override bool IsEnabled => GrailTrialManager.IsRestSiteOptionEnabled(Owner);

    public override async Task<bool> OnSelect()
    {
        return await GrailTrialManager.OnOptionSelectedAsync(Owner);
    }
}
