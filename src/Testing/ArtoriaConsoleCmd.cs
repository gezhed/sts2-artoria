using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Audio;
using Artoria.Character;
using Artoria.Powers;
using Artoria.Relics;
using Artoria.Trial;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace Artoria.Testing;

/// <summary>
/// 开发/测试用控制台命令（DebugOnly，仅供 --scenario 自动化与开发者控制台使用）：
///  · artoria state                      打印一行可断言的状态摘要（HP/格挡/能量/Powers/遗物/敌人意图/牌堆）
///  · artoria hit &lt;dmg&gt; &lt;enemyIdx&gt; &lt;hits&gt;  模拟一名敌人对阿尔托莉雅发动攻击（powered 攻击伤害），可多段
///  · artoria canplay &lt;handIdx&gt;          检查某张手牌当前是否可打出（不打出）
///  · artoria desc &lt;handIdx&gt;             打印某张手牌的当前卡面描述，以及“克隆并升到下一档”后的升级预览描述
///  · artoria revive                      查看阿瓦隆复活机会状态
///  · artoria restsmith / restheal        触发篝火锻造 / 休息后的钩子（验证复活机会恢复）
///  · artoria enemyattack &lt;dmg&gt; &lt;enemyIdx&gt; &lt;hits&gt;  让一名敌人以真实 AttackCommand 对玩家侧发动多段攻击（走完整攻击流程与 AfterAttack）
///  · artoria kill &lt;enemyIdx&gt;            直接击杀一名存活敌人（验证集火目标在反击阶段前死亡）
///  · artoria model                      测试专用：把本地玩家角色模型替换为阿尔托莉雅（ScenarioRunner 固定铁甲战士开局，仅用于验证阿尔托莉雅视觉/动画）
///  · artoria texts                      打印角色/遗物/自定义 Power 的最终显示文本（含当前战斗中的 Power 实例）
///  · artoria hist                       打印当前回合的原版战斗历史摘要（出牌条目 / 每次 AttackCommand 的伤害段 / 逐次受伤 / 格挡）
/// 只是测试辅助，不改变任何游戏规则。
/// </summary>
public sealed class ArtoriaConsoleCmd : AbstractConsoleCmd
{
    public override string CmdName => "artoria";

    public override string Args => "state | hist | phase | phaserun | phaserunbg | phasereset | nextturn | clearblock | enemyblock <enemyIdx> <amount> | hit <dmg> <enemyIdx> <hits> | selfhit <dmg> | sideend <enemy|player> | sidestart <enemy|player> | enemyattack <dmg> <enemyIdx> <hits> | enemyattackall <dmg> <enemyIdx> <hits> | allyattack <dmg> <enemyIdx> <allyIdx> <hits> | trigger <name> | kill <enemyIdx> | model | uidump | canplay <handIdx> | desc <handIdx> | texts | rarity | pools | startdeck | deckadd <cardId> | smith <cardId> | avalon [set <n>|save] | revive | restenter | restleave | restsite | restsmith | restheal | voice [category] | dismiss | uiscene | shopenter | chains [apply <n>|clear|state] | picker [on [idx]|set <idx>|off|reset|log] | glow [get|set <n>|add <n>] | tryplay <handIdx> | modelinfo <cardId> | trial [state|options|start|continue|claim|ok|pick <idx>|testselector <on|off>|resumeclaim|candidates|desc|uistate|uiscene|uifault <none|popup-create|popup-add-reject|relic-create|card-create|noble-render>|uikill-popup [direct]|uikill-overlay]";

    public override string Description => "Artoria prototype test helper (state dump + simulated enemy attack).";

    public override bool IsNetworked => false;

    public override bool DebugOnly => true;

    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        Player? me = issuingPlayer ?? LocalContext.GetMe(RunManager.Instance.DebugOnlyGetState());
        if (me == null)
        {
            return new CmdResult(false, "ARTORIA no local player");
        }
        string sub = args.Length > 0 ? args[0].ToLowerInvariant() : "state";
        try
        {
            switch (sub)
            {
                case "state":
                    return new CmdResult(true, StateLine(me));

                case "hist":
                    // 测试用（DebugOnly，只读）：当前回合的原版战斗历史摘要，用于验证多段攻击的独立伤害段数
                    // 与实际出牌次数（不改变战斗规则）。
                    return new CmdResult(true, HistoryLine(me));

                case "picker":
                {
                    // 测试用（DebugOnly）：安装/卸载原版 ICardSelector 测试选择器，驱动龙之炉心/先吃饭吧的原版三选一调用。
                    //   artoria picker on [idx]  安装（按 idx 自动选一张；重复调用只更新索引）
                    //   artoria picker set <idx> 更新选择索引（0 起）
                    //   artoria picker off       卸载（恢复原版选牌屏路径）
                    //   artoria picker reset     清空记录
                    //   artoria picker           输出最近一次候选清单/索引/min/max/picked（进场景日志）
                    string modePk = args.Length > 1 ? args[1].ToLowerInvariant() : "log";
                    if (modePk == "on")
                    {
                        int idxPk = 0;
                        if (args.Length > 2) int.TryParse(args[2], out idxPk);
                        if (idxPk < 0) idxPk = 0;
                        ArtoriaTestCardSelector.SelectIndex = idxPk;
                        string installPk = ArtoriaTestCardSelector.Install(me);
                        return new CmdResult(true, $"ARTORIA_PICKER_CMD on={installPk} index={idxPk}");
                    }
                    if (modePk == "off")
                    {
                        return new CmdResult(true, "ARTORIA_PICKER_CMD off=" + ArtoriaTestCardSelector.Uninstall());
                    }
                    if (modePk == "set")
                    {
                        int idxSetPk = 0;
                        if (args.Length > 2 && int.TryParse(args[2], out int parsedPk)) idxSetPk = parsedPk;
                        if (idxSetPk < 0) idxSetPk = 0;
                        ArtoriaTestCardSelector.SelectIndex = idxSetPk;
                        return new CmdResult(true, "ARTORIA_PICKER_CMD set=" + idxSetPk);
                    }
                    if (modePk == "reset")
                    {
                        ArtoriaTestCardSelector.ResetLog();
                        return new CmdResult(true, "ARTORIA_PICKER_CMD reset");
                    }
                    return new CmdResult(true, ArtoriaTestCardSelector.Describe());
                }

                case "glow":
                {
                    // 测试用（DebugOnly）：读取/设置辉光（走同一个 GlowPower / PowerCmd 接口，不新建资源）。
                    //   artoria glow get | set <n> | add <n>
                    string modeGl = args.Length > 1 ? args[1].ToLowerInvariant() : "get";
                    int curGl = GlowPower.GetAmount(me.Creature);
                    if (modeGl == "set" || modeGl == "add")
                    {
                        if (args.Length < 3 || !int.TryParse(args[2], out int amountGl) || amountGl < 0)
                        {
                            return new CmdResult(false, "usage: artoria glow get | set <n> | add <n>");
                        }
                        int targetGl = modeGl == "set" ? amountGl : curGl + amountGl;
                        if (targetGl <= 0)
                        {
                            Task tGlowRemove = PowerCmd.Remove<GlowPower>(me.Creature);
                            return new CmdResult(tGlowRemove, true, $"ARTORIA_GLOW {modeGl} from={curGl} to=0");
                        }
                        Task tGlowApply = PowerCmd.Apply<GlowPower>(new BlockingPlayerChoiceContext(), me.Creature, (decimal)(targetGl - curGl), me.Creature, null, true);
                        return new CmdResult(tGlowApply, true, $"ARTORIA_GLOW {modeGl} from={curGl} to={targetGl}");
                    }
                    return new CmdResult(true, $"ARTORIA_GLOW now={curGl}");
                }

                case "tryplay":
                {
                    // 测试用（DebugOnly）：按原版 TryManualPlay 入口尝试打出一张手牌，返回 canPlay/tryManualPlay 与辉光/能量（用于证明辉光不足时不会支付）。
                    // 仅对预期不可打出的牌使用；可打出的牌会真的进入出牌队列。
                    if (args.Length < 2 || !int.TryParse(args[1], out int idxTp))
                    {
                        return new CmdResult(false, "usage: artoria tryplay <handIdx>");
                    }
                    CardPile handTp = PileType.Hand.GetPile(me);
                    if (idxTp < 0 || idxTp >= handTp.Cards.Count)
                    {
                        return new CmdResult(false, $"ARTORIA_TRYPLAY bad index {idxTp}; hand={handTp.Cards.Count}");
                    }
                    CardModel cardTp = handTp.Cards[idxTp];
                    bool canTp = cardTp.CanPlay();
                    bool okTp = canTp && cardTp.TryManualPlay(null);
                    return new CmdResult(true, $"ARTORIA_TRYPLAY idx={idxTp} id={cardTp.Id.Entry} canPlay={canTp} tryManualPlay={okTp} glow={GlowPower.GetAmount(me.Creature)} energy={(me.PlayerCombatState?.Energy ?? -1)}");
                }

                case "modelinfo":
                {
                    // 测试用（DebugOnly）：按模型 ID 打印卡牌模型的元信息（类型/稀有度/费用/关键词/本地化原文），不依赖手牌。
                    if (args.Length < 2)
                    {
                        return new CmdResult(false, "usage: artoria modelinfo <cardId>");
                    }
                    string wantMi = args[1].ToUpperInvariant();
                    if (!wantMi.Contains("-"))
                    {
                        wantMi = "ARTORIA-" + wantMi;
                    }
                    CardModel? mcMi = ModelDb.AllCards.FirstOrDefault(c => c.Id.Entry == wantMi);
                    if (mcMi == null)
                    {
                        return new CmdResult(false, "ARTORIA_MODEL not found " + wantMi);
                    }
                    string locMi = "title=" + OneLine(mcMi.TitleLocString.GetRawText()) + " desc=" + OneLine(mcMi.Description.GetRawText());
                    return new CmdResult(true, $"ARTORIA_MODEL id={mcMi.Id.Entry} type={mcMi.Type} rarity={mcMi.Rarity} baseCost={mcMi.EnergyCost.Canonical} maxUpgrade={mcMi.MaxUpgradeLevel} canonicalKw={{{string.Join(",", mcMi.CanonicalKeywords)}}} loc=[{locMi}]");
                }

                case "chains":
                {
                    // 测试用（DebugOnly）：模拟原版「魂缚锁链」ChainsOfBindingPower 施加到玩家身上
                    //（原版 Queen 等怪物用 PowerCmd.Apply<ChainsOfBindingPower>(ctx, targets, amount, Creature, null) 给玩家施加）。
                    // 用于验证：原版锁链会在玩家回合结束时清除所有 Bound 时，星之加护仍能凭辅助标记在下一回合回收。
                    string mode = args.Length > 1 ? args[1].ToLowerInvariant() : "state";
                    if (mode == "apply")
                    {
                        decimal amount = 1m;
                        if (args.Length > 2 && decimal.TryParse(args[2], out decimal parsed) && parsed >= 1m)
                        {
                            amount = parsed;
                        }
                        Task applyTask = PowerCmd.Apply<ChainsOfBindingPower>(new BlockingPlayerChoiceContext(), me.Creature, amount, me.Creature, null);
                        return new CmdResult(applyTask, true, "ARTORIA_CHAINS apply=" + amount);
                    }
                    if (mode == "clear")
                    {
                        Task removeTask = PowerCmd.Remove<ChainsOfBindingPower>(me.Creature);
                        return new CmdResult(removeTask, true, "ARTORIA_CHAINS cleared");
                    }
                    return new CmdResult(true, "ARTORIA_CHAINS " + StateLine(me));
                }

                case "phase":
                {
                    // 统一反击阶段 / 动画驱动的调试摘要（请求组数、独立伤害次数、队列、演出状态、Spine 事件计数）。
                    return new CmdResult(true, "ARTORIA_PHASE " + CounterPhase.Describe(me.Creature) + " anim={" + ArtoriaAnim.Describe(me.Creature) + "}");
                }

                case "phaserun":
                {
                    // 测试用：在当前（玩家）回合内立即运行统一反击阶段，处理此前由 enemyattack/allyattack 收集的请求。
                    // 真实流程中阶段由敌方回合结束的 Hook.AfterSideTurnEnd 触发（见 CounterPower/CounterStancePower 等）。
                    Task tR = CounterPhase.RunIfNeededAsync(new BlockingPlayerChoiceContext(), me.Creature);
                    return new CmdResult(tR, true, "ARTORIA_PHASERUN " + CounterPhase.Describe(me.Creature));
                }

                case "phaserunbg":
                {
                    // 测试用（窗口截图）：启动统一反击阶段但不让 ScenarioRunner 等待其 Task，
                    // 这样随后的 wait/screenshot 命令能在剑击动画播放期间抓帧。
                    Task tBg = CounterPhase.RunIfNeededAsync(new BlockingPlayerChoiceContext(), me.Creature);
                    _ = tBg.ContinueWith(t =>
                    {
                        if (t.IsFaulted)
                        {
                            ModEntry.Logger.Info("[ArtoriaPhase] phaserunbg faulted: " + t.Exception);
                        }
                    }, TaskScheduler.Default);
                    return new CmdResult(true, "ARTORIA_PHASERUNBG started " + CounterPhase.Describe(me.Creature));
                }

                case "phasereset":
                {
                    // 测试用：仅清「本回合阶段已完成」标记与队列（不影响正常规则；正常玩法不会执行）。
                    CounterPhase.DebugResetForTest(me.Creature);
                    return new CmdResult(true, "ARTORIA_PHASERESET " + CounterPhase.Describe(me.Creature));
                }

                case "nextturn":
                {
                    // 测试用：模拟“新的敌方回合开始”——清空每个敌人的本回合反击组数计数并开启新一轮请求收集。
                    // 不改变玩家回合数/能量/手牌/敌人意图（正常玩法由 CounterPower.AfterSideTurnStart(Enemy) 做同样的事）。
                    if (me.Creature.Powers.OfType<CounterPower>().Any())
                    {
                        foreach (CounterPower cp in me.Creature.Powers.OfType<CounterPower>())
                        {
                            cp.ResetUsedForTest();
                        }
                        CounterPhase.NotifyEnemyTurnStarted(me.Creature);
                    }
                    return new CmdResult(true, "ARTORIA_NEXTTURN " + CounterPhase.Describe(me.Creature));
                }

                case "clearblock":
                {
                    // 测试用：把玩家的格挡清零（脱离危险值以精确验证反击每击数值；正常玩法不会执行）。
                    int had = me.Creature.Block;
                    Task tB = CreatureCmd.LoseBlock(new BlockingPlayerChoiceContext(), me.Creature, (decimal)had, me.Creature);
                    return new CmdResult(tB, true, $"ARTORIA_CLEARBLOCK from={had} to={me.Creature.Block}");
                }

                case "enemyblock":
                {
                    // 测试用：给一名存活敌人增加格挡（用于验证「被格挡完全抵消的反击不计入乘势而起/乘胜追击历史」）。
                    if (args.Length < 3)
                    {
                        return new CmdResult(false, "usage: artoria enemyblock <enemyIdx> <amount>");
                    }
                    int idxEB = int.Parse(args[1]);
                    int amountEB = int.Parse(args[2]);
                    ICombatState? csEB = me.Creature.CombatState;
                    if (csEB == null)
                    {
                        return new CmdResult(false, "ARTORIA not in combat");
                    }
                    List<Creature> enemiesEB = csEB.Enemies.Where(e => e.IsAlive).ToList();
                    if (idxEB < 0 || idxEB >= enemiesEB.Count)
                    {
                        return new CmdResult(false, $"ARTORIA bad enemy index {idxEB}; alive={enemiesEB.Count}");
                    }
                    Creature enemyEB = enemiesEB[idxEB];
                    Task tEB = GainEnemyBlockAsync(enemyEB, amountEB);
                    return new CmdResult(tEB, true, $"ARTORIA_ENEMYBLOCK enemy={enemyEB.Monster?.Id.Entry} amount={amountEB}");
                }

                case "trigger":
                {
                    if (args.Length < 2)
                    {
                        return new CmdResult(false, "usage: artoria trigger <triggerName>");
                    }
                    // 测试用：直接对角色节点调用原版 SetAnimationTrigger（模拟受击/Hit、Cast、自定义技能等外部动画触发），
                    // 用于验证宝具演出期间 ShouldSwallowTrigger 会拦下它们而不覆盖 NP_actor。
                    me.Creature.GetCreatureNode()?.SetAnimationTrigger(args[1]);
                    return new CmdResult(true, $"ARTORIA_TRIGGER trigger={args[1]}");
                }

                case "allyattack":
                {
                    if (args.Length < 5)
                    {
                        return new CmdResult(false, "usage: artoria allyattack <dmg> <enemyIdx> <allyIdx> <hits>");
                    }
                    int dmg = int.Parse(args[1]);
                    int idx = int.Parse(args[2]);
                    int allyIdx = int.Parse(args[3]);
                    int hits = int.Parse(args[4]);
                    ICombatState? csA = me.Creature.CombatState;
                    if (csA == null)
                    {
                        return new CmdResult(false, "ARTORIA not in combat");
                    }
                    List<Creature> enemiesA = csA.Enemies.Where(e => e.IsAlive).ToList();
                    if (idx < 0 || idx >= enemiesA.Count)
                    {
                        return new CmdResult(false, $"ARTORIA bad enemy index {idx}; alive={enemiesA.Count}");
                    }
                    Creature enemyA = enemiesA[idx];
                    if (enemyA.Monster == null)
                    {
                        return new CmdResult(false, "ARTORIA enemy has no monster model");
                    }
                    List<Creature> alliesA = csA.Creatures.Where(x => x.Side == me.Creature.Side && x != me.Creature && x.IsAlive).ToList();
                    if (allyIdx < 0 || allyIdx >= alliesA.Count)
                    {
                        return new CmdResult(false, $"ARTORIA bad ally index {allyIdx}; allies={alliesA.Count}");
                    }
                    // 真实 AttackCommand 只以该盟友为目标（多段 WithHitCount），用于验证王之守护（仅盟友受击）只记录一组请求。
                    // FromMonster 会预设「全体对手」目标而无法再 Targeting 单个盟友，所以这里用反射设置 Attacker 与私有 _sourceType=Monster(2)。
                    AttackCommand cmdA = new AttackCommand((decimal)dmg);
                    typeof(AttackCommand).GetProperty(nameof(AttackCommand.Attacker))?.SetValue(cmdA, enemyA);
                    var sourceField = typeof(AttackCommand).GetField("_sourceType", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    if (sourceField != null)
                    {
                        sourceField.SetValue(cmdA, Enum.ToObject(sourceField.FieldType, 2));
                    }
                    cmdA.WithHitCount(hits).Targeting(alliesA[allyIdx]);
                    Task tA = cmdA.Execute(null);
                    return new CmdResult(tA, true, $"ARTORIA_ALLYATTACK enemy={enemyA.Monster?.Id.Entry} ally={alliesA[allyIdx].Monster?.Id.Entry ?? "ALLY"} dmg={dmg} hits={hits}");
                }

                case "hit":
                {
                    if (args.Length < 4)
                    {
                        return new CmdResult(false, "usage: artoria hit <damage> <enemyIdx> <hits>");
                    }
                    int dmg = int.Parse(args[1]);
                    int idx = int.Parse(args[2]);
                    int hits = int.Parse(args[3]);
                    ICombatState? cs = me.Creature.CombatState;
                    if (cs == null)
                    {
                        return new CmdResult(false, "ARTORIA not in combat");
                    }
                    List<Creature> enemies = cs.Enemies.Where(e => e.IsAlive).ToList();
                    if (idx < 0 || idx >= enemies.Count)
                    {
                        return new CmdResult(false, $"ARTORIA bad enemy index {idx}; alive={enemies.Count}");
                    }
                    Creature enemy = enemies[idx];
                    return new CmdResult(SimulateHits(me, enemy, dmg, hits), true,
                        $"ARTORIA_HIT enemy={enemy.Monster?.Id.Entry} dmg={dmg} hits={hits}");
                }

                case "enemyattack":
                {
                    if (args.Length < 4)
                    {
                        return new CmdResult(false, "usage: artoria enemyattack <dmg> <enemyIdx> <hits>");
                    }
                    int dmg = int.Parse(args[1]);
                    int idx = int.Parse(args[2]);
                    int hits = int.Parse(args[3]);
                    ICombatState? cs = me.Creature.CombatState;
                    if (cs == null)
                    {
                        return new CmdResult(false, "ARTORIA not in combat");
                    }
                    List<Creature> enemies = cs.Enemies.Where(e => e.IsAlive).ToList();
                    if (idx < 0 || idx >= enemies.Count)
                    {
                        return new CmdResult(false, $"ARTORIA bad enemy index {idx}; alive={enemies.Count}");
                    }
                    Creature enemy = enemies[idx];
                    if (enemy.Monster == null)
                    {
                        return new CmdResult(false, $"ARTORIA enemy has no monster model: {enemy.Monster?.Id.Entry}");
                    }
                    // 走真实 AttackCommand：FromMonster 默认对玩家侧全体发动攻击，WithHitCount 产生多段伤害，
                    // 结束时触发一次 Hook.AfterAttack（用于验证“寸步不让”按整个攻击动作判定完全格挡）。
                    Task t = DamageCmd.Attack((decimal)dmg)
                        .FromMonster(enemy.Monster)
                        .WithHitCount(hits)
                        .Execute(null);
                    return new CmdResult(t, true, $"ARTORIA_ENEMYATTACK enemy={enemy.Monster?.Id.Entry} dmg={dmg} hits={hits}");
                }

                case "enemyattackall":
                {
                    if (args.Length < 4)
                    {
                        return new CmdResult(false, "usage: artoria enemyattackall <dmg> <enemyIdx> <hits>");
                    }
                    int dmgAll = int.Parse(args[1]);
                    int idxAll = int.Parse(args[2]);
                    int hitsAll = int.Parse(args[3]);
                    ICombatState? csAll = me.Creature.CombatState;
                    if (csAll == null)
                    {
                        return new CmdResult(false, "ARTORIA not in combat");
                    }
                    List<Creature> enemiesAll = csAll.Enemies.Where(e => e.IsAlive).ToList();
                    if (idxAll < 0 || idxAll >= enemiesAll.Count)
                    {
                        return new CmdResult(false, $"ARTORIA bad enemy index {idxAll}; alive={enemiesAll.Count}");
                    }
                    Creature enemyAll = enemiesAll[idxAll];
                    // 真实 AttackCommand：目标 = 攻击者的全部对手（GetOpponentsOf → 玩家侧全体，含通过 artoria ally 加入的盟友）。
                    // FromMonster 的 _sourceType=Monster 只选 PlayerCreatures（不含盟友），所以这里用反射设置 Attacker、_sourceType=None(0)。
                    AttackCommand cmdAll = new AttackCommand((decimal)dmgAll);
                    typeof(AttackCommand).GetProperty(nameof(AttackCommand.Attacker))?.SetValue(cmdAll, enemyAll);
                    var sourceFieldAll = typeof(AttackCommand).GetField("_sourceType", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    if (sourceFieldAll != null)
                    {
                        sourceFieldAll.SetValue(cmdAll, Enum.ToObject(sourceFieldAll.FieldType, 0));
                    }
                    cmdAll.WithHitCount(hitsAll).TargetingAllOpponents(csAll);
                    Task tAll = cmdAll.Execute(null);
                    return new CmdResult(tAll, true, $"ARTORIA_ENEMYATTACKALL enemy={enemyAll.Monster?.Id.Entry} dmg={dmgAll} hits={hitsAll}");
                }

                case "kill":
                {
                    if (args.Length < 2)
                    {
                        return new CmdResult(false, "usage: artoria kill <enemyIdx>");
                    }
                    int idx = int.Parse(args[1]);
                    ICombatState? cs = me.Creature.CombatState;
                    if (cs == null)
                    {
                        return new CmdResult(false, "ARTORIA not in combat");
                    }
                    List<Creature> enemies = cs.Enemies.Where(e => e.IsAlive).ToList();
                    if (idx < 0 || idx >= enemies.Count)
                    {
                        return new CmdResult(false, $"ARTORIA bad enemy index {idx}; alive={enemies.Count}");
                    }
                    Creature enemy = enemies[idx];
                    Task t = CreatureCmd.Kill(enemy);
                    return new CmdResult(t, true, $"ARTORIA_KILL enemy={enemy.Monster?.Id.Entry} hp={enemy.CurrentHp}");
                }

                case "model":
                {
                    // 测试专用：ScenarioRunner 固定以铁甲战士开局，这里把本地玩家角色模型换成阿尔托莉雅，
                    // 使战斗开始时走 ArtoriaCharacter.CreateVisuals / GenerateAnimator（Saber 动画），
                    // 用于验证角色视觉/动作表现。正常游玩永远不会执行到这里，也不改变任何卡牌/战斗规则。
                    try
                    {
                        var field = typeof(Player).GetField("<Character>k__BackingField", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        if (field == null)
                        {
                            return new CmdResult(false, "ARTORIA_MODEL backing field not found");
                        }
                        CharacterModel artoria = ModelDb.Character<Artoria.Character.ArtoriaCharacter>();
                        field.SetValue(me, artoria);
                        return new CmdResult(true, $"ARTORIA_MODEL char={me.Character.Id.Entry} isArtoria={me.Character is Artoria.Character.ArtoriaCharacter}");
                    }
                    catch (Exception ex)
                    {
                        return new CmdResult(false, "ARTORIA_MODEL failed: " + ex.Message);
                    }
                }

                case "canplay":
                {
                    if (args.Length < 2)
                    {
                        return new CmdResult(false, "usage: artoria canplay <handIdx>");
                    }
                    int idx = int.Parse(args[1]);
                    List<CardModel> hand = PileType.Hand.GetPile(me).Cards.ToList();
                    if (idx < 0 || idx >= hand.Count)
                    {
                        return new CmdResult(false, $"ARTORIA bad hand index {idx}; hand={hand.Count}");
                    }
                    CardModel card = hand[idx];
                    return new CmdResult(true,
                        $"ARTORIA_CANPLAY idx={idx} entry={card.Id.Entry} lvl={card.CurrentUpgradeLevel} canplay={card.CanPlay()}");
                }

                case "desc":
                {
                    if (args.Length < 2)
                    {
                        return new CmdResult(false, "usage: artoria desc <handIdx>");
                    }
                    int idx = int.Parse(args[1]);
                    List<CardModel> hand = PileType.Hand.GetPile(me).Cards.ToList();
                    if (idx < 0 || idx >= hand.Count)
                    {
                        return new CmdResult(false, $"ARTORIA bad hand index {idx}; hand={hand.Count}");
                    }
                    CardModel card = hand[idx];
                    string cur = OneLine(card.GetDescriptionForPile(PileType.Hand));
                    string preview;
                    if (!card.IsUpgradable)
                    {
                        preview = "preview=none (already at max upgrade level)";
                    }
                    else try
                    {
                        // 与游戏升级预览一致：先克隆并升到下一档，再取描述（NUpgradePreview.Reload 的做法）。
                        CardModel clone = card.CardScope.CloneCard(card);
                        clone.UpgradeInternal();
                        preview = $"previewLvl={clone.CurrentUpgradeLevel} preview=[{OneLine(clone.GetDescriptionForPile(PileType.Hand))}]";
                    }
                    catch (Exception ex)
                    {
                        preview = "previewErr=" + ex.GetType().Name + ":" + ex.Message;
                    }
                    return new CmdResult(true,
                        $"ARTORIA_DESC idx={idx} entry={card.Id.Entry} lvl={card.CurrentUpgradeLevel} rarity={card.Rarity} kw={{{string.Join(",", card.Keywords)}}} title={card.Title} cur=[{cur}] {preview}");
                }

                case "texts":
                {
                    // 测试用：输出角色、全部自定义遗物、全部自定义 Power 的格式化后本地化文本（title/description），
                    // 便于在 ScenarioRunner 日志里逐条核对玩家最终看到的文字（含 Amount / FullBlockBonus 变量）。
                    StringBuilder sb = new StringBuilder("ARTORIA_TEXTS ");
                    string Safe(Func<string> f)
                    {
                        try { return f(); }
                        catch (Exception ex) { return "ERR:" + ex.GetType().Name + ":" + ex.Message; }
                    }

                    Artoria.Character.ArtoriaCharacter ch = ModelDb.Character<Artoria.Character.ArtoriaCharacter>();
                    sb.Append(Safe(() => $"CHARACTER[{ch.Id.Entry}] desc=[{OneLine(new LocString("characters", ch.Id.Entry + ".description").GetFormattedText())}] modTitle=[{OneLine(ch.CardsModifierTitle.GetFormattedText())}] modDesc=[{OneLine(ch.CardsModifierDescription.GetFormattedText())}]")).Append(" || ");

                    foreach (RelicModel r in new RelicModel[]
                    {
                        ModelDb.Relic<ExcaliburRelic>(),
                        ModelDb.Relic<AvalonRelic>(),
                        ModelDb.Relic<FarAvalonRelic>()
                    })
                    {
                        sb.Append(Safe(() => $"RELIC[{r.Id.Entry}] title=[{r.Title.GetFormattedText()}] desc=[{OneLine(r.DynamicDescription.GetFormattedText())}]")).Append(" || ");
                    }

                    foreach (PowerModel p in new PowerModel[]
                    {
                        ModelDb.Power<CounterPower>(),
                        ModelDb.Power<CounterStancePower>(),
                        ModelDb.Power<GlowPower>(),
                        ModelDb.Power<InsightGuardPower>(),
                        ModelDb.Power<InvisibleAirPower>(),
                        ModelDb.Power<KingsGuardPower>(),
                        ModelDb.Power<ManaBurstAuraPower>(),
                        ModelDb.Power<ManaBurstStrengthPower>(),
                        ModelDb.Power<UnmovingPower>(),
                        ModelDb.Power<EternalCamelotPower>(),
                        ModelDb.Power<StarBlessingPower>(),
                        ModelDb.Power<GaleStancePower>(),
                        ModelDb.Power<RoyalCadencePower>(),
                        ModelDb.Power<GlowEchoPower>()
                    })
                    {
                        sb.Append(Safe(() =>
                        {
                            var tip = p.DumbHoverTip;
                            return $"POWER_CANON[{p.Id.Entry}] title=[{tip.Title}] desc=[{OneLine(tip.Description)}]";
                        })).Append(" || ");
                    }

                    foreach (PowerModel p in me.Creature.Powers.Where(x => x is ArtoriaPower))
                    {
                        sb.Append(Safe(() =>
                        {
                            var tip = p.DumbHoverTip;
                            return $"POWER_LIVE[{p.Id.Entry}:{p.Amount}] title=[{tip.Title}] desc=[{OneLine(tip.Description)}]";
                        })).Append(" || ");
                    }
                    return new CmdResult(true, sb.ToString());
                }

                case "revive":
                case "avalon":
                {
                    AvalonRelic? avalon = me.Relics.OfType<AvalonRelic>().FirstOrDefault();
                    if (avalon == null)
                    {
                        return new CmdResult(true, "ARTORIA_AVALON present=False energy=-");
                    }
                    if (sub == "avalon" && args.Length >= 3 && string.Equals(args[1], "set", StringComparison.OrdinalIgnoreCase))
                    {
                        int value;
                        if (!int.TryParse(args[2], out value))
                        {
                            return new CmdResult(false, "usage: artoria avalon set <n>");
                        }
                        avalon.DebugSetEnergy(value);
                        return new CmdResult(true, "ARTORIA_AVALON_SET " + AvalonLine(avalon));
                    }
                    if (sub == "avalon" && args.Length >= 2 && string.Equals(args[1], "save", StringComparison.OrdinalIgnoreCase))
                    {
                        // 存档往返模拟：ToSerializable → FromSerializable（与真实存档写入/读回走同一套 SavedSpireField 导入导出）。
                        var saved = avalon.ToSerializable();
                        RelicModel reloadedModel = RelicModel.FromSerializable(saved);
                        AvalonRelic? reloaded = reloadedModel as AvalonRelic;
                        int before = AvalonRelic.Energy.Get(avalon);
                        int after = reloaded != null ? AvalonRelic.Energy.Get(reloaded) : -1;
                        string reloadedDesc = "-";
                        try { reloadedDesc = reloaded != null ? OneLine(reloaded.DynamicDescription.GetFormattedText()) : "-"; } catch { }
                        return new CmdResult(true, $"ARTORIA_AVALON_SAVE before={before} after={after} equal={reloaded != null && before == after} reloaded_desc=[{reloadedDesc}]");
                    }
                    if (sub == "avalon" && args.Length >= 2 && string.Equals(args[1], "legacy", StringComparison.OrdinalIgnoreCase))
                    {
                        // 模拟「旧存档里已有阿瓦隆但没有新增的 Energy 字段」：删掉该字段后按正常读档路径重建遗物，
                        // 新字段必须安全回落到默认初始能量 3，而不是 0 或负数。
                        var legacySaved = avalon.ToSerializable();
                        int removedFields = legacySaved.Props?.ints?.RemoveAll(p => p.name == "AvalonRelic_AvalonEnergy") ?? 0;
                        RelicModel legacyModel = RelicModel.FromSerializable(legacySaved);
                        AvalonRelic? legacyRelic = legacyModel as AvalonRelic;
                        int legacyEnergy = legacyRelic != null ? AvalonRelic.Energy.Get(legacyRelic) : -1;
                        return new CmdResult(true, $"ARTORIA_AVALON_LEGACY removedFields={removedFields} energy={legacyEnergy}/{AvalonRelic.MaxEnergy} display={legacyRelic?.DisplayCounterText ?? "-"}");
                    }
                    return new CmdResult(true, "ARTORIA_AVALON " + AvalonLine(avalon));
                }

                case "rarity":
                {
                    // 测试用：核对卡池实际 Rarity、卡面稀有度显示材质（BannerMaterialPath）、奖励抽样与 Token 生成。
                    StringBuilder rb = new StringBuilder("ARTORIA_RARITY ");
                    ArtoriaCardPool pool = ModelDb.CardPool<ArtoriaCardPool>();
                    System.Reflection.PropertyInfo? bannerProp = typeof(CardModel).GetProperty("BannerMaterialPath", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    foreach (CardModel card in pool.AllCards.OrderBy(x => x.Id.Entry))
                    {
                        string banner = "-";
                        try { banner = bannerProp?.GetValue(card) as string ?? "-"; } catch { }
                        rb.Append($"{card.Id.Entry}=({card.Rarity}/{card.Type}/cost={card.EnergyCost.GetResolved()}/banner={banner}/kw=[{string.Join(",", card.Keywords)}]) ");
                    }
                    try
                    {
                        CardCreationOptions rewardOpts = new CardCreationOptions(new CardPoolModel[] { pool }, CardCreationSource.Encounter, CardRarityOddsType.RegularEncounter)
                            .WithRngOverride(new Rng(20270101UL))
                            .WithFlags(CardCreationFlags.NoUpgradeRoll | CardCreationFlags.NoModifyHooks);
                        Dictionary<CardRarity, int> rarityCounts = new Dictionary<CardRarity, int>();
                        int total = 0, token = 0, basic = 0;
                        for (int round = 0; round < 100; round++)
                        {
                            foreach (CardCreationResult result in CardFactory.CreateForReward(me, 3, rewardOpts))
                            {
                                CardRarity r = result.Card.Rarity;
                                rarityCounts[r] = (rarityCounts.TryGetValue(r, out int n) ? n : 0) + 1;
                                total++;
                                if (r == CardRarity.Token) token++;
                                if (r == CardRarity.Basic) basic++;
                            }
                        }
                        rb.Append(" || REWARD_SAMPLE total=" + total + " basic=" + basic + " token=" + token
                            + " byRarity=[" + string.Join(",", rarityCounts.OrderBy(kv => kv.Key.ToString()).Select(kv => kv.Key + ":" + kv.Value)) + "]");
                    }
                    catch (Exception ex)
                    {
                        rb.Append(" || REWARD_SAMPLE_ERROR " + ex.GetType().Name + ":" + ex.Message);
                    }
                    try
                    {
                        ICombatState? csR = me.Creature.CombatState;
                        CardModel? genAir = csR?.CreateCard<Artoria.Cards.StrikeAirCard>(me);
                        CardModel? genEx = csR?.CreateCard<Artoria.Cards.ExcaliburCard>(me);
                        rb.Append(" || CREATECARD strike_air=" + (genAir == null ? "null" : genAir.Id.Entry + "/" + genAir.Rarity)
                            + " excalibur=" + (genEx == null ? "null" : genEx.Id.Entry + "/" + genEx.Rarity));
                    }
                    catch (Exception ex)
                    {
                        rb.Append(" || CREATECARD_ERROR " + ex.GetType().Name + ":" + ex.Message);
                    }
                    return new CmdResult(true, rb.ToString());
                }

                case "pools":
                {
                    // 测试/诊断用（只读）：核对 Artoria 卡池 AllCards / GetUnlockedCards 是否包含乘胜追击等卡，
                    // 以及它与商店按类型/稀有度生成（CardFactory.CreateForMerchant）是否满足。
                    StringBuilder pb = new StringBuilder("ARTORIA_POOLS ");
                    ArtoriaCardPool pool = ModelDb.CardPool<ArtoriaCardPool>();
                    try
                    {
                        List<CardModel> all = pool.AllCards.ToList();
                        pb.Append($"all={all.Count} ids=[{string.Join(",", all.Select(c => c == null ? "NULL" : c.Id.Entry))}] ");
                    }
                    catch (Exception ex)
                    {
                        pb.Append("allErr=" + ex.GetType().Name + ":" + ex.Message + " ");
                    }
                    try
                    {
                        List<CardModel> un = pool.GetUnlockedCards(me.UnlockState, me.RunState.CardMultiplayerConstraint).ToList();
                        pb.Append($"unlocked={un.Count} ids=[{string.Join(",", un.Select(c => c == null ? "NULL" : c.Id.Entry + ":" + c.Rarity + ":" + c.Type))}] ");
                    }
                    catch (Exception ex)
                    {
                        pb.Append("unlockedErr=" + ex.GetType().Name + ":" + ex.Message + " ");
                    }
                    try
                    {
                        Artoria.Cards.OpportunityPursuitCard? opp = ModelDb.Card<Artoria.Cards.OpportunityPursuitCard>();
                        pb.Append("opp=" + (opp == null ? "null" : opp.Id.Entry + ":" + opp.Rarity + ":" + opp.Type) + " ");
                    }
                    catch (Exception ex)
                    {
                        pb.Append("oppErr=" + ex.GetType().Name + ":" + ex.Message + " ");
                    }
                    try
                    {
                        pb.Append("oppInPool=" + pool.AllCardIds.Contains(ModelDb.GetId(typeof(Artoria.Cards.OpportunityPursuitCard))) + " ");
                    }
                    catch (Exception ex)
                    {
                        pb.Append("oppInPoolErr=" + ex.GetType().Name + ":" + ex.Message + " ");
                    }
                    return new CmdResult(true, pb.ToString());
                }

                case "trial":
                {
                    return TrialCommand(me, args);
                }

                case "startdeck":
                {
                    // 测试/诊断用（只读）：直接读取阿尔托莉雅角色的初始牌组与初始遗物显示文本，
                    // 不依赖 ScenarioRunner 固定铁甲战士开局；不修改任何状态。
                    Artoria.Character.ArtoriaCharacter ch = ModelDb.Character<Artoria.Character.ArtoriaCharacter>();
                    List<CardModel> sd = ch.StartingDeck.ToList();
                    string sdCounts = string.Join(",", sd.GroupBy(c => c.Id.Entry).Select(g => g.Key + ":" + g.Count()));
                    StringBuilder sdb = new StringBuilder("ARTORIA_STARTDECK total=" + sd.Count + " deck=[" + sdCounts + "] ");
                    foreach (CardModel c in sd)
                    {
                        sdb.Append($"card={c.Id.Entry}|lvl={c.CurrentUpgradeLevel}|maxUpgrade={c.MaxUpgradeLevel}|upgradable={c.IsUpgradable}|rarity={c.Rarity} ");
                    }
                    foreach (RelicModel relic in ch.StartingRelics)
                    {
                        sdb.Append($"relic={relic.Id.Entry}|title=[{OneLine(relic.Title.GetFormattedText())}]|desc=[{OneLine(relic.DynamicDescription.GetFormattedText())}] ");
                    }
                    return new CmdResult(true, sdb.ToString());
                }

                case "deckadd":
                {
                    // 测试用：把一张指定 ID 的卡加入当前玩家的永久牌组（Run 牌组，PileType.Deck）。
                    // 仅供自动化测试构造"牌组中已有 Excalibur/强化版"的场景；不写真实存档。
                    if (args.Length < 2)
                    {
                        return new CmdResult(false, "usage: artoria deckadd <cardId>");
                    }
                    string wantAdd = args[1].ToUpperInvariant();
                    if (!wantAdd.Contains("-"))
                    {
                        wantAdd = "ARTORIA-" + wantAdd;
                    }
                    CardModel? canonicalAdd = ModelDb.AllCards.FirstOrDefault(c => c.Id.Entry == wantAdd);
                    if (canonicalAdd == null)
                    {
                        return new CmdResult(false, "ARTORIA_DECKADD not found " + wantAdd);
                    }
                    CardModel added = me.RunState.CreateCard(canonicalAdd, me);
                    Task addTask = CardPileCmd.Add(added, PileType.Deck);
                    return new CmdResult(addTask, true, $"ARTORIA_DECKADD id={wantAdd} before={me.Deck.Cards.Count - 1} after={me.Deck.Cards.Count} lvl={added.CurrentUpgradeLevel}");
                }

                case "smith":
                {
                    // 测试用：直接走原版营火锻造入口 SmithRestSiteOption.OnSelect（Deck 可升级牌筛选 →
                    // CardSelectCmd.FromDeckForUpgrade → CardCmd.Upgrade）。用测试选择器按 cardId 选中候选，
                    // 与真实营火升级使用同一代码路径；不修改真实存档。
                    if (args.Length < 2)
                    {
                        return new CmdResult(false, "usage: artoria smith <cardId>");
                    }
                    string wantSmith = args[1].ToUpperInvariant();
                    if (!wantSmith.Contains("-"))
                    {
                        wantSmith = "ARTORIA-" + wantSmith;
                    }
                    if (!ArtoriaTestCardSelector.IsInstalled)
                    {
                        ArtoriaTestCardSelector.Install(me);
                    }
                    List<CardModel> candidates = PileType.Deck.GetPile(me).Cards.Where(c => c.IsUpgradable).ToList();
                    int smithIdx = candidates.FindIndex(c => c.Id.Entry == wantSmith);
                    string candText = string.Join(";", candidates.Select(c => c.Id.Entry + ":lvl=" + c.CurrentUpgradeLevel + ":cost=" + c.EnergyCost.GetResolved()));
                    if (smithIdx < 0)
                    {
                        // 候选里没有该牌（例如已升到 ++、IsUpgradable=false）属于预期的测试结果之一：
                        // 仍以成功返回输出候选清单与 candidate-not-found，由验证脚本按输出断言，不让场景中断。
                        return new CmdResult(true, $"ARTORIA_SMITH candidate-not-found id={wantSmith} candidates=[{candText}]");
                    }
                    ArtoriaTestCardSelector.ResetLog();
                    ArtoriaTestCardSelector.SelectIndex = smithIdx;
                    SmithRestSiteOption option = new SmithRestSiteOption(me);
                    bool enabled = option.IsEnabled;
                    int upgradableCount = me.Deck.UpgradableCardCount;
                    Task<bool> smithTask = option.OnSelect();
                    return new CmdResult(smithTask, true, $"ARTORIA_SMITH id={wantSmith} idx={smithIdx} enabled={enabled} upgradableCount={upgradableCount} candidates=[{candText}]");
                }

                case "restenter":
                {
                    // 测试用：模拟进入一次真实篝火访问（把当前房间栈顶换成新的 RestSiteRoom 实例，并通知遗物 AfterRoomEntered）。
                    // 只调用阿瓦隆的 AfterRoomEntered，不切换战斗场景、不影响其它模型。
                    RunState? runStateEnter = me.RunState as RunState;
                    if (runStateEnter == null)
                    {
                        return new CmdResult(false, "ARTORIA_RESTENTER no RunState");
                    }
                    if (runStateEnter.CurrentRoom is RestSiteRoom)
                    {
                        return new CmdResult(false, "ARTORIA_RESTENTER already-in-restsite");
                    }
                    RestSiteRoom restRoom = new RestSiteRoom();
                    runStateEnter.PushRoom(restRoom);
                    foreach (AvalonRelic a in me.Relics.OfType<AvalonRelic>())
                    {
                        _ = a.AfterRoomEntered(restRoom);
                    }
                    return new CmdResult(true, $"ARTORIA_RESTENTER room={System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(restRoom)} " + AvalonSummary(me));
                }

                case "restleave":
                {
                    // 测试用：模拟离开当前篝火进入下一个房间（弹回原房间并把该房间作为 AfterRoomEntered 通知阿瓦隆）。
                    RunState? runStateLeave = me.RunState as RunState;
                    if (runStateLeave == null)
                    {
                        return new CmdResult(false, "ARTORIA_RESTLEAVE no RunState");
                    }
                    RestSiteRoom? leftRoom = runStateLeave.CurrentRoom as RestSiteRoom;
                    if (leftRoom == null)
                    {
                        return new CmdResult(false, "ARTORIA_RESTLEAVE not-in-restsite");
                    }
                    runStateLeave.PopCurrentRoom();
                    AbstractRoom? nextRoom = runStateLeave.CurrentRoom;
                    if (nextRoom != null)
                    {
                        foreach (AvalonRelic a in me.Relics.OfType<AvalonRelic>())
                        {
                            _ = a.AfterRoomEntered(nextRoom);
                        }
                    }
                    return new CmdResult(true, $"ARTORIA_RESTLEAVE left={System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(leftRoom)} " + AvalonSummary(me));
                }

                case "sideend":
                {
                    // 测试用：直接调用原版 Hook.AfterSideTurnEnd（不切换当前回合 / 不清理格挡 / 不改变牌堆），
                    // 用于精确验证「敌方回合结束」与「玩家回合结束」时 Power 的 AfterSideTurnEnd 行为。
                    if (args.Length < 2)
                    {
                        return new CmdResult(false, "usage: artoria sideend <enemy|player>");
                    }
                    ICombatState? combatStateSide = me.Creature.CombatState;
                    if (combatStateSide == null)
                    {
                        return new CmdResult(false, "ARTORIA not in combat");
                    }
                    string which = args[1].ToLowerInvariant();
                    CombatSide side;
                    if (which == "enemy")
                    {
                        side = CombatSide.Enemy;
                    }
                    else if (which == "player")
                    {
                        side = CombatSide.Player;
                    }
                    else
                    {
                        return new CmdResult(false, "usage: artoria sideend <enemy|player>");
                    }
                    IEnumerable<Creature> sideParticipants = side == CombatSide.Enemy
                        ? combatStateSide.Enemies.ToList()
                        : combatStateSide.Creatures.Where(x => x.Side == CombatSide.Player).ToList();
                    Task taskSideEnd = Hook.AfterSideTurnEnd(combatStateSide, side, sideParticipants);
                    return new CmdResult(taskSideEnd, true, $"ARTORIA_SIDEEND side={side} " + AvalonSummary(me));
                }

                case "sidestart":
                {
                    // 测试用：直接调用原版 Hook.AfterSideTurnStart（不切换回合 / 不改变牌堆），
                    // 让所有 Power 进入「新敌方回合开始」状态（例如永恒的卡美洛重新准备本回合检查、反击计数清零）。
                    if (args.Length < 2)
                    {
                        return new CmdResult(false, "usage: artoria sidestart <enemy|player>");
                    }
                    ICombatState? combatStateStart = me.Creature.CombatState;
                    if (combatStateStart == null)
                    {
                        return new CmdResult(false, "ARTORIA not in combat");
                    }
                    string whichStart = args[1].ToLowerInvariant();
                    CombatSide sideStart;
                    if (whichStart == "enemy")
                    {
                        sideStart = CombatSide.Enemy;
                    }
                    else if (whichStart == "player")
                    {
                        sideStart = CombatSide.Player;
                    }
                    else
                    {
                        return new CmdResult(false, "usage: artoria sidestart <enemy|player>");
                    }
                    IReadOnlyList<Creature> startParticipants = sideStart == CombatSide.Enemy
                        ? combatStateStart.Enemies.ToList()
                        : combatStateStart.Creatures.Where(x => x.Side == CombatSide.Player).ToList();
                    Task taskSideStart = Hook.AfterSideTurnStart(combatStateStart, sideStart, startParticipants);
                    return new CmdResult(taskSideStart, true, $"ARTORIA_SIDESTART side={sideStart} " + AvalonSummary(me));
                }

                case "selfhit":
                {
                    // 测试用：阿尔托莉雅自己对自己造成非敌方来源伤害（ValueProp.Unpowered，dealer=自己），
                    // 用于验证阿瓦隆护盾/复活不会被自身伤害误触发。
                    if (args.Length < 2)
                    {
                        return new CmdResult(false, "usage: artoria selfhit <dmg>");
                    }
                    int selfDamage = int.Parse(args[1]);
                    Task taskSelfHit = SelfHitAsync(me, selfDamage);
                    return new CmdResult(taskSelfHit, true, $"ARTORIA_SELFHIT dmg={selfDamage}");
                }

                case "restsmith":
                {
                    Task t = Hook.AfterRestSiteSmith(me.RunState, me);
                    return new CmdResult(t, true, "ARTORIA_RESTSMITH hook invoked");
                }

                case "restheal":
                {
                    Task t = Hook.AfterRestSiteHeal(me.RunState, me, false);
                    return new CmdResult(t, true, "ARTORIA_RESTHEAL hook invoked");
                }

                case "ally":
                {
                    // 测试用：把一个原版怪物加到玩家一侧，当作“盟友”来验证王之守护（单人游戏原本没有同侧其他友方生物）。
                    ICombatState? csAlly = me.Creature.CombatState;
                    if (csAlly == null)
                    {
                        return new CmdResult(false, "ARTORIA not in combat");
                    }
                    Task t = CreatureCmd.Add(ModelDb.Monster<MegaCrit.Sts2.Core.Models.Monsters.CalcifiedCultist>().ToMutable(), csAlly, CombatSide.Player, null);
                    return new CmdResult(t, true, "ARTORIA_ALLY_ADD CALCIFIED_CULTIST -> player side");
                }

                case "allyhit":
                {
                    if (args.Length < 3)
                    {
                        return new CmdResult(false, "usage: artoria allyhit <dmg> <allyIdx>");
                    }
                    int dmg = int.Parse(args[1]);
                    int ai = int.Parse(args[2]);
                    ICombatState? csAllyHit = me.Creature.CombatState;
                    if (csAllyHit == null)
                    {
                        return new CmdResult(false, "ARTORIA not in combat");
                    }
                    List<Creature> allies = csAllyHit.Creatures.Where(x => x.Side == me.Creature.Side && x != me.Creature && x.IsAlive).ToList();
                    if (ai < 0 || ai >= allies.Count)
                    {
                        return new CmdResult(false, $"ARTORIA bad ally index {ai}; allies={allies.Count}");
                    }
                    Creature dealer = csAllyHit.Enemies.FirstOrDefault(e => e.IsAlive);
                    if (dealer == null)
                    {
                        return new CmdResult(false, "ARTORIA no alive enemy");
                    }
                    Task t = CreatureCmd.Damage(new BlockingPlayerChoiceContext(), allies[ai], (decimal)dmg, ValueProp.Move, dealer, null, null);
                    return new CmdResult(t, true, $"ARTORIA_ALLYHIT ally={allies[ai].Monster?.Id.Entry} dmg={dmg} dealer={dealer.Monster?.Id.Entry}");
                }

                case "uidump":
                {
                    // 测试用：确认 Saber 选人/头像图片已随模组加载，并把原版铁甲战士占位图导出到测试目录供对比。
                    string dir = @"D:\AI\work\ArtoriaTests\ui_dump";
                    string info = Artoria.Visuals.ArtoriaUiArt.DumpForTest(dir);
                    return new CmdResult(true, info);
                }

                case "spinetest":
                {
                    // 测试用：用游戏内置 spine-godot 运行时尝试加载 Atlas Unity 模型导出的 Spine 4.3 工程。
                    if (args.Length < 3)
                    {
                        return new CmdResult(false, "usage: artoria spinetest <atlas> <json>");
                    }
                    return new CmdResult(true, SpineAtlasProbe.Run(args[1], args[2]));
                }

                case "atas":
                {
                    // 测试用（开发预览）：直接在当前 Saber 节点上播放指定 Atlas 动画，按时间抓取整屏帧。
                    // usage: artoria atas <clip> <startMs> <intervalMs> <count> [scale] [x] [y] [label]
                    if (args.Length < 5)
                    {
                        return new CmdResult(false, "usage: artoria atas <clip> <startMs> <intervalMs> <count> [scale] [x] [y]");
                    }
                    string clip = args[1];
                    int startMs = int.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture);
                    int intervalMs = int.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture);
                    int count = int.Parse(args[4], System.Globalization.CultureInfo.InvariantCulture);
                    float scale = args.Length > 5 ? float.Parse(args[5], System.Globalization.CultureInfo.InvariantCulture) : SaberSpine.SpriteScale;
                    float px = args.Length > 6 ? float.Parse(args[6], System.Globalization.CultureInfo.InvariantCulture) : 0f;
                    float py = args.Length > 7 ? float.Parse(args[7], System.Globalization.CultureInfo.InvariantCulture) : 0f;
                    string label = args.Length > 8 ? args[8] : clip;
                    Task tPrev = PreviewAtlasAsync(me, clip, startMs, intervalMs, count, scale, px, py, label);
                    return new CmdResult(tPrev, true, $"ARTORIA_ATLAS clip={clip} shots={count}");
                }

                case "atlaslib":
                {
                    // 测试用：输出当前动画库信息（Atlas 29 段 or 旧库回退）。
                    return new CmdResult(true, $"ARTORIA_ATLASLIB usingAtlas={SaberSpine.UsingAtlas} files={SaberSpine.AtlasFilesPresent}");
                }

                case "voice":
                {
                    // 测试用：artoria voice           → 打印语音配置/各类别可用文件数
                    //         artoria voice <category> → 直接播放该类别的随机一条语音（attack/counter/hit/skill/noble/death/battle_start/victory）
                    if (args.Length >= 2 && !string.Equals(args[1], "info", StringComparison.OrdinalIgnoreCase))
                    {
                        string cat = args[1].ToLowerInvariant();
                        ArtoriaVoice.Play(cat);
                        return new CmdResult(true, "ARTORIA_VOICE play " + cat + " | " + ArtoriaVoice.Describe());
                    }
                    return new CmdResult(true, "ARTORIA_VOICE " + ArtoriaVoice.Describe());
                }

                case "dismiss":
                {
                    // 测试辅助（DebugOnly）：隔离测试实例在 Steam 客户端未运行时会弹 Steam 错误框（NErrorPopup / NGenericPopup），
                    // 那是测试环境提示，会遮住截图。仅当当前 modal 是错误/通用提示框时才关闭；正常游戏不会走到这里。
                    NModalContainer? mc = NModalContainer.Instance;
                    if (mc == null || mc.OpenModal == null)
                    {
                        return new CmdResult(true, "ARTORIA_DISMISS no-modal");
                    }
                    string tn = mc.OpenModal.GetType().Name;
                    if (tn == "NErrorPopup" || tn == "NGenericPopup")
                    {
                        mc.Clear();
                        return new CmdResult(true, "ARTORIA_DISMISS cleared=" + tn);
                    }
                    return new CmdResult(true, "ARTORIA_DISMISS skipped=" + tn);
                }

                case "restsite":
                {
                    List<MegaCrit.Sts2.Core.Entities.RestSite.RestSiteOption> opts = MegaCrit.Sts2.Core.Entities.RestSite.RestSiteOption.Generate(me);
                    return new CmdResult(true, "ARTORIA_RESTSITE " + string.Join(" | ", opts.Select(o => o.GetType().Name + ":" + o.OptionId)));
                }

                case "uiscene":
                {
                    // 只读 UI 树检查：SceneTree.Root 真实节点（CanvasLayer / 可见全屏 CanvasItem / MouseFilter=Stop / 焦点）、
                    // Modal / Overlay、商店房间按钮与面板状态、NobleTheater 舞台是否残留（不清理任何节点）。
                    return new CmdResult(true, ArtoriaUiProbe.DescribeFull());
                }

                case "shopenter":
                {
                    // 测试用（窗口实测）：真实进入一个 MerchantRoom，验证商店界面是否创建成功、按钮是否绑定/可用、是否被全屏节点遮挡。
                    async Task EnterShopAsync()
                    {
                        try
                        {
                            try
                            {
                                MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen.Instance?.Close(animateOut: false);
                            }
                            catch
                            {
                            }
                            // 原版调试入口 EnterRoomDebug：先 ExitCurrentRooms，再按真实进入房间的流程创建 MerchantRoom（内部 ClearScreens → EnterRoom）；
                            // 与真实从地图进入商店走同一条 RoomManager.EnterRoom → MerchantRoom.EnterInternal → NStandardMerchantRoom 路径。
                            await RunManager.Instance.EnterRoomDebug(RoomType.Shop, showTransition: false);
                            GrailTrialManager.Trace("ENTER-SHOP done room=" + me.RunState.CurrentRoom?.GetType().Name + " shopUi=" + (MegaCrit.Sts2.Core.Nodes.Rooms.NMerchantRoom.Instance != null ? "1" : "0"));
                        }
                        catch (Exception ex)
                        {
                            GrailTrialManager.Trace("ENTER-SHOP-ERROR " + ex.GetType().Name + ": " + ex.Message);
                        }
                    }
                    TaskHelper.RunSafely(EnterShopAsync());
                    return new CmdResult(true, "ARTORIA_SHOPENTER requested");
                }

                default:
                    return new CmdResult(false, "ARTORIA unknown subcommand " + sub);
            }
        }
        catch (Exception ex)
        {
            return new CmdResult(false, "ARTORIA_CMD_ERROR " + ex);
        }
    }

    /// <summary>模拟敌人对玩家发动多段 powered 攻击：每段一次 CreatureCmd.Damage（与 AttackCommand 逐段结算一致）。</summary>
    private static async Task SimulateHits(Player me, Creature enemy, int damage, int hits)
    {
        for (int i = 0; i < hits; i++)
        {
            if (me.Creature.IsDead || !enemy.IsAlive || me.Creature.CombatState == null)
            {
                break;
            }
            await CreatureCmd.Damage(new BlockingPlayerChoiceContext(), me.Creature, (decimal)damage, ValueProp.Move, enemy, null, null);
        }
    }

    private static string StateLine(Player me)
    {
        StringBuilder sb = new StringBuilder("ARTORIA_STATE ");
        Creature c = me.Creature;
        sb.Append($"char={me.Character.Id.Entry} hp={c.CurrentHp}/{c.MaxHp} block={c.Block} energy={(me.PlayerCombatState?.Energy ?? -1)} ");
        sb.Append("powers=[" + DumpPowers(c) + "] ");
        sb.Append(CounterPhase.Describe(c) + " ");
        sb.Append("anim={" + ArtoriaAnim.Describe(c) + "} ");
        sb.Append("relics=[" + string.Join(",", me.Relics.Select(r => r.Id.Entry)) + "] ");
        foreach (AvalonRelic a in me.Relics.OfType<AvalonRelic>())
        {
            sb.Append($"avalon_energy={a.CurrentEnergy}/{AvalonRelic.MaxEnergy} avalon_display={a.DisplayCounterText} avalon_shieldUsed={a.ShieldUsedThisCombat} avalon_revived={a.RevivedThisCombat} ");
        }

        ICombatState? cs = c.CombatState;
        if (cs != null)
        {
            sb.Append("enemies=[");
            int ei = 0;
            foreach (Creature e in cs.Enemies)
            {
                sb.Append($"#{ei}:{e.Monster?.Id.Entry}:hp={e.CurrentHp}/{e.MaxHp}:block={e.Block}:powers=[{DumpPowers(e)}]:intents=[");
                IReadOnlyList<AbstractIntent>? intents = e.Monster?.NextMove?.Intents;
                if (intents != null)
                {
                    foreach (AbstractIntent it in intents)
                    {
                        sb.Append(it.IntentType.ToString());
                        if (it is AttackIntent at)
                        {
                            sb.Append("x" + (at.Repeats > 0 ? at.Repeats : 1));
                        }
                        sb.Append("+");
                    }
                }
                sb.Append("];");
                ei++;
            }
            sb.Append("] ");
            sb.Append("allies=[");
            int ai = 0;
            foreach (Creature a in cs.Creatures.Where(x => x.Side == c.Side && x != c))
            {
                sb.Append($"#{ai}:{a.Monster?.Id.Entry}:hp={a.CurrentHp}/{a.MaxHp}:block={a.Block}:powers=[{DumpPowers(a)}];");
                ai++;
            }
            sb.Append("] ");
            sb.Append("piles{hand=[" + DumpPile(me, PileType.Hand) + "] draw=[" + DumpPile(me, PileType.Draw)
                + "] discard=[" + DumpPile(me, PileType.Discard) + "] exhaust=[" + DumpPile(me, PileType.Exhaust) + "]} ");
        }
        // Run 牌组（永久牌组）的升级/基础费用：战斗内与战斗外都可查看（验证战斗内临时强化/减费不会写回牌组，
        // 以及营火/牌组入口对牌组实例的强化；场景测试常在进入战斗前做营火升级）。
        sb.Append("deck=[" + string.Join(";", me.Deck.Cards.Select(card =>
            $"{card.Id.Entry}|lvl={card.CurrentUpgradeLevel}|cost={card.EnergyCost.GetWithModifiers(CostModifiers.None)}")) + "] ");
        return sb.ToString();
    }

    /// <summary>测试用（DebugOnly，只读）：当前回合的原版战斗历史摘要。</summary>
    private static string HistoryLine(Player me)
    {
        ICombatState? cs = me.Creature.CombatState;
        if (cs == null)
        {
            return "ARTORIA_HIST combat=none";
        }
        CombatHistory hist = CombatManager.Instance.History;
        var plays = hist.CardPlaysStarted.Where(e => e.HappenedThisTurn(cs)).ToList();
        var attacks = hist.Entries.OfType<CreatureAttackedEntry>().Where(e => e.HappenedThisTurn(cs)).ToList();
        var damages = hist.Entries.OfType<DamageReceivedEntry>().Where(e => e.HappenedThisTurn(cs)).ToList();
        var blocks = hist.Entries.OfType<BlockGainedEntry>().Where(e => e.HappenedThisTurn(cs)).ToList();
        StringBuilder sb = new StringBuilder("ARTORIA_HIST ");
        sb.Append("plays=" + plays.Count + "[" + string.Join(",", plays.Select(e => e.CardPlay.Card.Id.Entry)) + "] ");
        sb.Append("attacks=" + attacks.Count + "["
            + string.Join(";", attacks.Select(a => $"{ActorId(a.Actor)}:results={a.DamageResults.Count}:unblocked=["
                + string.Join(",", a.DamageResults.Select(r => r.UnblockedDamage)) + "]")) + "] ");
        sb.Append("damages=" + damages.Count + "["
            + string.Join(";", damages.Select(d => $"to={ActorId(d.Receiver)}:unblocked={d.Result.UnblockedDamage}:blocked={d.Result.BlockedDamage}:src={(d.CardSource?.Id.Entry ?? "-")}")) + "] ");
        sb.Append("blocks=" + blocks.Count + "["
            + string.Join(";", blocks.Select(b => $"{ActorId(b.Receiver)}:{b.Amount}")) + "]");
        return sb.ToString();
    }

    private static string ActorId(Creature? c)
    {
        if (c == null)
        {
            return "-";
        }
        if (c.Monster != null)
        {
            return c.Monster.Id.Entry;
        }
        return c.Player != null ? c.Player.Character.Id.Entry : "?";
    }

    private static string DumpPowers(Creature c)
        => string.Join(",", c.Powers.Select(p => $"{p.Id.Entry}:{p.Amount}"
            + (p is CounterPower cp ? $"{{fullBlockBonus={cp.FullBlockBonus},self={cp.SelfRetaliateEnabled},focus={(cp.FocusTarget == null ? "-" : cp.FocusTarget.Monster?.Id.Entry + ":" + cp.FocusTarget.CurrentHp)},focusStages={cp.FocusStagesRemaining},focusBonus={cp.FocusDamageBonus},used={cp.UsedCountText()},limit={cp.CurrentMaxPerEnemyPerTurn}}}" : "")
            + (p is CounterStancePower sp ? $"{{retaliates={sp.RetaliateCount},finish={sp.FinishPerTrigger}}}" : "")
            + (p is InvisibleAirPower ip ? $"{{level={ip.BestLevel},hits={ip.Hits}}}" : "")
            + (p is UnmovingPower up ? $"{{bonus={up.BonusDamage}}}" : "")
            + (p is StarBlessingPower sb ? $"{{marked={sb.BoundMarkerCount}}}" : "")
            + (p is GaleStancePower gs ? $"{{pending={gs.PendingCount}}}" : "")
            + (p is RoyalCadencePower rc ? $"{{interval={rc.Interval},played={rc.PlayedAfterActivation}}}" : "")
            + (p is GlowEchoPower ge ? $"{{interval={ge.Interval},played={ge.PlayedAfterActivation}}}" : "")
            + (p is EternalCamelotPower ec ? $"{{checked={ec.CheckedThisEnemyTurn}}}" : "")));

    /// <summary>测试用：非敌方来源的自伤（dealer=自己），验证阿瓦隆不会因此触发护盾。</summary>
    private static async Task SelfHitAsync(Player me, int dmg)
    {
        await CreatureCmd.Damage(new BlockingPlayerChoiceContext(), me.Creature, (decimal)dmg, ValueProp.Unpowered, me.Creature, null, null);
    }

    /// <summary>测试用：给敌人加格挡（Unpowered，不吃敏捷修正）。</summary>
    private static async Task GainEnemyBlockAsync(Creature enemy, int amount)
    {
        await CreatureCmd.GainBlock(enemy, (decimal)amount, ValueProp.Unpowered, null, false);
    }

    /// <summary>阿瓦隆的测试状态行：能量（持久化值）、显示文本、本场触发标记，以及实时动态描述。</summary>
    private static string AvalonLine(AvalonRelic a)
    {
        string desc = "ERR";
        try
        {
            desc = OneLine(a.DynamicDescription.GetFormattedText());
        }
        catch
        {
        }
        return $"present=True energy={a.CurrentEnergy}/{AvalonRelic.MaxEnergy} display={a.DisplayCounterText} shieldUsed={a.ShieldUsedThisCombat} revived={a.RevivedThisCombat} desc=[{desc}]";
    }

    private static string AvalonSummary(Player me)
    {
        AvalonRelic? a = me.Relics.OfType<AvalonRelic>().FirstOrDefault();
        return a == null ? "avalon=none" : $"avalon_energy={a.CurrentEnergy}/{AvalonRelic.MaxEnergy} shieldUsed={a.ShieldUsedThisCombat} revived={a.RevivedThisCombat}";
    }

    private static string OneLine(string s) => (s ?? "").Replace("\r", "").Replace("\n", " / ");

    private static string DumpPile(Player me, PileType pile)
        => string.Join(";", pile.GetPile(me).Cards.Select(card =>
            $"{card.Id.Entry}|{card.Title}|lvl={card.CurrentUpgradeLevel}|cost={card.EnergyCost.GetResolved()}|kw={{{string.Join(",", card.Keywords)}}}|canplay={card.CanPlay()}|aff={(card.Affliction == null ? "-" : card.Affliction.Id.Entry + ":" + card.Affliction.Amount)}|costsX={card.EnergyCost.CostsX}|base={card.EnergyCost.GetWithModifiers(CostModifiers.None)}|canonical={card.EnergyCost.Canonical}"));

    /// <summary>
    /// 测试用（开发预览，DebugOnly）：直接把指定 Atlas 动画播在 Saber 节点上，并在 startMs 后每隔 intervalMs 抓一张整屏图。
    /// 输出到 D:\AI\work\ArtoriaTests\atlas_shots\&lt;clip&gt;_NN.png，同时在 godot.log 写 ATLAS-SHOT 记录（轨道时间/动画名/耗时）。
    /// 只用于“实际预览 29 段动画各自演了什么”，不改变任何战斗规则。
    /// </summary>
    private static async Task PreviewAtlasAsync(Player me, string clip, int startMs, int intervalMs, int count, float scale, float x, float y, string label)
    {
        try
        {
            MegaCrit.Sts2.Core.Nodes.Combat.NCreature? cn = me.Creature.GetCreatureNode();
            Godot.Node2D? node = cn?.Visuals?.FindChild("ArtoriaSaberSpine", true, false) as Godot.Node2D;
            if (node == null)
            {
                ModEntry.Logger.Info("[ArtoriaPreview] no ArtoriaSaberSpine node");
                return;
            }
            node.Scale = new Godot.Vector2(scale, scale);
            node.Position = new Godot.Vector2(x, y);
            var sprite = new MegaCrit.Sts2.Core.Bindings.MegaSpine.MegaSprite((Godot.Variant)node);
            MegaCrit.Sts2.Core.Bindings.MegaSpine.MegaAnimationState? st = sprite.TryGetAnimationState();
            if (st == null)
            {
                ModEntry.Logger.Info("[ArtoriaPreview] animation state not ready for " + clip);
                return;
            }
            st.SetAnimation(clip, false, 0);
            using (MegaCrit.Sts2.Core.Bindings.MegaSpine.MegaTrackEntry? cur = st.GetCurrent(0))
            {
                cur?.SetTimeScale(1f);
            }
            string dir = @"D:\AI\work\ArtoriaTests\atlas_shots";
            System.IO.Directory.CreateDirectory(dir);
            Godot.SceneTree? tree = node.GetTree();
            if (tree == null)
            {
                return;
            }
            ulong t0 = Godot.Time.GetTicksMsec();
            int shot = 0;
            ulong next = (ulong)Math.Max(0, startMs);
            while (shot < count)
            {
                await tree.ToSignal(tree, Godot.SceneTree.SignalName.ProcessFrame);
                ulong el = Godot.Time.GetTicksMsec() - t0;
                if (el < next)
                {
                    continue;
                }
                try
                {
                    await tree.ToSignal(Godot.RenderingServer.Singleton, Godot.RenderingServer.SignalName.FramePostDraw);
                    Godot.Image? img = node.GetViewport()?.GetTexture()?.GetImage();
                    string file = System.IO.Path.Combine(dir, $"{label}_{shot:00}.png");
                    if (img != null)
                    {
                        img.SavePng(file);
                    }
                    string curName = "";
                    double tt = 0;
                    using (MegaCrit.Sts2.Core.Bindings.MegaSpine.MegaTrackEntry? c = st.GetCurrent(0))
                    {
                        if (c != null)
                        {
                            curName = c.GetAnimationName();
                            tt = c.GetTrackTime();
                        }
                    }
                    ModEntry.Logger.Info($"[ArtoriaPreview] ATLAS-SHOT clip={clip} label={label} k={shot} el={el}ms track={tt:0.###} now={curName} scale={scale} pos=({x},{y}) file={file}");
                }
                catch (Exception ex)
                {
                    ModEntry.Logger.Info("[ArtoriaPreview] shot failed: " + ex.GetType().Name + ": " + ex.Message);
                }
                shot++;
                next = (ulong)Math.Max(0, startMs) + (ulong)shot * (ulong)Math.Max(1, intervalMs);
            }
            ModEntry.Logger.Info($"[ArtoriaPreview] ATLAS-DONE clip={clip} label={label} shots={shot}");
        }
        catch (Exception ex)
        {
            ModEntry.Logger.Info("[ArtoriaPreview] failed: " + ex);
        }
    }

    // ---------------- 圣杯试炼（DebugOnly 测试驱动） ----------------

    private static CmdResult TrialCommand(Player me, string[] args)
    {
        string sub = args.Length > 1 ? args[1].ToLowerInvariant() : "state";
        IRunState run = me.RunState;
        string DescribeRewardRecord(GrailTrialManager.TrialRewardRecord r) => $"{r.Id}:{r.Kind}:{r.Status}:model={r.ModelId}:idx={r.Index}:amt={r.Amount}:before={r.BeforeLevel}:picked={r.PickedIndex}:deckAfter={r.DeckCountAfter}:summary=[{r.Summary}]";
        switch (sub)
        {
            case "state":
            {
                GrailTrialManager.GrailTrialState s = GrailTrialManager.Snapshot(run);
                int through = s.Claiming ? s.ClaimTarget : (s.Active ? Math.Max(s.CompletedRounds, s.Round - 1) : 0);
                StringBuilder sb = new();
                sb.Append($"ARTORIA_TRIAL active={(s.Active ? 1 : 0)} round={s.Round} completed={s.CompletedRounds} claiming={(s.Claiming ? 1 : 0)} target={s.ClaimTarget} granted={s.ClaimGrantedThrough} ");
                sb.Append($"act={GrailTrialManager.ActKey(run)} floor={run.ActFloor} coord={GrailTrialManager.CoordKey(run)} claimedActs=[{s.ClaimedActs}] failedAt=[{s.FailedAt}] failedHere={(GrailTrialManager.IsFailedAtThisRestSite(run) ? 1 : 0)} claimedHere={(GrailTrialManager.IsClaimedThisAct(run) ? 1 : 0)} ");
                sb.Append($"canOffer={(GrailTrialManager.ShouldAddRestSiteOption(me) ? 1 : 0)} enabled={(GrailTrialManager.IsRestSiteOptionEnabled(me) ? 1 : 0)} pending={GrailTrialManager.DescribePending()} ");
                sb.Append($"extras=[{s.ExtraChoices}] ");
                sb.Append($"gold={me.Gold} hp={me.Creature.CurrentHp}/{me.Creature.MaxHp} inProgress={(RunManager.Instance.IsInProgress ? 1 : 0)} hasRunEnded={(RunManager.Instance.HasRunEnded ? 1 : 0)} room={run.CurrentRoom?.GetType().Name ?? "null"} ");
                if (run.CurrentRoom is CombatRoom cr)
                {
                    sb.Append($"encounter={cr.Encounter.Id.Entry} roomType={cr.RoomType} trialCombat={(GrailTrialManager.IsTrialCombat(cr) ? 1 : 0)} ");
                }
                List<CardModel> deck = PileType.Deck.GetPile(me).Cards.ToList();
                sb.Append($"deckCount={deck.Count} upgradedCount={deck.Count(c => c.CurrentUpgradeLevel > 0)} deck=[{string.Join(",", deck.Select(c => c.Id.Entry + ":" + c.CurrentUpgradeLevel))}] ");
                sb.Append("relics=[" + string.Join(",", me.Relics.Select(r => r.Id.Entry)) + "] ");
                List<PotionModel> potionsNow = me.Potions.ToList();
                sb.Append($"potions=[{string.Join(",", potionsNow.Select(p => p.Id.Entry))}] ");
                sb.Append($"streak={s.ConsecutiveFailures} challenge={s.ChallengeSeq} failPhase=[{s.FailPhase}] failRound={s.FailRound} ");
                sb.Append($"failLine=[{s.FailLine}] lastVictoryLine=[{s.LastVictoryLine}] lastStartLine=[{s.LastStartLine}] lastEndLine=[{s.LastEndLine}] lastFinalLine=[{s.LastFinalLine}] ");
                sb.Append("gotRewards=[" + (through > 0 ? GrailTrialManager.RewardsSummary(through).Replace("\n", " / ").Replace("  ", "") : "-") + "] ");
                sb.Append("rewards=[" + string.Join(" | ", GrailTrialManager.GetRewardRecords().Select(DescribeRewardRecord)) + "]");
                return new CmdResult(true, sb.ToString());
            }
            case "uistate":
            {
                // 调试/测试探针：模态/Overlay/地图/挂起任务/宝具舞台计数（用于真实窗口与异常恢复断言）。
                return new CmdResult(true, GrailTrialManager.DescribeUiProbe(run));
            }
            case "uiscene":
            {
                // 调试/测试探针（只读）：真实场景树（SceneTree.Root）全屏 CanvasLayer/CanvasItem、MouseFilter、焦点、商店按钮状态。
                return new CmdResult(true, ArtoriaUiProbe.DescribeFull());
            }
            case "uifault":
            {
                string mode = args.Length > 2 ? args[2] : "none";
                GrailTrialManager.DebugSetUiFault(mode);
                return new CmdResult(true, "ARTORIA_TRIAL_UIFAULT mode=" + (GrailTrialManager.DebugUiFault.Length == 0 ? "none" : GrailTrialManager.DebugUiFault));
            }
            case "uikill-popup":
            {
                bool viaModalClear = args.Length <= 2 || !args[2].Equals("direct", StringComparison.OrdinalIgnoreCase);
                bool ok = GrailTrialManager.DebugKillActivePopup(viaModalClear);
                return new CmdResult(true, "ARTORIA_TRIAL_UIKILL-POPUP ok=" + (ok ? 1 : 0) + " via=" + (viaModalClear ? "modal-clear" : "direct-queuefree") + " pending=" + GrailTrialManager.DescribePending());
            }
            case "uikill-overlay":
            {
                bool ok = GrailTrialManager.DebugKillActiveOverlay();
                return new CmdResult(true, "ARTORIA_TRIAL_UIKILL-OVERLAY ok=" + (ok ? 1 : 0) + " pending=" + GrailTrialManager.DescribePending());
            }
            case "options":
            case "restsite":
            {
                try
                {
                    List<RestSiteOption> opts = RestSiteOption.Generate(me);
                    StringBuilder sb = new();
                    sb.Append("ARTORIA_TRIAL_OPTIONS count=" + opts.Count);
                    foreach (RestSiteOption o in opts)
                    {
                        string title;
                        try
                        {
                            title = o.Title.GetFormattedText();
                        }
                        catch (Exception ex)
                        {
                            title = "<title-error:" + ex.GetType().Name + ">";
                        }
                        sb.Append($" | {o.GetType().Name}:{o.OptionId}:enabled={(o.IsEnabled ? 1 : 0)}:title=[{title}]");
                    }
                    try
                    {
                        GrailTrialRestSiteOption probe = new(me);
                        sb.Append(" | probeIcon=[" + (probe.CustomIconPath ?? "-") + "] probeIconOk=" + (probe.CustomIconPath != null && Godot.ResourceLoader.Exists(probe.CustomIconPath) ? 1 : 0));
                        sb.Append(" probeDesc=[");
                        var descProp = typeof(RestSiteOption).GetProperty("Description");
                        LocString? dl = descProp?.GetValue(probe) as LocString;
                        sb.Append(dl != null ? dl.GetFormattedText() : "null");
                        sb.Append("]");
                    }
                    catch (Exception ex)
                    {
                        sb.Append(" | probeError=" + ex.GetType().Name + ":" + ex.Message);
                    }
                    return new CmdResult(true, sb.ToString());
                }
                catch (Exception ex)
                {
                    return new CmdResult(false, "ARTORIA_TRIAL_OPTIONS error=" + ex.GetType().Name + ":" + ex.Message);
                }
            }
            case "start":
            {
                try
                {
                    GrailTrialRestSiteOption opt = new(me);
                    if (!opt.IsEnabled)
                    {
                        return new CmdResult(true, "ARTORIA_TRIAL_START rejected=enabled-false pending=" + GrailTrialManager.DescribePending());
                    }
                    TaskHelper.RunSafely(opt.OnSelect());
                    return new CmdResult(true, "ARTORIA_TRIAL_START requested pending=" + GrailTrialManager.DescribePending());
                }
                catch (Exception ex)
                {
                    return new CmdResult(false, "ARTORIA_TRIAL_START error=" + ex.GetType().Name + ":" + ex.Message);
                }
            }
            case "continue":
            {
                bool ok = GrailTrialManager.TryCompleteDecision(false);
                return new CmdResult(true, "ARTORIA_TRIAL_CONTINUE completed=" + (ok ? 1 : 0) + " pending=" + GrailTrialManager.DescribePending());
            }
            case "claim":
            {
                bool ok = GrailTrialManager.TryCompleteDecision(true);
                return new CmdResult(true, "ARTORIA_TRIAL_CLAIM completed=" + (ok ? 1 : 0) + " pending=" + GrailTrialManager.DescribePending());
            }
            case "ok":
            {
                bool ok = GrailTrialManager.TryCompleteNotice();
                return new CmdResult(true, "ARTORIA_TRIAL_OK completed=" + (ok ? 1 : 0) + " pending=" + GrailTrialManager.DescribePending());
            }
            case "pick":
            {
                if (args.Length < 3 || !int.TryParse(args[2], out int pickIdx))
                {
                    return new CmdResult(false, "usage: artoria trial pick <idx>");
                }
                bool ok = GrailTrialManager.TryPick(pickIdx);
                return new CmdResult(true, "ARTORIA_TRIAL_PICK completed=" + (ok ? 1 : 0) + " idx=" + pickIdx + " pending=" + GrailTrialManager.DescribePending());
            }
            case "testselector":
            {
                bool on = args.Length > 2 && (args[2].Equals("on", StringComparison.OrdinalIgnoreCase) || args[2] == "1");
                GrailTrialManager.UseTestSelectors = on;
                return new CmdResult(true, "ARTORIA_TRIAL_TESTSELECTOR on=" + (on ? 1 : 0));
            }
            case "resumeclaim":
            {
                TaskHelper.RunSafely(GrailTrialManager.ResumePendingClaimAsync(me));
                return new CmdResult(true, "ARTORIA_TRIAL_RESUMECLAIM requested pending=" + GrailTrialManager.DescribePending());
            }
            case "candidates":
            case "relics":
            {
                try
                {
                    List<RelicModel> cands = GrailTrialManager.BuildRelicCandidates(me, 3);
                    string personal = me.Character.RelicPool.GetType().Name;
                    string owned = string.Join(",", me.Relics.Select(r => r.Id.Entry));
                    return new CmdResult(true, $"ARTORIA_TRIAL_RELICS personalPool={personal} count={cands.Count} candidates=[{string.Join(",", cands.Select(r => r.Id.Entry + ":" + r.Rarity))}] owned=[{owned}]");
                }
                catch (Exception ex)
                {
                    return new CmdResult(false, "ARTORIA_TRIAL_RELICS error=" + ex.GetType().Name + ":" + ex.Message);
                }
            }
            case "coord":
            {
                // 测试用：把当前地图坐标设为指定值，模拟“另一处篝火”（同一幕内的不同节点）。
                if (args.Length < 4 || !int.TryParse(args[2], out int coordCol) || !int.TryParse(args[3], out int coordRow))
                {
                    return new CmdResult(false, "usage: artoria trial coord <col> <row>");
                }
                if (run is RunState rsCoord)
                {
                    rsCoord.AddVisitedMapCoord(new MegaCrit.Sts2.Core.Map.MapCoord(coordCol, coordRow));
                    return new CmdResult(true, "ARTORIA_TRIAL_COORD coord=" + GrailTrialManager.CoordKey(run));
                }
                return new CmdResult(false, "ARTORIA_TRIAL_COORD no RunState");
            }
            case "sethp":
            {
                // 测试用：把玩家最大/当前生命设为指定值（验证失败惩罚的最低最大生命值边界）。
                if (args.Length < 3 || !int.TryParse(args[2], out int hpVal) || hpVal < 1)
                {
                    return new CmdResult(false, "usage: artoria trial sethp <maxHp>");
                }
                async Task SetHpAsync()
                {
                    await CreatureCmd.SetMaxHp(me.Creature, hpVal);
                    await CreatureCmd.SetCurrentHp(me.Creature, hpVal);
                }
                Task tHp = SetHpAsync();
                return new CmdResult(tHp, true, "ARTORIA_TRIAL_SETHP max=" + hpVal);
            }
            case "acts":
            {
                // 只读检查：四个原版 Act 的六轮遭遇配置（Id / RoomType / IsWeak），确认没有 Boss 遭遇、没有重复。
                try
                {
                    ActModel[] allActs =
                    {
                        ModelDb.Act<MegaCrit.Sts2.Core.Models.Acts.Overgrowth>(),
                        ModelDb.Act<MegaCrit.Sts2.Core.Models.Acts.Hive>(),
                        ModelDb.Act<MegaCrit.Sts2.Core.Models.Acts.Underdocks>(),
                        ModelDb.Act<MegaCrit.Sts2.Core.Models.Acts.Glory>(),
                    };
                    StringBuilder sb = new();
                    sb.Append("ARTORIA_TRIAL_ACTS ");
                    foreach (ActModel act in allActs)
                    {
                        sb.Append(act.Id.Entry + "=[");
                        for (int r = 1; r <= GrailTrialConfig.RoundCount; r++)
                        {
                            EncounterModel e = GrailTrialConfig.GetEncounter(act, r);
                            sb.Append(r + ":" + e.Id.Entry + ":" + e.RoomType + (e.IsWeak ? ":weak" : "") + (r < GrailTrialConfig.RoundCount ? "," : ""));
                        }
                        sb.Append("] ");
                    }
                    return new CmdResult(true, sb.ToString());
                }
                catch (Exception ex)
                {
                    return new CmdResult(false, "ARTORIA_TRIAL_ACTS error=" + ex.GetType().Name + ":" + ex.Message);
                }
            }
            case "encs":
            {
                // 测试用：盘点四幕全部原版遭遇的构成（每个遭遇生成怪物列表 + HP 范围 + 金币范围），写入 godot.log 的 ENCS 行。
                try
                {
                    ActModel[] allActs =
                    {
                        ModelDb.Act<MegaCrit.Sts2.Core.Models.Acts.Overgrowth>(),
                        ModelDb.Act<MegaCrit.Sts2.Core.Models.Acts.Hive>(),
                        ModelDb.Act<MegaCrit.Sts2.Core.Models.Acts.Underdocks>(),
                        ModelDb.Act<MegaCrit.Sts2.Core.Models.Acts.Glory>(),
                    };
                    int lines = 0;
                    foreach (ActModel act in allActs)
                    {
                        foreach (EncounterModel server in act.AllEncounters)
                        {
                            try
                            {
                                EncounterModel m = server.ToMutable();
                                m.GenerateMonstersWithSlots(run);
                                StringBuilder eb = new();
                                int hpSum = 0;
                                List<string> mons = new();
                                foreach (var pair in m.MonstersWithSlots)
                                {
                                    MonsterModel mon = pair.Item1;
                                    string? slot = pair.Item2;
                                    mons.Add(mon.Id.Entry + "@" + (slot ?? "-") + ":hp=" + mon.MinInitialHp + "-" + mon.MaxInitialHp);
                                    hpSum += (mon.MinInitialHp + mon.MaxInitialHp) / 2;
                                }
                                GrailTrialManager.Trace($"ENCS act={act.Id.Entry} id={server.Id.Entry} roomType={server.RoomType} weak={(server.IsWeak ? 1 : 0)} slots={m.Slots.Count} n={mons.Count} hpSum~{hpSum} gold={server.MinGoldReward}-{server.MaxGoldReward} mons=[{string.Join(" | ", mons)}]");
                                lines++;
                            }
                            catch (Exception ex)
                            {
                                GrailTrialManager.Trace($"ENCS act={act.Id.Entry} id={server.Id.Entry} roomType={server.RoomType} ERROR={ex.GetType().Name}:{ex.Message}");
                            }
                        }
                    }
                    return new CmdResult(true, "ARTORIA_TRIAL_ENCS lines=" + lines);
                }
                catch (Exception ex)
                {
                    return new CmdResult(false, "ARTORIA_TRIAL_ENCS error=" + ex.GetType().Name + ":" + ex.Message);
                }
            }
            case "enterrest":
            {
                // 测试用（窗口实测）：真实进入一个 RestSiteRoom，让原版篝火界面按 BeginRestSite 生成的选项显示（含圣杯试炼按钮）。
                async Task EnterRestAsync()
                {
                    try
                    {
                        // 原生 EnterMapPointInternal 会在进入房间前 ClearScreens()（关闭地图 overlay 等）；
                        // 直接从地图界面跳进篝火时同样需要关闭地图，否则篝火界面会被地图覆盖。
                        try
                        {
                            MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen.Instance?.Close(animateOut: false);
                        }
                        catch
                        {
                        }
                        await RunManager.Instance.EnterRoom(new RestSiteRoom());
                        GrailTrialManager.Trace("ENTERREST done room=" + me.RunState.CurrentRoom?.GetType().Name);
                    }
                    catch (Exception ex)
                    {
                        GrailTrialManager.Trace("ENTERREST-ERROR " + ex.GetType().Name + ": " + ex.Message);
                    }
                }
                TaskHelper.RunSafely(EnterRestAsync());
                return new CmdResult(true, "ARTORIA_TRIAL_ENTERREST requested");
            }
            case "win":
            {
                ICombatState? csWin = me.Creature.CombatState;
                if (csWin == null)
                {
                    return new CmdResult(false, "ARTORIA_TRIAL_WIN not in combat");
                }
                int killedWin = 0;
                async Task WinAllAsync()
                {
                    // 真实击杀当前所有存活敌人；若敌人死亡/回合效果又生成了新的敌人（例如 PHROG_PARASITE_ELITE 的 Wriggler），
                    // 继续下一轮直到战斗真正结束（CombatManager.IsInProgress 变 false）或没有存活敌人。
                    for (int pass = 0; pass < 12 && CombatManager.Instance.IsInProgress; pass++)
                    {
                        ICombatState? csNow = me.Creature.CombatState;
                        if (csNow == null)
                        {
                            break;
                        }
                        List<Creature> alive = csNow.Enemies.Where(e => e.IsAlive).ToList();
                        if (alive.Count == 0)
                        {
                            await CombatManager.Instance.CheckWinCondition();
                            break;
                        }
                        foreach (Creature e in alive)
                        {
                            if (e.IsAlive)
                            {
                                await CreatureCmd.Kill(e);
                                killedWin++;
                            }
                        }
                        await CombatManager.Instance.CheckWinCondition();
                    }
                }
                Task tWin = WinAllAsync();
                return new CmdResult(tWin, true, $"ARTORIA_TRIAL_WIN enemies={csWin.Enemies.Count(e => e.IsAlive)}");
            }
            case "roundtrip":
            {
                // 测试用：走真实的 RunManager.ToSave(null) → RunState.FromSerializable(SerializableRun) 往返，
                // 验证 run 级扩展存档（BaseLib ExtendedSaveHandlers<IRunState, SerializableRun>）恢复了圣杯试炼状态。
                try
                {
                    IRunState current = me.RunState;
                    string before = GrailTrialManager.Snapshot(current).Serialize();
                    MegaCrit.Sts2.Core.Saves.SerializableRun save = RunManager.Instance.ToSave(null);
                    RunState reloaded = RunState.FromSerializable(save);
                    string after = GrailTrialManager.Snapshot(reloaded).Serialize();
                    GrailTrialManager.DebugRebind(current, before);
                    return new CmdResult(true, $"ARTORIA_TRIAL_ROUNDTRIP equal={(before == after ? 1 : 0)} before=[{before}] after=[{after}]");
                }
                catch (Exception ex)
                {
                    return new CmdResult(false, "ARTORIA_TRIAL_ROUNDTRIP error=" + ex.GetType().Name + ":" + ex.Message);
                }
            }
            case "saveprobe":
            {
                // 测试用：ScenarioRunner 以 shouldSave=false 启动 run，正常不会写 current_run.save。
                // 这里临时把 RunManager.ShouldSave 设回 true 并调用真实的 SaveManager.SaveRun(null,false)，
                // 让隔离实例的 userdata 里产生 current_run.save，用于验证 run 级扩展存档字段真的写进磁盘 JSON。
                async Task SaveProbeAsync()
                {
                    try
                    {
                        var prop = typeof(RunManager).GetProperty("ShouldSave", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        var setter = prop?.GetSetMethod(nonPublic: true);
                        if (prop == null || setter == null)
                        {
                            GrailTrialManager.Trace("SAVEPROBE-ERROR no ShouldSave setter");
                            return;
                        }
                        bool old = (bool)(prop.GetValue(RunManager.Instance) ?? false);
                        setter.Invoke(RunManager.Instance, new object[] { true });
                        try
                        {
                            await MegaCrit.Sts2.Core.Saves.SaveManager.Instance.SaveRun(null, saveProgress: false);
                        }
                        finally
                        {
                            setter.Invoke(RunManager.Instance, new object[] { old });
                        }
                        GrailTrialManager.Trace("SAVEPROBE done state=" + GrailTrialManager.Snapshot(me.RunState).Serialize());
                    }
                    catch (Exception ex)
                    {
                        GrailTrialManager.Trace("SAVEPROBE-ERROR " + ex.GetType().Name + ": " + ex.Message);
                    }
                }
                TaskHelper.RunSafely(SaveProbeAsync());
                return new CmdResult(true, "ARTORIA_TRIAL_SAVEPROBE requested");
            }
            case "extra":
            {
                string mode = args.Length > 2 ? args[2].ToLowerInvariant() : "";
                if (mode != "heal" && mode != "upgrade")
                {
                    return new CmdResult(false, "usage: artoria trial extra <heal|upgrade>");
                }
                bool ok = GrailTrialManager.TryCompleteExtraChoice(mode == "heal");
                return new CmdResult(true, "ARTORIA_TRIAL_EXTRA completed=" + (ok ? 1 : 0) + " choice=" + mode + " pending=" + GrailTrialManager.DescribePending());
            }
            case "skinprobe":
            {
                return new CmdResult(true, $"ARTORIA_TRIAL_SKIN shouldShow={(GrailTrialManager.ShouldShowTrialRestSkin(run) ? 1 : 0)} assets={(GrailTrialAppearance.AssetsPresent() ? 1 : 0)} title=[{GrailTrialAppearance.RestSiteTitle}] bg=[{GrailTrialAppearance.RestBackgroundPath}] icon=[{GrailTrialAppearance.MapIconPath}] optionIcon=[{GrailTrialAppearance.OptionIconPath}] room={run.CurrentRoom?.GetType().Name ?? "null"}");
            }
            case "lines":
            {
                _ = GrailTrialManager.Snapshot(run);
                return new CmdResult(true, "ARTORIA_TRIAL_LINES " + GrailTrialManager.DescribeLines());
            }
            case "preview":
            {
                string cat = args.Length > 2 ? args[2].ToLowerInvariant() : "";
                if (string.IsNullOrEmpty(cat) || GrailTrialManager.LinePoolFor(cat).Length == 0)
                {
                    return new CmdResult(false, "usage: artoria trial preview <early_win|mid_win|final_win|fail_early|fail_late|fail_streak|start_taunt|abandon|all_clear>");
                }
                _ = GrailTrialManager.Snapshot(run);
                string raw = GrailTrialManager.PickLine(me, cat);
                string resolved = GrailTrialManager.ResolveUser(raw, me);
                return new CmdResult(true, $"ARTORIA_TRIAL_PREVIEW cat={cat} raw=[{raw}] resolved=[{resolved}] user=[{GrailTrialManager.ResolveUserName(me)}]");
            }
            case "rewards":
            {
                _ = GrailTrialManager.Snapshot(run);
                List<GrailTrialManager.TrialRewardRecord> recs = GrailTrialManager.GetRewardRecords();
                return new CmdResult(true, "ARTORIA_TRIAL_REWARDS count=" + recs.Count + " [" + string.Join(" | ", recs.Select(DescribeRewardRecord)) + "]");
            }
            case "setstreak":
            {
                if (args.Length < 3 || !int.TryParse(args[2], out int streakVal) || streakVal < 0)
                {
                    return new CmdResult(false, "usage: artoria trial setstreak <n>");
                }
                GrailTrialManager.DebugSetStreak(run, streakVal);
                return new CmdResult(true, "ARTORIA_TRIAL_SETSTREAK streak=" + streakVal);
            }
            case "recover":
            {
                try
                {
                    // 模拟进程重启后的读档：真实 RunManager.ToSave -> RunState.FromSerializable 往返，
                    // 取反序列化得到的状态并清空运行时挂起界面/引用缓存，再走与真实读档相同的恢复驱动。
                    string before = GrailTrialManager.Snapshot(run).Serialize();
                    MegaCrit.Sts2.Core.Saves.SerializableRun save = RunManager.Instance.ToSave(null);
                    RunState reloaded = RunState.FromSerializable(save);
                    string after = GrailTrialManager.Snapshot(reloaded).Serialize();
                    GrailTrialManager.DebugRebind(run, after);
                    GrailTrialManager.GrailTrialState rs = GrailTrialManager.Snapshot(run);
                    GrailTrialManager.Trace($"RECOVER-REQUEST equal={(before == after ? 1 : 0)} phase={rs.FailPhase} active={rs.Active} round={rs.Round} completed={rs.CompletedRounds}");
                    TaskHelper.RunSafely(GrailTrialManager.TryResumeAfterLoadAsync());
                    return new CmdResult(true, $"ARTORIA_TRIAL_RECOVER requested equal={(before == after ? 1 : 0)} beforeLen={before.Length} afterLen={after.Length}");
                }
                catch (Exception ex)
                {
                    return new CmdResult(false, "ARTORIA_TRIAL_RECOVER error=" + ex.GetType().Name + ":" + ex.Message);
                }
            }
            case "dumpsave":
            {
                // 测试用：把当前 run 的完整存档 JSON（含 grail_trial_state_v1 扩展存档字符串）另存到指定路径，供另一进程读取验证。
                if (args.Length < 3)
                {
                    return new CmdResult(false, "usage: artoria trial dumpsave <path>");
                }
                try
                {
                    string dumpPath = args[2];
                    MegaCrit.Sts2.Core.Saves.SerializableRun dumpSave = RunManager.Instance.ToSave(null);
                    string json = System.Text.Json.JsonSerializer.Serialize(dumpSave, MegaCrit.Sts2.Core.Saves.JsonSerializationUtility.Options);
                    System.IO.File.WriteAllText(dumpPath, json, new UTF8Encoding(false));
                    return new CmdResult(true, "ARTORIA_TRIAL_DUMPSAVE ok path=" + dumpPath + " bytes=" + new System.IO.FileInfo(dumpPath).Length + " hasState=" + (json.Contains("grail_trial_state_v1") ? 1 : 0));
                }
                catch (Exception ex)
                {
                    return new CmdResult(false, "ARTORIA_TRIAL_DUMPSAVE error=" + ex.GetType().Name + ":" + ex.Message);
                }
            }
            case "loadfile":
            {
                // 测试用（跨进程读档验证）：读取 dumpsave 写出的存档 JSON，用游戏自己的 JsonSerializationUtility 反序列化 SerializableRun，
                // 再走 RunState.FromSerializable（BaseLib 扩展存档恢复）后报告试炼状态与奖励记录。
                if (args.Length < 3)
                {
                    return new CmdResult(false, "usage: artoria trial loadfile <path>");
                }
                try
                {
                    string beforeState = GrailTrialManager.Snapshot(run).Serialize();
                    string fileJson = System.IO.File.ReadAllText(args[2], new UTF8Encoding(false));
                    MegaCrit.Sts2.Core.Saves.SerializableRun loaded = System.Text.Json.JsonSerializer.Deserialize<MegaCrit.Sts2.Core.Saves.SerializableRun>(fileJson, MegaCrit.Sts2.Core.Saves.JsonSerializationUtility.Options);
                    if (loaded == null)
                    {
                        return new CmdResult(false, "ARTORIA_TRIAL_LOADFILE failed null");
                    }
                    RunState reloadedFile = RunState.FromSerializable(loaded);
                    GrailTrialManager.GrailTrialState s = GrailTrialManager.Snapshot(reloadedFile);
                    string summary = $"ARTORIA_TRIAL_LOADFILE ok active={(s.Active ? 1 : 0)} round={s.Round} completed={s.CompletedRounds} streak={s.ConsecutiveFailures} failPhase=[{s.FailPhase}] failRound={s.FailRound} failLine=[{s.FailLine}] lastEndLine=[{s.LastEndLine}] rewards=[{string.Join(" | ", GrailTrialManager.GetRewardRecords().Select(DescribeRewardRecord))}]";
                    GrailTrialManager.DebugRebind(run, beforeState);
                    return new CmdResult(true, summary);
                }
                catch (Exception ex)
                {
                    return new CmdResult(false, "ARTORIA_TRIAL_LOADFILE error=" + ex.GetType().Name + ":" + ex.Message);
                }
            }
            case "loadsave":
            {
                try
                {
                    // 跨进程验证：读当前隔离实例磁盘上的 current_run.save（由 saveprobe 写出），反序列化后看本模组状态。
                    string beforeState = GrailTrialManager.Snapshot(run).Serialize();
                    MegaCrit.Sts2.Core.Saves.ReadSaveResult<MegaCrit.Sts2.Core.Saves.SerializableRun> res = MegaCrit.Sts2.Core.Saves.SaveManager.Instance.LoadRunSave();
                    if (res == null || !res.Success || res.SaveData == null)
                    {
                        return new CmdResult(false, "ARTORIA_TRIAL_LOADSAVE failed status=" + (res?.Status.ToString() ?? "null"));
                    }
                    RunState reloadedSave = RunState.FromSerializable(res.SaveData);
                    GrailTrialManager.GrailTrialState s = GrailTrialManager.Snapshot(reloadedSave);
                    string summary = $"ARTORIA_TRIAL_LOADSAVE ok active={(s.Active ? 1 : 0)} round={s.Round} completed={s.CompletedRounds} streak={s.ConsecutiveFailures} failPhase=[{s.FailPhase}] failRound={s.FailRound} rewards=[{string.Join(" | ", GrailTrialManager.GetRewardRecords().Select(DescribeRewardRecord))}]";
                    GrailTrialManager.DebugRebind(run, beforeState);
                    return new CmdResult(true, summary);
                }
                catch (Exception ex)
                {
                    return new CmdResult(false, "ARTORIA_TRIAL_LOADSAVE error=" + ex.GetType().Name + ":" + ex.Message);
                }
            }
            case "addcard":
            {
                if (args.Length < 3)
                {
                    return new CmdResult(false, "usage: artoria trial addcard <Entry>");
                }
                string entryCard = args[2];
                CardModel? canonicalCard = ModelDb.AllCards.FirstOrDefault(c => c.Id.Entry.Equals(entryCard, StringComparison.OrdinalIgnoreCase));
                if (canonicalCard == null)
                {
                    return new CmdResult(false, "ARTORIA_TRIAL_ADDCARD notfound=" + entryCard);
                }
                async Task AddCardAsync()
                {
                    CardModel mutable = canonicalCard.ToMutable();
                    MegaCrit.Sts2.Core.Saves.Runs.SerializableCard snap = mutable.ToSerializable();
                    CardModel loaded = run.LoadCard(snap, me);
                    await CardPileCmd.Add(loaded, PileType.Deck);
                    GrailTrialManager.Trace($"ADDCARD entry={loaded.Id.Entry} deck={PileType.Deck.GetPile(me).Cards.Count}");
                }
                Task tAddCard = AddCardAsync();
                return new CmdResult(tAddCard, true, "ARTORIA_TRIAL_ADDCARD requested entry=" + canonicalCard.Id.Entry);
            }
            case "addrelic":
            {
                if (args.Length < 3)
                {
                    return new CmdResult(false, "usage: artoria trial addrelic <Entry>");
                }
                string entryRelic = args[2];
                RelicModel? canonicalRelic = ModelDb.AllRelics.FirstOrDefault(r => r.Id.Entry.Equals(entryRelic, StringComparison.OrdinalIgnoreCase));
                if (canonicalRelic == null)
                {
                    return new CmdResult(false, "ARTORIA_TRIAL_ADDRELIC notfound=" + entryRelic);
                }
                async Task AddRelicAsync()
                {
                    RelicModel got = await RelicCmd.Obtain(canonicalRelic.ToMutable(), me);
                    GrailTrialManager.Trace($"ADDRELIC entry={got.Id.Entry} relics=[" + string.Join(",", me.Relics.Select(r => r.Id.Entry)) + "]");
                }
                Task tAddRelic = AddRelicAsync();
                return new CmdResult(tAddRelic, true, "ARTORIA_TRIAL_ADDRELIC requested entry=" + canonicalRelic.Id.Entry);
            }
            case "addpotion":
            {
                if (args.Length < 3)
                {
                    return new CmdResult(false, "usage: artoria trial addpotion <Entry>");
                }
                string entryPotion = args[2];
                PotionModel? canonicalPotion = ModelDb.AllPotions.FirstOrDefault(p => p.Id.Entry.Equals(entryPotion, StringComparison.OrdinalIgnoreCase));
                if (canonicalPotion == null)
                {
                    return new CmdResult(false, "ARTORIA_TRIAL_ADDPOTION notfound=" + entryPotion);
                }
                async Task AddPotionAsync()
                {
                    PotionProcureResult pres = await PotionCmd.TryToProcure(canonicalPotion.ToMutable(), me);
                    GrailTrialManager.Trace($"ADDPOTION entry={canonicalPotion.Id.Entry} ok={(pres.success ? 1 : 0)} potions=[" + string.Join(",", me.Potions.Select(p => p.Id.Entry)) + "]");
                }
                Task tAddPotion = AddPotionAsync();
                return new CmdResult(tAddPotion, true, "ARTORIA_TRIAL_ADDPOTION requested entry=" + canonicalPotion.Id.Entry);
            }
            case "discardpotion":
            {
                if (args.Length < 3 || !int.TryParse(args[2], out int slotIdx) || slotIdx < 0 || slotIdx >= me.MaxPotionCount)
                {
                    return new CmdResult(false, "usage: artoria trial discardpotion <slot>");
                }
                PotionModel? potionToDiscard = me.GetPotionAtSlotIndex(slotIdx);
                if (potionToDiscard == null)
                {
                    return new CmdResult(false, "ARTORIA_TRIAL_DISCARDPOTION empty slot=" + slotIdx);
                }
                Task tDiscardPotion = PotionCmd.Discard(potionToDiscard);
                return new CmdResult(tDiscardPotion, true, "ARTORIA_TRIAL_DISCARDPOTION requested slot=" + slotIdx + " potion=" + potionToDiscard.Id.Entry);
            }
            case "debugfailstop":
            {
                // 测试用：只做「失败确认 + 失败处理中落盘」，不启动后台回滚（模拟此处立刻退出）
                Task<bool> tFailStop = GrailTrialManager.DebugBeginFailureStopAsync(me);
                return new CmdResult(tFailStop, true, "ARTORIA_TRIAL_DEBUGFAILSTOP requested");
            }
            case "debugrevokeone":
            {
                // 测试用：在 failphase=processing 状态下只撤回一个 granted 项后停住（模拟撤回多项途中退出）
                Task<int> tRevokeOne = GrailTrialManager.DebugRevokeOneAsync(me);
                return new CmdResult(tRevokeOne, true, "ARTORIA_TRIAL_DEBUGREVOKEONE requested");
            }
            case "spendgold":
            {
                if (args.Length < 3 || !int.TryParse(args[2], out int spendAmt) || spendAmt < 0)
                {
                    return new CmdResult(false, "usage: artoria trial spendgold <n>");
                }
                Task<int> tSpend = GrailTrialManager.DebugSpendGoldAsync(me, spendAmt);
                return new CmdResult(tSpend, true, "ARTORIA_TRIAL_SPENDGOLD requested amount=" + spendAmt);
            }
            case "desc":
            {
                GrailTrialManager.GrailTrialState s = GrailTrialManager.Snapshot(run);
                int r = Math.Clamp(s.Active ? s.Round : 1, 1, GrailTrialConfig.RoundCount);
                StringBuilder sb = new();
                sb.Append("ARTORIA_TRIAL_DESC ");
                sb.Append("penalties=[" + string.Join(",", GrailTrialConfig.MaxHpPenaltyByRound) + "] ");
                sb.Append("baseTiers=[" + string.Join(",", Enumerable.Range(1, GrailTrialConfig.RoundCount).Select(i => i + ":" + GrailTrialConfig.BaseRewardRoomType(i))) + "] ");
                sb.Append("extras=[" + string.Join(",", Enumerable.Range(1, GrailTrialConfig.RoundCount).Select(i => i + ":" + GrailTrialConfig.ExtraRewardForRound(i))) + "] ");
                sb.Append("encounters=[" + string.Join(",", Enumerable.Range(1, GrailTrialConfig.RoundCount).Select(i => i + ":" + GrailTrialConfig.GetEncounter(run.Act, i).Id.Entry)) + "] ");
                sb.Append("victoryRound" + r + "=[" + GrailTrialManager.VictoryText(r).Replace("\n", " / ") + "] ");
                sb.Append("final=[" + GrailTrialManager.FinalVictoryText().Replace("\n", " / ") + "] ");
                sb.Append("failureRound" + r + "=[" + GrailTrialManager.FailureText(r, GrailTrialConfig.MaxHpPenaltyForRound(r)) + "]");
                return new CmdResult(true, sb.ToString());
            }
            default:
                return new CmdResult(false, "usage: artoria trial [state|options|start|continue|claim|ok|pick <idx>|extra <heal|upgrade>|testselector <on|off>|resumeclaim|candidates|desc|acts|skinprobe|encs]");
        }
    }
}
