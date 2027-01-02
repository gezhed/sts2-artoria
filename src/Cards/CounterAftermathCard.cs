using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Artoria.Cards;

/// <summary>
/// 乘势而起（技能牌，1 费，稀有；不消耗）。
/// 在本回合结束后的统一反击阶段中，每完成一组有效反击获得 1 点永久敏捷，最多触发 MaxTriggers 次。
///  · 基础：最多 3 次；
///  · +：获得原版「保留」关键词（不写进描述正文，由游戏自动显示），触发上限仍为 3 次；
///  · ++：最多 5 次（保留效果保持）。
/// 触发额度由 CounterAftermathState 累加，由 CounterPhase 在一组请求全部结算完成后统一通知（每组只通知一次），
/// 阶段全部结束后未用完的额度清除。不能按每一段动画或每一击伤害来触发。
/// </summary>
public sealed class CounterAftermathCard : ArtoriaCard
{
    protected override string ArtKey => "entrench";

    public CounterAftermathCard() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("MaxTriggers", 3m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "乘势而起"),
        ("description", "在敌方回合结束后的反击阶段中，每有 1 组反击造成未被格挡的伤害，获得 1 点敏捷，最多触发 {MaxTriggers:diff()} 次。")
    };

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：守势蓄力；不影响触发状态。
        ArtoriaAnim.PlaySpell02(Owner.Creature);
        int maxTriggers = (int)DynamicVars["MaxTriggers"].BaseValue;
        CounterAftermathState.AddQuota(Owner.Creature, maxTriggers);
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            // 第一次强化：获得原版保留关键词（卡面/预览由游戏自动追加显示，不写进描述正文）。
            AddKeyword(CardKeyword.Retain);
        }
        else if (CurrentUpgradeLevel >= 2)
        {
            // 第二次强化：触发次数上限 3 -> 5。
            DynamicVars["MaxTriggers"].UpgradeValueBy(2m);
        }
    }
}
