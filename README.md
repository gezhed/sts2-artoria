# 阿尔托莉雅（Saber）模组 · 任务汇报

> 《Slay the Spire 2》v0.115.0（Godot + C#/.NET 9）角色模组，模组 ID `Artoria`，依赖 BaseLib 3.4.10+。
>
> **本文件从本次起作为「每次完成任务后的汇报」**：只保留项目简介、最近一次任务汇报、以及往期任务索引。
> 历次任务的完整实现说明与实机测试记录已迁移到 **[CHANGELOG.md](CHANGELOG.md)**（原 README 全文作为更新日志，不再丢弃历史）。
> 以后每完成一次任务，先更新下方「最近一次任务汇报」，把上一期汇报移入「往期任务汇报索引」，完整细节追加到 CHANGELOG。

---

## 最近一次任务汇报：商店黑屏根因修复 + 宝具舞台释放计数修复 + UI 树诊断（2027-01-02）

**任务**：针对「进入商店后黑屏，音乐/光标正常，点击商人与前进按钮无反应」做只读排查并完成修复：检查全局输入拦截、Modal/Overlay 状态、原版 ShopRoom 初始化、NobleTheater 生命周期；扩展诊断；最小修复并回归。未改游戏本体，未清空全局 OverlayStack / ModalContainer，未跳过商店初始化。完整细节见 [CHANGELOG.md `## 3.19` / `## 6.20`](CHANGELOG.md)。

### 一、最可能的故障节点 / 调用链（运行日志 + 源码证实）

1. **商店黑屏的直接根因（已证实）**：原版 `MerchantRoom.EnterInternal` → `MerchantSynchronizer.OnMerchantEntered()` 生成正常商店库存 → `MerchantInventory.CreateForNormalMerchant` → `MerchantInventory.Setup()` → 依次 `MerchantCardEntry.Populate()` → `CardFactory.CreateForMerchant(player, options, blacklist, CardType.Attack)`。
   原版每个商店要 5 张彩色角色卡：`Attack×2、Skill×2、Power×1`（`MerchantInventory._coloredCardTypes`），并用 `blacklist` 避免同店重复。
   Artoria 卡池 18 张卡里「非 Basic、非 Token、可售卖」的 Attack 只有 1 张——破绽追击（`ARTORIA-OPPORTUNITY_PURSUIT_CARD`，Uncommon，池中确认存在且可解锁，见 `artoria pools`）。第 1 个 Attack 槽生成成功并被加入 blacklist → 第 2 个 Attack 槽再按类型/稀有度找不到任何候选 → 原版 `CardFactory.CreateForMerchant` 抛 `InvalidOperationException: Can't generate valid rarity for merchant card type Attack with card options: …`（异常列表里恰好缺 `OPPORTUNITY_PURSUIT_CARD` 且已去掉两张 Basic；即被第 1 个 Attack 槽用掉）。
   该异常发生在 `NRun.Instance.SetCurrentRoom(NStandardMerchantRoom.Create(...))` **之前**，`MerchantRoom.EnterInternal` 中断：`RunState.CurrentRoom` 已是 `MerchantRoom`，但房间 UI 没有创建（`NMerchantRoom.Instance == null`、场景树里没有任何 `NMerchantRoom`/`NStandardMerchantRoom` 节点）→ 画面黑/空、无商人按钮/前进按钮可点；音乐与光标正常。
   证据：修复前 `r9_shop_normal` 首次运行（旧场景日志被后续覆盖，异常原文已存档于交接文档/本文件）`ENTER-SHOP-ERROR InvalidOperationException: Can't generate valid rarity for merchant card type Attack with card options: CARD.ARTORIA-COUNTER_AFTERMATH_CARD,…,CARD.ARTORIA-UNMOVING_CARD`；`ARTORIA_UI room=MerchantRoom … shopPresent=0`；`uiscene` 中 `ARTORIA_UISCENE_SHOP present=0`。修复后（`r9_shop_direct` / `r9_shop_headless` / `r9_shop_noble_fault`）：`room=MerchantRoom` 且 `shopPresent=1`，`NStandardMerchantRoom`、`NProceedButton`、`NMerchantButton`、`NMerchantInventory` 均在树可见，`proceedEnabled=1`、`merchetEnabled=1`、`shopInvOpen=0`、`invEntries=14`；窗口截图 `r9_shop_direct` 可见正常商店（另 `r9_shop_normal` 截图显示打开库存态：两张破绽追击、其他卡/遗物/药水/删牌共 14 槽）。`ENTER-SHOP done room=MerchantRoom shopUi=1`（godot.log）。
2. **NobleTheater.Render 异常分支缺陷（源码证实，属独立真实缺陷，已修）**：`NobleTheater` 的 `CanvasLayer(Layer=86)` 挂在 `SceneTree.Root` 下（不随房间/战斗场景销毁）。旧 `Render()` 的 catch 直接 `_disposed = true; _layer.QueueFree();`：没有 `Visible=false`、没有 `RemoveChild`、没有递减 `_activeCount`；之后 `Dispose()` 因 `_disposed` 已为 true 直接 return，既不再释放、也不减计数。于是若渲染异常，静态 `ActiveCount` 与实际树节点可能不一致，且节点只依赖帧末 QueueFree。此路径与商店库存异常是两个独立缺陷；修复后通过 DebugOnly 故障注入复现并验证：`NOBLE-THEATER-RENDER-FAIL InvalidOperationException: debug noble render fault` → `NOBLE-THEATER-RELEASED active=0`（2ms 后）→ `NOBLE-HITPOINT reached=False … interrupted=True`、`onHit` 仍恰好一次 → finally `NOBLE-THEATER-DISPOSED`（幂等，`RELEASED` 只出现一次）→ 之后进商店 `shopUi=1`、`sceneNobleLayers=0`（真实树无 `ArtoriaNobleTheater*` 节点）。正常窗口宝具场景 `r8_win_noble_survive` / `r8_win_noble_kill` 复跑仍 PASS（演出中计数=1 可由 uistate 观察到）。
3. **全局输入拦截 / Modal / Overlay（排查结论）**：`NobleTheater` 的 `_layer` 是 `CanvasLayer`，`_stage`/`backdrop` 是 `Node2D`（两者都不是 `Control`，没有 `MouseFilter`），因此即便它残留也只覆盖画面、不是 Godot GUI 命中意义上的 `Stop` 控件；`uiscene` 对真实 `SceneTree.Root` 的统计按 `Control.GetGlobalRect()` 与 `MouseFilter` 给出「可见全屏 Control / 覆盖鼠标的 Stop 控件」，并在 `--HIT--` 标出候选（注意 `CanvasItem.GetViewportRect()` 对所有 CanvasItem 返回的是视口矩形，不能用来判定节点矩形——探针只对 `Control` 用 `GetGlobalRect()`）。修复后的正常商店：`modal=none openModal=none overlays=0 overlayTop=none`，`NModalContainer` 与 `NOverlayStack` 自身 `MouseFilter=Ignor`；`NMerchantInventory` 关闭时 `MouseFilter=Ignor`、打开时 `Stop`（原版行为）；`NStandardMerchantRoom` 全屏但这是房间本身（不是拦截异常），商人与前进按钮 rect 在其上且 enabled。**没有发现残留的全屏 Stop 遮罩需要清理**；未改动 `NModalContainer`/`NOverlayStack`。
4. **商店界面初始化（源码+运行确认）**：非 TestMode 下 `MerchantRoom.EnterInternal` → `PreloadManager.LoadRoomMerchantAssets` → `NStandardMerchantRoom.Create`（`NMerchantRoom` 子类，`_Ready` 里绑定 `%ProceedButton` 的 `Released`、`%Inventory` 初始化、`AfterRoomIsLoaded` 生成 `NMerchantCharacter`）→ `NStandardMerchantRoom._Ready` 里再绑定 `%MerchantButton` 的 `MerchantOpened`。修复前根本没有走到 `Create`；修复后 `proceed`/`merchant` 按钮 `Valid=1 InTree=1 Vis=1 Enabled=1`、`shopPlayers=1`、`invEntries=14`。Artoria 占位角色通过 BaseLib `PlaceholderCharacterModel.CustomMerchantAnimPath`→`ironclad_merchant` 的 Harmony prefix 复用原版商人动画（BaseLib `MerchantAnimPath` patch），资源存在。
5. **仍需运行时/人工验证**：真实游戏（非 ScenarioRunner）里实际点击商人/前进、购买/离开商店；真实多模组共存、真实中文名/分辨率缩放下的鼠标命中；`Render` 真实异常（非注入）的触发条件与频率；`CanvasLayer`/`Node2D` 在 Godot 原生层是否会被纳入输入分派不是本次黑屏的已证实原因（本次证实的是 UI 未创建）。

### 二、修改了哪些文件

- 新增 `src/Patches/ArtoriaMerchantCardPatch.cs`（Harmony Prefix on `CardFactory.CreateForMerchant(Player, IEnumerable<CardModel>, IEnumerable<CardModel>, CardType)`）：只在「`player.Character.CardPool is ArtoriaCardPool` + `CardType.Attack` + 按原版前置过滤（`ModifyMerchantCardPool`→去 Basic→`IsAllowedInRun`→去 blacklist）已没有任何可售卖 Attack（Common/Uncommon/Rare）」时，忽略 blacklist 允许同卡重复，再用原版 rarity 重载生成（仍走原版稀有度 hook/升级 roll）；任何其它角色/卡池/类型/有候选/异常探测一律 `return true` 走原版。**不改卡牌稀有度（保留破绽追击 Uncommon、StrikeAir/Excalibur Token）、不改原版库存结构（仍 Attack×2/Skill×2/Power×1 五张）、不伪造卡牌**。效果上商店的第二个 Attack 槽显示第二张「破绽追击」（同店同卡重复；原版角色不会触发）。
- 修改 `src/Anim/NobleTheater.cs`：新增 `_released`/`_counted` 幂等标志与私有 `Release()`；`Dispose()` 与 `Render()` 异常分支统一调用 `Release()`（`Visible=false` → 脱离 Root → `QueueFree`；`Interlocked` 只递减一次 `_activeCount`；计数只在加入 Root 成功后 +1，AddChild 失败时清理不计数）；为诊断给层/舞台/背景/主角命名 `ArtoriaNobleTheaterLayer/Stage/Backdrop/Actor`；新增 DebugOnly 的 `DebugFaultRender` 一次性故障注入。
- 新增 `src/Testing/ArtoriaUiProbe.cs`：只读实时场景树探针（遍历 `SceneTree.Root`，剪掉 `@SpineMesh*` 大量子树；输出根直接子节点、所有 `CanvasLayer`、可见全屏/覆盖鼠标的 `Stop` Control、焦点、可疑的 `NMerchant*/NChooseA*/NRewardsScreen` 节点；`NModalContainer`/`OpenModal`、`NOverlayStack/ScreenCount/Peek` 有效性；`NMerchantRoom.Instance`、`NProceedButton`、`NMerchantButton`、`NMerchantInventory`、`NMerchantCharacter` 是否在树/可见/启用/矩形/是否命中鼠标；`NobleTheater` 残留在真实树中的计数与名字；鼠标坐标与 `hitG/hitL`）。
- 修改 `src/Trial/GrailTrialManager.cs`：`DescribeUiProbe` 在旧字段之后追加 `sceneProbe=…`（旧字段顺序不变）；`DebugSetUiFault` 接受 `noble-render` 并切换 `NobleTheater.DebugFaultRender`。
- 修改 `src/Testing/ArtoriaConsoleCmd.cs`（全部 DebugOnly）：`artoria uiscene` / `artoria trial uiscene`（完整探针）、`artoria shopenter`（走原版 `RunManager.EnterRoomDebug(RoomType.Shop, …)`：先退出当前房间、按真实进入房间流程 `ClearScreens` → 创建 `MerchantRoom` → `NStandardMerchantRoom`）、`artoria pools`（核对卡池 AllCards/GetUnlockedCards 与破绽追击）、`artoria trial uifault noble-render`。
- 重新构建 `Artoria.dll`：**455,680 字节**，SHA-256 `F1C387E2C4FFF4C3E26C05FC21C499CA51F283ECF0C5FDE0C1357F19798F101B`；构建 0 错误（仅既有 MSB3539）。仅同步到隔离测试实例；未改游戏本体/BaseLib/真实游戏 mods。

### 三、主要验证

- `r9_shop_direct`（窗口 1600×900 Fast）：真实非 TestMode 进入商店 → `shopPresent=1`、`shopType=NStandardMerchantRoom`、`proceedEnabled=1`、`merchetEnabled=1`、`shopInvOpen=0`、`shopSlots=14`、`shopPlayers=1`、`sceneNobleLayers=0`、`sceneTruncated=0`；截图 `r9_shop_direct`。
- `r9_shop_headless`（headless）：同样生成 `NStandardMerchantRoom`、两按钮 enabled、14 槽。
- `r9_shop_noble_fault`（窗口，带 `ARTORIA_ANIM_TRACE=1`）：注入渲染异常后见上节 trace；进入商店 `shopUi=1` 且 `proceedEnabled=1/merchetEnabled=1`、`sceneNobleLayers=0`；截图 `r9_noble_fault_after_render`、`r9_shop_after_fault`。
- `r9_shop_normal`（窗口，经奖励屏 + `press ui_confirm` 后进入）：修复后也进入真实商店（`shopPresent=1`）；注意残留的 `ui_confirm` 会按原版热键自动打开商店库存（`shopInvOpen=1`、两按钮暂时 Disabled 属库存打开时的原版行为），因此另建 `r9_shop_direct` 作为干净断言场景。
- `r9_pools_diag`（headless）：`all=18`、`unlocked=18`、`opp=ARTORIA-OPPORTUNITY_PURSUIT_CARD:Uncommon:Attack`、`oppInPool=True`（证实破绽追击在卡池，异常不是没注册卡，而是「唯一可售卖 Attack 被第一槽黑名单用掉」）。
- 断言脚本 `ArtoriaTests\r9_verify.ps1` → **`R9_VERIFY_RESULT pass=47 fail=0`**（`r9_verify_report.txt`）。
- 既有回归：本构建复跑 `r8_win_noble_survive`、`r8_win_noble_kill`（窗口）与 `r7_smoke`（headless）全部 PASS（0 ERROR/Exception）；`r8_verify.ps1` 对现有 r8 日志 `pass=114 fail=0`（其中本轮重跑的两个窗口日志为新构建；其余旧场景日志未重跑）；`r7` 仅冒烟未全量重跑 24 场景。

### 四、诊断命令速查（DebugOnly）

- `artoria trial uistate`：原一行 `ARTORIA_UI …`（旧字段不变）末尾追加 `sceneProbe=…`：`testMode`、`sceneRootKids/Visited/SkippedSpine/Truncated`、`sceneCanvasLayers/NobleLayers`、`sceneControls/FullControls/StopFullControls/StopControls/StopHitMouse`、`sceneFocus*`、`shopPresent/shopProceed/proceedEnabled/proceedVis/…/shopMerchant/…/shopInvOpen/shopSlots/shopPlayers`。
- `artoria uiscene` 或 `artoria trial uiscene`：详表（`ARTORIA_UISCENE …` / `_LAYER` / `_NODE` / `_SUSPICIOUS` / `_SHOP` / `_MODAL` / `_OVERLAY` / `_FOCUS` / `_HIT` / `_STOP-FULL` / `_END`）。
- `artoria shopenter`：真实走原版 `EnterRoomDebug(RoomType.Shop)` 进入商店（先关地图、原版 ClearScreens，清掉奖励屏/地图再创建房间）。
- `artoria trial uifault noble-render`：下一次 `NobleTheater.Render` 抛异常（一次性），复现异常释放路径；`artoria trial uifault none` 清空（同时复位标志）。
- `artoria pools`：打印卡池 AllCards/GetUnlockedCards 及破绽追击状态。

### 五、仍需人工实机验收

1. 真实游戏（非隔离）以阿尔托莉雅进入普通商店：确认可见商店与两个按钮，点击商人开库存/关闭、点击前进回地图（本轮自动化只在隔离窗口验证节点状态+截图，未做真实鼠标点击）。
2. 真实游玩中经历一次 Excalibur 演出后进入商店；以及真实异常场景下确认没有 `ArtoriaNobleTheaterLayer` 残留（当前通过 DebugOnly 注入故障验证了异常分支）。
3. 多模组共存（RitsuLib 等其它 CanvasLayer/Overlay）下运行 `artoria uiscene` 复核 `--HIT--`/`--STOP-FULL--` 候选。
4. 商店第二张 Attack 与第一张同名（两格都是破绽追击）为当前最小兜底结果；如需「第二格补其它类型」的视觉/玩法，需产品另行定口径（本轮未改卡池构成/稀有度）。

---

## 往期任务汇报索引

历史完整实现/测试记录见 **[CHANGELOG.md](CHANGELOG.md)**；按时间从新到旧：

- `## 3.19` / `## 6.20` — 2027-01-02 商店黑屏根因修复（卡池 Attack 不足兜底）+ 宝具舞台释放计数修复 + UI 树诊断（本轮）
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
