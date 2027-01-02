# 阿尔托莉雅（Saber）模组 · 任务汇报

> 《Slay the Spire 2》v0.115.0（Godot + C#/.NET 9）角色模组，模组 ID `Artoria`，依赖 BaseLib 3.4.10+。
>
> **本文件从本次起作为「每次完成任务后的汇报」**：只保留项目简介、最近一次任务汇报、以及往期任务索引。
> 历次任务的完整实现说明与实机测试记录已迁移到 **[CHANGELOG.md](CHANGELOG.md)**（原 README 全文作为更新日志，不再丢弃历史）。
> 以后每完成一次任务，先更新下方「最近一次任务汇报」，把上一期汇报移入「往期任务汇报索引」，完整细节追加到 CHANGELOG。

---

## 最近一次任务汇报：第三流派最后三张卡牌（3.31）（2027-01-02）

**任务**：`任务要求.md`《阿尔托莉雅第三流派最后三张卡牌》——新增 **坚守王座 / 不列颠壁垒 / 王者的决意**（含「坚守王座」必要的自定义 Power `HoldThronePower`），与「王者威仪」「骑士王的加护」「辉光铸王」配合；只实现这三张牌及必要自定义 Power，不扩展其他卡牌、不重构已有系统。

### 一、新增卡牌（三张全部实现）

| 卡牌 | 类型 | 稀有度 | 费用 | 目标 | 基础 | `+` | `++` |
|---|---|---|---|---|---|---|---|
| 坚守王座 | 能力 | 罕见 | 1 | 自己 | 每次增益牌获得 3 点格挡 | 每次触发 4 点格挡 | 每次触发 5 点格挡 |
| 不列颠壁垒 | 技能 | 普通 | 1 | 自己 | 7 点格挡；每 5 点力量额外 2 点格挡 | 基础格挡 9（阈值仍 5） | 基础 9（每 3 点力量额外 2 点格挡） |
| 王者的决意 | 技能 | 罕见 | 1 | 自己 | 抽 2 张牌；力量 ≥ 5 额外抽 1 张 | 抽 3 张（条件仍为力量 ≥ 5） | 抽 3 张（条件降为力量 ≥ 3） |

### 二、实现要点

- **坚守王座**（`src/Cards/HoldThroneCard.cs`、`src/Powers/HoldThronePower.cs`；ID `ARTORIA-HOLD_THRONE_CARD` / `ARTORIA-HOLD_THRONE_POWER`）：能力/罕见/1 费/Self；`PowerVar<HoldThronePower>` 3，`+`/`++` 各 +1。`HoldThronePower`（Buff、Counter、Amount = 每次触发格挡）复用 `KnightKingsBlessingPower` 的 `BeforeCardPlayed` 清残留 → `AfterPowerAmountChanged` 记录「本玩家牌让玩家获得 Buff Power（amount > 0；power.Owner == Owner；cardSource.Owner == Owner.Player）」→ `AfterCardPlayed` 只对实际打出的那张牌触发一次，`HashSet<CardModel>`（引用比较）按牌去重；结算走原版 `CreatureCmd.GainBlock(Owner, Amount, ValueProp.Move, null, fast: true)`。重复打出由原版 Counter/Amount 叠加（Amount 相加），每次符合条件的出牌获得当前叠加后的 Amount；一张牌多种增益（力量/敏捷/神器）只触发一次；格挡/抽牌/能量等非 Power 效果不计入；攻击牌（如王之宣言）造成伤害并给增益同样触发。
- **不列颠壁垒**（`src/Cards/BritainBulwarkCard.cs`；ID `ARTORIA-BRITAIN_BULWARK_CARD`）：技能/普通/1 费/Self；`BlockVar(7, Move)` + `StrengthThreshold` 5 + `ExtraBlock` 2；`+` Block +2（7→9）；`++` 阈值 -2（5→3），基础保持 9。OnPlay 用原版 `me.GetPowerAmount<StrengthPower>()` 读取当前力量一次（不建立持续监听、不创建自定义 Power）；`strength > 0` 时 `bonus = (strength / threshold) * 2`（整数除法向下取整，不足一个阈值或负力量为 0）；`CreatureCmd.GainBlock(me, total, DynamicVars.Block.Props, cardPlay, false)` 正常受敏捷等原版修正。核对：基础 10 力量 7+4=11；`+` 10 力量 9+4=13；`++` 9 力量 9+6=15。
- **王者的决意**（`src/Cards/KingsResolveCard.cs`；ID `ARTORIA-KINGS_RESOLVE_CARD`）：技能/罕见/1 费/Self；`Draw` 2 + `StrengthThreshold` 5；`+` Draw +1（2→3）；`++` 阈值 -2（5→3），Draw 保持 3。OnPlay 用 `me.GetPowerAmount<StrengthPower>()` 读取当前力量（不建立持续效果、不修改力量），`strength >= threshold` 时额外 +1 张；`CardPileCmd.Draw(choiceContext, draw, Owner)` 走原版抽牌规则。
- 三张牌经基类 `[Pool(typeof(ArtoriaCardPool))]` 自动入卡池（现状 42 张），未加入初始牌组；未修改「王者威仪」「骑士王的加护」「辉光铸王」、上一轮四张牌与任何既有系统；3.29 王者威仪修复与上一轮改动全部保留；未新增卡图资源，沿用原版占位卡图键（barricade / impervious / second_wind；Power 图标 afterimage_power）。

### 三、构建与静态核对

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → **0 错误**（仅既有 MSB3539）；`Artoria.dll` **513,024 字节** / SHA-256 `DBFB1C3B5C3C094EEAD7C90E9B6A62EA05E349CFAF7CE0C2D55E5EE2315D8C18`。
- 静态核对（`ilspycmd -t` 反编译新产物）：类型/稀有度/费用/目标（Power=3、Skill=2、Common=2、Uncommon=3、Self=1、ValueProp.Move=8）、变量、中文描述模板、升级分支与原版 API 调用正确；`HoldThronePower` 的 Buff(1)/Counter(1)、HashSet 去重、`GainBlock(..., ValueProp.Move, null, true)` 确认；不列颠壁垒的整数除法与 `> 0` 守卫、王者的决意的 `>= threshold` 条件确认。
- 按任务要求只做一次 Release 构建与静态核对：未运行完整 GL Verify / TXT Audit / 历史回归 / 长流程场景，未新增测试框架或大量测试脚本。

### 四、尚未解决的问题

- 无已知阻塞问题；未做实机/场景验证，留待后续统一实战。
- 已提交 `50e635c`（feat(round19)：3.30 四张牌 + 3.31 三张牌 + HoldThronePower）+ 随后 docs 提交，并推送 `origin/main`。

---

## 往期任务汇报索引

历史完整实现/测试记录见 **[CHANGELOG.md](CHANGELOG.md)**；按时间从新到旧：

- `## 3.30` / `## 6.31` — 2027-01-02 第三流派四张力量与增益牌（加冕仪式 / 湖中仙女的加护 / 不列颠的誓约 / 王之宣言）
- `## 3.29` / `## 6.30` — 2027-01-02 修复王者威仪重复打出阈值更新：只降不升、保留进度、降低后立即结算溢出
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
