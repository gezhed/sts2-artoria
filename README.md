# 阿尔托莉雅（Saber）模组 · 任务汇报

> 《Slay the Spire 2》v0.115.0（Godot + C#/.NET 9）角色模组，模组 ID `Artoria`，依赖 BaseLib 3.4.10+。
>
> **本文件从本次起作为「每次完成任务后的汇报」**：只保留项目简介、最近一次任务汇报、以及往期任务索引。
> 历次任务的完整实现说明与实机测试记录已迁移到 **[CHANGELOG.md](CHANGELOG.md)**（原 README 全文作为更新日志，不再丢弃历史）。
> 以后每完成一次任务，先更新下方「最近一次任务汇报」，把上一期汇报移入「往期任务汇报索引」，完整细节追加到 CHANGELOG。

---

## 最近一次任务汇报：用户反馈微调——「阿瓦隆」改名与说明、狮心反击说明（2027-01-02）

**任务**：在第十二轮（名称统一 + 描述优化，提交 `b540f6c`；完整名称/描述表格见 [CHANGELOG.md `## 3.21` / `## 6.22`](CHANGELOG.md)）基础上，按用户反馈做两处文案调整。**只改本地化文本**，未改任何机制、数值、费用、稀有度、内部 ID/类名或资源文件。

### 一、本轮修改

| 对象 | 修改前 | 修改后 |
|---|---|---|
| 遗物 `AvalonRelic`（`src/Relics/AvalonRelic.cs`） | title `阿瓦隆 · 理想乡`；4 段描述（含「致命伤害先结算复活，再结算这条效果。」与动态行「当前能量：{Energy}/{MaxEnergy}」） | title **`阿瓦隆`**；`description` 为指定四条（逐字采用，换行分隔）：<br>`获得时拥有 3 点阿瓦隆能量，上限 5 点。`<br>`每次完成篝火访问，恢复 1 点能量。`<br>`每场战斗首次受到未被格挡的敌方伤害时，消耗 1 点能量，获得 12 点格挡。`<br>`每场战斗中，受到致命伤害时，若拥有至少 2 点能量，消耗 2 点能量，阻止死亡，恢复 25% 最大生命值（至少 1 点），并获得 2 点敏捷。` |
| 卡牌 `KnightsCounterCard`（`src/Cards/KnightsCounterCard.cs`，title 仍为「狮心反击」） | `获得 {Block:diff()} 点格挡。\n本场战斗中，你受到敌人攻击后，会在敌方回合结束时的反击阶段对攻击者造成 {CounterDamage:diff()} 点反击伤害。完全格挡该次攻击时，这组反击的每次攻击伤害额外增加 {FullBlockBonus:diff()} 点。\n每名敌人每回合最多触发 3 组反击。` | **`你受到敌人攻击后，会在敌方回合结束时的反击阶段发动反击。`** |

说明：

- **阿瓦隆说明**：按新文本移除了描述里的动态行「当前能量：{Energy}/{MaxEnergy}」；**当前能量/上限仍由遗物栏计数实时显示（`ArtoriaRelicCounterPatch` → `x/5`）**，`DynamicVars` 的 `Energy`/`MaxEnergy` 与 `ArtoriaRelicDescriptionPatch`（向动态描述追加 `{Energy}` 变量）保留，仅不再在描述模板中引用，功能不受影响。四项实际效果与限制（初始 3/上限 5、篝火访问 +1、首伤 -1 得 12 格挡、致命伤 ≥2 点复活回 25% 至少 1 点并 +2 敏捷）均未改。
- **狮心反击**：仅改**卡牌说明**（新句只描述触发时机）；具体反击伤害、完全格挡加成与每敌每回合 3 组上限仍保留在同名的状态（`CounterPower`）悬浮说明中，未改：`敌方回合结束后的反击阶段中，你的反击对攻击者造成 {Amount} 点伤害。{FullBlockLine}\n每名敌人每回合最多触发 3 组反击；一组反击中的多次攻击只计为 1 组。`；卡牌的数值/效果/升级/获得格挡逻辑均未改。
- 其它名称与描述沿用上一轮结果（见 CHANGELOG `## 3.21`）：Excalibur 遗物/卡牌、湖之祝福、决斗宣告、寸步不让、乘势而起、乘胜追击、剑风、领袖气质、斩击、招架等均未动。

### 二、构建与测试结果（本次微调）

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → **0 错误**（仅既有 MSB3539）；`Artoria.dll` **472,064 字节** / SHA-256 `5651483A91AC6708B9E780D16468F724C775A802576629035576F73073FC9FF0`；成品与隔离测试实例哈希一致；未动真实游戏/独立实例。
- 运行时文本审计（`ArtoriaTests\txt_audit.txt` 场景 + 本轮把上一轮内联校验固化成的 `txt_audit_verify.ps1`）：场景 `Scenario completed successfully` + 0 ERROR/Exception；**`TXT_AUDIT_RESULT pass=89 fail=0`**（`txt_audit_report.txt`）。核对要点：`RELIC[ARTORIA-AVALON_RELIC] title=[阿瓦隆]` 且四条说明逐字匹配；运行时输出不再含 `阿瓦隆 · 理想乡`/`阿瓦隆·理想乡` 与已删除的旧句；`ARTORIA-KNIGHTS_COUNTER_CARD` 卡面 `desc` 精确等于指定句；`POWER_CANON[ARTORIA-COUNTER_POWER]`（狮心反击）仍显示伤害与 3 组说明；26 张卡 title 与关键描述、Excalibur 遗物/卡牌两套文本、角色简介等仍与上一轮一致。
- 阿瓦隆机制回归（新构建、隔离实例）：`r7_avalon_priority` **PASS**（53s）、`r7_avalon_noenergy_fail` **PASS**（28s）；`r7_verify.ps1` → **`R7_VERIFY_RESULT pass=324 fail=0`**（报告 `r7_verify_report_rerun.txt`；这两个场景为本构建重跑，其余 r7 场景日志来自上一提交 `b540f6c` 的全量通过，本轮未改机制）。
- 未重跑 nc/gl/r8/r9 全套：本次只改两处描述字符串，不触及这些测试覆盖的数值/流程/断言；上一提交的完整结果保留：nc 9/9 + 179/0、gl 15/15 + 221/0、r7 24/24 + 324/0、r8 9/9 + 114/0、r9 5/5 + 47/0（`CHANGELOG.md ## 6.22`、`6.23`）。
- 测试资产（仓库外）：新增 `ArtoriaTests\txt_audit_verify.ps1`（含本次新名称/新句断言，UTF-8 BOM）；`txt_audit.log`、`txt_audit_report.txt`、`r7_avalon_*.log`、`r7_verify_report_rerun.txt` 为本轮重跑产物。

### 三、文件与提交

- 源码：`src/Relics/AvalonRelic.cs`、`src/Cards/KnightsCounterCard.cs`；产物 `Artoria.dll`；文档 `README.md`、`CHANGELOG.md`；仓库外 `ArtoriaTests\txt_audit_verify.ps1` 等测试资产。
- 本地提交：`d460429`（`feat(localization): rename Avalon relic and simplify Lionheart counter description`），**已推送 origin/main**（本地/远端一致；本行随后由文档提交更新）。

---

## 往期任务汇报索引

历史完整实现/测试记录见 **[CHANGELOG.md](CHANGELOG.md)**；按时间从新到旧：

- `## 3.22` / `## 6.23` — 2027-01-02 用户反馈微调：「阿瓦隆」改名与四条说明、狮心反击说明单句化（本轮）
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
