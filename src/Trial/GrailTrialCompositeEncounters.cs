using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Rooms;

namespace Artoria.Trial;

/// <summary>
/// 圣杯试炼第 3-5 轮的「合法遭遇组合」。
/// 只把同一幕原版遭遇里的原版怪物组合进同一场战斗，不修改任何单个敌人的属性（不加力量/生命/意图）。
/// 所有组合都以 slot=null（无场景槽位）生成，由游戏默认站位逻辑自动排布；
/// 因此只选入不依赖槽位名、也不会按固定槽位召唤随从的怪物（例如不含 Wriggler/Myte/Exoskeleton/
/// PhantasmalGardener/TwoTailedRat/Ovicopter/Fabricator 这类依赖槽位或场景的敌人）。
/// RoomType 记为 Elite（非 Boss），避免触发原版 Boss 房间的结算/进度/解锁分支；
/// 试炼战斗的真实奖励档位另由 GrailTrialConfig.BaseRewardRoomType 按轮次决定。
/// </summary>
public abstract class GrailTrialCompositeEncounter : EncounterModel
{
    public override RoomType RoomType => RoomType.Elite;

    public override bool IsWeak => false;

    public override bool ShouldGiveRewards => true;

    /// <summary>该组合使用的原版怪物（canonical 实例，来自当前幕的原版遭遇）。</summary>
    protected abstract IReadOnlyList<MonsterModel> TemplateMonsters();

    public override IEnumerable<MonsterModel> AllPossibleMonsters => TemplateMonsters();

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        List<(MonsterModel, string?)> list = new();
        foreach (MonsterModel template in TemplateMonsters())
        {
            list.Add((template.ToMutable(), null));
        }
        return list;
    }
}

// ---------------- 第一幕 Overgrowth（精英 82/127，Boss 306） ----------------
// 第 3-5 轮：Byrdonis（掠食 3×3 / 17 点重击 + Territorial）、Bygone Effigy（Slow + 力量成长 + 13 重击）
// 组合普通怪：LeafSlimeM + Flyconid（原 FlyconidNormal 双怪，8 点攻击 + 虚弱/易伤减益）。
public sealed class GrailTrialOvergrowthR3 : GrailTrialCompositeEncounter
{
    protected override IReadOnlyList<MonsterModel> TemplateMonsters() => new MonsterModel[]
    {
        ModelDb.Monster<Byrdonis>(),
        ModelDb.Monster<LeafSlimeM>(),
        ModelDb.Monster<Flyconid>(),
    };
}

public sealed class GrailTrialOvergrowthR4 : GrailTrialCompositeEncounter
{
    protected override IReadOnlyList<MonsterModel> TemplateMonsters() => new MonsterModel[]
    {
        ModelDb.Monster<Byrdonis>(),
        ModelDb.Monster<BygoneEffigy>(),
    };
}

public sealed class GrailTrialOvergrowthR5 : GrailTrialCompositeEncounter
{
    protected override IReadOnlyList<MonsterModel> TemplateMonsters() => new MonsterModel[]
    {
        ModelDb.Monster<Byrdonis>(),
        ModelDb.Monster<BygoneEffigy>(),
        ModelDb.Monster<LeafSlimeM>(),
        ModelDb.Monster<Flyconid>(),
    };
}

// ---------------- 第二幕 Hive（精英 129/145/161，Boss 408） ----------------
// 第 3-5 轮：Entomancer（力量 + 3 点多段 + 18 重击 + PersonalHive）、Infested Prism（15×2 + 5 点多段 + 易伤/增益）、
// Spiny Toad（23 重击 + 17 重击 + 荆棘）、Chomper（2 只：8×2 + Dazed 状态）。
public sealed class GrailTrialHiveR3 : GrailTrialCompositeEncounter
{
    protected override IReadOnlyList<MonsterModel> TemplateMonsters() => new MonsterModel[]
    {
        ModelDb.Monster<Entomancer>(),
        ModelDb.Monster<SpinyToad>(),
    };
}

public sealed class GrailTrialHiveR4 : GrailTrialCompositeEncounter
{
    protected override IReadOnlyList<MonsterModel> TemplateMonsters() => new MonsterModel[]
    {
        ModelDb.Monster<InfestedPrism>(),
        ModelDb.Monster<Chomper>(),
        ModelDb.Monster<Chomper>(),
    };
}

public sealed class GrailTrialHiveR5 : GrailTrialCompositeEncounter
{
    protected override IReadOnlyList<MonsterModel> TemplateMonsters() => new MonsterModel[]
    {
        ModelDb.Monster<Entomancer>(),
        ModelDb.Monster<InfestedPrism>(),
    };
}

// ---------------- 第三幕 Underdocks（精英 75/112/140，Boss 240） ----------------
// 第 3-5 轮：Terror Eel（16 点攻击 + 3 点多段 + 增益/易伤减益）、Skulking Colony（14/14/9/7 多段 + 硬壳成长）、
// Corpse Slug（3 只：3 点多段 + 8 点攻击 + 虚弱减益）、Sludge Spinner（8/11/6 点攻击 + 力量/虚弱减益）。
public sealed class GrailTrialUnderdocksR3 : GrailTrialCompositeEncounter
{
    protected override IReadOnlyList<MonsterModel> TemplateMonsters() => new MonsterModel[]
    {
        ModelDb.Monster<TerrorEel>(),
        ModelDb.Monster<SludgeSpinner>(),
    };
}

public sealed class GrailTrialUnderdocksR4 : GrailTrialCompositeEncounter
{
    protected override IReadOnlyList<MonsterModel> TemplateMonsters() => new MonsterModel[]
    {
        ModelDb.Monster<TerrorEel>(),
        ModelDb.Monster<SkulkingColony>(),
    };
}

public sealed class GrailTrialUnderdocksR5 : GrailTrialCompositeEncounter
{
    protected override IReadOnlyList<MonsterModel> TemplateMonsters() => new MonsterModel[]
    {
        ModelDb.Monster<TerrorEel>(),
        ModelDb.Monster<CorpseSlug>(),
        ModelDb.Monster<CorpseSlug>(),
        ModelDb.Monster<CorpseSlug>(),
    };
}

// ---------------- 第四幕 Glory（精英 234/276/300，Boss 599） ----------------
// 第 3-5 轮：Soul Nexus（29 重击 + 6 点多段 + 18 攻击 + 易伤/虚弱）、Mecha Knight（25/8/35 重击 + Burn + 神器/力量）、
// Scroll of Biting（4 只：14 重击 + 5×2 + 力量成长）、Frog Knight（21/13/35 重击 + 虚弱/格挡/力量）。
public sealed class GrailTrialGloryR3 : GrailTrialCompositeEncounter
{
    protected override IReadOnlyList<MonsterModel> TemplateMonsters() => new MonsterModel[]
    {
        ModelDb.Monster<SoulNexus>(),
        ModelDb.Monster<ScrollOfBiting>(),
        ModelDb.Monster<ScrollOfBiting>(),
        ModelDb.Monster<ScrollOfBiting>(),
        ModelDb.Monster<ScrollOfBiting>(),
    };
}

public sealed class GrailTrialGloryR4 : GrailTrialCompositeEncounter
{
    protected override IReadOnlyList<MonsterModel> TemplateMonsters() => new MonsterModel[]
    {
        ModelDb.Monster<MechaKnight>(),
        ModelDb.Monster<ScrollOfBiting>(),
        ModelDb.Monster<ScrollOfBiting>(),
        ModelDb.Monster<ScrollOfBiting>(),
        ModelDb.Monster<ScrollOfBiting>(),
    };
}

public sealed class GrailTrialGloryR5 : GrailTrialCompositeEncounter
{
    protected override IReadOnlyList<MonsterModel> TemplateMonsters() => new MonsterModel[]
    {
        ModelDb.Monster<MechaKnight>(),
        ModelDb.Monster<FrogKnight>(),
    };
}
