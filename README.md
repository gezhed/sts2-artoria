# 阿尔托莉雅（Saber）模组 · 任务汇报

> 《Slay the Spire 2》v0.115.0（Godot + C#/.NET 9）角色模组，模组 ID `Artoria`，依赖 BaseLib 3.4.10+。
>
> **本文件从本次起作为「每次完成任务后的汇报」**：只保留项目简介、最近一次任务汇报、以及往期任务索引。
> 历次任务的完整实现说明与实机测试记录已迁移到 **[CHANGELOG.md](CHANGELOG.md)**（原 README 全文作为更新日志，不再丢弃历史）。
> 以后每完成一次任务，先更新下方「最近一次任务汇报」，把上一期汇报移入「往期任务汇报索引」，完整细节追加到 CHANGELOG。

---

## 最近一次任务汇报：高速多动流第二批三张新卡（风王连舞 / 破阵突击 / 骑士的从容）（2027-01-02）

**任务**：按 `任务要求.md`（《阿尔托莉雅高速多动流第二批三张卡牌》）直接实施：只新增风王连舞 / 破阵突击 / 骑士的从容及必要配套逻辑、测试与文档；不重做上一轮的王之步调、星之引导、辉光回响、Excalibur、初始牌组和遗物。上一轮为 3.25（`## 3.25` / `## 6.26`）。

### 一、本轮修改

#### 1) 三张新卡
- **风王连舞**（`src/Cards/WindKingDanceCard.cs`；ID `ARTORIA-WIND_KING_DANCE_CARD`）：攻击 / 罕见 / 1 费 / 目标一名敌人 / 不消耗。基础 3 次 3 点伤害；`+` 每次 4 点；`++` 每次 4 点、不追加其他效果。DynamicVars `Damage`=3（Move）、`HitCount`=3；`+` 只把 `Damage` +1。一次 `AttackCommand.WithHitCount(3)`（原版多段）：三次独立伤害、正常吃力量/易伤、目标死亡后原版循环自动停止；整张牌只产生 1 次 CardPlay、1 次 `AfterAttack`（魔力放出按既有规则只 +1 临时力量，不手动触发）；不生成牌、不消耗/不获得辉光。动画用 `ArtoriaAnim.PerformAttackAsync`（普通攻击 attack_b），命中帧结算多段。
- **破阵突击**（`src/Cards/BreakthroughAssaultCard.cs`；ID `ARTORIA-BREAKTHROUGH_ASSAULT_CARD`）：攻击 / 罕见 / 1 费 / 目标一名敌人 / 不消耗。造成 7 点伤害；若本回合此前已打出至少 4 张牌，对目标施加 2 层虚弱（原版 `WeakPower`）。`+` 伤害 10（虚弱仍 2）；`++` 伤害 10、虚弱 3。先结算攻击，再对仍然存活的目标施加虚弱。
- **骑士的从容**（`src/Cards/KnightsComposureCard.cs`；ID `ARTORIA-KNIGHTS_COMPOSURE_CARD`）：技能 / 罕见 / 1 费 / 目标自己 / 不消耗。获得 6 点格挡；若本回合此前已打出至少 3 张牌，抽 1 张牌。`+` 格挡 9（阈值仍 3）；`++` 格挡 9、阈值 2。格挡走原版 `CreatureCmd.GainBlock`（`BlockVar`，Move），抽牌走原版 `CardPileCmd.Draw`（遵守洗牌/手牌上限/抽牌堆不足规则）。
- **共用出牌统计**：`ArtoriaCard.PlayedEarlierThisTurn(ICombatState, CardPlay)` —— 读原版 `CombatManager.Instance.History.CardPlaysStarted`：`e.HappenedThisTurn(combatState) && e.CardPlay.Player == Owner && !ReferenceEquals(e.CardPlay, cardPlay)`；只数本回合、本玩家、实际开始的 CardPlay，排除当前这张牌自身；攻击/技能/能力/0 费/生成牌都计；不跨回合、不因多段或钩子重复。星之引导改为复用同一方法（行为不变）。
- **注册/获取**：三张牌均继承 `ArtoriaCard`，自动进入 `ArtoriaCardPool`（`ARTORIA_POOLS all=32 unlocked=32`，均为 Uncommon）；不进初始牌组；无 Exhaust/Retain 等额外关键词；不改动其他卡牌的稀有度/数值/获取方式。卡图为原版铁甲占位键 `twin_strike` / `uppercut` / `impervious`。

#### 2) 测试辅助
- `src/Testing/ArtoriaConsoleCmd.cs`（DebugOnly，只读）：新增 `artoria hist` —— 当前回合原版战斗历史摘要（`plays` / `attacks` 每次 AttackCommand 的 `results` 段数与 `unblocked` 列表 / 逐次 `damages` / `blocks`），用于证明风王连舞三段是三个独立 DamageResult 且只计一次出牌。

### 二、构建与测试结果

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → **0 错误**（仅既有 MSB3539 警告）；`Artoria.dll` **493,568 字节** / SHA-256 `C888FDE711A28D95C09B6238A162A27889791418592E3E0C2BA35E685FB34AEA`。
- 新增 20 个场景（隔离实例 `ArtoriaTests\isolated`，全部 `Scenario completed successfully` + `ERROR/Exception lines: 0`）：`r15_smoke`、`r15_text`、`r15_wind_dance_base`/`upgrade`/`death`/`strength`/`vulnerable`/`manaburst`、`r15_breakthrough_base`/`plus`/`pp`/`turn`/`count`、`r15_composure_base`/`edges`/`plus`/`pp`、`r15_combo_cadence_echo`/`combo_star_gale`/`combo_manaburst_all`；`r15_verify.ps1` → **`R15_VERIFY_RESULT pass=172 fail=0`**（`r15_verify_report.txt`）。
  - 风王连舞：基础 `plays=1[ARTORIA-WIND_KING_DANCE_CARD]`、`attacks=1[IRONCLAD:results=3:unblocked=[3,3,3]]`、3 条独立 `DamageReceived`（40→31）；`+` / `++` 均 `results=3:unblocked=[4,4,4]`（两档每次 4 点，各消耗 1 费、无关键词、不抽牌不生成牌）；目标 4 血时 `results=2:unblocked=[3,1]`（第三段在目标死亡后未结算，目标移除、另一敌 51 不变、无异常）；力量 +2 → `[5,5,5]`；易伤 → `[4,4,4]`；魔力放出后首张仍 `[3,3,3]` 且 `STRENGTH_POWER:1`/`ARTORIA-MANA_BURST_STRENGTH_POWER:1`，第二张 `[4,4,4]` 后为 2（一次 AttackCommand 只触发一次 `AfterAttack`，不重复）。
  - 破阵突击：此前 0 → 7 伤（40→33）无虚弱；此前 3 → 7 伤（33→26）无虚弱（自身不计）；此前 4 → 7 伤（26→19）+ 虚弱 2；此前 5 → 7 伤（19→12）+ 虚弱叠到 4；`+` 此前 4 → 10 伤（40→30）+ 虚弱 2；`++` 此前 4 → 10 伤（40→30）+ 虚弱 3；跨回合：上回合打出 4 张防御，下回合打出破阵突击 → 7 伤无虚弱；混合计数：0 费技能（魔力放出）+ 攻击（斩击）+ 技能（招架）+ 能力（原版 Inflame）4 张 → 破阵突击施加虚弱 2（攻 6+10 两次 AttackCommand）。
  - 骑士的从容：此前 0/2 不抽牌（此前 2 时若把自身算进去就会抽，实际 hand 9→7、draw 5 不变）；此前 4/5/6 各抽 1（draw 5→4→3→2、hand 9/6/7/8，格挡 6/11/17/22/28/34/40）；抽牌堆空：5 张 Shrug It Off 把 draw 抽到 0（discard 5）→ 骑士的从容抽牌触发原版洗 6 张弃牌堆并抽 1（draw 5）；手牌满 10 时打出一张后抽 1 回到 10，从未超过上限；`+` 格挡 9 且阈值仍 3（此前 2 不抽、此前 4 抽 1）；`++` 格挡 9、此前 0/1 不抽、此前 2/4 抽 1。
  - 组合：三张新牌各只算 1 次出牌（王之步调 `played` 0→1→2→3→4；辉光回响 0→1→2→3，仅第 3 张后额外 +1 辉光；人理的守护者按既有规则：王之步调/辉光回响各 +3、风王连舞 +1、破阵突击 +1、骑士的从容 +2，累计辉光 0→3→6→7→8→11；hist 仅 5 条 CardPlay、2 次 AttackCommand）；星之加护下三张新牌费用 0、各获得魂缚并在结算后进入消耗堆（`aff=BOUND:1`）、剑风对风王连舞三段只触发一次 +2 格挡（`blocks=1[IRONCLAD:2]`；骑士的从容 6+2）；下回合开始时 4 张（剑风 + 三张新牌）回抽牌堆顶并清魂缚（hand 5、draw 3、exhaust 0、`aff=-`）；魔力放出下风王连舞一次临时力量、破阵突击一次、骑士的从容（非攻击）不触发。
- 既有测试更新并重跑（新构建）：`txt_audit`（32 张卡 modelinfo，新增 3 张卡标题/模板断言、卡池断言由 29→32）→ **`TXT_AUDIT_RESULT pass=112 fail=0`**；`gl_models` + `gl_verify`（`all=29`→`all=32`）→ **`GL_VERIFY_RESULT pass=221 fail=0`**；`r9_pools_diag` + `r9_verify`（`all=29`→`all=32`）→ **`R9_VERIFY_RESULT pass=47 fail=0`**；`r14_smoke`/`r14_text`/`r14_guidance_base`/`r14_guidance_plus`/`r14_guidance_pp`/`r14_guidance_edges`（星之引导改为复用 `PlayedEarlierThisTurn` 的行为回归）+ `r14_verify.ps1` → **`R14_VERIFY_RESULT pass=132 fail=0`**。
- 未重跑（本轮未改其逻辑，沿用历史结果）：`nc_verify`（9 场景）、`r7`（24 场景）、`r8`（9 场景）、`r13_counter_basic/challenge/text/live`、`t2/t3/t4/t5/t7/r4_*`、`gl_core`、`r14_cadence/echo/echo_relic/excalibur_*` 等；`gl_verify`/`r9_verify`/`r14_verify` 其余场景读旧日志。
- 首次运行 `r15_verify.ps1` 的 45 条失败为校验脚本自身缺陷（`piles{...}` 正则被卡牌字段 `kw={}` 的 `}` 提前截断；两处状态索引笔误），修正校验脚本后 172/0；场景日志本身全部成功、无产品缺陷。

### 三、文件与提交

- 源码新增：`src/Cards/WindKingDanceCard.cs`、`src/Cards/BreakthroughAssaultCard.cs`、`src/Cards/KnightsComposureCard.cs`；修改：`src/Cards/ArtoriaCard.cs`（新增 `PlayedEarlierThisTurn`）、`src/Cards/StarGuidanceCard.cs`（改为复用 helper，逻辑等价）、`src/Testing/ArtoriaConsoleCmd.cs`（`artoria hist`）；产物 `Artoria.dll`；文档 `README.md`、`CHANGELOG.md`、`交接文档.md`。
- 仓库外测试资产：`ArtoriaTests\r15_*.txt`（20 场景）、`r15_verify.ps1`、`r15_verify_report.txt`、`r15_run_summary.txt`、`r15_rerun_existing_summary.txt`；更新的 `txt_audit.txt`、`txt_audit_verify.ps1`、`gl_verify.ps1`、`r9_verify.ps1`。
- 提交：本轮 `feat(round15)` 提交（三张新卡 + 共用本回合此前出牌统计 + `artoria hist` + 文档与构建产物；提交号见 `git log`，随后有一条 docs 提交记录该提交号）；本地 `main`，**未推送 `origin/main`**（用户要求时推送）。

---

## 往期任务汇报索引

历史完整实现/测试记录见 **[CHANGELOG.md](CHANGELOG.md)**；按时间从新到旧：

- `## 3.25` / `## 6.26` — 2027-01-02 高速多动流三张新卡（王之步调/星之引导/辉光回响）、Excalibur 强化修复、初始牌组与遗物「人理的守护者」（上一轮）
- ## 3.24 / ## 6.25 — 2027-01-02 微调：CounterPower 状态说明动态显示当前上限、决斗宣告卡面改为「打出时场上存活的敌人数」
- `## 3.23` / `## 6.24` — 2027-01-02 反击次数按敌方攻击次数计算、决斗宣告临时上限、狮心反击卡面补伤害数值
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
