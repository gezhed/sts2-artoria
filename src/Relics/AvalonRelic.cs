using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Artoria.Anim;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Relics;

/// <summary>
/// 特殊遗物 阿瓦隆 · 理想乡（2027-01-01 第四轮重做，Rare）。
///
/// 阿瓦隆能量（跨战斗 / 跨房间 / 随存档持久化的整数资源，SavedSpireField）：
///  · 获得遗物时拥有 3 点（默认值；旧存档没有该字段时读到的也是默认值 3），上限 5；
///  · 每次完成一次篝火访问后 +1（上限 5）；同一场篝火访问无论锻造几次（湖之祝福连续两次）只 +1；
///  · 每场战斗首次受到未被格挡的敌方伤害：-1 并获得 12 点普通格挡（本场只触发一次）；
///  · 战斗中受到致命伤害且能量 ≥ 2：-2 阻止死亡，恢复最大生命值的 25%（向下取整，至少 1）并获得 2 点敏捷（本场一次）；
///  · 能量不足时不消耗、不产生负数；战斗结束/新战斗只重置本场触发标记，不重置能量。
///
/// 紧急护盾的逐段时机：
///  · 非致命段的未被格挡伤害：在每次 CreatureCmd.Damage 的逐段结算结束后由 AfterDamageReceived 触发
///    （AttackCommand 的每一段都是独立的 CreatureCmd.Damage 调用，因此第一段穿透后立刻获得 12 格挡，
///    同一次攻击的后续段可以被这份新格挡吸收；不是等整次 AttackCommand 结束才触发）；
///  · 致命段：AfterDamageReceived 不会对已死亡目标触发，所以由 AfterDamageGiven 记录「这次致死伤害是否为敌方未被格挡伤害」，
///    在 ShouldDie 中优先判定复活并扣除 2 点，复活成功（AfterPreventingDeath 回血 + 敏捷）后，再按同一伤害结果触发本场首次护盾
///    （剩余能量 ≥ 1 才再 -1 并 +12 格挡）；复活失败则角色按原版流程死亡，不会在死亡后触发护盾。
///
/// 篝火去重：
///  · 以「当前 RestSiteRoom 房间实例」作为一次篝火访问的唯一标识（_restoredRestSites 记录已恢复过的房间实例）；
///  · 休息 / 锻造的成功钩子（AfterRestSiteHeal，isMimicked=false；AfterRestSiteSmith）立即尝试恢复，同一房间实例已恢复过则跳过
///    —— 因此湖之祝福的一次访问里两次 AfterRestSiteSmith 只恢复 1 点；
///  · 其它篝火选项（或直接跳过）在离开篝火进入下一个房间的 AfterRoomEntered 里用同一房间实例兜底恢复一次；
///  · 不使用长期布尔开关，新的篝火是新的房间实例，会正常恢复。
///
/// 显示：
///  · 复用原版遗物计数（ShowCounter=true，DisplayAmount=当前能量）；原版计数只能显示整数，
///    由 Harmony 补丁 ArtoriaRelicCounterPatch 在同一个原版刷新入口把文本格式化为「当前能量/上限」（例如 3/5）；
///  · 遗物动态描述的末尾也通过 DynamicVars 的 {Energy}/{MaxEnergy} 实时显示当前能量/上限；
///  · 每次能量变化都立即调用 InvokeDisplayAmountChanged() → 原版 NRelicInventoryHolder.RefreshAmount → 计数立即更新。
/// </summary>
public sealed class AvalonRelic : ArtoriaRelic
{
    public const int InitialEnergy = 3;
    public const int MaxEnergy = 5;
    public const int EnergyPerRestSite = 1;
    public const int ShieldEnergyCost = 1;
    public const int ReviveEnergyCost = 2;
    public const int ShieldBlock = 12;
    public const int ReviveDexterity = 2;
    public const decimal ReviveHealPercent = 0.25m;

    /// <summary>阿瓦隆能量（跨战斗、跨房间、随存档保存）。默认 3（新获得 / 旧存档无此字段）；上限 5。</summary>
    public static readonly SavedSpireField<AvalonRelic, int> Energy =
        new SavedSpireField<AvalonRelic, int>(() => InitialEnergy, "AvalonEnergy");

    // ---- 每场战斗的触发标记（按当前 Creature.CombatState 引用自动重置，不依赖 BeforeCombatStart 是否在某处被调用） ----
    private object? _combatToken;
    private bool _revivedThisCombat;
    private bool _pendingRevive;
    private bool _shieldUsedThisCombat;
    private bool _lethalHitFromEnemy;

    // ---- 篝火访问去重（以 RestSiteRoom 实例为唯一标识，不持久化） ----
    private readonly HashSet<RestSiteRoom> _restoredRestSites = new HashSet<RestSiteRoom>();
    private RestSiteRoom? _activeRestSite;

    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override string IconKey => "anchor";

    public override List<(string, string)>? Localization => new List<(string, string)>
    {
        ("title", "阿瓦隆 · 理想乡"),
        ("description", "获得时拥有 3 点阿瓦隆能量，能量上限为 5 点。每次完成篝火访问后，恢复 1 点阿瓦隆能量。\n\n每场战斗中，受到致命伤害时，若拥有至少 2 点阿瓦隆能量，消耗 2 点阿瓦隆能量并阻止死亡：恢复最大生命值 25% 的生命（至少 1 点），获得 2 点敏捷（每场战斗 1 次）。\n\n每场战斗中，若拥有至少 1 点阿瓦隆能量，首次受到未被格挡的敌方伤害时，消耗 1 点阿瓦隆能量，获得 12 点格挡。致命伤害先结算复活，再结算这条效果。\n\n当前能量：{Energy}/{MaxEnergy}")
    };

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DynamicVar("Energy", InitialEnergy),
        new DynamicVar("MaxEnergy", MaxEnergy)
    };

    // ---- 显示 ----

    public override bool ShowCounter => true;

    public override int DisplayAmount => CurrentEnergy;

    /// <summary>顶栏计数文本：当前能量/上限（由原版计数入口的 Harmony 补丁写入）。</summary>
    public string DisplayCounterText => $"{CurrentEnergy}/{MaxEnergy}";

    /// <summary>当前阿瓦隆能量（0..5）。读取时钳制到合法范围并同步 DynamicVars 里的 {Energy} 描述变量。</summary>
    public int CurrentEnergy
    {
        get
        {
            int raw = Energy.Get(this);
            int clamped = raw < 0 ? 0 : (raw > MaxEnergy ? MaxEnergy : raw);
            if (clamped != raw)
            {
                Energy.Set(this, clamped);
            }
            try
            {
                DynamicVars["Energy"].BaseValue = clamped;
            }
            catch
            {
                // 显示变量同步失败不影响逻辑。
            }
            return clamped;
        }
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        try
        {
            DynamicVars["Energy"].BaseValue = CurrentEnergy;
        }
        catch
        {
        }
    }

    private void SyncEnergyDescription()
    {
        try
        {
            DynamicVars["Energy"].BaseValue = CurrentEnergy;
        }
        catch
        {
        }
    }

    /// <summary>消耗指定数量能量；不足时不消耗、不产生负数，返回是否成功。</summary>
    public bool TrySpendEnergy(int amount)
    {
        if (amount <= 0)
        {
            return true;
        }
        int current = CurrentEnergy;
        if (current < amount)
        {
            return false;
        }
        Energy.Set(this, current - amount);
        SyncEnergyDescription();
        InvokeDisplayAmountChanged();
        Trace($"ENERGY spend -{amount} -> {CurrentEnergy}/{MaxEnergy}");
        return true;
    }

    /// <summary>恢复指定数量能量（上限 5）；已满时不增加，返回是否发生变化。</summary>
    public bool TryRestoreEnergy(int amount)
    {
        if (amount <= 0)
        {
            return false;
        }
        int current = CurrentEnergy;
        if (current >= MaxEnergy)
        {
            return false;
        }
        int next = Math.Min(MaxEnergy, current + amount);
        Energy.Set(this, next);
        SyncEnergyDescription();
        InvokeDisplayAmountChanged();
        Trace($"ENERGY restore +{next - current} -> {CurrentEnergy}/{MaxEnergy}");
        return true;
    }

    /// <summary>仅供 DebugOnly 测试命令：直接设置能量（钳制到 0..5）并刷新显示。</summary>
    public void DebugSetEnergy(int value)
    {
        Energy.Set(this, Math.Max(0, Math.Min(MaxEnergy, value)));
        SyncEnergyDescription();
        InvokeDisplayAmountChanged();
    }

    // ---- 每场战斗的标记重置 ----

    private void EnsureCombat(Creature? creature)
    {
        object? token = creature?.CombatState;
        if (!ReferenceEquals(_combatToken, token))
        {
            _combatToken = token;
            _revivedThisCombat = false;
            _pendingRevive = false;
            _shieldUsedThisCombat = false;
            _lethalHitFromEnemy = false;
        }
    }

    public override Task BeforeCombatStart()
    {
        // 每场战斗只重置本场的护盾/复活触发标记，不重置能量（能量跨战斗持久化）。
        _combatToken = Owner?.Creature?.CombatState;
        _revivedThisCombat = false;
        _pendingRevive = false;
        _shieldUsedThisCombat = false;
        _lethalHitFromEnemy = false;
        // 不再给予 BarricadePower：格挡保留只由「永恒的卡美洛」提供。
        return Task.CompletedTask;
    }

    // ---- 测试/状态读取 ----

    public bool ShieldUsedThisCombat
    {
        get
        {
            EnsureCombat(Owner?.Creature);
            return _shieldUsedThisCombat;
        }
    }

    public bool RevivedThisCombat
    {
        get
        {
            EnsureCombat(Owner?.Creature);
            return _revivedThisCombat;
        }
    }

    /// <summary>测试用：模拟一场新战斗（只清本场触发标记，不动能量），用于在同一场景里验证「下一场战斗重置机会、不重置能量」。</summary>
    public void DebugResetCombatFlags()
    {
        _combatToken = null;
        _revivedThisCombat = false;
        _pendingRevive = false;
        _shieldUsedThisCombat = false;
        _lethalHitFromEnemy = false;
    }

    // ---- 战斗内：伤害记录 / 紧急护盾 / 复活 ----

    private static bool IsEnemyDamage(Creature me, Creature? dealer)
    {
        return dealer != null && dealer != me && dealer.Side != me.Side;
    }

    /// <summary>
    /// 记录「本次致死伤害是否是敌方来源的未被格挡伤害」。
    /// 死亡目标不会收到 AfterDamageReceived，但 AfterDamageGiven 一定会在 Kill（ShouldDie）之前调用；
    /// 所以能否在复活后补触发护盾，取决于这里记下的这一笔（只对 target==自己 且 WasTargetKilled 的伤害生效）。
    /// </summary>
    public override Task AfterDamageGiven(PlayerChoiceContext choiceContext, Creature? dealer, DamageResult result, ValueProp props, Creature target, CardModel? cardSource)
    {
        try
        {
            Creature? me = Owner?.Creature;
            if (me == null || target != me || result == null || !result.WasTargetKilled)
            {
                return Task.CompletedTask;
            }
            EnsureCombat(me);
            _lethalHitFromEnemy = IsEnemyDamage(me, dealer) && result.UnblockedDamage > 0;
        }
        catch
        {
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// 每次 CreatureCmd.Damage（逐段）结算之后、且未致死时调用：实际发生在自己身上的未被格挡敌方伤害 →
    /// 本场首次消耗 1 点能量并获得 12 点格挡（随后同一 AttackCommand 的后续段即可被新格挡吸收）。
    /// 完全格挡（UnblockedDamage==0）、自己/无来源伤害、战斗外变化都不会触发。
    /// </summary>
    public override async Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target, DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        try
        {
            Creature? me = Owner?.Creature;
            if (me == null || target != me || result == null)
            {
                return;
            }
            if (!CombatManager.Instance.IsInProgress || me.CombatState == null)
            {
                return;
            }
            EnsureCombat(me);
            if (result.UnblockedDamage <= 0)
            {
                return; // 完全格挡：没有实际生命伤害，不触发。
            }
            if (!IsEnemyDamage(me, dealer))
            {
                return; // 只统计敌方来源的实际伤害；自己消耗生命、自己造成的伤害等不触发。
            }
            await TryTriggerEmergencyShieldAsync(choiceContext, me);
        }
        catch (Exception ex)
        {
            Trace("SHIELD-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private async Task TryTriggerEmergencyShieldAsync(PlayerChoiceContext choiceContext, Creature me)
    {
        if (_shieldUsedThisCombat || !me.IsAlive)
        {
            return;
        }
        if (CurrentEnergy < ShieldEnergyCost)
        {
            return; // 没有能量：不获得格挡，也不消耗。
        }
        _shieldUsedThisCombat = true;
        if (!TrySpendEnergy(ShieldEnergyCost))
        {
            _shieldUsedThisCombat = false;
            return;
        }
        Flash();
        // 12 点普通格挡：ValueProp.Unpowered 是原版遗物/能力给格挡的常规方式（走正常的 GainBlock，不额外吃敏捷）。
        await CreatureCmd.GainBlock(me, (decimal)ShieldBlock, ValueProp.Unpowered, null, false);
        Trace($"SHIELD triggered energy={CurrentEnergy}/{MaxEnergy} block={me.Block}");
    }

    /// <summary>
    /// 死亡拦截：只在战斗中、同一场战斗还没复活过、且当前能量 ≥ 2 时消耗 2 点能量阻止死亡。
    /// 真正的回血/敏捷在 AfterPreventingDeath 中执行（由原版 Kill 流程保证只调用一次）。
    /// </summary>
    public override bool ShouldDie(Creature creature)
    {
        if (Owner == null || creature != Owner.Creature)
        {
            return true;
        }
        if (creature.CombatState == null || !CombatManager.Instance.IsInProgress)
        {
            return true; // 战斗外不触发。
        }
        EnsureCombat(creature);
        if (_revivedThisCombat)
        {
            return true; // 同一场战斗只能复活一次。
        }
        if (CurrentEnergy < ReviveEnergyCost)
        {
            return true; // 能量不足 2 点：无法复活，按原版流程死亡（不会触发护盾）。
        }
        if (!TrySpendEnergy(ReviveEnergyCost))
        {
            return true;
        }
        _revivedThisCombat = true;
        _pendingRevive = true;
        return false;
    }

    /// <summary>
    /// 复活结算（每次成功阻止死亡只调用一次）：恢复最大生命值的 25%（向下取整，至少 1 点）并获得 2 点敏捷（本场战斗）。
    /// 随后若这次致命伤害是敌方未被格挡伤害，且本场首次护盾尚未触发、剩余能量 ≥ 1：
    /// 再消耗 1 点能量并获得 12 点格挡（复活优先于护盾；能量不够则不触发）。
    /// </summary>
    public override async Task AfterPreventingDeath(Creature creature)
    {
        if (Owner == null || creature != Owner.Creature || !_pendingRevive)
        {
            return;
        }
        _pendingRevive = false;

        decimal heal = Math.Max(1m, Math.Floor((decimal)creature.MaxHp * ReviveHealPercent));
        await CreatureCmd.Heal(creature, heal, true);
        await PowerCmd.Apply<DexterityPower>(new ThrowingPlayerChoiceContext(), creature, (decimal)ReviveDexterity, creature, null);
        Trace($"REVIVE healed={heal} energy={CurrentEnergy}/{MaxEnergy} dex=+{ReviveDexterity}");

        if (_lethalHitFromEnemy)
        {
            _lethalHitFromEnemy = false;
            await TryTriggerEmergencyShieldAsync(new ThrowingPlayerChoiceContext(), creature);
        }
    }

    // ---- 篝火访问：每次访问最多恢复 1 点 ----

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        try
        {
            if (room is RestSiteRoom rest)
            {
                if (_activeRestSite != null && !ReferenceEquals(_activeRestSite, rest))
                {
                    // 上一个篝火若还没结算（极端情况：连续进入两个篝火房间），先兜底恢复再开启新访问。
                    RestoreForRestSite(_activeRestSite);
                }
                _activeRestSite = rest; // 新的篝火访问开始（新的房间实例 = 新的唯一标识）。
            }
            else if (_activeRestSite != null)
            {
                RestSiteRoom finished = _activeRestSite;
                _activeRestSite = null;
                // 离开篝火进入下一个房间 = 本次篝火访问完成。若还没恢复过（选了其它选项、或直接跳过），在这里恢复一次。
                RestoreForRestSite(finished);
            }
        }
        catch (Exception ex)
        {
            Trace("ROOM-ENTER-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
        return Task.CompletedTask;
    }

    /// <summary>在篝火处休息后：真实篝火（非事件模仿）按当前篝火房间去重恢复 1 点。</summary>
    public override Task AfterRestSiteHeal(Player player, bool isMimicked)
    {
        if (!isMimicked && player == Owner)
        {
            RestoreForCurrentRestSite();
        }
        return Task.CompletedTask;
    }

    /// <summary>在篝火处锻造后：按当前篝火房间去重恢复 1 点（遥远理想城连续两次锻造只算同一次访问）。</summary>
    public override Task AfterRestSiteSmith(Player player)
    {
        if (player == Owner)
        {
            RestoreForCurrentRestSite();
        }
        return Task.CompletedTask;
    }

    private void RestoreForCurrentRestSite()
    {
        try
        {
            // 正常篝火界面中 CurrentRoom 就是当前的 RestSiteRoom 实例；测试/读档情况下回退到记录的当前访问。
            if (Owner?.RunState?.CurrentRoom is RestSiteRoom room)
            {
                RestoreForRestSite(room);
            }
            else if (_activeRestSite != null)
            {
                RestoreForRestSite(_activeRestSite);
            }
        }
        catch (Exception ex)
        {
            Trace("REST-RESTORE-ERROR " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private void RestoreForRestSite(RestSiteRoom room)
    {
        if (room == null || _restoredRestSites.Contains(room))
        {
            return; // 本次篝火访问已经恢复过：绝不重复（双锻造 / 休息后再锻造 / 离开兜底都会落到这里）。
        }
        _restoredRestSites.Add(room);
        TryRestoreEnergy(EnergyPerRestSite);
    }

    private static void Trace(string message)
    {
        try
        {
            if (ArtoriaAnim.TraceEnabled)
            {
                ModEntry.Logger.Info("[ArtoriaAvalon][+ms=" + Godot.Time.GetTicksMsec() + "] " + message);
            }
        }
        catch
        {
            // 日志失败不影响战斗。
        }
    }
}
