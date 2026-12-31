using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Artoria.Relics;

/// <summary>
/// 特殊遗物 阿瓦隆。
///  · 阿尔托莉雅的格挡不会在回合结束时清除：战斗开始时获得原版 BarricadePower（壁垒），复用原生 ShouldClearBlock 机制。
///  · 获得一次复活机会：死亡判定时阻止一次死亡（ShouldDie），恢复最大生命值的 25% 并立即获得 2 点敏捷（本场战斗）。
///  · 复活机会使用后进入冷却（ReviveReady=false，由 SavedSpireField 持久化），同一场战斗不会再次触发。
///  · 在篝火处（休息或锻造后）恢复复活机会。
///  · 敏捷是战斗内 Power（DexterityPower），战斗结束自动消失，不会跨战斗保留。
/// </summary>
public sealed class AvalonRelic : ArtoriaRelic
{
    /// <summary>复活机会是否可用（默认可用；使用后为 false；篝火恢复为 true）。跨战斗持久化。</summary>
    public static readonly SavedSpireField<AvalonRelic, bool> ReviveReady =
        new SavedSpireField<AvalonRelic, bool>(() => true, "ReviveReady");

    private bool _revivedThisCombat;
    private bool _pendingRevive;

    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override string IconKey => "anchor";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "阿瓦隆 · 理想乡"),
        ("description", "阿尔托莉雅的格挡不会在回合结束时清除。获得一次复活机会：死亡时恢复最大生命值的 25% 并立即获得 2 点敏捷（持续本场战斗）。复活机会使用后进入冷却，可在篝火处恢复。")
    };

    public override async Task BeforeCombatStart()
    {
        _revivedThisCombat = false;
        _pendingRevive = false;
        Creature? creature = Owner?.Creature;
        if (creature?.CombatState == null)
        {
            return;
        }

        // 复用原生“壁垒”机制：ShouldClearBlock 返回 false → 格挡跨回合保留。
        await PowerCmd.Apply<BarricadePower>(new ThrowingPlayerChoiceContext(), creature, 1m, creature, null);
    }

    public override bool ShouldDie(Creature creature)
    {
        if (Owner == null || creature != Owner.Creature)
        {
            return true;
        }
        // 只在战斗中触发复活。
        if (creature.CombatState == null)
        {
            return true;
        }
        // 同一场战斗只能触发一次。
        if (_revivedThisCombat)
        {
            return true;
        }
        // 复活机会已用尽（冷却中），直到在篝火处恢复。
        if (!ReviveReady.Get(this))
        {
            return true;
        }

        // 消耗复活机会：使用后进入冷却。
        ReviveReady.Set(this, false);
        _revivedThisCombat = true;
        _pendingRevive = true;
        return false;
    }

    public override async Task AfterPreventingDeath(Creature creature)
    {
        if (Owner == null || creature != Owner.Creature || !_pendingRevive)
        {
            return;
        }
        _pendingRevive = false;

        // 恢复最大生命值的 25%（向下取整，至少 1 点）。
        decimal heal = Math.Max(1m, Math.Floor((decimal)creature.MaxHp * 0.25m));
        await CreatureCmd.Heal(creature, heal, true);

        // 立即获得 2 点敏捷，持续本场战斗（战斗内 Power，不跨战斗保留）。
        await PowerCmd.Apply<DexterityPower>(new ThrowingPlayerChoiceContext(), creature, 2m, creature, null);
    }

    /// <summary>在篝火处休息后：恢复复活机会。</summary>
    public override Task AfterRestSiteHeal(Player player, bool isMimicked)
    {
        if (player == Owner)
        {
            ReviveReady.Set(this, true);
        }
        return Task.CompletedTask;
    }

    /// <summary>在篝火处锻造后：恢复复活机会（与遥远理想城的额外锻造兼容）。</summary>
    public override Task AfterRestSiteSmith(Player player)
    {
        if (player == Owner)
        {
            ReviveReady.Set(this, true);
        }
        return Task.CompletedTask;
    }
}
