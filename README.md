# 阿尔托莉雅（Saber）模组 · 任务汇报

> 《Slay the Spire 2》v0.115.0（Godot + C#/.NET 9）角色模组，模组 ID `Artoria`，依赖 BaseLib 3.4.10+。
>
> **本文件从本次起作为「每次完成任务后的汇报」**：只保留项目简介、最近一次任务汇报、以及往期任务索引。
> 历次任务的完整实现说明与实机测试记录已迁移到 **[CHANGELOG.md](CHANGELOG.md)**（原 README 全文作为更新日志，不再丢弃历史）。
> 以后每完成一次任务，先更新下方「最近一次任务汇报」，把上一期汇报移入「往期任务汇报索引」，完整细节追加到 CHANGELOG。

---

## 最近一次任务汇报：Excalibur 宝具演出视觉修复（3.32）（2027-01-02）

**任务**：`任务要求.md`《检查并修复阿尔托莉雅模组 Excalibur 宝具演出中的两个视觉问题》——黑色矩形背景铺满窗口、宝具前半段人物与剑气/圣剑特效位置修正；只处理宝具表现层（`src/Anim/NobleTheater.cs`、`src/Anim/SaberSpine.cs`，`ArtoriaAnim.cs` 未改），不改任何卡牌、伤害、辉光、能量及其他战斗机制。

### 一、对照实验与根因

- **背景（问题一）**：旧实现把 `DrawRect(1280×720)` 的 Node2D 当 `_stage` 子节点，跟 `_stage.Scale=(-k,k)`/`Position` 一起镜像缩放，依赖 16:9 逻辑视口(1920×1080)才恰好铺满；视口尺寸/比例变化就会出现固定 1280×720 黑色矩形。实测（`NOBLE-DIAG`）：1600×900 与 1280×720 真实窗口下逻辑视口均为 1920×1080（ContentScale Size 1920×1080 / CanvasItems / Keep / factor 1），`windowPx` 分别为 1600×900 与 1280×720；CanvasTransform 与 CanvasLayer.GetFinalTransform 均为单位阵；stage=`Scale(-1.5,1.5), Position(1920,0)`。
- **人物与特效错位（问题二）**：`np.geom` 的相机参数 `(X,Y,Z,F)` 是给**旧 Spine 骨架 + 原始 NP_actor**标定的（参考模组 UnityMeshStage：`Actor.Position=(X,Y)`、`Actor.Scale=(-1,1)*(F/Z)`）。新 Atlas 骨架（100100，Unity 转换 Spine 4.2.40）单位/原点/姿态与旧库完全不同，再乘 `ActorScaleFactor=2.0` 后：5s 特写时 `cam=(-343,2572,0.604,3.091)`、Actor 被放大到 10.24 倍并放到画外；8.5s 落在右下角与中部偏左的光效分离。
- **对照实验**（临时环境变量 `ARTORIA_NOBLE_LEGACY_ACTOR=1`，已删除；日志与截图见 `D:\AI\work\ArtoriaTests\noble_visual_fix_report.md`）：旧 Spine NP_actor 与原始特效对齐（0.5s 站姿、5s 特写脸+圣剑、8.5s 举剑站在法阵上、9.1s 后 Actor 隐藏由网格接管）→ 结论是新旧骨架坐标体系不兼容，不是靠平移/缩放能掩盖的问题。

### 二、修复（最小改动）

- `NobleTheater.cs`：背景改为 `_layer` 直接子节点 `ColorRect`（锚点 0/1 + Offsets 0 铺满视口，`MouseFilter=Ignore`、`FocusMode=None`，先于 `_stage` 加入），不随 `_stage` 镜像/缩放、不硬编码 1920×1080；`Render` 里仍保留 `Release()` 幂等释放/计数。
- `NobleTheater.cs`：宝具 Actor 固定改回**旧 Spine 骨架 + 原始 NP_actor**（整段 17.5s 轨道按 `showTime` `SetTrackTime` 对齐；`Position=(X,Y)`、`Scale=(-s,s)`、`s=F/Z`，删除 `ActorScaleFactor=2.0` 与 Atlas ActorClips 分支；`time < 9.0667` 才显示 Actor，之后由 np.geom 网格接管）。
- `SaberSpine.cs`：新增 `LegacySkeletonDataForStage()`（独立加载旧库 `assets/saber/spine/saber`）；**战斗立绘仍用新 Atlas，不受影响**（`_usingAtlas`/`SkeletonData`/`Attach` 未改）。
- 未改：np.geom 的顶点/材质/时间线/渲染顺序（`ApplyFrame` 原样）、`ArtoriaAnim.cs` 的 12.2s 命中 / 17.5s 结束与暂停/中断/死亡/释放逻辑、任何卡牌与战斗机制。新增只读诊断 `NOBLE-DIAG`（仅 `ARTORIA_ANIM_TRACE=1`）。

### 三、构建与实机验证

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → **0 错误**（仅既有 MSB3539）；`Artoria.dll` **515,584 字节** / SHA-256 `144359DC88A91930B21B2980F86887F3A689AA33FC1911FA86A1A6D02FA3F0C2`。
- **1600×900 真实窗口（Normal，`noble_fix_1600`）**：Scenario completed successfully、0 ERROR；`winSize=(1600,900)`；`show=12.2` 命中（`NOBLE-HITPOINT reached=True` 与 `onHit` 同 ms）；`NOBLE-COMPLETE reachedEnd=True show=17.513`；同 ms `RELEASED active=0`、`RESTORE sabreVisible=1`、`END completed=True`；结束 `noble=False/nobleActive=0`；截图见 `noble_fix_1600_real_shots\`（0.5s 全黑背景铺满 1600×900 + 站姿、5s 特写、8.5s 举剑/光效、9.1s 后 actorVis=0、奖励屏正常）。
- **1280×720 真实窗口（Normal，`noble_fix_1280`）**：Scenario completed successfully、0 ERROR；`winSize=(1280,720)`；`NOBLE-HITPOINT show=12.209` 与 onHit 同 ms；`NOBLE-COMPLETE show=17.503`；`RELEASED active=0`、`RESTORE sabreVisible=1`、`END completed=True`；`t=9.104` 时 `actorVis=0`；截图 `noble_fix_1280_shots\`（实际 1280×720 像素，背景铺满整幅、5s 特写、8.9s 举剑法阵、9.1s 后网格接管无重复人物）。
- 说明：`run-artoria-scenario.ps1 -Resolution` 会被隔离实例 settings.save 的 `window_size` 覆盖；真分辨率验证通过备份并修改隔离 settings 的 `window_size`（1600×900 / 1280×720）后重跑，验证完已恢复 2560×1361（`settings_backup\`）。
- 既有行为回归（均 0 ERROR）：`r8_win_noble_survive`（Fast：12.24 命中 / 17.507 结束 / 释放 / sabre 恢复 / UI 无残留）；`r8_win_noble_kill`（Fast：敌人全灭 → 结束 → NRewardsScreen → 地图）；`noble_interrupt`（宝具 1.5s 后普通 `Attack/Idle/ArtoriaSpell/ArtoriaSpell02` 被吞，仍 `reachedEnd=True`、`END completed=True`）；`r9_shop_noble_fault`（渲染异常 → 同 ms `RELEASED active=0` → `interrupted=True` → `RESTORE` → 之后奖励屏/商店正常）。
- 完整报告：`D:\AI\work\ArtoriaTests\noble_visual_fix_report.md`。

### 四、说明与遗留

- 宝具 0–9.07s 角色动作为旧库原始 NP_actor（4 个姿态快照，与参考模组 UnityMeshStage 一致），不是新 Atlas 的 treasureArms 骨骼动画；这是与 np.geom 特效对齐的原始配套。
- 10–16.5s 网格阶段画面明暗/内容由 np.geom 原始数据决定（17.0–17.5s parts=0 收尾黑场），未改网格。
- 暂停未做专项实机（ScenarioRunner 无 pause 命令；演出时钟/暂停判断代码未改）；玩家在宝具中死亡的专项场景未单独构造（`ArtoriaDeathPatch`/`NotifyExternalTrigger`/`NobleStillValid`/`CanSettleNoble` 未改；`r8_win_noble_kill` 覆盖敌人全灭后战斗结束）。
- 已提交 `69075b9`（feat(round20)）+ 随后 docs 提交并推送 `origin/main`。

---

## 往期任务汇报索引

历史完整实现/测试记录见 **[CHANGELOG.md](CHANGELOG.md)**；按时间从新到旧：

- `## 3.31` / `## 6.32` — 2027-01-02 第三流派最后三张卡牌（坚守王座 / 不列颠壁垒 / 王者的决意 + HoldThronePower）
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
