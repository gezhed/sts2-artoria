# 阿尔托莉雅（Saber）模组 · 任务汇报

> 《Slay the Spire 2》v0.115.0（Godot + C#/.NET 9）角色模组，模组 ID `Artoria`，依赖 BaseLib 3.4.10+。
>
> **本文件从本次起作为「每次完成任务后的汇报」**：只保留项目简介、最近一次任务汇报、以及往期任务索引。
> 历次任务的完整实现说明与实机测试记录已迁移到 **[CHANGELOG.md](CHANGELOG.md)**（原 README 全文作为更新日志，不再丢弃历史）。
> 以后每完成一次任务，先更新下方「最近一次任务汇报」，把上一期汇报移入「往期任务汇报索引」，完整细节追加到 CHANGELOG。

---

## 最近一次任务汇报：黑屏问题专项修复（2027-01-02）

**任务**：对 `sts2-artoria` 做黑屏专项修复——UI 异步等待的永久挂起、战斗结束后的奖励流程异常兜底、宝具全屏舞台的生命周期、以及非圣杯试炼的通用场景切换排查。**不改游戏本体与 BaseLib，不重构无关机制，保留现有 headless 回归。**

### 一、根因（具体文件与代码位置）

详细版见 [CHANGELOG.md `## 3.17`](CHANGELOG.md)（按修改前代码位置列出，并给出对应修复）。核心结论：

1. **弹窗类 TCS 无失败出口**（`src/Trial/GrailTrialManager.cs` 修改前的 `ShowNoticeAsync` / `AskContinueOrClaimAsync` / `AskHealOrUpgradeAsync`，原 667–817 行）
   - 正常游戏模式 `NGenericPopup.Create()` 返回 null/抛异常、`NModalContainer.Instance == null` 时，代码直接走出 `if`，`_pendingNotice/_pendingDecision/_pendingExtra` 的 TCS 永不完成，`await tcs.Task` 永久挂起。
   - `ContinueWith` 只处理 `IsCompletedSuccessfully`；原版 `WaitForConfirmation` 的 TCS 只由 yes/no 按钮完成，弹窗被外部 `QueueFree`、`Clear()`、场景切换销毁时不会完成 → 我们侧 TCS 永远不完成。
   - `NModalContainer.Add` 在已有别的模态时静默 return（不挂载、不抛异常），原代码不核对 `OpenModal == popup` / `IsInsideTree()` → “创建成功但未挂载”的永久等待。
   - `EnsureBound`（run 切换/读档）与 `DebugResetRuntimeForRecover`（recover）只把 `_pending*` 置 null，不完成旧 TCS；`CleanupPopup` 只 QueueFree 当前弹窗 → UI 生命周期结束/场景切换没有统一解除机制，旧异步链永久泄漏，且恢复后会与新链在新代状态上交错。
   - TestMode 依赖：`TestMode.IsOn` 时原版 `NGenericPopup.Create()` 恒为 null，headless 回归依赖 `artoria trial ok/continue/claim/extra` 命令直接完成 TCS——这不是 UI 失败，必须保留等待。

2. **遗物三选一永久等待**（`GrailTrialManager.PickRelicAsync`，原 1736–1793 行）
   - 正常游戏模式（`!TestMode.IsOn`）`NChooseARelicSelection.ShowScreen` 返回 null 或抛异常时，`pending.Tcs` 没有完成出口，`await pending.Tcs.Task` 永久等待（“正常模式创建遗物界面失败仍永久等待”）。
   - `screen.RelicsSelected()` 调用本身同步抛异常时 catch 只 Trace、不完成 TCS；`TryPick` fallback 先 `NOverlayStack.Remove(screen)` 再 `TrySetResult` 与屏幕 `_ExitTree` 的 `SetCanceled` 竞争，可能把选中结果覆盖成 null。
   - `TestMode.IsOn` 时原版 `ShowScreen` 恒为 null，r7 依赖 `artoria trial pick <idx>` 完成 TCS，必须保留。

3. **战斗结束流程没有异常/中断出口**（`src/Patches/GrailTrialPatches.cs` 的 `GrailTrialRoundRewardPatch` + `src/Trial/GrailTrialRewards.cs` 的 `OnRoundWonAsync`/`RunRewardFlowAsync`/`ReturnToMapAsync`，以及 `GrailTrialManager` 的 `OnRoundWonAsync`/`ReturnToMapAsync`）
   - `GrailTrialRoundRewardPatch.Prefix` 只在 `IsTrialCombat` 时接管 `CombatRoom.OfferRoomEndRewards`（原版 `NCombatUi.OnCombatWon → ShowRewards → await OfferRoomEndRewards`）。接管后原版奖励屏不再生成，回地图完全依赖模组自己。
   - `OnRoundWonAsync` 的 `player == null`、`!_state.Active || CurrentAct != ActKey`、异常路径只 Trace/return：原版奖励已被跳过，但没有任何返回地图出口 → 战斗结束界面可能停在半结算状态无法操作。
   - `RunRewardFlowAsync` catch 只 Trace、finally 只清 `_rewardFlowRunning`；发放 API/序列化异常或 128 次 guard 超限时，已部分发放（gold `granted`、card `pending`）的记录无人继续处理、也没有安全退出；直接重放 `granting` 又可能重复发奖。
   - `ReturnToMapAsync` catch 只 `Proceed()`，不清残留弹窗/失效模态、不做 `EnterRoom(new MapRoom())` 兜底；`Proceed()` 自身异常时无出口。
   - 失败回滚：`DriveFailureAsync` 异常时保持 `failphase=processing` 且不回地图；`ShowFailureNoticeAsync` 在 UI 不可用时 `failphase=notice` 永久保留 → 所有篝火永久禁用；旧代 finally 可能误清/阻止新代 `_rewardFlowRunning/_failureDriveRunning`。

4. **宝具全屏黑底舞台可能残留（跨圣杯试炼的根因）**（`src/Anim/NobleTheater.cs` + `src/Anim/ArtoriaAnim.cs` 的 `PlayNobleAtlasAsync` / `PlayNobleAsync`，原 518–680 行）
   - `NobleTheater` 把全屏黑底 `CanvasLayer(Layer=86)` 挂在 `SceneTree.Root`（不在战斗节点下）；`Dispose()` 只 `QueueFree()`（帧末才移除）。`PlayNobleAtlasAsync` 的 12.2s/17.5s 两段循环只靠 `show` 推进退出，**没有停滞/超时上限**；若 `show` 不推进（`Engine.TimeScale` 异常、`CombatManager.IsPaused` 残留等）循环永不退出 → 全屏黑色 CanvasLayer 永久盖住地图/事件/奖励屏/战斗（黑屏），`_nobleActive` 不归零。
   - `PlayNobleAsync` 旧库回退路径 finally 的 `await onHit()` 没有 try/catch：onHit 抛异常会跳过 `UnregisterNoble`/状态复位 → `_nobleActive` 泄漏 → `ArtoriaNoblePatch` 的 `Hook.ShouldStopCombatFromEnding` 永久为 true → **任何战斗（不止试炼）无法结束**（事件/普通战斗结束后黑屏/卡死）。
   - 两条路径在中断/场景切换时仍会补调 `onHit()`（可能在实际已离开的战斗上补发伤害/生成牌）；`sabre.Visible` 无条件恢复 true 未记录原状态；`RegisterNoble` 的静态计数跨战斗泄漏会污染后续战斗；`NobleStillValid` 不校验当前房间仍是该场战斗。

5. **非圣杯试炼通用场景切换排查**
   - 模组只对 `IsTrialCombat(room)` 为真的战斗接管 `OfferRoomEndRewards`；普通战斗与事件战斗的奖励/返回/恢复事件房间仍走原版流程（`NCombatUi.OnCombatWon → room.OfferRoomEndRewards → NOverlayStack/NRewardsScreen → RunManager.ProceedFromTerminalRewardsScreenAsync → ResumePreviousRoom/Proceed`），模组没有改写这些入口。
   - **确有与圣杯试炼无关的跨场景黑屏风险**：宝具舞台挂在 Root 且无停滞/超时退出（全屏黑底残留）、`_nobleActive` 泄漏使 `ShouldStopCombatFromEnding` 永久为 true（任何战斗无法结束）。本轮已修复并实测普通战斗结束→地图、Excalibur 击杀最后敌人→奖励屏→地图。
   - 原版自身在 `NCombatUi.ShowRewards`（`TaskHelper.RunSafely`）内部抛异常时也会停在战斗结束界面（原版行为、非本模组接管）；若真实游戏非试炼场景仍有黑屏，优先排查 `godot.log` 的 `NOBLE-*`/`TaskHelper` 异常与 `artoria trial uistate` 的 `nobleTheaters`。

### 二、修复方案及实际修改

只改 5 个源码文件：`src/Trial/GrailTrialManager.cs`、`src/Trial/GrailTrialRewards.cs`、`src/Anim/NobleTheater.cs`、`src/Anim/ArtoriaAnim.cs`、`src/Testing/ArtoriaConsoleCmd.cs`（仅加 DebugOnly 探针/故障注入命令）；**未改游戏本体、BaseLib、卡牌/遗物/Power/Patches、文案与奖励配置**。

- **统一 UI 等待结果与生命周期解除**（GrailTrialManager）：
  - 新增 `UiWaitOutcome { Completed, Unavailable, Interrupted }`、`TrialChoiceResult/CardPickResult/RelicPickResult`、`PendingBool/PendingCardPick/PendingRelicPick`；四个 UI 等待方法都返回明确结果。
  - `TryPresentPopup` + `RunPopupCoreAsync`：创建抛异常/返回 null、`NModalContainer==null`、`Add` 后未真正挂载（`OpenModal != popup`）全部有 `Unavailable` 出口；`TestMode.IsOn` 仍保持弹窗 TCS 等待 `artoria trial ok/continue/claim/extra` 命令；`WaitForConfirmation` 的 `ContinueWith(ExecuteSynchronously)` 处理成功/异常/取消；节点 `TreeExiting` + 每帧 watchdog 解除等待；同 run 内 UI 创建失败或节点被销毁至多重试一次，仍失败降级 `Unavailable`；代际变化立即 `Interrupted`。
  - 原版生命周期：`ReleasePopupNode` 先 `NModalContainer.ClearIfOpen(popup)`（原版 Clear 置空 OpenModal、移 hotkey 阻断、更新 ActiveScreenContext、隐藏 backstop、原版 QueueFree 子节点）再兜底 `QueueFree`；`ClearStaleModalIfNeeded` 处理外部直接销毁节点后失效的 OpenModal；`InterruptPendingUi` 先清弹窗/`NOverlayStack.Remove` 屏幕再置 `Interrupted`；`EnsureBound`/`DebugResetRuntimeForRecover` 递增 `_flowGeneration` + 统一解除 + 重置 running 标志。
  - `PickCardAsync` 重写：`UseTestSelectors` 保留 `ICardSelector`+`pick` 等待；正常模式真实原版选牌屏成功/取消/异常/创建失败全部有出口；`TryPick` 支持反射原版 `SelectHolder` 驱动真实选牌/选遗物屏（走原版 `NOverlayStack.Remove` + `AfterOverlayClosed → QueueFreeSafely`），fallback 先完成等待再按原版 Overlay 生命周期关屏。
  - `PickRelicAsync`：`TestMode.IsOn` 等待 `pick`；正常模式 `ShowScreen` null/异常→重试一次→`Unavailable`（遗物记录 `skipped`，不发放、不挂起）；`RelicsSelected()` 成功/取消/异常全部处理，节点销毁同代重试一次；watchdog + 节点 TCS 取消互兜底。
  - 强化/删牌/稀有卡选择（`SelectCardForUpgrade/Removal` 等）改为 `CardPickResult`，取消/节点销毁同代重试一次后 `Unavailable` 跳过该项，代际变化 `Interrupted`；上层 `Interrupted` 直接 return 不写记录，`Unavailable` 记 `skipped` 写明原因。
- **业务回退（不随意发奖、不重复执行）**：
  - `ShowNoticeAsync` 失败→跳过提示继续流程；
  - `AskContinueOrClaimAsync` 正常模式 UI 不可用→`DECISION-FALLBACK end-retain-rewards`：按“结束试炼，保留本轮已得奖励”处理（不进入下一轮、不重新发奖、不宣称全通）；
  - `AskHealOrUpgradeAsync` 不可用→`choice` 记录 `skipped`（不回血、不强化、不生成后续强化/删牌记录）；
  - 遗物/卡牌选择 UI 不可用→对应记录 `skipped`（“界面不可用，未获得…”）；
  - 代际变化（读档/场景切换/recover）→旧流程所有 await 醒来即退出，不写新代记录；由 `TryResumeAfterLoadAsync` 新驱动恢复；
  - `RunRewardFlowAsync` 异常/guard 超限→`AbortRewardFlowAfterErrorAsync`：`pending/granting` 标 `skipped`（注明“未发放/未确认（避免重复发放）”），**不重放 granting**、`granted` 保留、`Active=false`、清进度/记录、不增加 `ClaimedActs`、不宣称全通、不扣血→提示（UI 不可用则跳过）→多级 `ReturnToMapAsync`（`ProceedFromTerminalRewardsScreenAsync` → 清本模组残留弹窗/失效模态→`Proceed()` → `EnterRoom(new MapRoom())`）；
  - `OnRoundWonAsync` 的 no-player/非活跃/异常全部有 `ReturnToMapAsync`/安全收尾出口；
  - `_recordWriteGeneration` 守卫 + `ReplaceRewardRecord` 忽略旧代写回；`EnsureRoundRewardsAsync`/`GrantGold/Potion/Heal` 代际核对；`RevokeRecordAsync(player,item,gen)`/`RevokeAllRewardsAsync(player,gen)` 以调用方代际写保护；
  - `DriveFailureAsync` catch 在同代调 `ReturnToMapAsync()`（`failphase` 仍 `processing` 留给读档续做，但界面可操作）；`ShowFailureNoticeAsync` UI 不可用也标 `done`（防篝火永久禁用），`Interrupted` 保持 `notice` 给下次恢复重显。
- **宝具舞台加固**：
  - `NobleTheater`：`ActiveCount` 静态计数、`IsAlive`、`volatile _disposed`；`Dispose` 立即 `Visible=false`+`RemoveChild` 脱离 Root 再 `QueueFree`；`Render` 发现不在树即自 Dispose。
  - `PlayNobleAtlasAsync`：新增停滞 3s / 非暂停活跃墙钟 90s / 含暂停总墙钟 600s 三重退出条件；`NobleStillValid` 校验节点有效在树 + 当前房间仍是同一 `CombatRoom.CombatState`；`CanSettleNoble` 仅在同一场仍在进行的战斗内允许 `onHit`（场景切换/战斗结束后不补结算）；`hitDone` 保证 `onHit` 恰好一次；finally 无论异常/超时/中断都 `Dispose` 舞台、恢复原立绘可见性（`sabreWasVisible` 记录、Trace `NOBLE-RESTORE sabreVisible=`）、`UnregisterNoble`、清 `PlayingNoble`/`BackToIdle`。
  - 旧库 `PlayNobleAsync` finally 的 onHit 加 try/catch + `CanSettleNoble`；`RegisterNoble` 跨战斗重置陈旧计数；`ShouldProtectCombat` 加 `CombatManager.IsInProgress`；`ExcaliburCard.OnPlay` 未改（伤害/辉光/生成新牌仍只在 onHit 一次）。
- **调试命令（DebugOnly）**：`artoria trial uistate`（`ARTORIA_UI`：模态/Overlay/地图/挂起/代际/`nobleActive`/`nobleTheaters`/`saberVisible`）、`uifault <none|popup-create|popup-add-reject|relic-create|card-create>`、`uikill-popup [direct]`、`uikill-overlay`；`artoria trial pick` 支持真实选牌/选遗物屏。

### 三、编译结果

- 命令：`dotnet build src\Artoria.csproj -c Release -v q -nologo`（DOTNET_ROOT/DOTNET_CLI_HOME/NUGET_PACKAGES/TEMP/APPDATA 按交接文档指向 `D:\AI\work\tools\...`）
- 结果：**0 错误**，仅既有 `MSB3539` 警告（1 个警告）。
- 产物：`Artoria.dll` **418,816 字节**，SHA-256 `AC519D01E25B7FB9DF6050CB682CFF1CF3B8EC1E3327DD23DBCB10B17658CF86`。
- 部署范围：仅隔离测试实例 `D:\AI\work\ArtoriaTests\isolated\game\mods\Artoria`（测试脚本自动同步）；**未动** `ArtoriaStandalone` 与真实游戏 `D:\App\Steam\steamapps\common\Slay the Spire 2\mods\Artoria`，未碰真实 settings/存档。

### 四、原有回归测试结果

- **24/24 个 `r7_*` 场景全部 PASS**（`Scenario completed successfully`、`ERROR/Exception lines: 0`）：`r7_smoke`、`r7_save_probe`、`r7_save_load`、`r7_heal_r1`、`r7_end_r1`、`r7_end_r3`、`r7_lines`、`r7_avalon_noenergy_fail`、`r7_avalon_priority`、`r7_fail_r1_streak`、`r7_fail_r2`、`r7_fail_r3`、`r7_fail_r4`、`r7_fail_r6`、`r7_rollback_multi`、`r7_samecard_fail`、`r7_gold_spend_fail`、`r7_relic_existing_fail`、`r7_streak_roundtrip`、`r7_recover_cardpick`、`r7_recover_decision`、`r7_recover_rollback`、`r7_recover_partial`、`r7_full6`。
- `r7_verify.ps1`：**`R7_VERIFY_RESULT pass=324 fail=0`**（报告 `r7_verify_report_rerun.txt`；旧基线 `r7_verify_report.txt` 的 307/0 保留）。
- 关键观察：`r7_recover_cardpick` 恢复后 `pending=cardpick` 重现（计数 3 ≥ 2）、旧任务被 `UI-INTERRUPT` 解除、旧流程不再把新代记录误标 skipped，新流程完成选牌后 gold=116 / deck=11 无重复；`r7_recover_decision` 恢复后重新弹出决策并继续到第 2 轮；`r7_recover_rollback/partial` 回滚续做完成；`r7_full6` 仍六轮全通（gold=536、deck=17、relics 含 `FAR_AVALON_RELIC`）。
- **`r7_verify.ps1` 的 4 条既有断言已语义化**（测试脚本自身对随机台词/上一轮隔离用户名的硬编码，不是产品行为回归）：首轮校验 4 FAIL 分别为 `r7_fail_r1_streak` 把第二次失败台词写死为一句（实际抽到同属 fail_streak 池的另一句），以及 `r7_lines` 三处写死 `Test Host` 与固定抽取顺序（本轮隔离环境用户名解析为 `1`，日志实际正确替换为「我打1，真的假的？」「很抱歉没让1大人使用全力」「连一刻都没有为1的死感到悲伤…」，无 `{user}` 残留）。已改为“台词属于对应池 / `resolved == raw.Replace('{user}', 实际 user)` 且含 `{user}` 样本”的语义断言，其余断言一条未改；修正后 `324 PASS / 0 FAIL`（断言总数比基线 307 多 17，因本轮 24 场景 `.godot.log` 全部归档并参与逐行断言）。
- 完整 24 场景表、耗时与证据见 [CHANGELOG.md `## 6.18.2`](CHANGELOG.md)。


### 五、新增的真实窗口测试与结果

- **8 个真实窗口场景（`-Windowed -Resolution 1600x900 -FastMode Fast`）+ 1 个 headless 故障场景：9/9 PASS**（`Scenario completed successfully`、`ERROR/Exception lines: 0`、无 GrailTrial 流程错误）：
  - `r8_win_normal_battle`（35s）：普通（非试炼）战斗结束→原版奖励屏→`press ui_confirm`→地图；`mapOpen=1 mapVisible=1`、`modal=none`、`pending=none`、`nobleActive=0 nobleTheaters=0`；截图显示正常搜刮屏与地图。
  - `r8_win_trial_r1`（46s）：真实篝火入口 `enterrest` → R1 开始提示→战斗→真实原版三选一选牌屏（`pick` 反射 `SelectHolder`）→二选一弹窗→决策弹窗→主动结束→地图；`pending=cardpick[...] … overlayTop=NChooseACardSelectionScreen`、`gold=116`、`deckCount=11`、`claimedActs=[OVERGROWTH]`、`mapOpen=1`；截图显示真实选牌屏与战斗界面。
  - `r8_win_trial_fail`（34s）：致命伤害→失败回滚→失败提示弹窗→确认；`FAILED-BEGIN/FAILED-ROOM entered/FAILED-DONE`、`hp=77/77`、`gold=99`、`failPhase=[done]`、`room=MapRoom`、`pending=none`；截图显示失败提示（最大生命 -3、77/77）。
  - `r8_win_ui_fault_popup`（35s）：正常模式弹窗创建失败（`uifault popup-create`）→开始提示跳过继续进战斗、真实选牌完成、二选一记录 `skipped`、决策 `DECISION-FALLBACK end-retain-rewards`（结束并保留已得）、结束提示失败仍回地图；godot 记录 gold/card 各 granted 1 次、choice unavailable 1 次、无 `REWARD-ABORT`；最终 `active=0 claimedActs=[OVERGROWTH] gold=116 deckCount=11 pending=none`。
  - `r8_win_ui_popup_killed`（52s）：弹窗被直接 `QueueFree()`（OpenModal 短暂指向已释放节点）或 `NModalContainer.Clear()`（原版清理顺序）销毁 → `UI-INTERRUPT` 解除挂起、`LIFECYCLE-RETRY`×3（notice/extra/decision 各重建成功、`modal=NGenericPopup modalValid=1`）、无 `Screen invariant violated`、最终 `mapOpen=1 pending=none modal=none overlays=0`、gold=116/deck=11。
  - `r8_win_noble_survive`（46s，`ARTORIA_ANIM_TRACE=1`）：Excalibur 舞台演出（敌人存活 22/40、33/51）→ `NOBLE-END completed=True`、`NOBLE-THEATER-DISPOSED`、`NOBLE-RESTORE sabreVisible=1`、`NOBLE-DAMAGE-NODE onHit` 各 1 次；`nobleActive=1 nobleTheaters=1 saberVisible=0` → `nobleActive=0 nobleTheaters=0 saberVisible=1`；截图显示立绘恢复、正常战斗界面。
  - `r8_win_noble_kill`（55s，`ARTORIA_ANIM_TRACE=1`）：非试炼普通战斗里 Excalibur 击杀最后一个敌人→`onHit` 恰好 1 次→收招结束→原版奖励屏→`press ui_confirm`→地图；舞台计数归零，无 `NOBLE-SETTLE-SKIPPED`。
  - `r8_win_trial_full6`（132s）：六轮全通窗口流程（真实篝火入口、真实弹窗 + 真实原版 `NChooseARelicSelection` 遗物三选一）；`FINAL-PASS`、`pending=relicpick[...] … overlayTop=NChooseARelicSelection`；最终 `active=0 claimedActs=[OVERGROWTH] gold=536 deckCount=17 pending=none failPhase=[]`、relics 含 `FAR_AVALON_RELIC`、`mapOpen=1 modal=none overlays=0`；截图显示真实「选择一件遗物」三选一。
  - `r8_trial_relic_fault`（headless，126s）：R6 `uifault relic-create` → 重试一次仍失败 `RELIC-UI-UNAVAILABLE create-failed`×2 → `REWARD relic skipped id=c1-r6-relic-2 outcome=Unavailable`（未发放遗物）→ `FINAL-PASS`→地图；不挂起、无 `REWARD-FLOW-ERROR`。
- `r8_verify.ps1`：**`R8_VERIFY_RESULT pass=114 fail=0`**（报告 `r8_verify_report.txt`）；归档 31 张真实窗口截图到 `r8_shots\`（人工抽查了 `r8_normal_rewards`、`r8_normal_map`、`r8_trial_r1_card_screen`、`r8_trial_r1_combat`、`r8_trial_r1_decision_popup`、`r8_full6_r6_relic_screen`、`r8_trial_fail_notice`、`r8_ui_fault_after_rewards`、`r8_noble_survive_after`：均为正常画面，无黑屏/空白/地图遮挡）。
- 说明：这是真实窗口 + 原版 UI 节点 + 调试命令驱动（`enterrest/ok/continue/claim/extra/pick/uifault/uikill-popup/press ui_confirm`），不是 CUA 人工鼠标逐屏点按，也不等价于真实玩家完整通关一局；逐场景证据与边界见 [CHANGELOG.md `## 6.18.3`](CHANGELOG.md)。


### 六、已证实 / 仍需真实游戏人工验证

**已由本轮代码审查 + 编译 + 自动/窗口测试证实：**
- `NGenericPopup` 正常模式创建失败/null、`NModalContainer` 不可用、`Add` 被静默拒绝：`ShowNoticeAsync` 跳过并继续；`AskContinueOrClaimAsync` 回退“结束试炼并保留已得奖励”；`AskHealOrUpgradeAsync` 把 choice 记录标 skipped；流程回地图不挂起、不重复发奖（`r8_win_ui_fault_popup`）。
- `PickRelicAsync` 正常模式 `ShowScreen` 失败：重试一次后 `Unavailable` → 遗物记录 skipped，不挂起、不发放；R6 仍走到全通提示→地图（`r8_trial_relic_fault`）。
- 弹窗被直接 `QueueFree()`（OpenModal 短暂指向失效节点）或 `NModalContainer.Clear()` 外部销毁：挂起 TCS 解除、同代重建成功（notice/extra/decision 各一次）、无 `Screen invariant violated`、无残留模态（`r8_win_ui_popup_killed`）。
- 读档/recover：旧挂起 UI 任务被统一解除（不再永久泄漏），旧代奖励/回滚流程退出且不写新代记录；新代恢复重现选牌/决策并完成，无重复发奖（`r7_recover_cardpick/decision/partial/rollback`，`pending=cardpick` 重现、`UI-INTERRUPT` 记录、gold=116/deck=11）。
- 奖励流程异常/超限安全收尾（`pending/granting`→skipped 不重放、`granted` 保留、结束本次挑战不冒领全通/不扣血）、`ReturnToMapAsync` 多级兜底：**代码审查 + 正常路径回归**；发放 API 异常本身未在真实战斗内直接注入。
- 失败回滚→`MapRoom`→失败提示→确认：`hp=77/77 gold=99 failPhase=[done]`（`r8_win_trial_fail`）；UI 不可用分支为代码审查。
- Excalibur 舞台可靠销毁（`nobleTheaters=0`）、Saber 原立绘恢复可见（`saberVisible=1`）、`_nobleActive=0`（`r8_win_noble_survive`）；击杀最后敌人→战斗正常结束→原版奖励屏→地图，`onHit` 恰好 1 次（`r8_win_noble_kill`）；旧库回退路径 finally 的异常泄漏修复为代码审查（窗口测试用新 Atlas）。
- 六轮试炼全通窗口流程（真实弹窗 + 真实遗物三选一）最终 `active=0 claimedActs=[OVERGROWTH] gold=536 deckCount=17 FAR_AVALON_RELIC`、`mapOpen=1`（`r8_win_trial_full6`）。
- 非圣杯试炼的普通战斗结束→奖励屏→地图（`r8_win_normal_battle`）与普通战斗中 Excalibur 击杀最后敌人→奖励屏→地图（`r8_win_noble_kill`）均正常；宝具舞台/保护计数是跨试炼风险点，已兜底。
- 原有 24 个 r7 场景全部 PASS，`r7_verify` 324 PASS / 0 FAIL（4 条随机/用户名硬编码断言已语义化，其余未改）。

**仍需真实游戏人工验证（自动测试不能替代）：**
1. 真实游戏（非 ScenarioRunner）用阿尔托莉雅完整走一轮六轮试炼：真实鼠标/手柄点击弹窗按钮、原版选牌/遗物/强化/删牌屏、第 4 轮单遗物与第 6 轮遗物三选一。
2. 真实游玩中事件选项触发战斗 → 使用 Excalibur（含命中前切场景/退出到主菜单/快速结束）→ 返回事件/地图无黑屏；普通战斗结束→原版奖励屏真实点击。
3. 真实意外 UI 生命周期：切场景/读档/退出到主菜单恰逢弹窗或选牌/遗物屏显示、模态被其他模组弹窗占用（`NModalContainer.Add` 拒绝）时的实际表现与回退。
4. 真实发放 API/序列化异常的触发（正常游戏无法注入）：`AbortRewardFlowAfterErrorAsync`/`ReturnToMapAsync` 兜底与不重复发奖目前由代码审查 + 正常路径证明，需开发构建/断点环境注入验证。
5. 真实设备上 `Engine.TimeScale`/暂停异常或长时间暂停时宝具舞台强制收尾（3s 停滞/90s 活跃/600s 墙钟为保守阈值，需确认无误杀/无残留）；旧库回退（新 Atlas 缺失）路径的 onHit 异常/中断行为。
6. 真实玩家 Steam 名的 `{user}` 与真实存档退出重进“继续”的 `NGame.LoadRun` 端到端恢复；其他已装模组共存下的场景切换/模态交互。

**已知边界：** 原版 `NCombatUi.ShowRewards` 自身异常仍由 `TaskHelper.RunSafely` 记录并停在结束界面（本模组不接管普通战斗；若仍有非试炼黑屏先查 `NOBLE-*`/`TaskHelper` 日志与 `artoria trial uistate`）；发放 API 在“资源已变更但记录未写回”的极窄窗口抛异常时，本轮策略是 `granting`→skipped 不重放，极少数已实际发放但未记 granted 的奖励会保守留在玩家身上（不补发、不撤销）；决策 UI 不可用回退为“结束并保留已得奖励”；完整清单见 [CHANGELOG.md `## 6.18.4`](CHANGELOG.md)。


### 七、交付物与复现

- 源码修改：`src/Trial/GrailTrialManager.cs`、`src/Trial/GrailTrialRewards.cs`、`src/Anim/NobleTheater.cs`、`src/Anim/ArtoriaAnim.cs`、`src/Testing/ArtoriaConsoleCmd.cs`；重建 `Artoria.dll`。
- 文档：本 README（任务汇报）、`CHANGELOG.md`（更新日志；新增 `## 3.17` 与 `## 6.18`）。
- 测试资产（仓库外 `D:\AI\work\ArtoriaTests`）：`r8_win_*.txt`（窗口场景）、`r8_trial_relic_fault.txt`（headless 遗物 UI 失败）、`run_r8_all.ps1`、`r8_verify.ps1`、`r8_shots\`（真实窗口截图）、`r8_verify_report.txt`、`r8_run_summary.txt`、各场景 `.log`/`.godot.log`；原有 `r7_*.txt`/`r7_verify.ps1` 回归资产保留，`r7_verify_report_rerun.txt`/`r7_rerun_summary.txt` 为本轮重跑记录，`baseline_51d6ea6\` 为上一版（51d6ea6）基线归档。
- 复现命令：
  - 原回归：`powershell -NoProfile -ExecutionPolicy Bypass -File D:\AI\work\ArtoriaTests\run_r7_all.ps1`
  - 新窗口测试：`powershell -NoProfile -ExecutionPolicy Bypass -File D:\AI\work\ArtoriaTests\run_r8_all.ps1`（窗口场景 `-Windowed -FastMode Fast -Resolution 1600x900`；`r8_trial_relic_fault` 为 headless）。

---

## 往期任务汇报索引

历史完整实现/测试记录见 **[CHANGELOG.md](CHANGELOG.md)**；按时间从新到旧：

- `## 3.17` / `## 6.18` — 2027-01-02 黑屏专项修复（本轮）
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
