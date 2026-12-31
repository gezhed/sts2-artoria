using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Artoria.Powers;
using Artoria.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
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

    public override string Args => "state | hit <dmg> <enemyIdx> <hits> | enemyattack <dmg> <enemyIdx> <hits> | kill <enemyIdx> | model | uidump | canplay <handIdx> | desc <handIdx> | texts | revive | restsmith | restheal";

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
            + (p is UnmovingPower up ? $"{{bonus={up.BonusDamage}}}" : "")));

    private static string OneLine(string s) => (s ?? "").Replace("\r", "").Replace("\n", " / ");

    private static string DumpPile(Player me, PileType pile)
        => string.Join(";", pile.GetPile(me).Cards.Select(card =>
            $"{card.Id.Entry}|{card.Title}|lvl={card.CurrentUpgradeLevel}|cost={card.EnergyCost.GetResolved()}|kw={{{string.Join(",", card.Keywords)}}}|canplay={card.CanPlay()}"));
}
