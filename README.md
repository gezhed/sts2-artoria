# 阿尔托莉雅（Saber）模组 · 任务汇报

> 《Slay the Spire 2》v0.115.0（Godot + C#/.NET 9）角色模组，模组 ID `Artoria`，依赖 BaseLib 3.4.10+。
>
> **本文件从本次起作为「每次完成任务后的汇报」**：只保留项目简介、最近一次任务汇报、以及往期任务索引。
> 历次任务的完整实现说明与实机测试记录已迁移到 **[CHANGELOG.md](CHANGELOG.md)**（原 README 全文作为更新日志，不再丢弃历史）。
> 以后每完成一次任务，先更新下方「最近一次任务汇报」，把上一期汇报移入「往期任务汇报索引」，完整细节追加到 CHANGELOG。

---

## 最近一次任务汇报：龙之炉心三张能量转换牌改名（微燃 / 炽燃 / 炉心过载）（2027-01-02）

**任务**：按用户要求将「龙之炉心」卡牌提供的三种能量转换牌分别改名为「微燃」「炽燃」「炉心过载」，并提交 GitHub。本轮只改显示名称（title），不改内部 ID、类名、文件名、效果、数值、稀有度、描述、卡池或存档标识。上一轮为 3.26（`## 3.26` / `## 6.27`）。

### 一、本轮修改

- **微燃**（`src/Cards/EnergyConvertSmallCard.cs`；ID `ARTORIA-ENERGY_CONVERT_SMALL_CARD`）：Localization title `小型转换牌` → `微燃`。能量转换牌 · 小；0 费技能 / Token / 消耗；消耗 2 点辉光，获得 1 点能量。由「龙之炉心」三选一生成，不进入永久牌组。
- **炽燃**（`src/Cards/EnergyConvertMediumCard.cs`；ID `ARTORIA-ENERGY_CONVERT_MEDIUM_CARD`）：Localization title `中型转换牌` → `炽燃`。0 费技能 / Token / 消耗；消耗 9 点辉光，获得 3 点能量。
- **炉心过载**（`src/Cards/EnergyConvertLargeCard.cs`；ID `ARTORIA-ENERGY_CONVERT_LARGE_CARD`）：Localization title `大型转换牌` → `炉心过载`。0 费技能 / Token / 消耗；消耗全部辉光，每消耗 3 点辉光获得 1 点能量（向下取整）。
- `src/Cards/DragonHeartCard.cs`：仅更新注释中的候选牌名称（`微燃 / 炽燃 / 炉心过载`）；候选顺序、卡牌引用、选择逻辑与描述不变。
- 未改：内部模型 ID / 类名 / 文件名 / 卡图 key / 稀有度（Token）/ 0 费 / 消耗属性 / 效果数值 / 描述模板 / 卡池 / 存档标识；也未改「先吃饭吧」的寿司 / 饭团 / 茶泡饭。

### 二、构建与测试结果

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → **0 错误**（仅既有 MSB3539 警告）；`Artoria.dll` **493,568 字节** / SHA-256 `357DB47A12A765871BD1D97972D8396CE6B9CFF80AF39A1E58AB6EC2B10E32AB`。
- 重跑受影响的 3 个场景（隔离实例，全部 `Scenario completed successfully` + `ERROR/Exception lines: 0`，`r16_rename_run_summary.txt`）：`gl_models`（17s）、`gl_core`（35s）、`txt_audit`（18s）。
- 同步更新并运行验证脚本：`gl_verify.ps1`（三张卡标题映射、`pickOptions` 选项串、三张卡 `ARTORIA_DESC` 标题断言）→ **`GL_VERIFY_RESULT pass=221 fail=0`**；`txt_audit_verify.ps1`（三张卡 title 期望）→ **`TXT_AUDIT_RESULT pass=112 fail=0`**。
- 实测确认：`artoria modelinfo` 标题为 `微燃` / `炽燃` / `炉心过载`；`gl_core` 选牌屏选项与 `artoria desc`、`state` 中标题为新名；三张卡描述、类型（Skill/Token/0 费/Exhaust）、消耗/获得数值与内部 ID 不变；`gl_models` 中龙之炉心及寿司/饭团/茶泡饭名称、`txt_audit` 其余 32 张卡断言均通过。
- 未重跑其余场景（本轮仅改显示名称，未改逻辑；`gl_verify` 其余场景读旧日志）：`r15_*`、`r14_*`、`r9_*`、`r13_*`、`nc_*`、`r7_*`、`r8_*`、`gl_smoke`/`gl_newbattle`/`gl_limits`/`gl_zero` 等沿用历史结果。

### 三、文件与提交

- 源码：`src/Cards/EnergyConvertSmallCard.cs`、`src/Cards/EnergyConvertMediumCard.cs`、`src/Cards/EnergyConvertLargeCard.cs`（title）；`src/Cards/DragonHeartCard.cs`（注释）；产物 `Artoria.dll`；文档 `README.md`、`CHANGELOG.md`、`交接文档.md`。
- 仓库外测试资产：`gl_verify.ps1`、`txt_audit_verify.ps1`、重跑日志（`gl_models.log`、`gl_core.log`、`txt_audit.log`）、`r16_rename_run_summary.txt`。
- 提交：`4c0d116`（feat(cards)：龙之炉心三张能量转换牌改名 微燃/炽燃/炉心过载 + 构建产物与文档）与随后一条 docs 提交（记录提交号）；已推送到 `origin/main`。

---

## 往期任务汇报索引

历史完整实现/测试记录见 **[CHANGELOG.md](CHANGELOG.md)**；按时间从新到旧：

- `## 3.26` / `## 6.27` — 2027-01-02 高速多动流第二批三张新卡（风王连舞 / 破阵突击 / 骑士的从容）、共用出牌统计 `PlayedEarlierThisTurn`、`artoria hist`（上一轮）
- `## 3.25` / `## 6.26` — 2027-01-02 高速多动流三张新卡（王之步调/星之引导/辉光回响）、Excalibur 强化修复、初始牌组与遗物「人理的守护者」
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
