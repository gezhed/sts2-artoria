# 阿尔托莉雅（Saber）模组 · 任务汇报

> 《Slay the Spire 2》v0.115.0（Godot + C#/.NET 9）角色模组，模组 ID `Artoria`，依赖 BaseLib 3.4.10+。
>
> **本文件从本次起作为「每次完成任务后的汇报」**：只保留项目简介、最近一次任务汇报、以及往期任务索引。
> 历次任务的完整实现说明与实机测试记录已迁移到 **[CHANGELOG.md](CHANGELOG.md)**（原 README 全文作为更新日志，不再丢弃历史）。
> 以后每完成一次任务，先更新下方「最近一次任务汇报」，把上一期汇报移入「往期任务汇报索引」，完整细节追加到 CHANGELOG。

---

## 最近一次任务汇报：高速多动流·辉光转换体系（龙之炉心 / 先吃饭吧 + 六张转换牌）（2027-01-02）

**任务**：按 `任务要求.md` 实现「龙之炉心」「先吃饭吧」两张核心牌及其六张衍生牌（小型/中型/大型转换牌、寿司/饭团/茶泡饭）。只实现这八张牌；未修改星之加护/疾风架势/王之恩赐，未提前实现其它高速多动流卡牌，未改游戏本体/BaseLib/反击流/圣杯试炼。完整实现细节与测试记录见 [CHANGELOG.md `## 3.20` / `## 6.21`](CHANGELOG.md)。

### 一、修改了哪些文件

**新增源码（9 个）**

- `src/Cards/GlowConvertCard.cs`：六张转换牌共用抽象基类（0 费技能 / Token / 自带 Exhaust；读取辉光 → 固定扣除或全部清空 → 按原版接口给收益；固定消耗不足时二次防御）。
- `src/Cards/DragonHeartCard.cs`：龙之炉心（Skill / Uncommon / 0 费 / Self）。
- `src/Cards/EatFirstCard.cs`：先吃饭吧（Skill / Uncommon / 1 费 / Self）。
- `src/Cards/EnergyConvertSmallCard.cs`、`EnergyConvertMediumCard.cs`、`EnergyConvertLargeCard.cs`：小型/中型/大型转换牌（0 费 Skill / Token / Exhaust）。
- `src/Cards/SushiCard.cs`、`OnigiriCard.cs`、`OchazukeCard.cs`：寿司/饭团/茶泡饭（0 费 Skill / Token / Exhaust）。
- `src/Testing/ArtoriaTestCardSelector.cs`：DebugOnly 测试用原版 `ICardSelector`（仅 `artoria picker on` 时安装，记录候选并自动选择；正常游玩不存在）。

**修改（1 个，全部是 DebugOnly 测试辅助；旧输出字段未删改）**

- `src/Testing/ArtoriaConsoleCmd.cs`：新增 `artoria picker [on [idx]|set <idx>|off|reset|log]`、`artoria glow [get|set <n>|add <n>]`、`artoria tryplay <handIdx>`、`artoria modelinfo <cardId>`。

**构建产物**：`Artoria.dll` 重新构建为 **471,552 字节**，SHA-256 `A3FDE77E5D058F97B8569B723AD9F2E3A748AA71E81A4BF47556F50AA9018F15`（0 错误，仅既有 MSB3539）；仅同步隔离测试实例，未动 `ArtoriaStandalone`/真实游戏 mods/settings/存档。仓库只更新 `README.md`、`CHANGELOG.md` 与源码/DLL；`ArtoriaTests\gl_*`（场景/日志/断言脚本）在仓库外不提交。

**未改**：`ArtoriaCard.cs`、`GlowPower.cs`、`ExcaliburRelic.cs`、第九轮三张牌的 Card/Power、`ArtoriaCardPool.cs`、`ArtoriaCharacter.cs`（起始牌组未加新卡，新卡作为 Uncommon 进入 Artoria 卡池）、`Artoria.json`、`assets/`。

### 二、八张牌的实际实现方式

| 卡牌 | 模型 ID | 类型/稀有度/费用 | 效果 | 实现要点 |
|---|---|---|---|---|
| 龙之炉心 | `ARTORIA-DRAGON_HEART_CARD` | Skill / Uncommon / 0 | 从三张能量转换牌中选一张加入手牌 | 原版 `CardSelectCmd.FromChooseACardScreen(..., canSkip:false)` → `CardPileCmd.AddGeneratedCardToCombat(chosen, Hand, player)` |
| 先吃饭吧 | `ARTORIA-EAT_FIRST_CARD` | Skill / Uncommon / 1 | 从寿司/饭团/茶泡饭中选一张加入手牌 | 同上；选中的一张加入手牌，费用走原版 `EnergyCost`（1 费） |
| 小型转换牌 | `ARTORIA-ENERGY_CONVERT_SMALL_CARD` | Skill / Token / 0 / Exhaust | 消耗 2 辉光，获得 1 能量 | `PowerCmd.Apply<GlowPower>(-2)` → `PlayerCmd.GainEnergy(1, player)` |
| 中型转换牌 | `ARTORIA-ENERGY_CONVERT_MEDIUM_CARD` | Skill / Token / 0 / Exhaust | 消耗 9 辉光，获得 3 能量 | `PowerCmd.Apply<GlowPower>(-9)` → `PlayerCmd.GainEnergy(3, player)` |
| 大型转换牌 | `ARTORIA-ENERGY_CONVERT_LARGE_CARD` | Skill / Token / 0 / Exhaust | 消耗全部辉光，每 3 点获 1 能量（向下取整） | `glow=GlowPower.GetAmount` → `PowerCmd.Remove<GlowPower>` 清空 → `PlayerCmd.GainEnergy(glow/3, player)` |
| 寿司 | `ARTORIA-SUSHI_CARD` | Skill / Token / 0 / Exhaust | 消耗 4 辉光，抽 2 张 | `PowerCmd.Apply<GlowPower>(-4)` → `CardPileCmd.Draw(ctx, 2, player)` |
| 饭团 | `ARTORIA-ONIGIRI_CARD` | Skill / Token / 0 / Exhaust | 消耗 8 辉光，抽 4 张 | `PowerCmd.Apply<GlowPower>(-8)` → `CardPileCmd.Draw(ctx, 4, player)` |
| 茶泡饭 | `ARTORIA-OCHAZUKE_CARD` | Skill / Token / 0 / Exhaust | 消耗全部辉光，每 2 点抽 1 张（向下取整） | `glow=GlowPower.GetAmount` → `PowerCmd.Remove<GlowPower>` 清空 → `CardPileCmd.Draw(ctx, glow/2, player)` |

- **三选一复用原版选择牌机制**：是。复用了原版战斗内选牌入口 `CardSelectCmd.FromChooseACardScreen(choiceContext, candidates, player, canSkip:false)`（原版 `Discovery` 同款）：正常游玩打开原版三选一选牌屏 `NChooseACardSelectionScreen`、不可跳过；本地选择经 `PlayerChoiceSynchronizer` 同步、远端玩家走原版等待；测试/AutoSlay 的 `CardSelectorStack`（`ICardSelector`）注入点同样沿用。三张候选固定（龙之炉心：小/中/大；先吃饭吧：寿司/饭团/茶泡饭），不随机、不一次全加。
- **生成牌复用原版**：候选与选中牌都是 `CombatState.CreateCard<T>(player)` 的战斗内临时实例；只用 `CardPileCmd.AddGeneratedCardToCombat` 加入选中的 1 张（记录 `CardGenerated` 历史、触发 `AfterCardGeneratedForCombat`、`AfterCardEnteredCombat` 等钩子）；未选两张不加入任何牌堆。不写 Run 牌组。
- **辉光复用现有系统**：读取 `GlowPower.GetAmount`、固定扣除 `PowerCmd.Apply<GlowPower>(负数)`、全部清空 `PowerCmd.Remove<GlowPower>`（与 Excalibur 清空/遗物获得同一 `GlowPower`）；没有新建资源/Power/存档字段。`GlowPower` 默认不允许负值，到 0 时原版自动移除。
- **能量与抽牌复用原版**：能量 `PlayerCmd.GainEnergy`；抽牌 `CardPileCmd.Draw`（正常抽牌/洗牌/手牌上限/钩子）。消耗属性由 `CardKeyword.Exhaust` 提供，原版结果牌堆规则让牌进入消耗堆。
- **描述**：小型/中型「消耗 X 点辉光，获得 Y 点能量。」；大型「消耗全部辉光。每消耗 3 点辉光，获得 1 点能量。」；寿司/饭团「消耗 X 点辉光，抽 Y 张牌。」；茶泡饭「消耗全部辉光。每消耗 2 点辉光，抽 1 张牌。」；系统自动追加 `[gold]消耗[/gold]。`。

### 三、辉光不足、手牌上限等特殊情况的处理

- **固定消耗不足（小 2 / 中 9 / 寿司 4 / 饭团 8）**：`IsPlayable` 要求 `GlowPower.GetAmount(Owner.Creature) >= 成本`，`CanPlay()` 为 False；`OnPlay` 再检查一次并直接 return——不支付、不发收益、牌不动。`TryManualPlay` 也被原版拒绝（实测 `canPlay=False tryManualPlay=False`，辉光/能量/手牌/抽牌堆/消耗堆全不变：gl_fixed_insufficient、gl_sushi、gl_onigiri）。恰好足够（2/9/4/8）时可以正常打出并得到完整收益。
- **全部转换（大型 / 茶泡饭）**：无最低辉光门槛。先读取当前辉光到局部变量 → `PowerCmd.Remove<GlowPower>` 清空 → 按比例向下取整（整数除法）；辉光 0 时可打出、收益为 0、不产生负数（gl_zero）。实测大型：10→+3、11→+3、12→+4、2→+0、0→+0；茶泡饭：11→抽 5、3→抽 1、1→抽 0、0→抽 0。能量/辉光永不为负；收益为 0 时不调用 `GainEnergy`/`Draw`。
- **手牌上限（10）**：打出核心牌先离手（−1），选中的一张再加入（+1）。手牌 10 张时打出龙之炉心 → 9 → 选一张 → 回到 10 张，无溢出无丢失（gl_limits）。若外部效果在生成牌加入时使手牌已满，则按原版 `CardPileCmd.Add` 规则把生成牌改放弃牌堆并提示 `HAND_FULL`（未绕开原版）；正常从手牌打核心牌的路径不会触达该分支。
- **抽牌超过剩余可抽牌**：完全交给原版 `CardPileCmd.Draw`（抽干抽牌堆→必要时把弃牌堆洗回→手牌达上限即停）。实测寿司 4 辉光：draw 5→3、手牌 6→7；饭团 8 辉光：draw 5→1、手牌 6→9；茶泡饭 11 辉光：draw 5→0、手牌 6→10。
- **消耗堆/洗牌**：六张牌自身带 `Exhaust`，打出后在 exhaust，不在 discard/hand/draw；gl_limits 连续两次结束回合发生真实洗牌（弃牌堆洗回、draw 10、手牌 5），普通核心牌龙之炉心回到抽牌堆，转换牌仍只在消耗堆，未参与洗牌。
- **永久牌组**：`deck=[…]` 始终是原始 10 张（无任何新卡 ID）；战斗结束清空战斗牌堆，新战斗手牌为基础 5 张 + Excalibur（遗物），无转换牌/核心牌泄漏（gl_newbattle）。Token 稀有度不进战斗奖励/商店。
- **与现有辉光获取机制兼容**：战斗中通过 Excalibur 遗物获得辉光。打出核心牌 / 转换牌后按遗物规则额外 +2（技能牌、无伤害、无 Buff）：核心牌 0→2；小型 2→0→+2=2；中型 11→2→+2=4；大型 12→0→+2=2；抽牌牌同理（测试在打转换牌前用 `artoria glow set` 设值以精确验证；无遗物场景可直接看到纯扣除）。
- **强化**：任务未指定两张核心牌与六张衍生牌任何强化档位 → 未自造强化数值（`MaxUpgradeLevel` 沿用基类 2，升级只改标题后缀，无新增效果）。如需 +/++ 效果请产品指定。
- **既有流派**：未改反击流与第九轮三张高速流牌的代码；`StarBlessingPower` 的减费对 0 费转换牌无影响；星之加护在场时转换牌按其既有「魂缚回收」规则可在下回合被放回抽牌堆顶（星之加护既有机制，不是转换牌自身洗回）；王之恩赐升级手牌中的转换牌只改标题无额外效果。
- **美术**：复用原版铁甲卡图键占位（非专属卡图）；形态/数值/机制为本次实现范围。

### 四、构建与测试结果

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → **0 错误**（仅既有 MSB3539）；`Artoria.dll` **471,552 字节** / SHA-256 `A3FDE77E5D058F97B8569B723AD9F2E3A748AA71E81A4BF47556F50AA9018F15`。
- 新卡实跑（隔离实例，全部 `Scenario completed successfully` + 0 ERROR/Exception）：13 个 headless 场景 `gl_smoke`、`gl_models`、`gl_core`、`gl_eat_select`、`gl_large`、`gl_sushi`、`gl_onigiri`、`gl_ochazuke`、`gl_ochazuke_small`、`gl_limits`、`gl_newbattle`、`gl_zero`、`gl_fixed_insufficient` + 2 个真实窗口场景 `gl_win_ui`、`gl_win_eat`；断言脚本 `ArtoriaTests\gl_verify.ps1` → **`GL_VERIFY_RESULT pass=221 fail=0`**（报告 `gl_verify_report.txt`）。
- 关键实测数值（初始能量 53，均加 Excalibur 遗物；括号内为打出后辉光，含遗物 +2）：

| 场景 | 操作（设置辉光） | 实测结果 |
|---|---|---|
| gl_core | 龙之炉心 0 费 → 选小/中/大 | 三张候选 Skill/Token/cost 0/Exhaust；每次只加入选中 1 张；核心牌 0 费、能量不变；牌组 10 张不变 |
| gl_core | 小型（2）| 能量 53→54（+1）；辉光 2→0→遗物 +2=2；消耗堆有小型、弃牌堆无 |
| gl_core | 中型（先设 9，核心牌 +2 → 11）| 能量 54→57（+3）；辉光 11→2→+2=4；消耗堆有中型 |
| gl_core | 大型（先设 10，核心牌 +2 → 12）| 能量 57→61（+4）；辉光 12→0→+2=2；消耗堆有大型 |
| gl_eat_select | 先吃饭吧（1 费）→ 选饭团 | 能量 53→52；三候选 Skill/Token/cost 0/Exhaust；只加入饭团；抽牌堆仍 5 |
| gl_large | 大型：10/11/12/2/0 辉光 | 能量 +3/+3/+4/+0/+0；均清空；2 与 0 不产生负数；5 张均进消耗堆 |
| gl_sushi | 寿司 3 辉光（不足）→ 4 辉光 | 3：canPlay=False、TryManualPlay=False、全不变；4：抽 2（draw 5→3，手牌 6→7），辉光 4→0→+2=2 |
| gl_onigiri | 饭团 7 辉光（不足）→ 8 辉光 | 7：拒绝、全不变；8：抽 4（draw 5→1，手牌 6→9），辉光 8→0→+2=2 |
| gl_ochazuke | 茶泡饭 11 辉光 | 抽 5（draw 5→0，手牌 6→10=上限），全部 11 点清空→遗物 +2=2 |
| gl_ochazuke_small | 茶泡饭 1 / 3 辉光 | 1：抽 floor(1/2)=0（draw 5 不变）；3：抽 floor(3/2)=1（draw 5→4） |
| gl_limits | 手牌 10 张打龙之炉心 | 10→9→选 1 →10，无溢出；两次结束回合后洗牌：龙之炉心回 draw，转换牌只在 exhaust |
| gl_newbattle | 战斗结束→新战斗 | 战斗牌堆清空；新战斗手牌=5 基础+EXCALIBUR，draw 5、exhaust 空、deck 10 无新卡 |
| gl_zero | 无遗物、0 辉光打大型/茶泡饭 | 均可打出：能量不变、抽 0、辉光保持 0、牌进消耗堆，无负数 |
| gl_fixed_insufficient | 无遗物：小型 1/2 辉光、中型 8/9 辉光 | 1/8：canPlay=False、TryManualPlay=False、全不变；2：+1 能量、辉光 0；9：+3 能量、辉光 0 |

- 既有回归（本构建复跑，场景与断言脚本未改）：
  - nc（第九轮三张高速流牌）9/9 场景 PASS + `nc_verify.ps1` → **`NC_VERIFY_RESULT pass=179 fail=0`**（`nc_run_summary.txt` / `nc_verify_report.txt`）。
  - r7（反击流 / 圣杯试炼 headless）24/24 场景 PASS + `r7_verify.ps1` → **`R7_VERIFY_RESULT pass=324 fail=0`**（`r7_rerun_summary.txt` / `r7_verify_report_rerun.txt`）。
  - r8（试炼/宝具真实窗口）9 个场景：`r8_win_normal_battle`、`r8_win_trial_r1`、`r8_win_trial_fail`、`r8_win_ui_popup_killed`、`r8_win_noble_survive`、`r8_win_noble_kill`、`r8_win_trial_full6`、`r8_trial_relic_fault` 8 个首次 PASS；`r8_win_ui_fault_popup` 首次在 Line 14 报 `'artoria trial win' failed: ARTORIA_TRIAL_WIN not in combat`（`artoria trial start` 后 4 秒 `room=null`、未进入战斗——试炼窗口场景偶发，本轮改动不涉及试炼进入路径）；同一构建同参数单独重跑 **PASS**（`Scenario completed successfully`，0 ERROR/Exception，35s），重跑日志 `r8_win_ui_fault_popup.godot.log` 与截图 `r8_shots\r8_ui_fault_card_screen.png`、`r8_ui_fault_after_rewards.png` 已归档，`r8_run_summary.txt` 保留首次 FAIL 行并追加了重跑 PASS 说明；随后 `r8_verify.ps1` → **`R8_VERIFY_RESULT pass=114 fail=0`**（`r8_verify_report.txt`）。
- 窗口真实 UI（headless 之外）：
  - `gl_win_ui`（`-Windowed -FastMode Fast -Resolution 1600x900`，27s）：`artoria model` → `fight CULTISTS_NORMAL` → `card` 龙之炉心 → `play`（**未安装**测试选择器）→ wait 3 → 截图。`artoria trial uistate`：`overlays=1 overlayTop=NChooseACardSelectionScreen mapOpen=0 room=CombatRoom testMode=0`；截图 `ArtoriaTests\gl_shots\gl_ui_dragon_choice.png` 可见原版「选择一张牌」屏三张能量转换牌（均 0 费、技能、消耗；「消耗 2 点辉光，获得 1 点能量」/「消耗 9 点辉光，获得 3 点能量」/「消耗全部辉光。每消耗 3 点辉光，获得 1 点能量」）。
  - `gl_win_eat`（同参数，27s）：同样走真实 UI，`overlays=1 overlayTop=NChooseACardSelectionScreen room=CombatRoom`；截图 `ArtoriaTests\gl_shots\gl_ui_eat_choice.png` 可见寿司/饭团/茶泡饭三张（均 0 费、技能、消耗；「消耗 4 点辉光，抽 2 张牌」/「消耗 8 点辉光，抽 4 张牌」/「消耗全部辉光。每消耗 2 点辉光，抽 1 张牌」），能量 52/3（已付 1 费）。
  - 两个窗口场景只为截图而停在选择屏（未注入 picker、未点击选牌）；**选择→只加入一张→手牌上限/消耗堆** 的完整流程由 headless 场景经原版 `ICardSelector` 注入实测；真实鼠标点选未自动化。
- 说明：`gl_models` 的 `artoria modelinfo` 核对八张牌模型：核心牌 Skill/Uncommon（0 费、1 费）；六张派生 Skill/Token/0 费/canonicalKw={Exhaust}；标题、描述模板正确；`artoria pools` all=26（旧 18 + 新 8）。`artoria desc` 核对六张牌卡面实际显示数值与 `[gold]消耗[/gold]`。

### 五、仍需人工实机验收

1. 真实游戏以阿尔托莉雅打出「龙之炉心」「先吃饭吧」：原版三选一选牌屏已在隔离窗口下真实出现并截图（`gl_shots\gl_ui_dragon_choice.png` / `gl_ui_eat_choice.png`，`overlayTop=NChooseACardSelectionScreen`）；但**鼠标/手柄点选候选→只加入一张到手牌**的真实 UI 交互未自动化点击（自动化用原版 `ICardSelector` 注入完成选择路径）。请在真实游戏里点选确认三张候选可点、选后只入手一张、无跳过空选路径。
2. 真实手牌中查看六张转换牌卡面（0 费、消耗关键词、描述数值、占位卡图），打出后确认进入消耗堆的显示/动画（转换牌未加额外动画调用；核心牌有施法姿态）。
3. 真实对局中与星之加护、王之恩赐、疾风架势同时使用的手感与边界（星之加护的魂缚回收会把带魂缚的消耗牌放回抽牌堆顶，属既有机制；王之恩赐升级转换牌只改标题）。
4. 以阿尔托莉雅真实新档从奖励/商店获得两张核心牌并实际使用（本轮用 `card` 命令加入手牌战斗内验证，非奖励流获取，未做真实抽卡/奖励界面点击）。
5. 专属卡图/美术（当前为原版铁甲占位卡图）；多人联机；旧存档兼容（未新增存档字段，无迁移）。
6. 强化档位（任务未指定，当前无强化数值；如需 +/++ 请产品指定）。

---

## 往期任务汇报索引

历史完整实现/测试记录见 **[CHANGELOG.md](CHANGELOG.md)**；按时间从新到旧：

- `## 3.20` / `## 6.21` — 2027-01-02 高速多动流·辉光转换体系：龙之炉心 / 先吃饭吧 + 六张转换牌（本轮）
- `## 3.19` / `## 6.20` — 2027-01-02 商店黑屏根因修复（卡池 Attack 不足兜底）+ 宝具舞台释放计数修复 + UI 树诊断
- `## 3.18` / `## 6.19` — 2027-01-02 高速多动流三张核心卡牌：星之加护 / 疾风架势 / 王之恩赐
- `## 3.17` / `## 6.18` — 2027-01-02 黑屏专项修复（UI 异步等待 / 奖励与失败兜底 / 宝具舞台生命周期）
- `## 3.16` / `## 6.17` — 2027-01-01 圣杯试炼改版第二阶段（即时奖励 / 独立奖励记录与失败回滚 / 完整台词 / 读档恢复）
- `## 3.15` / `## 6.16` — 2027-01-01 圣杯试炼改版第一阶段（篝火外观 / 六轮遭遇 / 基础+额外奖励）
- `## 3.14` / `## 6.15` — 2027-01-01 圣杯试炼初版（历史）
- `## 3.13` / `## 6.14` — 稀有度调整、三张新卡、阿瓦隆 · 理想乡重做
- `## 3.12` / `## 6.13` — 战斗立绘朝向/放大、宝具画面核查、语音接入
- `## 3.11` / `## 6.12` — 第二轮动画/机制修复（新 Atlas 接入、完整宝具、连击、Fast Mode、魔力放出能量）
- 更早各轮（角色/卡牌实现、动画、选人界面、文案等）— 见 CHANGELOG 中相应章节与各轮历史摘要

## 安装与运行（速览）

- 目标游戏：**Slay the Spire 2 v0.115.0**；需要 **BaseLib 3.4.10+**（及本机既有 RitsuLib 等依赖按实际游戏环境）。
- 把 `Artoria.dll`、`Artoria.json`、`assets\` 放到游戏 `mods\Artoria\`（或在独立测试实例中按 `tools\run-artoria-scenario.ps1` 的方式同步）。
- 完整安装、文件清单、角色/卡牌机制说明与历史测试细节见 [CHANGELOG.md](CHANGELOG.md)（原 README 十节全文仍在）。
