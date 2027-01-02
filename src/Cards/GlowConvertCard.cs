using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace Artoria.Cards;

/// <summary>
/// 转换牌基类（「龙之炉心」/「先吃饭吧」在战斗中生成并加入手牌的六张衍生牌）。
///
/// 共同规则：
///  · 均为 0 费技能牌、稀有度 Token（不会进入奖励池/商店，也不会写进永久牌组）；
///  · 均具有原版消耗属性（CardKeyword.Exhaust）：打出后由原版 CardModel 的结果牌堆规则进入消耗堆，
///    不进入弃牌堆、不会参与洗牌（除非其它卡牌/遗物效果主动回收，例如星之加护的魂缚回收）；
///  · 打出时先读取现有辉光（复用模组现有辉光系统 GlowPower.GetAmount，不新建资源）：
///      - 固定消耗牌（GlowCost）：辉光不足时 IsPlayable=false，OnPlay 再校验一次——不支付、不发收益；
///        足够时用 PowerCmd.Apply&lt;GlowPower&gt; 扣除固定点数（降到 0 时原版自动移除该 Power）；
///      - 全部转换牌：先把当前辉光读进局部变量，再调用 PowerCmd.Remove&lt;GlowPower&gt; 清空全部辉光，
///        最后按读数向下取整结算收益；
///  · 收益只调用原版接口：能量 = PlayerCmd.GainEnergy；抽牌 = CardPileCmd.Draw（正常牌堆/洗牌/手牌上限规则）；
///  · 强化：任务未指定这两张核心牌与六张衍生牌的强化档位，本轮不新增强化数值（OnUpgrade 保持基类空操作），
///    不把强化当作额外效果来源。
/// </summary>
public abstract class GlowConvertCard : ArtoriaCard
{
    protected GlowConvertCard() : base(0, CardType.Skill, CardRarity.Token, TargetType.Self)
    {
    }

    /// <summary>true：消耗全部辉光并按比例结算；false：固定消耗 <see cref="GlowCost"/> 点辉光。</summary>
    protected abstract bool ConsumesAllGlow { get; }

    /// <summary>固定消耗的辉光点数（仅 ConsumesAllGlow=false 时有效）。</summary>
    protected virtual int GlowCost => 0;

    /// <summary>消耗属性：打出后进入消耗堆。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => new CardKeyword[]
    {
        CardKeyword.Exhaust
    };

    /// <summary>辉光不足时固定消耗牌不可打出；全部转换牌始终可打出（0 辉光时收益为 0）。</summary>
    protected override bool IsPlayable =>
        Owner != null && (ConsumesAllGlow || GlowPower.GetAmount(Owner.Creature) >= GlowCost);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        Player? player = Owner;
        if (player == null)
        {
            return;
        }
        Creature me = player.Creature;
        int glow = GlowPower.GetAmount(me);
        int consumed;
        if (ConsumesAllGlow)
        {
            // 全部转换：先读取当前辉光（局部变量），再清空辉光，最后按读数结算。
            consumed = glow;
            await PowerCmd.Remove<GlowPower>(me);
        }
        else
        {
            int cost = GlowCost;
            if (cost <= 0 || glow < cost)
            {
                // 二次防御：辉光不足时不支付、不发收益（正常出牌路径已被 IsPlayable 挡住）。
                return;
            }
            consumed = cost;
            // 固定消耗：走同一个 GlowPower / PowerCmd 接口扣减；降到 0 时原版按 ShouldRemoveDueToAmount 移除该 Power。
            await PowerCmd.Apply<GlowPower>(choiceContext, me, -(decimal)cost, me, this, silent: true);
        }
        if (consumed > 0)
        {
            await GrantRewardAsync(choiceContext, player, consumed);
        }
    }

    /// <summary>按本次实际消耗的辉光数发放收益；子类只调用原版接口，数值为 0 时不发收益。</summary>
    protected abstract Task GrantRewardAsync(PlayerChoiceContext choiceContext, Player player, int consumedGlow);
}
