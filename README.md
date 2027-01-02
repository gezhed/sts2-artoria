# 阿尔托莉雅（Saber）模组 · 任务汇报

> 《Slay the Spire 2》v0.115.0（Godot + C#/.NET 9）角色模组，模组 ID `Artoria`，依赖 BaseLib 3.4.10+。
>
> **本文件从本次起作为「每次完成任务后的汇报」**：只保留项目简介、最近一次任务汇报、以及往期任务索引。
> 历次任务的完整实现说明与实机测试记录已迁移到 **[CHANGELOG.md](CHANGELOG.md)**（原 README 全文作为更新日志，不再丢弃历史）。
> 以后每完成一次任务，先更新下方「最近一次任务汇报」，把上一期汇报移入「往期任务汇报索引」，完整细节追加到 CHANGELOG。

---

## 最近一次任务汇报：反击次数按敌方攻击次数计算 + 决斗宣告临时上限 + 狮心反击卡面补伤害数值（2027-01-02；含微调：状态说明动态上限、卡面口径）

**任务**：按用户反馈检查并修复两点：(1) 反击次数是否随敌方攻击次数增加——原实现按「整次 `AttackCommand` 只算 1 次敌方攻击」，多段攻击只触发 1 组反击，不满足「敌方攻击次数越多，造成伤害次数越多」；(2) 「狮心反击」卡面未写伤害数值。并要求：单个敌人每回合至多 3 次；使用「决斗宣告」后上限在本回合临时增加至 3×打出时场上存活的敌人数。上一轮为 3.22（`## 3.22` / `## 6.23`）。

### 一、本轮修改

#### 1) 反击次数按敌方攻击次数（每次命中一段）计算 — `src/Powers/CounterPhase.cs`
- 之前：每次敌方 `AttackCommand` 结束后只收集 1 组基础请求（把 `AttackCommand.Results` 全部命中段汇总），一次 5 段攻击也只反击 1 次。
- 现在：`CollectFromAttackAsync` 遍历 `AttackCommand.Results` 的每个命中段；**每个命中段（= 一次敌方攻击）只要命中阿尔托莉雅本人（狮心反击启用）或盟友（王之守护生效），就产生一组基础请求**。同一命中段同时命中两者仍只合并为一组。多段攻击逐段计数（5 段 → 5 次攻击 → 前 3 段各 1 组，后 2 段因上限被拒）。
- 每名敌人每回合仍至多 3 组（`CounterPower.MaxPerEnemyPerTurn = 3`，`_used` 按攻击者计数，敌方回合开始清零）；不同敌人分别计数。一组反击内的多次攻击（风王结界 1/3/4 击）仍只计 1 组（`InvisibleAirPower.CounterHits` 不变）。
- 寸步不让仍按整次 `AttackCommand` 判定（至少一段命中阿尔托莉雅且全部命中段无实际生命伤害），额外产生 1 组请求；同样消耗每敌上限。
- 反击伤害公式、完全格挡加成、集火、风王结界、逐击 `CreatureCmd.Damage`、`AfterSideTurnEnd` 反击阶段、动画与清理均未改。

#### 2) 「决斗宣告」临时提高本回合上限 — `src/Powers/CounterPower.cs`、`src/Cards/KnightsChallengeCard.cs`
- `CounterPower` 新增 `TempMaxPerEnemyPerTurn` / `CurrentMaxPerEnemyPerTurn`：基础上限仍是 3；`TryReserve` 改用当前上限。
- 打出「决斗宣告」时：`attackerCount = 场上存活敌人数`，`SetTempMaxPerEnemyPerTurn(3 × max(1, attackerCount))`，即本回合每名敌人的反击次数上限临时 = 3 × 打出时场上存活的敌人数（2 个敌人 → 6 组/敌/回合）。
- 该临时上限持续到本回合的反击阶段结束（`CounterPhase.CleanupAsync` 清除 `TempMaxPerEnemyPerTurn`，恢复 3），不跨回合保留。
- 集火目标/阶段（基础 1、`++` 2）、`+` 的每次反击 +2 伤害、目标死亡回退等既有行为不变。
- 「决斗宣告」卡面 `LevelNote` 追加说明：「本回合中，每名敌人每回合的反击次数上限临时提高至 3×打出时场上存活的敌人数。」

#### 3) 「狮心反击」卡面补伤害数值 — `src/Cards/KnightsCounterCard.cs`
- description：`你受到敌人攻击后，会在敌方回合结束时的反击阶段发动反击。` → **`你受到敌人攻击后，会在敌方回合结束时的反击阶段发动反击，每次反击造成 {CounterDamage:diff()} 点伤害。`**
- 运行期三档卡面：基础 `每次反击造成 2 点伤害。`；`+` / `++` `每次反击造成 3 点伤害。`（`CounterDamage` 的既有强化数值 2→3→3 未改）。

#### 4) 状态输出 — `src/Testing/ArtoriaConsoleCmd.cs` / `CounterPhase.DescribePowers`
- `artoria state` / `artoria phase` 的 `ARTORIA-COUNTER_POWER` 摘要追加 `limit=<当前每敌上限>`，便于验证（基础 3，决斗宣告后 6 等）。

#### 5) 微调：CounterPower 状态悬浮说明动态显示当前上限 — `src/Powers/CounterPower.cs`
- 描述模板由写死的「每名敌人每回合最多触发 3 组反击」改为「每名敌人每回合最多触发 {MaxGroups} 组反击」。
- `AddDumbVariablesToPowerDescription` 每次生成悬浮说明时注入 `MaxGroups = CurrentMaxPerEnemyPerTurn`：基础 3；决斗宣告生效的本回合为 6（2 个敌人）、9（3 个敌人）等；阶段结束后恢复 3，与实际结算上限一致。
- `POWER_CANON`（模型基础文本）仍显示 3；`POWER_LIVE` 随当前上限变化（实测 3 → 6 → 3）。

### 二、构建与测试结果

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → **0 错误**（仅既有 MSB3539 警告）；`Artoria.dll` **473,088 字节** / SHA-256 `C2ACFD4F93E4BCCD7E9C9E1141B9A1E027060F62150F5F313609AC4EF89AB183`；隔离测试实例加载的 DLL 哈希一致。
- 新机制场景（均 `Scenario completed successfully` + 0 ERROR/Exception，隔离实例）：
  - `r13_counter_basic`（39s）：一次 5 段攻击 → `collected=3、queue=3、used=DAMP_CULTIST=3`，阶段后 3 组 × 2 伤害 → DAMP 51→45（`hits=3`）；下一回合 4 次独立攻击 → 仍只入 3 组（DAMP 45→39，第 4 次被拒）；两敌各一次多段（#0 4 段、#1 2 段）→ 分别 3 组 / 2 组（#0 40→34、#1 39→35）。
  - `r13_counter_challenge`（33s）：场上 2 敌人时打出决斗宣告 → `limit=6`；同一敌人一次 8 段攻击 → 6 组入队（`used=DAMP_CULTIST=6`，DAMP 51→39）；阶段结束 `limit` 恢复 3、集火清除；下回合 5 段攻击 → 只入 3 组（DAMP 39→33）。
  - `r13_counter_text`（26s）：三档卡面 `2 / 3 / 3` 点伤害与升级预览（`+` 预览显示绿色 `[green]3[/green]`）；决斗宣告卡面含临时上限说明（3.24 起为「3×打出时场上存活的敌人数」）与 `+` 的 2 点额外伤害句。
  - `r13_counter_live`（27s）：`artoria texts` 的 `POWER_LIVE[ARTORIA-COUNTER_POWER]` 悬浮说明依次显示「最多触发 3 组」「最多触发 6 组」「最多触发 3 组」（基础 → 决斗宣告生效、2 敌存活 → 阶段结束恢复）；同场景 state 的 `limit=6→3`。
  - `r13_verify.ps1` → **`R13_VERIFY_RESULT pass=65 fail=0`**（`r13_verify_report.txt`）。
- 文本审计：`txt_audit` 场景重跑 + 更新后的 `txt_audit_verify.ps1` → **`TXT_AUDIT_RESULT pass=89 fail=0`**（狮心反击 modelinfo 原始模板断言更新为含 `{CounterDamage:diff()}`；3.24 把 CounterPower 描述改为 `{MaxGroups}` 动态变量后 `POWER_CANON` 仍显示 3 组，89/0 通过）。
- 回归（新构建、隔离实例）：`t3_guard_unmoving`（44s）、`t4_focus`（36s）、`t5_wind`（65s）、`t7_stance`（29s）、`r4_aftermath_basic`（36s）全部 **Scenario completed successfully + 0 ERROR**（3.23 构建测试；3.24 微调只改描述模板/文本与变量注入，未改逻辑，未重跑这些回归场景）。数据核对：王之守护/寸步不让在按段计数下正常（2 段攻击→2 基础组 + 1 额外组）；集火 +2 与阶段递减正常（决斗宣告后 `limit=6`、阶段后回 3）；风王结界 1/3/4 击与每敌 3 组上限正常（第 4 组被拒）；乘势而起 4 组 12 击 DEX 1→4（额度 3）正常。旧 `t2_phase_basic` / `t3_guard_unmoving` 场景注释中「多段=1组」的预期已被本规则取代；旧 `challenge_b`/`stance_c`/`unmoving_e` 等用 `artoria hit` 直伤的 2026-12-31 场景本就不走 `AfterAttack` 反击，属历史场景。
- 未重跑 nc/gl/r7/r8/r9 全套（本轮未触及这些系统；上一提交结果见 `6.22`/`6.23`）。

### 三、文件与提交

- 源码：`src/Powers/CounterPhase.cs`、`src/Powers/CounterPower.cs`、`src/Cards/KnightsChallengeCard.cs`、`src/Cards/KnightsCounterCard.cs`、`src/Testing/ArtoriaConsoleCmd.cs`；产物 `Artoria.dll`；文档 `README.md`、`CHANGELOG.md`；仓库外测试资产 `ArtoriaTests\r13_*.txt`、`r13_verify.ps1`、`txt_audit_verify.ps1`。
- 本地提交：`aca549e`（`fix(counters): count per enemy hit, add Duel Declaration cap, show Lionheart damage`）与文档 `529988e`，均已推送 `origin/main`；3.24 微调提交号见 `git log` 与 CHANGELOG `## 3.24`。

---

## 往期任务汇报索引

历史完整实现/测试记录见 **[CHANGELOG.md](CHANGELOG.md)**；按时间从新到旧：

- ## 3.24 / ## 6.25 — 2027-01-02 微调：CounterPower 状态说明动态显示当前上限、决斗宣告卡面改为「打出时场上存活的敌人数」（本轮）
- ## 3.23 / ## 6.24 — 2027-01-02 反击次数按敌方攻击次数计算、决斗宣告临时上限、狮心反击卡面补伤害数值（上一轮）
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
