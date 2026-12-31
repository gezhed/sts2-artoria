using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Artoria.Anim;
using Artoria.Audio;
using Artoria.Powers;
using Artoria.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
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
/// 只是测试辅助，不改变任何游戏规则。
/// </summary>
public sealed class ArtoriaConsoleCmd : AbstractConsoleCmd
{
    public override string CmdName => "artoria";

    public override string Args => "state | phase | phaserun | phaserunbg | phasereset | nextturn | clearblock | hit <dmg> <enemyIdx> <hits> | enemyattack <dmg> <enemyIdx> <hits> | enemyattackall <dmg> <enemyIdx> <hits> | allyattack <dmg> <enemyIdx> <allyIdx> <hits> | trigger <name> | kill <enemyIdx> | model | uidump | canplay <handIdx> | desc <handIdx> | texts | revive | restsmith | restheal | voice [category] | dismiss";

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
                    // 结束时触发一次 Hook.AfterAttack（用于验证“不动如山”按整个攻击动作判定完全格挡）。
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
                        $"ARTORIA_DESC idx={idx} entry={card.Id.Entry} lvl={card.CurrentUpgradeLevel} title={card.Title} cur=[{cur}] {preview}");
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
                        ModelDb.Power<UnmovingPower>()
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
                {
                    AvalonRelic? avalon = me.Relics.OfType<AvalonRelic>().FirstOrDefault();
                    bool ready = avalon != null && AvalonRelic.ReviveReady.Get(avalon);
                    return new CmdResult(true, $"ARTORIA_AVALON present={avalon != null} ready={ready}");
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
            sb.Append($"avalon_ready={AvalonRelic.ReviveReady.Get(a)} ");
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
        return sb.ToString();
    }

    private static string DumpPowers(Creature c)
        => string.Join(",", c.Powers.Select(p => $"{p.Id.Entry}:{p.Amount}"
            + (p is CounterPower cp ? $"{{fullBlockBonus={cp.FullBlockBonus},self={cp.SelfRetaliateEnabled},focus={(cp.FocusTarget == null ? "-" : cp.FocusTarget.Monster?.Id.Entry + ":" + cp.FocusTarget.CurrentHp)},focusStages={cp.FocusStagesRemaining},focusBonus={cp.FocusDamageBonus},used={cp.UsedCountText()}}}" : "")
            + (p is CounterStancePower sp ? $"{{retaliates={sp.RetaliateCount},finish={sp.FinishPerTrigger}}}" : "")
            + (p is InvisibleAirPower ip ? $"{{level={ip.BestLevel},hits={ip.Hits}}}" : "")
            + (p is UnmovingPower up ? $"{{bonus={up.BonusDamage}}}" : "")));

    private static string OneLine(string s) => (s ?? "").Replace("\r", "").Replace("\n", " / ");

    private static string DumpPile(Player me, PileType pile)
        => string.Join(";", pile.GetPile(me).Cards.Select(card =>
            $"{card.Id.Entry}|{card.Title}|lvl={card.CurrentUpgradeLevel}|cost={card.EnergyCost.GetResolved()}|kw={{{string.Join(",", card.Keywords)}}}|canplay={card.CanPlay()}"));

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
}
