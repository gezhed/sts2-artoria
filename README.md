# 阿尔托莉雅（Saber）模组 · 任务汇报

> 《Slay the Spire 2》v0.115.0（Godot + C#/.NET 9）角色模组，模组 ID `Artoria`，依赖 BaseLib 3.4.10+。
>
> **本文件从本次起作为「每次完成任务后的汇报」**：只保留项目简介、最近一次任务汇报、以及往期任务索引。
> 历次任务的完整实现说明与实机测试记录已迁移到 **[CHANGELOG.md](CHANGELOG.md)**（原 README 全文作为更新日志，不再丢弃历史）。
> 以后每完成一次任务，先更新下方「最近一次任务汇报」，把上一期汇报移入「往期任务汇报索引」，完整细节追加到 CHANGELOG。

---

## 最近一次任务汇报：高速多动流三张新卡 + Excalibur 强化修复 + 初始牌组与遗物调整（2027-01-02）

**任务**：按 `任务要求.md` 直接实施（《阿尔托莉雅高速多动流新增三张卡牌、Excalibur强化修复与初始配置调整》）：① 新增三张高速多动流卡牌（王之步调 / 星之引导 / 辉光回响）；② 修复 Excalibur 无法正常强化；③ 调整初始牌组为 4 斩击 + 4 招架 + 1 Excalibur + 1 魔力放出，初始遗物改名为「人理的守护者」并精简描述。上一轮为 3.24（`## 3.24` / `## 6.25`）。

### 一、本轮修改

#### 1) 三张新卡与两个独立 Power
- **王之步调**（`src/Cards/RoyalCadenceCard.cs`、`src/Powers/RoyalCadencePower.cs`；ID `ARTORIA-ROYAL_CADENCE_CARD` / `ARTORIA-ROYAL_CADENCE_POWER`）：技能 / 罕见 / 1 费 / 自己 / 不消耗。`+` 费用 1→0；`++` 间隔 3→2。效果：本回合中，此后每打出第 {Interval} 张牌，获得 1 点能量；无次数上限。
- **星之引导**（`src/Cards/StarGuidanceCard.cs`；ID `ARTORIA-STAR_GUIDANCE_CARD`）：技能 / 罕见 / 1 费 / 自己 / 不消耗。`+` 抽牌 2→3；`++` 额外抽牌阈值 3→2。效果：抽 {Draw} 张牌；若本回合此前已打出至少 {Threshold} 张牌，额外抽 1 张牌。
- **辉光回响**（`src/Cards/GlowEchoCard.cs`、`src/Powers/GlowEchoPower.cs`；ID `ARTORIA-GLOW_ECHO_CARD` / `ARTORIA-GLOW_ECHO_POWER`）：技能 / 稀有 / 1 费 / 自己 / 不消耗。`+` 费用 1→0；`++` 间隔 3→2。效果：本回合中，此后每打出第 {Interval} 张牌，额外获得 1 点辉光；无次数上限。
- 计数与生命周期：王之步调/辉光回响各用独立 Single Power，只在唯一的 `AfterCardPlayed` 钩子里计数（`cardPlay.Card.Owner == Owner.Player` 只数本玩家实际打出的牌），`AfterApplied` 记录触发牌并在第一次 `AfterCardPlayed` 跳过它（自身不计入）；累计数每达到间隔整数倍触发一次并继续累计（无上限）；玩家回合结束 `AfterSideTurnEnd(side == Player)` 清空计数并移除 Power。同回合再次打出只刷新间隔、不重置累计数。能量用原版 `PlayerCmd.GainEnergy`；辉光用原版 `PowerCmd.Apply<GlowPower>(..., cardSource: null)`（不建第二套资源、不产生 CardPlay、不递归）。
- 星之引导读原版 `CombatManager.Instance.History.CardPlaysStarted`（同原版 Normality / VelvetChoker）：`HappenedThisTurn` + 本玩家 + 排除当前 `cardPlay`（原版在 `OnPlay` 前记录这次，故排除后才是「此前已打出」）；抽牌用原版 `CardPileCmd.Draw`。
- 遗物「人理的守护者」与辉光回响：未做任何豁免；打出辉光回响自身时遗物仍按现有规则判定（未造成生命伤害 +1、获得增益状态 +1，得 3 点辉光）；回响触发的额外辉光独立叠加。

#### 2) Excalibur 强化修复
- 根因：原版 `IsUpgradable` 只看 `CurrentUpgradeLevel < MaxUpgradeLevel`，Token 稀有度不影响升级资格（营火 `SmithRestSiteOption` / `FromDeckForUpgrade`、`CardCmd.Upgrade`、领袖气质均不排除 Token）；`MaxUpgradeLevel=2` 正确。真正原因是 **Excalibur 从未进入初始牌组**（只在战斗内由遗物 `CreateCard` 生成），营火只从 `Owner.Deck` 可升级牌里选牌 → 牌组里没有 Excalibur，无法强化；同时遗物生成与打出后重新生成都用 `CreateCard`（canonical 等级 0），即便强化也会丢失等级。
- 修复：`src/Cards/ExcaliburCard.cs` 新增 `ApplyUpgradeLevel(CardModel?, int)`（`UpgradeInternal(silent:true)` + `FinalizeUpgradeInternal`），`OnPlay` 命中时点重新生成的 Excalibur 继承被打出牌当前强化等级；`src/Relics/ExcaliburRelic.cs` 的 `BeforeCombatStart` 生成时继承牌组中 Excalibur 的最高强化等级。保持 Token 稀有度、三档方案（基础 2 费/2 伤害/最低 8；`+` 1 费/2/8；`++` 1 费/3/8）、保留+消耗、完整宝具动画/命中时点、消耗全部辉光、使用后生成新牌、遗物每场战斗额外生成一张。
- 初始牌组（`src/Character/ArtoriaCharacter.cs`）：4 斩击 + 4 招架 + 1 Excalibur + 1 魔力放出 = 10 张；不再放狮心反击/直感（仍在卡池中，正常途径可获取）。
- 遗物改名（`src/Relics/ExcaliburRelic.cs`）：显示名 `Excalibur` → `人理的守护者`；内部类名/模型 ID 未改。描述仅保留：`每打出 1 张牌，获得 1 点辉光；若该牌未对敌人造成生命伤害，额外获得 1 点；若该牌使你获得增益状态，再额外获得 1 点。`（实际辉光重置/获取/生成逻辑不变）。
- 调试辅助（`src/Testing/ArtoriaConsoleCmd.cs`，DebugOnly）：新增 `artoria startdeck` / `artoria deckadd <cardId>` / `artoria smith <cardId>`；`state` 的 `deck=[...]` 在战斗外也输出；`texts`/`DumpPowers` 覆盖新 Power。

### 二、构建与测试结果

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → **0 错误**（仅既有 MSB3539 警告）；`Artoria.dll` **484,864 字节** / SHA-256 `2E13E23337BD119D2E10E51BD637D4810DE72B731DE62C1370DF9BB36EFE70E5`；隔离测试实例加载的 DLL 哈希一致。
- 新场景（隔离实例，均 `Scenario completed successfully` + 0 ERROR/Exception）：`r14_smoke`、`r14_text`、`r14_cadence`、`r14_echo`、`r14_echo_relic`、`r14_guidance_base`、`r14_guidance_plus`、`r14_guidance_pp`、`r14_guidance_edges`、`r14_excalibur_rest`、`r14_excalibur_chain`、`r14_excalibur_kingsgrace`、`r14_excalibur_reward`；`r14_verify.ps1` → **`R14_VERIFY_RESULT pass=132 fail=0`**（`r14_verify_report.txt`）。
  - 王之步调：打出（1 费）后 52、`interval=3, played=0`（自身不计）；第 3/6/9 张后续牌后能量 51/50/50 → 49/48/48 → 47/46/46（第 3/6/9 各 +1，无上限）；endturn 后 Power 移除；`++`（0 费，`interval=2`）第 2、4 张各触发。
  - 辉光回响（无遗物）：自身 0 辉光、`played=0`；第 3/6/9 张后辉光 1/2/3；`++` 第 2/4 张 3→4→5；endturn 后 Power 移除。与遗物叠加：打出回响后辉光 3（遗物按现有规则 1+1+1），6 张防御后 5/7/10/12/14/17（第 3、6 张各只 +1，无递归）。
  - 星之引导：基础此前 0→抽 2、2→抽 2（自身不计）、≥3→抽 3（跨洗牌）；`+` 此前 0→抽 3；`++` 此前 1→抽 3（自身不计）、此前 3→抽 4；满手时只抽到上限 1 张、无异常。
  - Excalibur：真实营火 `SmithRestSiteOption.OnSelect` 入口两次升级牌组牌 `lvl=0/cost=2 → lvl=1/cost=1 → lvl=2/cost=1`，第三次候选不再含 Excalibur；牌组 `++` 进战斗后两张（牌组副本+遗物生成）都 `Excalibur++|lvl=2|cost=1`，`glow set 9` 打出对每敌 27 伤害（40→13、51→24）、能量 53→52、辉光清 0，重新生成的牌仍为 `++`；领袖气质把两张战斗牌 `lvl0→lvl1`（牌组不写回）；300 次奖励抽样 `token=0`。
  - 初始牌组/遗物：`startdeck` 10 张 = 4 斩击 + 4 招架 + 1 Excalibur + 1 魔力放出；遗物 `title=[人理的守护者]` + 新描述精确匹配；三张新卡三档文本/预览与费用断言通过。
- 旧测试更新并重跑（新构建）：`txt_audit` → `TXT_AUDIT_RESULT pass=103 fail=0`（29 张卡 modelinfo、遗物新名/描述、新卡模板/新 Power tooltip 断言）；`gl_models` + `gl_verify`（`all=26→29`）→ `GL_VERIFY_RESULT pass=221 fail=0`；`r9_pools_diag` + `r9_verify`（`all=26→29`）→ `R9_VERIFY_RESULT pass=47 fail=0`；回归 `gl_core`（龙之炉心/转换牌/辉光）与 `r13_counter_live`（反击/决斗宣告文本）均成功，`r13_verify` → `pass=65 fail=0`。
- 未重跑（本轮未改其逻辑，沿用历史结果）：`nc_verify`（9 场景）、`r7`（24 场景）、`r8`（9 场景）、`r13_counter_basic/challenge/text`、`t2/t3/t4/t5/t7/r4_*` 等；`gl_verify`/`r9_verify` 其余场景读旧日志。首次场景失败均为测试脚本能量/手牌/步骤计数问题（非产品缺陷），修正后重跑通过（详见 CHANGELOG `## 6.26`）。

### 三、文件与提交

- 源码：`src/Cards/RoyalCadenceCard.cs`、`src/Cards/StarGuidanceCard.cs`、`src/Cards/GlowEchoCard.cs`、`src/Powers/RoyalCadencePower.cs`、`src/Powers/GlowEchoPower.cs`（新增）；`src/Cards/ExcaliburCard.cs`、`src/Relics/ExcaliburRelic.cs`、`src/Character/ArtoriaCharacter.cs`、`src/Testing/ArtoriaConsoleCmd.cs`（修改）；产物 `Artoria.dll`；文档 `README.md`、`CHANGELOG.md`、`交接文档.md`。
- 仓库外测试资产：`ArtoriaTests\r14_*.txt`、`r14_verify.ps1`、`r14_verify_report.txt`；更新的 `txt_audit.txt`、`txt_audit_verify.ps1`、`gl_verify.ps1`、`r9_verify.ps1`、相关重跑日志/报告。
- 提交：`e556a35`（feat(round14)：三张新卡 + Excalibur 强化继承修复 + 初始牌组/遗物调整；含构建产物 DLL 与文档）与 `dec1f2c`（docs：记录提交号）；**已推送 `origin/main`**（远端 main 见 `git ls-remote` / `git log -1`）。

---

## 往期任务汇报索引

历史完整实现/测试记录见 **[CHANGELOG.md](CHANGELOG.md)**；按时间从新到旧：

- `## 3.25` / `## 6.26` — 2027-01-02 高速多动流三张新卡（王之步调/星之引导/辉光回响）、Excalibur 强化修复、初始牌组与遗物「人理的守护者」（本轮）
- ## 3.24 / ## 6.25 — 2027-01-02 微调：CounterPower 状态说明动态显示当前上限、决斗宣告卡面改为「打出时场上存活的敌人数」（上一轮）
- ## 3.23 / ## 6.24 — 2027-01-02 反击次数按敌方攻击次数计算、决斗宣告临时上限、狮心反击卡面补伤害数值
- `## 3.22` / `## 6.23` — 2027-01-02 用户反馈微调：「阿瓦隆」改名与四条说明、狮心反击说明单句化
- `## 3.21` / `## 6.22` — 2027-01-02 卡牌与遗物名称统一、描述文本精简优化（完整名称/描述表格与全套回归）
- `## 3.20` / `## 6.21` — 2027-01-02 高速多动流·辉光转换体系：龙之炉心 / 先吃饭吧 + 六张转换牌
- `## 3.19` / `## 6.20` — 2027-01-02 商店黑屏根因修复（卡池 Attack 不足兜底）+ 宝具舞台释放计数修复 + UI 树诊断
- `## 3.18` / `## 6.19` — 2027-01-02 高速多动流三张核心卡牌：星之加护 / 疾风架势 / 王之恩赐（现名：星之加护 / 剑风 / 领袖气质）
- `## 3.17` / `## 6.18` — 2027-01-02 黑屏专项修复（UI 异步等待 / 奖励与失败兜底 / 宝具舞台生命周期）
- `## 3.16` / `## 6.17` — 2027-01-01 圣杯试炼改版第二阶段（即时奖励 / 独立奖励记录与失败回滚 / 完整台词 / 读档恢复）
- `## 3.15` / `## 6.16` — 2027-01-01 圣杯试炼改版第一阶段（篝火外观 / 六轮遭遇 / 基础+额外奖励）
- `## 3.14` / `## 6.15` — 2027-01-01 圣杯试炼初版（历史）
- `## 3.13` / `## 6.14` — 稀有度调整、三张新卡、阿瓦隆重做
- `## 3.12` / `## 6.13` — 战斗立绘朝向/放大、宝具画面核查、语音接入
- `## 3.11` / `## 6.12` — 第二轮动画/机制修复（新 Atlas 接入、完整宝具、连击、Fast Mode、魔力放出能量）
- 更早各轮（角色/卡牌实现、动画、选人界面、文案等）— 见 CHANGELOG 中相应章节与各轮历史摘要

## 安装与运行（速览）

- 目标游戏：**Slay the Spire 2 v0.115.0**；需要 **BaseLib 3.4.10+**（及本机既有 RitsuLib 等依赖按实际游戏环境）。
- 把 `Artoria.dll`、`Artoria.json`、`assets\` 放到游戏 `mods\Artoria\`（或在独立测试实例中按 `tools\run-artoria-scenario.ps1` 的方式同步）。
- 完整安装、文件清单、角色/卡牌机制说明与历史测试细节见 [CHANGELOG.md](CHANGELOG.md)（原 README 十节全文仍在）。
