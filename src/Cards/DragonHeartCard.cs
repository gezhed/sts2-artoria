using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace Artoria.Cards;

/// <summary>
/// 龙之炉心（技能牌，0 费，罕见；目标自己）。
/// 打出时展示三张能量转换牌（小型/中型/大型），玩家选择其中一张加入手牌。
///  · 三选一复用原版战斗内选牌机制：CardSelectCmd.FromChooseACardScreen(choiceContext, candidates, player, canSkip: false)，
///    正常游玩时打开原版「三选一」选牌屏（NChooseACardSelectionScreen），不可跳过，只能选一张；自动化测试通过
///    原版 CardSelectorStack（ICardSelector）注入选择结果；多人远端玩家由原版 PlayerChoiceSynchronizer 同步。
///  · 三张候选都是战斗内临时实例（CombatState.CreateCard），只把选中的那一张用原版
///    CardPileCmd.AddGeneratedCardToCombat 加入手牌（记录生成历史、触发原版「生成牌/加入手牌」钩子）；
///    未选中的两张不会加入任何牌堆，也不会写进永久牌组。
///  · 手牌已满时遵循原版 CardPileCmd 的规则：生成牌改放弃牌堆并提示手牌已满（不绕过原版手牌上限）。
///  · 强化：任务未指定强化档位，本轮不新增强化数值（OnUpgrade 保持基类空操作）。
/// </summary>
public sealed class DragonHeartCard : ArtoriaCard
{
    protected override string ArtKey => "demon_form";

    public DragonHeartCard() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "龙之炉心"),
        ("description", "从 3 张能量转换牌中选择 1 张，加入手牌。")
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 表现层：施法姿态（headless 安全，不影响下方选牌/加牌逻辑）。
        ArtoriaAnim.PlaySpell(Owner.Creature);
        Player player = Owner;
        ICombatState? combatState = player.Creature.CombatState;
        if (combatState == null)
        {
            return;
        }

        // 三张候选固定为：小型转换牌 / 中型转换牌 / 大型转换牌（均为 0 费技能牌、带消耗属性）。
        var candidates = new List<CardModel>
        {
            combatState.CreateCard<EnergyConvertSmallCard>(player),
            combatState.CreateCard<EnergyConvertMediumCard>(player),
            combatState.CreateCard<EnergyConvertLargeCard>(player)
        };

        // 复用原版三选一交互；canSkip=false：必须从三张中选一张（不能跳过，也不会一次加入多张）。
        CardModel? chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, candidates, player, canSkip: false);
        if (chosen == null)
        {
            // 仅非正常路径（远端取消/测试选择器返回空）会走到这里：不加入任何牌。
            return;
        }

        // 只把选中的一张作为「战斗中生成的牌」加入手牌；不写 Run 牌组。
        await CardPileCmd.AddGeneratedCardToCombat(chosen, PileType.Hand, player);
    }
}
