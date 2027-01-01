using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Artoria.Cards;

/// <summary>
/// 疾风架势（技能牌，1 费，罕见；目标自己；不消耗）。
///  · 打出后，在本回合剩余时间内，每当玩家打出另一张牌，获得 2 点格挡（GaleStancePower，本回合光环）。
///  · 疾风架势自身不触发自身效果（施加本 Power 的这张牌在 BeforeCardPlayed 时 Power 尚不存在）。
///  · 只统计打出这张牌之后的其他卡牌；本回合结束后效果失效（AfterSideTurnEnd(side == Player) 移除）。
///  · 无触发次数上限；按正常格挡机制结算（CreatureCmd.GainBlock，ValueProp.Move → 受敏捷/虚弱等原版修正）。
///  · 强化（+）：每张牌获得的格挡 2 -&gt; 3。
///  · 强化（++）：保持 3 点（任务只指定一档强化数值，未擅自新增其它效果）。
/// </summary>
public sealed class GaleStanceCard : ArtoriaCard
{
    protected override string ArtKey => "impervious";

    public GaleStanceCard() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("BlockPerPlay", 2m)
    };

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "疾风架势"),
        ("description", "本回合中，每当你打出另一张牌，获得 {BlockPerPlay:diff()} 点格挡。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：摆出疾风架势（spell）；不影响下方 Power 数值与触发逻辑。
        ArtoriaAnim.PlaySpell(Owner.Creature);
        int blockPerPlay = (int)DynamicVars["BlockPerPlay"].BaseValue;
        await PowerCmd.Apply<GaleStancePower>(choiceContext, Owner.Creature, (decimal)blockPerPlay, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel == 1)
        {
            DynamicVars["BlockPerPlay"].UpgradeValueBy(1m); // 2 -> 3
        }
        // ++：保持 + 之后的 3 点。
    }
}
