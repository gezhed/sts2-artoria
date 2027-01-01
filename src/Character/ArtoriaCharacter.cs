using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Cards;
using Artoria.Relics;
using Artoria.Trial;
using BaseLib.Abstracts;
using Godot;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Characters;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;

namespace Artoria.Character;

/// <summary>
/// 阿尔托莉雅·潘德拉贡（Saber）。防御反击流原型角色。
/// 使用 BaseLib 的占位角色模板：战斗/站场视觉先复用原版铁甲战士素材（美术占位），
/// 卡牌、遗物、能力与全部核心机制均为本模组自定义。
/// </summary>
public sealed class ArtoriaCharacter : PlaceholderCharacterModel
{
    public static readonly Color ThemeColor = new Color("2d5fae");

    public override Color NameColor => ThemeColor;

    public override CharacterGender Gender => CharacterGender.Feminine;

    public override int StartingHp => 75;

    public override IEnumerable<CardModel> StartingDeck => BuildStartingDeck();

    public override IReadOnlyList<RelicModel> StartingRelics =>
        new RelicModel[] { ModelDb.Relic<ExcaliburRelic>() };

    public override CardPoolModel CardPool => ModelDb.CardPool<ArtoriaCardPool>();

    public override RelicPoolModel RelicPool => ModelDb.RelicPool<ArtoriaRelicPool>();

    public override PotionPoolModel PotionPool => ModelDb.PotionPool<ArtoriaPotionPool>();

    /// <summary>
    /// 圣杯试炼的失败保护：只有当所有正常死亡预防机制（包括阿瓦隆的合法复活）都无法阻止死亡时，
    /// 试炼保护才会把本角色设为 preventer 并调用到这里，执行试炼失败结算（清空未领取奖励、按失败轮次扣最大生命、
    /// 至少保留 1 点生命、标记本篝火已失败、返回地图；不会触发普通游戏结束）。
    /// 其它情况下（不是试炼保护触发的 preventer）不做任何事。
    /// </summary>
    public override async Task AfterPreventingDeath(Creature creature)
    {
        await GrailTrialManager.OnDeathPreventedAsync(creature);
    }

    /// <summary>
    /// 角色战斗动画：用原版 CreatureAnimator / AnimState 状态机驱动 Saber（FGO）Spine 动画，
    /// 替换铁甲战士的默认动作模板（见 src/Anim/*）。只影响阿尔托莉雅自己的视觉，不改其他角色。
    /// </summary>
    public override CreatureAnimator GenerateAnimator(MegaSprite controller, Creature creature)
    {
        return ArtoriaAnimator.Create(controller, creature);
    }

    private static IEnumerable<CardModel> BuildStartingDeck()
    {
        for (int i = 0; i < 4; i++)
        {
            yield return ModelDb.Card<StrikeArtoria>();
        }
        for (int i = 0; i < 4; i++)
        {
            yield return ModelDb.Card<DefendArtoria>();
        }
        yield return ModelDb.Card<KnightsCounterCard>();
        yield return ModelDb.Card<InstinctCard>();
    }

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "阿尔托莉雅"),
        ("titleObject", "阿尔托莉雅"),
        ("shortTitle", "阿尔托莉雅"),
        ("description", "来自不列颠的骑士王。以坚固的防御守护自身与盟友，并以反击击退敌人，最终解放誓约胜利之剑。"),
        ("pronounSubject", "她"),
        ("pronounObject", "她"),
        ("pronounPossessive", "她的"),
        ("possessiveAdjective", "她的"),
        ("unlockText", "完成一次 [pink]{Prerequisite}[/pink] 即可解锁此角色。"),
        ("cardsModifierTitle", "亚瑟王传奇"),
        ("cardsModifierDescription", "阿尔托莉雅的卡牌可以强化两次。"),
        ("bestiaryQuote", "「此剑，乃守护誓约之证。」"),
        ("eventDeathPrevention", "我还能……继续守护。"),
        ("goldMonologue", "为了不列颠。")
    };
}
