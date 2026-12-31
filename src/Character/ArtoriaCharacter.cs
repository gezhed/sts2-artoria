using System.Collections.Generic;
using Artoria.Anim;
using Artoria.Cards;
using Artoria.Relics;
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
        ("description", "来自不列颠的骑士王。以坚不可摧的格挡守护自身与盟友，在每一次受击之后回以反击，最终解放誓约胜利之剑。"),
        ("pronounSubject", "她"),
        ("pronounObject", "她"),
        ("pronounPossessive", "她的"),
        ("possessiveAdjective", "她的"),
        ("unlockText", "完成一次 [pink]{Prerequisite}[/pink] 即可解锁此角色。"),
        ("cardsModifierTitle", "阿尔托莉雅卡牌"),
        ("cardsModifierDescription", "阿尔托莉雅的卡牌将出现在奖励和商店中。"),
        ("bestiaryQuote", "「此剑，乃守护誓约之证。」"),
        ("eventDeathPrevention", "我还能……继续守护。"),
        ("goldMonologue", "为了不列颠。")
    };
}
