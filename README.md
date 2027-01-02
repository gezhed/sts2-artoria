# 阿尔托莉雅（Saber）模组 · 任务汇报

> 《Slay the Spire 2》v0.115.0（Godot + C#/.NET 9）角色模组，模组 ID `Artoria`，依赖 BaseLib 3.4.10+。
>
> **本文件从本次起作为「每次完成任务后的汇报」**：只保留项目简介、最近一次任务汇报、以及往期任务索引。
> 历次任务的完整实现说明与实机测试记录已迁移到 **[CHANGELOG.md](CHANGELOG.md)**（原 README 全文作为更新日志，不再丢弃历史）。
> 以后每完成一次任务，先更新下方「最近一次任务汇报」，把上一期汇报移入「往期任务汇报索引」，完整细节追加到 CHANGELOG。

---

## 最近一次任务汇报：修复「王者威仪」重复打出的阈值更新（3.29）（2027-01-02）

**任务**：局部修复 `RoyalMajestyCard` / `RoyalMajestyPower`：重复打出王者威仪时只允许降低当前生效阈值（不能提高），保留累计进度，并在降低后立即结算已达/超过新阈值的进度；不改其他牌与前两个流派。上一轮 3.28 为三张核心牌新增（`## 3.28` / `## 6.29`）。

### 一、修改

- `src/Powers/RoyalMajestyPower.cs`：新增 `TryLowerThresholdAsync(choiceContext, newThreshold)`（只降不升：`newThreshold >= Threshold` 时直接返回 false；否则 `SetAmount(newThreshold)` 原地更新 Amount 并 `await SettleAsync(choiceContext)`）。`SetAmount` 为原版接口，会触发 `DisplayAmountChanged` / `InvokePowerModified`，悬浮描述 `{Threshold}` 随 Amount 同步刷新；不删除/不重新施加 Power、不触发 `AfterApplied`、`_progress` 完整保留。抽取 `SettleAsync`：`while (_progress >= threshold) { _progress -= threshold; gained++; }` 后一次性 `PowerCmd.Apply<StrengthPower>(..., cardSource: null)`；`AfterPowerAmountChanged` 复用同一结算。
- `src/Cards/RoyalMajestyCard.cs`：OnPlay 取 `FirstOrDefault()`；已有 `RoyalMajestyPower` 时调用 `existing.TryLowerThresholdAsync(choiceContext, threshold)`（不再直接跳过），无则维持原 `PowerCmd.Apply<RoyalMajestyPower>`。`++` 的「打出时额外获得 1 点力量」保持独立结算，即使阈值已为 6 也照常给予。首次打出行为不变。
- 其他文件未改（KnightKingsBlessingCard/Power、GlowForgeCard 及前两个流派不变）。

### 二、口径与静态核对

- 阈值表（`new < cur ? new : cur`）：8+8→8、8+7→7、8+6→6、7+8→7、7+6→6、6+8→6、6+7→6（静态推演通过）。
- 进度溢出：阈值降为 6 时，进度 7 → 力量 +1、余 1；进度 13 → 力量 +2、余 1；达到阈值（如 7→阈值 7）同样按新阈值结算并余 0；后续辉光继续从余数累计。
- 反编译产物核对：`TryLowerThresholdAsync`、`SettleAsync`、`SetAmount(newThreshold, false)`、`while (_progress >= threshold)`、`cardSource: null` 的 `StrengthPower` 均存在；`AfterApplied` 只在首次施加时重置 `_progress`。

### 三、构建与文件

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → **0 错误**（仅既有 MSB3539）；`Artoria.dll` **501,248 字节** / SHA-256 `75F6E4C345681244E3BD22BB3578852EFC46B77C82B333B6805DFB6CCEA2E86A`。
- 按任务要求只做一次 Release 构建与静态核对；未运行完整 GL Verify / TXT Audit / 历史回归 / 长流程场景，未新增测试框架。
- 源码：`src/Powers/RoyalMajestyPower.cs`、`src/Cards/RoyalMajestyCard.cs`；产物 `Artoria.dll`；文档 `README.md`、`CHANGELOG.md`、`交接文档.md`。
- 提交：`ff4f831`（fix(round18)：王者威仪重复打出阈值更新）+ 随后一条 docs 提交（记录提交号）；已推送 `origin/main`。

---

## 往期任务汇报索引

历史完整实现/测试记录见 **[CHANGELOG.md](CHANGELOG.md)**；按时间从新到旧：

- `## 3.29` / `## 6.30` — 2027-01-02 修复王者威仪重复打出阈值更新：只降不升、保留进度、降低后立即结算溢出（上一轮）
- `## 3.28` / `## 6.29` — 2027-01-02 第三流派三张核心牌（王者威仪 / 骑士王的加护 / 辉光铸王；新增 3 卡 + 2 Power，构建与静态核对通过）
- `## 3.27` / `## 6.28` — 2027-01-02 龙之炉心三张能量转换牌改名（微燃 / 炽燃 / 炉心过载）
- `## 3.26` / `## 6.27` — 2027-01-02 高速多动流第二批三张新卡（风王连舞 / 破阵突击 / 骑士的从容）、共用出牌统计 `PlayedEarlierThisTurn`、`artoria hist`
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
