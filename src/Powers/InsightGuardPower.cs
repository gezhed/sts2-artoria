using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artoria.Cards;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace Artoria.Powers;

/// <summary>
/// 直感的预判守卫：记录“每个敌人本次行动将被阻止添加的负面牌张数”。
/// 拦截时机在敌人实际添加负面牌的结算流程中：怪物通过 CardPileCmd（AddToCombatAndPreview / AddGeneratedCardToCombat）
/// 生成状态牌/诅咒牌后，游戏立即触发 AfterCardGeneratedForCombat —— 此时正在执行的怪物（IsPerformingMove）若被本 Power 标记，
/// 就消耗一次预判并把刚生成的这张负面牌立刻移出战斗（等同于本次添加被阻止）。
/// 只处理“刚生成、即将加入战斗牌堆”的负面牌；不会触碰牌组中已经存在的负面牌。
/// </summary>
public sealed class InsightGuardPower : ArtoriaPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    protected override string ArtKey => "well_laid_plans_power";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "直感的预判"),
        ("description", "已预判敌人的负面牌企图：该敌人本次行动添加负面牌时将被阻止。")
    };

    private readonly Dictionary<Creature, int> _blocks = new Dictionary<Creature, int>();

    public static async Task AddBlock(PlayerChoiceContext choiceContext, Creature owner, Creature enemy, int count, CardModel source)
    {
        if (count <= 0 || owner == null || enemy == null)
        {
            return;
        }
        if (!owner.Powers.OfType<InsightGuardPower>().Any())
        {
            await PowerCmd.Apply<InsightGuardPower>(choiceContext, owner, 1m, owner, source);
        }
        InsightGuardPower? power = owner.Powers.OfType<InsightGuardPower>().FirstOrDefault();
        if (power == null)
        {
            return;
        }
        power._blocks[enemy] = (power._blocks.TryGetValue(enemy, out int n) ? n : 0) + count;
    }

    public override async Task AfterCardGeneratedForCombat(CardModel card, Player? creator)
    {
        // 只处理怪物（作为行动方）给玩家添加的负面牌；玩家自己生成的牌（creator != null）一律跳过。
        if (creator != null || card == null || Owner == null)
        {
            return;
        }
        if (card.Owner != Owner.Player)
        {
            return;
        }
        if (card.Type != CardType.Status && card.Type != CardType.Curse)
        {
            return;
        }
        ICombatState? combatState = Owner.CombatState;
        if (combatState == null)
        {
            return;
        }

        Creature? actor = null;
        foreach (Creature enemy in combatState.Enemies)
        {
            if (enemy.Monster != null && enemy.Monster.IsPerformingMove)
            {
                actor = enemy;
                break;
            }
        }
        if (actor == null)
        {
            return;
        }
        if (!_blocks.TryGetValue(actor, out int remaining) || remaining <= 0)
        {
            return;
        }

        _blocks[actor] = remaining - 1;
        Flash();

        // 本次行动“添加负面牌”的结算流程中：立即把这张刚生成的负面牌移出战斗。
        await CardPileCmd.RemoveFromCombat(card, true);

        if (_blocks.Values.All(v => v <= 0))
        {
            _blocks.Clear();
            await PowerCmd.Remove(this);
        }
    }

    public override Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        // 敌方回合结束：本次行动机会的预判到期清空。
        if (side == CombatSide.Enemy)
        {
            _blocks.Clear();
        }
        return Task.CompletedTask;
    }
}
