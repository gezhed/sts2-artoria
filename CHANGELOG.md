> **更新日志 / 历史完整记录**
>
> 本文件由原 `README.md` 迁移而来（2027-01-02 黑屏专项修复轮次起）。这里保留项目历次开发说明、实现细节与实机测试记录（`## 3.x` 为实现与设计记录，`## 6.x` 为对应实测记录，按时间追加）。
> **最新一次（以及以后每次）完成任务后的汇报见仓库根目录的 [README.md](README.md)。**
> 历史章节（3.11–3.16 / 6.12–6.17）保持原样；本轮新增记录见文末 `## 3.17 黑屏专项修复（UI 异步等待/战斗结束兜底/宝具舞台）` 与 `## 6.18 黑屏专项测试记录（r7 回归 + r8 真实窗口）`。

# 阿尔托莉雅（Saber）· 亚瑟王传奇 — 防御反击流 V0.1

《Slay the Spire 2》角色模组交付说明与测试报告。

- 目标游戏版本：**v0.115.0**（Godot + .NET 9，Windows）
- 依赖：**BaseLib 3.4.10+**
- 模组 ID：`Artoria`，版本 `0.1.0`
- 范围：仅实现防御反击流（9 张核心牌 + 2 张起始基础牌 + 1 张宝具牌 + 3 件遗物 + 1 个角色），未实现其他流派。**2026-12-31 新增三张辅助技能牌：骑士的挑战、不动如山、反击架势**（见 3.4 节）；**2026-12-31 起角色战斗动画替换为 FGO 阿尔托莉雅（Saber）Spine 动作**（见 3.6 节；不再使用铁甲战士默认动作模板，卡牌数值/反击规则/流程未改）；**同日新增选人界面背景/选人立绘/顶栏与角色图标头像的 Saber 替换**（见 3.7 节），并修正了卡图/Power/遗物占位键（全部显示为原版铁甲战士图，仍非专属图）；**同日调研公开 FGO 动作库并验证 Atlas 新版 29 段 Unity 动作可转成 Spine 4.2.40 工程、被游戏内置 spine-godot 加载**（见 3.8 节，尚未接入战斗）。**2026-12-31 晚二次精简全部玩家可见文案**（12 张卡、8 个 Power、3 件遗物、角色简介与「亚瑟王传奇」特殊机制；只改本地化文本与说明注入，见 3.9、6.9）。**2026-12-31 深夜修复战斗动画反馈**：攻击/重击/反击改为靠近目标出剑、收招回位（纯表现层位移），Excalibur 宝具完整播放 `NP_actor` 17.5 秒后回待机（见 3.6、6.10）。**2027-01-01 重做战斗机制与动画同步（当前版本，144,384 字节 / SHA-256 前缀 `E437D79B08750DF9`）**：魔力放出 0 费且无任何能量收益；新增统一反击结算阶段 `CounterPhase`（敌方每次 AttackCommand 结束收集请求 → 敌方回合全部行动结束后的专属异步阶段逐组出剑并逐击命中结算 → 架势终结 → 统一清理 → 正常玩家回合）；风王结界拥有真正的战斗内反击模式（未强化 1 击 / `+` 3 击 / `++` 4 击、`++` 移除消耗）；普通攻击、风王铁槌、反击、Excalibur 宝具全部改为「等待 Spine 命中事件或轨道时间轴命中点 → 结算伤害 → 等待收招」，动画与伤害真正同步；Excalibur 完整播放 `NP_actor`（动画时间 17.5 秒）并在 12.2 秒的 FGO Damage 事件节点结算、击杀全部敌人也不截断、普通触发不能覆盖演出；Excalibur 强化改为 `+` 降低 1 费、`++` 每点辉光伤害 2→3、最低辉光始终 8。**详见 3.10 与 6.11**；本 README 中 3.3/3.4/3.6/3.9/6.x/七 里的旧稿如与本轮冲突（即时反击、魔力放出 1 费返还能量、风王结界 `++` 第四击仅动画、Excalibur 旧强化/2.4 秒截断等）以 3.10、6.11 为准。

---

## 一、安装与运行

1. 确保游戏为 v0.115.0，且已安装并启用 BaseLib（≥3.4.10）。
2. 将 `Artoria.dll`、`Artoria.json` 与 `assets\` 目录一起放入 `<游戏目录>/mods/Artoria/`（本机已部署到 `D:\App\Steam\steamapps\common\Slay the Spire 2\mods\Artoria\`；`assets\` 含 3.6 的战斗 Spine 与 3.7 的选人/头像 PNG，缺失时退回原版铁甲战士占位）。
3. 启动游戏，在模组列表中启用 `Artoria`（无需额外 pck 资源，`has_pck=false`）。
4. 角色选择界面选择「阿尔托莉雅」开始游戏。

> 美术现状：角色战斗模型已换为 FGO Saber Spine（3.6）；选人界面背景、角色选择按钮立绘、顶栏/面板头像与角色图标场景已换为 Saber（3.7）。**卡图（12 张）、Power 图标（8 个）、遗物图标（3 个）、卡池能量图标、地图标记（MapMarker）等仍是原版铁甲战士占位图**（不是缺图，也不是 Saber 专属图）；没有独立 pck、音效、语音与英文文案。

### 从源码重新构建（可选）

仓库已包含编译好的 `Artoria.dll`，一般无需自行构建。若要从源码重新构建：

1. 需要 .NET 9 SDK。
2. 按自己的环境修改 `src/Artoria.csproj` 里的引用路径：`HintPath`（游戏目录下的 `sts2.dll`、`GodotSharp.dll`、`0Harmony.dll`，以及放在本地任意位置的 `BaseLib.dll` 引用路径）与 `RestorePackagesPath`。
3. 在 `src/` 目录执行：

   ```powershell
   dotnet build Artoria.csproj -c Release
   ```

   产物 `Artoria.dll` 会按 `<OutputPath>..\</OutputPath>` 输出到仓库根目录。

---

## 二、文件清单

以下文件全部为本次新增；**未修改游戏本体、BaseLib 或其他模组的任何文件**。游戏目录中只写入了 `mods/Artoria/Artoria.dll`、`Artoria.json`（测试期间临时的测试开关文件已删除）。

### 成品目录 `D:\AI\work\Artoria mod\Artoria\`

| 文件 | 说明 |
|---|---|
| `Artoria.dll` | 编译产物（Release，.NET 9，**144,384 字节**，当前版本 2027-01-01，SHA-256 `E437D79B08750DF96ADD1E0A8639CA41F7C31D71A74D773F74307D2C88EEFE48`；含 2026-12-31 的全部功能与 2027-01-01 的战斗机制/动画同步重做，见 3.10） |
| `Artoria.json` | 模组清单（id、版本、依赖 BaseLib 3.4.10、min_game_version 0.115.0） |
| `Artoria.pdb` | 调试符号（可选，随构建生成） |
| `README.md` | 本文件（交付说明 + 测试报告） |
| `src/` | 全部源码（见下表） |
| `assets\saber\spine\` | 阿尔托莉雅（Saber）FGO Spine 战斗动画资源：`saber.atlas`、`saber.spine-json`（28.5 MB）、`saber.png`（3.6 MB）；复制自参考模组 3858259764 的 `assets/saber/spine`，**部署模组时必须与 DLL 一起复制**（见 3.6 节） |
| `assets\saber\ui\` | Saber 选人/头像素材（约 6.1 MB）：`selection.png`（1936×1119 选人背景）、`portrait.png`（512×724 选人按钮立绘）、`face.png`（128×128 圆角头像，由原方形本地加 22px 圆角）、`face_outline.png`（128×128 白色剪影轮廓，本地生成）、`face_source.png`（原方形参考图，不参与显示）、`battle.png`（256×256，备用）；复制/处理自参考模组 `assets/saber`（见 3.7 节） |
| `obj/` | 构建中间产物（非交付内容，可删除） |

### 源码 `src/`

| 文件 | 职责 |
|---|---|
| `Artoria.csproj` | net9.0 类库；引用游戏目录的 `sts2.dll`/`GodotSharp.dll`/`0Harmony.dll` 与 `BaseLib.dll`（不复制到输出） |
| `NuGet.config` | 清空包源，离线构建 |
| `ModEntry.cs` | 模组入口：初始化 Logger、注册 Harmony 补丁并 PatchAll |
| `Cards/ArtoriaCard.cs` | 卡牌基类：`MaxUpgradeLevel=2`、`+`/`++` 标题、`{LevelNote}` 当前等级机制说明注入 |
| `Cards/ArtoriaBasicCards.cs` | 起始基础牌：`StrikeArtoria`（打击）、`DefendArtoria`（防御），支持两次强化 |
| `Cards/KnightsCounterCard.cs` | 骑士王的迎击（能力，1 费，罕见） |
| `Cards/KingsGuardCard.cs` | 王之守护（能力，1 费，罕见，消耗） |
| `Cards/ManaBurstCard.cs` | 魔力放出（技能，**0 费**，罕见；2027-01-01 起不再获得/返还能量，每次攻击后获得临时力量，`+` 1→2、`++` 2→3） |
| `Cards/InvisibleAirCard.cs` | 风王结界（能力，1 费，罕见；基础/`+` 消耗、`++` 移除消耗；施加 `InvisibleAirPower` 承载反击模式：1/3/4 击） |
| `Cards/StrikeAirCard.cs` | 风王铁槌（攻击，1 费，罕见，消耗；2027-01-01 起 `fsm_attack_ex` 播到 Spine `ATTACK_HIT` @1.5s 才结算伤害） |
| `Cards/InstinctCard.cs` | 直感（技能，1 费，罕见） |
| `Cards/ExcaliburCard.cs` | Excalibur 宝具卡（Token 攻击，基础 2 费 / `+` 与 `++` 1 费；保留 + 消耗；最新强化：`+` 降 1 费、`++` 每点辉光 2→3、最低辉光始终 8；`OnPlay` 异步等待完整宝具演出，在 12.2s 命中节点消耗辉光/结算/生成新牌，见 3.10） |
| `Cards/KnightsChallengeCard.cs` | 骑士的挑战（技能，1 费，罕见，选择一名敌人；2026-12-31 新增） |
| `Cards/UnmovingCard.cs` | 不动如山（技能，1 费，罕见；2026-12-31 新增） |
| `Cards/CounterStanceCard.cs` | 反击架势（技能，1 费，罕见；2026-12-31 新增） |
| `Character/ArtoriaCharacter.cs` | 角色模型：75 起始生命、起始牌组、起始遗物、卡池/遗物池/药水池、中文文案 |
| `Character/ArtoriaCardPool.cs` | 卡池（蓝色，复用原版能量图标路径） |
| `Character/ArtoriaRelicPool.cs` | 遗物池 |
| `Character/ArtoriaPotionPool.cs` | 药水池 |
| `Powers/ArtoriaPower.cs` | 自定义 Power 基类（Buff、图标复用原版 Power 图） |
| `Powers/CounterPower.cs` | 反击核心（常驻战斗内 Buff）：每敌每回合最多 3 **组**反击请求计数（`TryReserve`/`GetUsed`）、完全格挡加成、集火（目标/剩余阶段/额外伤害）；`AfterAttack` 调用 `CounterPhase.CollectFromAttackAsync` 收集、`AfterSideTurnEnd(Enemy)` 调用 `CounterPhase.RunIfNeededAsync`；2027-01-01 重做，不再在 `AfterDamageReceived` 即时反击 |
| `Powers/CounterPhase.cs` | **2027-01-01 新增**：统一反击阶段管理器。按完整 `AttackCommand.Results` 收集请求（同一 command 幂等）、王之守护/迎击合并、不动如山额外一组、逐组逐击命中结算、所有请求后结算架势++终结、统一清理（架势/剩余不动如山/集火阶段/魔力放出光环/临时力量扣回）、`Describe` 调试摘要 |
| `Powers/InvisibleAirPower.cs` | **2027-01-01 新增**：风王结界的战斗内持续状态（`BestLevel` 0/1/2 → 每组反击 1/3/4 次独立攻击）；真实机制不再由动画标记承担；`CounterHits(owner)` 供 CounterPhase 读取 |
| `Powers/KingsGuardPower.cs` | 王之守护：伤害分担（`ModifyDamageAdditive` + `AfterDamageGiven` 逐段转移，经自身格挡）；2027-01-01 起不再在逐段伤害钩子中反击，盟友受击的请求由 CounterPhase 在整次 `AttackCommand` 后收集（与迎击合并为同一组） |
| `Powers/GlowPower.cs` | 辉光（战斗内 Buff 资源） |
| `Powers/ManaBurstAuraPower.cs` | 魔力放出光环：每次攻击后给临时力量（主动攻击按整次 AttackCommand 一次；反击每击一次）；2027-01-01 起**不在玩家回合结束清除**，持续到反击阶段结束，由 CounterPhase 清理 |
| `Powers/ManaBurstStrengthPower.cs` | 临时力量：持续到整个敌方回合与反击阶段结束；阶段末尾由 CounterPhase 调用 `ExpireAsync` 统一移除并扣回力量 |
| `Powers/InsightGuardPower.cs` | 直感：登记某敌人本回合要添加的负面牌张数，生成时立即移除 |
| `Powers/CounterStancePower.cs` | 反击架势：每次反击攻击额外伤害（`Amount`）、`++` 终结倍率/本回合实际触发组数；2027-01-01 起终结伤害改由 CounterPhase 在**所有请求完成后**播放 `fsm_attack_ex` 并于命中时结算，随后清除（自身 `AfterSideTurnEnd` 只是统一阶段入口） |
| `Powers/UnmovingPower.cs` | 不动如山：下一次完全格挡敌人攻击（按整个 `AttackCommand` 判定）时额外产生一组反击请求（CounterPhase 收集时消耗层数并入队）；剩余层数在统一阶段末尾清除（2026-12-31 新增，2027-01-01 改为请求制） |
| `Relics/ArtoriaRelic.cs` | 遗物基类（自定义图标键） |
| `Relics/ExcaliburRelic.cs` | 固有遗物 Excalibur：战斗开始发牌 + 辉光获取统计 |
| `Relics/AvalonRelic.cs` | 阿瓦隆：格挡保留、复活、篝火恢复 |
| `Relics/FarAvalonRelic.cs` | 遥远的理想城：篝火双锻造选项 |
| `Patches/TestScenarioGatePatch.cs` | 测试辅助：仅在环境变量 `ARTORIA_TEST_SCENARIO=1` 或模组目录存在 `test_scenario.flag` 时放开游戏自带 ScenarioRunner；正常游玩不生效 |
| `Visuals/ArtoriaUiArt.cs` | 选人界面与头像（纯表现层）：从 `assets/saber/ui` 加载散装 PNG（`Image.LoadFromFile` + `ImageTexture`）；Harmony 显示层补丁把 `CharacterModel.IconTexture/IconOutlineTexture/Icon`、`NCharacterSelectButton.Init/InitAsRotating`、`NCharacterSelectScreen.SelectCharacter` 的显示替换为 Saber（只在 `ArtoriaCharacter` 时生效）；并含 `ARTORIA_UI_AUTOSHOT=1` 测试截图钩子与 `uidump` 的资源存在性自检 |
| `Anim/SaberSpine.cs` | 加载 Saber Spine 资源（atlas/spine-json/skeleton data）并在阿尔托莉雅自己的 `NCreatureVisuals` 下挂载 `SpineSprite`，隐藏原铁甲战士 `%Visuals`（不改铁甲战士资源、不影响其他角色） |
| `Anim/ArtoriaClips.cs` | **2027-01-01 新增**：动画资源与战斗逻辑之间的唯一映射表 `ClipSpec`（Spine 动画名、命中事件名、命中秒数、总时长）；命中时点来自 `saber.spine-json` 的 `ATTACK_HIT`/关键帧（attack_b 0.9333s、fsm_attack_ex 1.5s、spell02 1.0667s、spell 0.4667s、NP_actor 12.2s）；`CounterClip(i,total)` 给出 1/3/4 段剑击组合；替换动画库时只改此表 |
| `Anim/ArtoriaAnimator.cs` | 用原版 `CreatureAnimator`/`AnimState` 构建**兜底**状态机：待机 stand、受击 hurt、技能 spell/spell02、攻击 attack_b/fsm_attack_ex、宝具 noble；2027-01-01 起普通攻击、重击、反击、宝具由 `ArtoriaAnim` 直接驱动 Spine（不再用 AnimState 队列排队三连/四连）；Attack 条件分支仍保留作为兜底且宝具期间返回 false |
| `Anim/ArtoriaAnim.cs` | **2027-01-01 重写为可等待的 Spine 演出驱动**：订阅 `animation_event`（`ATTACK_HIT` 计数）、直控 `SpineAnimationState.SetAnimation`、基于轨道 `track_time` 的命中等待（支持暂停/时间缩放/Instant 跳过/事件缺失时的时间轴兜底/停滞与超时/被其它触发中断/死亡/节点销毁/战斗结束）；`PerformAttackAsync`（普通与重击）、`PerformCounterAsync`（1/3/4 击串行，每击等待命中）、`PlayNobleAsync`（完整 NP_actor 17.5s、12.2s 命中、死亡中断、onHit 恰好一次）；`ShouldSwallowTrigger` 宝具期间吞掉普通动画触发、`ShouldProtectCombat` 挂起战斗结束判定；位移 Tween 与 `ARTORIA_ANIM_TRACE=1` 毫秒级调试追踪（`+ms=`） |
| `Patches/ArtoriaDeathPatch.cs` | 动画触发保护 + 死亡表现：Harmony **Prefix** 调用 `ArtoriaAnim.ShouldSwallowTrigger`（宝具演出进行中时跳过 `NCreature.SetAnimationTrigger`，普通受击/技能/攻击/Idle 均不能覆盖 NP_actor，`Dead` 仍放行）；**Postfix** 调用 `ArtoriaAnim.NotifyExternalTrigger`（`Dead` 终止宝具、其它触发取消位移归位；宝具进行中不清标记），并在 `Dead` 时对 `ArtoriaSaberSpine` 做倾斜倒下补间 |
| `Patches/ArtoriaNoblePatch.cs` | **2027-01-01 新增**：Harmony Postfix `Hook.ShouldStopCombatFromEnding`——宝具演出期间返回 true，使 `CombatManager.IsCombatEnding`/`IsOverOrEnding` 为 false，即使一击击杀全部敌人也不会提前 `EndCombatInternal` 切场景；演出结束（含异常终止）后保护计数清零、恢复正常结算 |
| `Testing/ArtoriaConsoleCmd.cs` | 测试辅助：DebugOnly 控制台命令 `artoria ...`（`state` 含 `phase={...}`/`anim={...}`、`phase`、`phaserun`/`phaserunbg`、`phasereset`、`nextturn`、`clearblock`、`hit`、`enemyattack`（真实 AttackCommand 打玩家）、`enemyattackall`（真实 AttackCommand 打全体对手含盟友）、`allyattack`（真实 AttackCommand 只打盟友）、`trigger <name>`（模拟受击/技能等外部触发）、`ally`、`kill`、`card`/`play`、`desc`、`texts`、`uidump`、`spinetest` 等）；正常游玩不触发 |
| `Testing/SpineAtlasProbe.cs` | 测试辅助：`artoria spinetest <atlas> <spine-json>` 用游戏内置 spine-godot 运行时尝试加载 model-maker 导出的 Spine 工程（`SpineAtlasResource` / `SpineSkeletonFileResource` / `SpineSkeletonDataResource` / `SpineSprite`），结果写 `ArtoriaTests\spinetest_result.txt`（见 3.8） |

### 测试资产（不属于模组交付物，位于 `D:\AI\work\ArtoriaTests\`）

- 场景脚本 `*.txt` 与实机日志 `*.log`（见第六节）。
- `D:\AI\work\tools\setup-artoria-testenv.ps1`：一次性初始化**隔离测试实例**（硬链接游戏文件 + 独立 mods + 私有用户数据 + 测试专用 AppID 480）。
- `D:\AI\work\tools\run-artoria-scenario.ps1`：在隔离测试实例里跑 ScenarioRunner 并收集日志；可在你正常游玩的同时运行，不会结束你的游戏进程，也不动你的 mods、设置、存档或 Steam 云。

---

## 三、角色与卡牌实现说明

### 3.1 角色：阿尔托莉雅

- 起始生命 **75**。
- 起始牌组：**4×打击（StrikeArtoria）、4×防御（DefendArtoria）、1×骑士王的迎击、1×直感**。
- 起始遗物：**Excalibur**（固有）。
- 卡池/遗物池/药水池均已注册；卡池标题 `Artoria`，主题色蓝色。
- 角色模型、卡牌、Power、遗物全部通过 BaseLib 的 `ModelDb` 自动注册，Mod 初始化时由 BaseLib 扫描（`[Pool]` 特性标注到池）。

### 3.2 亚瑟王传奇：所有卡牌可强化两次

实现方式（不复制卡牌伪装二次强化）：

| 环节 | 做法 |
|---|---|
| 上限 | `ArtoriaCard` 覆写 `MaxUpgradeLevel => 2`；原版 `IsUpgradable`/`CurrentUpgradeLevel < MaxUpgradeLevel` 自动生效 |
| 数值 | 每张卡在 `OnUpgrade()` 中按 `CurrentUpgradeLevel` 分支：`1` 走第一次强化，`>=2` 走第二次强化，并分别调用 `DynamicVar.UpgradeValueBy`、`EnergyCost.UpgradeBy`、`RemoveKeyword` |
| 显示 | 基类覆写 `Title`：等级 1 显示 `+`，等级 2 显示 `++`。**卡面只显示当前等级已经生效的效果**：数值由 `{X:diff()}` 随 `DynamicVars` 当前值自动变化（战斗中的格挡值还会按敏捷等原版规则显示）；机制变化（如直感 `++` 改为全体）通过基类注入的 `{LevelNote}` 只在对应等级出现。升级预览沿用原版：游戏克隆卡牌并 `UpgradeInternal` 到下一档后取描述，数值差异以绿色高亮，机制性变化显示下一档文本。卡面不再附加「强化（+）/（++）」预告文字 |
| 存档 | 仅依赖原版 `CurrentUpgradeLevel` 的序列化与读档时按等级重放升级（`UpgradeInternal`/`FinalizeUpgradeInternal`），未新增存档字段 |
| 特殊生成牌 | 风王铁槌、Excalibur 与普通牌一样继承 `ArtoriaCard`（`MaxUpgradeLevel=2`），可正确显示 `+`/`++` 并走同一升级逻辑 |
| 起始基础牌 | 打击/防御为模组自有的 `StrikeArtoria`/`DefendArtoria`，同样可强化两次（+3，再 +3） |

> 说明：原版卡（其他角色或事件给的通用牌）仍遵循原版一次强化上限；「两次强化」只适用于本模组的 `ArtoriaCard` 家族（含 2 张起始基础牌、原 6 张核心牌 + 2026-12-31 新增的 3 张辅助技能牌、3 张生成/宝具牌）。

> **卡面文案规则（2026-12-31 晚二次精简）**：已移除 `{TierText}` 与手写关键字，并按 `任务要求.md` 的最终文案统一精简（完整文本见 3.9）：
> - 未强化卡面只写基础效果与基础数值；`+`、`++` 卡面由动态变量 `{X:diff()}` 显示当前等级数值（直感 6→9→9 格挡；迎击 6→9→12 格挡、反击 2→3→3、完全格挡额外 2→2→3；铁槌 75%→90%→100% 且费用 1→1→0；魔力放出 1→1→2 能量与 1→2→2 临时力量；结界 1→1→2 敏捷与 6→9→9 格挡；不动如山 8→11→11 格挡；架势每次反击 +2→+4→+4）。
> - 只有真正存在机制变化的等级才出现对应文字（`LevelNote`，只描述当前等级已生效的机制）：直感 `++`「对所有敌人分别生效。」；风王结界 `++`「生成的「风王铁槌」获得一次强化。」；骑士的挑战 `+` 起「每次反击额外造成 2 点伤害。」、`++` 起「接下来两次反击阶段中……」；不动如山 `++`「这次额外反击造成的伤害提高 3 点。」；反击架势 `++`「反击阶段结束时，对所有敌人造成伤害，每次反击触发造成 2 点伤害。」。王之守护 `++` 只是移除消耗关键字（不再有额外文字说明）。
> - 「消耗」「保留」等关键字由游戏根据 `CanonicalKeywords` 自动追加（卡面金色显示），不写进正文。
> - 升级预览（牌组/奖励界面的升级对比、牌组选牌预览等）走原版 `CloneCard` + `UpgradeInternal` + `GetDescriptionForUpgradePreview`：预览卡是下一档模型，因此显示下一档的数值与 `LevelNote`，数值差异为绿色；已满 `++` 的卡不可再预览升级。

### 3.3 六张核心卡牌（原有，均未改动）

#### 骑士王的迎击 — 能力，1 费，罕见

| 等级 | 格挡 | 反击基础伤害 | 完全格挡额外伤害 |
|---|---|---|---|
| 基础 | 6 | 2 | +2 |
| `+` | 9 | 3 | +2 |
| `++` | 12 | 3 | +3 |

- 打出：先获得格挡，再对自己施加 `CounterPower`（Amount = 反击基础伤害），设置 `SelfRetaliateEnabled=true`、`FullBlockBonus = max(现有, 本次)`；`CounterPower` 为叠层（Counter）Power，重复打出会叠加反击基础伤害。
- 触发条件：阿尔托莉雅本人受到 **敌人** 的 **攻击型（powered）** 伤害后，在 `AfterDamageReceived` 中对攻击者反击；完全格挡（`WasFullyBlocked`）时反击伤害加上 `FullBlockBonus`。
- 多段攻击：每段独立结算、独立触发，但受「每个敌人每回合最多 3 次」限制（`CounterPower._used[attacker]`，在 `AfterSideTurnStart(Enemy)` 清零）。
- 多个敌人分别计数（字典按攻击者分键）。
- 反击伤害通过 `CreatureCmd.Damage(..., ValueProp.Move, dealer=阿尔托莉雅, cardSource=null)` 结算：吃力量/易伤等攻击修正，但不属于玩家打出的牌（没有 `CardPlay`/`CardSource`）。
- 自触发保护：反击的 dealer 是阿尔托莉雅本人，不满足「敌人攻击」条件，不会再次触发迎击或王之守护的反击；反击也不会触发辉光。

#### 王之守护 — 能力，1 费，罕见，消耗

| 等级 | 每次打出增加分担 | 上限 | 关键字 |
|---|---|---|---|
| 基础 | +10% | 40% | 消耗（Exhaust） |
| `+` | +15% | 40% | 消耗 |
| `++` | +15%（继承 `+` 的成长） | 40% | **无消耗**，可再次打出继续叠加 |

- 打出：把分担比例加到 `KingsGuardPower`（叠层，Amount=当前分担%），已达上限则不再增加；若没有 `CounterPower` 则以基础反击伤害 2 点建立反击核心（此时 `SelfRetaliateEnabled=false`、`FullBlockBonus=0`：只在盟友受击时反击）。
- 分担机制（`KingsGuardPower`）：
  - `ModifyDamageAdditive`：同侧其他友方生物（`c != Owner && c.Side == Owner.Side`）受到敌人 powered 攻击时，额外修正 `-floor(该次伤害 × 分担% / 100)`，并记录到 `_pendingTransfer[目标]`；
  - `AfterDamageGiven`：同一次攻击结算后取出记录，把转移量以 `CreatureCmd.Damage(..., ValueProp.Unpowered, dealer=阿尔托莉雅)` 打到自己身上——**正常经过阿尔托莉雅自身的格挡判定**，盟友只承担剩余伤害，被转移的伤害不会重复计算；
  - 随后对攻击者调用共享 `CounterPower.Retaliate(..., fullyBlocked=false)` 一次——与骑士王的迎击**共用同一份 `_used` 计数**（每敌每回合 3 次）。
  - 取整：转移量向下取整；分担 10% 时 20 点伤害转移 2 点、6 点伤害转移 0 点（实测）。
  - 「盟友」定义：与阿尔托莉雅同侧的其他友方生物。**单机正常战斗中通常不存在同侧其他生物**；本模组没有添加召唤物，因此该效果主要在多人联机队友或其它模组提供的友方生物场景下生效（本地逻辑已通过把原版教主加入玩家侧的方式实测，见第六节）。

#### 魔力放出 — 技能，1 费，罕见

| 等级 | 获得能量 | 每次攻击后临时力量 | 消耗 |
|---|---|---|---|
| 基础 | 1 | +1 | 否 |
| `+` | 1 | +2 | 否 |
| `++` | 2 | +2 | 否 |

- 能量用原版 `PlayerCmd.GainEnergy` 获得（即游戏原本的能量，不是新资源）。
- 施加 `ManaBurstAuraPower`（本回合同侧光环，可叠层：多次打出每次各贡献一份力量）：其 `AfterAttack` 在 `command.Attacker == Owner` 时给拥有者 `ManaBurstStrengthPower`（数值=光环层数）。
- 触发按 **一次 AttackCommand** 计：原版多段攻击（例如双打击）是一次 `AttackCommand` 多段伤害，只触发一次力量（实测）；自动反击通过 `ManaBurstAuraPower.NotifyAttackCompleted` 在每次反击结算后同样触发。
- 临时力量 `ManaBurstStrengthPower`：生效时同步给自己施加原版 `StrengthPower`（所以主动攻击与反击都真实吃到力量加成）；在 `AfterSideTurnEnd`（`side == Enemy`）时移除并扣回对应的力量——因此持续整个玩家回合与敌方回合，直至敌方回合结束；不会留到下一个玩家回合。
- 光环 `ManaBurstAuraPower` 在玩家回合结束时移除（`AfterSideTurnEnd(side == Player)`）。

#### 风王结界 — 能力，1 费，罕见，消耗

| 等级 | 敏捷 | 格挡 | 生成的牌 |
|---|---|---|---|
| 基础 | 1 | 6 | 风王铁槌（未强化） |
| `+` | 1 | 9 | 风王铁槌（未强化） |
| `++` | 2 | 9 | 风王铁槌自带一次强化（`+`） |

- 打出顺序：先 `CreatureCmd.GainBlock`（本张牌给的格挡不受自己这次新获得的敏捷影响），再 `PowerCmd.Apply<DexterityPower>`。
- `combatState.CreateCard<StrikeAirCard>(Owner)` 生成新实例，按 `GeneratedLevel` 逐次执行 `UpgradeInternal()`/`FinalizeUpgradeInternal()`（`++` 时为 1 次），然后 `CardPileCmd.AddGeneratedCardToCombat(..., PileType.Draw, Owner, Bottom)` 加入抽牌堆底。
- 每次打只生成 1 张，不复制牌堆中已有牌；本牌消耗，铁槌也消耗 → 循环是「消耗一张、生成一张」，不会无限复制或无限触发。
- 关键字 Exhaust（消耗）。

#### 风王铁槌 — 攻击，1 费，罕见，消耗

| 等级 | 费用 | 伤害倍率（当前格挡） |
|---|---|---|
| 基础 | 1 | 75% |
| `+` | 1 | 90% |
| `++` | **0** | **100%** |

- 伤害：`floor(当前格挡 × 倍率 / 100)`，用打出时的格挡值；之后作为一次普通攻击伤害走 `DamageCmd.Attack(...).FromCard(this, cardPlay).Targeting(target)`——只乘这一次倍率，之后仅吃力量/易伤等原版攻击修正。
- 不消耗格挡（不调用任何 LoseBlock）。
- 生成 1 张风王结界到抽牌堆底（`CreateCard<InvisibleAirCard>` + `AddGeneratedCardToCombat(Draw, Bottom)`）；自身消耗。
- `++` 的两次改动：倍率 90%→100%（`Percent` +10）且费用 1→0（`EnergyCost.UpgradeBy(-1)`）。

#### 直感 — 技能，1 费，罕见

| 等级 | 目标 | 攻击意图 | 防御/强化意图 | 减益意图 | 添加负面牌意图 | 其他意图 |
|---|---|---|---|---|---|---|
| 基础 | 选一名敌人 | 6 格挡 | +1 临时力量 | 1 层神器 | 阻止该敌本次行动添加的 1 张负面牌 | 无效果 |
| `+` | 选一名敌人 | 9 格挡 | +2 临时力量 | 2 层神器 | 阻止 2 张 | 无效果 |
| `++` | **对所有敌人分别生效**（无需选目标，`TargetType.AllEnemies`） | 每个敌人各自按其意图独立结算，数值同 `+` | 同左 | 同左 | 同左 | 同左 |

- 意图识别：读取 `monster.NextMove?.Intents` 中所有意图：

  ```text
  IntentType.Attack / DeathBlow → 格挡
  IntentType.Defend / Buff      → 临时力量（ManaBurstStrengthPower，本回合攻击后力量体系同源）
  IntentType.Debuff / DebuffStrong / CardDebuff → ArtifactPower（神器）
  IntentType.StatusCard          → 登记阻止该敌人添加的负面牌
  其他/未识别 → 忽略，不误触发
  ```

- 临时力量来自本模组 `ManaBurstStrengthPower`（其持续到敌方回合结束；直感给的临时力量同样遵循这个时长）。
- 阻止负面牌：`InsightGuardPower.AddBlock(owner, enemy, count, source)` 记录「该敌人本次行动要添加的负面牌张数」；在 `AfterCardGeneratedForCombat(card, creator)` 中，若是本玩家因敌人行动新生成的状态/诅咒牌、且战斗状态中正有该敌人在执行行动（`Monster.IsPerformingMove`）且其剩余阻止数 > 0，则立即把这张新牌从战斗移除并扣 1 次。只影响本次行动新生成的牌，不会移除牌组/手牌中已有的负面牌。
- `++`：`TargetType` 覆写为 `AllEnemies`，`OnPlay` 遍历 `combatState.GetOpponentsOf(me)` 对每个敌人分别调用结算逻辑；各敌人的意图独立判断。

### 3.4 三张辅助技能牌（2026-12-31 新增）

> 三张牌都是 `ArtoriaCard` 子类（技能，1 费，罕见，不消耗），自动注册进 Artoria 卡池并支持两次强化（`MaxUpgradeLevel=2`，`+` / `++`）。**没有改动任何既有卡牌的效果、数值、费用或反击触发规则**；共享反击逻辑仍然只有 `CounterPower.Retaliate` 一处，新卡只是在它上面加目标/伤害加成/计数，没有复制第二套反击实现。

#### 骑士的挑战 — 技能，1 费，罕见，选择一名敌人

| 等级 | 集火机制 | 每次反击额外伤害 | 集火持续 |
|---|---|---|---|
| 基础 | 接下来一次反击阶段，所有反击集中攻击所选敌人 | 0 | 1 个反击阶段（到下一个敌方回合结束） |
| `+` | 同上 | **+2** | 1 个反击阶段 |
| `++` | 同上 | **+2**（继承 `+`） | **2 个反击阶段**（当前 + 下一次） |

- 实现：共享的 `CounterPower` 增加三个战斗内字段 `FocusTarget / FocusStagesRemaining / FocusDamageBonus`，由 `KnightsChallengeCard.OnPlay` 调用 `SetFocus(目标, 阶段数, 加成)`。没有 `CounterPower` 时按「王之守护」的既有约定以基础反击伤害 2 建立核心（`SelfRetaliateEnabled=false`：集火本身不开启受击自动反击）。
- 生效方式：`CounterPower.Retaliate` 里统一生效——只把伤害对象从「触发反击的攻击者」换成集火目标，并把 `FocusDamageBonus` 加到伤害上。迎击（含完全格挡加成）、王之守护、不动如山的额外反击全都走同一个 `Retaliate`，所以都受集火与加成影响；触发条件、每敌每回合 3 次上限（仍按触发反击的敌人计数）、`ValueProp.Move` 的伤害修正（力量/易伤等）都不变。
- 阶段结算：`CounterPower.AfterSideTurnEnd(side == Enemy)` 时消耗 1 个阶段（`++` 的 2→1，基础 / `+` 的 1→0），到 0 时清空 `FocusTarget / FocusStagesRemaining / FocusDamageBonus`。同一时间只保留最新一次打出的目标与阶段（再次打出会覆盖）。
- 目标失效的安全处理：每次实际发动反击前检查集火目标是否仍存活、仍属于同一个战斗的敌方且未被移出战斗；失效则清空集火并回退为攻击者本人——这次反击照常结算，不报错、不丢失。典型场景：目标在反击阶段前被击杀/离场（实测 `challenge_c`）。
- **没有改变反击触发次数上限**：`MaxPerEnemyPerTurn = 3` 与 `_used` 字典原样保留，且计次仍按触发反击的敌人（不是集火目标）。

#### 不动如山 — 技能，1 费，罕见

| 等级 | 格挡 | 下一次完全格挡时的额外反击 | 这次额外反击的额外伤害 |
|---|---|---|---|
| 基础 | 8 | 1 次 | 0 |
| `+` | **11** | 1 次 | 0 |
| `++` | 11 | 1 次 | **+3** |

- 实现：打出先 `CreatureCmd.GainBlock`（8/11/11），再施加本模组 `UnmovingPower`（`Amount` = 可触发层数，每次打出 1 层；`BonusDamage` 记录 `++` 的额外伤害，取最大）。没有 `CounterPower` 时，额外反击按共享核心的既有约定以基础反击伤害 2 建立一次性结算能力（`SelfRetaliateEnabled=false`）。
- 「完全格挡」的判定（按整个攻击动作）：`UnmovingPower.AfterAttack(AttackCommand)` 在**整次 `AttackCommand` 结束时只触发一次**；只统计该命令 `Results` 里 `Receiver == 阿尔托莉雅` 的伤害段——要求至少有一段命中，且所有命中段的 `UnblockedDamage`（实际未格挡的生命伤害）之和为 0。只要任意一段打掉了生命，整次攻击就不算完全格挡，Power 保留到下一次符合条件的攻击。因此多段攻击不会逐段重复触发，也不会因「第一段恰好被挡住」就提前触发（实测：两段全格挡只反击 1 次；一段被挡、一段破防则一次都不触发）。
- 触发：先消耗一层（单层即移除；多层减 1 层），再调用 `CounterPower.Retaliate(choiceContext, attacker, fullyBlocked: false, extraDamage: bonus)`——直接进入现有结算：共享上限、集火、反击架势加成、`Flash` 与伤害结算全部一致。`extraDamage` 是 `Retaliate` 新加的可选参数（默认 0，既有调用不受影响）。这次额外反击计入共享上限（实测：有迎击时正常反击 1 次 + 额外反击 1 次，`_used` 计到 2；同一敌人已满 3 次时额外反击被上限拦截，不动如山仍按「触发即消耗」移除）。
- 不会因反击伤害本身再次触发：反击走 `CreatureCmd.Damage`（不是 `AttackCommand`），且 `AfterAttack` 只接受 `Attacker.IsMonster` 且与阿尔托莉雅不同侧的攻击者；玩家主动打出的攻击牌同样不触发（实测 `TWIN_STRIKE` 两段后 Power 仍在、没有反击）。
- 持续期：从打出起持续到下一个敌方回合结束；`AfterSideTurnEnd(side == Enemy)` 时若仍未触发则过期清除（「本回合中」覆盖即将到来的敌方回合，沿用魔放临时力量的同一口径）。

#### 反击架势 — 技能，1 费，罕见

| 等级 | 每次反击额外伤害（持续到下一个敌方回合结束） | 反击阶段结束（敌方回合结束）的额外伤害 |
|---|---|---|
| 基础 | **+2** | 无 |
| `+` | **+4** | 无 |
| `++` | **+4**（继承 `+`） | 仅当本回合实际触发过反击：对所有敌人造成「累计触发次数 × **2**」点伤害，只结算一次 |

- 实现：`CounterStancePower`（`Amount` = 每次反击的额外伤害，`Counter` 叠层，多次打出可累加；`FinishPerTrigger` 记录 `++` 的终结倍率；`RetaliateCount` 记录本回合实际触发次数）。`CounterPower.Retaliate` 通过 `CounterStancePower.GetBonusDamage(Owner)` 把 `Amount` 加到每次反击伤害里；每次**真正完成**一次反击伤害后调用 `CounterStancePower.NotifyRetaliate(Owner)` 让 `RetaliateCount++`——一次 `Retaliate` 调用 = 一次反击触发，不按伤害动画段数、也不按伤害数值计；被上限拦截而没有发生的反击不计数。因此基础 / `+` / `++`、不动如山的额外反击、王之守护触发的反击都会计入「累计触发次数」。
- 终结：`CounterStancePower.AfterSideTurnEnd(side == Enemy)` 时，若 `FinishPerTrigger > 0 && RetaliateCount > 0`，对场上所有存活敌人各造成一次 `RetaliateCount × FinishPerTrigger` 的 `ValueProp.Move` 伤害（dealer = 阿尔托莉雅、无卡牌来源），随后移除本 Power；`RetaliateCount == 0`（本回合没有触发过反击）时**不造成任何伤害**、同样清除；没有终结效果的等级（基础 / `+`）也在敌方回合结束时清除架势状态。终结伤害按反击事件次数算（实测 1 次 → 2 点；3 次 → 6 点，对全体存活敌人生效），整个回合只结算一次。
- 范围：架势只影响本回合（到下一个敌方回合结束）；反击仍只在原有时机按原规则发生（`SelfRetaliateEnabled`、每敌每回合 3 次上限等都不变）。
- 与其他系统的关系：「反击架势」的加成与终结伤害都通过 `Retaliate` 的既有 `CreatureCmd.Damage(..., ValueProp.Move, Owner, null, null)` 结算，吃力量/易伤等常规攻击修正；不带 `CardSource`/`CardPlay`，不算打出牌、不触发辉光的「打出牌」或「对敌人造成伤害」统计（与原有反击一致）。

### 3.5 遗物

#### Excalibur（固有遗物，起始遗物）

- **战斗开始**（`BeforeCombatStart`）：清空本模组统计缓存；若身上还有 `GlowPower` 则移除（每场从 0 开始）；用 `combatState.CreateCard<ExcaliburCard>(player)` 生成一张宝具卡，`AddGeneratedCardToCombat(..., PileType.Hand, player, Top)` 固定加入手牌。
- **辉光获取**（`AfterCardPlayed`，只处理拥有者自己打出的牌）：
  - 每打出一张（非 Excalibur 宝具）牌：基础 **+1**；
  - 该牌没有对敌人造成实际生命伤害：再 **+1**（`AfterDamageGiven` 记录：`dealer == 拥有者`、`cardSource.Owner == 拥有者`、`result.UnblockedDamage > 0`、`target.IsMonster`，按卡牌对象记布尔）；
  - 该牌给予了拥有者正面状态增益：再 **+1**（`AfterPowerAmountChanged` 记录：`power.Owner == 拥有者`、`power.Type == PowerType.Buff`、`amount > 0`、`cardSource.Owner == 拥有者`，按卡牌对象记布尔）；格挡不是 Power → **不算**；
  - 合计最多 3 点，按「该牌是否做到」计一次，不按攻击段数。多段牌只结算一次 `AfterCardPlayed`；反击等自动效果没有 `CardPlay`，不触发本方法、也不计入辉光。
  - `GlowPower`（Buff，Counter）由遗物在 `AfterCardPlayed` 中 `PowerCmd.Apply` 增加。
- **Excalibur 宝具卡**（Token 攻击，2 费，目标全体敌人，关键字 **保留 + 消耗**）：
  - 可打出条件：`IsPlayable` 覆写为「辉光 ≥ GlowCost」；不足 8 点时不可打出（实测 canplay=False）。
  - 打出：二次校验后 `PowerCmd.Remove<GlowPower>` 消耗**全部**辉光；`DamageCmd.Attack(辉光×DamagePerGlow).FromCard(...).TargetingAllOpponents(combatState)` 对全体敌人造成伤害；随即 `combatState.CreateCard<ExcaliburCard>(Owner)` 并加入手牌顶部（新卡同样带保留 + 消耗）；旧卡消耗进消耗堆。
  - 自身不触发辉光：`AfterCardPlayed` 遇到 `card is ExcaliburCard` 直接清除统计并返回。
  - 强化（同一基类两条分支）：`+` 每点辉光伤害 2→3；`++` 最低辉光 8→6（伤害保持 `+` 后的每点 3）。**正常游玩中宝具为战斗中生成，不会进入牌组被升级**；两条强化分支按「特殊生成牌也支持两次强化」的要求实现。
  - 卡片描述通过 `{GlowNow}`/`{GlowReady}` 额外参数显示当前辉光与是否可用（`AddExtraArgsToDescription` 读取 `GlowPower.GetAmount`）。

#### 阿瓦隆（特殊遗物，Rare）

- **战斗开始**（`BeforeCombatStart`）：重置本场 `_revivedThisCombat=false`、`_pendingRevive=false`；通过 `PowerCmd.Apply<BarricadePower>` 给自己原版「壁垒」效果 → 原生 `ShouldClearBlock` 返回 false，格挡**不在回合结束时清除**。
- **复活机会**：静态 `SavedSpireField<AvalonRelic,bool>(() => true, "ReviveReady")` 持久化，默认可用；`ShouldDie(creature)`：仅当「是自己 && 在战斗中 && 本场尚未复活 && ReviveReady==true」时，置 `ReviveReady=false`（冷却）、`_revivedThisCombat=true`、`_pendingRevive=true` 并返回 `false`（阻止本次死亡）；其余情况返回 `true`（正常死亡）。
- **复活结算**（`AfterPreventingDeath`）：`CreatureCmd.Heal(creature, max(1, floor(MaxHp×25%)), true)` 恢复 25% 最大生命值；`PowerCmd.Apply<DexterityPower>(..., 2, ...)` 立即获得 **2 点敏捷**。敏捷为战斗内 Power，战斗结束自动消失，不跨战斗。
- **同场只触发一次**：`_revivedThisCombat`；即使冷却被恢复，同场战斗也不再触发。
- **冷却跨战斗**：`ReviveReady` 是 SpireField（随存档持久化），未在篝火恢复前，下一场战斗仍然不可用（实测）。
- **篝火恢复**：`AfterRestSiteHeal`（休息回血后）与 `AfterRestSiteSmith`（锻造后）中，若 `player == Owner` 则 `ReviveReady.Set(this, true)`。由于「遥远的理想城」的每次锻造都会调用 `Hook.AfterRestSiteSmith`，双锻造同样会恢复。

#### 遥远的理想城（特殊遗物，Rare）

- `TryModifyRestSiteOptions`：拥有者篝火选项中的原生 `SmithRestSiteOption` 被替换为 `FarAvalonSmithOption(player)`（`OptionId` 仍为 `"SMITH"`，复用原版标题/图标/描述；`IsEnabled` 与原生一致：牌组存在可升级牌）。
- `FarAvalonSmithOption.OnSelect`：连续两轮执行**原生流程**：`CardSelectCmd.FromDeckForUpgrade(Owner, prefs)`（原生牌组选牌面板、可选 1 张可升级牌、`Cancelable=true`、`RequireManualConfirmation=true`）→ `CardCmd.Upgrade(card, CardPreviewStyle.None)`（原生升级逻辑）→ `Hook.AfterRestSiteSmith(Owner.RunState, Owner)`。两轮之间没有额外限制，因此同一张牌第一轮升到 `+` 后，第二轮仍可再选它升到 `++`（`CurrentUpgradeLevel=1 < MaxUpgradeLevel=2`）；也可以各升一张。已满 `++` 的牌不出现在可选列表；不选/取消即结束。
- 超上限保护：完全依赖原生 `CardModel.IsUpgradable` 与 `CurrentUpgradeLevel < MaxUpgradeLevel`（本模组上限为 2）。
- 不持有该遗物时篝火保持原版一次锻造；也保留原生休息（HEAL）选项不变。未被修改的原版篝火流程不受影响。

---

### 3.6 角色战斗动画表现层（2026-12-31 新增）

> 目标：把阿尔托莉雅（此前复用铁甲战士占位）的默认动作模板替换为 FGO 阿尔托莉雅（Saber）的战斗动作。**只改表现层**：不改卡牌效果、伤害计算、反击触发规则、每敌每回合 3 次上限、回合流程。所有动画切换都是同步的 `NCreature.SetAnimationTrigger` / `CreatureAnimator.SetTrigger`（原版动画状态机），不 await、不阻塞、不产生任何伤害或反击触发事件。

#### 动作资源（找到了哪些阿尔托莉雅动作）

| 来源 | 内容 |
|---|---|
| **阿尔托莉雅参考模组（Fate · 阿爾托莉雅 0.7.44 = `D:\AI\work\3858259764`）** | `assets/saber/spine/` 的 `saber.spine-json`（28.5 MB）、`saber.atlas`、`saber.png`（2048×2048，3.6 MB）。从 `saber.spine-json` 解析出 **7 个 FGO 动画**：`stand`（待机 5.17s，循环）、`hurt`（受击 0.53s）、`attack_b`（剑击 1.9s）、`spell`（举剑/施法 1.97s）、`spell02`（第二种技能/守护 2.3s）、`fsm_attack_ex`（强力连斩/终结 3.17s）、`NP_actor`（宝具演出 17.5s）。参考模组战斗里给 Saber 的卡牌动作槽位映射正好是 `attack_b`（槽 0）/`spell02`（1）/`spell`（2）/`fsm_attack_ex`（3），并用 `stand` 待机、`hurt` 受击、`NP_actor` 宝具——本模组沿用这套动作语义。 |
| **Fate Animation Viewer / FGO 社区动作** | 参考模组的 `saber.spine-json` 就是从 FGO 提取的 Saber 原版战斗 Spine 动画（7 个动作），本轮没有另行导入其它外部模型/动画，也没有新增依赖：不使用参考模组的 `FateSkinsRuntime.dll` 整套运行时（3D mesh 舞台、宝具演出、立绘、配音等），只复制了 `assets/saber/spine/` 三个动画数据文件并自写薄封装。动作语义（Buster 剑击 / 技能施放 / EX 连斩 / 宝具）与 Fate Animation Viewer 展示的 FGO Saber 动作对应。 |

- 资源放置：本模组 `assets/saber/spine/`（与 `Artoria.dll` 同目录；`has_pck=false`，散文件由 `SaberSpine` 用 `Assembly.Location` 定位模组目录后以绝对路径加载：`SpineAtlasResource.load_from_atlas_file` / `SpineSkeletonFileResource.load_from_file` / `SpineSkeletonDataResource`，与参考模组 `SpineBattle.Data` 相同的加载方式）。**部署/分发模组时必须把 `assets\` 与 DLL、JSON 一起复制**（`run-artoria-scenario.ps1`、`setup-artoria-standalone.ps1` 已同步复制）。缺失时 `SaberSpine` 只记录一条 Warn 并回退到原 controller（不崩溃，但会显示铁甲战士原视觉）。
- 许可说明：Saber Spine 资源来自参考模组对 FGO 素材的提取，版权归原权利人（TYPE-MOON / Aniplex 等）；仅在本机个人使用，不再分发/商用。未复制参考模组的代码/DLL 到本模组。

#### 实现方式（沿用原版动画框架，不重写战斗/动画系统）

- **挂载**：覆写 `ArtoriaCharacter.GenerateAnimator(MegaSprite controller, Creature creature)`（原版虚方法，`NCreature._Ready` 在创建玩家视觉后调用它）。`SaberSpine.Attach` 在铁甲战士原视觉节点（`%Visuals` SpineSprite）的父容器 `NCreatureVisuals` 下新增一个 `SpineSprite`（节点名 `ArtoriaSaberSpine`，`set_skeleton_data_res` = Saber 骨架，`Scale=0.5` 与参考模组一致，TextureFilter=Linear），并隐藏原铁甲战士 `%Visuals`（`Hide()` + `VisibilityChanged` 持续压住，防止 `UpdatePhobiaMode` 等再次显示；`%PhobiaModeVisuals` 同样隐藏）。**不改铁甲战士资源、不影响其他角色、不设为全局默认**——只有玩家角色是 `ArtoriaCharacter` 时才会走这套逻辑。
- **驱动**：`ArtoriaAnimator.Create` 返回原版 `CreatureAnimator`（`MegaCrit.Sts2.Core.Animation`），用原版 `AnimState` 状态机；`new CreatureAnimator(initialState, controller)`、`AddAnyState(trigger, state, condition)`、`AnimState.AddNextState` 全部是原版机制。
- **状态机**（`stand` 为循环待机，其余动作播完经 `AddNextState(idle)` 自动回 `stand`）：

| 触发（原版 / 自定义） | 动画（Spine） | 说明 |
|---|---|---|
| `Idle` / `Relaxed` / `Revive` | `stand`（循环） | 待机（低血量时同样 stand；Saber 没有 low_health_loop/relaxed_loop） |
| `Hit` | `hurt` → `stand` | 受击（原版 `CreatureCmd.Damage` 的 Hit 触发） |
| `Dead` | `hurt` 定格 + 倾斜倒下补间 | Saber 没有 die 动画：定格在受伤姿势，`ArtoriaDeathPatch` 在 "Dead" 时对 `ArtoriaSaberSpine` 做 0.5s 顺时针 78° + 下移 22 的补间（纯表现，不改死亡判定） |
| `Attack`（默认） | `attack_b` → `stand` | 普通攻击牌（`StrikeArtoria`；`AttackCommand.FromCard` 的 `TriggerAnim("Attack")`） |
| `Attack`（风王铁槌请求） | `fsm_attack_ex` → `stand` | `StrikeAirCard.OnPlay` 调 `ArtoriaAnim.RequestHeavyAttack`（1.5s 内下一次 Attack 用强力剑击，一次性） |
| `Cast` / `PowerUp` | `spell` / `spell02` → `stand` | 原版通用施法/能力触发（给通用牌等用） |
| `ArtoriaSpell` / `ArtoriaSpell02` | `spell` / `spell02` → `stand` | 自定义：见下方卡牌映射 |
| `ArtoriaHeavy` | `fsm_attack_ex` → `stand` | 反击架势 `++` 回合结束终结伤害的表现 |
| `ArtoriaNoble` | `NP_actor` → `stand`（完整播放 17.5s 后计时器回 `Idle`） | Excalibur 宝具表现；**完整演出不再截断**；播放期间 `Attack` 分支条件为 false，不会被 AttackCommand 的默认攻击动画覆盖 |
| `ArtoriaCounter` | `attack_b` → `spell02` → `spell` → `stand` | **基础反击三连击**（一次实际反击 = 一段三连击表现） |
| `ArtoriaCounterEx` | `attack_b` → `spell02` → `spell` → `fsm_attack_ex` → `stand` | **风王结界 `++` 生效时的四连击**（前三击 + 独立的第四击） |

#### 卡牌动作适配（只在各卡 `OnPlay` 开头加一行同步的表现层调用，不改数值/逻辑）

| 卡牌 | 动画 | 说明 |
|---|---|---|
| 打击（StrikeArtoria） | `attack_b` | 原版 AttackCommand 的 `Attack` 触发（默认） |
| 防御（DefendArtoria） | `spell02` | 举剑守护姿态 |
| 骑士王的迎击（KnightsCounterCard） | `spell` | 举剑应战/反击架势（Saber 没有独立防御动作，用 FGO 技能动作代替） |
| 王之守护（KingsGuardCard） | `spell02` | 守护姿态 |
| 魔力放出（ManaBurstCard） | `spell` | 魔力强化/举剑蓄力 |
| 风王结界（InvisibleAirCard） | `spell02` + 记风王结界 `++` 标记 | 风压展开；仅 `CurrentUpgradeLevel >= 2` 时 `ArtoriaAnim.NotifyWindBlessing` 置本场战斗表现标记（之后反击动画追加第四击；纯表现、无任何数值效果） |
| 风王铁槌（StrikeAirCard） | `fsm_attack_ex`（`RequestHeavyAttack`） | 有力量感的终结剑击（经 AttackCommand 的 `Attack` 触发条件选择） |
| 直感（InstinctCard） | `spell` | 短暂警觉/准备 |
| 骑士的挑战（KnightsChallengeCard） | `spell` | 举剑下达挑战 |
| 不动如山（UnmovingCard） | `spell02` | 持剑格挡/守护姿态 |
| 反击架势（CounterStanceCard） | `spell` | 摆出架势/蓄势 |
| Excalibur（ExcaliburCard） | `NP_actor`（`PlayNoble`） | 宝具演出（**完整播放 `NP_actor` 17.5s 后回到 `stand`**；2026-12-31 深夜修复，不再只取前 2.4s） |

#### 攻击靠近目标与宝具完整演出（2026-12-31 深夜修复，纯表现层）

> 起因（用户实机反馈）：① 普通攻击/重击是「蓄力后原地对着空气挥剑」，没有像原版角色那样靠近敌人攻击；② Excalibur 的宝具动画只看到举剑吟唱，2.4 秒就被切回待机，没有后续演出。
>
> 根因：解析 `saber.spine-json` 确认 FGO 的 7 个旧 Spine 动作**本身没有整体位移**（`attack_b` 的 `root` 骨骼 `translate` 在 1.90s 处为 (0,0)、`NP_actor` 的 `root` 在 17.50s 处 x=0，`fsm_attack_ex` 没有 root 位移通道）；原版角色「靠近敌人」来自铁甲战士自己的 Spine 位移动画，换用 Saber 后这段位移丢失。宝具则是 `ArtoriaAnim.PlayNoble` 里把 17.5s 的 `NP_actor` 截成 `NoblePreviewSeconds = 2.4` 后强制 `Idle`。本轮只改 `ArtoriaAnim` / 动画条件分支 / 死亡补丁的表现层调用，**不改任何数值、伤害目标、反击次数、出牌流程与布局坐标**。

**攻击靠近（`ArtoriaAnim.BeginLunge`）**
- 只移动 `ArtoriaSaberSpine` 节点的 `position`（Godot Tween）：`0 → 前冲位移`（0.22s，Sine EaseOut）→ 停留（完成剑击动作）→ `0`（0.42s，Sine EaseInOut）。不移动 `NCreature` 本体，因此血条、意图、点击区域与布局位置不动；`ArtoriaDeathPatch` 的死亡倒地仍从 (0,0) 起算，二者不冲突。
- 距离/方向：`dx = 目标 NCreature.GlobalPosition.X − 自己 NCreature.GlobalPosition.X`；停在目标前方 `165` 逻辑像素处（`|dx| − 165`，小于 8 时不移动）；位移按 Saber 父级（`NCreatureVisuals`）的全局变换逆矩阵换算为局部坐标（窗口实测 3 只史莱姆时自己 x=480、中间目标 x=1433，位移 788 → 立绘停在目标左前方约 165 逻辑像素）。
- 目标：`StrikeArtoria.OnPlay` 与 `StrikeAirCard.OnPlay` 在 `DamageCmd.Attack(...).Execute` 之前同步调用 `ArtoriaAnim.SetAttackTarget(Owner.Creature, cardPlay.Target)`（记录本次选中的敌人，2.5s 有效）；`Attack` 状态机分支命中时用该目标；未设置/过期（如其他来源的攻击牌）则退回「最近的存活敌人」。选第二只（中间）时立绘确实冲向中间那只而不是最近的左侧第一只（`fx2_*`）。
- 触发时机：`ArtoriaAnimator` 的 `Attack` 两条分支条件改为 `ArtoriaAnim.ConsumeHeavyAttack(creature)`（风王铁槌→`fsm_attack_ex`）与 `ArtoriaAnim.TryDefaultAttack(creature)`（默认 `attack_b`）；条件返回 true 时同时启动对应时序的位移。宝具演出期间两者均返回 false（保持不覆盖宝具）。
- 时序（从对应 Spine 动画开始播放起算，结束回到原位）：`attack_b` 1.90s → 位移 span **2.00s**（回位 1.58–2.00s，挥砍在约 1.5s 前完成）；`fsm_attack_ex` 3.167s → span **2.95s**；反击三连击 `attack_b + spell02 + spell` = 6.167s → span **5.70s**；四连击再加 `fsm_attack_ex` = 9.334s → span **8.85s**。早期版本 `attack_b` 用 span 1.45s，窗口截图发现挥砍阶段就提前后撤（`fx_atk_03`），已改为 2.00s 并复验（`fx2_*`）。
- 反击：`CounterPower.Retaliate` 把这次实际打到的 `target`（集火目标或触发反击的攻击者）传给 `ArtoriaAnim.PlayCounter(Owner, target)`；三/四连击整段在目标面前完成再回位。反击架势 `++` 的终结表现 `PlayCounterFinish` 靠近最近的存活敌人施放 `fsm_attack_ex`（`HeavyLungeSpan`）。技能/能力牌（`PlaySpell`/`PlaySpell02`）、宝具、受击/死亡等非攻击动画触发时取消位移并归零（`ArtoriaDeathPatch` 的 Harmony Postfix 统一调用 `ArtoriaAnim.NotifyExternalTrigger`，攻击型触发 `Attack`/反击/重击不在其中取消）。受击 `Hit` 会立即取消位移归位。

**宝具完整演出（`ArtoriaAnim.PlayNoble`）**
- `NobleFullSeconds = 17.5`（`NP_actor` 最大关键帧时间，解析自 `saber.spine-json`）：`PlayNoble` 不再在 2.4 秒切 `Idle`，而是让 `NP_actor` 完整播放 17.5 秒（举剑蓄力 → 后倾解放姿势 → 收招），到时长后用 `SceneTreeTimer` 清除 `PlayingNoble` 并 `SetAnimationTrigger("Idle")` 回到 `stand` 待机循环。
- 期间 `Attack` 分支被 `PlayingNoble` 挡住，不会被 `AttackCommand` 的默认攻击动画打断；受击/死亡/其它技能触发会经 `NotifyExternalTrigger` 清除 `PlayingNoble`（`NobleToken` 递增使旧计时器失效，重复触发宝具也不会被旧计时器提前清标记）。
- 仍是纯表现：伤害、辉光消耗、新牌生成仍按原逻辑即时结算；没有引入参考模组的 FGO 3D 舞台/镜头/语音/粒子，只有 `NP_actor` 自身这一段角色动作与骨架自带特效。

#### 反击阶段动画（本次任务重点）

- 触发位置：`CounterPower.Retaliate` 在 `CreatureCmd.Damage(...)` 实际造成一次反击伤害之后同步调用 `ArtoriaAnim.PlayCounter(Owner, target)`（`target` 是这次实际命中的敌人：集火目标或攻击者）。**一次 `Retaliate` 调用 = 一次反击事件 = 一段剑技组合**（`attack_b → spell02 → spell`；风王结界 `++` 生效后为 `attack_b → spell02 → spell → fsm_attack_ex`）。
- 动画只负责表现：`PlayCounter` 是同步 `SetAnimationTrigger`，不 await、不改 `_used`/上限、不改伤害数值、不调用 `CounterStancePower.NotifyRetaliate` 或任何 `AfterDamage*`。三/四个 Spine 动作只是 `CreatureAnimator` 的动画队列（`AddAnimation`），**不会被计为新的反击触发**（触发计数只在 `Retaliate` 成功路径里 +1），也不产生额外伤害事件；`CreatureAnimator` 的动画完成回调只切换状态/回到待机，不会回调战斗命令。
- 风王结界第二次强化：`InvisibleAirCard.OnPlay` 在 `CurrentUpgradeLevel >= 2` 时把当前战斗的表现标记 `WindBlessed` 置位（`ConditionalWeakTable<Creature, State>`，随战斗内 Creature 生命周期）；之后每次反击用 `ArtoriaCounterEx`（四连击）。未打出风王结界 `++` 时用 `ArtoriaCounter`（三连击）——窗口截图对照：无风王结界时反击后约 6.1s 已回到 `stand`；打出风王结界 `++` 后约 7.8s 仍处于 `fsm_attack_ex` 的第四击动作，随后回 `stand`。
- 集火 / 触发者 / 受击者不同：反击位移靠近的是 `Retaliate` 这次实际命中的 `target`（集火时就是集火目标，否则是触发反击的攻击者），与伤害结算目标一致；没有指向性弹道/命中特效。实际受击目标仍由现有 `CounterPower.Retaliate` 的集火逻辑决定（`challenge_a/d`、`combo_a` 回归通过）。
- 与现有卡牌/反击机制共存：迎击、王之守护、不动如山的额外反击都走 `Retaliate` → 同一 `PlayCounter` 表现；反击架势 `++` 的终结伤害在 `CounterStancePower.AfterSideTurnEnd` 里先 `PlayCounterFinish`（`fsm_attack_ex`）再对全体敌人造成伤害。`不动如山` 的额外反击与正常迎击反击先后发生时会先后调用 `PlayCounter`（第二次重新开始组合）——这是表现层重播，不影响两次反击各自的伤害/上限计数。

#### 仅用于测试/验证的辅助

- `artoria model`（DebugOnly 控制台命令，仅 ScenarioRunner 测试用）：把本地玩家角色模型反射替换为 `ArtoriaCharacter`，使 ScenarioRunner（固定 Ironclad 开局）也能走 `ArtoriaCharacter.GenerateAnimator` 验证 Saber 视觉/动画。正常游玩不会执行（DebugOnly）。
- `screenshot <label>`（原版控制台命令）：把当前视口写到 `user://screenshots/<时间>-<label>.png`；本轮窗口模式验证用它在待机/施法/反击各段截图。
- headless 场景中 `GetCreatureNode()` 可能返回 null（无真实视觉），`ArtoriaAnim` 的调用全部有 null 检查与 try/catch，战斗逻辑不受影响（见 6.6 回归）。

### 3.7 选人界面与头像替换（2026-12-31 新增，纯表现层）

> 问题：3.6 只换了战斗内视觉，角色选择界面的背景 CG、角色按钮立绘、顶栏/面板头像仍是铁甲战士。本轮用参考模组自带的 FGO 立绘/头像资源 + Harmony 显示层补丁替换这些 UI；不改卡牌/数值/流程，也不改原版文件。

#### 素材（参考模组 `D:\AI\work\3858259764\assets\saber` → 本模组 `assets\saber\ui\`）

| 文件 | 尺寸 | 用途 |
|---|---|---|
| `selection.png` | 1936×1119 | 选人界面背景 CG（FGO 草地上持剑画面）→ 叠加在 `NCharacterSelectScreen` 的 `AnimatedBg` 容器中（节点 `ArtoriaSaberBg`） |
| `portrait.png` | 512×724 | 选人界面角色按钮立绘（原版 `char_select_ironclad.png` 只有 132×196） |
| `face.png` | 128×128 | 顶栏/面板头像（原版 `character_icon_ironclad.png` 为 85×85）。参考图是满铺方形，本地用 System.Drawing 裁成圆角 22px、四角透明后保存 |
| `face_outline.png` | 128×128 | 头像轮廓（原版 `character_icon_ironclad_outline.png` 是同形状纯白剪影）。本地按 face.png 的圆角形状生成纯白剪影 |
| `face_source.png` | 128×128 | 未处理的原始方形 face.png（留档，不参与显示） |
| `battle.png` | 256×256 | 备用（本轮未用到） |

全部是从参考模组复制的 FGO 提取资源，版权归原权利人，仅本机个人使用、不再分发。**部署时必须把 `assets\` 与 DLL 一起复制**。

#### 实现（`src/Visuals/ArtoriaUiArt.cs`）

- **加载**：`Assembly.Location` 定位模组目录 → `Image.LoadFromFile("assets/saber/ui/<file>.png")` → `ImageTexture.CreateFromImage(img)`。散装 PNG 不依赖 Godot 导入/pck（`has_pck=false` 也能用）；缺文件时只 Warn 一次并回退原版占位，不崩溃。
- **Harmony 补丁**（全部只在 `__instance is ArtoriaCharacter` 时生效，其他角色零影响）：

| 目标 | 补丁 | 效果 |
|---|---|---|
| `CharacterModel.IconTexture` getter | Postfix 返回 `face.png` | 顶栏、存档、多人等所有使用该属性的角色头像 → Saber |
| `CharacterModel.IconOutlineTexture` getter | Postfix 返回 `face_outline.png` | 头像轮廓层 → Saber 剪影 |
| `CharacterModel.Icon` getter | Postfix 返回一个 `TextureRect`（用 `face.png`，`KeepAspectCentered` + FullRect，原铁甲场景 `QueueFree`） | 统计/多人/角色信息等用到的角色图标场景 → Saber 头像 |
| `NCharacterSelectButton.Init(character, del)` | Postfix：未锁定时把 `%Icon.Texture` 设为 `portrait.png` | 底部角色选择按钮的立绘 → Saber（锁定态保留原版锁定图；本机存档已解锁） |
| `NCharacterSelectButton.InitAsRotating(resolved, del)` | Postfix：`resolved` 是 Artoria 时同样替换 | 随机轮换角色到 Saber 时的按钮图标 |
| `NCharacterSelectScreen.SelectCharacter(charSelectButton)` | Postfix：若选中的是未锁定的 Artoria，遍历 `AnimatedBg` 子节点把原版背景（铁甲 `char_select_bg_ironclad` 场景）`Visible=false`，再追加一个 `ArtoriaSaberBg`（`TextureRect` = `selection.png`，`KeepAspectCovered`，FullRect，MouseFilter=Ignore） | 选中 Saber 时整屏背景 CG → Saber；切到其他角色时游戏清空 `AnimatedBg` 子节点，原版背景自动恢复、无残留 |

- 未改 `ArtoriaCharacter` 的 `PlaceholderCharacterModel` 基类或 `CustomCharacterSelectIconPath` 等 BaseLib 路径属性：那些走 `ResourceLoader.Load<CompressedTexture2D>`，散装 PNG 没有 Godot 导入产物无法直接加载；因此在显示层（TextureRect.Texture / Control）替换。
- 头像轮廓 `face_outline.png` 是圆角方形的白色剪影（不是铁甲头盔轮廓）；`face.png` 圆角处理只影响 Saber 头像，`face_source.png` 保留原图。

#### 同时修正的占位资源键（让卡图/Power/遗物从"缺图"变为可显示的原版占位图）

- 根因：原版资源路径用 `Id.Entry.ToLowerInvariant()`，而 `Id.Entry` 是 `SCREAMING_SNAKE` 小写（如 `STRIKE_IRONCLAD` → `strike_ironclad`）；本模组之前把卡牌/能力占位键写成了无下划线的 `strikeironclad` / `flamebarrierpower` / `burningblood` 等，资源不存在 → 选人界面里 Excalibur 遗物图标显示红色缺图字样（实测 `ui_shots_run1\_crop_relic.png`）。
- 已修正为原版真实键：
  - 卡牌（12）：`strike_ironclad`、`defend_ironclad`、`outrage`、`impervious`、`rage`、`shrug_it_off`、`barricade`、`taunt`、`flame_barrier`、`inflame`、`body_slam`、`unmovable`
  - Power（8）：`strength_power`、`flame_barrier_power`、`thorns_power`、`radiance_power`、`well_laid_plans_power`、`barricade_power`、`afterimage_power`、`vigor_power`
  - 遗物（3）：`burning_blood`、`anchor`、`runic_pyramid`
- `artoria uidump` 的 `assets` 自检（`ArtoriaTests\ui_dump\ui_dump.txt`）实测：12 张卡的 atlas+png、8 个 Power 的 atlas+png、3 个遗物的 atlas+outline+png **全部存在（YY/YYY）**。**它们仍然是原版铁甲战士占位图，不是 Saber 专属图**——用户要自备的正是这些图（清单见给用户的回复/第 6.7 节）。

### 3.8 公开 FGO 角色动作库调研与「Atlas 新动作 → Spine」可行性验证（2026-12-31，未接入战斗）

> 目的：3.6 的参考模组旧 Spine 只有 7 段动作（无行走/格挡/胜利/多套攻击/宝具分段）。本轮调查公开 FGO 动作来源，并用 `model-maker` 把 Atlas 上 Saber（ID 100100）**新版 29 段 Unity 动作**转成 Spine 工程，验证游戏内置 spine-godot 能否加载。

#### 公开来源（全部实测可访问）

| 来源 | 内容与结论 |
|---|---|
| **Atlas Academy API / 静态站** | `https://api.atlasacademy.io/nice/JP/servant/100100` 返回 Saber 的立绘/头像/指令卡/模型清单 URL；模型包 `https://static.atlasacademy.io/JP/Servants/100100/100100`（实测 HTTP 200，**11,130,688 字节**；`manifest.json` 列出 `100100`(Modified Unity3D) 与 3 个 Texture2D）。立绘 `CharaGraph/100100/100100a@1.png`、头像 `Faces/f_1001000.png` 等直链实测 200 |
| **katboi01/FateViewer**（在线 <https://katboi01.github.io/FateViewer/>；仓库 GitHub，源码在 git.japari.cafe） | Unity WebGL 模型/动画查看器，读上述 Atlas 模型包；仓库只有编译后的站点（Build/），不含素材。文档称 `index.html?id=100100` 可直达角色 |
| **37-T/fateviewer-animation-export**（MIT） | UnityPy 读模型包列 clips/states/renderers，Playwright 控制 FateViewer 把待机/攻击/受击录成 512×512 透明 GIF（30ms/帧）；仓库**不含模型/GIF**，录制坐标对 FateViewer 版本敏感（文档要求 2.4.4，GitHub 构建是 2.4.3）；要录 29 段需扩展 keys |
| **An-duanjian/model-maker** | 离线 FGO 战斗资源编辑器（Windows，Python 3.13）；`battle_assets/battle_assets.py model-export <actor.bundle> <project>` 调 `analysis/spine_bridge/project.py:export_project` 生成可编辑 Spine 工程；角色原包不随代码分发 |
| **atlasacademy/fgo-game-data-api** | 资产 URL 索引/数据（不是动作库本身） |

公开的**老版 Spine 原始 JSON** 没有官方或成体系的仓库（社区多为网盘解包合集；参考模组自带的就是其中一份）。可复现的公开路线是走 Atlas 的 **Unity 骨骼动画模型**（Animator + SkinnedMeshRenderer + AnimationClip）。

#### Saber 100100 的 Atlas 模型（UnityPy 解析）

- 11,130,688 字节的 `Modified Unity3D` 包：29 个 `AnimationClip` + `SimpleAnimation` 的 29 个可播状态（30 fps）：
  `wait`/`wait02`（待机 5.17s）、`damage_01`/`damage_02`（受击 0.53s）、`step_front`/`step_back`/`step_front02`/`step_back02`（移动步 0.77s）、`attack_a`/`a02`/`a03`（1.70/2.23/1.73s）、`attack_b`/`b02`/`b03`（1.90/2.23/1.83s）、`attack_q`/`q02`（1.93/1.77s）、`attack_ex`/`ex02`/`ex03`/`ex04`（2.47/1.83/4.63/1.83s）、`spell`/`spell02`/`spell03`（1.97/2.30/2.30s）、`treasureArms1_a`～`treasureArms4_a`（1.30/3.30/4.07/0.97s）、`eye_open`/`eye_close`（0.03s）。
- 对比参考模组旧 Spine 的 7 个动作（stand/hurt/attack_b/spell/spell02/fsm_attack_ex/NP_actor）：Atlas 新版多出**真正的行走步、更多普攻与 EX 变体、第三种技能、第二种受击、宝具 4 段**。

#### 转换与加载验证（实测）

- 用便携 Python 3.13.5（下载到 `D:\AI\work\research\python313`）+ `research\model-maker` 执行。`battle_assets/contract.py` 要求 Python 3.13（`deps` 里的编译库只支持 3.13）；embeddable Python 的 `python313._pth` 需追加 `research\model-maker\battle_assets` 才能找到 `contract`。
- **`model-export`（默认 Spine 4.3.23）与 `export_project(..., spine_version="4.2.40")` 均成功**：287 bones、1253 mesh attachments（全部 `type=mesh`、`path=100100__3141631219905946980`，引用同一张 2048×2048 贴图）、29 animations、4326 个可编辑动画通道、22023 个锁定通道（只读/受保护，仍随 JSON 导出）、`editorImportVerified=false`。每个动画是 bones 轨道（wait 273、attack_b 270、attack_ex03 248、spell 251 等），无 slots 轨道。
- 产出：`editable\character.json`（47.6 MB，标准 Spine JSON：`skeleton{spine:"4.3.23"/"4.2.40", fps:30, images:"./images/"}` + bones/slots/skins/animations）+ `editable\images\100100__3141631219905946980.png`（3,589,226 字节，SHA-256 与参考模组 `saber.png` 一致 `0FA844FBBB444A5C…`）。**不直接产出 `.atlas`**，且 `images/` 页名与 attachment 的 `path` 不同名。
- 补 atlas：按参考模组 atlas 的 spine-godot 格式写单 region：
  ```
  100100.png
  size: 2048,2048
  filter: Linear,Linear
  pma: false
  100100__3141631219905946980
  bounds: 0,0,2048,2048
  ```
  贴图复制为 `100100.png`。
- **关键坑**：游戏内置 `SpineSkeletonFileResource.load_from_file` 只把 `.spjson` / `.spine-json` 后缀当 JSON 文本解析（`if (!checkJson(...)) return ERR_INVALID_DATA;`），其他后缀一律当二进制 `.skel` 读取 → 开始用 `100100.json` 时返回 **30（ERR_INVALID_DATA）**。改名为 `100100.spine-json` 后解决；与版本无关但必须做。
- **游戏内运行时加载实测**（新增 DebugOnly 命令 `artoria spinetest <atlas> <spine-json>`，headless ScenarioRunner，结果写 `ArtoriaTests\spinetest_result.txt`）：

| 测试 | 结果 |
|---|---|
| 参考模组旧版 `saber.spine-json`（**Spine 4.2.40**） | `atlasLoad=0 skeletonLoad=0 dataReady=True sprite=True get_skeleton=Object`（对照，测试方法有效） |
| Atlas→Spine **4.3.23**，文件名 `100100.json`（失败与后缀问题叠加，未单独归因版本） | `atlasLoad=0 skeletonLoad=30` |
| Atlas→Spine **4.2.40** + 上述 atlas + `.spine-json` | **`atlasLoad=0 skeletonLoad=0 dataReady=True sprite=True get_skeleton=Object`**（通过；与参考旧版一致） |

- **结论**：Atlas 新版 29 段动作 → `model-maker model-export(spine_version="4.2.40")` → 补单 region atlas + 用 `.spine-json` 后缀 → 游戏内置 spine-godot **4.2 运行时能成功加载并实例化 SpineSprite**。**尚未**：接到 `ArtoriaCharacter` 的战斗动画/替换现在的 7 段旧 Spine、做动作映射编排（walk/格挡/胜利/更多攻击变体/宝具分段）、实机渲染截帧或验证骨骼重定向视觉；属于下一步，不在本轮交付内。
- 工具链与产物（**不属于模组交付**，只在 research 目录）：`D:\AI\work\research\{FateViewer, fateviewer-animation-export, model-maker, python313, pylibs}`、`research\atlas_saber\100100.bundle`、`research\atlas_saber\spine_project`（4.3.23）、`research\atlas_saber\spine_project_42`（4.2.40；`godot\100100.{atlas,png,spine-json}` 为可直接加载的一套）。FGO 素材版权归原权利人，仅本机个人使用；MIT 是工具代码许可，不含素材。

### 3.9 玩家可见文案精简（2026-12-31 晚二次精简，只改文案）

> 需求：`D:\AI\work\任务要求.md`。本轮只改卡牌、Power、遗物、角色的本地化文本与 `LevelNote`（以及 `CounterPower` 的说明参数注入），**未改**卡牌名称、费用、稀有度、效果数值、强化机制、关键词与代码逻辑。完整实测见 6.9；历史版本测试日志（6.2/6.3 等）中的旧文案不再适用。卡面显示时 `[gold]消耗[/gold]。`、`[gold]保留[/gold]。` 由游戏按 `CanonicalKeywords` 自动追加，下表不再重复。

#### 卡牌（12 张，`Localization.description`；`+`/`++` 数值由 `:diff()` 动态显示）

| 卡牌 | 当前等级显示文本（未强化） | 强化带来的显示变化 |
|---|---|---|
| 打击 | 造成 {Damage:diff()} 点伤害。 | 6→9→12 |
| 防御 | 获得 {Block:diff()} 点格挡。 | 5→8→11 |
| 骑士王的迎击 | 获得 {Block:diff()} 点格挡。<br>本场战斗中，受到敌人攻击后，对攻击者造成 {CounterDamage:diff()} 点反击伤害。完全格挡时，反击伤害额外增加 {FullBlockBonus:diff()} 点。<br>每名敌人每回合最多触发 3 次。 | 格挡 6→9→12；反击 2→3→3；完全格挡额外 2→2→3 |
| 王之守护 | 本场战斗中，盟友受到的攻击伤害降低，每次打出使分担比例提高 {SharePerPlay:diff()}%，最多 {ShareCap:diff()}%。盟友受到敌人攻击时，对攻击者触发一次反击。 | 分担 +10%→+15%→+15%；`++` 移除消耗关键字，无额外说明文字 |
| 风王结界 | 获得 {Dexterity:diff()} 点敏捷和 {Block:diff()} 点格挡。将一张「风王铁槌」加入抽牌堆。 | 格挡 6→9→9；敏捷 1→1→2；`++` 追加「生成的「风王铁槌」获得一次强化。」 |
| 风王铁槌 | 对一名敌人造成相当于当前格挡 {Percent:diff()}% 的伤害（向下取整）。将一张「风王结界」加入抽牌堆。 | 75%→90%→100%；`++` 费用 1→0 |
| 魔力放出 | 获得 {Energy:diff()} 点能量。本回合中，每当你攻击后，获得 {TempStrength:diff()} 点临时力量，持续至敌方回合结束。 | 能量 1→1→2；临时力量 1→2→2 |
| 直感 | 选择一名敌人。根据其意图获得对应效果：<br>- 攻击：获得 {Block:diff()} 点格挡。<br>- 防御或强化：获得 {TempStrength:diff()} 点临时力量。<br>- 施加减益：获得 {Artifact:diff()} 层神器。<br>- 添加负面牌：阻止其本次行动添加 {NegateCards:diff()} 张负面牌。 | `+` 四值 6/1/1/1→9/2/2/2；`++` 首句变「对所有敌人分别生效。」（数值同 `+`） |
| Excalibur · 誓约胜利之剑 | 消耗全部辉光，对所有敌人造成每点辉光 {DamagePerGlow:diff()} 点伤害。至少需要 {GlowCost:diff()} 点辉光。<br>使用后，将一张新的 Excalibur 加入手牌。<br>当前辉光：{GlowNow}（可用：{GlowReady}） | 每点伤害 2→3→3；最低辉光 8→8→6。保留/消耗由关键字自动显示 |
| 骑士的挑战 | 选择一名敌人。接下来一次反击阶段中，你的反击均攻击该敌人。 | `+` 追加「每次反击额外造成 2 点伤害。」；`++` 改为「选择一名敌人。接下来两次反击阶段中，你的反击均攻击该敌人。每次反击额外造成 2 点伤害。」 |
| 不动如山 | 获得 {Block:diff()} 点格挡。本回合中，下一次完全格挡敌人攻击时，额外触发一次反击。 | 格挡 8→11→11；`++` 追加「这次额外反击造成的伤害提高 3 点。」 |
| 反击架势 | 本回合中，每次反击额外造成 {ExtraPerCounter:diff()} 点伤害。 | +2→+4→+4；`++` 追加「反击阶段结束时，对所有敌人造成伤害，每次反击触发造成 2 点伤害。」 |

> 实际换行：直感 4 条列表、Excalibur 的「使用后…」「当前辉光…」以及迎击/遗物文本按原文分段（`\n`）；`artoria desc` 日志用 ` / ` 表示换行。卡牌关键词（消耗/保留）由游戏自动显示（实测：王之守护 `++` 预览与卡面不再有 `[gold]消耗[/gold]`）。

#### Power（8 个，战斗内悬浮说明以 `artoria texts` 的 `POWER_LIVE` 输出为准）

| Power 类 | 标题 | 描述 |
|---|---|---|
| `CounterPower` | 骑士王的迎击 | 你的反击造成 {Amount} 点伤害。{FullBlockLine}<br>每名敌人每回合最多触发 3 次。 |
| `CounterStancePower` | 反击架势 | 本回合中，每次反击额外造成 {Amount} 点伤害。 |
| `GlowPower` | 辉光 | 当前拥有 {Amount} 点辉光。 |
| `InsightGuardPower` | 直感的预判 | 阻止指定敌人本次行动添加的负面牌。 |
| `KingsGuardPower` | 王之守护 | 盟友受到的攻击伤害降低 {Amount}%，被分担的伤害由你承担。盟友受到敌人攻击时，对攻击者触发一次反击。 |
| `ManaBurstAuraPower` | 魔力放出 | 本回合中，每次攻击后获得 {Amount} 点临时力量，持续至敌方回合结束。 |
| `ManaBurstStrengthPower` | 临时力量 | 获得 {Amount} 点临时力量。敌方回合结束时失去。 |
| `UnmovingPower` | 不动如山 | 本回合中，下一次完全格挡敌人攻击时，额外触发一次反击。 |

> `FullBlockLine` 由 `CounterPower` 实现 BaseLib 的 `IAddDumbVariablesToPowerDescription` 注入：`FullBlockBonus > 0`（即已打出「骑士王的迎击」）时为「完全格挡时，反击伤害额外增加 N 点。」（与需求文案一致）；仅由王之守护 / 骑士的挑战 / 不动如山建立的共享反击核心 `SelfRetaliateEnabled=false`、`FullBlockBonus=0`，这时不显示该句，避免出现「额外增加 0 点」。游戏默认只给 Power 描述注入 `{Amount}`；`{FullBlockBonus}` / `{FullBlockLine}` 是本模组自己注入的显示参数。

#### 遗物（3 件）与角色

- **Excalibur · 誓约胜利之剑（遗物）**：`战斗开始时，将一张 Excalibur 加入手牌。` / `每当你打出一张牌，获得 1 点辉光；若该牌未造成生命伤害，额外获得 1 点；若该牌给予你增益，再额外获得 1 点。`
- **阿瓦隆 · 理想乡**：`你的格挡不会在回合结束时清除。` / `获得一次复活机会：死亡时恢复最大生命值的 25%，并获得 2 点敏捷（持续本场战斗）。` / `复活机会使用后进入冷却，在篝火处恢复。`
- **遥远的理想城**：`在篝火处锻造时，额外获得一次卡牌强化机会。` / `两次强化可以用于同一张牌，也可以分别用于两张牌。`
- **角色简介**：`来自不列颠的骑士王。以坚固的防御守护自身与盟友，并以反击击退敌人，最终解放誓约胜利之剑。`
- **角色特殊机制**（`cardsModifierTitle` / `cardsModifierDescription`，对应原版 `CharacterCards` 角色卡牌修饰项，自定义对局里显示）：`亚瑟王传奇` / `阿尔托莉雅的卡牌可以强化两次。` 旧文「阿尔托莉雅卡牌 / 阿尔托莉雅的卡牌将出现在奖励和商店中。」按需求替换；卡牌上架/奖励逻辑未改。

#### 文案与实际机制的核对结论

- 所有名称、费用、稀有度、动态变量数值与强化分支和文案一致（三档实测见 6.9）。未发现「代码效果与需求文案」相矛盾的硬性不一致；以下是核对时发现的**既有差异 / 文案未写入的限制**（均按需求第 8 条只指出，未擅自改机制，也未超出需求文案擅自加字）：
  1. **Excalibur 遗物**：代码中 Excalibur 宝具自身不触发辉光获取（`ExcaliburRelic.AfterCardPlayed` 遇到 `ExcaliburCard` 直接返回）；遗物文案按需求写「每当你打出一张牌…」，字面未注明这个例外。
  2. **王之守护**：被降低的伤害实际是**转移给你承担**并经过你的格挡判定；盟友触发的反击与「骑士王的迎击」**共享每名敌人每回合 3 次的上限**。Power 描述保留了「被分担的伤害由你承担」，但**卡面文案按需求未写这两点**（只写「盟友受到的攻击伤害降低…最多 40%」）。若希望卡面也避免误解，可再补一句。
  3. **直感的预判 / 直感**：只拦截敌人本次行动新生成的 Status/Curse 牌（`AfterCardGeneratedForCombat` 立即移除）；「负面牌」按这个口径。直感对未知/不适用意图（眩晕、睡眠、逃跑、治疗、召唤等）不触发任何效果，未写入精简文案。
  4. **旧「辉光」Power 描述曾有误**：旧文案写死「Excalibur 至少需要 8 点辉光」，但 Excalibur `++` 的最低需求是 6 点。新文案按要求改为「当前拥有 {Amount} 点辉光。」，8/6 的需求由卡面动态变量显示（实测 8→6），差异消除。
  5. **「本回合中」的口径**：直感/不动如山/反击架势/魔力放出的「本回合中」沿用既有实现——从打出起持续到即将到来的敌方回合结束（下一个玩家回合开始前清除）；按要求不展开解释内部流程。
  6. **风王铁槌**：`{Percent}% × 当前格挡` 向下取整是基础伤害，随后按普通攻击伤害吃力量/易伤等原版修正（与原版「全身撞击」同类）；「不消耗格挡」已按要求删除，机制仍是格挡保持不变。风王结界 `++` 的第四击只是 Spine 表现层动画，不产生额外反击或伤害（`ArtoriaAnim.NotifyWindBlessing` 纯表现），因此不写入文案。
  7. **阿瓦隆**：复活治疗量实现为 `max(1, floor(MaxHp × 25%))`；篝火处休息或锻造后都会恢复复活机会；同场战斗只能触发一次复活（由 `_revivedThisCombat` 与冷却共同保证）。「在篝火处恢复」已覆盖。
  8. **遥远的理想城**：实际是篝火锻造选项连续进行两次原生升级（两次都可用于同一张牌或分别用于两张牌；每张牌受 `MaxUpgradeLevel=2` 限制），与文案一致。
  9. **魔力放出**：实际在整次 `AttackCommand` 结束后触发一次（多段攻击只触发一次），自动反击也会触发临时力量；文案简化为「每当你攻击后」，未展开多段/反击判定细节（按需求删除实现说明）。
- 数值/机制/关键词/代码逻辑未改：`OnPlay`/`OnUpgrade`/钩子、`CanonicalVars`、`CanonicalKeywords`、`TargetType`、`MaxUpgradeLevel` 等均未触碰；源码变更仅为 `Localization` 文本、`LevelNote` 文本、`CounterPower` 的描述参数注入，以及 DebugOnly `artoria texts` 测试命令。

---

### 3.10 2027-01-01 战斗机制与动画同步重做（当前版本 `E437D79B…`）

> 本节是 2027-01-01 任务（`任务要求.md`）的权威实现说明。前文 3.3/3.4/3.6/3.9 与 6.x 的描述若与本轮冲突（即时反击、魔力放出 1 费返还能量、风王结界 `++` 第四击仅表现、Excalibur 旧强化/2.4 秒截断/先伤害后播动画、宝具可被受击打断等），以本节与 6.11 为准。旧描述作为 2026-12-31 历史版本保留，不再代表当前行为。

#### 3.10.1 魔力放出（`Cards/ManaBurstCard.cs`）

| 等级 | 费用 | 每次攻击后获得的临时力量 | 能量收益 | 关键词 |
|---|---:|---:|---|---|
| 基础 | **0** | 1 | 无 | — |
| `+` | 0 | 2 | 无 | — |
| `++` | 0 | 3 | 无 | — |

- 费用改为 **0**：`ManaBurstCard()` 传 `baseCost = 0`；删除 `EnergyVar`、`PlayerCmd.GainEnergy` 与 `OnUpgrade` 里的能量分支。牌面不再写「获得能量」。**打出不消耗也不获得任何能量**（实测能量 53→53；`cost=0`、`canplay=True`）。
- 核心效果保留：`ManaBurstCard.OnPlay` 施加 `ManaBurstAuraPower`（Amount = 本次每次攻击后获得的临时力量）。`++` 的旧「能量 1→2」随 0 费化一起移除，改为临时力量 2→3（与 `+` 同一成长线，避免残留未设计的能量收益）。
- 触发范围不变：主动攻击 = 每完成一个 `AttackCommand` 在 `Hook.AfterAttack` 触发一次（多段只一次）；反击 = 统一反击阶段中**每一次实际剑击命中结算后**触发一次（见 3.10.4），所以三连击的三击、四连击的四击都会各获得一次临时力量，且后续击立刻吃到新力量（`t6_mana`：力量 2 时三击实际伤害 4/5/6，敌人 22→7）。
- 生命周期：`ManaBurstAuraPower` **不再**在 `AfterSideTurnEnd(side == Player)` 移除；`ManaBurstStrengthPower.AfterSideTurnEnd` 也不再自行清除。两者都改为在统一反击阶段入口调用 `CounterPhase.RunIfNeededAsync`，由 `CounterPhase.CleanupAsync`（阶段最末尾）移除 Aura 并逐个 `ExpireAsync()` 临时力量、扣回等量 `StrengthPower`。真实回合 `t8_real_turn`：敌方回合结束时 `PHASE-START turn=1 energy=51 hand=0`（Aura 与 Strength 仍在）→ 阶段结束后 `PHASE-END` 同样 `turn=1 energy=51 hand=0` 且这些 Power 全部清除。

#### 3.10.2 统一反击请求系统（`Powers/CounterPhase.cs`）

**收集（每个敌方 `AttackCommand` 结束时一次）**

- 入口：`CounterPower.AfterAttack` 与 `UnmovingPower.AfterAttack` 都调用 `CounterPhase.CollectFromAttackAsync(ctx, owner, command)`；内部用 `LastCollectedCommand` 引用比较保证**同一个 `AttackCommand` 只收集一次**。只接受「敌方怪物、与 owner 不同侧、同一战斗」的 `Attacker`（玩家自己打出的 `AttackCommand` 不产生请求）。
- 依据**完整结果** `command.Results`（每个 hit 对应一个 `List<DamageResult>`）统计：
  - `hitOwner`：存在 `Receiver == 阿尔托莉雅` 的段；`ownerUnblocked` = 这些段 `UnblockedDamage` 之和；`ownerAllFullyBlocked` = 这些段 `WasFullyBlocked` 全为 true。
  - `allyHit`：`KingsGuardPower` 存在且 `Amount > 0`，且存在 `Receiver` 为同侧其他生物、`Props.IsPoweredAttack()` 的段。
- 基础请求（一组）：`selfTrigger = hitOwner && CounterPower.SelfRetaliateEnabled`（骑士王的迎击）；`guardTrigger = allyHit && KingsGuardPower 生效`（王之守护）。**两者任一或同时成立都只产生一组**（`selfTrigger || guardTrigger`）；`FullyBlocked = hitOwner && ownerAllFullyBlocked`（仅自己受击且每段都被完全格挡；只由王之守护触发时为 false）；`NoLifeDamage = hitOwner && ownerUnblocked == 0`。同一 AttackCommand 的多段命中只在 `AfterAttack` 汇总一次，因此**五段多段攻击仍只产生一组请求**（`t2_phase_basic`：5 段攻击 → collected +1、只掉 2 点血）。
- 不动如山：`UnmovingPower` 存在、`Amount > 0` 且 `NoLifeDamage`（至少有一段命中阿尔托莉雅、全部段实际生命伤害之和为 0）→ 消耗 1 层（`PowerCmd.Remove`/`Decrement`，满上限被拒也消耗），若此时没有 `CounterPower` 则先以 Amount=2 建立共享核心，然后**额外**产生一组请求：`FullyBlocked=false、ExtraDamage=BonusDamage、FromUnmoving=true`。
- 入队即占数：所有请求（基础、不动如山的额外组）都要 `CounterPower.TryReserve(attacker)` 成功才入队；`_used[attacker]` 是该敌人本回合**已入队的请求组数**。`MaxPerEnemyPerTurn = 3`，不同敌人分别计数，已满 3 组的攻击仍正常造成伤害但不再入队（`t2`：同一敌人第 4 次攻击被拒；另一敌人仍可触发；`t5_wind`：风王结界++ 下 DAMP 第 2、3 组各 8 点照常生效，第 4 组被拒）。
- `CounterPower.AfterSideTurnStart(Enemy)`：`_used.Clear()` + `CounterPhase.NotifyEnemyTurnStarted`（清空 completed 标志与上一轮队列、`EnemyTurnSerial++`）。

**反击请求 / 独立攻击 / 动画：三个独立概念**

| 概念 | 计数位置 | 单位 | 说明 |
|---|---|---|---|
| 反击请求（组） | `CounterPower._used[attacker]`、`CounterRequest.Sequence`、`PhaseState.RequestsCollected/RequestsResolved` | 组 | 一次敌方 `AttackCommand` 最多 1 组基础（迎击/王之守护合并）+ 1 组不动如山额外；每名敌人每回合最多 3 组。`CounterStancePower.RetaliateCount` 也按「组」+1（每组第一击实际命中时调用 `NotifyRetaliate` 一次）。 |
| 独立攻击 / 独立伤害（击） | `InvisibleAirPower.CounterHits(owner)` = 1 / 3 / 4；`PhaseState.HitsDealt` | 击 | 一组请求按当前风王结界等级逐击播放、逐击单独 `CreatureCmd.Damage`；每击都吃当时的力量（含本组此前各击新获得的临时力量）、易伤与其它原生攻击修正。 |
| 动画（剑段） | `ArtoriaClips.CounterClip(i, total)`；`ArtoriaAnim` 的 `COUNTER-START/HIT/END` trace | 段 | 与独立攻击一一对应：1 击=`attack_b`；3 击=`attack_b→spell02→spell`；4 击=+`fsm_attack_ex`。段数来自战斗内 `InvisibleAirPower`，不再来自动画标记。 |

**阶段执行顺序与生命线（`CounterPhase.RunIfNeededAsync`，在 `Hook.AfterSideTurnEnd(side == Enemy)` 中被 `CounterPower`/`CounterStancePower`/`UnmovingPower`/`ManaBurstAuraPower`/`ManaBurstStrengthPower` 的 `AfterSideTurnEnd` 共同调用；内部 `Running`/`CompletedThisEnemyTurn` 幂等，谁先谁后不影响结果）**

1. 敌人完成本回合全部行动（`CombatManager.ExecuteEnemyTurn`）；每次行动里的每个 `AttackCommand` 结束后已收集好请求。
2. `RunIfNeededAsync` 取走 `Queue`，按入队顺序逐组处理。每组重新决策目标：集火阶段>0 且集火目标存活 → 集火目标；否则触发者（仍存活）→ 否则任一存活敌人；集火目标已失效则 `ClearFocus()` 并回退。每击伤害基础值 = `CounterPower.Amount`（每次攻击基础反击伤害）+ `FullyBlocked ? FullBlockBonus : 0` + 集火 `FocusDamageBonus`（仅当本次实际打的是集火目标）+ `CounterStancePower.Amount` + `CounterRequest.ExtraDamage`（不动如山++）。基础值 ≤0 则整组跳过、不计触发。
3. 每组调用 `ArtoriaAnim.PerformCounterAsync(owner, target, hits, onHit)`：靠近该组实际目标（Tween 到其面前约 165 逻辑像素）→ 逐段 `SetAnimation(clip, loop=false)`，每段等到命中时点（见 3.10.4）→ 执行 `onHit`（这一击的独立伤害）→ `await ManaBurstAuraPower.NotifyAttackCompleted`（本击命中后获得临时力量）→ 等本段播完 → 下一段；本组结束后如有下一组，目标按上一步重新决策。`CounterStancePower.NotifyRetaliate` 在每组第一击实际造成伤害时计一次。
4. 每击伤害走 `CreatureCmd.Damage(ctx, target, (decimal)perHitBase, ValueProp.Move, owner, null, null)`：没有 `CardSource`/`CardPlay`，**不是 `AttackCommand`**，所以不会触发 `CounterPower/UnmovingPower.AfterAttack`（**反击不会产生新请求**，实测每轮只 `collected +1`），也不算玩家打出的牌、不触发辉光。目标在本组中途死亡（即使后面还有击）或自身死亡时，`onHit` 返回 false 停止剩余击（`t5_wind` 第 8 组：3/4 击后击杀 DAMP，`GROUP-STOPPED delivered=3/4`、`stoppedEarly=1`），动画收招回位；已入队的其它请求仍继续尝试（目标重新决策）。
5. 所有请求处理完后 `ResolveStanceFinishAsync`：`CounterStancePower` 的 `FinishPerTrigger > 0` 且 `RetaliateCount > 0` 时，`damage = RetaliateCount × FinishPerTrigger`；调用 `ArtoriaAnim.PerformAttackAsync(..., heavy: true, onHit: 对所有当时存活敌人各造成一次 damage)`——即 `fsm_attack_ex` 的 `ATTACK_HIT`（@1.5s）命中节点才结算全体追加伤害，随后等收招回位。`t7_stance`：两组请求（2、6 点）→ `FINISH-START count=2 perTrigger=2 damage=4 targets=2` → CALCIFIED 34→30、DAMP 45→41 → `PHASE-END` 时架势已移除。
6. `CleanupAsync`（无论阶段是否异常都在 `finally` 中执行）：移除 `CounterStancePower`；移除仍剩余的 `UnmovingPower`（未触发的过期层数）；`CounterPower.FocusStagesRemaining--`（仍 >0 保留，用尽 `ClearFocus()`）；移除所有 `ManaBurstAuraPower`；对每个 `ManaBurstStrengthPower` 调 `ExpireAsync`（`PowerCmd.Remove` + `Apply<StrengthPower>(owner, -Amount)`）。`_used` 保留供状态显示，下一敌方回合 `AfterSideTurnStart` 清零。
7. `RunIfNeededAsync` 返回 → 游戏原流程 `EndEnemyTurn` 继续：`CheckWinCondition → SwitchSides(玩家) → StartTurn(玩家)`。**阶段内没有任何抽牌、能量重置/恢复、`AfterPlayerTurnStart` 或回合号递增**：`t8_real_turn` 的 `PHASE-START` 与 `PHASE-END` 都是 `turn=1 energy=51 hand=0`，之后正常玩家回合开始才是 `energy=3、手牌=5`。阶段整体是 `async/await`：`Hook.AfterSideTurnEnd` 的 `Task.WhenAll` 会等它完成才返回，不会提前进入玩家回合。
8. 兜底：`CollectFromAttackAsync`/`RunIfNeededAsync` 均有外层 try/catch + trace；`ResolveRequestAsync`/`ResolveStanceFinishAsync` 的异常被记录而不会中断后续清理；`CleanupAsync` 亦有兜底。任何动画等待返回后按同步路径继续结算，不会因动画异常把回合卡死（见 3.10.4）。

> 测试专用命令（DebugOnly，正常游玩不触发）：`artoria phaserun` 在当前玩家回合内立即 `await` 跑一次阶段（用于 headless 精确验证）；`phaserunbg` 启动阶段但不让 ScenarioRunner 等待（用于窗口逐帧截图）；`phasereset` 仅清 `CompletedThisEnemyTurn` 标志（不清队列/去重记录）；`nextturn` 仅清 `_used` 并 `NotifyEnemyTurnStarted` 模拟新敌方回合（不改回合号/能量/意图）；`clearblock` 清零玩家格挡；`enemyattack` 真实 `AttackCommand` 只打玩家本人（`FromMonster` 的 `PlayerCreatures`），`enemyattackall` 用 `_sourceType=None + TargetingAllOpponents` 打攻击者的全部对手（含 `artoria ally` 加入的盟友），`allyattack` 用反射设置 Attacker 后 `Targeting(ally)` 只打盟友；`trigger <name>` 直接调用 `SetAnimationTrigger`。

#### 3.10.3 风王结界（`Cards/InvisibleAirCard.cs` + `Powers/InvisibleAirPower.cs`）

| 等级 | 费用 | 格挡 | 敏捷 | 生成的风王铁槌 | 消耗 | 反击模式（`InvisibleAirPower.BestLevel` → `Hits`） |
|---|---:|---:|---:|---|---|---|
| 基础 | 1 | 6 | 1 | 未强化 | 是 | bestLevel 0 → 每组 1 次独立攻击（`attack_b`，非连击） |
| `+` | 1 | 9 | 1 | 未强化 | 是 | bestLevel 1 → 每组 3 次独立攻击（`attack_b → spell02 → spell`，三连剑击） |
| `++` | 1 | 9 | 2 | 自带一次强化（`+`） | **否（`RemoveKeyword(Exhaust)`）** | bestLevel 2 → 每组 4 次独立攻击（三连剑击 + `fsm_attack_ex` 第四击收尾） |

- `InvisibleAirCard.CanonicalVars` 增加 `CounterHits`（1→3→4，仅卡面显示用）；`OnPlay` 先 `ArtoriaAnim.PlaySpell02`（表现），再 `PowerCmd.Apply<InvisibleAirPower>(..., 1m, ..., silent:true)` 并取 `BestLevel = max(BestLevel, 等级)`（多张风王结界取最高等级），随后原样保留 `GainBlock`、`Apply<DexterityPower>`、生成风王铁槌到抽牌堆底。`OnUpgrade`：`+` 时 Block +3、`CounterHits` 1→3；`++` 时 Dexterity +1、GeneratedLevel +1、`CounterHits` 3→4、`RemoveKeyword(CardKeyword.Exhaust)`。
- 卡面：`本场战斗中，你的每组反击造成 {CounterHits:diff()} 次独立攻击伤害。`（`+` 预览绿色 3、`++` 预览 4）；`++` 卡面不再显示 `[gold]消耗[/gold]`；`artoria state` 手牌 `风王结界++|lvl=2|cost=1|kw={}`（无 Exhaust）。
- 反击模式由 `InvisibleAirPower` 承载，**`ArtoriaAnim.NotifyWindBlessing`/`WindBlessed` 标记已删除**；`InvisibleAirPower.Hits` 为 1/3/4（`BestLevel` 0/1/2；没有该 Power 时 `CounterHits(owner)` 返回 1）。
- `++` 的第四击是**真正的独立伤害**（`CreatureCmd.Damage`，Amount 2 起、吃力量/易伤与额外加成），不是动画。实测 `t5_wind`：基础每组 −2；`+` 每组 −6（3 击）；`++` 每组 −8（4 击）；力量 2 时三击 4/5/6 共 15；力量 2 + 易伤时每击 6（17→11→5→死亡，第 4 击因目标死亡停止）。
- 原有效果全部保留：格挡、敏捷、生成风王铁槌入抽牌堆；`+`/`++` 数值见上表。

#### 3.10.4 动画命中同步（`ArtoriaAnim.cs` + `ArtoriaClips.cs` + `ArtoriaNoblePatch.cs`）

**动画 → 命中时点（`ArtoriaClips`）**，全部取自 `assets\saber\spine\saber.spine-json`：

| 用途 | Spine 动画 | 时长（动画自身时间） | 命中时点 | 来源 |
|---|---|---:|---:|---|
| 普通攻击（`StrikeArtoria`） | `attack_b` | 1.7333s | 0.9333s | Spine 事件 `ATTACK_HIT`（同帧 FateMesh `ef_slash_51_b03_M`）优先；轨道 `track_time >= 0.9333` 或轨道 `IsComplete` 兜底 |
| 风王铁槌 / 架势++终结（重击） | `fsm_attack_ex` | 2.2000s | 1.5000s | Spine 事件 `ATTACK_HIT`（同帧 `ef_slash_51_ex04_M` / `r03`）优先；轨道时间兜底 |
| 反击·第一剑（或未强化唯一一击） | `attack_b` | 1.7333s | 0.9333s | 同上 `ATTACK_HIT` |
| 反击·第二剑（风王结界+ / ++） | `spell02` | 2.2000s | 1.0667s | 无内置命中事件；取动作时间轴上最后一次斩击特效 `ef_slash_51_s04_M`（@1.067s；此前 `s03`@0.467s） |
| 反击·第三剑（风王结界+ / ++） | `spell` | 1.9000s | 0.4667s | 无内置命中事件；取斩击特效 `ef_slash_51_s01_M`@0.467s |
| 反击·第四剑收尾（风王结界++） | `fsm_attack_ex` | 2.2000s | 1.5000s | 同重击 `ATTACK_HIT` |
| Excalibur 宝具 | `NP_actor` | 17.5000s | 12.2000s | 无 `ATTACK_HIT`；取 FGO 原始 `USFGOActorBattleActionEvent`（`Actor/Damage` 时间轴）@12.200s（此前 10.159s `beam_light`、11.681s `enemy_beam`、12.100s `target Hit`、12.500s 另一 Action；13.484s `final_ray` 为光线特效） |

**等待原语（`ArtoriaAnim.WaitCoreAsync`）**

- 播放：`MegaSprite`（Saber 的 `SpineSprite`）→ `MegaAnimationState.SetAnimation(clip, loop:false, track0)` + `MegaTrackEntry.SetTimeScale(1f)`；同一时刻只播一段，后一段只在前一段 `WaitEndAsync` 之后 `StartClip`，不会重叠。
- 事件：`SpineSprite.ConnectAnimationEvent` 回调 `new MegaEvent(spineEvent).GetData().GetEventName()`；只把 `ATTACK_HIT` 计入 `AttackHitEvents`（并在 `StartClip` 时记录基线 `EventBase`）；命中条件 = 「计数超过基线」**或**「`track_time >= HitSeconds − 0.0005`」**或**「`entry.IsComplete()`」。因此有事件时由事件帧触发（`w3_attack`：`SPINE-EVENT ATTACK_HIT +23128ms` → `ATTACK-HIT +23131ms`，约 3ms；重击为轨道阈值先到 `+32737`，事件 `+32740`，同一帧内 ≤3ms）；无事件的动作由时间轴命中点触发。
- 时间基准是** Spine 轨道自身时间 `GetTrackTime()`**，不是固定 wall-clock 延迟：动画变慢/停顿命中后移，变速自动跟随。游戏原生 `NHitStop.DoHitStop` 会把 `Engine.TimeScale` 临时降到 0.1~1（命中/受击的 hit-stop），所以同一段动画的墙钟耗时可能长于名义时长（`w3_attack` attack_b 墙钟约 2.6s；重击约 3.0s），但命中永远发生在动画自身的命中帧（`fsm_attack_ex` `ATTACK_HIT` 事件已在动画时间 1.5s 处，实测墙钟时间差相应变长）。
- 暂停：`tree.Paused || CombatManager.Instance.IsPaused` 时不推进停滞/活跃计时；Spine 轨道在 Godot 暂停时同样不推进，等待自然挂起，恢复后从原命中时点继续。
- 快进/跳过：`SaveManager.Instance.PrefsSave.FastMode == FastModeType.Instant` 时 `IsInstant()` 为真——不启动动画、不等待，`PerformAttackAsync/PerformCounterAsync/PlayNobleAsync` 直接按顺序调用 `onHit`（`w5_instant`：FastMode=Instant，无所等待、无 `ATTACK-START` trace，敌人 40→34 立即结算）。`Fast`/`Normal` 下不做动画加速（`Fast` 仍按动画真实轨道时间），以避免破坏同步。
- 异常兜底（保证不永久等待）：轮询每帧检查：宝具 token/`PlayingNoble` 被清除、`!creature.IsAlive`、`!CombatManager.Instance.IsInProgress`、`state.CurrentClip != run`、节点包装失效/`!IsInsideTree`、`TryGetAnimationState()==null`、`GetCurrent(0)==null`、当前动画名 ≠ 期望 clip（被受击/其它动画覆盖）→ 立即返回 false 并标记 `Interrupted`；轨道 `track_time` 连续 `StallLimitMs=1500ms`（且非暂停）没有推进，或活跃（非暂停）等待超过 `max(4s, HitSeconds×3+4s)` 毫秒 → 标记 `Stalled` 立即返回；调用方`finally` 中仍会执行尚未执行的 `onHit`（恰好一次），并回待机（除被外部动画覆盖的情况不覆盖对方动画）。`PerformAttackAsync`/`PerformCounterAsync`/`PlayNobleAsync` 的 `onHit` 都用「hitDone 标志 + finally 补偿」保证恰好调用一次。
- 中断实测 `w4_interrupt`：普通打击开始（`ATTACK-START +20565`）后在 0.4s 触发 `artoria trigger Hit` → Spine 切到 hurt、等待检测到 clip 名变化 → `ATTACK-HIT reached=False runLive=False`（`+21457`，提前结算）→ 敌人 40→34（恰好 6 点一次）；随后再次打出一张打击：`ATTACK-START +24767 → ATTACK-HIT reached=True +25704 → ATTACK-END ended=True +26504`，敌人 34→28，手牌可正常继续出牌（PlayPhase 未卡死）。被受击打断时不回切待机（让 hurt→stand 自然播放），立绘位移被 `NotifyExternalTrigger` 的 `CancelLunge` 归位。

**各攻击的流程**

| 动作 | 卡牌/入口 | 流程 |
|---|---|---|
| 普通攻击 | `StrikeArtoria.OnPlay`（`ARTORIA-STRIKE_ARTORIA`） | `ArtoriaAnim.PerformAttackAsync(me, target, heavy:false, onHit: DamageCmd.Attack(6).FromCard(...).WithNoAttackerAnim().Targeting(target).Execute(ctx))`：先启动 `attack_b` 与靠近目标 Tween → 命中事件/0.9333s → 在 `onHit` 中同步执行 `AttackCommand` 结算 6 伤害（保留原生力量/易伤修正与 `AfterAttack` 等钩子）→ 等 1.7333s 片段播完 → `CancelLunge` + 切回 `stand`。`WithNoAttackerAnim()` 关闭 `AttackCommand` 自己「先播 Attack 并等 `AttackAnimDelay`」的旧机制，动画完全由本类驱动。 |
| 风王铁槌 | `StrikeAirCard.OnPlay`（`ARTORIA-STRIKE_AIR_CARD`） | 同上但 `heavy:true`（`fsm_attack_ex`，1.5s 命中、2.2s 结束）；伤害仍为 `floor(打出时格挡×Percent/100)`，在 `onHit` 中作为 `AttackCommand`（WithNoAttackerAnim）结算；收招回位后才生成风王结界。 |
| 反击（组） | `CounterPhase.ResolveRequestAsync` → `ArtoriaAnim.PerformCounterAsync` | 逐击：启动该段动画 → 命中时点 → `onHit(hitIndex)` 中 `CreatureCmd.Damage` 这一击 → 临时力量（魔力放出）→ 等该段播完 → 下一击；`CounterStancePower.NotifyRetaliate` 每组只一次。`w6_counter3`：`COUNTER-START hits=3 duration=5.833`；`COUNTER-HIT hit=1 clip=attack_b`→`COUNTER-END hit=1 ended=True`→`hit=2 clip=spell02`→`COUNTER-END hit=2`→`hit=3 clip=spell`→`COUNTER-END hit=3`；每击 hp 40→38（+29732ms）→36（+32533ms）→34（+34705ms），三次后无第四段。`w1_counter4`：四击 hp 40→38（+30782ms）→36（+33506ms）→34（+35635ms）→32（+39668ms），`GROUP-DONE delivered=4/4`。 |
| 反击架势++ 终结 | `CounterPhase.ResolveStanceFinishAsync` → `PerformAttackAsync(heavy:true)` | 所有请求后，`fsm_attack_ex` 命中（1.5s）时对全部当时存活敌人各一次 `CreatureCmd.Damage(count×per)`；等收招后 `CleanupAsync` 移除架势。 |
| Excalibur | `ExcaliburCard.OnPlay` → `ArtoriaAnim.PlayNobleAsync` | 见 3.10.5。 |
| 技能/能力牌 | `PlaySpell`/`PlaySpell02`（同步） | 仍直接 `SetAnimationTrigger("ArtoriaSpell"/"ArtoriaSpell02")` 经原版 `CreatureAnimator` 播 `spell`/`spell02`（不等待、不结算伤害）；宝具演出期间会被前缀吞掉（不覆盖 NP_actor）。 |

#### 3.10.5 Excalibur：演出保护与伤害时序（`Cards/ExcaliburCard.cs` + `ArtoriaAnim.PlayNobleAsync` + `Patches/ArtoriaNoblePatch.cs`）

**最新强化表（`ExcaliburCard.OnUpgrade`）**

| 等级 | 费用 | 每点辉光伤害 | 最低辉光 | 关键词 |
|---|---:|---:|---:|---|
| 基础 | 2 | 2 | 8 | Retain + Exhaust |
| `+` | **1**（`EnergyCost.UpgradeBy(-1)`） | 2 | 8 | Retain + Exhaust |
| `++` | 1（费用不再变） | **3**（`DamagePerGlow.UpgradeValueBy(1)`） | **8（不再降低）** | Retain + Exhaust |

- `GlowCost` 不再被升级修改；`+`/`++` 的 `artoria desc` 预览文本相应变化（实测 `+`：`每点辉光 2 点伤害…至少需要 8 点辉光`；`++`：`每点辉光 3 点伤害…至少需要 8 点辉光`；`++` 状态 `cost=1、lvl=2、kw={Exhaust,Retain}`）。旧版 `+` 每点 3/`++` 最低 6 已废弃。
- `IsPlayable` 仍要求当前辉光 ≥ `GlowCost`（8）；`CanonicalKeywords` 保留 `Retain, Exhaust`（旧牌打出后进消耗堆、新牌在 `PileType.Hand` 顶部生成）。

**时序（`OnPlay` 全程 `await ArtoriaAnim.PlayNobleAsync(me, onHit)`）**

1. 校验辉光 ≥ 8；计算 `damage = glow × DamagePerGlow`。
2. `PlayNobleAsync`：`state.PlayingNoble = true`（token++）；`RegisterNoble` 使 `ShouldProtectCombat(combatState)` 为真。`Hook.ShouldStopCombatFromEnding` 的 Harmony Postfix（`ArtoriaNoblePatch`）在保护期间强制返回 true → `CombatManager.IsCombatEnding/IsOverOrEnding` 为 false → 即使敌人全灭也不会提前 `EndCombatInternal`；卡牌动作本身也在 `await`，`ActionExecutor` 不会在 `OnPlay` 返回之前调用 `CheckWinCondition`。
3. 直接驱动 Spine：`SetAnimation("NP_actor", loop:false)`；等待命中节点：`WaitCoreAsync(..., HitSeconds=12.2, hitEvent=null, nobleToken)`；命中条件 `track_time >= 12.2`（或 `entry.IsComplete()`），期间每帧检查宝具 token/PlayingNoble/存活/战斗进行/节点/轨道名。
4. 到达 12.2s：执行 `onHit`（恰好一次）：`PowerCmd.Remove<GlowPower>(me)`（**一次性清除全部辉光层数**，不是减到 0 而是移除整个 Power）→ `DamageCmd.Attack(damage).FromCard(this, cardPlay).WithNoAttackerAnim().TargetingAllOpponents(combatState).Execute(choiceContext)`（全体每敌各 `damage`，吃力量/易伤等原生修正；`FromCard` 保证算作宝具卡本身，无默认攻击动画）→ `CreateCard<ExcaliburCard>(player)` + `CardPileCmd.AddGeneratedCardToCombat(..., PileType.Hand, player, CardPilePosition.Top)`（**生成新的 Excalibur 进手牌顶部**）。以上三步都在命中节点一次完成。
5. `onHit` 完成后继续 `WaitCoreAsync(..., 17.5, ...)` 等待 NP_actor 剩余收招；只有 `track_time` 到达 17.5（或 `IsComplete`）才 `completed=true`。`onHit` 执行期间若动画已经播完，`WaitCoreAsync` 会在下一帧直接读到 `track_time>=17.5` 立即通过。
6. `finally`：`UnregisterNoble`（保护计数--，减到 0 清空 `_nobleCombat`）；若 token 仍属于本次（未被死亡等终止）：`PlayingNoble=false; NobleToken++`；若 `creature.IsAlive` → `BackToIdle` 以 `SetAnimation("stand", loop:true)` 回待机（`clip=-、noble=False、tokens n:2、nobleActive=0`）。`OnPlay` 返回后 `ActionExecutor` 才走 `CheckWinCondition`：若全灭 → 正常结束战斗、进入奖励界面（`w2_noble`：`np_08/np_09` 仍为战斗场景收招，`np_10` 已是奖励界面）。
7. 宝具演出期间的普通动画保护：`ArtoriaDeathPatch` 的 Harmony **Prefix** 在 `NCreature.SetAnimationTrigger` 之前调用 `ArtoriaAnim.ShouldSwallowTrigger`——`PlayingNoble` 为真且目标挂着 `ArtoriaSaberSpine` 时，除 `Dead` 与 `ArtoriaNoble` 之外的所有 trigger（`Hit`、`Attack`、`Cast`、`PowerUp`、`ArtoriaSpell`、`ArtoriaSpell02`、`Idle` 等）直接返回 false 跳过原版动画切换；`NotifyExternalTrigger` 也会在 `PlayingNoble` 时直接 return，不再清宝具标记。`ArtoriaAnimator` 的 `Attack` 条件分支在宝具中返回 false（也不会覆盖）。`w2_noble` 实测：开演后 2.2s 真实掉血 1 点的 `Hit`、以及 `ArtoriaSpell`/`Cast`/`Attack`/`ArtoriaSpell02`/`Idle` 六种触发全部记录 `SWALLOW-TRIGGER`，之后 `NOBLE-HITPOINT reached=True`、`NOBLE-COMPLETE reachedEnd=True`、`NOBLE-END completed=True` 正常完成。
8. 终止条件：`Dead` 触发 → `NotifyExternalTrigger` 清 `PlayingNoble`/递增 token/取消等待（`NP_actor` 不再回待机，交给死亡补间）；玩家死亡、`CombatManager.IsInProgress=false`、节点销毁/离开场景树、轨道停滞/超时 → 等待立即返回；`onHit` 若尚未执行则在 `finally` 中补调用一次（若战斗已结束 `AttackCommand` 自身会安全返回），保护计数在 `finally` 中一定释放，不会永久挂起。
9. 宝具不再被截断：不再有 `NoblePreviewSeconds`/定时器切 Idle；结束由 17.5s 轨道时间（`PlayNobleAsync` 的 `WaitCoreAsync`）判定，而不是固定 wall-clock 定时器。动画自身时间 17.5 秒；墙钟时间因游戏 `NHitStop`（命中时 `Engine.TimeScale` 降低）会略长——`w7_noble_survive` 记录 `NOBLE-START +31123ms → NOBLE-HITPOINT +44998ms（差 13875ms，对应动画 12.2s）→ NOBLE-COMPLETE +51192ms（差 6194ms，总 20069ms 墙钟）`。`w2_noble`：`NOBLE-START +38210 → HITPOINT +52102 → COMPLETE +58253`（总 20043ms）。

**本轮实测结果索引**：`t2_phase_basic`、`t3_guard_unmoving`、`t4_focus`、`t5_wind`、`t6_mana`、`t7_stance`、`t8_real_turn`、`t9_noble_mech`（headless 机制/数值）与 `w0_counter1`、`w1_counter4`、`w2_noble`、`w3_attack`、`w4_interrupt`、`w5_instant`、`w6_counter3`、`w7_noble_survive`（窗口动画同步/截图）的完整说明见 6.11；日志与 trace 在 `D:\AI\work\ArtoriaTests\<name>.log` 与 `<name>.godot.log`。

---

## 四、使用了哪些原生机制 vs 哪些是自定义实现

### 4.1 复用的游戏原生机制

| 机制 | 用到的原生内容 |
|---|---|
| 模组/模型注册 | BaseLib `CustomCardModel`/`CustomPowerModel`/`CustomRelicModel`/`PlaceholderCharacterModel`、`[Pool]`、`ModelDb` |
| 卡牌强化与存档 | 原版 `CardModel.CurrentUpgradeLevel / MaxUpgradeLevel / IsUpgradable / UpgradeInternal / FinalizeUpgradeInternal`、动态变量 `DynamicVar`/`BlockVar`/`EnergyVar`、`EnergyCost.UpgradeBy`、关键字 Exhaust/Retain、原版读档升级重放 |
| 卡牌结算 | `DamageCmd.Attack`、`CreatureCmd.Damage`、`CreatureCmd.GainBlock`、`CreatureCmd.Heal`、`PowerCmd.Apply/Remove`、`PlayerCmd.GainEnergy`、`CardPileCmd.AddGeneratedCardToCombat`、`combatState.CreateCard<T>` |
| 格挡保留 | 原版 `BarricadePower`（壁垒）与其 `ShouldClearBlock` 机制 |
| 复活 | 原版死亡预防链 `ShouldDie` → `AfterPreventingDeath`；原版 `CreatureCmd.Heal` 与 `DexterityPower` |
| 篝火 | 原版 `RestSiteOption`/`SmithRestSiteOption`、`TryModifyRestSiteOptions` 钩子；BaseLib `CustomRestSiteOption`；原生 `CardSelectCmd.FromDeckForUpgrade`、`CardCmd.Upgrade`、`Hook.AfterRestSiteSmith`、`Hook.AfterRestSiteHeal` |
| 反击时机 | 原版伤害结算后钩子 `AfterDamageReceived` / `AfterDamageGiven`；伤害预览修正钩子 `ModifyDamageAdditive` |
| 攻击动作结束 | 原版 `AfterAttack(AttackCommand)`：整次攻击命令结束只触发一次，`command.Results` 给出每一段的 `DamageResult`（用于「不动如山」的完全格挡判定） |
| 阶段结束 | 原版 `AfterSideTurnEnd(side == Enemy)`：用于反击架势 `++` 的终结结算、集火阶段递减与各类本回合状态清除 |
| 攻击触发 | 原版 `AfterAttack(AttackCommand)`（按一次攻击命令计，多段只一次） |
| 力量/敏捷/神器 | 原版 `StrengthPower`、`DexterityPower`、`ArtifactPower`、`PowerType`/`PowerStackType` |
| 意图识别 | 原版 `monster.NextMove.Intents`、`IntentType`、`Monster.IsPerformingMove` |
| 持久化 | BaseLib `SavedSpireField<TModel,T>`（阿瓦隆冷却）、原版 `CurrentUpgradeLevel`（强化学） |
| 控制台命令 | 游戏原版控制台命令框架（仅 DebugOnly 测试命令） |
| 角色动画 | 原版 `CreatureAnimator` / `AnimState`（`MegaCrit.Sts2.Core.Animation`）、`CharacterModel.GenerateAnimator(MegaSprite, Creature)` 虚方法、`NCreature.SetAnimationTrigger` / `CreatureCmd.TriggerAnim` 触发链、`MegaSprite` / `MegaAnimationState` / `MegaTrackEntry` 绑定 |
| Spine 运行时 | 游戏内置的 `SpineSprite` / `SpineAtlasResource` / `SpineSkeletonFileResource` / `SpineSkeletonDataResource`（`ClassDB.Instantiate` 动态调用，与参考模组加载方式一致） |
| 场景测试 | 游戏自带 `ScenarioRunner` 与 `fight`/`play`/`card`/`upgrade`/`relic`/`energy`/`block`/`screenshot` 等脚本/控制台命令 |

### 4.2 需要自定义实现的部分

| 自定义 | 原因与说明 |
|---|---|
| `MaxUpgradeLevel=2` + 分等级 `OnUpgrade` + `Title` / `LevelNote` | 原版只有一次强化；通过原生虚成员扩展，不复制卡牌、不改原版牌；卡面只显示当前等级效果，机制变化文本（`LevelNote`）按当前等级注入，数值由原版 `DynamicVars` 自动显示 |
| `CounterPower` | 原版没有「共享每敌每回合 3 次计数 + 完全格挡加成 + 仅敌人攻击触发」的反击机制；普通 `ThornsPower` 的时机、计次、数值规则都不满足需求 |
| `CounterPower` 的集火 / 架势加成 / 触发计数扩展 | 原版没有「集火目标跨阶段」「每次反击额外伤害」「按实际触发次数在阶段结束时全体结算」；全部加在共享 `Retaliate` 一处，不改变触发条件与 3 次上限 |
| `CounterStancePower` | 原版没有对应机制：承载架势光环（`Amount` 叠层）、`++` 终结倍率、本回合实际触发的反击次数，并在敌方回合结束时结算/清除 |
| `UnmovingPower` | 原版没有「下一次完全格挡敌人攻击时额外触发一次反击」的机制：按整次 `AttackCommand` 的 `Results` 聚合判定完全格挡，再走 `CounterPower.Retaliate` |
| `KingsGuardPower` | 原版没有「队友伤害分担 + 转移经自身格挡 + 共享反击上限」机制；用 `ModifyDamageAdditive` + `AfterDamageGiven` 组合实现 |
| `ManaBurstAuraPower`、`ManaBurstStrengthPower` | 原版 `TemporaryStrengthPower`（或等价物）在自身回合结束即清除，不满足「持续到敌方回合结束」；故自写临时力量并在敌方回合结束时移除与扣回 |
| `GlowPower` 与辉光统计逻辑 | 原版没有按卡牌结算的辉光资源与「无伤 / 给予 Buff」加分规则 |
| `InsightGuardPower` | 原版没有「阻止敌人本次行动添加的负面牌」的通用机制；用生成后立即移除并计次的方式实现（见限制） |
| `AvalonRelic` 的复活逻辑 | 原版没有复活遗物；用原生死亡预防链实现；`ReviveReady` 用 `SavedSpireField` 持久化 |
| `FarAvalonSmithOption` | 原版篝火「锻造」固定只升一次；替换同 `OptionId` 的原生选项以复用标题/图标/描述，并连续执行两次原生的选择 + 升级流程 |
| `StrikeArtoria` / `DefendArtoria` | 原版打击/防御属于铁甲战士卡池且上限 1 次强化；为满足「阿尔托莉雅的所有卡牌可强化两次」，新建两张起始基础牌（数值仍为原版打击 6/+3/+3、防御 5/+3/+3） |
| `Anim/SaberSpine.cs`、`Anim/ArtoriaAnimator.cs`、`Anim/ArtoriaAnim.cs` | 原版没有「把某个自定义角色的骨架换成 FGO Saber Spine 并接管动作」的现成配置：本模组覆写 `GenerateAnimator`，自写 Saber 骨架加载/挂载（隐藏铁甲战士 `%Visuals`）与动画状态机/表现层触发入口；不改铁甲战士或全局默认；动画只切换播放，不参与数值/流程 |
| `Patches/ArtoriaDeathPatch.cs` | Saber 没有 die 动画：Harmony Postfix 在 `NCreature.SetAnimationTrigger("Dead")` 时对 `ArtoriaSaberSpine` 做倾斜倒下补间（只对阿尔托莉雅视觉生效） |
| `Visuals/ArtoriaUiArt.cs` 的 6 个 Harmony 补丁 | 原版/BaseLib 只提供 `Custom*Path` 资源路径（走 `ResourceLoader` 的导入资源，散装 PNG 无法直接给）；本模组在显示层替换：`CharacterModel.IconTexture`/`IconOutlineTexture`（返回 `ImageTexture`）、`CharacterModel.Icon`（返回自建 TextureRect）、`NCharacterSelectButton.Init`/`InitAsRotating`（换 `%Icon.Texture`）、`NCharacterSelectScreen.SelectCharacter`（隐藏原版背景子节点 + 追加 `ArtoriaSaberBg`）。仅 `ArtoriaCharacter` 生效，不改原版资源、不影响其他角色；缺失 UI 文件时回退原版占位 |
| 测试辅助 `TestScenarioGatePatch`、`artoria` 命令 | 仅用于在正式版 exe 上跑游戏自带 ScenarioRunner 做真实引擎内测试；正常游玩不激活（需环境变量或 `test_scenario.flag`），且不改变任何游戏规则。2026-12-31 增加 `artoria model`（把 ScenarioRunner 的 Ironclad 玩家临时换成 ArtoriaCharacter 以验证动画）、`artoria uidump`（UI 素材与原版占位资源存在性自检）、`artoria spinetest`（用内置 spine-godot 加载 Atlas 转换工程） |

---

## 五、编译结果

- 工具链：.NET SDK 9.0.321（`dotnet build -c Release`），目标 `net9.0`；引用游戏目录 `sts2.dll`、`GodotSharp.dll`、`0Harmony.dll` 与 BaseLib 3.4.10 的 `BaseLib.dll`。
- 结果：**已成功生成，0 个错误**。仅 1 个非功能性警告 `MSB3539`（`BaseIntermediateOutputPath` 在 csproj 内设置晚于 MSBuild 使用，只影响中间产物缓存位置，不影响产物）。
- 历史版本（2026-12-31 20:32，三张辅助技能牌）：`Artoria.dll` 77,312 字节，SHA-256 `CC84583758A27ACB…`。
- 历史版本（2026-12-31 21:48，角色动画替换为 FGO Saber Spine 动画）：`Artoria.dll` 88,064 字节，SHA-256 `B2D6DF4EAF6E802B…`（完整值 `B2D6DF4EAF6E802BC739E0CBC710AE31D1D21C338205F9C2AE23C25C2966D91C`）。新增 `src/Anim/*`、`src/Patches/ArtoriaDeathPatch.cs`、`assets/saber/spine/*`。
- 历史版本（2026-12-31 晚，选人/头像替换 + 占位键修正 + Atlas→Spine 验证探针）：`Artoria.dll` 99,840 字节，SHA-256 `6BF0BBDD5BF08BA408C6E17E18ECA1E9809937236730B139D314B2413E34B8FE`（前缀 `6BF0BBDD5BF08BA4`）。新增 `src/Visuals/ArtoriaUiArt.cs`、`src/Testing/SpineAtlasProbe.cs`、`assets/saber/ui/*`（约 6.1 MB）；修改 `ModEntry.cs`、`Testing/ArtoriaConsoleCmd.cs`（`uidump`/`spinetest`）、卡牌与 Power 的 `ArtKey`、遗物的 `IconKey`（占位键修正为原版真实资源名）。`assets` 合计约 38.2 MB（Spine 32.4 MB + UI 6.1 MB）。
- 历史版本（2026-12-31 深夜，玩家可见文案二次精简）：`Artoria.dll` 101,888 字节，SHA-256 `39B5263809BDA26AAEBAFB8A0F7EB0ADDC23B7E69932B2E11C26F0463ED4A16F`（前缀 `39B5263809BDA26A`）。修改 `src/Cards` 的 10 张卡（`KnightsCounterCard`、`KingsGuardCard`、`InvisibleAirCard`、`StrikeAirCard`、`ManaBurstCard`、`InstinctCard`、`ExcaliburCard`、`KnightsChallengeCard`、`UnmovingCard`、`CounterStanceCard`；`ArtoriaBasicCards.cs` 的打击/防御原文案已符合要求、未改）的 `Localization`/`LevelNote`；8 个 Power（`CounterPower`、`CounterStancePower`、`GlowPower`、`InsightGuardPower`、`KingsGuardPower`、`ManaBurstAuraPower`、`ManaBurstStrengthPower`、`UnmovingPower`）与 3 件遗物（`ExcaliburRelic`、`AvalonRelic`、`FarAvalonRelic`）的 `Localization`；`ArtoriaCharacter.cs` 的角色简介与 `cardsModifierTitle`/`cardsModifierDescription`；`CounterPower` 实现 `IAddDumbVariablesToPowerDescription` 注入 `FullBlockLine`（完全格挡加成说明）；`Testing/ArtoriaConsoleCmd.cs` 新增 DebugOnly `texts` 测试命令。**未改数值、费用、稀有度、强化机制、关键词或战斗逻辑**。编译 0 错误（仅 1 个非功能性 MSB3539 警告）。已同步部署到成品目录、游戏 `mods\Artoria`、独立实例 `ArtoriaStandalone` 与隔离测试实例；**重开游戏后生效**。
- 历史版本（2026-12-31 深夜，战斗动画修复：攻击靠近目标 + Excalibur 完整演出）：`Artoria.dll` 104,448 字节，SHA-256 `2439030885C942C0CE8485FD1BA5FBF22A5C75E47624D74BE4E3065A406F8851`（前缀 `2439030885C942C0`）。当时仅改表现层（Attack 靠近 Tween、目标记录、NP_actor 17.5s 包络与计时器回待机），**未改伤害/数值/反击/回合逻辑**；其中「宝具纯表现不阻塞流程」「即时反击」「风王++ 仅表现」已被 2027-01-01 当前版本取代（见 3.10）。
- 历史版本（2027-01-01，战斗机制与动画同步重做）：`Artoria.dll` **144,384 字节**，SHA-256 `E437D79B08750DF96ADD1E0A8639CA41F7C31D71A74D773F74307D2C88EEFE48`（前缀 `E437D79B08750DF9`，编译时间 2027-01-01 00:55:33）。修改 `src/Anim/ArtoriaAnim.cs`（重写为可等待 Spine 演出驱动、事件/轨道命中、异常兜底与宝具保护）、`src/Anim/ArtoriaAnimator.cs`（去掉反击排队链，只留兜底分支）、`src/Cards/ManaBurstCard.cs`（0 费、无能量收益）、`src/Cards/InvisibleAirCard.cs`（`InvisibleAirPower` 反击模式、`++` 移除消耗、`CounterHits`）、`src/Cards/StrikeAirCard.cs` 与 `src/Cards/ArtoriaBasicCards.cs`（命中时结算，`WithNoAttackerAnim`）、`src/Cards/ExcaliburCard.cs`（异步完整演出、命中时消耗/伤害/生成新牌、最新强化表）、`src/Powers/CounterPower.cs`（请求收集/阶段入口/按敌人组数上限）、`src/Powers/CounterStancePower.cs`、`src/Powers/UnmovingPower.cs`、`src/Powers/KingsGuardPower.cs`、`src/Powers/ManaBurstAuraPower.cs`、`src/Powers/ManaBurstStrengthPower.cs`（生命周期与统一清理）、`src/Patches/ArtoriaDeathPatch.cs`（Prefix 宝具期间吞触发）、`src/Testing/ArtoriaConsoleCmd.cs`（新测试命令与状态输出）；新增 `src/Anim/ArtoriaClips.cs`、`src/Powers/CounterPhase.cs`、`src/Powers/InvisibleAirPower.cs`、`src/Patches/ArtoriaNoblePatch.cs`。编译 0 错误（仅 1 个非功能性 MSB3539 警告）。**已部署**：成品目录、真实游戏 `mods\Artoria`、隔离测试实例与独立实例 `ArtoriaStandalone\game\mods\Artoria` 的 DLL 均为同一 144,384 字节 / `E437D79B08750DF9…`（独立实例以运行中进程 PID 53252 于 01:11:38 启动，加载的即该版本；本次未结束任何用户进程）。真实游戏与独立实例均需重新启动后加载更新。
- **当前版本（2027-01-01 晚，圣杯试炼改版第二阶段）**：`Artoria.dll` **381,440 字节**，SHA-256 **620B07570350E1039793BDAE47978F58AE1BB330C5C40BC88FFA683529B7B31D**（`dotnet build src\Artoria.csproj -c Release` 0 错误，仅既有 MSB3539）。新增 `src/Trial/GrailTrialRewards.cs`、`src/Trial/GrailTrialLines.cs`、`src/Patches/GrailTrialLoadPatches.cs`；修改 `src/Trial/GrailTrialManager.cs`、`src/Testing/ArtoriaConsoleCmd.cs`（以及 `ArtoriaCharacter.cs`/`GrailTrialPatches.cs` 注释）。实现即时发奖、独立奖励记录与逐项幂等回滚、失败结算（扣最大生命后回满）、连续失败计数、56 句原台词与 9 类池轮换/`{user}` 替换、UI 文案；详见 3.16 与 6.17。已部署仅隔离测试目录 `D:\\AI\\work\\ArtoriaTests\\isolated\\game\\mods\\Artoria`（哈希核对一致）；真实游戏 Mods / 独立实例 / 真实 settings 未动。
- 清理确认：日志输出仅剩 `ModEntry.cs` 的加载/初始化失败两处，以及 `ArtoriaAnim.Trace`/`CounterPhase.Trace` 的调试追踪（仅环境变量 `ARTORIA_ANIM_TRACE=1` 时输出 `[ArtoriaAnim][+ms=…]`/`[ArtoriaPhase][+ms=…]` 到 godot.log；正常游玩无该环境变量，零诊断输出）。

---

## 六、实机测试结果

### 6.1 测试方法

- **隔离测试实例（2026-12-31 19:56 起为默认流程）**：`setup-artoria-testenv.ps1` 初始化一次，`run-artoria-scenario.ps1 -Name <场景>` 运行（默认 `--headless` 无窗口）。可以在你正常游玩、甚至游戏正在运行时执行，两者互不干扰：
  - **游戏文件**：成品目录的 exe/pck/顶层 dll 以同卷硬链接挂到 `D:\AI\work\ArtoriaTests\isolated\game`，`data_sts2_windows_x86_64`、`controller_config` 用 junction 共享（不复制 3 GB）；**不复制你的 `mods` 目录**。
  - **mods**：测试实例只认自己的 `isolated\game\mods`：`Artoria`（每次运行从成品目录同步 DLL/JSON）、`BaseLib`、`STS2-RitsuLib`（从工坊只读复制，工坊更新后重跑 setup 刷新）。你的游戏 `mods` 永远不动。
  - **用户数据**：运行脚本只为测试子进程设置 `APPDATA` / `LOCALAPPDATA` 指向 `isolated\userdata\{Roaming,Local}`（这版 Godot 在 Windows 上正是通过这两个环境变量定位 `user://`）。test 实例的 `settings.save`、存档、日志、缓存全在隔离目录，不碰你的设置与存档；测试设置只启用 BaseLib、RitsuLib、Artoria，其它已发现模组（含默认启用的 `hammer`）显式禁用。
  - **Steam**：测试副本的 `steam_appid.txt = 480`（Spacewar 公共测试 App）。Steamworks 正常初始化，但云存储与工坊订阅属于 App 480，**碰不到 STS2（2868840）的真实 Steam 云**。
  - **放行 ScenarioRunner**：运行脚本只给测试子进程设环境变量 `ARTORIA_TEST_SCENARIO=1`（`TestScenarioGatePatch` 据此放行），不需要 `test_scenario.flag`。
  - **进程**：只按自己启动的 PID 结束测试实例，不按进程名杀进程。
  - **实测**（你当时正在游戏中）：`counter_g` 在隔离实例中 23–24 秒完成、0 ERROR/Exception，日志显示 `Loaded Mods: 3`（BaseLib、RitsuLib、Artoria）；同时你的 `SlayTheSpire2` 进程（PID 16792）全程未中断，`mods\Artoria\Artoria.dll` 哈希前后一致（`09F3696EB26FB567`）。测试日志仍在 `ArtoriaTests\counter_g.log`。
  - **云存档教训（已修复）**：只改 `APPDATA` 不能隔离 Steam 云（云存档按 Steam 账号 + AppID 走，不走 `user://`）。最初一版隔离测试在 19:47、19:53 两次仍把 `progress.save` 写到了真实 App 2868840 的云（第二次写入内容与真实存档不同），已用 Steamworks（`D:\AI\work\tools\steam-cloud-restore\`）把云端重新写回你的真实本地存档并回读校验（19:54、19:56 两次 `after` 哈希 = 当时本地真实存档哈希）；你的本地存档始终未被测试触碰。此后测试实例固定 AppID 480：验证隔离实例写出的进度哈希（`B7E29F6B…`，1618 字节）与真实云不同，真实云 `before` 与本地真实存档哈希一致（`FAEF9BCD…`、`4A047139…`）。**不要用 AppID 2868840 在隔离目录里跑 ScenarioRunner**。
- （历史，2026-12-31 早期流程）当时通过 `steam.exe -applaunch 2868840 "--scenario=<脚本>" ...` 启动，需要临时裁剪启用模组并放置 `mods/Artoria/test_scenario.flag`；该方式会结束正在运行的游戏并写你的真实 `mods`/设置/云，**已被上面的隔离实例取代，不要再使用**。
- 重要说明：ScenarioRunner 在本版本中**固定以原版铁甲战士开局**（不能直接以阿尔托莉雅角色开新档）。因此上述测试是在真实游戏引擎内，通过 `card <卡牌ID>`、`relic add <遗物ID>`、`block/energy` 等场景命令把阿尔托莉雅卡牌/遗物/能力放入战斗，再验证其实际结算。**以阿尔托莉雅角色创建新存档并正常游玩的完整流程属于需人工验证项**（见第八节）。
- 敌人布局在固定种子下仍可能不同（本次多次运行出现过 TWIG_SLIME/LEAF_SLIME 组合与血量的差异），故日志中数值以实际运行的敌人血量为准；下文引用均来自对应日志。
- 日志中的 `artoria state` 行是模组测试命令输出的完整战斗状态（角色、血量、格挡、能量、Power、遗物、敌人血量/意图、同侧盟友、牌堆）。
- **2026-12-31 新增测试命令与状态字段**（用于三张新牌）：
  - `artoria enemyattack <dmg> <enemyIdx> <hits>`：让指定存活敌人以**真实 `AttackCommand`**（`DamageCmd.Attack(dmg).FromMonster(...).WithHitCount(hits)`）对玩家侧发动多段攻击，走完整攻击流程并触发 `AfterAttack`（用于验证「不动如山」按整个攻击动作判定完全格挡）。旧的 `artoria hit` 是逐段 `CreatureCmd.Damage`、不产生 `AttackCommand`，因此不会触发不动如山。
  - `artoria kill <enemyIdx>`：直接击杀一名存活敌人（验证集火目标在反击阶段前死亡）。
  - `artoria state` 的 `COUNTER_POWER` 增加 `focus=目标:当前HP / focusStages / focusBonus / used` 字段；`COUNTER_STANCE_POWER` 增加 `retaliates / finish`；`UNMOVING_POWER` 增加 `bonus`。
  - 场景里的 `block <n>` 实测是增加格挡（`block 20` 使 block 6→26），不是覆盖；`play <卡牌ID> <目标>` 的敌人目标从 1 起、`artoria hit/enemyattack/kill` 的敌人索引从 0 起。
- **卡面文案回归（`carddesc_a.log`，19:38 最终构建）**：本次使用你当前启用的模组列表（BaseLib、STS2-RitsuLib、RandomForeseer、Artoria）加 `test_scenario.flag` 运行。曾尝试按旧方式把模组裁剪到只留 BaseLib+Artoria，但你的进度存档已包含 WineFox 等模组的解锁项，禁用后在原版资源预加载阶段崩溃（`Preloading 'characters=IRONCLAD' assets` 处，与本模组描述代码无关）；因此卡面文本回归没有裁剪模组。该场景只读取卡牌描述文本（`artoria desc <手牌索引>` 调用原版 `GetDescriptionForPile`，并用原版 `CloneCard` + `UpgradeInternal` 模拟升级预览），不依赖随机遗物的伤害数值；场景中迎击格挡显示 8/11/14（= 6/9/12 基础 + 先打出的风王结界++ 提供的 2 点敏捷）属原版正确的战斗内修正。

### 6.2 各场景结果

| # | 场景/日志 | 验证内容 | 实测关键观测 | 结论 |
|---|---|---|---|---|
| 1 | `counter_g.log`（最终构建重跑） | 迎击：完全格挡/部分格挡反击、多段、上限 | 开局打迎击：`hp=80/80 block=6 energy=2`，`COUNTER_POWER:2{fullBlockBonus=2,self=True}`；对己 `hit 5`（1 段，完全格挡）→ block 6→1、hp 80、TWIG_SLIME_M 26→22（反击 2+2=4）；`hit 3` → hp 80→78、block 0、敌 22→20（反击 2）；`hit 2` → hp 78→76、敌 20→18（第 3 次）；第 4 次 `hit 2` → hp 76→74、敌 18 **不变** | 通过 |
| 2 | `counter_a`~`counter_c`、`guard_a`（过程日志） | 多段攻击逐段结算；多个敌人计数独立 | 多段（多 hits）每段独立触发并按 3 次截断；对敌 A 触发 3 次后，敌 B 的受击仍可触发 | 通过 |
| 3 | `manaburst_a.log` | 魔力放出：能量、主动攻击、反击触发、多段只一次、敌方回合结束清除 | 打出后 `energy=3`，`AURA:1`；打迎击 → block 6、energy 2；打出原版 2 段攻击 `TWIN_STRIKE` → `STRENGTH_POWER:1` 与 `MANA_BURST_STRENGTH_POWER:1`（两段仅 +1 力量一次）；随后敌方攻击触发反击 → 力量由 1→2，且该次反击伤害为 2+2+1=5（LEAF_SLIME_S 11→6）；`endturn` 后新回合 `STRENGTH`、`MANA_BURST_STRENGTH`、`AURA` 全部清除 | 通过 |
| 4 | `wind_a.log` | 风王铁槌基础/+：75%、90%、不耗格挡、生成/消耗 | block=6 energy=23；铁槌未强化（lvl0 cost1 Exhaust）→ 敌 26→22（floor(6×0.75)=4），block 仍 6，抽牌堆出现 `风王结界 lvl0`，消耗堆出现 `风王铁槌 lvl0`；升级一次 → 90%，敌 22→17（floor(6×0.9)=5），block 6；生成第二张风王结界；消耗堆第二张铁槌 lvl1 | 通过 |
| 5 | `wind_c.log`（最终构建，修复后新增） | 风王铁槌++：100% 倍率 + 0 费 | `upgrade 5` 两次 → `风王铁槌+` → `风王铁槌++`；state 中 `ARTORIA-STRIKE_AIR_CARD\|风王铁槌++\|lvl=2\|cost=0\|kw={Exhaust}`；block=6，敌 LEAF_SLIME_M 33→27（**6 点 = 6×100%**；若仍是 90% 应为 5 点）；energy 打出前后均 23（**0 费**）；block 仍 6（不耗格挡）；抽牌堆出现 `风王结界 lvl=0`，消耗堆 `风王铁槌++ lvl=2 cost=0`；日志无 ERROR/Exception | 通过 |
| 6 | `wind_b.log` | 风王结界++：敏捷提升、生成铁槌自带 + | 风王结界++ 打出：block=9、`DEXTERITY_POWER:2`、energy 2；抽牌堆出现 `ARTORIA-STRIKE_AIR_CARD\|风王铁槌+\|lvl=1\|cost=1\|Exhaust`（生成的铁槌自带一次强化）；循环中每次只生成 1 张且打出牌消耗 | 通过 |
| 7 | `instinct_ctrl.log` / `instinct_a.log` | 直感：意图分流、阻止负面牌 | 对照组结束回合后弃牌堆出现 `SLIMED`（黏液）；实验组对攻意图（TWIG_SLIME_S）打出 → hp80 block=6、无其他变化；对 StatusCard 意图（TWIG_SLIME_M）打出 → `INSIGHT_GUARD_POWER:1`；结束回合后 Power 被消费移除，**日志全篇无 SLIMED**（成功阻止该次添加） | 通过 |
| 8 | `cultists_a.log` | 直感++：无需目标、对全体按各自意图分别生效 | 直感升两次为 `直感++|lvl=2|cost=1|kw={}`；不带目标打出 → energy 3→2，`STRENGTH_POWER:4` 与 `MANA_BURST_STRENGTH_POWER:4`（两个敌人各 Buff 意图 → 各 +2 临时力量，共 +4） | 通过 |
| 9 | `excalibur_b.log` | Excalibur 战斗开始固定发牌、保留、辉光不足不可用 | 战前 `relic add ARTORIA-EXCALIBUR_RELIC` → 开局手牌含 `ARTORIA-EXCALIBUR_CARD\|Excalibur · 誓约胜利之剑\|lvl=0\|cost=2\|kw={Retain,Exhaust}\|canplay=False`；`artoria canplay 0` → `canplay=False`（辉光不足 8） | 通过 |
| 10 | `excalibur_a.log` | 辉光累积（基础/无伤/正面增益）、不按段、格挡不算、使用消耗、全体伤害、即时新宝具、自身不发光 | 打原版防御（给格挡）→ `GLOW:2`（基础 1 + 无伤 1；格挡不算 Buff）；打原版打击造成实际伤害 → `GLOW:3`（基础 +1）；打迎击（给 CounterPower Buff）→ `GLOW:6`（+3：基础 1 + 无伤 1 + 正面增益 1）；打魔放（+能量 + Aura Buff）→ `GLOW:9`（+3，能量净不变）；此时 `Excalibur canplay=True`；打出 Excalibur → energy 20→18（-2），`GLOW_POWER` 消失（辉光全清），全体敌人：TWIG_SLIME_S、LEAF_SLIME_S 死亡，TWIG_SLIME_M 20→2（**-18 = 9×2**）；手牌出现新的 `Excalibur lvl0 cost2 {Retain,Exhaust} canplay=False`；消耗堆出现旧 Excalibur；辉光未因宝具自身增加 | 通过 |
| 11 | `avalon_a.log` / `avalon_b.log` | 阿瓦隆：格挡保留、复活 25%+2 敏捷、冷却、篝火恢复、敏捷不跨战斗 | 开局 `BARRICADE_POWER:1`；`block 10` 后结束回合到新回合仍 block=10；`artoria hit 999` → hp **20/80**（25%）、block 0、`DEXTERITY_POWER:2`、`revive ready=False`；`artoria restsmith`（模拟篝火锻造钩子）→ `ready=True`。第二场战斗：hp 仍 20/80、`BARRICADE_POWER:1`、**无 `DEXTERITY_POWER`**（敏捷不跨战斗）、`ready=False`（冷却跨战斗保留） | 通过 |
| 12 | `guard_a.log` | 王之守护：分担、经自身格挡、盟友剩余伤害、取整、盟友反击、共享上限 | 打迎击+王守护后：`KINGS_GUARD:10`、`COUNTER:2`；`artoria ally` 加入同侧原版教主（41/41）作盟友；`allyhit 20`（敌对盟友 20）→ 玩家 block 6→4（**转移 2=floor(20×10%)，经自身格挡**）、hp 仍 80，盟友 41→23（承担 18），敌 10→8（反击 2）；`allyhit 6` → block 4 不变（floor(0.6)=0）、盟友 23→17、敌 8→6；`allyhit 6` → 盟友 17→11、敌 6→4；`allyhit 6` → 盟友 11→5、敌 4 **不变**（每敌每回合 3 次用尽）；随后对己 `hit 5`（阿尔托莉雅自己受击）→ hp 80→79、block 0，敌 4 **仍不变**（与迎击共享上限） | 通过 |
| 13 | `guard_b.log` | 王之守护++ 移除消耗、分担叠加与 40% 上限 | 升级两次：`王之守护++|lvl=2|cost=1|kw={}`（**Exhaust 已移除**）；打出 ++ 版 → `KINGS_GUARD_POWER:15`、`COUNTER_POWER:2{fullBlockBonus=0,self=False}`；再打 4 张未强化王守护 → 15→25→35→40→40（每次 +10，到 40 封顶不再增加） | 通过 |
| 14 | `restsite_a.log` | 遥远的理想城：篝火选项 | 无该遗物：`ARTORIA_RESTSITE HealRestSiteOption:HEAL \| SmithRestSiteOption:SMITH`；持有 `FAR_AVALON_RELIC`：`HealRestSiteOption:HEAL \| FarAvalonSmithOption:SMITH`（原生 SMITH 被替换为双锻造选项，HEAL 保留）；`restsmith`/`restheal` 后无异常 | 部分通过（选项替换已实测；两次选牌的 UI 流程未自动化） |
| 15 | 模型注册（`dump` 日志） | 所有模型注册成功 | 9 张卡（DEFEND_ARTORIA、EXCALIBUR_CARD、INSTINCT_CARD、INVISIBLE_AIR_CARD、KINGS_GUARD_CARD、KNIGHTS_COUNTER_CARD、MANA_BURST_CARD、STRIKE_AIR_CARD、STRIKE_ARTORIA）、角色 `ARTORIA-ARTORIA_CHARACTER`、3 件遗物、6 个 Power、3 个池均在模型表中；日志无能量图标缺失等报错（已修复 CardPool 能量图标路径） | 通过 |
| 16 | `carddesc_a.log`（最终构建，19:38 重跑） | 卡面描述按强化等级显示、升级预览高亮、关键字不重复 | 9 张可升级卡（2 张起始基础牌、6 张核心牌、Excalibur）× 3 个等级共 27 条描述。未强化卡只显示基础效果，例如：打击「造成 6 点伤害。」；直感「选择一名敌人…6 格挡/1 临时力量/1 神器/1 张」；王之守护「…10%，最高 40%。」+ 自动关键字 `[gold]消耗[/gold]`；风王结界「1 敏捷、6 格挡…」；风王铁槌「75%…」；魔力放出「1 能量/1 力量」；Excalibur「每点辉光 2…最低 8」。全部不含「强化（+）」「强化（++）」「已强化」字样。升级预览（克隆并升一档）显示下一档并绿色高亮差异：打击 6→`[green]9[/green]`→`[green]12[/green]`；直感 6/1/1/1→`[green]9/2/2/2[/green]`，`+` 卡预览 `++` 时出现「对所有敌人分别生效，」；王之守护 `+` 预览 `++` 时 `[gold]消耗[/gold]` 消失并出现「可重复打出，继续叠加分担比例。」；风王结界 `+` 预览 `++` 时显示 `[green]2[/green]` 敏捷与「生成的风王铁槌自带一次强化。」；铁槌 `[green]90[/green]%`→`[green]100[/green]%`；迎击 2/3/3 反击与 2/3 完全格挡额外；魔力放出 1/1/2 能量与 1/2/2 临时力量；Excalibur `[green]3[/green]` 每点伤害→最低 `[green]6[/green]` 辉光。满级卡预览返回 `preview=none`；日志 0 个 `ERROR/Exception`；全文无「重放」字样 | 通过 |
> 说明：`counter_d/e/f`、`instinct_survey` 等为早期探索日志，当时其它模组的随机符文遗物改写了伤害数值，结果作废。上表第 1–15 项取自「仅 BaseLib+Artoria」干净环境（`wind_c.log` 为 19:16 构建的日志）；第 16 项 `carddesc_a.log` 与第 1 项 `counter_g.log` 的最新一次重跑为 19:37–19:38 最终构建在「BaseLib+STS2-RitsuLib+RandomForeseer+Artoria」下的日志（原因见 6.1）。

### 6.3 三张辅助技能牌实测（2026-12-31 新增，最终构建 `CC845837…`）

> 注：本节 N1/N9/N15/N16 等引用的卡面文字是三张新牌加入时（2026-12-31 晚二次精简前）的历史构建文本；**当前玩家可见文案以 3.9 / 6.9 为准**。
>
> 全部在隔离测试实例（AppID 480、私有 APPDATA、只启用 BaseLib / RitsuLib / Artoria）中用 ScenarioRunner 运行，日志在 `D:\AI\work\ArtoriaTests\`；每个场景均 `Scenario completed` 且 `ERROR/Exception lines: 0`。同一种子下史莱姆群的种类/血量会变化，下表按各次日志的实际布局记录（攻击者与集火目标的名字/索引均来自对应日志）。

| # | 场景/日志 | 验证内容 | 实测关键观测 | 结论 |
|---|---|---|---|---|
| N1 | `new_desc_a.log` | 三张牌的注册、ID、卡面描述、升级预览（基础 / + / ++ 各 3 条） | 三张牌 `ARTORIA-KNIGHTS_CHALLENGE_CARD` / `ARTORIA-UNMOVING_CARD` / `ARTORIA-COUNTER_STANCE_CARD` 均可用 `card`/`play`；标题依次为 `骑士的挑战`/`+`/`++` 等；基础描述不含强化预告，预览用原版克隆显示下一档并绿色高亮（不动如山 8→`[green]11[/green]`；架势 2→`[green]4[/green]`）；`++` 卡预览为 `preview=none`；无「强化（++）」字样、无重复关键字 | 通过 |
| N2 | `challenge_a.log` | 骑士的挑战（基础）：不同来源的反击集中到指定敌人 | 迎击后 `COUNTER_POWER:2{fullBlockBonus=2,self=True}`；打出挑战指定 `LEAF_SLIME_M`（33）→ `focus=LEAF_SLIME_M:33,focusStages=1,focusBonus=0`。`LEAF_SLIME_S` 攻 5（全格挡，block 6→1，hp 80）→ `LEAF_SLIME_M` 33→29（**4** = 2+2 完全格挡加成），攻击者 `LEAF_SLIME_S` 仍 14；`TWIG_SLIME_S` 攻 4（部分格挡，hp 80→77）→ 29→27（**2**），攻击者仍 7；`LEAF_SLIME_S` 再攻 2（hp 77→75）→ 27→25（**2**），攻击者仍 14；`used=LEAF_SLIME_S=2/TWIG_SLIME_S=1` | 通过 |
| N3 | `challenge_b.log` | 挑战 `+` 额外伤害；挑战 `++` 持续 2 个阶段、用尽后清除 | 挑战+ → `focusBonus=2, focusStages=1`；全格挡攻击 → `LEAF_SLIME_M` 33→27（**6** = 2+2+2）。改打挑战++ → `focusStages=2`；第一次 `endturn` 后 `focusStages=1`、目标仍在（敌方回合中两次反击各 4 = 2+2 集火加成 → 27→19）；新回合手动 `hit 5`（block 0、掉 5）→ 反击 **4**（19→15，仍在集火）；第二次 `endturn` 后 `focus=-, focusStages=0`；再 `hit 5` → 反击 **2** 打回攻击者 `LEAF_SLIME_S`（14→12） | 通过 |
| N4 | `challenge_c.log` | 集火目标在反击阶段前死亡：安全回退、不丢失、不报错 | 指定 `LEAF_SLIME_M`（33）→ `artoria kill 1` → 状态 `focus=LEAF_SLIME_M:0`（已死、敌人列表只剩两个）；`LEAF_SLIME_S` 攻 5（全格挡）→ 反击 **4** 回退到攻击者 `LEAF_SLIME_S`（14→10），同时 `focus=-, focusStages=0` 清空；再攻 2 → 反击 **2** 打 `LEAF_SLIME_S`（10→8）；0 ERROR/Exception | 通过 |
| N5 | `challenge_d.log` | 王之守护触发的反击受集火影响；与迎击共享上限 | 只打王之守护 → `KINGS_GUARD_POWER:10` + `COUNTER_POWER:2{fullBlockBonus=0,self=False}`；挑战指定 `TWIG_SLIME_M`（26）；`artoria ally` 加入教主（41/41）。`allyhit 20` → 教主 41→23、玩家 hp 80→78（转移 floor(20×10%)=2）、`TWIG_SLIME_M` 26→24（反击 **2** 打集火目标）、攻击者 `LEAF_SLIME_S` 仍 14、`used=LEAF_SLIME_S=1`；再次 `allyhit 20` → 教主 23→5、玩家 78→76、`TWIG_SLIME_M` 24→22。随后打迎击 → `COUNTER_POWER:4{fullBlockBonus=2,self=True}`（Amount 与迎击叠加）；`hit 5` 全格挡 → 反击 **6**（4+2）打 `TWIG_SLIME_M` 22→16、`used=LEAF_SLIME_S=3`；再 `hit 2`（破防）→ 上限已满，无反击、`TWIG_SLIME_M` 仍 16 | 通过 |
| N6 | `challenge_e.log` | 与风王结界兼容（格挡/敏捷/生成铁槌不受影响，集火照常） | 风王结界 → `block=6, DEXTERITY_POWER:1`；迎击 → `block=13`（6+敏捷 1 的 7）、`COUNTER_POWER:2{self=True}`；挑战指定 `TWIG_SLIME_M`（26）；`hit 8`（全格挡，block 13→5）→ 反击 **4** 打 `TWIG_SLIME_M` 26→22、攻击者 `LEAF_SLIME_S` 仍 14；`hit 6`（部分格挡，hp 80→79）→ 反击 **2** 打 `TWIG_SLIME_M` 22→20、攻击者 `TWIG_SLIME_S` 仍 7；`DEXTERITY_POWER:1` 保持 | 通过 |
| N7 | `unmoving_a.log` | 不动如山（基础）：只在完全格挡时触发一次、触发后移除 | 打出后 `block=8, UNMOVING_POWER:1{bonus=0}`，无 CounterPower；`artoria enemyattack 3 0 2`（真实 `AttackCommand`，3 伤 ×2 段，全格挡 block 8→2、hp 80）→ 只触发 **1 次** 额外反击：`COUNTER_POWER:2{fullBlockBonus=0,self=False}`、`LEAF_SLIME_S` 14→12（**-2**，两段全挡也只反击一次）、`UNMOVING_POWER` 移除；再 `enemyattack 3 0 1`（block 2→0、hp 80→79）→ 无反击、`LEAF_SLIME_S` 仍 12 | 通过 |
| N8 | `unmoving_b.log` | 不动如山 `+`：格挡 8→11，仅一格挡数值变化 | 升级一次后 `artoria desc` → 标题 `不动如山+`、`获得 11 点格挡`；打出 → `block=11, UNMOVING_POWER:1{bonus=0}`；`enemyattack 5 0 2`（5×2=10 ≤ 11，全格挡 block 11→1、hp 80）→ 一次额外反击 **2**（`TWIG_SLIME_S` 10→8，其 2 段只触发一次）、`UNMOVING_POWER` 移除 | 通过 |
| N9 | `unmoving_c.log` | 不动如山 `++`：额外反击伤害 +3 | 升两次后 `artoria desc` → `不动如山++`、`这次额外反击额外造成 3 点伤害。`；打出 → `block=11, UNMOVING_POWER:1{bonus=3}`；`enemyattack 5 0 2` 全格挡 → 额外反击 **5** = 2+3（`TWIG_SLIME_S` 10→5）、Power 移除、`COUNTER_POWER:2{self=False}` | 通过 |
| N10 | `unmoving_d.log` | 多段攻击只在「整次动作完全格挡」时触发；一段破防则保留效果、不逐段触发 | 不动如山（基础）→ `block=8, UNMOVING_POWER:1`；`enemyattack 6 0 2`：第一段 6 被完全格挡（block 8→2）、第二段 6 只挡 2 → hp 80→76（实际生命伤害 4）→ **不触发**（仍是 `UNMOVING_POWER:1`，无 CounterPower、敌人未掉血）；`block 20` 后 `enemyattack 3 0 2`（全格挡 block 20→14、hp 76）→ 触发一次额外反击 **2**（`TWIG_SLIME_S` 10→8）、Power 移除 | 通过 |
| N11 | `unmoving_e.log` | 不动如山与迎击同时存在：正常反击 + 额外反击各一次，走共享系统 | 迎击 + 不动如山 → `block=14`（6+8）、`COUNTER_POWER:2{fullBlockBonus=2,self=True}`、`UNMOVING_POWER:1{bonus=0}`；`enemyattack 5 0 1`（全格挡 block 14→9）→ 正常迎击反击 **4**（2+2）+ 不动如山额外反击 **2** = `TWIG_SLIME_S` 10→4（**-6**）；`used=TWIG_SLIME_S=2`（额外反击计入共享上限）、`UNMOVING_POWER` 移除 | 通过 |
| N12 | `unmoving_f.log` | 不动如山不改变每敌每回合 3 次上限；满上限时额外反击被拦截 | 迎击 + 不动如山，`block 34`；`enemyattack 2 1 3`（3 段 ×2 全格挡，block 34→28）→ 每段迎击反击 4（Amount 2+完全格挡 2），共 3 次 = **12**（`LEAF_SLIME_M` 33→21）、`used=LEAF_SLIME_M=3`；`UNMOVING_POWER` 已触发消耗，AfterAttack 的额外反击被上限拦截（没有额外掉血）；再 `enemyattack 2 1 1`（全格挡 block 28→26）→ 无反击、`LEAF_SLIME_M` 仍 21、used 仍 3 | 通过 |
| N13 | `unmoving_g.log` | 玩家自己的攻击（含多段）不触发不动如山；不动如山不会被反击自身再次触发 | 不动如山后 → `block=8, UNMOVING_POWER:1{bonus=0}`；用原版 `TWIN_STRIKE`（两段）攻击 `LEAF_SLIME_M` 33→23 后：`UNMOVING_POWER:1` 仍在、未消耗、`block=8`、无 `COUNTER_POWER`（玩家为攻击者不算「敌人攻击」） | 通过 |
| N14 | `stance_a.log` | 反击架势（基础）：每次反击额外 +2；敌方回合结束后清除 | 迎击 + 架势 → `COUNTER_STANCE_POWER:2{retaliates=0,finish=0}`；`hit 5 1 1` 全格挡 → 反击 **6** = 2+2 完全格挡+2 架势（`TWIG_SLIME_M` 26→20）、`retaliates=1`；`hit 2 2 1` 部分格挡 → 反击 **4** = 2+0+2（`TWIG_SLIME_S` 7→3）、`retaliates=2`；`endturn` 后新回合：`COUNTER_STANCE_POWER` 消失、`COUNTER_POWER:2` 仍在 | 通过 |
| N15 | `stance_b.log` | 反击架势 `+`：每次 +2→+4 | 升级后 `artoria desc` → `反击架势+`、`每次触发反击时，该次反击额外造成 4 点伤害`；打出 → `COUNTER_STANCE_POWER:4{retaliates=0,finish=0}`；全格挡 `hit 5 1 1` → 反击 **8** = 2+2+4（`LEAF_SLIME_M` 33→25）、`retaliates=1`；部分格挡 `hit 2 2 1` → 反击 **6** = 2+0+4（`TWIG_SLIME_S` 7→1）、`retaliates=2`；`endturn` 后架势清除 | 通过 |
| N16 | `stance_c.log` | 反击架势 `++`：按实际触发次数在阶段结束时对全体造成「次数 × 2」，只结算一次，然后清除 | 升级两次 → `反击架势++` 描述含「本回合每累计触发 1 次反击，造成 2 点伤害」；`artoria kill 0`/`kill 1` 后只剩 `LEAF_SLIME_M`（33，意图 StatusCard）；`block 30`（block 6→36）；`enemyattack 5 0 1` 全格挡（36→31）→ 反击 **8** = 2+2+4（33→25）、`COUNTER_STANCE_POWER:4{retaliates=1,finish=2}`；`endturn` 后新回合：`COUNTER_STANCE_POWER` 消失、`LEAF_SLIME_M` 25→**23**（终结 1×2=2，仅一次）；随后 `hit 5 0 1`（block 0、hp 80→75）→ 反击 **2**（23→21），已无架势加成 | 通过 |
| N17 | `stance_d.log` | 架势 `++` 但本回合没有触发反击：不产生终结伤害，仍清除架势 | 只打 `反击架势++`（无迎击/无 CounterPower）→ `COUNTER_STANCE_POWER:4{retaliates=0,finish=2}`；`endturn`（敌人攻击但无法触发反击）→ 新回合 `COUNTER_STANCE_POWER` 消失，三个敌人血量与回合前完全相同（14/26/7），玩家 hp 80→73（仅受到敌攻）；0 次触发 → 无额外伤害 | 通过 |
| N18 | `stance_e.log` | 架势 `++` 终结对**所有**存活敌人生效；计数含敌方回合中触发的反击 | `block 46`；`enemyattack 5 1 1`（全格挡）→ 反击 8（`LEAF_SLIME_M` 33→25）、`retaliates=1`；`endturn` 敌方回合中 `TWIG_SLIME_S`（10）与 `LEAF_SLIME_S`（11）各攻击一次 → 各触发一次反击 8（分别剩 2 / 3）、总计数 3；回合结束终结 **3×2=6** 对全体存活敌人：两个小史莱姆被击杀，`LEAF_SLIME_M` 25→**19**（再 -6，总计 -14）；新回合 `COUNTER_STANCE_POWER` 消失、`COUNTER_POWER:2` 仍在、0 ERROR | 通过 |
| N19 | `stance_f.log` | 反击架势与王之守护兼容：王之守护触发的反击同样吃架势加成 | 王之守护 + `反击架势++` → `KINGS_GUARD_POWER:10`、`COUNTER_POWER:2{self=False}`、`COUNTER_STANCE_POWER:4{retaliates=0,finish=2}`；加入教主（41/41）；`allyhit 20` → 教主 41→23、玩家 hp 80→78（转移 2）、攻击者 `TWIG_SLIME_S` 10→**4**（反击 2 + 架势 4 = **6**）、`retaliates=1`、`used=TWIG_SLIME_S=1` | 通过 |
| N20 | `combo_a.log` | 三张新牌叠加 + 与迎击/集火/架势/不动如山全链路 | 迎击（基础）+ `挑战++` 集火 `TWIG_SLIME_M`(26) + `架势++` + `不动如山++` → `block=37`（迎击 6 + 不动如山 11 + `block 20`）、`COUNTER_POWER:2{fullBlockBonus=2,self=True,focus=TWIG_SLIME_M:26,focusStages=2,focusBonus=2}`、`COUNTER_STANCE_POWER:4{retaliates=0,finish=2}`、`UNMOVING_POWER:1{bonus=3}`；`enemyattack 5 0 1`（`LEAF_SLIME_S` 14 攻击 5，全格挡 block 37→32）→ 正常迎击反击 = 2+2+2+4 = **10**，随后 AfterAttack 额外反击 = 2+0+2+4+3 = **11**，全部打集火目标 `TWIG_SLIME_M` 26→**5**（共 -21）；攻击者 `LEAF_SLIME_S` 仍 14、`retaliates=2`、`used=LEAF_SLIME_S=2`、`UNMOVING_POWER` 移除。`endturn` 后（敌方回合中目标 `TWIG_SLIME_M` 被反击击杀 → 集火安全清除）新回合：`UNMOVING_POWER`/`COUNTER_STANCE_POWER` 消失、`focus=-, focusStages=0`、仅 `COUNTER_POWER:2` 保留，0 ERROR | 通过 |
| N21 | `cleanup_a.log` | 战斗结束时的临时状态清理 | 迎击 + `挑战++` + `架势++` + `不动如山` 全开（`focus=LEAF_SLIME_M:33,focusStages=2,focusBonus=2`、`COUNTER_STANCE_POWER:4{retaliates=0,finish=2}`、`UNMOVING_POWER:1`）；依次 `artoria kill 0` 杀掉三个敌人 → `enemies=[]`（击杀瞬间战斗结算尚未推进，Power 仍在）；`endturn` 推动结算后再读状态：`powers=[] enemies=[] block=0` → `COUNTER_POWER`、`COUNTER_STANCE_POWER`、`UNMOVING_POWER` 全部清除；0 ERROR/Exception | 通过 |
| N22 | 回归：`counter_g.log` | 迎击（基础）原规则不变 | `hit 5` 全格挡 → `TWIG_SLIME_M` 26→22（4）；`hit 3` 部分格挡 → 22→20（2）；`hit 2` → 20→18（2）；第 4 次 `hit 2` → 18 **不变**（上限 3 次）；hp 80→78→76→74 | 通过 |
| N23 | 回归：`guard_a.log` | 王之守护：分担、经自身格挡、共享上限不变 | 迎击+王守护（`COUNTER_POWER:2{self=True}` + `KINGS_GUARD_POWER:10`）+ 教主 41/41；`allyhit 20` → block 6→4（转移 2 经自身格挡）、教主 41→23、敌 `TWIG_SLIME_S` 10→8（反击 2）；两次 `allyhit 6` → 教主 23→11、敌 8→4；第 4 次 `allyhit 6` → 教主 11→5、敌 4 不变（3 次用尽）；对己 `hit 5` → hp 80→79、敌 4 不变（共享上限） | 通过 |
| N24 | 回归：`wind_c.log` | 风王铁槌 `++` 不受影响 | `铁槌++` 100%×6 格挡 = 6（`LEAF_SLIME_M` 33→27）、energy 23 不变（0 费）、block 仍 6 | 通过 |
| N25 | 回归：`manaburst_a.log` | 魔力放出与反击联动不受影响 | 迎击后 hit 触发反击 → `STRENGTH_POWER:2`、`MANA_BURST_STRENGTH_POWER:2`、`LEAF_SLIME_S` 11→6；`endturn` 后光环/临时力量清除；与旧版一致 | 通过 |

### 6.4 需求测试清单对照（V0.1 原需求）

| 需求测试项 | 结论 |
|---|---|
| 单段攻击触发反击 | 通过（counter_g） |
| 多段攻击触发反击（逐段，受 3 次限制） | 通过（counter 系列、guard_a） |
| 同一敌人每回合最多 3 次 | 通过 |
| 多个敌人反击次数独立 | 通过 |
| 完全格挡 / 部分格挡反击伤害正确 | 通过（+2 额外，仅完全格挡） |
| 王之守护与迎击共享上限 | 通过（guard_a 第 4 次不触发） |
| 反击不会无限触发自身/其他反击 | 通过（反击 dealer 为自身，不满足敌人攻击条件） |
| 魔力放出：获得 1 能量 | 通过 |
| 魔力放出：主动攻击触发临时力量 | 通过 |
| 魔力放出：自动反击触发临时力量（并强化反击） | 通过 |
| 魔力放出：多段不重复触发 | 通过（TWIN_STRIKE 两段仅 +1） |
| 魔力放出：敌方回合结束后清除 | 通过 |
| 风王／铁槌：正确生成对应牌 | 通过 |
| 铁槌 75% / 90% 伤害 | 通过（4 / 5 点 @6 格挡） |
| 铁槌 ++ 100% 且 0 费 | 通过（wind_c：6 点、费用 23 不变） |
| 铁槌不消耗格挡 | 通过 |
| 卡牌循环不无限生成 | 通过（每张消耗，打一生成一） |
| Excalibur：正确累积辉光 | 通过（2/3/6/9 分层验证） |
| 辉光：多种奖励可叠加 | 通过（迎击、魔放各 +3） |
| 辉光：伤害与正面增益判断正确 | 通过（造成实际伤害仅 +1；给 Buff +1；格挡不计） |
| 辉光：不按攻击段数重复 | 通过（按 `AfterCardPlayed` 每牌一次；多段只一次） |
| 辉光不足不可用 | 通过（canplay=False） |
| 使用后消耗全部辉光 | 通过（GlowPower 消失） |
| 使用后立即生成新宝具卡 | 通过（手牌出现新 Excalibur） |
| 新宝具卡正常保留 | 通过（`kw={Retain,Exhaust}`，且手牌回合结束由原版 Retain 保留） |
| 所有角色卡可强化两次 | 通过（逐卡实测升级两次；见各卡场景与 guard_b/wind_c） |
| 一次与二次强化效果正确 | 通过（迎击、王守护、铁槌、结界、直感、魔放测试覆盖） |
| 强化信息正确显示 | 通过（`carddesc_a`：27 条描述覆盖三档文本与升级预览绿色差异；`+`/`++` 标题、lvl、cost、kw 亦正确；早期「未强化卡直接写强化效果」与重复「消耗」关键字已修正） |
| 篝火正常强化次数不受影响 | 逻辑上仅持有该遗物才替换 SMITH；无遗物时选项为原生（restsite_a）；**真实篝火 UI 的端到端点击未自动化** |
| 遥远的理想城 +1 次机会 | 选项替换已实测；选牌流程未自动化（人工验证） |
| 两次强化可同一张牌 | 原生升级流程 + 实测 `upgrade` 两次到 ++；真实篝火内两次选牌待人工确认 |
| 不超过两次上限 | 通过（`MaxUpgradeLevel=2`，已 ++ 牌不可再升） |
| 阿瓦隆：格挡跨回合保留 | 通过 |
| 死亡时触发复活 | 通过（hit 999 → 20/80） |
| 复活恢复生命并获得敏捷 | 通过（+20 = 25%×80，Dex+2） |
| 同场不能重复复活 | 代码路径（`_revivedThisCombat`）；**未在实机做第二次死亡触发** |
| 篝火恢复复活次数 | 通过（restsmith 钩子 → ready=True） |
| 敏捷不跨战斗 | 通过（第二场无 DEXTERITY） |

---

### 6.5 新增三张牌需求测试清单对照（2026-12-31 任务要求）

| 需求测试项 | 结论与证据 |
|---|---|
| 1. 骑士的挑战能否把不同来源的反击集中到指定敌人 | 通过：`challenge_a`（两名敌人 3 次攻击 → 全部打 `LEAF_SLIME_M`）、`challenge_d`（王之守护触发的反击也打集火目标）、`combo_a`（正常迎击反击 + 不动如山额外反击都打集火目标） |
| 2. 集火目标死亡后反击能否安全结束 | 通过：`challenge_c`（目标被击杀 → 下一次反击安全回退到攻击者 4 点、再下一次 2 点；集火清空；0 ERROR/Exception）；`combo_a`（敌方回合中目标被反击击杀 → 集火安全清除） |
| 3. 不动如山是否只在完全格挡时触发、且不会被多段攻击重复触发 | 通过：`unmoving_d`（两段中一段破防 → 不触发、Power 保留；补格挡后全格挡 → 触发 1 次）；`unmoving_a/b/c`（真实多段全格挡各只触发 1 次）；`unmoving_g`（玩家主动攻击/多段不触发）；`unmoving_f`（满 3 次上限时额外反击被拦截，Power 按触发即消耗移除） |
| 4. 反击架势是否统计实际反击触发次数而非攻击动画段数 | 通过：计数写在 `CounterPower.Retaliate` 每次实际完成一次反击之后（`NotifyRetaliate`），一次 `Retaliate` 调用只 +1；`stance_c` 1 次 → 终结 2 点；`stance_e` 3 次 → 终结 6 点（两个小史莱姆各被反击 1 次 + `LEAF_SLIME_M` 一次手动反击 = 3 次真实事件；攻击段数分别为 1/1/1 段）；伤害动画/伤害段数不参与计数；被上限拦截没有发生的反击不计数 |
| 5. 三张牌的 `+` 和 `++` 是否都能正常生效 | 通过：`new_desc_a`（三张牌 × 3 档描述 + 升级预览）；`challenge_b`（+ 额外 6 点、++ 两阶段）；`unmoving_b`（+ 格挡 11）、`unmoving_c`（++ 额外反击 5 = 2+3）；`stance_b`（+ 每次 8）、`stance_c`（++ 终结 2 = 1×2） |
| 6. 与迎击、王之守护、风王结界的反击机制是否兼容 | 通过：`combo_a`（基础迎击 + 三张新牌全开：正常 10 + 额外 11 全打集火目标）；`challenge_d`（王之守护与迎击共享 3 次上限不变、都受集火影响）；`stance_f`（王之守护触发的反击吃架势 +4）；`challenge_e`（风王结界的格挡/敏捷加成与铁槌生成不受影响；集火照常）；回归 `counter_g`、`guard_a`、`wind_c`、`manaburst_a` 与改前一致 |
| 7. 反击阶段的动画、伤害结算、死亡处理是否正常 | **部分通过**：伤害数值、死亡（反击击杀目标/敌人）、死亡后安全回退、0 ERROR/Exception 均已实测；动画表现（`Flash()` 与 `CreatureCmd.Damage` 的原有伤害表现）在 headless 下不可见——实现沿用了既有 `Retaliate` 的 Flash 与伤害动画链路、没有改动动画，但肉眼观感需人工进游戏确认一次 |
| 8. 战斗结束、回合结束、目标死亡等情况下临时状态是否正确清理 | 通过：`cleanup_a`（击杀三个敌人后用 `endturn` 推进结算 → `powers=[] enemies=[] block=0`，`COUNTER_POWER` / `COUNTER_STANCE_POWER` / `UNMOVING_POWER` 全部清除）；回合结束：`stance_a/b/c/d/e`、`challenge_b`、`combo_a` 中架势/集火阶段/不动如山按预期清除或延续；目标死亡：`challenge_c`、`combo_a` |
| 不擅自修改已完成卡牌的效果、数值、反击触发规则 | 通过：既有卡牌源码（`KnightsCounterCard`、`KingsGuardCard`、`InvisibleAirCard`、`StrikeAirCard`、`InstinctCard`、`ManaBurstCard` 等）未改；`CounterPower` 仅在原有 `Retaliate` 上加可选参数与统一加成/目标/计数，触发条件（敌人 powered 攻击、`SelfRetaliateEnabled`、王之守护 `AfterDamageGiven`）与上限（3 次/敌/回合）未改；回归场景结果与改前一致 |
| 尽可能复用现有反击系统、不重复实现反击逻辑、不重构反击系统 | 通过：三张新牌的全部反击效果都经由 `CounterPower.Retaliate` 一处结算（集火目标替换、集火额外伤害、架势额外伤害、不动如山的 `extraDamage` 都只是给同一次 `CreatureCmd.Damage` 加数/换目标）；新增的两个 Power 只负责触发条件（完全格挡哨兵）与加成/统计（架势光环与终结），没有第二套反击函数；没有重构原有结构 |

---

### 6.6 角色动画实测（2026-12-31 新增，最终构建 `B2D6DF4E…`）

> 动画是视觉表现，headless ScenarioRunner 无真实视口，因此本节用**窗口模式**（隔离测试实例 `run-artoria-scenario.ps1 -Name <场景> -Windowed`，800×450）跑场景，并在关键帧用原版控制台命令 `screenshot <label>` 截取视口（PNG 存 `ArtoriaTests\isolated\userdata\Roaming\SlayTheSpire2\screenshots\<时间>-<label>.png`，关键几张另复制到 `D:\AI\work\ArtoriaTests\anim_screenshots\`）。由于 ScenarioRunner 固定以铁甲战士角色开局，窗口场景先用测试专用 `artoria model` 把本地玩家角色模型换成 `ArtoriaCharacter`（输出 `ARTORIA_MODEL char=ARTORIA-ARTORIA_CHARACTER isArtoria=True`），才会走 `ArtoriaCharacter.GenerateAnimator` 的 Saber 挂载路径。所有窗口场景均 `Scenario completed successfully`、`ERROR/Exception lines: 0`。

| # | 场景/日志（截图 label） | 验证内容 | 实测关键观测 | 结论 |
|---|---|---|---|---|
| A1 | `anim_probe.log`（未调用 `artoria model`） | 只有 `ArtoriaCharacter` 才替换为 Saber；其他角色/铁甲战士不受影响 | 玩家仍是 Ironclad 角色 → 画面仍是原铁甲战士视觉（未挂 Saber、未隐藏原视觉）；0 ERROR | 通过（作用域正确） |
| A2 | `anim_probe2.log`（`a2_idle`、`a2_cast1`、`a2_cast2`、`a2_hit1`…`a2_hit5`） | Saber 待机、施放（骑士王的迎击=spell）、基础反击三连击、结束回待机 | `a2_idle`：阿尔托莉雅（蓝白裙甲持剑）站在原玩家位置，比例/位置正常，原铁甲战士视觉已隐藏；打出骑士王的迎击后 `a2_cast1` 为挥剑施放动作（spell）、`a2_cast2` 回到持剑待机；`artoria hit 5 0 1` 触发反伤后 `a2_hit1` 为前冲剑击（attack_b）、`a2_hit2` 举剑（spell02）、`a2_hit3` 斜斩（spell）、`a2_hit5`（约 +6.1s）已回到 stand（**无第四击**）；敌人血量/伤害不因动画改变 | 通过 |
| A3 | `anim_wind.log`（`w_guard`、`w_hit_1`…`w_hit_9`） | 风王结界 `++` 生效时反击动画追加第四击；与无强化对照 | 风王结界升两次到 `++` 并打出（`NotifyWindBlessing`）→ 打迎击 → `hit 5 0 1`；`w_hit_1`～`w_hit_4` 依次为 attack_b → spell02 → spell；`w_hit_6`（约 +7.8s）仍处于 `fsm_attack_ex` 的第四击动作且 `w_hit_8` 已回 stand；与 A2 无风王 `++` 时 +6.1s 已回 stand 对照成立；0 ERROR | 通过 |
| A4 | `anim_excalibur.log`（`e_before`、`e_np1`…`e_np5`） | （修复前旧版行为，历史记录；现版本完整 17.5s 见 6.10）Excalibur 宝具演出 NP_actor；伤害结算/生成新牌正常；约 2.4s 后回 stand | `e_np2`（约 +1.5s）Saber 举剑发光（NP_actor 开场姿态）；敌人按辉光伤害结算（两只小史莱姆被击杀、剩 2/26 的史莱姆）；手牌出现新的 Excalibur；`e_np4`（约 +3.7s）已回 stand；0 ERROR | 通过 |
| A5 | `anim_heavy.log`（`h_air1`…`h_air3`、`h_normal1`、`h_normal2`） | 风王铁槌改为有力感的终结剑击（fsm_attack_ex）；普通打击仍为 attack_b | `h_air2` 为大步前冲出剑（fsm_attack_ex）；敌人 26→22（floor(6×75%)=4，数值不变）；`h_normal2` 已回 stand；普通打击走默认 `Attack` → attack_b；0 ERROR | 通过 |
| A6 | `anim_death.log`（`d_before`、`d_1`…`d_3`） | 死亡表现（无 die 动画时的替代）：受伤定格 + 倾斜倒下 | `artoria hit 999 0 1` → hp 0/80、屏幕变暗；`d_1` 中 Saber 顺时针倒下（约 78°、略下移）并定格；0 ERROR/Exception；未改死亡判定（hp 0/80） | 通过 |
| A7 | headless 回归（最终构建）：`challenge_a.log`、`counter_g.log`、`guard_a.log`、`unmoving_e.log`、`stance_c.log`、`combo_a.log`、`wind_c.log` | 动画层**不改变**任何卡牌数值、反击规则、触发上限、结算/清理 | 全部 `Scenario completed successfully`、0 ERROR/Exception；last state 与改前逻辑一致：`counter_g` 第 4 次不触发、`used=LEAF_SLIME_M=3`、敌人 33→25；`guard_a` 教主 41→5、共享上限仍 3；`unmoving_e` `used=TWIG_SLIME_S=2`、敌人 10→4（正常 4 + 额外 2）；`stance_c` 终结与手动 2 点同前（33→…→21）；`combo_a` 集火/多牌叠加正常；`wind_c` 铁槌++ 26→20（6 点）、energy 23 不变 | 通过 |

### 6.7 选人界面与头像实测（2026-12-31 新增，最终构建 `6BF0BBDD…`）

> 方法：**正常启动**隔离测试实例（不设 `ARTORIA_TEST_SCENARIO`；DLL/assets 已同步），带测试截图环境变量 `ARTORIA_UI_AUTOSHOT=1` + `ARTORIA_UI_SHOTDIR=...`；用 CUA 的窗口级输入点击「单人模式」（相对坐标）并连按 8 次右方向键把选择移到阿尔托莉雅，再点击右下角「开始」。截图由测试钩子在游戏内以 `Viewport.GetTexture().GetImage().SavePng` 保存（CUA 的 `getScreenshot` 对该窗口一直报 `WINDOW_CHANGED`：窗口 2562×1400/DPI 200%，属工具限制；游戏正常启动日志 0 ERROR/Exception）。
>
> 构建说明：窗口截图取自 UI 功能构建（98,304 字节，SHA-256 前缀 `6542C33510694926`，与当前 DLL 只差 DebugOnly 的 `SpineAtlasProbe`/`uidump`/`spinetest` 测试探针）；最终构建（99,840 字节，`6BF0BBDD5BF08BA4`）已重跑 `uidump`（U1 行，0 ERROR、assets 自检全通过），未再重复窗口流程。

| # | 证据/产物 | 验证内容 | 实测观测 | 结论 |
|---|---|---|---|---|
| U1 | `uidump.log`、`ui_dump\ui_dump.txt`（headless） | UI 素材能否从模组目录加载；卡/Power/遗物占位资源是否存在 | `self: face=128x128 outline=128x128 portrait=512x724 selection=1936x1119`；`card:*=YY` ×12、`power:*=YY` ×8、`relic:*=YYY` ×3；`Scenario completed successfully`、0 ERROR/Exception | 通过 |
| U2 | `ui_shots\tick_*.png`（窗口启动） | 主菜单正常加载 | 中文主菜单正常显示（存档1、单人模式/多人模式/设置/模组配置/退出）；`Loaded Mods: 3`；0 ERROR（`Invalid Task ID` 为原版已知噪声） | 通过 |
| U3 | `ui_shots\select_artoria.png` → `ui_screenshots\01_select_artoria_saber.png`；日志 `ARTORIA_UI_APPLIED select_icon`、`ARTORIA_UI_APPLIED select_background` | 选中阿尔托莉雅后的选人界面 | 整屏背景 = Saber CG（`selection.png`）；底部一排角色按钮最右为 Saber 立绘（`portrait.png`，金框选中）；标题「阿尔托莉雅」、`75/75`、`99`、角色描述与 `Excalibur · 誓约胜利之剑` 遗物说明均为本模组文本；遗物图标为原版燃烧之血火焰（`burning_blood`，不再是缺图字样）；0 ERROR | 通过 |
| U4 | `ui_shots\tick_051s.png` → `ui_screenshots\02_map_top_bar_saber_avatar.png`；日志 `Embarking on a singleplayer ARTORIA-ARTORIA_CHARACTER run. Ascension: 0 Seed: CM1SBSF8M25H`、`ARTORIA_UI_APPLIED icon_scene` | 以阿尔托莉雅新开一局后的顶栏头像/头像轮廓/角色图标与起始状态 | 左上角顶栏头像为 Saber 圆角头像（`face.png` + `face_outline.png`）；HP `75/75`、金币 `99`；遗物栏为原版燃烧之血图标；地图界面正常（「密林」、阶段 1）；0 ERROR | 通过 |
| U5 | 修正前 `ui_shots_run1\select_artoria.png`（裁剪 `ui_shots_run1\_crop_relic.png`）对比 U3 | 占位键修复前后 | 修正前：选人界面遗物图标处显示红色缺图字样（NO…占位）；修正后：原版燃烧之血图标。资源自检从 5 张卡缺图 + 8 个 Power 全缺 + 遗物键无效 → 全部存在 | 修复并回归通过 |
| U6 | 对照：进入选人界面默认选中铁甲战士时的 `ui_shots_run1\tick_060s.png` | 补丁只影响阿尔托莉雅 | 默认选中的铁甲战士仍显示原版红色背景、铁甲战士立绘与「铁甲战士」文本（补丁未触发） | 通过（作用域正确） |

### 6.8 Atlas 新动作 → Spine 验证实测（2026-12-31 新增，未接入战斗）

> 完整来源/方法见 3.8。工具在 `D:\AI\work\research`（不属于模组交付）；运行时测试用 DebugOnly 命令 `artoria spinetest <atlas> <spine-json>`（headless ScenarioRunner），结果写 `ArtoriaTests\spinetest_result.txt`。

| # | 测试/证据 | 输入 | 实测输出 | 结论 |
|---|---|---|---|---|
| S1 | `battle_assets.py model-export` + `export_project(spine_version="4.2.40")` | `research\atlas_saber\100100.bundle`（Atlas JP，11,130,688 字节） | 两次导出均：bones 287、meshAttachments 1253、repeatUv 0、animations 29、textures 1、editableAnimationChannels 4326、lockedAnimationChannels 22023；输出 `spine_project`（4.3.23）与 `spine_project_42`（4.2.40） | 转换成功 |
| S2 | `spinetest_ref.log`（对照） | 参考模组 `saber.atlas` + `saber.spine-json`（Spine 4.2.40） | `atlasLoad=0 skeletonLoad=0 dataReady=True sprite=True get_skeleton=Object` | 通过（运行时与探针有效） |
| S3 | `spinetest.log`（负控） | Atlas→Spine 4.3.23，文件 `100100.json`（后缀不对） | `atlasLoad=0 skeletonLoad=30` | 失败（`.json` 被当作二进制 `.skel`；同时 4.3.23 版本兼容未单独归因） |
| S4 | `spinetest_42.log` 第一次（负控） | Atlas→Spine 4.2.40，文件仍叫 `100100.json` | `atlasLoad=0 skeletonLoad=30` | 失败：证明 `.spine-json`/`.spjson` 后缀是硬性要求 |
| S5 | `spinetest_42.log` 最终（`spinetest_42.txt`） | Atlas→Spine 4.2.40 + `100100.atlas` + `100100.png` + `100100.spine-json` | **`atlasLoad=0 skeletonLoad=0 dataReady=True sprite=True get_skeleton=Object`**；`Scenario completed successfully`、0 ERROR/Exception | **通过**：游戏内置 spine-godot 可加载并实例化 Atlas 转出的 Spine 工程 |

### 6.9 玩家可见文案精简实测（2026-12-31 深夜，最终构建 `39B52638…`）

> 隔离测试实例（AppID 480、私有 APPDATA、只启用 BaseLib / RitsuLib / Artoria），最终 DLL 101,888 字节 / SHA-256 前缀 `39B5263809BDA26A`。测试命令 `artoria desc <手牌索引>`（当前卡面 + 克隆升一档的升级预览）与新增 `artoria texts`（角色、3 件遗物、8 个 Power 的 canonical 文本与战斗内 `POWER_LIVE` 实例文本）。日志：`D:\AI\work\ArtoriaTests\texts_desc.log`（另 `counter_g.log`、`challenge_b.log`、`stance_c.log`、`guard_b.log`、`unmoving_c.log` 为最终构建回归重跑）。

| # | 场景/证据 | 验证内容 | 实测观测 | 结论 |
|---|---|---|---|---|
| T1 | `texts_desc.log`（`texts_desc.txt`，80s，`Scenario completed successfully`、0 ERROR/Exception） | 12 张卡 × 3 档文字 + 升级预览 | 共 36 条 `ARTORIA_DESC`：打击 6→9→12、防御 5→8→11、直感 6/1/1/1→9/2/2/2、王之守护分担 10%→15%→15%、风王结界 6→9→9 格挡与 1→1→2 敏捷、风王铁槌 75%→90%→100%、迎击格挡 6→9→12 与反击 2→3→3 及完全格挡额外 2→2→3、魔力放出能量 1→1→2 与临时力量 1→2→2、骑士的挑战、不动如山 8→11→11、反击架势 2→4→4、Excalibur 每点 2→3→3 与最低辉光 8→8→6。未强化卡只显示基础文本；数值差异在升级预览中为 `[green]`；机制句只出现在对应等级：直感 `++`「对所有敌人分别生效。」；风王结界 `++`「生成的「风王铁槌」获得一次强化。」；骑士的挑战 `+`「每次反击额外造成 2 点伤害。」、`++`「接下来两次反击阶段中……每次反击额外造成 2 点伤害。」；不动如山 `++`「这次额外反击造成的伤害提高 3 点。」；反击架势 `++`「反击阶段结束时，对所有敌人造成伤害，每次反击触发造成 2 点伤害。」。王之守护 `++` 的预览与卡面已无 `[gold]消耗[/gold]`、也不再出现「可重复打出…」句子。风王铁槌/风王结界/Excalibur 正文不再有「不消耗格挡」「消耗全部辉光」以外的手写关键字；满级卡 `preview=none` | 通过（12 张 × 3 档） |
| T2 | `texts_desc.log` 中 `ARTORIA_TEXTS`（战斗开始，未施加 Power） | 角色简介/特殊机制、3 件遗物、8 个 Power 的最终文本 | `CHARACTER[ARTORIA-ARTORIA_CHARACTER] desc=[来自不列颠的骑士王。以坚固的防御守护自身与盟友，并以反击击退敌人，最终解放誓约胜利之剑。] modTitle=[亚瑟王传奇] modDesc=[阿尔托莉雅的卡牌可以强化两次。]`；`RELIC[ARTORIA-EXCALIBUR_RELIC]`/`[ARTORIA-AVALON_RELIC]`/`[ARTORIA-FAR_AVALON_RELIC]` 的 title/desc 与 3.9 一致（`/` 为换行）；8 个 `POWER_CANON` 的标题/描述与 3.9 一致 | 通过 |
| T3 | `texts_desc.log` 中战斗内 `POWER_LIVE` | 实际施加后的 Power 悬浮说明（变量取当前值） | 打出王之守护 `++` 后：`KINGS_GUARD_POWER:15` →「盟友受到的攻击伤害降低 15%，被分担的伤害由你承担。盟友受到敌人攻击时，对攻击者触发一次反击。」；仅由王之守护建立的 `COUNTER_POWER:2` →「你的反击造成 2 点伤害。 / 每名敌人每回合最多触发 3 次。」（不显示「额外增加 0 点」）；直感 `++` 后 `INSIGHT_GUARD_POWER:1` →「阻止指定敌人本次行动添加的负面牌。」；打出迎击 `++` 后 `COUNTER_POWER:5{fullBlockBonus=3,self=True}` →「你的反击造成 5 点伤害。完全格挡时，反击伤害额外增加 3 点。 / 每名敌人每回合最多触发 3 次。」；`MANA_BURST_AURA_POWER:2` →「本回合中，每次攻击后获得 2 点临时力量，持续至敌方回合结束。」；`UNMOVING_POWER:1` →「本回合中，下一次完全格挡敌人攻击时，额外触发一次反击。」；`COUNTER_STANCE_POWER:4` →「本回合中，每次反击额外造成 4 点伤害。」。`MANA_BURST_STRENGTH_POWER` 的 canonical 文本「获得 1 点临时力量。敌方回合结束时失去。」与 3.9 一致（本场景里临时力量当回合已移除，未出现 live 实例） | 通过 |
| T4 | 回归（**最终构建**重跑）：`counter_g.log`（23s）、`challenge_b.log`（41s）、`stance_c.log`（35s）、`guard_b.log`（33s）、`unmoving_c.log`（23s） | 文案/说明注入改动不影响数值、强化、关键词与反击逻辑 | 全部 `Scenario completed successfully`、`ERROR/Exception lines: 0`；终态与此前记录一致：`counter_g` 迎击基础 2 点反击、完全格挡 +2、每敌每回合 3 次上限、第 4 次不触发；`challenge_b` 集火 +2、`++` 2 阶段后清除；`stance_c` 架势 `++` 终结 1×2=2、之后无架势加成；`guard_b` 王之守护 `++` 无 Exhaust、分担 15→…→40 封顶；`unmoving_c` 不动如山 `++` `bonus=3`、额外反击 5 = 2+3 | 通过 |

### 6.10 战斗动画修复实测（2026-12-31 深夜：攻击靠近 + Excalibur 完整演出，最终构建 `24390308…`）

> 隔离实例窗口模式（`-Windowed`；`artoria model` 把 ScenarioRunner 的 Ironclad 玩家替换为 `ArtoriaCharacter` 以走 Saber 视觉；正常启动、以阿尔托莉雅新档的完整流程见第八节）。所有场景 `Scenario completed successfully`、0 ERROR/Exception。最终构建 104,448 字节 / SHA-256 前缀 `2439030885C942C0`。截图归档 `D:\AI\work\ArtoriaTests\anim_fix_shots\`（原始在隔离实例 `userdata\Roaming\SlayTheSpire2\screenshots\`），日志同名 `.log`。

| # | 场景/证据 | 验证内容 | 实测关键观测 | 结论 |
|---|---|---|---|---|
| V1 | `anim_fix_attack.log`（初版，最早时序 1.45s） | 普通攻击/重击位移是否生效 | 打击后 Saber 从原位冲到所选中间史莱姆前（`fx_atk_01`/`fx_atk_02`）；但 `fx_atk_03` 在挥砍阶段已开始后撤（回位过早）→ 调整 `AttackLungeSpan` 1.45→2.00、`HeavyLungeSpan` 2.70→2.95；`fx_heavy_01..06` 在目标前做横斩/前伸突刺，`fx_heavy_07` 已回到原位附近 | 发现回位偏早并已修正 |
| V2 | `anim_fix_attack2.log`（最终构建复跑，33s） | 普通攻击「打击」：靠近 → 在敌人面前横斩/前倾 → 回位 | 截图 `fx2_02`/`fx2_03`：Saber 位于所选第 2 只史莱姆（中间）面前并完成横斩/前倾；`fx2_04` 已在回位途中；`fx2_05` 回到原位待机；造成的 6 点伤害仍落在所选目标（血量 26→20），不是最近的左侧第一只 | 通过 |
| V3 | `anim_fix_heavy_probe.log`（33s；临时位移调试日志，最终构建已移除） | 风王铁槌（重击 `fsm_attack_ex`）的目标与位移量 | 窗口日志：`LUNGE target=TWIG_SLIME_M dx=953.0 dist=788.0 localDelta=(788.0,0.0) span=2.95 meGlobal=(480.0,740.0) tgtGlobal=(1433.0,740.0)`；截图 `hp_01..04` 显示 Saber 在中间目标前完成横斩→前伸突刺（伤害 7 落在该目标），`hp_05` 已回原位待机 | 通过 |
| V4 | `anim_fix_counter.log`（40s） | 反击三连击是否靠近实际命中的敌人并回位 | 打迎击后 `artoria hit 5 1 1`（模拟中间史莱姆攻击，全格挡）→ 反击 4 点伤害落在 TWIG_SLIME_M（26→22）、`used=TWIG_SLIME_M=1`；`ct_01` Saber 已冲到该敌前开始第一击，`ct_03`/`ct_05` 在敌前施放 spell02/spell、`ct_07`/`ct_08` 仍在敌前收招，`ct_after` 已回到原位待机 | 通过 |
| V5 | `anim_fix_np.log`（54s，修复中间版） | Excalibur 完整播放（初版仅移除了 2.4s 截断） | `np_02`（约 +1s）举剑+红色大剑特效；`np_08`/`np_11`/`np_14`/`np_17`/`np_19`/`np_21` 显示后续动作至 +20s，但 `np_after`（+22s）仍停在斜举剑末姿 → 说明完整播完后需主动回 `Idle` | 发现收尾缺失并已修正 |
| V6 | `anim_fix_np2.log`（最终构建复跑，60s） | Excalibur 完整 17.5s NP_actor 演出与回 stand | 打出前 `GLOW=9`；`play` 后：`np2_01`（约 +0.5s）举剑发光/红剑特效 → `np2_02..04`（+2~6.5s）举剑 → `np2_05..08`（+9~16.5s）后倾斜举剑（解放姿势保持）→ `np2_09`（+18.9s）仍为演出姿势 → **`np2_10`（+21.4s）与 `np2_after`（+29s）已回到 stand 待机**；结算正常：两只小史莱姆被击杀/剩 `TWIG_SLIME_M:2/26`、手牌出现新 `ARTORIA-EXCALIBUR_CARD`（cost=2、Retain+Exhaust、canplay=False）、旧牌在 exhaust、energy 18、辉光 Power 清除 | 通过（完整演出+回待机） |
| V7 | 最终构建 headless 回归：`counter_g`（24s）、`challenge_b`（42s）、`stance_c`（35s）、`unmoving_c`（24s）、`texts_desc`（83s） | 动画修复不改数值/反击/文案 | 全部 `Scenario completed successfully`、`ERROR/Exception lines: 0`；`texts_desc` 描述文本与 6.9 一致；各卡数值表现同前 | 通过 |

> 关键截图：`anim_fix_shots\fx2_02.png`（靠近横斩）、`fx2_04.png`（回位中）、`np2_02.png`（宝具举剑）、`np2_08.png`（宝具后段）、`np2_10.png`（已回待机）、`ct_01.png`/`ct_05.png`（反击靠近/三连击）、`hp_01.png`/`hp_04.png`（重击靠近突刺）。`fx2_*` 与 `np2_*` 为最终构建复跑截图；`ct_*`/`hp_*` 为含临时调试日志的同一行为构建截图（行为一致，日志已从最终构建移除）。初版 `fx_atk_*`/`fx_heavy_*`/`np_*` 只作为问题发现与调参过程留档。

### 6.11 2027-01-01 战斗机制与动画同步重做实测（当前版本 `E437D79B…`，144,384 字节）

> 方法：隔离测试实例（`D:\AI\work\tools\run-artoria-scenario.ps1`）。**headless 场景**（`t2`–`t9`）用真实游戏引擎验证机制/数值/流程，无视觉节点时 `ArtoriaAnim` 立即命中（不等待动画）；**窗口场景**（`w0`–`w7`，`-Windowed` 800×450 小窗，游戏内截图实际 2419×1361）加 `artoria model` 把 Ironclad 玩家替换为 `ArtoriaCharacter` 以走 Saber 视觉，置 `ARTORIA_ANIM_TRACE=1` 把毫秒级 `[ArtoriaAnim][+ms=…]`/`[ArtoriaPhase][+ms=…]` 写入 `isolated\userdata\Roaming\SlayTheSpire2\logs\godot.log`，每次运行后另存为 `ArtoriaTests\<name>.godot.log`（因 godot.log 每次启动重写）。**全部 16 个场景均为 `Scenario completed successfully`、`ERROR/Exception lines: 0`**；以下 16 个场景均为当前最终构建重跑（DLL 144,384 / `E437D79B…`）。截图归档 `D:\AI\work\ArtoriaTests\mechanics_sync_shots\`（文件名为原始时间戳名）。

| # | 场景（时长） | 验证内容 | 实测关键观测 | 结论 |
|---|---|---|---|---|
| M1 | `t2_phase_basic`（32s，headless） | 单段/五段多段/多敌/每敌 3 组上限 | 迎击 6 格挡吃 5 伤害（`block 6→1`）→ 完全格挡请求 `perHitBase=4`（2+完全格挡 2）DAMP 51→47；无格挡的 5 伤害（block 1→0，掉 4 HP）→ 请求 2 伤害 47→45；`enemyattack 1 1 5`（1 伤害×5 段）→ 玩家 76→71，`collected 2→3` 只 1 组、只 2 伤害 45→43；同敌第 4 次攻击：`used=DAMP_CULTIST=3`、collected 不增、无伤害（43 不变）；另一敌 CALCIFIED 攻击 → `used=...=1`、collected 4、40→38 | 通过 |
| M2 | `t3_guard_unmoving`（45s，headless） | 王之守护分担仍进行；盟友受击与迎击/王之守护合并；不动如山额外组 | 仅打盟友 10（分担 1）：盟友 41→32、阿尔托莉雅 `block 6→5`（承担 1）、1 组请求 → CALCIFIED 40→38；同一 `AttackCommand` 同时打中玩家与盟友（10×2）：`used CALCIFIED 1→2`、collected 只 +1，玩家 `block 35→13`、盟友 32→14、请求 `fullyBlocked=True` → 4 伤害 38→34（未重复记两组）；不动如山+全格挡 5×2：`collected +2`、`used=2`、Unmoving 先移除、`fullyBlocked` 组 4 + 不动如山组 2 → 34→28；不动如山+未全格挡 60（玩家 80→39，仅掉血不 0 伤）：只 1 组、Unmoving 未触发并在阶段末清除、反击 2 → 28→26 | 通过 |
| M3 | `t4_focus`（38s，headless） | 集火阶段扣减时机、多请求同享集火、目标死亡回退 | 挑战++（`focusStages=2,focusBonus=2`）打 #0：请求伤害 4 全部落 #0（40→34），阶段结束 `stages 2→1`；同阶段两请求（DAMP、CALCIFIED 各攻击一次）：`GROUP-START` 两次都 `focusBonus=2`、都打集火目标（34→26），`PHASE-END` 后 `stages 1→0` 才清除；第二张挑战（基础，`stages=1`）指定 DAMP → `kill` DAMP → CALCIFIED 攻击：trace `FOCUS-INVALID target=DAMP_CULTIST → clear & fallback attacker=CALCIFIED_CULTIST`，反击 2 伤害 26→24、`focus=-` | 通过 |
| M4 | `t5_wind`（66s，headless） | 风王结界 1/3/4 击、上限、力量/易伤、死亡停击、++ 移除消耗 | desc：基础 `每组反击造成 1 次`、`+` 3 次、`++` 4 次且预览文本无 `[gold]消耗[/gold]`；手牌 `风王结界++|lvl=2|cost=1|kw={}`；伤害：基础 40→38（−2，hits 1）；`+` 38→32（−6=3×2，hits 1→4）；`++` 32→24（−8=4×2，hits 4→8）；同阶段两敌各攻击 → DAMP 51→43、CALCIFIED 24→16（各 −8，hits 8→16，两组依次）；DAMP 第 2、3 组：43→35→27（hits 20→24），第 4 组被拒（`collected=7` 不变、27 不变、hits 24）；INFLAME（`STRENGTH_POWER:2`）+ BASH 给 DAMP `VULNERABLE_POWER:2`（27→17）→ DAMP 攻击 → 四击每击 6：17→11→5→0（第 3 击击杀，第 4 击因目标死亡停止，`stoppedEarly=1`、hits 24→27） | 通过 |
| M5 | `t6_mana`（38s，headless） | 魔力放出 0 费/无能量收益、主动与反击触发、阶段末清除 | desc 无能量句；`artoria canplay 5` 为 True；打出前后能量 53→53（0 费、无 GainEnergy）；主动 STRIKE → `STRENGTH_POWER:1`、`MANA_BURST_STRENGTH_POWER:1`；TWIN_STRIKE（2 段一个 AttackCommand）→ 只再 +1（力量 2、TEMP 2）；敌方攻击后、阶段前 Aura/TEMP/Strength 仍在；风王结界+ 三击在已有力量 2 时实际 −4/−5/−6（22→7，即每击命中后获得 +1 临时力量并立即用于下一击）；阶段后 Aura、MANA_BURST_STRENGTH、STRENGTH 全部消失，只剩 InvisibleAir+（hits=3）/Dexterity 1/Counter | 通过 |
| M6 | `t7_stance`（29s，headless） | 架势++ 在全部请求后才结算并清除；追加伤害与重击命中同步 | 打出后 `ARTORIA-COUNTER_STANCE_POWER:4{retaliates=0,finish=2}`；两请求入队时架势仍在（queue=2）；每组 `perHitBase=6`（2+4）：CALCIFIED 40→34、DAMP 51→45，`retaliates=2`；随后 trace 顺序 `FINISH-START count=2 perTrigger=2 damage=4 targets=2` → `FINISH-HIT CALCIFIED 34→30`、`FINISH-HIT DAMP 45→41` → `FINISH-END` → `PHASE-END`（powers 已无 Stance）；追加伤害走 `PerformAttackAsync(heavy:true)` 的 `ATTACK_HIT` 命中回调 | 通过 |
| M7 | `t8_real_turn`（32s，headless） | 真实 `endturn`：敌方行动→阶段→正常玩家回合；不额外抽牌/回能；临时力量/光环生命周期 | 真实 `endturn`，敌人真实意图攻击：`ENEMY-TURN-START serial=1`；TWIG_SLIME_S 攻击 `COLLECT-BASE fullyBlocked=True`；LEAF_SLIME_S 攻击 `fullyBlocked=False ownerUnblocked=1`；`PHASE-START turn=1 energy=51 hand=0`（Aura:1、STRENGTH:1、TEMP:1 仍在）→ seq1：`perHitBase=4`（2+2 全格挡）+力量 1 → TWIG_SLIME_S 4→0（击杀）；能力触发后力量 2 → seq2：`perHitBase=2`+力量 2 → LEAF 11→7；`PHASE-END turn=1 energy=51 hand=0 collected=2 resolved=2 hits=2`，powers 仅剩 Counter；随后正常玩家回合：`energy=3`、正常抽 5 张、TWIG_SLIME_S 已移除、LEAF 7/11、Aura/TEMP/STRENGTH 均无（阶段内未抽牌/回能/触发玩家回合开始） | 通过 |
| M8 | `t9_noble_mech`（44s，headless） | Excalibur 强化表、辉光消耗、伤害、新牌、关键词 | 三张技能/能力牌各 +3 辉光 → `ARTORIA-GLOW_POWER:9`；基础宝具：energy 101→99（2 费）、CALCIFIED 40→22、DAMP 51→33（各 18=9×2）、辉光 Power 消失、手牌顶部出现新 `Excalibur · 誓约胜利之剑 lvl=0 cost=2 kw={Exhaust,Retain}`、旧牌在 `EXHAUST`；新牌 `desc`：基础（每点 2、最低 8、保留+消耗）→ `upgrade` 后 `lvl=1`（每点 2、最低 8）→ `upgrade` 后 `lvl=2`（每点 3、最低 8；`cost=1、kw={Exhaust,Retain}`）；再攒 9 辉光打 `++`：energy 146→145（1 费）、27+力量 1=28 → CALCIFIED 22 死、DAMP 33→5、再次生成 lvl0 Excalibur | 通过 |
| W1 | `w0_counter1`（32s，窗口） | 未强化反击单剑：靠近→命中→回位 | `COUNTER-START hits=1 duration=1.733`；`SPINE-EVENT ATTACK_HIT` → `COUNTER-HIT hit=1 clip=attack_b reached=True runLive=True` → `hpBefore=40 hpAfter=38` → `ATTACK_END` → `COUNTER-END ended=True interrupted=False stalled=False`；截图 `w0_01` 原位、`w0_02`（10.348）已冲到敌人面前举剑、敌仍 40/40、`w0_03`（11.062）命中数字 2 与 38/40、`w0_05`（12.539）已回左侧原位站立 | 通过 |
| W2 | `w1_counter4`（44s，窗口） | 风王结界++ 四连击：逐击命中结算、串行、不重叠 | 一组 `hits=4 duration=8.033`：`COUNTER-HIT hit=1 clip=attack_b`→`COUNTER-END ended=True`→`hit=2 clip=spell02`→`END`→`hit=3 clip=spell`→`END`→`hit=4 clip=fsm_attack_ex`→`END`；四击 hp 40→38（+30782ms）→36（+33506ms）→34（+35635ms）→32（+39668ms），`GROUP-DONE delivered=4/4`、`PHASE-END hits=4`；截图 `c4_02`（第一击命中 2/38）、`c4_06`（举剑前指、36/40）、`c4_08`（数字 2、34/40）、`c4_10`（末段挥剑、34/40） | 通过 |
| W3 | `w6_counter3`（39s，窗口） | 风王结界+ 三连击：只有 3 段/3 次伤害 | `COUNTER-START hits=3 duration=5.833`；`hit=1 clip=attack_b`（hp 40→38，+29732ms）→`END ended=True`→`hit=2 clip=spell02`（38→36，+32533ms）→`END`→`hit=3 clip=spell`（36→34，+34705ms）→`END`；之后无 `fsm_attack_ex`（无第四击）；截图 `c3_02`（38/40、数字 2）、`c3_05`（36/40、数字 2） | 通过 |
| W4 | `w3_attack`（39s，窗口） | 普通攻击与风王铁槌在命中帧结算、靠近与回位 | 普通打击（`ARTORIA-STRIKE_ARTORIA`）：`ATTACK-START clip=attack_b +21538` → `SPINE-EVENT ATTACK_HIT +23128` → `ATTACK-HIT reached=True +23131`（事件后 3ms）→ `ATTACK-END ended=True +24100`；敌人 40→34（6）。截图 `atk_02`（已到敌前挥剑、敌仍 40/40、无伤害数字）→ `atk_03`（挥击命中数字 6、34/40）。风王铁槌（block 30 → floor(22.5)=22）：`ATTACK-START clip=fsm_attack_ex +30707` → `ATTACK-HIT reached=True +32737`（`SPINE-EVENT ATTACK_HIT +32740`，轨道阈值与事件同帧）→ `ATTACK-END ended=True +33707`；敌人 34→12；`hv_02`（敌前前倾举剑、仍 34/40）→ `hv_03`（命中数字 22、12/40） | 通过 |
| W5 | `w4_interrupt`（29s，窗口） | 动画被中断不挂起、伤害不丢不重、PlayPhase 可继续 | 第 1 次 `ATTACK-START +20565` → 0.4s 后 `artoria trigger Hit` → `ATTACK-HIT reached=False runLive=False +21457`（提前结算）→ 敌人 40→34（只 6 点一次）；状态行显示可继续出牌；第 2 次 `ATTACK-START +24767 → ATTACK-HIT reached=True +25704 → ATTACK-END ended=True +26504`，敌人 34→28 | 通过 |
| W6 | `w5_instant`（21s，窗口，`-FastMode Instant`） | 跳过动画（游戏“瞬间”模式）不卡结算 | 日志 `FastMode=Instant`；无任何 `ATTACK-START/ATTACK-HIT` trace（`IsInstant()` 直接走 onHit）；敌人 40→34 立即结算；场景成功、0 ERROR | 通过 |
| W7 | `w2_noble`（68s，窗口） | Excalibur 完整演出、命中节点结算、全灭不截断、受击/技能触发被吞、辉光/新牌 | Glow 15；`play EXCALIBUR` 后：`NOBLE-START visual=True +38210ms`；开演后 2.2s 真实 `artoria hit 1`（先 `clearblock`，玩家 80→79）与 `trigger ArtoriaSpell/Cast/Attack/ArtoriaSpell02/Idle` 全部被吞：`SWALLOW-TRIGGER` 依次记录 `Hit`（+40427ms）、`ArtoriaSpell`（+40868ms）、`Cast`（+41103ms）、`Attack`（+41335ms）、`ArtoriaSpell02`（+41568ms）、`Idle`（+41802ms）；随后 `NOBLE-HITPOINT reached=True live=True +52102ms`、`NOBLE-DAMAGE-NODE onHit`；命中后 state（+13.9s）：`enemies=[]`、手牌顶部新 Excalibur（lvl0/cost2/Retain+Exhaust）、`GLOW_POWER` 消失、`anim={noble=True,clip=NP_actor,nobleActive=1}`、`energy 97`（15×2=30 每敌，三只全灭）；`NOBLE-COMPLETE reachedEnd=True interrupted=False stalled=False +58253ms`、`NOBLE-END completed=True`；`np_08`/`np_09`（+17.7/+19.3s）仍是战斗场景收招，`np_10`（+20.8s）已是“搜刮！”奖励界面；晚些 state `noble=False,clip=-,nobleActive=0` | 通过 |
| W8 | `w7_noble_survive`（57s，窗口） | 宝具未击杀全部敌人：完整播放后回 stand 待机、战斗继续 | Glow 9 → 每敌 18：CALCIFIED 40→22、DAMP 51→33（均存活）；`NOBLE-START +31123` → `NOBLE-HITPOINT reached=True +44998`（差 13875ms，对应动画 12.2s；受 NHitStop 影响墙钟略长）→ `NOBLE-COMPLETE reachedEnd=True +51192`（差 6194ms；START→COMPLETE 墙钟 20069ms）→ `NOBLE-END completed=True`；结束 state：`noble=False,clip=-,nobleActive=0,tokens={n:2,c:1,s:0}`，两敌仍存活、伤害已结算；`ns_after` 截图：Saber 回到左侧原位站立（stand）、新 Excalibur 在手牌、22/40 与 33/51 | 通过 |

> 说明与边界：① 本任务的动画同步结论以**窗口模式真实引擎**的 trace（Spine `animation_event`/`track_time` → 伤害回调的毫秒时间戳）与游戏内截图为准；headless 只用于机制/数值/流程回归（无视觉节点时立即结算）。② 窗口场景通过 `artoria model` 替换模型（未重新走「以阿尔托莉雅新档进战斗」的完整 UI 流程）；`artoria hit`/`trigger`/`phaserunbg`/`enemyattack*` 等 DebugOnly 命令用于构造可复现状态，正常游玩不触发。③ 风王结界 `++` 的四连击、`+` 的三连击、普通攻击、风王铁槌、宝具均有 trace + 截图；反击架势++ 终结的「fsm_attack_ex 命中时结算」在 headless `t7` 的数字/顺序已验证，其动画与 `w3` 重击共用同一 `PerformAttackAsync(heavy:true)` 原语（未单独截逐帧图）。④ 未做人工：角色真正死亡时宝具中断的窗口录像、SceneTree 暂停/恢复的实时录屏、真实多人联机。相关设计兜底见 3.10.4/3.10.5 与第七节 42–50。⑤ 16 个场景日志：`ArtoriaTests\t2_phase_basic`…`t9_noble_mech`、`w0_counter1`…`w7_noble_survive` 的 `.log` 与 `.godot.log`（最终构建）；截图归档 `ArtoriaTests\mechanics_sync_shots\`，原始在隔离实例 `userdata\Roaming\SlayTheSpire2\screenshots\`。⑥ 关键截图：`…-atk_02.png`/`…-atk_03.png`（普通攻击命中前/命中 6）、`…-hv_02.png`/`…-hv_03.png`（风王铁槌命中前/命中 22）、`…-w0_02.png`/`…-w0_03.png`/`…-w0_05.png`（反击单剑靠近/命中 2/回位）、`…-c3_02.png`/`…-c3_05.png`（三连击）、`…-c4_02.png`/`…-c4_08.png`（四连击）、`…-np_01.png`/`…-np_06.png`/`…-np_08.png`/`…-np_10.png`（全灭宝具：举剑/演出中/收招仍在战斗场景/奖励界面）、`…-ns_06.png`/`…-ns_after.png`（未全灭宝具：命中前/回待机）。

---

## 七、尚未解决的问题与已知限制

1. **角色选择 UI 与新档完整流程未实机验证**：模型注册已验证，但游戏自带 ScenarioRunner 固定以铁甲战士开局，所有战斗测试都是在该角色上通过加卡/加遗物完成的。以阿尔托莉雅创建新存档、起始牌组/起始遗物/角色立绘/能量图标/卡池奖励出现的真实流程需要人工进游戏确认。
2. **美术与音效为占位**：角色模型复用铁甲战士素材；卡图/遗物图标/Power 图标为原版相近资源（如 `flamebarrier`、`barricade`、`inflame`、`shrugitoff`、`bodyslam`、`rage`、`impervious`、`anchor`、`runicpyramid`、`burningblood` 等）；没有独立 pck、立绘、卡面、特效、语音与英文文案。
3. **「盟友」在单机中通常不存在**：王之守护的伤害分担与盟友反击只有在与阿尔托莉雅同侧的其他友方生物存在时生效（正常单机无队友、本模组不添加召唤物，因此实际大多只在多人联机或其它模组提供友方生物时体现）。已通过测试命令把原版教主加入玩家侧验证了本地结算，但未测试真实多人联机的网络同步与队友 AI 行为；也没有原版自带可用的单机盟友来源可供进一步验证。
4. **阻止负面牌的实现方式**：`InsightGuardPower` 在 `AfterCardGeneratedForCombat` 中立即将符合条件的新生成状态/诅咒牌移出战斗（并扣次数），不是拦截 `CardPileCmd` 的添加动作本身。实际结果是该牌不留在手牌/牌堆、不影响已有负面牌；但极端情况下可能出现「生成瞬间」的表现或其它模组在该钩子上的顺序差异。仅覆盖「敌人意图添加的负面牌」，其它来源产生的牌不阻止。
5. **直感部分分支未逐一实机验证**：已实测 Attack（格挡）、StatusCard（阻止）以及两个 Buff 意图敌人的 `++` 全体结算；`Defend → 临时力量`、`Debuff/DebuffStrong/CardDebuff → 神器` 分支未单独在实机运行（与已验证分支共用同一套意图判断与应用逻辑）。`+` 数值提升（格挡 9、临时力量 2、神器 2、阻止 2 张）未单独实机验证，属实现逻辑明确但缺日志证据。
6. **排斥其他意图类型**：直感对未列出的意图（如 未知/特殊 意图）不触发任何效果，符合「不应错误触发其他效果」；若游戏后续版本新增意图枚举，需要补充映射。
7. **Excalibur 宝具的两次强化未实机测试**：宝具仅在战斗内生成（Token），正常游玩不会进入牌组被篝火升级；为满足「特殊生成卡也要支持两次强化」，其 `+`（每辉光 3 伤害）与 `++`（最低辉光 6）分支已实现。已实测两次强化的特殊生成牌是风王铁槌（由风王结界生成、可在战斗内通过测试命令升级）。真正通过正常游戏给宝具升级的路径不存在（设计如此）。
8. **读档持久化未做「存档→退出→读档」实测**：两次强化依赖原版 `CurrentUpgradeLevel` 序列化；阿瓦隆冷却依赖 `SavedSpireField`。代码按原生序列化机制实现，但未在真实存档文件上做读档回归。
9. **同场第二次死亡 / 冷却中死亡**：`ShouldDie` 在「本场已复活」或「冷却中」时返回 true 允许正常死亡，逻辑明确但实机只验证了第一次复活成功与冷却状态查询，未再让角色二次死亡。
10. **篝火双锻造的真实 UI 操作未自动化**：`FarAvalonSmithOption.OnSelect` 的两次 `CardSelectCmd.FromDeckForUpgrade` 涉及原生选牌面板的点击/确认，ScenarioRunner 无法自动化 UI；已验证选项替换、原生升级调用（`CardCmd.Upgrade` 通过测试命令的 `upgrade` 与 `Hook.AfterRestSiteSmith` 模拟）、以及两次升级到 ++ 的流程逻辑。真实篝火界面里连续选两张/同一张牌需人工确认。
11. **反击/伤害转移与新种类敌人攻击的兼容**：只对 `dealer.IsMonster` 且 `props.IsPoweredAttack()` 的敌人攻击触发；来自非敌人来源、非攻击型伤害（如某些自伤或纯效果伤害）不触发，符合需求「受到敌人的攻击」。未对所有 boss 特殊攻击逐一回归。
12. **数值/描述文本为中文自写**：卡牌描述由模组 `Localization` 提供中文文案；卡面只显示当前等级已生效的数值与机制（`LevelNote`），不再写强化预告；升级预览由原版克隆升级机制显示下一档文本与绿色差异。不同游戏版本的原版钩子签名若变化需要重新编译适配。
13. **其它模组共存**：测试时其它模组（含随机符文等遗物）会改变伤害数值，因此测试在仅 BaseLib+Artoria 下完成；与全部已安装模组同时启用时的兼容性未做完整回归（正常游玩时测试补丁不生效，`test_scenario.flag` 不存在）。
14. **三张新牌的「本回合」口径**：反击与完全格挡只会在敌方回合发生，因此「本回合中」统一按「打出后持续到下一个敌方回合结束（下一个玩家回合开始前清除）」实现，沿用魔力放出临时力量的既有口径；`CounterStancePower.AfterSideTurnEnd(side == Enemy)` 与 `UnmovingPower.AfterSideTurnEnd(side == Enemy)` 负责清除。如果玩家在己方回合内就结束战斗或战斗结束，则随战斗内 Power 由引擎统一清除（`cleanup_a` 实测）。
15. **「反击阶段」的定义**：当前游戏没有一个现成的「反击阶段」对象，本实现把一个敌方回合视为一个反击阶段：基础/`+` 的集火覆盖下一个敌方回合，`++` 覆盖当前 + 下一次（2 个敌方回合），每个敌方回合结束时消耗 1 个阶段。「本次/下一次」按这个定义实现；若希望「同一回合内多个阶段」或「连续多回合不消耗」之类的新语义，需要另行确认。同回合重复打出挑战会覆盖目标/阶段（取最新一张）。
16. **集火目标的「无法被攻击」**：当前版本 `Creature` 没有通用的「不可选中/不可被攻击」标志，`IsValidFocusTarget` 按「存活 + 在同一个战斗的敌方列表 + 未被移出战斗」判定。集火目标死亡或被移出战斗（`kill` / 被反击击杀）时实测安全回退到原本的触发者并清空集火，不报错、不丢失这次反击。若其它模组/后续版本增加禁止选中状态，需要在该方法补充判断。
17. **反击架势的计数细节**：一次 `CounterPower.Retaliate` 成功结算 = 1 次触发；现有反击伤害是单次 `CreatureCmd.Damage`（无多段动画），所以「一次反击」天然计 1；被每敌每回合 3 次上限拦截、或在 `amount <= 0` 时直接返回的尝试不计数。被反击击杀的目标在死亡后不会再被计入后续反击。终结伤害 = `RetaliateCount × FinishPerTrigger`（`++` 时 `FinishPerTrigger=2`），在敌方回合结束钩子中只遍历一次 `combatState.Enemies.Where(IsAlive)`，所以只结算一次且对每个当时存活的敌人各一次。
18. **不动如山的「完全格挡」判定**：以整次 `AttackCommand` 的 `command.Results` 中 `Receiver == 阿尔托莉雅` 的各段 `UnblockedDamage`（实际未格挡的生命伤害）之和为 0 为准（至少有一段命中阿尔托莉雅）。与需求「没有造成任何实际生命伤害」一致；不直接用 `WasFullyBlocked`，因为「0 伤害且无格挡」时 `WasFullyBlocked` 为 false 但也没有实际生命伤害，而「有格挡但被 Intangible 之类削成 0」等边缘情况应以实际掉血为准。若伤害被其它效果重定向到宠物/召唤物（`Receiver` 不是阿尔托莉雅本人），不视为她完全格挡。
19. **不动如山与迎击同时触发时的次数**：同一次完全格挡的敌人攻击会先由 `AfterDamageReceived` 中的迎击触发一次正常反击（含完全格挡加成），再在整次攻击结束的 `AfterAttack` 里由不动如山触发一次额外反击；两次都计入共享的每敌每回合 3 次上限（`unmoving_e` 实测 `used=2`）。当该敌人本回合已经用满 3 次时，额外反击会被上限拦截（`unmoving_f` 实测：3 段全格挡的 3 次正常反击后，不动如山的额外反击没有发生，Power 仍按「触发即消耗」移除）。这是有意的「不改变反击触发次数上限」行为；如未来希望额外反击绕过上限，需要产品另行确认。
20. **新伤害的修正与来源**：集火额外伤害、架势每次加成、不动如山 `extraDamage` 都并入同一次 `CreatureCmd.Damage(..., ValueProp.Move, Owner, null, null)`，因此与反击一样吃力量/易伤等常规攻击修正；架势 `++` 的终结伤害用同样的 `CreatureCmd.Damage(..., ValueProp.Move, Owner, null, null)` 对每个存活敌人各一次。所有新伤害都无 `CardSource`/`CardPlay`（不算打出牌、不触发辉光或「打出牌」类效果），也不产生 `AttackCommand`（不会再次进入不动如山的 `AfterAttack`）。
21. **多次打出的叠加规则（需求未明确，按既有 Power 惯例）**：反击架势多次打出时 `Amount` 叠层（每次分别贡献 +2/+4，`FinishPerTrigger` 取最大）；不动如山多次打出时 `Amount` 叠层（每层触发一次额外反击，`BonusDamage` 取最大）；骑士的挑战再次打出时覆盖集火目标与阶段（不叠加阶段数）。
22. **新牌的美术占位**：骑士的挑战 / 不动如山 / 反击架势的卡图分别复用原版 `taunt` / `unmovable` / `outrage`，Power 图标复用 `thornspower` / `vigorpower`；没有独立 pck、立绘、音效或英文文案，且原版 `Unmovable` 与本模组「不动如山」可能中文译名重合但 ID 不同（`ARTORIA-UNMOVING_CARD` vs 原版 `UNMOVABLE`）。
23. **既有卡牌升级与人工验证的边界不变**：两次强化仍依赖原版 `CurrentUpgradeLevel` 的序列化与升级重放；三张新牌的 `+`/`++` 在 ScenarioRunner 中通过 `card` + `upgrade` 两次验证，但未做真实篝火（双锻造选项）里选这三张新牌升两次的人工 UI 测试；`ScenarioRunner` 固定以铁甲战士开局、通过加卡验证，未用阿尔托莉雅真实新档验证新牌进入奖励/商店的流程。

24. **动画资源只有 7 个 FGO 动作**：Saber Spine 只有 stand/hurt/attack_b/spell/spell02/fsm_attack_ex/NP_actor。没有独立的「行走」「防御/格挡」「死亡」「胜利/结束」动作：待机与地图移动沿用 stand；防御类（迎击/王之守护/不动如山/防御牌/风王结界）用 spell/spell02 的举剑/施法姿态代替；死亡用 hurt 定格 + `ArtoriaDeathPatch` 的 0.5s 倾斜倒下补间；胜利/结束无专属动作（Relaxed 回 stand）。**攻击靠近敌人/回位不是动画自带**（解析 `saber.spine-json` 确认旧 7 个动作的 root 骨骼没有位移）：2026-12-31 深夜改由本模组表现层对 `ArtoriaSaberSpine` 节点的 `position` 做 Tween（靠近 0.22s → 停留 → 回位 0.42s，停在目标前约 165 逻辑像素），见 3.6「攻击靠近目标与宝具完整演出」。位移只移动立绘节点，不移动角色本体/血条/命中点/布局；敌人站位密集时 Saber 可能与旁边敌人视觉重叠（停在所选目标前）。`BeginLunge` 各时序见 3.6；受击/技能/死亡等会取消位移归位。
25. **NP_actor 完整播放 17.5 秒（2026-12-31 深夜修复）**：此前只播前 2.4 秒（`NoblePreviewSeconds`）并强切 `Idle`，导致玩家只看到举剑吟唱、没有后续；现 `NobleFullSeconds = 17.5` 完整播放 NP_actor（举剑 → 后倾解放 → 收招），到时长后清除 `PlayingNoble` 并 `SetAnimationTrigger("Idle")` 回 stand（实测 `np2_10`/`np2_after`）。参考模组的宝具演出依赖它自己的 3D 舞台/配音/黑屏等整套演出资源；本模组只有 NP_actor 角色动作与骨架自带特效，没有接入参考模组的宝具专属镜头/3D 剑阵/语音（未引入 FateSkinsRuntime.dll）。宝具仍是纯表现、不阻塞战斗流程；播放期间若被受击/死亡/其它技能动画打断会清标记。完整演出约 18–21 秒（含收招计时），若觉得太长可调整 `NobleFullSeconds`（会截断动作）。
26. **`ArtoriaSaberSpine` 的位置/比例沿用参考模组的 0.5 倍率与 (0,0) 偏移**；Saber 与铁甲战士的骨架原点不同，视觉上角色站在原位置附近（窗口截图确认位置/比例正常、无跳动/缩放变化）；`%Bounds`/`%IntentPos`/`%CenterPos` 等仍使用原铁甲战士视觉场景的标记（点击区域/意图位置可能与 Saber 立绘略有偏差）。未适配恐惧模式（Phobia Mode）——该模式下原 `%PhobiaModeVisuals` 被隐藏、Saber 仍显示。
27. **表现层替换范围（2026-12-31 晚更新）**：战斗内 Saber Spine（3.6）、**选人界面背景/角色选择按钮立绘/顶栏与角色图标头像（3.7）已替换为 Saber**；**仍为原版铁甲战士占位**的有：地图行走小人、篝火/商店人物、地图标记（MapMarker）、卡池能量图标、12 张卡图、8 个 Power 图标、3 个遗物图标（占位键已修正、可显示原版图）。「选人界面/头像还是铁甲战士」已在 3.7 处理。
28. **`artoria model` 是测试专用反射替换**：仅 DebugOnly 控制台命令，把 ScenarioRunner 的 Ironclad 玩家对象的 `Character` backing field 换成 `ArtoriaCharacter` 以验证视觉（不改正式游玩路径）；正式游玩中 `ArtoriaCharacter` 是玩家选择角色后由 `NCreature._Ready` 正常调用 `GenerateAnimator`。本次视觉验证是在窗口模式下用 `artoria model` 完成的（ScenarioRunner 固定 Ironclad 开局），未在窗口里用「真实以阿尔托莉雅开新档」的完整流程再看一遍（属人工验证项）。
29. **动画资源的加载**：`SaberSpine` 用 `Assembly.Location` 找模组目录；若 DLL 被复制到别处而 `assets\saber\spine` 缺失，只记录一条 Warn 并回退到原版视觉（不会崩）；部署/更新时必须保证 assets 与 DLL 一起（游戏 `mods\Artoria`、成品目录、隔离实例、独立实例脚本已复制）。资源约 32.4 MB（spine-json 28.5 MB 未压缩），模组目录会明显变大。
30. **多角色/多实例**：挂载只在 `ArtoriaCharacter` 的 `GenerateAnimator` 里发生；铁甲战士/其他角色与参考模组同场时互不影响（未改任何全局默认或原版资源）。多人联机（每个玩家都有阿尔托莉雅）时各 `NCreature` 各自挂 Saber，逻辑独立；未实测多人同步下的动画表现。
31. **动画触发是本地表现，不参与同步**：`SetAnimationTrigger` 是本地节点调用，不会发送网络消息/不依赖动画完成回调推进战斗；多段动作由原版 Spine 队列播放，动画结束/被打断只影响视觉。

32. **选人/头像补丁绑定 v0.115.0 的内部类型与方法**：Harmony 目标为 `CharacterModel.IconTexture/IconOutlineTexture/Icon`、`NCharacterSelectButton.Init/InitAsRotating`、`NCharacterSelectScreen.SelectCharacter`（命名空间 `MegaCrit.Sts2.Core.Models` / `MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect`）。若游戏或 BaseLib 更新改了这些签名，需要重新适配；本轮没有改 BaseLib 的 `Custom*Path` 路径体系（散装 PNG 不能直接当 `CompressedTexture2D`/场景加载）。
33. **选人背景是叠加替换而非替换场景**：`ArtoriaUiArt.ApplySelectBackground` 隐藏 `AnimatedBg` 中原版背景子节点的 `Visible` 并追加 `ArtoriaSaberBg`；切到其他角色时游戏自身会清空该容器，原版背景恢复（U6 对照）。未改 `char_select_bg_ironclad` 或任何原版资源。
34. **头像形状**：`face.png` 是由原方形 FGO 头像本地裁成圆角 22px 的头像，`face_outline.png` 是同形状纯白剪影（不是铁甲头盔轮廓）；原方形留档为 `face_source.png`。`IconTexture`（顶栏/存档/多人等）全部被替换，但 `MapMarker`（地图节点标记）未改，仍是铁甲战士图标（返回类型是 `CompressedTexture2D`，后续需要时再适配）。
35. **`CharacterModel.Icon` 的自建图标**：Postfix 返回 `TextureRect`（Face 头像，FullRect+KeepAspectCentered）；实机已看到地图顶栏与选人界面，但统计界面、多人房间等使用该场景的具体排版未逐一截图核对。
36. **测试专用开关**：`artoria uidump`/`artoria spinetest` 是 DebugOnly 命令；`ARTORIA_UI_AUTOSHOT=1` 只控制把视口存 PNG（正常游玩没有该环境变量、不触发）；窗口实测的截图由该钩子完成。
37. **Atlas 新版 29 段动作尚未接入战斗**：`SaberSpine`/`ArtoriaAnimator` 仍使用参考模组旧 Spine（7 段，3.6）；Atlas 转换工程目前只验证到「可被游戏内置运行时加载并实例化」（S5），没有做战斗内替换/骨骼重定向/动作编排/视觉截帧；行走步、更多攻击变体、第三种技能、宝具 4 段等仍不可用。
38. **Atlas 转换的边界**：`lockedAnimationChannels=22023`（约 83.6% 的动画通道为只读/受保护，不能像可编辑通道那样改）；`editorImportVerified=false`（生成的 Spine 工程未导入 Spine 编辑器实机核验，只做了游戏运行时加载）；导出依赖外部 Python 3.13 + model-maker + Atlas 静态站资源；4.3.23 在正确 `.spine-json` 后缀下是否能加载**未单独验证**（失败样本与后缀问题叠加）。素材版权归原权利人，工具 MIT 不含素材授权。
39. **文案精简的边界与差异（2026-12-31 晚二次精简）**：本轮只改玩家可见文案与显示参数注入；已核对的差异/未写入文案的既有限制见 3.9「文案与实际机制的核对结论」（Excalibur 遗物对宝具自身的例外、王之守护卡面未写「由你承担」/与迎击共享 3 次上限、直感的预判仅拦截本次行动新生成的 Status/Curse 牌、旧辉光 Power 写死「至少 8 点」与 `++` 实际 6 点已通过删除该句修正、魔力放出的多段/反击细节未展开等）。未改机制迁就文案。
40. **Power 说明的注入方式**：`CounterPower` 实现 BaseLib 的 `IAddDumbVariablesToPowerDescription` 注入 `FullBlockLine`；`FullBlockBonus > 0` 才显示完全格挡加成句（避免仅有王之守护/集火核心时显示「额外增加 0 点」）。依赖 BaseLib 对 `PowerModel.AddDumbVariablesToDescription` 的 Harmony Postfix（BaseLib 3.4.10 已存在）；若 BaseLib 或游戏更新该内部方法，需要重新适配。本模组文字为中文，未提供英文。
41. **文案换行的卡面排版未逐张截图**：`\n` 在旧 Excalibur 卡面已有先例（`当前辉光…` 单独一行）；本次直感改为 4 条列表、迎击为 3 段、遗物为多段。`artoria desc` 只验证文本与换行符，没有窗口截图确认 4 行列表在小卡面上是否溢出；如显示拥挤需调换行或缩短（不改数值）。
42. **魔力放出 `++` 的成长线（2027-01-01）**：旧 `++` 为「能量 1→2」；随 0 费化与取消能量收益，`++` 改为「每次攻击后临时力量 2→3」。任务只明确「`+` 仍提高每次攻击获得的临时力量」且要求不出现未设计的能量收益，此为本轮采用的承接方案；若产品希望 `++` 采用其他效果需再定。初始牌组不含魔力放出，正常游玩需通过奖励/商店获得。
43. **Excalibur 伤害节点取 12.2s**：`NP_actor` 无内置 `ATTACK_HIT` 事件，取 FGO 原始 `USFGOActorBattleActionEvent`（`Actor/Damage` 时间轴）@12.200s（此前 10.159s `beam_light`、11.681s `enemy_beam`、12.100s `target Hit`、12.500s 另一 Action；13.484s `final_ray` 为最终光线特效）。如需改时点，只改 `ArtoriaClips.Noble.HitSeconds`。演出时长按**动画自身轨道时间 17.5 秒**计；游戏原生 `NHitStop` 把 `Engine.TimeScale` 暂时降到 0.1~1，实测 `NOBLE-START→NOBLE-COMPLETE` 墙钟约 20.0–20.1 秒（其中命中点墙钟约 13.9 秒，对应动画时间 12.2 秒）。
44. **`spell`/`spell02` 的命中时点是关键帧标定**：这两段没有内置命中事件，`spell02` 取时间轴上最后一次斩击特效 `ef_slash_51_s04_M`@1.0667s（此前 `s03`@0.4667s），`spell` 取 `ef_slash_51_s01_M`@0.4667s；每段动画只结算一次独立伤害（`spell02` 内的两道斩击特效只对应同一击）。换用新版社区动作库时应优先挑带 `ATTACK_HIT` 事件的片段并在 `ArtoriaClips` 重新标定。
45. **宝具期间吞掉动画触发的范围**：`ShouldSwallowTrigger` 拦截除 `Dead` 与 `ArtoriaNoble` 以外全部 `NCreature.SetAnimationTrigger`（仅对挂 `ArtoriaSaberSpine` 的角色生效），因此宝具期间真实受击的 `hurt` 动画也不会播放（伤害/掉血照常），其它角色/敌人不受影响。若有其它模组绕过 `SetAnimationTrigger` 直接改 `SpineAnimationState` 覆盖轨道，等待会因轨道名变化而中断并立即补结算（不卡死），但无法阻止对方抢先覆盖——属外部模组未覆盖场景。
46. **动画异常兜底以「不永久等待、伤害不丢不重」优先**：等待在受击/其它触发中断、死亡、战斗结束、节点失效、轨道停滞（`StallLimitMs=1500ms` 且非暂停）、活跃等待硬上限（≈`max(4s, 命中秒×3+4s)`：宝具等命中 40.6s、等结束约 56.5s）时立即结束；`onHit` 用 `hitDone`+`finally` 保证恰好调用一次。极端卡顿/应用挂起可能触发兜底提前结算（动画不完整）——是有意的防挂死设计。
47. **跳过/快进与动画速度**：只有 `FastModeType.Instant`（游戏设置里跳过动画的瞬间模式）会跳过动画等待并立即结算（`w5_instant`）。`--fast-mode=Fast`/Normal 下本模组不加速 Spine（保持 1x 轨道时间同步），因此比原版 `Cmd.Wait` 的 Fast 缩放可能显得更长：未强化反击单剑 1.733s 动画时间（含 hitstop 墙钟约 2.4–2.6s）、三连击 5.833s、四连击 8.033s、宝具 17.5s 动画时间（墙钟约 20s）。若希望 Fast 模式给动画整体加速，可在 `ArtoriaClips`/`StartClip` 调 `entry.SetTimeScale(k)`——本轮未做，以符合「完整 17.5 秒」的要求。
48. **整组反击的目标与提前死亡**：一组的 1/3/4 击都打向该组开始时解析的同一个目标（集火目标或触发者/任一存活敌人）；若目标在第 1–3 击中途死亡，剩余击停止（不换目标、动画收招）；下一组请求重新解析目标（集火目标已死则 `ClearFocus()` 回退触发者）。全灭后宝具或架势终结的剩余收招继续播完（不提前切场景/不提前结束动作）。
49. **Atlas 新版动作库仍未接入战斗**：本轮以核心机制/同步为先，战斗动作仍用参考模组旧 Spine 的 7 个动作（`attack_b`/`fsm_attack_ex` 自带 `ATTACK_HIT` 事件；`spell`/`spell02` 无事件按时间轴标定）。动作资源已与战斗逻辑解耦到 `ArtoriaClips`（换动作只改映射表 + `SaberSpine` 资源加载）；3.8 的 Atlas→Spine 29 段动作（含更多攻击变体/受击/移动/宝具分段）尚未接入战斗，也没有新增独立「移动」「受击」「宝具分段」动画。属后续项。
50. **本轮未实机覆盖的边界**：玩家在宝具演出中真实死亡（做了 `Dead` 触发清标记、`!IsAlive`/`!IsInProgress`/节点失效的等待退出与 `finally` 兜底，未让角色在 NP 中真实死亡录屏）；SceneTree 暂停/恢复实时录屏（按 `tree.Paused`/`CombatManager.IsPaused` 设计，未实测）；架势++ 终结动画逐帧截图（数字与顺序由 headless `t7` 验证，动画原语与 `w3` 重击相同）；同一回合 3 组×4 击=12 击只做了 headless 数值（`t5_wind`）与关键帧截图，没有连续录像；真实多人联机；与其他模组同时启用时对动画触发的冲突（除自身 `SWALLOW` 路径外）。另外 3.6/6.10 中「宝具纯表现不阻塞」「反击使用 AnimState 队列」「风王++ 仅动画」「Excalibur 旧强化」均已过时，以 3.10 为准。

---

## 八、需要人工进入游戏验证的部分

1. ~~角色选择/新档~~ **已由 6.7（正常启动窗口，不用 artoria model）实机确认**：选人界面可见并选择「阿尔托莉雅」（Saber 背景 CG、Saber 选人立绘）、以她开始新单局（日志 Seed `CM1SBSF8M25H`）、地图顶栏 Saber 头像、HP 75/75、金币 99、遗物图标正常。**仍需人工**：继续进入第一场战斗确认起始牌组（4 打击、4 防御、迎击、直感各一）与手牌里的 Excalibur。
2. 角色选人/头像已换 Saber（3.7/6.7）；**卡图/Power 图标/遗物图标/卡池能量图标仍是原版铁甲战士占位图**（占位键已修正可显示，3.7）。卡牌描述文本、`+`/`++` 标题与数值在卡面、牌组、奖励、商店中的显示仍需人工确认。
3. 正常篝火：无「遥远的理想城」时锻造仍只有**一次**；持有后锻造可选择两次（同一张牌升到 ++ 或两张牌各升一次），达到 ++ 后不能再选；两次锻造后阿瓦隆复活机会被恢复；双锻造过程中的原生选牌面板操作是否顺畅（取消/确认）。
4. 以阿尔托莉雅存档后退出再读档：已强化的 `+`/`++` 卡牌保持等级与效果；阿瓦隆冷却状态（用掉复活后存档再读）保持。
5. 用阿尔托莉雅完整打几场战斗（普通战斗/精英/Boss）：格挡保留、复活、辉光与宝具、反击与魔放在真实敌人 AI 意图（含 Debuff 意图）下的体验。
6. 若进行多人联机：王之守护对真实队友（同侧玩家）的伤害分担、经自身格挡、反击、共享上限与网络同步；以及队友/宠物等同侧生物场景。
7. 实机中让阿瓦隆「同场复活一次后再死亡」确认正常死亡；以及在冷却中进入下一场战斗确认不可复活、在篝火后确认恢复。
8. 2026-12-31 新增三张牌：在真实 UI 中以阿尔托莉雅查看「骑士的挑战 / 不动如山 / 反击架势」的卡面（占位卡图、中文描述、`+`/`++` 标题与绿色差异）、奖励与商店的出现、真实拖牌选中敌人（骑士的挑战）的手感。
9. 真实战斗（含多段攻击敌人）中观察：多段攻击只有整次完全格挡才出一次「不动如山」额外反击；「反击架势++」在回合结束对所有敌人的终结伤害表现；「骑士的挑战++」跨两个回合仍指向同一敌人；敌方回合的 `Flash`/伤害表现与既有迎击一致。headless 场景只验证了数值与流程，没有肉眼确认动画。
10. 存档→退出→读档后三张新牌的强化等级与效果保持（依赖原版 `CurrentUpgradeLevel` 重放；本次只验证战斗内 `upgrade` 两次，未做读档回归）。
11. 当前你正在运行的游戏进程（PID 16792，19:46 启动）加载的是旧版 DLL；新 DLL 已覆盖到游戏 `mods\Artoria\`（`CC845837…`），**退出并重新启动游戏后**才会出现三张新牌。旧存档不受影响，三张新牌的临时状态全部是战斗内字段，不新增存档字段。

12. ~~真实 UI~~ 6.7 已用正常启动的隔离实例（不设 `ARTORIA_TEST_SCENARIO`，不用 `artoria model`）走过「主菜单→单人模式→选人界面选阿尔托莉雅→开始新局→地图」；战斗中的 Saber 待机/施放/受击/死亡倒地仍沿用 6.6 的 `artoria model` 窗口验证，待以真实新档进入战斗再看；地图行走小人、篝火/商店等仍为占位（限制 27）。
13. 真实战斗中观察（2026-12-31 深夜修复后）：普通攻击/重击是否靠近所选敌人并在挥击后回到原位（窗口逐帧 `fx2_*`、`hp_*` 已验证）；反击三/四连击在目标面前完成（`ct_*` 验证三连击；风王结界++ 四连击、王守护/反击架势终结的位移未逐一截图）；Excalibur 完整 17.5 秒 NP_actor 演出与收招回待机（`np2_*` 已验证）；三连击与风王结界++ 四连击的节奏/视觉区分；死亡倒地补间方向/幅度是否自然。headless 与窗口截图只验证了关键帧与数值，未做连续录像。
14. 高帧率/低帧率与多人环境下的动画表现未测。
15. 非战斗/其它界面复查：地图行走小人、篝火/商店人物、地图标记（MapMarker）、卡池能量图标、卡图/Power/遗物图标仍是原版铁甲战士占位（3.7 只改了选人背景、选人按钮、顶栏/面板头像与角色图标场景）；请肉眼确认是否还有遗漏的「铁甲战士」图像。
16. **2027-01-01 重做后的真实游玩复查**（重启游戏后以阿尔托莉雅正常新档进入战斗；本轮窗口测试用 `artoria model` + DebugOnly 命令构造状态，未重走真实新档 UI 流程，见 6.11 说明）：魔力放出 0 费打出时能量不变且不返还；敌方回合结束后是否在「敌方全部行动完成、玩家新回合开始前」依次播放 1/3/4 剑击并在每击命中帧扣血，且不提前抽牌/回能；目标提前死亡时是否立即收招；架势++ 终结全体追加重击的动画与命中时点；Excalibur 完整 17.5 秒动画时间（含游戏 hitstop 后墙钟约 20 秒）、全灭仍播完、结束后回站姿并进入奖励；宝具中受击/真实死亡是否按预期被保护/终止。
17. **风王结界多张不同强化等级的卡**：依次打出基础/`+`/`++` 后 `InvisibleAirPower.BestLevel` 取最高（1/3/4 击）；headless `t5_wind` 覆盖基础→`+`→`++` 的升级打出，但「先打 `++` 再打基础仍保持 4 击」与真实篝火升级后的卡面未单独截图。
18. **Fast 模式手感**：`Fast`/Normal 下动画完整按轨道时间播放（不加速），Instant 跳过；若玩家觉得 Fast 模式下三连击 5.8s、四连击 8.0s、宝具约 20s 墙钟偏长，需要产品决定是否允许加速动画（会改变「完整 17.5 秒」口径）。
19. **hitstop 下的时间感**：游戏原生 `NHitStop`（命中时 Engine.TimeScale 0.1~1）使动画墙钟略长；请确认观感上命中/伤害数字与挥剑帧一致（窗口 trace 已验证：普通攻击事件后 3ms、重击同帧结算）。

---

## 九、复现测试（可选）

- 测试脚本目录 `D:\AI\work\ArtoriaTests\`：`counter_g.txt`（最终反击回归）、`wind_c.txt`（最终铁槌 ++ 验证）、`manaburst_a.txt`、`wind_a.txt`、`wind_b.txt`、`instinct_a.txt`/`instinct_ctrl.txt`、`cultists_a.txt`、`excalibur_a.txt`/`excalibur_b.txt`、`avalon_a.txt`/`avalon_b.txt`、`guard_a.txt`/`guard_b.txt`、`restsite_a.txt` 等；对应 `*.log` 为实机日志。
- 2026-12-31 文案精简测试：`texts_desc.txt`（`texts_desc.log`）——在战斗中对 12 张卡逐张执行三档 `artoria desc`（含升级预览），并在打出各牌的阶段多次调用 `artoria texts` 输出角色/3 件遗物/8 个 Power 的 canonical 与 live 文本；回归 `counter_g`、`challenge_b`、`stance_c`、`guard_b`、`unmoving_c` 的日志为最终构建重跑（见 6.9）。
- 2026-12-31 深夜动画修复实测（窗口模式，均加 `-Windowed`）：`anim_fix_attack`（初版时序，观察回位过早）、`anim_fix_heavy_probe`（重击目标/位移量日志）、`anim_fix_attack2`（最终构建复跑普通攻击靠近/挥砍/回位）、`anim_fix_counter`（反击靠近/三连击/回位）、`anim_fix_np`（修复中间版完整 NP 观察收尾缺失）、`anim_fix_np2`（最终构建复跑完整 17.5s 宝具并回待机）；截图归档在 `D:\AI\work\ArtoriaTests\anim_fix_shots\`（`fx2_*`、`np2_*` 为最终构建复跑；`ct_*`、`hp_*` 为含临时调试日志的行为验证；见 6.10）。最终构建另以 headless 重跑 `counter_g`、`challenge_b`、`stance_c`、`unmoving_c`、`texts_desc`（全部 0 ERROR）。
- 2026-12-31 新增三张牌的测试脚本（均在 `D:\AI\work\ArtoriaTests\`，对应 `*.log` 为最终构建 `CC845837…` 的实机日志）：`challenge_a`~`challenge_e`（集火、+ / `++` 两阶段、目标死亡回退、王之守护、风王结界）、`unmoving_a`~`unmoving_g`（基础 / + / ++、多段完全格挡只触发一次、破防不触发、与迎击共享上限、满上限拦截、玩家攻击不触发）、`stance_a`~`stance_f`（基础 / + / ++ 终结、0 次不触发、全体终结、与王之守护兼容）、`combo_a`（三牌 + 迎击叠加）、`cleanup_a`（战斗结束清理）、`new_desc_a`（三张牌 × 3 档描述与升级预览）。
- 一次性初始化隔离环境（只需一次；工坊更新 BaseLib/RitsuLib 后重跑以刷新副本；加 `-ResetSettings` 可重置测试设置）：
  `powershell -NoProfile -ExecutionPolicy Bypass -File D:\AI\work\tools\setup-artoria-testenv.ps1`
- 运行方式（默认无窗口 `--headless`；会同步成品 DLL/JSON 到隔离实例自己的 mods；不需要 `test_scenario.flag`，也不需要退出你正在玩的游戏）：
  `powershell -NoProfile -ExecutionPolicy Bypass -File D:\AI\work\tools\run-artoria-scenario.ps1 -Name counter_g`
- 可选开关：`-Windowed` 用 800×450 小窗口运行；`-NoSync` 不覆盖隔离实例的 Artoria.dll（默认从成品目录同步）；`-TimeoutSec` 调整超时（默认 200 秒）。脚本只结束自己启动的测试 PID。
- 2026-12-31 动画验证（窗口模式 800×450，`-Windowed`；截图在隔离实例 `userdata\Roaming\SlayTheSpire2\screenshots\`，关键几张另存 `D:\AI\work\ArtoriaTests\anim_screenshots\`）：`anim_probe`（未替换角色，对照）、`anim_probe2`（Saber 待机/施放/三连击）、`anim_wind`（风王结界++ 四连击）、`anim_excalibur`（NP_actor）、`anim_heavy`（风王铁槌 fsm_attack_ex + 普通攻击 attack_b）、`anim_death`（死亡倒地）。窗口场景脚本以 `artoria model` 测试命令把 Ironclad 玩家替换为 `ArtoriaCharacter`。
- 2026-12-31 选人/头像与 Atlas→Spine 验证：
  - headless：`uidump.txt`（`uidump.log`）运行 `artoria uidump`——`ui_dump\ui_dump.txt` 记录 UI 素材尺寸与原版占位资源存在性；`spinetest_ref.txt`（参考模组旧 Spine 对照）、`spinetest.txt`（4.3.23 + `.json` 负控）、`spinetest_42.txt`（4.2.40 + `.spine-json` 通过）——结果在 `ArtoriaTests\spinetest_result.txt`（每次覆盖）与对应 `*.log`。
  - 窗口（**正常启动**，不设 `ARTORIA_TEST_SCENARIO`）：设置 `ARTORIA_UI_AUTOSHOT=1`、`ARTORIA_UI_SHOTDIR=<输出目录>`，启动隔离实例 `isolated\game\SlayTheSpire2.exe --windowed --resolution 1280x720`；主菜单/选人界面由 CUA 窗口级输入驱动（点击「单人模式」、右方向键切到 Artoria、点击「开始」）；截图由游戏内视口保存到 `ArtoriaTests\ui_shots\`，关键两张归档 `D:\AI\work\ArtoriaTests\ui_screenshots\`（`01_select_artoria_saber.png`、`02_map_top_bar_saber_avatar.png`）。
  - Atlas→Spine 转换工具与产物（不属于模组）：`research\export_saber_42.py`、`research\atlas_saber\100100.bundle`、`research\atlas_saber\spine_project(_42)\`（`spine_project_42\godot\100100.{atlas,png,spine-json}` 是一套可直接给 `artoria spinetest` 的文件）。
- 隔离实例位置：`D:\AI\work\ArtoriaTests\isolated\`（`game\` 是硬链接/junction + 独立 mods；`userdata\` 是私有 APPDATA/LOCALAPPDATA）。删除整个 `isolated` 后重跑 setup 即可重建。`run-artoria-scenario.ps1` 每次会把成品目录的 `Artoria.dll`、`Artoria.json` 与 `assets\` 同步到隔离实例的 `mods\Artoria`。
- 应急工具：`D:\AI\work\tools\steam-cloud-restore\`（`RestoreCloud.exe <本地存档> 'modded/profile1/saves/progress.save'`，用 Steamworks 把真实本地存档回写云端并回读校验；正常测试不会用到）。
- 测试脚本与调试命令不随模组正常游玩激活；交付的游戏目录保持你原来的设置且不含 `test_scenario.flag`。
- **2027-01-01 机制与同步测试（当前构建 144,384 / `E437D79B…`）**：
  - headless：`t2_phase_basic`（单段/五段多段/多敌/3 组上限）、`t3_guard_unmoving`（王之守护分担与合并请求、不动如山额外组与未全格挡）、`t4_focus`（集火阶段扣减、同阶段多请求共享加成、集火目标死亡回退）、`t5_wind`（风王结界 1/3/4 击、上限、力量/易伤、死亡停击、`++` 无消耗）、`t6_mana`（魔力放出 0 费/每次攻击触发/阶段末清除/多段只一次）、`t7_stance`（架势++ 在请求后结算全体、顺序）、`t8_real_turn`（真实 `endturn` 全流程、阶段内不抽牌/回能）、`t9_noble_mech`（Excalibur 强化表/辉光/伤害/新牌/关键词）。
  - 窗口（`-Windowed`，`ARTORIA_ANIM_TRACE=1`；`w5_instant` 另加 `-FastMode Instant`）：`w0_counter1`（单剑）、`w1_counter4`（风王++ 四连击逐击）、`w2_noble`（全灭宝具 + 受击/技能拦截）、`w3_attack`（普通打击 + 风王铁槌命中帧）、`w4_interrupt`（受击中断不卡死）、`w5_instant`（Instant 跳过动画）、`w6_counter3`（风王+ 三连击）、`w7_noble_survive`（未全灭宝具回待机）。
  - 每个场景对应 `D:\AI\work\ArtoriaTests\<name>.log`（ScenarioRunner 日志）与 `<name>.godot.log`（含 `[ArtoriaAnim][+ms=…]`/`[ArtoriaPhase][+ms=…]` 的当前运行 trace 归档）。截图归档 `D:\AI\work\ArtoriaTests\mechanics_sync_shots\`（原始在隔离实例 `userdata\Roaming\SlayTheSpire2\screenshots\`）。
  - `run-artoria-scenario.ps1` 新增 `-FastMode`（默认 `Fast`，可传 `Instant` 验证跳过分支）；`tools\show-artoria-log.ps1 -Name <name>` 可输出场景日志摘要（玩家/敌人血量、Power、阶段计数、卡面描述）。测试命令见 3.10.2 末尾说明。

---

## 十、交付要求对照

| 要求 | 对应位置 |
|---|---|
| 1. 修改和新增的文件清单 | 第二节 |
| 2. 各卡牌、遗物和角色特性的实现说明 | 第三节 |
| 3. 使用了哪些游戏原生机制 | 第四节 4.1 |
| 4. 哪些机制需要自定义实现 | 第四节 4.2 |
| 5. 编译及运行测试结果 | 第五节、第六节 |
| 6. 尚未解决的问题和已知限制 | 第七节 |
| 7. 需要人工进入游戏验证的部分 | 第八节 |
| 8. 三张辅助技能牌（2026-12-31）：最终效果与数值、每张牌的强化、复用的现有反击机制、API 限制/边界情况、实际测试结果 | 3.4（效果/数值/强化/复用/边界）、4.1、4.2、第五节（编译）、6.3、6.5（实测与任务要求对照）、第七节 14–23（边界/限制）、第八节 8–11（人工验证） |
| 9. 角色动画（2026-12-31）：动作资源来源、卡牌/事件→动画映射、复用与适配、限制、实测 | 3.6、4.1/4.2（动画行）、第五节（当前版本）、6.6、第七节 24–31、第八节 12–14 |
| 10. 选人/头像替换与公开 FGO 动作库验证（2026-12-31 晚）：无专属卡图/技能图清单、选人/头像替换、Atlas 新动作转 Spine 验证 | 3.7、3.8、4.2（UI 行/测试辅助行）、第五节（历史版本 `6BF0BBDD…`）、6.7、6.8、第七节 27/32–38、第八节 1/2/12/15、第九节（uidump/spinetest/ui_shots） |
| 11. 玩家可见文案精简（2026-12-31 晚二次精简，`任务要求.md`）：全部卡牌/Power/遗物/角色简介与特殊机制的最终文案、强化前后和升级预览、发现的机制差异 | 3.9（全部最终文案 + 机制核对结论）、6.9（实测 T1–T4）、第五节（历史版本 `39B52638…`）、第七节 39–41、第九节（texts_desc） |
| 12. 战斗动画修复（2026-12-31 深夜用户反馈）：攻击靠近目标再出剑并收招回位；Excalibur 完整播放 17.5 秒 NP_actor 后回待机 | 3.6「攻击靠近目标与宝具完整演出」、6.10（V1–V7 实测 + 关键截图）、第五节（当前版本 `24390308…`）、第七节 24/25、第八节 13、第九节（anim_fix_*） |
| 13. 战斗机制与动画同步重做（2027-01-01，`任务要求.md`；交付要求 1–8） | ① 修改文件清单：第二节源码表（新增 `ArtoriaClips.cs`/`CounterPhase.cs`/`InvisibleAirPower.cs`/`ArtoriaNoblePatch.cs`）与第五节当前版本行。② 新的反击阶段执行流程：3.10.2 的 1–8 步（收集→队列→逐组出剑命中→架势终结→统一清理→正常玩家回合，`Hook.AfterSideTurnEnd(Enemy)` 内可等待）。③ 统计方式：3.10.2「三个独立概念」表（请求组 `_used`/`collected`/`resolved`、独立攻击/伤害 `HitsDealt`/`CounterHits`、动画段 `CounterClip` + trace）。④ 每种动画命中时点与同步方式：3.10.4 命中表 + 等待原语（Spine `ATTACK_HIT` 事件/轨道时间、无事件动作的关键帧、暂停/变速/Instant/中断/停滞超时）；实测 `w0/w1/w3/w4/w5/w6`。⑤ Excalibur 演出与伤害时序：3.10.5 的 1–9 步（`PlayNobleAsync` 17.5s、12.2s onHit 消耗辉光+伤害+新牌、ShouldStop 保护、SWALLOW、回待机；`w2/w7`）。⑥ 各强化等级机制：3.10.1（魔力放出 0/0/0 费、力量 1/2/3）、3.10.3（风王结界 1/3/4 击、`++` 移除消耗）、3.10.5 强化表（Excalibur 2/1/1 费、每点 2/2/3、最低 8）。⑦ 编译与实测：第五节当前版本行（0 错误）、6.11（M1–M8、W1–W8）。⑧ 未解决问题：3.10.5 边界、第七节 42–50、第八节 16–19。 |

## 3.11 第二轮动画/机制修复（2027-01-01，新 Atlas 接入、完整宝具、连击、Fast Mode、魔力放出能量）

> 触发：用户反馈 Excalibur 仍只举剑、反击各段彼此独立、Fast Mode 不加速、魔力放出丢了回能。先检查最新提交 `b6ef871` 与实际调用链，再改。未改 `CounterPhase` 的收集/队列/目标/上限/清理逻辑，未改伤害公式。

### 3.11.1 资源检查结论（旧 Spine vs 新 Atlas vs 参考模组宝具实现）

| 资源 | 实际内容（解析 + 游戏内渲染预览） |
|---|---|
| 旧库 `assets/saber/spine/saber.spine-json`（7 段） | `NP_actor` 17.5s：538 骨骼、163 个 `USFGO*`/`sound_*` 事件，但只有 **1 个 slot「stance」**，皮肤里是 20 个静态姿态网格附件（`NP_actor0/30/156/203` 在 0 / 1.0 / 5.2 / 6.7667s 切换，其余为攻击/受击姿态），**没有任何光炮/光效附件或节点**。事件只是 FGO 原始时间线数据，模组没有对应渲染器。所以旧 NP_actor 只能表现角色本体姿态，举剑后必然停住 |
| 新库 `assets/saber/atlas/100100.spine-json`（29 段） | Atlas 100100 → model-maker → Spine 4.2.40：287 骨骼、1253 附件、1 皮肤；每个动画有 219–273 根骨骼逐帧关键帧（原 30fps 烘焙）；**没有 `animation_event`、没有 slots 显隐轨道、没有 deform**；是纯角色骨骼动画，不含光炮/法阵 |
| `treasureArms1_a..4_a` 实际预览 | 1_a（1.30s）：回身举剑至竖直；2_a（3.30s）：高举圣剑蓄力（骨架几乎静止）；3_a（4.0667s）：保持高举、细微前倾；4_a（0.9667s）：前倾横剑前举。预览拼图 `ArtoriaTests\atlas_sheets2\treasureArms*.png`。**4 段都不含光炮发射** |
| 参考模组 `events.fate`（17.5s，163 事件） | 角色本体：0.0 `wait02` → 0.5836 `treasureArms1_a`（1.30s）→ 1.8784 `treasureArms2_a`（2.76s）→ 4.6398 `treasureArms3_a`（4.0667s）→ 8.7 `treasureArms4_a`（2.0s）；9.07/10.1587 `USFGOPlayAnimationEvent` 用 `treasureArms4_a/treasureArms5_a`（3.9667s）驱动 chr_100100/100101（3D 宝具序列里的另一套角色网格，新 Atlas 里没有 `treasureArms5_a`）；12.2 `USFGOActorBattleActionEvent(Actor/Damage)` 伤害；12.1 target `damage_01`；13.484 `final_ray`；16.35 fade；17.0 收尾；17.5 结束。另含 25 个 `USFGOPlayEffectEvent`、光效对象启用/颜色/镜头/音频事件 |
| 参考模组 `np.geom`（17,962,744 字节）+ `np_100100` 材质贴图 | **完整 Saber 宝具序列的逐帧网格数据**：fps=30、526 帧；offsets[526]；每帧 raw-Deflate 压缩：相机 x/y/z/f + 部件数；每部件：材质索引(byte)、Front(bool)、顶点数、索引数、顶点(x,y,uv.x,uv.y,R,G,B,A)、uint16 索引。`materials.fate` 9 种材质（贴图 100100_tex01/02、Start_nf_tex，mix/add/mul，gain）。参考模组 `FateSkinsRuntime.dll` 的 `SpineBattle.Cast` → 隐藏 Spine Actor → `UnityMeshStage` 逐帧渲染 np.geom（0–9.07s 另显示旧 Spine NP_actor 作为 Actor，由帧的 x/y/z/f 驱动位置/缩放；9.07s 后隐藏 Actor 由网格接管角色与光炮），并在 `Render(clock)` 中驱动伤害结算 |
| 结论 | 新 Atlas 提供**角色本体**的 4 段真实宝具动作（蓄力/举剑/释放前倾），光炮/法阵/最终光线只存在于 np.geom 网格序列；因此两者一起接入：Actor = 新 Atlas treasureArms 按 events 时间线切换，舞台逐帧渲染 np.geom 覆盖 0–17.5s（9.07s 后网格角色与光炮接管）。单靠新 Atlas 4 段无法构成光炮演出 |

### 3.11.2 新 Atlas 接入（`SaberSpine.cs` / `ArtoriaAnimator.cs` / `ArtoriaCategories.cs` 等）

- `SaberSpine` 新增新库 29 个动画常量；`SkeletonData()` 优先加载 `assets/saber/atlas/100100.{atlas,spine-json}`（日志 `Saber animation library = Atlas (100100, 29 clips)`），失败才回退旧 `assets/saber/spine/saber.*`。`UsingAtlas`、`Idle/Hurt/Attack/SpellName/Spell02Name/Heavy/Noble` 属性按库给名。
- 新 Atlas 战斗立绘缩放 `AtlasSpriteScale=1.3`（与旧库 0.5 时角色高度相当，实测对比 wait_00 截图）、基准站位 `HomePosition=(-20,-30)`；`Attach` 设置 position/scale；lunge 的 Tween 归位与死亡补丁（Dead 的 (0,22) 偏移、Idle/Revive 复位）均以 `HomePosition` 为锚点；`CancelLunge` 归位到 `HomePosition`。
- `ArtoriaAnimator`：Idle=wait、Hurt=damage_01、Attack=attack_b、Heavy=attack_ex（回退库时为旧名）；`ArtoriaClips.Idle/Hurt/Attack/AttackEx/ComboSecond/ComboFourth` 按 `UsingAtlas` 选择新/旧规格。
- 新库无 `ATTACK_HIT` 事件：命中秒数由 `research\analyze_atlas_motion.py` 对剑骨 `b0056_joint_sword`/`b0057_joint_sword_EX` 求世界角速度峰值 + 剑位轨迹得出（报告 `research\atlas_motion_report.txt`）。保留 `WaitCoreAsync` 的 `track_time >= HitSeconds` 判定（事件优先级对无事件动作为空）。
- 调试命令（DebugOnly）：`artoria atlaslib` 打印当前库；`artoria atas <clip> <startMs> <intervalMs> <count> [scale] [x] [y] [label]` 在 Saber 节点直接播指定 clip 并按真实毫秒批量截图到 `ArtoriaTests\atlas_shots\`，日志 `[ArtoriaPreview] ATLAS-SHOT ... track=... now=...`。

### 3.11.3 反击连击（`ArtoriaClips.cs` / `ArtoriaAnim.PerformCounterAsync` 保持不变）

实测新 Atlas 12 个攻击动作（预览拼图 `ArtoriaTests\atlas_sheets2\attack_*.png`）：
`attack_a` 回身回旋斩（躯干最大位移 70 骨架单位，剑角速度峰 5094°/s@0.933s）；`attack_a02` 大回旋重斩（位移 113.7，双峰 7520°/s@0.650、6008@0.467，0.60s 剑伸到最右 x=+148）；`attack_a03` 横剑平斩（位移 56，总转 720°、两峰 6057@0.267/5461@0.650，动画内两次横斩）；`attack_b` 回身竖劈（位移仅 28.3，5007°/s@0.900s）；`attack_b02` 举剑蓄势下劈（位移 116.5，4538@1.100）；`attack_b03` 腾空跃劈（位移 359.5，剑 y 到 502，会飞出当前立绘画面）；`attack_q`/`attack_q02` 空翻回旋/后跃翻转（位移 116/134，剑 y 到 245/253）；`attack_ex` 蓄势→前倾横剑前指（位移 112.9，3709@0.433，之后保持前指到收招，收招不回普通战斗待机姿）；`attack_ex02`/`attack_ex04` 跃空落地大位移（228.6/665.1，ex04 剑 x 到 -570）；`attack_ex03` 4.633s 长时间蓄力后劈（5321°/s@3.617，节奏太慢）。

**姿态衔接量化**：全部 `attack_*` 的起手骨架姿态彼此一致、收势也几乎一致（末帧(A)→首帧(B) 的可见骨骼平均距离 0.0–0.2 单位，除 `attack_ex` 收势不同；它们与 `wait` 待机的距离都是 60.7）；`treasureArms1_a` 末→`treasureArms2_a` 首=0.1、2→3=0.1、3→4=0.1。因此连击只需“连续播放不同攻击段，中间不回 wait，结束后才回待机”。

采用组合（`ArtoriaClips.CounterClip`）：
- 1 击（未强化/无风王）：`attack_b`（0.900s 命中，1.900s 结束）
- 3 击（风王结界 +）：`attack_b` → `attack_a` → `attack_a02`（命中 0.900 / 0.933 / 0.600，总动画时长 5.833s）
- 4 击（风王结界 ++）：再加 `attack_ex`（命中 0.433，总 8.300s）作横剑前指收势
- 风王铁槌（重击）：`attack_a02`（命中 0.600，总 2.233s，大回旋重斩）。`attack_b03/attack_q/attack_q02/attack_ex02/attack_ex04` 因大幅位移出框未采用；`attack_ex03` 过长未采用；`attack_a03` 动画内含两斩（总转 720°）未作为单次命中段。未改 `CounterPhase` 的请求组数/每敌 3 组上限/集火/架势终结/清理/每击独立 `CreatureCmd.Damage` 与魔力放出逐击触发。

### 3.11.4 Excalibur 完整演出（`ArtoriaAnim.PlayNobleAtlasAsync` + 新增 `src/Anim/NobleTheater.cs`）

- `PlayNobleAsync` 在 `SaberSpine.UsingAtlas` 时走 `PlayNobleAtlasAsync`：
  1. `NobleTheater.TryCreate`：在 `SceneTree.Root` 挂 `CanvasLayer(86)` → `Node2D` 舞台（每帧按 viewport 计算 `scale=(-k,k)`、`position`，把 1280×720 宝具坐标系镜像铺到屏幕）→ 全屏深色底 + `SpineSprite` Actor（复用 `SaberSpine.SkeletonDataForStage()` 的已加载新 Atlas 数据，不重复解析 JSON）+ 部件批次节点池。
  2. 演出时钟 `show`：每帧 `show += 墙钟dt × Engine.TimeScale × PlaybackSpeed()`；`tree.Paused/CombatManager.IsPaused` 时不推进。Actor 轨道以 1:1 跟随 show（state.timeScale=1，本地时间对齐到 show−clipStart）。
  3. Actor 动作按 events.fate：0.0 `wait02`(循环) → 0.5836 `treasureArms1_a` → 1.8784 `treasureArms2_a` → 4.6398 `treasureArms3_a` → 8.700 `treasureArms4_a`；帧 x/y/z/f 驱动 Actor 位置 `(x,y)`、缩放 `(-(f/z)*2.0, (f/z)*2.0)`（`ActorScaleFactor=2.0` 为舞台内新 Atlas 基准缩放）；`show ≥ 9.0667` 或帧无效时隐藏 Actor，由 np.geom 网格接管角色与光效。
  4. `NobleTheater.Render(time)`：帧号 `round(time*30)` → `Decode`（raw Deflate → x/y/z/f + parts）→ 逐部件用 `RenderingServer.CanvasItemAddTriangleArray` 绘制（RGBA×gain、UV、贴图 RID、索引）；材质：mix/add 用 `CanvasItemMaterial`（Unshaded），mul 用 `ShaderMaterial`（`blend_mul; COLOR=mix(vec4(1.0),COLOR,COLOR.a)`），`Start_nf_tex_add` 为加法粒子；back 部件 ZIndex −1、front +1（移植自参考 `UnityMeshStage.Render` 的 Saber 有效逻辑，未移植 muramasa/gil 专属分支）。
  5. Saber 专属移植：帧 189–212（约 6.30–7.07s）材质 3、非 front、4 顶点且 uv0=(0.3125,0) 的面片做 `1−smoothstep(189,194,f)+smoothstep(209,212,f)` 淡化；帧 ≥405（约 13.5s 最终光线受光）且 85 顶点的材质 0/1/3 部件改 ZIndex 0、材质换 `materials[1?6:3]`（对应贴图的叠加混合）。
  6. 伤害节点：`show ≥ 12.2`（events 的 Actor/Damage 事件；此时光炮段落 10.16s 已开始、11.68s 敌方光柱、12.1s 目标受击动画、12.2s 伤害）调用 onHit 一次：清辉光 → `DamageCmd.Attack(glow×perGlow).FromCard(this,cardPlay).WithNoAttackerAnim().TargetingAllOpponents(combatState).Execute` → `CreateCard<ExcaliburCard>` 加入 Hand 顶部。保留 `ExcaliburCard.OnPlay` 与 `ArtoriaNoblePatch`（宝具期间 `ShouldStopCombatFromEnding`、吞普通触发）。onHit 后 `lastTick` 重置，继续到 `show ≥ 17.5`（events duration / 526 帧）才 `completed=true` 返回；`finally` 释放舞台、恢复战斗中 Saber 节点可见、`BackToIdle`（wait 循环）。
  7. 中止：token 失效/再次宝具、`!creature.IsAlive`、`!CombatManager.IsInProgress`、Saber 节点失效/离树、舞台 `Disposed`（渲染异常）→ 立即跳出并在 finally 保证 onHit 恰好一次。`IsInstant()`（Instant 模式）或无视觉（headless）→ `hasVisual=false`：直接 onHit、无舞台（`NOBLE-END completed=False`）。计时说明：Instant 下旧 17.5s 等待不存在；Fast 下整个 show 时钟按 3.333× 推进，命中随动画提前。
- 未移植的参考附加演出：UnityCutin 特写（actors.geom）、UnityBackground、ScrollStage 卷轴字幕、NobleFigure/血条、NobleDigits 伤害数字、NobleEnemies 敌人受击、NobleSubtitles 字幕、NobleMusic/BGM/语音/音频事件、NobleFade 黑屏淡出、NobleTint、bg/scroll 切换。当前舞台为深色底 + np.geom 网格（角色+法阵+光炮+光线）+ 新 Atlas Actor（0–9.07s 角色动作）。新 Atlas 缺 `treasureArms5_a`，10.16s 后的释放动作由 np.geom 网格提供。

### 3.11.5 Fast Mode（`ArtoriaAnim.PlaybackSpeed/SyncPlaybackSpeed/StartClip/BeginLunge`）

- 游戏实现调查（反编译 `sts2.decompiled.cs` + `BaseLib.decompiled.cs`）：`FastModeType { None, Normal, Fast, Instant }`；sts2 的 `CreatureAnimator.AnimState` 直接 `SetAnimation`，**不按 FastMode 调 Spine timeScale**；原版 Fast 是缩短等待：`Cmd.CustomScaledWait(fast, standard)`、`CreatureCmd.TriggerAnim` 的 `Mathf.Min(waitTime*0.5f, 0.25f)`；`NHitStop` 用 `Engine.SetTimeScale(0.1~1)` 做命中停顿（对 Spine 同样生效）；`BaseLib.Extensions.FloatExtensions.OrFast(float time)`（BaseLib 3.4.10，当前版本）：Normal→time，Fast→time×0.3，Instant→time×0.01。未发现其它游戏内动画速度倍率。
- 模组 `ArtoriaAnim.PlaybackSpeed()` 直接调用 `1f.OrFast()` 换算：Normal 1f、Fast `1/0.3≈3.3333f`、Instant `1/0.01=100f`（Instant 不会真的用它，由 `IsInstant()` 直接跳过动画）。非猜测的固定倍率。
- `StartClip`：`st.SetTimeScale(PlaybackSpeed()); st.SetAnimation(...); cur.SetTimeScale(1f)`——速度应用在 `SpineAnimationState.timeScale`（状态级），entry 乘数 1；轨道时间 `GetTrackTime()` 仍按动画时间计，`HitSeconds/Duration` 判定不变 → 伤害随动画命中帧一起提前。`BeginLunge` 的 Tween `SetSpeedScale(PlaybackSpeed())` 让位置位移与动画同倍率；hitstop 通过 `Engine.TimeScale` 自动同时作用于两者。
- CreatureAnimator 驱动的动画（受击 hurt、Cast/PowerUp、`ArtoriaSpell/ArtoriaSpell02` 等）：所有 `NCreature.SetAnimationTrigger` 之后 Harmony Postfix → `ArtoriaAnim.NotifyExternalTrigger` → 非宝具时 `SyncPlaybackSpeed(creature)` 设置同一个 state 的 timeScale；`BackToIdle` 也先设速度。宝具期间退出（由舞台自己的 show 时钟推进）；`ShouldSwallowTrigger` 不变。
- Instant：`IsInstant()` 时 `PerformAttackAsync/PerformCounterAsync/PlayNobleAtlasAsync` 全部走直接结算、不 StartClip/不建舞台。普通 Fast 是真正 3.333× 播放 + 关键帧同步，不是 Instant。

### 3.11.6 魔力放出（`ManaBurstCard.cs`）

| 等级 | 费用 | 打出时回能 `GainEnergy` | 每次攻击后临时力量 `TempStrength` |
|---|---:|---:|---:|
| 基础 | 0 | 1 | 1 |
| `+` | 0 | 1（不变） | 2 |
| `++` | 0 | 2 | 2（保持，不再升 3） |

- `CanonicalVars`：`TempStrength=1`、`GainEnergy=1`；文案：`打出时恢复 {GainEnergy:diff()} 点能量。/ 本回合中，每当你攻击后，获得 {TempStrength:diff()} 点临时力量，持续至反击阶段结束。`
- `OnPlay`：`await PlayerCmd.GainEnergy((decimal)gain, Owner); await PowerCmd.Apply<ManaBurstAuraPower>(..., perAttack, ...)`——0 费时真实加能量。
- `OnUpgrade`：lvl1 → `TempStrength.UpgradeValueBy(1)`；lvl≥2 → `GainEnergy.UpgradeValueBy(1)`。攻击触发（主动/反击逐击）、阶段末清除（`ManaBurstStrengthPower.ExpireAsync`）未改。

### 3.11.7 新增/修改文件（本轮）

新增：`src/Anim/NobleTheater.cs`；`assets/saber/atlas/{100100.atlas,100100.png,100100.spine-json}`（Atlas 新 29 段库）；`assets/saber/noble/{np.geom,materials.fate,100100_tex01.png,100100_tex02.png,Start_nf_tex.png,events.fate}`。修改：`src/Anim/SaberSpine.cs`、`src/Anim/ArtoriaAnimator.cs`、`src/Anim/ArtoriaClips.cs`、`src/Anim/ArtoriaAnim.cs`、`src/Cards/ManaBurstCard.cs`、`src/Patches/ArtoriaDeathPatch.cs`、`src/Testing/ArtoriaConsoleCmd.cs`、`README.md`、`Artoria.dll`。未改：`CounterPhase.cs`、`CounterPower.cs`、`ExcaliburCard.cs`（伤害/辉光/新牌/保护逻辑原样）、`InvisibleAirCard.cs` 等。

### 3.11.8 未解决/限制（本轮）

1. 附加宝具演出未移植：特写 cutin、卷轴字幕、BGM/语音、伤害数字、敌人受击、背景切换、黑屏淡出。舞台只有 np.geom 帧（含角色+法阵+光炮+最终光线）与 0–9.07s 的新 Atlas Actor；画面较参考模组朴素但核心“蓄力→举剑→释放→光炮→淡出收招”完整。
2. 新 Atlas 缺 `treasureArms5_a`（参考事件 10.16s 的释放动作）；10.16s 之后由 np.geom 网格呈现角色，不使用该缺失动作。
3. np.geom 渲染按 30fps 取整帧（未做参考模组的奇偶半帧 Tween 插值），光效为逐帧 30fps；舞台 Actor 初始 ready 若晚于第一帧，会按当前 show 跳到对应段落（p7 Fast 首次在 show=2.293 启动 2_a，画面不错位）。
4. 未移植 UnityCutin 等意味着 `Actor.Visible` 不包含 cutin 判断；9.07s 后 Actor 一律隐藏（与参考 Saber 行为一致）。
5. 新 Atlas 的 `attack_a03/attack_ex03/attack_b03/attack_q*/attack_ex02/ex04` 未作为反击段（原因见 3.11.3）；它们仍可手动播放但大位移动作在 ST2 单独立绘里会出框。
6. Fast 倍率来自 BaseLib `OrFast`（时间 ×0.3）；如游戏未来版本改该值，自动跟随。原版只缩短等待不加速 Spine，本模组为了让长动作完整播完选择真正设置 state.timeScale（3.333×）——这是对“继承 Fast 设置”的实现方式说明。
7. 测试仍为 ScenarioRunner（窗口 `artoria model`，Ironclad 开局替换角色）+ DebugOnly 命令；未重做真实新档完整 UI 流程/联机/宝具中真实死亡等（与前一轮同一边界）。

## 6.12 第二轮实测记录（2027-01-01）

环境：隔离测试实例窗口 800×450（渲染 2419×1361 截屏）、`ARTORIA_ANIM_TRACE=1`；日志 `ArtoriaTests\<name>.log` / `<name>.godot.log`。

| 场景 | 结论 |
|---|---|
| `p0_atlas_probe` / `p1_tune` | 新 Atlas 加载成功 `Saber animation library = Atlas (100100, 29 clips)`；`ATLAS-SHOT clip=wait track=0.833 now=wait`；1.9 倍偏大、0.5 倍偏小 → 定 1.3；截图 `atlas_shots/wait_00.png` |
| `p2_atlas_all`（窗口，113s，成功） | 实际预览全部 29 段：每段等间隔 6 帧（eye 1 帧）共 164 张到 `atlas_shots\`，合成 `atlas_sheets2\<clip>.png`（3×2 大格）。首跑一次 D3D12 device lost（环境偶发），重跑成功 |
| `p3_noble`（窗口 Normal，62s，成功） | 新宝具：`NOBLE-START lib=atlas +35290` → `NOBLE-THEATER speed=1` → Actor `wait02@0.469`、`treasureArms1_a@0.594`、`2_a@1.887`、`3_a@4.64`、`4_a@8.702` → `NOBLE-HITPOINT reached=True show=12.201`（+47625）→`onHit` →`NOBLE-COMPLETE reachedEnd=True show=17.514`（+54079）→`NOBLE-END completed=True`；整段墙钟 18.8s。9 辉光 → 每敌 18：TWIG_SLIME_S 10 死、LEAF_SLIME_S 11 死、TWIG_SLIME_M 26→8；能量 102→100；旧牌进 exhaust、手牌顶新 Excalibur(cost2,Exhaust,Retain)；结束 `noble=False,nobleActive=0,tokens.n=2`，Saber 回战斗左侧原位（np_19/20）。截图归档 `ArtoriaTests\noble_new_shots\20270101-021353-296-np_01.png`（起手举剑）、`…021354-188-np_02.png`（竖剑法阵）、`…021355-266-np_03.png`（蓄力）、`…021356-457-np_04.png`（金色爆发）、`…021359-786-np_07.png`（横剑+剑光）、`…021403-684-np_10.png`（光束）、`…021404-694-np_11.png`（白光）、`…021404-…`、`…021408-573-np_15.png` / `…021410-031-np_16.png`（Excalibur 中央光柱+光环）、`…021414-100-np_19.png`（回战斗，TWIG_SLIME_M 8/26） |
| `p4_combo3`（窗口 Normal，51s，成功） | 风王+：`COUNTER-START hits=3 duration=5.833`；`COUNTER-HIT hit=1 clip=attack_b reached=True` → 伤害 +36718（hp 40→38）；`hit=2 clip=attack_a reached=True` → +39607（38→36）；`hit=3 clip=attack_a02 reached=True` → +42024（36→34）；`COUNTER-END` 各段 ended=True、`GROUP-DONE delivered=3/3`、`PHASE-END` 无异常、能量/手牌不变。截图 `combo_new_shots\*-c3_*.png`，`c3_sheet_A/B.png`：三击姿态连续（无中间回待机），结束回原位 wait |
| `p5_combo4`（窗口 Normal，52s，成功） | 风王++：`hits=4 duration=8.3`，四段 clip attack_b/attack_a/attack_a02/attack_ex 均 reached=True，伤害 40→38→36→34→32，`GROUP-DONE delivered=4/4`，`PHASE-END` 正常 |
| `p6_attack_normal`（窗口，35s，成功） | `ATTACK-START attack_b +24868 → ATTACK-HIT reached=True +26392（墙钟 1524ms）→ ATTACK-END ended=True +28394（总 3526ms）`；伤害 6（敌人 HP 40→34，见 state） |
| `p6_attack_fast`（窗口 Fast，32s，成功） | 同场景：`+21908 → +22171（263ms）→ +22834（926ms）`；命中提前 5.8×、总时长 3.8× 快；reached=True 不丢命中；state 敌人 40→34 |
| `p7_noble_fast`（窗口 Fast，62s，成功） | `NOBLE-THEATER start speed=3.333`；Actor 2_a/3_a/4_a 按 show 2.293/5.583/9.703 切换；`NOBLE-HITPOINT reached=True show=12.203 +36157`（从 START +32345 计 3812ms vs Normal 12335ms）；`NOBLE-COMPLETE reachedEnd=True +38699`，总 6355ms vs Normal 18789ms；伤害/辉光/新牌/结束状态与 Normal 相同 |
| `p8_attack_instant`（窗口 Instant，32s，成功） | 无任何 ATTACK-START/HIT/END trace（跳过动画），敌人立即 40→34，能量 53→52 |
| `p9_noble_instant`（窗口 Instant，59s，成功） | `NOBLE-START visual=False` → `NOBLE-DAMAGE-NODE onHit (no theater)` +31192 → `NOBLE-END completed=False` +31253；godot.log 出现 `has won against encounter ENCOUNTER.SLIMES_WEAK`（宝具立即击杀并进入下一遭遇，之后 state 为新遭遇的满血敌人 energy=3，属场景在 Instant 下推进过快，不是丢伤害） |
| `t10_mana2`（headless，41s，成功） | 初始 energy 53；基础：desc「打出时恢复 1 点能量/获得 1 点临时力量」cost=0 → 打后 energy 54、AURA 1；`+`：desc 回能 1/力量 2 → energy 55、AURA 1→3；`++`：desc 回能 2/力量 2、cost 0 → energy 57、AURA 3→5；STRIKE（1 费）后 energy 56、STRENGTH 5、TEMP 5（+5=1+2+2 一次）；TWIN_STRIKE 两段后 STRENGTH/TEMP 10（只 +5 一次）；enemyattack + phaserun 后反伤正常、阶段末 AURA/STRENGTH/TEMP 清空 |
| `t5_wind`（headless，73s，成功） | 新连击序列下数值与旧版一致：1 击 40→38 hits1；风王+ 3 击 38→32 hits4；风王++ 4 击 32→24 hits8；两敌同阶段各 8（hits16）；DAMP 三组 → 第 4 组被拒（collected 7 不变、hits24）；力量+易伤下 3 击击杀（stoppedEarly=1、hits27） |
| `t2_phase_basic`（headless，36s，成功） | collected 4 / resolved 4 / hits 4；组上限、多段只 1 组等与旧版一致；最终 CALCIFIED 40→38（其余状态同旧日志） |

## 3.12 第三轮：战斗立绘朝向/放大、宝具画面核查、语音接入（2027-01-01）

> 触发：用户反馈①角色模型朝向反了（面向左，敌人在右）且过小，要求试 ×1.5；②Excalibur 演出中出现人物+金色光效，若是原动作自带则忽略；③`D:\AI\work\voice\` 里的语音要配置到攻击/受击/反击/宝具/技能等事件。本轮未改任何卡牌数值、伤害公式、辉光/新牌逻辑、命中时点、反击阶段流程与战场判定。

### 3.12.1 战斗立绘朝向与缩放（`src/Anim/SaberSpine.cs`）

- 现象确认：上一轮截图 `np_03`（现 `round3_shots/…-vp_00_idle.png` 为修复后）里立绘在左下、剑尖朝左而史莱姆在右；新 Atlas 骨架在转换后的坐标系里面朝 −X。旧库（文件缺失回退）保持原样。
- `SaberSpine.FacingX`：新 Atlas = −1，旧库回退 = +1；`SpriteScaleVector = (SpriteScale × FacingX, SpriteScale)`；`Attach` 里 `actor.Scale = SpriteScaleVector`（`Scale.X` 取负 = 水平镜像）。
- `AtlasSpriteScale`：1.3 → **1.95**（1.3 × 1.5）。
- 镜像后角色身体相对节点原点左移，`HomePosition` X 由 −20 调到 **+36**（Y 仍 −30），窗口实测脚仍落在血条上方居中（vp_00_idle / vp_07_after_attack）。前冲 `BeginLunge`、`CancelLunge`、死亡补间仍以 `SaberSpine.HomePosition` 为锚点；死亡补间 rotation 78° 对镜像后的朝右角色是向前（右）倒下（vp_11_dead）。
- 只改战斗立绘；宝具舞台 `NobleTheater` 的 Actor/网格仍按原版演出数据自带镜像（`_stage.Scale=(-k,k)`、`Actor.Scale=(-s,s)`），不做二次翻转。

### 3.12.2 Excalibur 演出中“人物+金色特效”核查：原动作自带，不修

- 用户附图对应本轮截图 `ArtoriaTests\round3_shots\…-vn_05.png`（宝具 play 后约 8.5s、`show≈8.5`）：右下角回身举剑人物 = `NobleTheater` 的 Spine Actor（时间线在 8.7s 前为 `treasureArms3_a`，蓄力保持姿态）；背景里的金色光点、火焰法阵、悬浮光剑 = np.geom 原始网格逐帧绘制。
- 证据 1（原始数据）：参考模组（`D:\AI\work\3858259764`，未修改）`assets/saber/mesh/np.geom` 解码：30fps × 526 帧；第 0–44 帧几乎无部件，**第 45 帧（1.5s）起每帧已有 14 个部件**，含材质 8（`Start_nf_tex_add` 加法粒子，v100/200/600）、材质 3（`100100_tex002_add` 叠加光效）、材质 6（`100100_tex001_add`）；此后一直存在到 17s。复现脚本 `research\_geomstat.py`（`research\python313\python.exe -B -X utf8 research\_geomstat.py`）。本模组 `NobleTheater.Decode/Render/ApplyFrame` 只是按原始部件的材质/UV/顶点色/索引忠实绘制，没有额外叠加金粒、火焰或光剑。
- 证据 2（原版逻辑）：参考模组 `research\decomp\FateSkins\FateSkinsRuntime.decompiled.cs` 的 `UnityMeshStage.Render`（约 15633 行）：`Actor.Visible = !flag2 && num10 > 0f && (!saber || !(time >= 9.0699997))` —— 原版 Saber 宝具在 9.07s 之前就是 Actor（人物）与 np.geom 网格特效同屏，9.07s 起隐藏 Actor 由网格接管。本模组 `NobleTheater.Render` 的 `visible = _frame.F > 0f && _frame.Z > 0f && time < ActorHideTime(9.0667)` 与之一致，9.07s 后不存在第二个重复人物。
- 结论：该画面是原始宝具序列（events.fate + np.geom）本来就存在的演出，不是重复人物或多余特效；按用户要求忽略、不修复。本轮未改宝具计时/帧渲染/材质（vp2 实测：`NOBLE-START` → `NOBLE-HITPOINT show=12.211` → onHit → `NOBLE-COMPLETE show=17.506`，Normal 墙钟约 18.8s；vn_15 已是战后“搜刮!”画面，立绘回到新朝向）。

### 3.12.3 语音系统（新增 `src/Audio/ArtoriaVoice.cs`、`src/Patches/ArtoriaCombatVoicePatch.cs`、`assets/saber/voice/`）

- 资源：`D:\AI\work\voice\` 的 47 个 mp3 原样复制到 `assets/saber/voice/`（保留真实文件名 `002di_*.mp3`、`SV2_0_*.mp3`，合计约 3.0MB）+ 可编辑配置 `assets/saber/voice/voice.json`（随 assets 部署到各 mods 目录）。
- 配置字段：`enabled`（总开关）、`volumeDb`（额外增益 dB，0=原音量）、`bus`（默认 `SFX`，跟随游戏音效音量；总线不存在时回退 `Master`）、`interrupt`（默认 true：新语音打断旧语音；false：不打断正在播的）、`categories`（事件 → 候选 mp3 列表）。`_说明`/`unused` 为说明用途被忽略；允许 `//` 注释与尾逗号。
- 默认映射（8 个事件类别、35 条命中；其余 12 条放在 `unused` 供自行挪动）：

| 事件类别 | 触发点（代码） | 默认语音文件 |
|---|---|---|
| attack | `PerformAttackAsync` 有视觉且非 Instant 时（普通打击 / 风王铁槌 / 反击阶段重击）；Animator fallback 的 `TryDefaultAttack` / `ConsumeHeavyAttack` | 002di_at1..3、SV2_0_攻击4..7（7 条） |
| counter | `PerformCounterAsync` 开始（1/3/4 连击整组只播一次） | 002di_exat、002di_exat_old、SV2_0_Extra2..4（5 条） |
| hit | `NotifyExternalTrigger` 的 `trigger=="Hit"` 且非宝具期间 | 002di_da1..2（2 条） |
| skill | `PlaySpell` / `PlaySpell02`（骑士的迎击、魔力放出、直觉、骑士的挑战、反击架势、风王结界、王之守护、不动如山、防御等，宝具期间不播） | 002di_sk1..2、SV2_0_技能1..6（8 条） |
| noble | `PlayNobleAtlasAsync` 有视觉时（新 Atlas 演出开始）；旧库回退分支同样播 | 002di_np、SV2_0_宝具2..3（3 条） |
| death | `NotifyExternalTrigger` 的 `trigger=="Dead"` | 002di_de1..2（2 条） |
| battle_start | `SaberSpine.Attach` 首次创建立绘节点（每场战斗开始一次） | 002di_btst1..2、SV2_0_开始3..4（4 条） |
| victory | Harmony Postfix `Hook.AfterCombatVictory`（`ArtoriaCombatVoicePatch` 单独 try/catch 安装；本局有 Artoria 玩家才播；失败路径不播） | 002di_btf1..2、SV2_0_胜利3..4（4 条） |

- 未接入（保留在 `unused`）：选攻击牌（002di_atse1..3）、选宝具牌/宝具卡（002di_npse、SV2_0_宝具卡2..3）、灵基再临（002di_asc1..4）、升级（002di_lvup）、召唤（002di_sum）——模组在这些时机没有对应事件或不在战斗内。想启用时把文件名挪到上面任意类别即可。
- 播放实现：`ArtoriaVoice.Play(category)` → 读/热更新 voice.json（按修改时间）→ 过滤存在的文件 → 同类别 300ms 去抖 → 随机抽一条且不与上次相同 → `AudioStreamMP3.LoadFromFile(绝对路径)` 解码并按文件名缓存 → 在 `SceneTree.Root` 下建 `AudioStreamPlayer{Stream,Bus,VolumeDb,ProcessMode=Always}` → `Play()`；`Finished` 时释放节点；新语音默认 `Stop()` 并替换上一条。所有异常内部吞掉，只在 `ARTORIA_ANIM_TRACE=1` 时写 `VOICE play ...`/`VOICE-FAIL ...` 日志，绝不影响战斗结算。
- 纯表现层：语音调用只是各驱动入口加一行 `ArtoriaVoice.Play(...)`；不改命中/伤害/能量/辉光。Instant 模式攻击/反击/宝具不播语音（动画被跳过）；headless（无视觉节点）不播攻击/反击/宝具语音。

### 3.12.4 调试命令（DebugOnly，`artoria` 控制台）

- `artoria voice` / `artoria voice info`：打印配置状态与各类别可用文件数（`VOICE enabled=True volumeDb=0 bus=SFX interrupt=True dir=... attack=7/7 ...`）。
- `artoria voice <category>`：直接播放该类别的随机一条（attack / counter / hit / skill / noble / death / battle_start / victory）。
- `artoria dismiss`：隔离测试实例在 Steam 客户端未运行时会弹出游戏内 Steam 错误框（`NGenericPopup`，遮住截图）；仅当 `NModalContainer.Instance.OpenModal` 是 NErrorPopup/NGenericPopup 时 `Clear()`。只服务测试截图，正常游戏不会出现该弹窗，不改游戏逻辑。

### 3.12.5 新增/修改文件（本轮）

新增：`src/Audio/ArtoriaVoice.cs`、`src/Patches/ArtoriaCombatVoicePatch.cs`、`assets/saber/voice/*.mp3`（47 个）、`assets/saber/voice/voice.json`。修改：`src/Anim/SaberSpine.cs`（FacingX / SpriteScaleVector / AtlasSpriteScale=1.95 / HomePosition=(36,-30) / Attach 缩放 + battle_start 语音）、`src/Anim/ArtoriaAnim.cs`（语音触发：PlaySpell、PlaySpell02、PerformAttackAsync、PerformCounterAsync、PlayNobleAtlasAsync、旧库宝具分支、NotifyExternalTrigger 的 Dead/Hit、fallback 攻击）、`src/ModEntry.cs`（安装胜利语音补丁）、`src/Testing/ArtoriaConsoleCmd.cs`（voice / dismiss 子命令）、`README.md`、`Artoria.dll`。未改：`CounterPhase.cs`、`CounterPower.cs`、`ExcaliburCard.cs`、`NobleTheater.cs`、`ArtoriaClips.cs`、`ManaBurstCard.cs` 等战斗/演出数值与计时逻辑。

### 3.12.6 未解决/限制（本轮）

1. 语音只接了上面 8 类；灵基再临/升级/召唤/选牌语音未接（无对应事件或不在战斗内），已随资源保留在 voice 目录并列入 voice.json 的 `unused`。
2. 已解码音频流按文件名缓存：替换同名 mp3 内容需重启游戏；修改 voice.json（增删文件名/开关/音量/总线/interrupt）下次触发即生效，无需重启。
3. 音频经 SFX 总线跟随游戏音效音量（或改 bus），没有独立于游戏音量设置的语音滑块；`volumeDb` 可额外增减。
4. 测试为隔离实例窗口（800×450，渲染截图 2419×1361）+ DebugOnly `artoria model`；Steam 未运行时场景开头需 `artoria dismiss` 清掉测试环境弹窗后再截图。未在真实 Steam 在线环境用真实新档完整游玩验证语音听感/音量。
5. 放大到 1.95 后近身攻击/反击时立绘与敌人（如邪教徒）重叠更多；站距 `LungeStandOffPx=165` 未改（vp3 vc_03）。若觉得过大，把 `SaberSpine.AtlasSpriteScale` 调回 1.3 即可。

## 6.13 第三轮实测记录（2027-01-01）

最终构建：`Artoria.dll` 174,592 字节，SHA-256 `A772CECA25E6AE172120933A1D8B1B7675B5DAF667FDD2CA25C657793EC7B52B`；编译 0 错误（仅原有 MSB3539 警告）。成品 / 真实游戏 mods / 独立实例 / 隔离实例四处 DLL 同哈希，`assets/saber/voice` 47 个 mp3 + voice.json 四处齐全（真实 mods 与独立实例随后同步；隔离实例每次运行自动同步）。截图归档 `ArtoriaTests\round3_shots\`（39 张），日志 `ArtoriaTests\vp*.log`、`vp*.godot.log`、`t2_phase_basic.*`、`t5_wind.*`。

| 场景 | 结论 |
|---|---|
| `vp1_pose_voice`（窗口 Normal，47s，成功，最终构建） | `ARTORIA_DISMISS cleared=NGenericPopup` 清掉测试环境弹窗；`artoria voice` → `enabled=True volumeDb=0 bus=SFX interrupt=True … attack=7/7 counter=5/5 hit=2/2 skill=8/8 noble=3/3 death=2/2 battle_start=4/4 victory=4/4`。语音命中：`battle_start 002di_btst2.mp3 len=2.02s`、`attack SV2_0_攻击5.mp3 len=1.07s`、`skill SV2_0_技能5.mp3 len=1.51s`、`hit 002di_da2.mp3 len=0.65s`、`death 002di_de2.mp3 len=2.44s`。截图 vp_00_idle：立绘面向右、放大 1.95、脚落血条上方居中；vp_03_attack：向右侧史莱姆前冲命中 6 点；vp_11_dead：向前（右）倒下。 |
| `vp2_noble_voice`（窗口 Normal，72s，成功） | 先打 3 张技能牌（骑士的迎击/魔力放出/王之守护）累计 9 辉光并触发 3 次 `skill` 语音；`artoria kill 0`×2 留 11 HP 敌人。`play ARTORIA-EXCALIBUR_CARD` → `NOBLE-START visual=True token=1 lib=atlas` → `VOICE noble SV2_0_宝具3.mp3 len=10.6s` → `NOBLE-HITPOINT reached=True show=12.211` → `onHit`（击杀最后敌人）→ `NOBLE-COMPLETE reachedEnd=True show=17.506` → `VOICE victory 002di_btf2.mp3 len=1.93s`（`Hook.AfterCombatVictory` 补丁生效）。截图 vn_05 与用户附图一致 = 原始金粒/火焰/悬浮光剑 + 回身举剑 Actor；vn_10/vn_11 为光束/光环；vn_15 为战后“搜刮!”奖励画面、立绘回到新朝向。 |
| `vp3_counter_voice`（窗口 Normal，47s，成功） | 风王结界+ → 骑士的迎击 → `enemyattack 5 0 1`（触发 `hit 002di_da2.mp3`）→ `artoria phaserunbg`：`VOICE counter SV2_0_Extra4.mp3 len=2.44s` 紧接 `COUNTER-START hits=3 duration=5.833`；三段 `attack_b`/`attack_a`/`attack_a02` 全部 `reached=True runLive=True`，`COUNTER-END ended=True`；伤害 40→38→36→34；vc_03 立绘前冲至邪教徒前、面朝右。 |
| `t2_phase_basic`（headless Fast，32s，成功，最终构建） | Scenario completed successfully，0 ERROR/Exception；collected 4 / resolved 4 / hits 4 与上一轮一致；语音改动不影响战斗结算。 |
| `t5_wind`（headless Fast，67s，成功，最终构建） | Scenario completed successfully，0 ERROR/Exception；风王 1/3/4 击、上限 3 组、击杀停止等数值链路与上一轮一致。 |

### 6.13.1 后续部署约定（用户 2027-01-01 03:43）

> 用户明确：后续只在独立实例（`D:\AI\work\ArtoriaStandalone\game\mods\Artoria`）、隔离测试实例（`D:\AI\work\ArtoriaTests\isolated\game\mods\Artoria`）实验，以及向 GitHub 部署；**成品目录与真实游戏 mods 不再部署**，除非用户特别要求。

- 后续改动流程：构建（仓库根 `Artoria.dll` 为编译输出）→ 同步独立实例 → `run-artoria-scenario.ps1` 自动同步隔离测试实例并实机验证 → 更新 README/交接文档 → `git add -A && git commit && git push origin main`。
- 不再复制到真实游戏 `D:\App\Steam\steamapps\common\Slay the Spire 2\mods\Artoria`，也不再以成品目录为部署目标。上表 6.13 的“四处同哈希”是 2027-01-01 第三轮当时的历史部署记录；真实游戏 mods 目前停在第三轮 `A772CECA…`，后续不会自动跟进。

---

## 3.13 第四轮：卡牌稀有度调整、三张新卡、阿瓦隆 · 理想乡重做（2027-01-01）

依据用户 2027-01-01「下一轮更新任务」实现：修复现有卡牌稀有度分布；新增「守势的余波」「破绽追击」「永恒的卡美洛」；重做特殊遗物「阿瓦隆 · 理想乡」（持久化能量 + 逐段紧急护盾 + 能量复活 + 篝火恢复）；只部署独立实例与隔离测试实例并推送 GitHub（成品目录、真实游戏 mods 不部署）。**旧章节里对稀有度的描述（例如「罕见」）是当时的历史记录，实际稀有度以 3.13.1 为准；旧卡除稀有度外未改名称、费用、类型、数值、强化、关键词与动画。**

### 3.13.1 卡牌稀有度（运行时实际值，已核对显示材质）

| 稀有度 | 卡牌 | CardModel.BannerMaterialPath（卡面横幅显示材质） |
|---|---|---|
| Basic | 打击、防御 | card_banner_common_mat.tres（原版基础卡默认，无稀有度横幅） |
| Common | 直感、不动如山 | card_banner_common_mat.tres（普通） |
| Uncommon | 骑士王的迎击、王之守护、魔力放出、骑士的挑战、反击架势、破绽追击 | card_banner_uncommon_mat.tres（罕见） |
| Rare | 风王结界、守势的余波、永恒的卡美洛 | card_banner_rare_mat.tres（金色） |
| Token | 风王铁槌、Excalibur | card_banner_common_mat.tres（Token 原版默认显示，不参与稀有度横幅） |

- 本轮改动：`InstinctCard`/`UnmovingCard` Uncommon→Common；`InvisibleAirCard` Uncommon→Rare；`StrikeAirCard` Uncommon→Token（Excalibur 保持 Token）。新卡：守势的余波 Rare、破绽追击 Uncommon、永恒的卡美洛 Rare。
- 核实过的来源：本版本 `CardRarity` 枚举为 None=0, Basic=1, Common=2, Uncommon=3, Rare=4, Ancient=5, Event=6, Token=7, Status=8, Curse=9, Quest=10；BaseLib `CustomCardModel` 构造直接 `: base(baseCost, type, rarity, target)` 传给原生 `CardModel`（`Rarity` 只读、由构造赋值，克隆/升级保留），无额外覆盖；卡池 `ArtoriaCardPool` 通过 `[Pool(typeof(ArtoriaCardPool))]` 自动汇总全部 `ArtoriaCard` 子类（`GenerateAllCards()` 为空 + `ModHelper` 注册模型）。
- 显示层：`CardModel.BannerMaterialPath` 只由 `Rarity` 决定（Uncommon/Rare 有专用材质，其余回落 common），手牌/牌组/奖励/商店共用同一 `CardModel`/NCard 渲染。窗口 1600×900 实机截图 `ArtoriaTests/round4_shots/753-r4_av_3of5_hand.png`：手牌中守势的余波、永恒的卡美洛为金色 Rare 卡框，破绽追击为 Uncommon 框，直感（Common）、风王铁槌（Token）与基础打击/防御为原有普通框。
- 奖励/卡池：`artoria rarity` 用 `CardFactory.CreateForReward`（`CardRarityOddsType.RegularEncounter`，自建 `Rng` 种子，100 轮×3 张 = 300 张）→ Common 155 / Uncommon 128 / Rare 17，Basic 0 / Token 0。原版稀有度环 Common→Uncommon→Rare→Common，Token/Basic 不在环上，故正常战斗奖励/商店随机不会给 Token；`CreateCard<StrikeAirCard>` 与 `CreateCard<ExcaliburCard>` 仍正常返回 Token 卡（风王立即可生成路径不变）。

### 3.13.2 三张新卡（文案严格按需求，游戏内文案见 `r4_texts.log`）

**守势的余波**（`CounterAftermathCard`，Skill，1 费，Rare，Self，不消耗；ArtKey=entrench）
- 基础：「在本回合结束后的反击阶段中，每完成一组反击，获得 1 点敏捷，最多触发 3 次。」
- +：正文同基础；额外获得原生「保留」关键词（`AddKeyword(CardKeyword.Retain)`，不写进描述正文，游戏自动在卡面/升级预览追加「保留」）。
- ++：「在本回合结束后的反击阶段中，每完成一组反击，获得 1 点敏捷，最多触发 5 次。」（保留仍在）
- 机制：`CounterAftermathState`（独立战斗内状态，不显示为 Power）：`OnPlay` → `AddQuota(MaxTriggers)`（基础/+ 3、++ 5），多次打出累加。`CounterPhase.ResolveRequestAsync` 在 `await ArtoriaAnim.PerformCounterAsync(...)` 整组回调全部结束后，才按本组各击 `CreatureCmd.Damage` 返回的 `DamageResult.UnblockedDamage` 之和判定：>0 才调用 `CounterAftermathState.NotifyGroupCompletedAsync(ctx, owner)` 一次 → 额度>0 则额度-1 并 `PowerCmd.Apply<DexterityPower>(ctx, owner, 1m, owner, null)`（原版敏捷，永久持续本场战斗）。一组 1/3/4 击只通知一次；多张余波只增加额度，不改变「每组只通知一次」；完全被格挡（未格挡伤害 0）、无目标、无核心、非正伤害不通知；`CounterPhase.RunIfNeededAsync` 的 finally 调用 `CounterAftermathState.ClearQuota(owner)` 清除本次阶段未用完的额度，不延续到下一轮。
- 强化：+ `AddKeyword(Retain)`；++ `DynamicVars["MaxTriggers"].UpgradeValueBy(2)`（3→5）。卡面 `{MaxTriggers:diff()}` 随当前等级渲染（+ 预览 ++ 时高亮 5）。

**破绽追击**（`OpportunityPursuitCard`，Attack，1 费，Uncommon，AnyEnemy，不消耗；ArtKey=pommel_strike）
- 基础：「造成 7 点伤害。若目标在上一个反击阶段中受到过你的反击伤害，则额外造成 7 点伤害，并施加 1 层易伤。」
- +：「造成 9 点伤害。若目标在上一个反击阶段中受到过你的反击伤害，则额外造成 7 点伤害，并施加 1 层易伤。」
- ++：「造成 9 点伤害。若目标在上一个反击阶段中受到过你的反击伤害，则额外造成 9 点伤害，并施加 2 层易伤。」
- DynamicVars：Damage（7/9/9）、BonusDamage（7/7/9）、Vulnerable（1/1/2）；+ 只升 Damage +2，++ 升 BonusDamage +2、Vulnerable +1。
- 反击目标历史（`CounterPhase.PhaseState.LastCounterTargets`，引用相等 HashSet，战斗内数据）：`ResolveRequestAsync` 每组整组结算后，仅当本组实际造成未格挡生命伤害时，把 `ResolveTarget` 选出的最终实际目标 `target` 加入 `CurrentCounterTargets`（有效集火时是集火目标，而不是最初触发反击的攻击者；全部被格挡的组不计入）；`ResolveStanceFinishAsync` 的架势 ++ 终结全体伤害不经过这段逻辑、不记录。`RunIfNeededAsync` 的 finally 把 `LastCounterTargets = currentTargets` 整体替换（本次阶段无有效反击 → 空集，旧记录被清空；新战斗新 Creature/PhaseState → 空）。`WasTargetHitInLastCounterPhase(owner, target)` 读取。
- 打出：`OnPlay` 先读一次 `exposed`，伤害 = 基础 +（exposed ? 条件额外 : 0）合并成**一次** `DamageCmd.Attack(damage).FromCard(this, cardPlay).WithNoAttackerAnim().Targeting(target).Execute(ctx)`，位于 `ArtoriaAnim.PerformAttackAsync(...)` 命中帧 onHit 内（正常力量/易伤修正）；onHit 内伤害结算后若 `exposed && 目标存活` → `PowerCmd.Apply<VulnerablePower>(ctx, target, vulnerable, me, this)`；未命中只造成基础伤害、不施加易伤；不拆第二次 AttackCommand。

**永恒的卡美洛**（`EternalCamelotCard`，Power，基础 3 费 / + 2 费 / ++ 2 费，Rare，Self，不消耗；ArtKey=barricade）
- 基础：「本场战斗中，你的格挡不会在回合结束时清除。\n\n敌方回合结束时，若你仍有至少 1 点格挡，获得 1 点敏捷。」
- +：正文不变，费用 3→2（`EnergyCost.UpgradeBy(-1)`）。
- ++：正文同基础，再追加「\n\n打出时，额外获得 9 点格挡。」（仅 `CurrentUpgradeLevel>=2` 时由 `LevelNote` 追加，基础/+ 不显示）。
- `OnPlay`：`ArtoriaAnim.PlaySpell02`；若无 `BarricadePower` 则 `PowerCmd.Apply<BarricadePower>(ctx, me, 1m, me, this)`（复用原版壁垒 `ShouldClearBlock`，不建第二套保留逻辑）；若无 `EternalCamelotPower` 则 `PowerCmd.Apply<EternalCamelotPower>(ctx, me, 1m, me, this)`；仅 ++ 时 `CreatureCmd.GainBlock(me, DynamicVars["ExtraBlock"].BaseValue=9m, ValueProp.Move, cardPlay, false)`（正常卡牌格挡，吃原版格挡修正）。
- `EternalCamelotPower`（`StackType.Single`）：只在 `AfterSideTurnEnd(side==Enemy)` 处理（玩家回合结束直接返回、不消耗机会）；`AfterSideTurnStart(side==Enemy)` 置 `_readyToCheck=true`；处理时 `_readyToCheck` 为 false 直接返回，否则先置 false，再 `await CounterPhase.RunIfNeededAsync(choiceContext, Owner)`，然后 `Owner.IsAlive && Owner.CombatState!=null && Owner.Block>=1` → `PowerCmd.Apply<DexterityPower>(ctx, Owner, 1m, Owner, null)`。每个敌方回合最多一次（Hook 重复进入也跳过），Power Single + 卡牌侧已存在不再 Apply → 多张卡/多个 Power 并发都不重复。敏捷原版战斗内 Power，持续本场战斗。

### 3.13.3 新增 Power / 状态与统一反击阶段的调用关系

- `CounterAftermathState`（每角色 WeakTable 实例）：`AddQuota` 由卡牌 OnPlay 调用；`NotifyGroupCompletedAsync` **只由 `CounterPhase.ResolveRequestAsync` 在整组 `ArtoriaAnim.PerformCounterAsync` 完成后**调用（每组一次，且该组未格挡伤害总和 > 0）；`ClearQuota` 只在 `CounterPhase.RunIfNeededAsync` 的 finally 调用（阶段结束，包括异常）。
- `EternalCamelotPower.AfterSideTurnEnd(Enemy)`：调用 `CounterPhase.RunIfNeededAsync` 后必须拿到「阶段已完成」的结果。`CounterPhase.PhaseState` 新增 `PhaseCompletion`（`TaskCompletionSource<bool>`，`RunContinuationsAsynchronously`）；当别的 Power 已进入阶段（`Running=true`），后到的 `RunIfNeededAsync` 会 `await PhaseCompletion.Task` 等同一阶段彻底结束后再返回；阶段 finally 顺序为：`CleanupAsync` → `LastCounterTargets = currentTargets` → `CurrentCounterTargets` 置空 → `CounterAftermathState.ClearQuota` → `CompletedThisEnemyTurn = true` → `Running = false` → `PhaseCompletion.TrySetResult(true)`。阶段内部不调用 `RunIfNeededAsync`，不存在自等待。
- 未改动：`CollectFromAttackAsync` 的请求收集/队列顺序/目标选择/每敌每回合 3 组上限；每组 1/3/4 击独立 `CreatureCmd.Damage`；魔力放出每击后 `NotifyAttackCompleted`；`ResolveStanceFinishAsync` 架势 ++ 终结；`CleanupAsync` 清理项；`SaberSpine`/`ArtoriaAnim` 动画与命中同步。

### 3.13.4 阿瓦隆 · 理想乡 重做（`AvalonRelic.cs`）

- 移除：战斗开始 `BarricadePower`；旧 `ReviveReady` 冷却布尔（不再使用/不再定义；旧存档里的 `AvalonRelic_ReviveReady` 字段被忽略无害）。稀有度仍为 `RelicRarity.Rare`。
- 能量（`SavedSpireField<AvalonRelic,int>`，名 `AvalonEnergy`，存档键 `AvalonRelic_AvalonEnergy`，随 `SerializableRelic.Props` 跨战斗/房间/存档持久化）：默认 `() => 3`（新获得即 3/5；旧存档缺该字段时 Import 找不到 → 保持默认 3）；上限 5（`TryRestoreEnergy` 钳制，`CurrentEnergy` 读取时也钳制 0..5）；`TrySpendEnergy(n)` 不足返回 false、不扣、不产生负数；能量只在以下时机变化：护盾 -1、复活 -2、篝火 +1（上限 5）。
- 每场战斗标记：`EnsureCombat` 以 `Creature.CombatState` 引用为 token 自动重置 `_revivedThisCombat/_pendingRevive/_shieldUsedThisCombat/_lethalHitFromEnemy`（`BeforeCombatStart` 也显式清一次）；**能量不在战斗开始重置**。
- 逐段紧急护盾：`AfterDamageReceived`（每次 `CreatureCmd.Damage` 逐段结算之后；`AttackCommand` 的每一段都是一次独立 `CreatureCmd.Damage` 调用）：`target==Owner.Creature && CombatManager.Instance.IsInProgress && result.UnblockedDamage>0 && 敌方来源（dealer!=null && dealer!=me && dealer.Side!=me.Side）` → `TryTriggerEmergencyShieldAsync`：本场未触发过、自己存活、`CurrentEnergy>=1` → 先置 `_shieldUsedThisCombat=true`、`TrySpendEnergy(1)`、`Flash()`、`CreatureCmd.GainBlock(me, 12m, ValueProp.Unpowered, null, false)`（原版遗物给格挡的正常做法，不额外吃敏捷；走正常格挡判定）。完全格挡（UnblockedDamage=0）、自伤/自身消耗、无来源、战斗外都不触发；同一场后续攻击不再触发；下一场新 CombatState 重置标记 → 重新获得一次机会。
- 致命伤害与护盾顺序：`AfterDamageReceived` 对已死目标不调用；`AfterDamageGiven` 一定在 `Kill`/`ShouldDie` 之前调用（即使 WasTargetKilled）→ 记录 `_lethalHitFromEnemy = WasTargetKilled && 敌方来源 && UnblockedDamage>0`。`ShouldDie`：仅战斗中、本场未复活、`CurrentEnergy>=2` → `TrySpendEnergy(2)`、`_revivedThisCombat=true`、`_pendingRevive=true`、返回 false；不足 2 直接返回 true（正常死亡，不触发护盾）。`AfterPreventingDeath`（每次成功阻止死亡只调用一次）：`CreatureCmd.Heal(creature, max(1, floor(MaxHp*0.25)), true)` + `PowerCmd.Apply<DexterityPower>(…,2m,creature,null)`；随后若 `_lethalHitFromEnemy`（清标记）→ 再 `TryTriggerEmergencyShieldAsync`（能量≥1 才再 -1 并 +12 护盾；能量恰为 2 时复活后为 0 → 不触发护盾）。
- 篝火恢复与去重：`AfterRoomEntered(AbstractRoom room)`：`room is RestSiteRoom` → `_activeRestSite = room`（新访问）；离开进入非篝火房间时 → `RestoreForRestSite(finished)`（兜底：选了休息/锻造之外的选项或直接跳过，本次访问正常完成也恢复一次）。`AfterRestSiteHeal(player, isMimicked)`（仅 `!isMimicked && player==Owner`，事件模仿不恢复）与 `AfterRestSiteSmith(player)` → `RestoreForCurrentRestSite()`（`Owner.RunState.CurrentRoom as RestSiteRoom`，回退 `_activeRestSite`）→ `RestoreForRestSite(room)`。**去重唯一标识 = 当前 `RestSiteRoom` 实例**（`_restoredRestSites` HashSet，进程内，不是永久布尔）：首次恢复后加入集合，之后同一房间实例的第二次锻造（`FarAvalonSmithOption.OnSelect` 连续两次 `Hook.AfterRestSiteSmith`）、休息钩子、离开兜底全部跳过；新篝火是新实例 → 正常恢复。满 5 时 `TryRestoreEnergy` 不增加但仍标记该房间已处理，本次访问不再尝试。`FarAvalonSmithOption` 原有两次升级流程未改动。
- 显示：
  - `ShowCounter => true`、`DisplayAmount => CurrentEnergy`（原版 `NRelicInventoryHolder.RefreshAmount` 在 `ShowCounter && RunManager.IsInProgress` 时显示）。
  - `ArtoriaRelicCounterPatch`（Harmony Postfix `NRelicInventoryHolder.RefreshAmount`）：仅当 `_relic.Model is AvalonRelic` 时把 `_amountLabel` 文本设为 `DisplayCounterText = "当前能量/5"`（例如 `3/5`），完全复用原版计数入口/刷新时机（原版 `DisplayAmount` 是 int，只能显示纯数字，无法显示 `/5`，故在显示层补这一个格式化点）。每次能量变化 `SyncEnergyDescription()` 更新 `DynamicVars["Energy"]` 并 `InvokeDisplayAmountChanged()` → 原版 `OnDisplayAmountChanged` → `RefreshAmount` → 补丁立即写新文本；窗口截图 `3/5 → 1/5 → 5/5 → 3/5` 已验证。
  - 遗物动态描述末尾追加「当前能量：{Energy}/{MaxEnergy}」（正文三段严格按需求）。`ArtoriaRelicDescriptionPatch`（Harmony Postfix `RelicModel.get_DynamicDescription`）用 `CurrentEnergy` 覆盖 `__result` 的 `{Energy}`：读档后第一次读取描述就直接是真实持久化能量（修复前 `ARTORIA_AVALON_SAVE reloaded_desc` 显示旧 3/5；修复后显示 2/5）。
- 文案（与需求一致，标题「阿瓦隆 · 理想乡」）：见本地化 `Localization` 与 `r4_smoke.log` 的 `RELIC[ARTORIA-AVALON_RELIC]`：三段正文按需求原文 + 末尾「当前能量：3/5」。Power「永恒的卡美洛」（`ARTORIA-ETERNAL_CAMELOT_POWER`）悬浮文本与卡面基础文本一致（本任务未单给 Power 文案，沿用卡面基础效果描述）。

### 3.13.5 新增/修改文件（本轮）

- 新增：`src/Cards/CounterAftermathCard.cs`、`src/Cards/OpportunityPursuitCard.cs`、`src/Cards/EternalCamelotCard.cs`、`src/Powers/CounterAftermathState.cs`、`src/Powers/EternalCamelotPower.cs`、`src/Patches/ArtoriaRelicCounterPatch.cs`、`src/Patches/ArtoriaRelicDescriptionPatch.cs`。
- 修改：`src/Powers/CounterPhase.cs`、`src/Relics/AvalonRelic.cs`（重写）、`src/Cards/InstinctCard.cs`、`src/Cards/UnmovingCard.cs`、`src/Cards/InvisibleAirCard.cs`、`src/Cards/StrikeAirCard.cs`（后四张仅稀有度与注释）、`src/Testing/ArtoriaConsoleCmd.cs`（新命令/状态）。`src/ModEntry.cs` 未改（PatchAll 自动加载两个新补丁）。
- 调试命令（DebugOnly，`artoria …`）：新增 `rarity`（卡池稀有度/材质/奖励抽样/CreateCard）、`avalon [set <n>|save|legacy]`、`restenter`/`restleave`（模拟篝火房间实例进入/离开，仅调用阿瓦隆的 `AfterRoomEntered`）、`sideend <enemy|player>`、`sidestart <enemy|player>`（直接调用原版 `Hook.AfterSideTurnEnd/AfterSideTurnStart`）、`selfhit <dmg>`（非敌方来源自伤）、`enemyblock <enemyIdx> <amount>`（给敌人格挡）；`revive` 改为输出能量/显示/标记；`state` 增加 `avalon_energy=…`、`avalon_display=…`、`avalon_shieldUsed=`、`avalon_revived=`，`phase={…,lastTargets=[…],aftermathQuota=…}`；`desc` 增加 `rarity=`/`kw=`；`texts` 增加 `EternalCamelotPower` canonical。测试脚本 `D:\AI\work\tools\run-artoria-scenario.ps1` 增加可选 `-Resolution` 参数（默认仍 800x450）。

### 3.13.6 本轮限制 / 待人工确认

- 篝火恢复/双锻造去重：通过 `artoria restenter`（Push 一个新 `RestSiteRoom` 到当前房间栈 + 调遗物 `AfterRoomEntered`）、真实 `Hook.AfterRestSiteSmith/AfterRestSiteHeal`、`artoria restleave`（Pop + 通知遗物）验证；未在真实篝火界面点完整两次选牌（UI 选牌需要人工）。`FarAvalonSmithOption.OnSelect` 本身保持原样（两次 `CardSelectCmd.FromDeckForUpgrade` → `CardCmd.Upgrade` → 两次 `Hook.AfterRestSiteSmith`）；从代码上每次都会命中同一房间实例去重。若在篝火界面读档后**不选择任何选项**直接跳过离开：进程内 `_activeRestSite` 丢失，离开兜底不会恢复；选休息/锻造/其后由 `CurrentRoom` 恢复，读档后经其它选项离开的兜底恢复是已知边界。
- 存档：`avalon save` 是 `RelicModel.ToSerializable() → FromSerializable` 同路径往返（SavedSpireField 导出/导入）；`avalon legacy` 删除 `AvalonRelic_AvalonEnergy` 字段后读回默认 3/5。未实际加载旧版游戏写出的存档文件；跨战斗在同一场景用两次 `fight` 验证（能量保留、本场标记重置、下一场护盾再次触发）。
- 界面：窗口实机只截了战斗手牌 + 顶栏遗物计数（证明计数即时刷新与稀有度卡框颜色）；奖励/商店/牌组三处未逐屏截图，它们共用 `CardModel.BannerMaterialPath` 渲染逻辑，日志已确认每张卡的材质路径。奖励只抽样 `RegularEncounter`；其它改写卡池/稀有度的原版遗物/事件未逐一测。
- 多人联机：未测双人房间同步；篝火恢复逻辑对本地遗物实例按房间实例去重，未订阅 `RestSiteSynchronizer.AfterPlayerOptionChosen`（其它玩家/选项的成功路径由离开房间兜底覆盖）。
- `CounterPhase.RunIfNeededAsync` 在 `Running` 时改为等待完成（修复并发调用提前返回）；若未来阶段内部再调用它需避免自等待（当前没有）。
- ScenarioRunner 固定 Ironclad 新档 + 调试命令加卡/加遗物；以阿尔托莉雅正式开新档、真实奖励界面选牌、真实篝火点两次锻造仍建议人工体验确认。

## 6.14 第四轮实测记录（最终构建 `5E59E764…`，200,192 字节）

- 最终构建：`Artoria.dll` **200,192 字节**，SHA-256 **5E59E7649250CB5358060323FAC7C865FFE5E6B5356DF1B5298F19D6E171C7EB**；`dotnet build src\Artoria.csproj -c Release` 0 错误（仅原有 MSB3539）。
- 环境说明：本轮开始时源码目录丢失，从 GitHub `gezhed/sts2-artoria` 的 `main` `bf7b856` 重新 clone 回 `D:\AI\work\Artoria mod\Artoria` 后开发。隔离实例的私有 settings 因 AppID 480 的 Steam 账户 ID 变为 `76561199482049486` 而读默认空设置（首次运行三个模组被 `Skipping loading mod …, user has not yet seen the mods warning` 跳过、场景超时）；把隔离 userdata 的测试 settings（`mods_enabled=true`，仅启用 BaseLib/STS2-RitsuLib/Artoria）复制到该账户目录后恢复正常；真实 settings/mods 未动。
- 最终构建复验（均 Scenario completed successfully，ERROR/Exception 0）：`r4_smoke`、`r4_texts`、`r4_avalon_combat`（含 save/legacy）、`r4_camelot_real`、`r4_aftermath_basic`。其余逻辑场景在加两个显示层补丁前的同一逻辑构建上通过（补丁只影响 `NRelicInventoryHolder.RefreshAmount` 与 `RelicModel.get_DynamicDescription` 的显示文本）；`r4_ui_window` 在最终构建的显示补丁上通过。

| 场景（headless Fast，除注明外） | 用时 | 关键断言（取自日志） |
|---|---|---|
| `r4_smoke` | 23s | `ARTORIA_RARITY` 15 张卡 Rarity 全对 + BannerMaterialPath 正确；`REWARD_SAMPLE total=300 basic=0 token=0 byRarity=[Common:155,Rare:17,Uncommon:128]`；`CREATECARD strike_air=…/Token excalibur=…/Token`；遗物描述三段 + 当前能量 3/5；`POWER_CANON[ARTORIA-ETERNAL_CAMELOT_POWER]` 文案正确 |
| `r4_texts` | 29s | 守势的余波 基础无保留 / 3 次；+ `kw={Retain}`、预览 ++ 高亮 5；++ kw={Retain} 5 次；破绽追击 7/7/1 → 9/7/1 → 9/9/2；永恒的卡美洛 基础/+ 同一文本、++ 追加「打出时，额外获得 9 点格挡。」；`ARTORIA_AVALON present=True energy=3/5 display=3/5`；存档往返 3→3 equal=True |
| `r4_aftermath_basic` | 39s | 余波后 quota=3；4 组（DAMP×3+CALCIFIED×1，共 12 击）→ DEX 1（风王结界+）→ 4（+3 上限）；`lastTargets=[DAMP_CULTIST:15,CALCIFIED_CULTIST:34] aftermathQuota=0`；同回合下一阶段再 1 组 → DEX 仍 4，`lastTargets=[CALCIFIED_CULTIST:28]` |
| `r4_aftermath_plus` | 33s | + 卡面含保留、quota=3；4 组（4 击）→ DEX=3、quota=0（上限 3） |
| `r4_aftermath_pp` | 44s | ++ quota=5；风王++ 后 DEX=2、block=15；6 组 24 击（四连击）→ DEX=7（只 +5）、quota=0、DAMP=3/CALCIFIED=16 |
| `r4_aftermath_stack` | 42s | 两张基础余波 → quota=6（3+3）；6 组（三连击 18 击）→ DEX 1→7（+6，每组仍只 +1）、quota=0 |
| `r4_aftermath_kill` | 61s | 风王++、余波++；DAMP 削到 3 HP 后一组反击只出手 2 击即击杀停止：`stoppedEarly=1 hits=2`；DEX 2→3（只 +1）；`lastTargets=[DAMP_CULTIST:0]` |
| `r4_aftermath_nodamage` | 29s | DAMP 30 格挡，单次反击 4 点全被吸收 → `resolved=1 hits=1`、DEX 未增加、`aftermathQuota=0`、`lastTargets=[]` |
| `r4_pursuit_base` | 36s | 无历史打 DAMP：7（51→44）、无易伤；集火 CALCIFIED 后 DAMP 攻击（2 伤被 6 格挡全挡）→ 反击实际打 CALCIFIED 4（40→36）→ `lastTargets=[CALCIFIED_CULTIST:36]`；破绽追击打 CALCIFIED：14（36→22）+ `VULNERABLE_POWER:1`；打 DAMP：仅 7（44→37）、无易伤 |
| `r4_pursuit_levels` | 37s | + 无历史打 DAMP = 9（51→42）；++ 对已记录 CALCIFIED = 18（36→18）+ `VULNERABLE_POWER:2` |
| `r4_pursuit_history` | 44s | 14 + 易伤 1；`phasereset + phaserun` 空阶段 → `lastTargets=[]`；打 DAMP 基础 7（51→44）无易伤；`nextturn` 后 DAMP 攻击、集火已过期 → 反击打 DAMP 4（44→40）→ `lastTargets=[DAMP_CULTIST:40]`；破绽追击打 DAMP 14（40→26）+ 易伤 1；再 `nextturn`，DAMP 给 40 格挡后反击 4 全被格挡（block 40→34，HP 26 不变）→ `lastTargets=[]` |
| `r4_camelot` | 45s | 基础 hand cost=3；play 后 `BARRICADE_POWER:1` + `ARTORIA-ETERNAL_CAMELOT_POWER:1{checked=False}`；`sideend player` 后 DEX 空、checked=False；`sideend enemy` 后 DEX=1、checked=True（block 10）；再次 `sideend enemy` DEX 仍 1；新回合 block 0 → 不加；block 12 → DEX=2；与迎击/反击架势/魔力放出并发进入 `AfterSideTurnEnd(Enemy)` → DEX 只 +1（2→3），checked=True |
| `r4_camelot_pp` | 26s | ++ hand cost=2；play 后 block=9、无额外 DEX；`sideend player` 不加；`sideend enemy` → DEX=1、block 9 |
| `r4_camelot_real` | 35s | 无卡负控：block 20 → `endturn` → 新回合 block=0（正常清除）；出卡后 block 50 → `endturn` → 新回合 block=40（被敌人打掉 10 后保留）+ DEX=1（真实回合链路，仅 +1） |
| `r4_avalon_shield` | 33s | 获得即 3/5、描述当前能量 3/5；save 3→3；block 10 全格挡 `hit 5` → block 5、energy 3、shieldUsed False；首次未格挡 → hp 75、block 12、energy 2、display 2、shieldUsed True；同场第二次未格挡 → hp 70、energy 2（不扣）；set 0 后未格挡 → hp 65、energy 0、block 0；全程无 BARRICADE_POWER |
| `r4_avalon_multihit` | 21s | 真实 `enemyattack 5 0 3`、无格挡：hp 75/80、block 2、energy 2、shieldUsed True（第 1 段穿透触发 +12 格挡，后两段被新格挡吸收） |
| `r4_avalon_revive` | 21s | 能量 3 时 `hit 999`：hp 20/80（25% 向下取整）、block 12、DEX=2、energy 0、shieldUsed True、revived True（先复活 -2、再护盾 -1） |
| `r4_avalon_revive_noenergy` | 21s | set 2 → `hit 999` → hp 20、DEX=2、block 0、energy 0、shieldUsed False、revived True（复活用尽能量后不触发护盾） |
| `r4_avalon_rest` | 29s | 3/5 → 进入房间 1 → smith → 4/5（显示/描述同步）；同房第二次 smith → 4/5；同房 restheal → 4/5；restleave → 4/5；进入房间 2 不选任何选项直接 leave → 5/5（兜底 +1）；满 5 后房间 3 smith → 5/5；房间 4 smith → 5/5（不溢出） |
| `r4_avalon_revive_fail` | 21s | set 1 → `hit 999` → hp 0/80、energy 1/5、revived False、shieldUsed False（能量不足 2：不复活、不扣能量、不触发护盾） |
| `r4_avalon_revive_once` | 24s | set 5 → 第一次 `hit 999` → hp 20、block 12、DEX 2、energy 2/5（5-2-1）、revived True；同场第二次 `hit 999` → hp 0、energy 仍 2/5（已复活过，不再消耗） |
| `r4_avalon_selfhit` | 23s | 自伤 `selfhit 5` → hp 75、energy 3、shieldUsed False；自伤致死 `selfhit 999` → hp 20、DEX 2、energy 1（只复活 -2）、block 0、shieldUsed False、revived True（非敌方来源不触发护盾） |
| `r4_avalon_combat` | 26s | 战斗 1：`hit 5` → hp 75、block 12、energy 2/5；`AVALON_SAVE before=2 after=2 equal=True` 且重载描述「当前能量：2/5」；`AVALON_LEGACY removedFields=1 energy=3/5 display=3/5`；新 `fight SLIMES_WEAK` 后 energy 2/5、shieldUsed False、revived False（只重置本场标记）；战斗 2 `hit 5` → hp 70、block 12、energy 1/5、shieldUsed True（新战斗重新获得护盾机会） |
| `r4_avalon_camelot_pair` | 26s | 永恒卡（3 费）→ BARRICADE + ETERNAL；`hit 5` → hp 75、block 12、energy 2/5；`sideend enemy` → block 仍 12、DEX 1（阿瓦隆护盾与永恒卡美洛正常配合） |
| `r4_ui_window`（窗口 1600×900 Fast） | 45s | 截图 `ArtoriaTests/round4_shots/753-r4_av_3of5_hand.png`（左上角遗物计数 `3/5`，手牌 10 张含 Rare 金色框守势的余波/永恒的卡美洛、Uncommon 破绽追击、Common 直感、Token 风王铁槌、Basic 打击/防御）、`294-r4_av_1of5_hand.png`（`1/5`）、`841-r4_av_5of5_hand.png`（`5/5`）、`436-r4_av_3of5_again.png`（设回 3 后 `3/5`）；0 ERROR |

> 复现：`powershell -NoProfile -ExecutionPolicy Bypass -File D:\AI\work\tools\run-artoria-scenario.ps1 -Name <场景名> [-Windowed -Resolution 1600x900] -TimeoutSec 170`；场景文件 `D:\AI\work\ArtoriaTests\r4_*.txt`，日志同名 `.log`。窗口截图另在 `ArtoriaTests\isolated\userdata\Roaming\SlayTheSpire2\screenshots\`。


## 3.14 圣杯试炼（Grail Trial，2027-01-01 第五轮）

### 3.14.1 规则与流程
- **入口**：篝火界面新增的独立选项「圣杯试炼」（阿尔托莉雅专属，`player.Character is ArtoriaCharacter`），**不替换**原生「休息」「锻造」，也**不依赖**「遥远的理想城 / 阿瓦隆」是否存在。标题/描述/禁用描述在生成选项时注入 `rest_site_ui` 表（`OPTION_GRAIL_TRIAL.*`），图标复用原版篝火图标 `res://images/ui/rest_site/option_smith.png`（美术占位）。
- **六轮挑战**：最多 6 轮，每轮一场真实 `CombatRoom` 战斗（原版遭遇 + 原版战斗流程）。六轮之间保留当前生命值，不自动治疗、不额外送能量/格挡/卡牌；每轮正常开始新战斗并正常触发战斗开始效果、已有遗物/能力（阿瓦隆、Excalibur 等）正常生效。不发放普通地图战斗的常规卡牌/金币/遗物奖励；不推进地图层数、不改变路线、不消耗楼层进度。
- **每轮胜利**（原版 `NGenericPopup` 选择弹窗）：显示「第 X / 6 轮挑战胜利！」、当前累计的**待领取**奖励、当前进度、以及「若继续进入下一轮，失败将扣除 Y 点最大生命值并失去所有未领取奖励」；两个按钮：**继续挑战**（进入下一轮，敌人更强、奖励更丰厚；**不发放**任何奖励）/ **放弃挑战，领取奖励**（按已完成轮次依次发放并结束）。
- **第六轮胜利**：自动完成试炼，提示「圣杯试炼完成。你已通过六轮考验，请从以下遗物中选择一件。」→ 自动依次发放第一至第五轮奖励 → 进入最终遗物固定三选一。完成/领取后标记本幕已领取，回到地图流程。
- **失败**：见 3.14.3。失败后回到地图流程，本幕仍可在后续篝火重新挑战。

### 3.14.2 六轮遭遇配置（集中表 `src/Trial/GrailTrialConfig.cs`，全部为当前幕**原版遭遇**）
| 轮次 | 难度定位 | Overgrowth（第一幕） | Hive（第二幕） | Underdocks（第三幕） | Glory（第四幕） |
|---|---|---|---|---|---|
| 1 | 当前幕适合的普通战斗（弱普通） | `SLIMES_WEAK` | `BOWLBUGS_WEAK` | `TOADPOLES_WEAK` | `SCROLLS_OF_BITING_WEAK` |
| 2 | 更强的普通战斗 | `INKLETS_NORMAL` | `EXOSKELETONS_NORMAL` | `CULTISTS_NORMAL` | `AXEBOTS_NORMAL` |
| 3 | 普通战斗高难组合 | `SLITHERING_STRANGLER_NORMAL` | `SLUMBERING_BEETLE_NORMAL` | `GREMLIN_MERC_NORMAL` | `THE_LOST_AND_FORGOTTEN_NORMAL` |
| 4 | 精英级战斗 | `BYRDONIS_ELITE` | `ENTOMANCER_ELITE` | `TERROR_EEL_ELITE` | `MECHA_KNIGHT_ELITE` |
| 5 | 更强的精英级战斗 | `PHROG_PARASITE_ELITE` | `INFESTED_PRISMS_ELITE` | `SKULKING_COLONY_ELITE` | `KNIGHTS_ELITE` |
| 6 | 当前幕最高难度（接近 Boss 级） | `BYGONE_EFFIGY_ELITE` | `DECIMILLIPEDE_ELITE` | `PHANTASMAL_GARDENERS_ELITE` | `SOUL_NEXUS_ELITE` |

- 全部 24 个遭遇都是当前幕原版遭遇（由 `ModelDb.Encounter<T>()` 取 canonical，每轮 `ToMutable()` 后放进新 `CombatRoom`）；**都非 Boss RoomType**（避免误触发 Boss 解锁 Epoch / 击败 Boss 进度 / `EnterNextAct` 等）。
- 第四幕（终幕）在标准流程中就是高难幕，仍按同样梯度配置。
- **第六轮额外强度**：所有敌人获得 **+2 力量**（`FinalRoundStrengthBonus = 2`，在进入第 6 轮战斗后 `PowerCmd.Apply<StrengthPower>`），使最强精英更接近 Boss 级。
- 未知/模组 Act 兜底：`FallbackEncounter` 从该 Act 自身遭遇按 弱普通 → 普通 → 精英 → Boss 顺序取 6 个不同遭遇。
- 验证：`artoria trial acts` 输出四幕各 6 轮（无 Boss、无重复）；`r5_full6` 第 6 轮 `artoria state` 显示 `STRENGTH_POWER:2`。

### 3.14.3 奖励、失败、可用性
**奖励（先进入「待领取」状态，只由已完成轮次推导，选择继续时绝不提前发放）**
| 轮次 | 胜利后积累的奖励 | 实现 |
|---|---|---|
| 1 | 一次普通卡牌奖励（三选一） | `CardFactory.CreateForReward(player,3,CardCreationOptions.ForRoom(player,Monster).WithFlags(IsFromCombat))` → 原版「选择一张牌」界面 `NChooseACardSelectionScreen`（三张候选 + 跳过）→ `CardPileCmd.Add(card, PileType.Deck)` |
| 2 | 25 金币 | `PlayerCmd.GainGold(25, player)` |
| 3 | 一次卡牌强化机会 | 原版牌组升级选择界面 `CardSelectCmd.FromDeckForUpgrade(player, prefs{UpgradeSelectionPrompt,1,Cancelable,RequireManualConfirmation})` → `CardCmd.Upgrade(card, CardPreviewStyle.None)` |
| 4 | 一次遗物奖励（三选一） | 原版「选择一件遗物」界面 `NChooseARelicSelection.ShowScreen(candidates)` + `RelicsSelected()` → `RelicCmd.Obtain(chosen.ToMutable(), player)` |
| 5 | 50 金币 | `PlayerCmd.GainGold(50, player)` |
| 6 | 最终遗物奖励（固定三选一） | 规则同第 4 轮（个人遗物优先三选一） |

- 金币按轮次分两次发放（+25、+50，合计 75），`ClaimGrantedThrough` 记录已发到第几轮，永不重复。
- **遗物候选规则（第 4 轮与第 6 轮相同）**：`BuildRelicCandidates(player,3)`：① 个人遗物池 = `player.Character.RelicPool`（`ArtoriaRelicPool`）的 `GetUnlockedRelics(player.UnlockState)` 中「未持有 + `IsAllowed(runState)` + 稀有度为 Common/Uncommon/Rare/Shop」的遗物（排除 `Starter`，如 Excalibur；排除已持有；按 Id 去重），用 `player.PlayerRng.Rewards` 洗牌后优先取满；② 不足 3 个时用 **`SharedRelicPool`（普通共享池）**同样合法的遗物补足；③ 不出现其他角色专属池遗物；④ 不改任何遗物稀有度、不删除任何原有获取渠道。当前 `ArtoriaRelicPool` 非 Starter 遗物为 Avalon、FarAvalon（2 个）：未持有 → 2 个人 + 1 共享；持 Avalon → 1 个人 + 2 共享；全持有 → 3 个共享；`EXCALIBUR_RELIC`（Starter）永不出现（见 `r5_relics_personal`）。
- **领取流程**：放弃时按「已完成轮次」1..N 依次结算（例如第 3 轮放弃只领第 1–3 轮；第 6 轮自动完成时目标为 6）。每发完一轮写 `ClaimGrantedThrough` 并 `SaveAsync`（`SaveManager.Instance.SaveRun(null, false)`）。全部完成后：`ClaimedActs += Act.Id.Entry`、清空挑战状态、落盘、`RunManager.Instance.ProceedFromTerminalRewardsScreenAsync()`（等价于原版战斗奖励后点前进 → 打开地图 overlay）。`ResumePendingClaimAsync`（`artoria trial resumeclaim`）可继续中断后剩余的轮次。
- **失败惩罚（按失败所在轮次一次性扣除，不累加）**：`MaxHpPenaltyByRound = { 3, 5, 7, 10, 13, 16 }`（第 1..6 轮）。
- **失败结算**（`ArtoriaCharacter` 试炼防线 → `GrailTrialManager.OnDeathPreventedAsync`）：① 清空本次挑战的全部待领取奖励（`Active/Claiming/Round/Completed/ClaimTarget/ClaimGrantedThrough` 归零）；② 直接 `CreatureCmd.SetMaxHp(creature, max(1, oldMax - penalty))`（最大生命下限 1；不用 `LoseMaxHp`——它在“新上限低于当前生命”时会先造成一次伤害，此刻 HP=0 且试炼状态已清空，会再次进入死亡流程）；③ 当前生命超过新上限时限制到新上限、被击败时至少保留 1 点（`SetCurrentHp`）；④ 立即落盘；⑤ 后台任务 `EnterRoom(new MapRoom())` 退出试炼战斗回到地图流程（不推进层数/路线）；⑥ 原版 `NGenericPopup` 提示「圣杯试炼失败。失去 X 点最大生命值，所有未领取奖励已作废。」；⑦ 不触发普通游戏结束（`RunManager.IsInProgress` 仍为 true、`HasRunEnded` 为 false）。
- **与阿瓦隆复活的关系**：`GrailTrialDeathGuardPatch` 是 `Hook.ShouldDie` 的 Harmony **Prefix**：逐字复刻原版顺序（先所有 listener 的 `ShouldDie`，再 `ShouldDieLate`，遇到第一个返回 false 的即成为 `preventer` 并返回 false）；只有原版+所有其它预防机制都无法阻止死亡（结果仍为 true）时，`ShouldSaveFromTrialDeath` 才接管：`__result=false; preventer = player.Character`（`ArtoriaCharacter`）。阿瓦隆的 `ShouldDie` 在能量≥2 且本场未复活时返回 false → 原版顺序直接采用阿瓦隆为 preventer，试炼保护不触发。阿瓦隆的 `AfterPreventingDeath`（回血 25% + 2 敏捷 + 首次护盾）正常执行，试炼继续（实测：能量 3 致命 → hp 20/80、block 12、DEX 2、能量 0/5、试炼 `active=1 round=1 failedAt=[]`、随后可正常战胜进入第 2 轮）；阿瓦隆能量不足（1）时无法复活 → 试炼保护接管：失败、80→77、HP=1、阿瓦隆能量保持 1 不变。
- **可用性限制**：
  - 仅阿尔托莉雅（`IsArtoria(player)`）；其他角色 `RestSiteOption.Generate` 不追加该选项。
  - **每幕最多成功领取一次**：`ClaimedActs` 保存 `ActModel.Id.Entry`（`OVERGROWTH` / `HIVE` / `UNDERDOCKS` / `GLORY`；`ActKey(run) = run.Act.Id.Entry`，真实 Act 标识而非楼层号/回调次数），`ShouldAddRestSiteOption` 在其含当前幕时返回 false → 本幕后续篝火**不再生成**「圣杯试炼」选项（休息/锻造仍在）。
  - 挑战失败**不**加入 `ClaimedActs` → 本幕后续篝火仍可重新挑战。
  - **同一处篝火失败后不能立即重开**：失败时记录 `FailedAt = "<ActEntry>@<col>,<row>"`（`RunState.CurrentMapCoord`）；`IsRestSiteOptionEnabled` 在当前坐标匹配时返回 false → 选项仍显示但 `IsEnabled=false`（禁用描述）、`OnSelect` 直接返回 false（`artoria trial start` → `rejected=enabled-false`）。换到新的篝火坐标（`failedHere=0`）即可再次挑战。`FailedAt` 随存档持久化 → 读档回同一篝火仍禁用；读档回其它位置/新幕不匹配则不受限。
  - **读档遗留的进行中挑战**：若 `Active=true`（同幕、`Round` 1..6）而玩家回到篝火（例如存档点在选择前），`OnSelect` 走 `ResumeActiveChallengeAsync` 从记录的当前轮开始（不重置 `CompletedRounds`）。

### 3.14.4 技术实现
- **新增**：`src/Trial/GrailTrialConfig.cs`（集中配置：遭遇表/奖励表/惩罚表/第 6 轮力量加成/`RewardKind`/`RewardDef`/兜底）、`src/Trial/GrailTrialManager.cs`（状态类 `GrailTrialState` + 序列化、存档注册与绑定、本地化注入、流程 `OnOptionSelectedAsync`/`LaunchRoundAsync`/`OnRoundWonAsync`/`ClaimRewardsAsync`/`GrantRoundRewardAsync`/`BuildRelicCandidates`/`PickCardAsync`/`GrantUpgradeAsync`/`PickRelicAsync`/`ReturnToMapAsync`/`ShouldSaveFromTrialDeath`/`OnDeathPreventedAsync`/`FinishFailureAsync`、弹窗 `ShowNoticeAsync`/`AskContinueOrClaimAsync` + 反射按钮、测试驱动 `TryCompleteDecision`/`TryCompleteNotice`/`TryPick`/`DescribePending`）、`src/Trial/GrailTrialRestSiteOption.cs`（`CustomRestSiteOption`，`OptionId="GRAIL_TRIAL"`，`CustomIconPath = ImageHelper.GetImagePath("ui/rest_site/option_smith.png")`，`IsEnabled`/`OnSelect` 委托给 manager）、`src/Patches/GrailTrialPatches.cs`（4 个 Harmony 补丁类）。
- **修改**：`src/Character/ArtoriaCharacter.cs`（新增 `override async Task AfterPreventingDeath(Creature)` → `GrailTrialManager.OnDeathPreventedAsync`；作为试炼防线的第二入口）、`src/ModEntry.cs`（`harmony.PatchAll` 后 `GrailTrialManager.Initialize()` 注册扩展存档+文本）、`src/Testing/ArtoriaConsoleCmd.cs`（`trial` 子命令：`state/options/start/continue/claim/ok/pick <idx>/testselector <on|off>/resumeclaim/candidates/desc/acts/win/coord <col> <row>/sethp <max>/roundtrip/saveprobe/enterrest`；`state` 增 `inProgress/hasRunEnded`）。`Artoria.dll` 为构建产物（仓库跟踪）。
- **入口补丁** `GrailTrialRestSiteOptionPatch`：`[HarmonyPostfix] RestSiteOption.Generate(Player)` → 先 `GrailTrialManager.EnsureLoc()`，再 `ShouldAddRestSiteOption(player)`（Artoria 且本幕未领取）时向结果 `List<RestSiteOption>` 追加 `new GrailTrialRestSiteOption(player)`（已存在则跳过）。
- **战斗启动** `LaunchRoundAsync`：`new CombatRoom(GrailTrialConfig.GetEncounter(run.Act, round).ToMutable(), run)`；先 `SaveAsync`；进入前 `if (RunManager.Instance.CombatReplayWriter.IsEnabled) RunManager.Instance.CombatReplayWriter.RecordInitialState(RunManager.Instance.ToSave(null));`（与原生 `EnterMapPointInternal`/`EnterRoomDebug` 一致；缺这一步在正常模式/ScenarioRunner 下战斗胜利的 `WriteReplay` 会抛 `RecordInitialState must be called first`）；`await RunManager.Instance.EnterRoom(room)`（退出当前 RestSite/上一轮 CombatRoom，不经过 `EnterMapPointInternal`/`EnterMapCoord`：不改 `ActFloor`、`CurrentMapCoord`、`VisitedMapCoords`、`MapPointHistory`，不触发普通战斗奖励；不调用 `EnterRoomDebug`）；第 6 轮进入后对 `room.CombatState.Enemies` 逐个 `PowerCmd.Apply<StrengthPower>(ctx, enemy, 2, null, null)`；最后 `SaveAsync`。
- **胜利接管** `GrailTrialRoundRewardPatch`：`[HarmonyPrefix] CombatRoom.OfferRoomEndRewards(CombatRoom __instance, ref Task __result)`：`IsTrialCombat(__instance)`（`_state.Active && _state.CurrentAct == ActKey(run) && 1<=Round<=6 && room.Encounter.Id.Entry == 配置遭遇 Id`）时 `__result = GrailTrialManager.OnRoundWonAsync(__instance); return false;`；否则返回 true 走原版。`NCombatUi.ShowRewards` 的 `await room.OfferRoomEndRewards()` 于是等待/执行我们的流程；`CombatRoom.StartPreFinishedCombat` 读档到已胜利的试炼战斗时同样会进入此处（重新显示选择/完成提示）。
- **选择 UI**：`NGenericPopup.Create()`（`TestMode.IsOn` 时返回 null）+ `NModalContainer.Instance.Add(popup)` + `popup.WaitForConfirmation(bodyLoc, headerLoc, noButtonLoc, yesButtonLoc)`；文本以运行时 `LocTable.MergeWith` 注入 `gameplay_ui` 的动态键（`GRAIL_TRIAL_DYNAMIC_NOTICE` / `GRAIL_TRIAL_DYNAMIC_DECISION`）构造 `LocString`。**否（no）= 继续挑战；是（yes）= 放弃挑战，领取奖励**。无弹窗（TestMode/UI 不可用）时由 `artoria trial continue|claim|ok` 直接完成同一个 `TaskCompletionSource`。调试命令通过反射调用原版私有回调 `NGenericPopup.OnYesButtonPressed(null)` / `OnNoButtonPressed(null)`，随后必须 `NModalContainer.Instance.ClearIfOpen(popup)`（原版按钮的第二个信号回调 `NVerticalPopup.Close` 负责清 modal；只调前者会让 `OpenModal` 指向已释放节点，Scenario 屏幕不变量 `NModalContainer.OpenModal NGenericPopup was freed`）。弹窗关闭后 `finally` 只清字段引用，不再手动 QueueFree。
- **后台收尾** `FinishFailureAsync`：`OnDeathPreventedAsync` 在伤害/死亡调用链内只做数值+状态+落盘，`TaskHelper.RunSafely(FinishFailureAsync(round, penalty))` 在后台 `Task.Yield()` 后 `await RunManager.Instance.EnterRoom(new MapRoom())` 再 `await ShowNoticeAsync(FailureText)`。不能在该调用链内 `await` 弹窗确认/房间切换——否则会阻塞触发致命伤害的调用者（真实敌方动作 / `artoria hit`），而玩家/测试又要等调用返回才能点确认，形成死锁。
- **失败钩子**：
  - `GrailTrialDeathGuardPatch` = `Hook.ShouldDie` Prefix（签名 `IRunState, ICombatState?, Creature, ref AbstractModel? preventer, ref bool __result`）：复刻原版 `runState.IterateHookListeners(combatState)` 两次遍历（`ShouldDie` → `ShouldDieLate`，逐 listener try/catch 不影响其它预防），然后 `ShouldSaveFromTrialDeath(runState, creature, out guard)` → `preventer = guard; __result=false`；否则 `preventer=null; __result=true`。
  - `GrailTrialDeathPreventedPatch` = `Hook.AfterPreventingDeath` Prefix：原版只在 `runState.IterateHookListeners(combatState).Contains(preventer)` 时才调 `preventer.AfterPreventingDeath(creature)`，而角色模型不在该 listener 列表里——所以当 `preventer is ArtoriaCharacter` 且 `ShouldSaveFromTrialDeath(...)` 为真时 `__result = OnDeathPreventedAsync(creature); return false;`；其它 preventer（阿瓦隆/原版遗物或能力）返回 true 走原版。
  - `ArtoriaCharacter.AfterPreventingDeath` override 同时转发到 `OnDeathPreventedAsync`（双保险；`OnDeathPreventedAsync` 内再次校验 `IsArtoria/Active/CurrentAct/Round/IsTrialCombat/_deathSettled`，非试炼场景直接返回）。
- **存档**（run 级扩展存档，不新增自定义遗物/Power/文件）：`ExtendedSaveHandlers<IRunState, SerializableRun>.RegisterSave<string>("grail_trial_state_v1", GetSave, SetSave, (v,w)=>w.WriteString(v??""), r=>r.ReadString())`，在 `ModEntry` 初始化时调用 `GrailTrialManager.Initialize()` 注册。`GetSave` 先 `EnsureBound(run)`（`_bound != run` → 重置默认状态，覆盖新 run/旧档无字段场景）再返回 `_state.Serialize()`；`SetSave` 在 BaseLib `Load` 时被调用 → `_bound = run; _state = Deserialize(value)`。`GrailTrialRunLoadedPatch`（`[HarmonyPostfix] RunState.FromSerializable(RunState __result)` → `GrailTrialManager.OnRunStateLoaded(__result)`）：若 setter 未把 `_bound` 绑到这个新实例（旧档无字段/新 run），重置为默认。状态串格式：`v=1;active=0/1;round=N;completed=N;act=<ActEntry>;claimed=<ActEntry,ActEntry>;failed=<ActEntry@col,row>;claiming=0/1;target=N;granted=N`（字段值只含 ASCII 标识/数字/逗号/`@`，无转义问题）。落盘 JSON 形态：`"save_dict_String": { "grail_trial_state_v1": "…" }`（`r5_save_probe` 实测，`current_run.save` 44,125 字节）。
- **卡牌选择官方路径**：正式游玩 `PickCardAsync` 不走 `CardSelectCmd.FromChooseACardScreen`，而是自行 `NChooseACardSelectionScreen.ShowScreen(cards, canSkip:true)` + `await screen.CardsSelected()`（原版「选择一张牌」三选一界面，含跳过）。踩坑：① `FromChooseACardScreen` 的 `context.SignalPlayerChoiceBegun` 对 `ThrowingPlayerChoiceContext` 会抛异常（卡牌奖励被当异常跳过）——即使换 `BlockingPlayerChoiceContext`，经 `CardSelectCmd` 调起时该屏显示后仍立即被取消（`TaskCanceledException`）；自行 `ShowScreen + CardsSelected()` 后窗口实测正常显示并停在等待选择（`claiming=1 target=1 granted=0 pending=none`）。② 测试路径（`UseTestSelectors=true`）仍走 `CardSelectCmd.FromChooseACardScreen(BlockingPlayerChoiceContext, cards, player, true)`，由 `RunManager.Instance.CardSelectorStack.PushSelector(player, TrialCardSelector)` 注入选择器，`artoria trial pick <idx>` 完成。强化同理（`FromDeckForUpgrade` + selector；正式路径原版 `NDeckUpgradeSelectScreen`）。
- **遗物三选一**：`PickRelicAsync`：`if (!TestMode.IsOn) screen = NChooseARelicSelection.ShowScreen(candidates);` + `screen.RelicsSelected()`（`ContinueWith` 写 TCS；`artoria trial pick <idx>` 通过反射 `_relicRow` → `NRelicBasicHolder` → 私有 `SelectHolder(holder)`，失败则 `NOverlayStack.Instance.Remove(screen)` 并直接完成 TCS）。窗口实测 `r5_ui_relic`：原版「选择一件遗物」界面显示三件候选，`pick 0` 经真实界面选中 Avalon → `RelicCmd.Obtain` → `obtained=ARTORIA-AVALON_RELIC`。
- **返回地图**：领奖完成 → `ReturnToMapAsync`：`await RunManager.Instance.ProceedFromTerminalRewardsScreenAsync()`（房间栈只有 prefinished `CombatRoom` → `Proceed()` → `NMapScreen.Open()`）；失败 → `EnterRoom(new MapRoom())`（`MapRoom.EnterInternal` 在正式模式创建 `NMapRoom` 地图房间；`TestMode.IsOn` 时无 UI 动作）。

### 3.14.5 已知限制与边界
- **多人联机未支持/未测试**：`PlayerChoiceSynchronizer`/`RewardSynchronizer`/`RestSiteSynchronizer` 的多人同步未接入本流程；按本地玩家（`LocalContext.GetMe(run.Players)`）设计，仅适合单人。多人下选择/奖励不同步，不要使用。
- **领奖中途退出/读档不会自动续发剩余轮次**：每轮发完即记录 `ClaimGrantedThrough` 并落盘（所以不会重复发已发轮次、不会丢失记录），但读档后没有自动恢复钩子，需 `artoria trial resumeclaim` 继续发剩余轮次（该命令为 DebugOnly 测试命令；正式游玩不暴露）。领奖正常情况下是连续流程，只有强退/读档才会中断。
- **真实跨进程读档未实测**：完成的是 ① `SaveManager.Instance.SaveRun(null,false)` 真落盘 JSON 检查（`current_run.save` 含 `save_dict_String.grail_trial_state_v1`）；② `RunManager.Instance.ToSave(null) → RunState.FromSerializable(save)` 往返 `equal=1`（round1 active、round2 进行中 `round=2;completed=1`、领取后 `claimed=OVERGROWTH`）；③ 从真实磁盘 `current_run.save` 重启读取并恢复界面的跨进程流程未做（ScenarioRunner 场景默认 `shouldSave=false`，需 `artoria trial saveprobe` 临时置 `ShouldSave=true` 才落盘）。
- **读档回篝火的进行中挑战**：`OnSelect` 会 `ResumeActiveChallengeAsync` 从记录的当前轮开始；未测真实跨进程场景（仅逻辑与状态往返验证）。
- **第 6 轮强度**：不塞 Boss 遭遇，改用当前幕最强精英 + 全敌 +2 力量（接近 Boss 级）。若希望使用原版 Boss 遭遇，注意会触发 `RoomType.Boss` 相关进度/解锁副作用，需另行处理。
- **`EndCombatInternal` 的原版胜利统计**（`UpdateProgressAfterCombatWon` / 遭遇胜负统计 / `SaveProgressFile`）仍按原版逻辑记录——试炼战斗会被计入遭遇统计（未改 `RunManager`/`SaveManager`）；不涉及地图层数/路线/奖励。
- **失败惩罚统计**：用 `CreatureCmd.SetMaxHp` 直接设上限，未走 `LoseMaxHp`（因此不累加 `MapPointHistory.MaxHpLost` 统计）；当前生命用 `SetCurrentHp` 限幅/回 1。
- **测试环境限制**：ScenarioRunner 固定 Ironclad 新档，`artoria model` 只把 `Player.Character` backing field 设为 `ArtoriaCharacter`（测试时初始牌组/初始遗物仍是铁甲：`BURNING_BLOOD`、铁甲初始牌；正式游玩才是阿尔托莉雅初始牌组 + Excalibur 遗物）。试炼逻辑不依赖初始牌组；遗物候选按 `player.Character.RelicPool`（ArtoriaRelicPool）筛选，与 `BURNING_BLOOD` 无关。
- **窗口 UI 截图覆盖**：篝火三选项、开始提示、第 1 轮战斗、胜利选择弹窗、原版卡牌三选一、原版遗物三选一 6 张（`ArtoriaTests\round5_shots\`）。强化界面未单独截图（窗口测试通过测试 selector 验证逻辑：`pick 1` → 第 2 张 `STRIKE_IRONCLAD` 升到 lvl1）；第 6 轮完成提示、失败提示弹窗在 headless 场景中用 `artoria trial ok` 完成（文本已由 `artoria trial desc` 验证）。
- **场景辅助命令**：`artoria trial enterrest` 为窗口实测辅助（`NMapScreen.Instance?.Close(animateOut:false)` 后 `EnterRoom(new RestSiteRoom())` 真实进入篝火界面；因为直接从地图界面 `EnterRoom` 不会像原生 `EnterMapPointInternal` 那样 `ClearScreens()`，否则地图 overlay 会盖住篝火界面）。`artoria trial win` 循环真实 `CreatureCmd.Kill` 当前所有存活敌人 + `CombatManager.CheckWinCondition()`，直到战斗结束（覆盖 `PHROG_PARASITE_ELITE` 先 1 个敌人后出现 4 个 Wriggler 的情况）。`artoria trial coord <col> <row>` 用 `RunState.AddVisitedMapCoord`（`CurrentMapCoord` 只读）模拟不同篝火坐标；`sethp <max>` 设最大/当前生命（测下限）；`roundtrip` 做 `ToSave→FromSerializable` 往返并 `DebugRebind` 回当前 run；`saveprobe` 临时反射把 `RunManager.ShouldSave=true` 后 `SaveManager.SaveRun(null,false)` 落盘再恢复。均为 `DebugOnly`。
- **本地化注入**：`EnsureLoc()` 在 `ModEntry.Initialize` 与每次 `RestSiteOption.Generate` postfix 调用（早期 `LocManager.Instance` 可能未就绪 → 生成篝火选项时必已就绪）；用 `LocTable.MergeWith` 写入 `rest_site_ui` 的 `OPTION_GRAIL_TRIAL.name/description/descriptionDisabled` 与 `gameplay_ui` 的 `GRAIL_TRIAL_*` 键；若切换游戏语言（`LocManager` 重载表）后需要重新触发 `EnsureLoc`（下一次生成篝火选项/提示时自动完成）。
- **测试环境偶发**：窗口多帧截图偶发 `D3D12 device lost … DXGI_ERROR_DEVICE_REMOVED`（本轮 `r5_ui_relic` 第一次运行遇到，重跑成功，0 ERROR）；隔离实例（AppID 480）Steam 账户 ID 仍为 `76561199482049486`（settings 已就位）。

## 6.15 第五轮测试记录（圣杯试炼，`D:\AI\work\ArtoriaTests\r5_*.txt`）

> 最终构建 `Artoria.dll` **265,728 字节**，SHA-256 **89D0620E78E8CD61271C70133CB3F954B1B11977913E5D0D73D021E920CAF614**；`dotnet build src\Artoria.csproj -c Release` 0 错误（仅既有 MSB3539）。全部场景 `Scenario completed successfully`、`ERROR/Exception lines: 0`。窗口场景 `-Windowed -Resolution 1600x900 -FastMode Fast`。

| 场景 | 耗时 | 关键断言 |
|---|---|---|
| `r5_smoke` | ~21s | 选项生成：`HealRestSiteOption:HEAL:enabled=1:[休息]`、`SmithRestSiteOption:SMITH:enabled=1:[锻造]`、`GrailTrialRestSiteOption:GRAIL_TRIAL:enabled=1:[圣杯试炼]`；`probeIconOk=1`（`option_smith.png` 存在）；`probeDesc` 为需求文案；`trial start` → `pending=notice`；`ok` → `room=CombatRoom encounter=SLIMES_WEAK roomType=Monster trialCombat=1`、`active=1 round=1` |
| `r5_round1_claim` | ~24s | 第 1 轮 `trial win` → `pending=decision`、`pendingRewards=[1. 一次普通卡牌奖励（三选一）]`；`claim` → `claiming=1 target=1 granted=0 pending=cardpick[ARTORIA-UNMOVING_CARD,ARTORIA-INSTINCT_CARD,ARTORIA-MANA_BURST_CARD]`；`pick 0` → `deckCount=11`（加入 `ARTORIA-UNMOVING_CARD`）、`claimedActs=[OVERGROWTH]`、`claimedHere=1`、`canOffer=0 enabled=0`；`options count=2`（只剩休息/锻造）|
| `r5_round2_claim` | ~27s | `continue` → `round=2 completed=1 encounter=INKLETS_NORMAL trialCombat=1`；第 2 轮 `win` → `completed=2 pending=decision`、`pendingRewards=[1. 卡牌 / 2. 25 金币]`；`claim` → `claiming=1 target=2 granted=0 pending=cardpick`；`pick 0` → 完成：`gold 99→124`（+25）、`deckCount=11`、`claimedActs=[OVERGROWTH]` |
| `r5_round4_claim` | ~42s | 连续 4 轮遭遇：`SLIMES_WEAK → INKLETS_NORMAL → SLITHERING_STRANGLER_NORMAL → BYRDONIS_ELITE`；第 4 轮 `win` → `completed=4 pending=decision`，`pendingRewards=[1.卡牌 / 2.25金币 / 3.强化 / 4.遗物]`；`claim` → `target=4`：`pick 0` 卡牌（`ARTORIA-UNMOVING_CARD`）→ `granted=2`（+25 金币 → 124）→ `pending=cardpick[10张初始牌+UNMOVING]` 强化 `pick 1` → `granted=3`（第 2 张 `STRIKE_IRONCLAD` 升 lvl1，`upgradedCount=1`）→ `pending=relicpick[ARTORIA-AVALON_RELIC, ARTORIA-FAR_AVALON_RELIC, WHETSTONE]`（2 个人 + 1 共享）`pick 0` → 完成：`relics=[BURNING_BLOOD,ARTORIA-AVALON_RELIC]`、`claimedActs=[OVERGROWTH]` |
| `r5_full6` | ~65s | 六轮遭遇：`SLIMES_WEAK → INKLETS_NORMAL → SLITHERING_STRANGLER_NORMAL → BYRDONIS_ELITE → PHROG_PARASITE_ELITE → BYGONE_EFFIGY_ELITE`；第 6 轮 `artoria state`：`enemies=[#0:BYGONE_EFFIGY:hp=127/127 … powers=[SLOW_POWER:1,STRENGTH_POWER:2]]`（+2 力量）；第 6 轮 `win` → `round=6 completed=6 pending=notice`（完成提示）；`ok` → 自动领奖：`claiming=1 target=6`；`pick 0` 卡牌 → `granted=2`（gold 124）→ `pick 1` 强化 → `granted=3` → 遗物 `pick 0`（AVALON）→ `granted=5`（gold 174）→ 最终 `pending=relicpick[ARTORIA-FAR_AVALON_RELIC, AMETHYST_AUBERGINE, WING_CHARM]`（**不含**已持有的 AVALON）→ `pick 0` → 完成：`claimedActs=[OVERGROWTH]`、`gold=174`（99+25+50）、`deckCount=11 upgradedCount=1`、`relics=[BURNING_BLOOD, ARTORIA-AVALON_RELIC, ARTORIA-FAR_AVALON_RELIC]` |
| `r5_fail_round1` | ~26s | 无阿瓦隆，`hit 999` → `FAILED round=1 penalty=3 hp=0->1 max=80->77 failedAt=OVERGROWTH@3,3`；`state`：`active=0 round=0 completed=0 claimedActs=[] failedAt=[OVERGROWTH@3,3] failedHere=1 claimedHere=0 canOffer=1 enabled=0 pending=notice hp=1/77 inProgress=1 hasRunEnded=0 room=MapRoom`；`ok` 后 `options count=3`，圣杯试炼 `enabled=0`（描述为禁用文案）、`trial start → rejected=enabled-false`；`coord 4 4`（下一处篝火）→ `failedHere=0 enabled=1`、`options` 圣杯试炼 `enabled=1`（同幕可重新尝试）|
| `r5_fail_round4` | ~42s | 第 4 轮致命：`hp=1/70`（80−10）、`failedAt=[OVERGROWTH@5,5]`、`claimedActs=[]`（之前积累全部作废）、`room=MapRoom inProgress=1 hasRunEnded=0` |
| `r5_fail_round6` | ~54s | 第 6 轮致命：`hp=1/64`（80−16）、`failedAt=[OVERGROWTH@7,7]`、`claimedActs=[]`、`room=MapRoom inProgress=1 hasRunEnded=0` |
| `r5_fail_floor` | ~26s | `sethp 2` → 第 1 轮失败扣 3 → `hp=1/1`（最大生命下限 1）、`failedAt=[OVERGROWTH@6,6]`、`inProgress=1 hasRunEnded=0`（未触发普通游戏结束） |
| `r5_avalon_revive_trial` | ~29s | 带 Avalon（3/5）`hit 999` → 阿瓦隆优先复活：`hp=20/80 block=12 DEXTERITY_POWER:2 avalon_energy=0/5 avalon_display=0/5 shieldUsed=True revived=True`；`trial state`：`active=1 round=1 completed=0 failedAt=[] pending=none room=CombatRoom trialCombat=1 hp=20/80`（试炼未失败）；`win` → `completed=1 pending=decision`；`continue` → `round=2 encounter=INKLETS_NORMAL hp=26/80`（保留生命继续）|
| `r5_avalon_noenergy_fail` | ~24s | 带 Avalon 但 `avalon set 1` → `hit 999` → 无法复活 → 试炼失败：`hp=1/77 block=0 energy=0 powers=[]`（Avalon 能量保持 `1/5`、`shieldUsed=False revived=False`）；`trial active=0 failedAt=[OVERGROWTH@2,2] failedHere=1 pending=notice room=MapRoom inProgress=1 hasRunEnded=0` |
| `r5_save_roundtrip` | ~?s | `ToSave(null) → FromSerializable`：①`equal=1 before=[v=1;active=1;round=1;completed=0;act=OVERGROWTH;claimed=;failed=;claiming=0;target=0;granted=0]`；②第 2 轮进行中 `equal=1 before=[…round=2;completed=1…]`；③领取后 `equal=1 before=[v=1;active=0;round=0;completed=0;act=;claimed=OVERGROWTH;failed=;claiming=0;target=0;granted=0]`；之后 `options count=2`（已领取 → 无试炼选项，不能重复领取）|
| `r5_save_probe` | ~29s | 真实落盘：隔离实例 `…\steam\76561199482049486\modded\profile1\saves\current_run.save`（44,125 字节）含 `"save_dict_String": { "grail_trial_state_v1": "v=1;active=1;round=2;completed=1;act=OVERGROWTH;claimed=;failed=;claiming=0;target=0;granted=0" }` |
| `r5_acts` | ~?s | 四幕六轮配置（无 Boss、无重复）：`OVERGROWTH=[1:SLIMES_WEAK:Monster:weak,2:INKLETS_NORMAL:Monster,3:SLITHERING_STRANGLER_NORMAL:Monster,4:BYRDONIS_ELITE:Elite,5:PHROG_PARASITE_ELITE:Elite,6:BYGONE_EFFIGY_ELITE:Elite]`；`HIVE=[BOWLBUGS_WEAK,EXOSKELETONS_NORMAL,SLUMBERING_BEETLE_NORMAL,ENTOMANCER_ELITE,INFESTED_PRISMS_ELITE,DECIMILLIPEDE_ELITE]`；`UNDERDOCKS=[TOADPOLES_WEAK,CULTISTS_NORMAL,GREMLIN_MERC_NORMAL,TERROR_EEL_ELITE,SKULKING_COLONY_ELITE,PHANTASMAL_GARDENERS_ELITE]`；`GLORY=[SCROLLS_OF_BITING_WEAK,AXEBOTS_NORMAL,THE_LOST_AND_FORGOTTEN_NORMAL,MECHA_KNIGHT_ELITE,KNIGHTS_ELITE,SOUL_NEXUS_ELITE]` |
| `r5_relics_personal` | ~?s | 未持有：`[ARTORIA-AVALON_RELIC:Rare, ARTORIA-FAR_AVALON_RELIC:Rare, ETERNAL_FEATHER:Uncommon]`；持 AVALON：`[ARTORIA-FAR_AVALON_RELIC:Rare, CHEMICAL_X:Shop, SLING_OF_COURAGE:Shop]`；持 AVALON+FAR_AVALON：`[TOOLBOX:Shop, DINGY_RUG:Shop, LAVA_LAMP:Shop]`；再加 EXCALIBUR：`[RAZOR_TOOTH:Rare, BRONZE_SCALES:Common, MANGO:Rare]`（Excalibur/Starter 永不出现，个人池 `ArtoriaRelicPool` 优先、共享池 `SharedRelicPool` 补足、无重复、排除已持有）|
| `r5_ui_rest`（窗口 1600×900 Fast） | ~38s | 截图 `round5_shots/r5_rest_options.png`（真实篝火界面：休息 / 锻造 / **圣杯试炼** 三个选项）、`r5_start_notice.png`（开始提示弹窗「圣杯试炼开始。第一轮挑战即将开始。」+ 说明 + 确认）、`r5_combat_round1.png`（第 1 轮真实战斗：3 只史莱姆、手牌、3/3 能量、80/80 HP、Saber 立绘）、`r5_victory_choice.png`（胜利选择弹窗：「第 1 / 6 轮挑战胜利！」+ 待领取奖励 + 失败惩罚说明 + 红「继续挑战」/绿「放弃挑战，领取奖励」）；0 ERROR |
| `r5_ui_card`（窗口） | ~36s | 正式路径（无测试 selector）`claim` 后显示原版选牌界面：`round5_shots/r5_card_choice.png`（横幅「选择一张牌」+ 不动如山 / 直感 / 魔力放出 三张 + 跳过）；`trial state`：`claiming=1 target=1 granted=0 pending=none`（停在等待玩家选择）；0 ERROR |
| `r5_ui_relic`（窗口） | ~59s | 走到第 4 轮领奖、卡牌 `pick 0`、强化 `pick 1` 后显示原版遗物三选一：`round5_shots/r5_relic_choice.png`（横幅「选择一件遗物」+ Avalon / FarAvalon / 磨刀石）；`pending=relicpick[ARTORIA-AVALON_RELIC, ARTORIA-FAR_AVALON_RELIC, WHETSTONE]`；`pick 0` 经反射 `SelectHolder` 在真实界面选中 → `REWARD relic round=4 obtained=ARTORIA-AVALON_RELIC`、`CLAIM finished claimedActs=OVERGROWTH gold=124 hp=80/80`、`state active=0 claimedHere=1`；0 ERROR（首次运行遇 `D3D12 device lost … DXGI_ERROR_DEVICE_REMOVED` 环境问题，重跑成功）|

- 最终构建（`89D0620E…`）复验：`r5_round1_claim`、`r5_full6`（selector 路径）与窗口 `r5_ui_rest`、`r5_ui_card`、`r5_ui_relic`（正式 UI 路径）全部通过 0 ERROR；`r5_save_probe` 落盘 JSON 验证在最终构建前一次编译（同一存档代码，之后仅改 `PickCardAsync` 正式路径）通过；其余逻辑场景均在同一逻辑构建上通过，之后改动仅涉及 `PickCardAsync` 正式路径（selector 路径不变）与测试命令。
- 截图归档：`D:\AI\work\ArtoriaTests\round5_shots\`（`r5_rest_options.png`、`r5_start_notice.png`、`r5_combat_round1.png`、`r5_victory_choice.png`、`r5_card_choice.png`、`r5_relic_choice.png`）。
- 复现：`powershell -NoProfile -ExecutionPolicy Bypass -File D:\AI\work\tools\run-artoria-scenario.ps1 -Name <场景名> [-Windowed -Resolution 1600x900] -TimeoutSec 220 -FastMode Fast`；场景文件 `D:\AI\work\ArtoriaTests\r5_*.txt`，日志同名 `.log`。
- 本轮调试发现的关键坑汇总：`Hook.AfterPreventingDeath` 只调用在 `IterateHookListeners` 里的 preventer（角色模型不在列表 → 需要 `Hook.AfterPreventingDeath` Prefix）；在伤害/死亡调用链内 `await` 弹窗确认会阻塞调用者 → 后台任务；`NGenericPopup` 反射点击后要补 `NModalContainer.Instance.ClearIfOpen(popup)`；直接 `EnterRoom(CombatRoom)` 不经过 `EnterMapPointInternal` 时必须自己 `CombatReplayWriter.RecordInitialState(ToSave(null))`；`ThrowingPlayerChoiceContext` 在 `SignalPlayerChoiceBegun` 抛异常；`NChooseACardSelectionScreen` 经 `CardSelectCmd.FromChooseACardScreen` 在战斗外显示后被取消 → 正式路径自行 `ShowScreen + await CardsSelected()`；`CreatureCmd.LoseMaxHp` 在 HP=0 且新上限为负时会先 Damage 再进死亡 → 用 `SetMaxHp`；ScenarioRunner `shouldSave=false` 不写 `current_run.save` → 需 `saveprobe`；直接从地图界面 `EnterRoom(RestSiteRoom)` 需先 `NMapScreen.Instance?.Close(false)`（等价原生 `ClearScreens`）；`PHROG_PARASITE_ELITE` 先出现 1 个 PhrogParasite，死后才出现 4 个 Wriggler，`trial win` 要循环清场。

---

## 3.15 圣杯试炼改版第一阶段（2027-01-01，入口表现 / 六轮配置 / 基础+额外奖励）

> 本阶段只做入口表现、六轮敌人配置、基础奖励与额外奖励；即时奖励回滚、失败惩罚扩展、台词系统留到第二阶段。核心机制（六轮真实战斗、继续/放弃、失败清空、每幕一次、run 存档、阿瓦隆优先、返回原地图、不推进地图楼层）全部保留。

### 3.15.1 入口表现（仍为原版篝火节点）
- 不改地图生成权重/路线/房间类型，不新增独立地图节点；仅当「本地玩家是阿尔托莉雅（`player.Character is ArtoriaCharacter`）且当前幕尚未成功完成过试炼」时改显示层：
  - 篝火界面 Header：`NRestSiteRoom._Ready` postfix 改标题为「圣杯试炼」；
  - 篝火背景：`NRestSiteRoom._Ready` postfix 在 `BgContainer` 的 index 1 插入 1920×1080 的自定义 `TextureRect`（覆盖原背景层，不遮挡角色容器）；
  - 地图篝火节点图标：`NNormalMapPoint.UpdateIcon` postfix 替换 `_icon`/`_outline` 为 `assets/grail_trial/map_rest_trial(.png/_outline.png)`（`PointType` 仍为 `RestSite`）；
  - 顶栏房间图标悬停 / 地图节点历史悬停：`NTopBarRoomIcon.GetHoverTipPrefixForRoomType` / `NMapPointHistoryHoverTip._Ready` postfix 把 `ROOM_REST` 显示名替换为「圣杯试炼」（`static_hover_tips.GRAIL_TRIAL_REST.*`，不修改原版全局文本）；
  - 选项按钮图标：`NRestSiteButton._Ready` postfix 仅替换 `GrailTrialRestSiteOption` 的图标为 `assets/grail_trial/option_grail_trial.png`（休息/锻造按钮保持原版）。
- 条件不成立（其他角色、或本幕已成功完成）时所有补丁直接返回，原版篝火外观不变；领取完成后 `ShouldShowTrialRestSkin=0`，本幕后续篝火只显示原版休息/锻造。
- 美术资源（`assets/grail_trial/`，运行时 `Image.LoadFromFile` → `ImageTexture`）：`rest_bg.png`（1920×1080 金色圣杯背景）、`map_rest_trial.png`（128×128 地图图标）、`map_rest_trial_outline.png`（轮廓）、`option_grail_trial.png`（128×128 选项图标）。
- 原版休息/锻造仍由 `RestSiteOption.Generate` 原样生成并可用（不替换、不禁用）；试炼失败/成功与入口可用性逻辑沿用既有 `ShouldAddRestSiteOption` / `IsRestSiteOptionEnabled`（每幕成功一次后入口关闭；同一处失败禁用；失败不算完成）。
- 文案精简：入口描述改为「六轮连续挑战。每轮胜利后可选择继续或领取奖励；失败则失去未领取的奖励。」；开始提示只保留一句进度说明；每轮胜利弹窗只列「本轮奖励（基础/额外）」+继续/领取选择；完成提示只一句。

### 3.15.2 六轮遭遇配置（四幕；保留每幕独立配置）
| 轮次 | 强度目标 | Overgrowth | Hive | Underdocks | Glory |
|---|---|---|---|---|---|
| 1 | 强于普通小怪、弱于精英 | `FLYCONID_NORMAL`（原版普通：LeafSlimeM+Flyconid，≈81HP） | `BOWLBUGS_NORMAL`（原版普通三怪，≈108HP） | `CORPSE_SLUGS_NORMAL`（原版普通三怪，≈78HP） | `SCROLLS_OF_BITING_NORMAL`（原版普通四怪，≈132HP） |
| 2 | 强于普通小怪、弱于精英 | `OVERGROWTH_CRAWLERS`（原版普通：ShrinkerBeetle+FuzzyWurmCrawler，≈95HP） | `CHOMPERS_NORMAL`（原版普通双怪，≈124HP） | `CULTISTS_NORMAL`（原版普通双怪，≈91HP） | `CONSTRUCT_MENAGERIE_NORMAL`（原版普通三怪，≈185HP） |
| 3 | 强于精英、弱于 Boss | `GRAIL_TRIAL_OVERGROWTH_R3` = Byrdonis + LeafSlimeM + Flyconid（≈163HP） | `GRAIL_TRIAL_HIVE_R3` = Entomancer + SpinyToad（≈262HP） | `GRAIL_TRIAL_UNDERDOCKS_R3` = TerrorEel + SludgeSpinner（≈178HP） | `GRAIL_TRIAL_GLORY_R3` = SoulNexus + 4×ScrollOfBiting（≈366HP） |
| 4 | 强于精英、弱于 Boss | `GRAIL_TRIAL_OVERGROWTH_R4` = Byrdonis + BygoneEffigy（≈209HP） | `GRAIL_TRIAL_HIVE_R4` = InfestedPrism + 2×Chomper（≈285HP） | `GRAIL_TRIAL_UNDERDOCKS_R4` = TerrorEel + SkulkingColony（≈215HP） | `GRAIL_TRIAL_GLORY_R4` = MechaKnight + 4×ScrollOfBiting（≈432HP） |
| 5 | 强于精英、弱于 Boss | `GRAIL_TRIAL_OVERGROWTH_R5` = Byrdonis + BygoneEffigy + LeafSlimeM + Flyconid（≈290HP） | `GRAIL_TRIAL_HIVE_R5` = Entomancer + InfestedPrism（≈306HP） | `GRAIL_TRIAL_UNDERDOCKS_R5` = TerrorEel + 3×CorpseSlug（≈218HP） | `GRAIL_TRIAL_GLORY_R5` = MechaKnight + FrogKnight（≈491HP） |
| 6 | 层底 Boss 强度 | `THE_KIN_BOSS`（原版 Boss：KinPriest 190 + 2×KinFollower 58，≈306HP） | `KAISER_CRAB_BOSS`（原版 Boss：Crusher 209 + Rocket 199，≈408HP） | `WATERFALL_GIANT_BOSS`（原版 Boss，≈240HP） | `QUEEN_BOSS`（原版 Boss：Queen 400 + TorchHeadAmalgam 199，≈599HP） |

- 第 1、2 轮直接取当前幕原版普通遭遇；第 3–5 轮为 `src/Trial/GrailTrialCompositeEncounters.cs` 的 12 个「合法遭遇组合」自定义 `EncounterModel`（RoomType=Elite、无场景槽位 slot=null、自动站位）：只把同一幕原版怪物组合进同一场战斗，**不修改任何单个敌人属性（不加力量、不加生命、不改意图）**；避开依赖槽位/场景的怪物（Wriggler/Myte/Exoskeleton/PhantasmalGardener/TwoTailedRat/Ovicopter/Fabricator 等）与固定槽位召唤。
- 强度理由（按普通难度 HP 与意图/机制，来自 `artoria trial encs` 实机盘点与怪物源码）：
  - Overgrowth：单精英 82/127HP；R3 163（+28% vs 最强精英，带 3×3/17 重击与虚弱减益）、R4 209（+65%，Bygone Effigy 的 Slow+力量成长）、R5 290（+128%，三组叠加），R6 TheKin 306 且含 Boss 机制（KinPriest 力量/仪式/3×3）。
  - Hive：单精英 129/145/161HP；R3 262、R4 285、R5 306（约 1.6–1.9×最强精英；Entomancer 的 3×多段+18 重击与增益、InfestedPrism 15×2+易伤、SpinyToad 23+17+荆棘、Chomper Dazed 状态），R6 KaiserCrab 408（双 Boss：Crusher/Rocket 的 Plating、CrabRage、Surrounded）。
  - Underdocks：单精英 75/112/140HP；R3 178、R4 215、R5 218（+27%/+54%/+56% vs 最强精英；TerrorEel 16 点攻击+3×多段+增益/易伤、SkulkingColony 14/14/9/7 多段+硬壳、CorpseSlug 虚弱减益），R6 WaterfallGiant 240（Boss）。
  - Glory：单精英 234/276/300HP；R3 366、R4 432、R5 491（约 1.2–1.6×最强精英；SoulNexus 29 重击+6×多段、MechaKnight 25/8/35 重击+Burn、FrogKnight 21/13/35 重击、4×ScrollOfBiting），R6 Queen 599（双 Boss）。
- 第 6 轮直接使用当前幕原版 Boss 遭遇（无跨幕敌人）；为不触发原版 Boss 房间的地图进度/解锁/结算：新增 `GrailTrialCombatProgressPatch`（`SaveManager.UpdateProgressAfterCombatWon` Prefix：`IsTrialCombat(room)` 时跳过；否则走原版）。原版 `ProgressSaveManager.UpdateAfterCombatWon` 的 Boss 分支会对 `ArtoriaCharacter` 在 `CheckFifteenBossesDefeatedEpoch` 抛 `ArgumentOutOfRangeException`，并会解锁 Epoch；跳过可避免。试炼不经过 `EnterMapPointInternal`/`EnterMapCoord`，不修改地图层数/坐标/历史；不调用原版 `OfferRoomEndRewards`；`RunManager.WinTime` 仅在终幕且 `CurrentMapCoord==BossMapPoint.coord` 的极端巧合下才受 Boss 判定影响（试炼坐标是篝火坐标，正常不相等；见已知限制）。
- 未知/模组 Act 兜底：`FallbackEncounter` 第 6 轮优先取该 Act 自己的 Boss 遭遇，其余按弱普通→普通→精英取 6 个不同遭遇（不跨幕）。
- 调试盘点：`artoria trial encs`（四幕全部原版遭遇的怪物构成/HP/金币范围，写 godot.log `ENCS` 行）；`artoria trial acts`（四幕六轮配置）。

### 3.15.3 基础奖励与额外奖励
**基础奖励（按轮次档位，复用原版奖励部件与随机规则）**

| 轮次 | 档位 | 生成（复用原版） |
|---|---|---|
| 1、2 | 普通小怪档 | 金币（该轮原版遭遇 `MinGoldReward..MaxGoldReward`，默认 10–20）；药水（`player.PlayerOdds.PotionReward.Roll(player, Monster)`）；卡牌三选一（`CardReward(CardCreationOptions.ForRoom(player, Monster).WithFlags(IsFromCombat),3,player)`） |
| 3–6 | **Boss 档** | 金币 100（`GrailTrialConfig.GetEncounter(act,6)` 原版 Boss 遭遇的 `MinGoldReward/MaxGoldReward`）；药水（`PotionRewardOdds.Roll(player, Boss)`）；卡牌三选一（`ForRoom(player, Boss)` → 三张稀有（Rare）卡） |

- 生成实现：`RollBaseRewardsAsync` →（`Hook.TryReplaceDefaultRoomRewards` 不为真时）`BuildTierRewards`（普通/Boss 分支与原版 `RewardsSet.GenerateRewardsFor` 的对应分支同部件，仅档位按轮次）→ `new RewardsSet(player).EmptyForRoom(room).WithCustomRewards(list)` → `await set.GenerateWithoutOffering()`（原版 `Populate` 与奖励修改 hooks）；另把 `room.ExtraRewards` 仅对最后一轮（`_state.Round`）附加。**不调用** `Reward.Offer()`/`OfferRoomEndRewards`，不显示原版战斗奖励屏、不离开试炼、不推进地图/触发结算。
- 发放：`GrantBaseRewardsAsync` 处理生成结果：`GoldReward.Amount` → `PlayerCmd.GainGold`；`PotionReward.Potion` → `PotionCmd.TryToProcure`（药水满时记录跳过）；`CardReward.Cards` → 原版 `NChooseACardSelectionScreen` 三选一（测试路径 `TrialCardSelector`）→ `CardPileCmd.Add(deck)`；`RelicReward` → `RelicCmd.Obtain`；未知类型尝试 `Reward.SelectUnsynchronized`。
- 发放时机本阶段沿用「胜利后选择继续（暂不发放）/结束试炼或第 6 轮完成后按已完成轮次依次发放」；**每轮独立**（`GrantRoundRewardAsync = GrantBaseRewardsAsync + GrantExtraRewardAsync`），为第二阶段即时发放/失败回滚预留 `GrailTrialState.ExtraChoices` 记录（当前记录第 1、2 轮二选一：`extras=1:heal,2:upgrade`，随 run 扩展存档持久化；成功领取后暂保留在状态串中直到下次开始新挑战）。

**额外奖励（每轮一项）**

| 轮次 | 额外奖励 | 实现（尽量复用原版） |
|---|---|---|
| 1、2 | 强化卡牌 / 恢复生命 二选一 | 原版 `NGenericPopup`（yes=恢复生命、no=强化卡牌；`AskHealOrUpgradeAsync`，测试用 `artoria trial extra heal` / `extra upgrade`）；恢复生命用 `HealRestSiteOption.GetHealAmount(player)`（最大生命 30%，受原版 hooks 修正）→ `CreatureCmd.Heal` → `Hook.AfterRestSiteHeal`；强化用原版 `CardSelectCmd.FromDeckForUpgrade`（复用旧 `GrantUpgradeAsync`，不触发 `AfterRestSiteSmith`） |
| 3 | 罕见卡牌三选一 | `RollRarityCardRewardCards(player, CardRarity.Uncommon)`：`CardCreationOptions(角色牌池, Source=Other, RarityOdds=Uniform, filter: Rarity==Uncommon)` + `NoUpgradeRoll|NoRarityModification` → 原版 `CardFactory.CreateForReward(player,3,options)` → 原版选牌界面三选一 → 牌组 |
| 4 | 获得一个遗物 + 删除一张卡牌 | 遗物：`BuildRelicCandidates(player,1)`（`ArtoriaRelicPool` 个人池未持有+`IsAllowed`+合法稀有度优先，按 `PlayerRng.Rewards` 洗牌取 1；不足用 `SharedRelicPool` 补）→ `RelicCmd.Obtain`（不三选一）；删牌：原版 `CardSelectCmd.FromDeckForRemoval(CardSelectorPrefs(RemoveSelectionPrompt,1){Cancelable,RequireManualConfirmation})` → `CardPileCmd.RemoveFromDeck` |
| 5 | 稀有卡牌三选一 | 同第 3 轮，`CardRarity.Rare`（三候选全为 Rare） |
| 6 | 遗物三选一 | `BuildRelicCandidates(player,3)`（个人优先、共享补足、排除已持有/Starter/非法）→ 原版 `NChooseARelicSelection.ShowScreen` + `RelicsSelected` → `RelicCmd.Obtain`（复用旧 `PickRelicAsync`/`GrantRelicAsync`） |

- 遗物候选规则沿用旧实现（`BuildRelicCandidates`）：个人池 `player.Character.RelicPool`（`ArtoriaRelicPool`）→ `GetUnlockedRelics(player.UnlockState)` 中未持有、`IsAllowed(runState)`、稀有度 Common/Uncommon/Rare/Shop 的遗物（排除 Starter 如 Excalibur）→ `player.PlayerRng.Rewards` 洗牌 → 不足用 `SharedRelicPool`（普通共享池）合法遗物补足；不出现其他角色专属池、不重复、不从任何原奖励池删除遗物、不改稀有度。实测候选：未持有 → `[AVALON, FAR_AVALON, ETERNAL_FEATHER]`；已持 Avalon → `[FAR_AVALON, CHEMICAL_X, SLING_OF_COURAGE]`；两者都有 → 共享池 3 件；含 Excalibur 仍不出现。
- 选牌稀有度实测：第 3 轮额外 `Uncommon` 候选全为 Uncommon；第 5 轮额外 `Rare` 候选全为 Rare；第 3–6 轮基础 Boss 档卡牌三选一全为 Rare。
- 完成提示（第六轮胜利）：自动 `ShowNoticeAsync("圣杯试炼完成。…请领取全部奖励并选择一件最终遗物。")` → 自动按 1..6 轮依次发基础+额外奖励 → 最终遗物三选一 → 完成并标记本幕已领取、返回地图（`ProceedFromTerminalRewardsScreenAsync`）。

### 3.15.4 技术实现与文件
- 新增 `src/Trial/GrailTrialCompositeEncounters.cs`：`GrailTrialCompositeEncounter` 抽象基类（`RoomType=Elite`、`IsWeak=false`、`ShouldGiveRewards=true`、`AllPossibleMonsters`、`GenerateMonsters()` 以 `slot=null` 生成 mutable 怪物）+ 12 个具体组合类（`GrailTrialOvergrowthR3..R5`、`GrailTrialHiveR3..R5`、`GrailTrialUnderdocksR3..R5`、`GrailTrialGloryR3..R5`）；由 `ModelDb.AllAbstractModelSubtypes`（含 `ReflectionHelper.GetSubtypesInMods<AbstractModel>`）自动注册，`ModelDb.Encounter<T>()` 可取到。
- 新增 `src/Trial/GrailTrialAppearance.cs`：`GrailTrialAppearance`（资源路径、`LoadTexture`、反射字段助手、`CurrentRun`）+ 5 个 Harmony patch（`NRestSiteRoom._Ready`、`NNormalMapPoint.UpdateIcon`、`NTopBarRoomIcon.GetHoverTipPrefixForRoomType`、`NMapPointHistoryHoverTip._Ready`、`NRestSiteButton._Ready`）。
- 改写 `src/Trial/GrailTrialConfig.cs`：新 `ExtraRewardKind` 枚举、`BaseRewardRoomType/ExtraRewardForRound/BaseRewardDescription/ExtraRewardDescription`、四幕六轮遭遇表（原版普通 / 复合组合 / 原版 Boss）、`FallbackEncounter`（未知 Act 第 6 轮取 Boss）；移除旧固定 `Rewards`/`RewardKind`/`StrengthBonusForRound`/第 6 轮 +2 力量。
- 改写 `src/Trial/GrailTrialManager.cs`：`GrailTrialState` 增加 `ExtraChoices`（序列化 `extras=`，旧档无该字段默认空，向后兼容）；`ShouldShowTrialRestSkin`；`RewardsSummary/VictoryText/FinalVictoryText` 新文案；`AskHealOrUpgradeAsync`/`TryCompleteExtraChoice`/`_pendingExtra`（`DescribePending` 增 `extra`）；`LaunchRoundAsync` 去掉力量加成；`GrantRoundRewardAsync = GrantBaseRewardsAsync + GrantExtraRewardAsync`；新增 `RollBaseRewardsAsync`/`BuildTierRewards`/`DescribeRewardSet`/`GrantBaseRewardsAsync`/`GrantExtraRewardAsync`/`RecordExtraChoice`/`GrantHealAsync`/`GrantRarityCardChoiceAsync`/`RollRarityCardRewardCards`/`GrantSingleRelicAsync`/`GrantRemoveCardAsync`；保留 `PickCardAsync`/`GrantUpgradeAsync`/`BuildRelicCandidates`/`PickRelicAsync`/`GrantRelicAsync`/失败保护/存档逻辑。
- 修改 `src/Patches/GrailTrialPatches.cs`：新增 `GrailTrialCombatProgressPatch`（`SaveManager.UpdateProgressAfterCombatWon` Prefix：试炼战斗跳过原版进度/解锁更新）。
- 修改 `src/Testing/ArtoriaConsoleCmd.cs`：`state` 增 `extras=[...]`；`desc` 改新表输出（`baseTiers`/`extras`/`encounters`）；新增 `extra <heal|upgrade>`、`skinprobe`、`encs`（四幕遭遇盘点，godot.log `ENCS` 行）；`acts` 输出含新复合遭遇与 Boss。
- 新增美术资源 `assets/grail_trial/{rest_bg.png(1920x1080), map_rest_trial.png(128x128), map_rest_trial_outline.png(128x128), option_grail_trial.png(128x128)}`；生成脚本 `D:\AI\work\ArtoriaTests\make_grail_assets.ps1`（仓库外）。
- 最终构建：`Artoria.dll` **290,304 字节**，SHA-256 **0AACAC2C90AB2255099432DF38271C672A82D8874C61BB65BC2C88D4796CC2C3**；`dotnet build src\Artoria.csproj -c Release` 0 错误（仅既有 `MSB3539`）。

### 3.15.5 本阶段已知限制
- 发放时机仍是「结束试炼/第 6 轮后按轮次依次发放」，**不是**每轮胜利后立即发放；失败回滚、即时发放留第二阶段（本轮未实现；`ExtraChoices` 仅为预留记录）。
- 原版 `Reward.Offer()` 的领取界面未复用：基础奖励被拆成原版部件逐个发放（金币/药水直接发；卡牌仍用原版三选一屏；药水满时该药水奖励记录跳过、不会替换已有药水）。「额外第 1、2 轮二选一」为自建 `NGenericPopup`，复用原版回血数值/升级界面。
- 第 4 轮遗物按需求「获得一个遗物」实现为**直接获得 1 个**（`BuildRelicCandidates(player,1)` 洗牌取首个，个人优先），不是三选一；第 6 轮才是三选一。
- 试炼战斗（尤其第 6 轮 Boss 遭遇）**完全跳过** `SaveManager.UpdateProgressAfterCombatWon`（遭遇统计、Boss 解锁 Epoch 都不记录/不触发）；非 Boss 轮次也不再记录遭遇胜利统计。`RunManager.WinTime` 的终幕 Boss 判定理论上有极小概率与地图 Boss 坐标重合（试炼不改坐标，正常不相等）；音乐/其它只读 `RoomType.Boss` 的模组 hook 可能感知第 6 轮为 Boss 房。
- 复合遭遇的 `RoomType=Elite`、无场景槽位；因此 `PotionReward`/`CardReward` 的 hooks 若按真实 RoomType 判断，会看到 Elite 而非档位（档位只用于生成部件）；`Hook.TryReplaceDefaultRoomRewards`/`ModifyRewards` 仍按原版传入当前战斗房间。
- 地图上篝火节点的「名称」只在悬停/历史悬停/顶栏悬停改文本（地图上的节点没有常驻名字文本）；篝火界面 Header 改为「圣杯试炼」。局部文本按条件替换，未改任何全局本地化表条目。
- 美术为程序化生成的占位风（金色圣杯背景/图标），如需更高品质可替换同名 PNG（无需改代码）。
- 窗口测试里 `artoria model` 后角色立绘仍显示铁甲（ScenarioRunner 既有测试环境现象，与本轮改动无关）；篝火外观补丁本身工作（见 `r6_ui_rest` 截图/日志）。
- 需要人工确认：真实以阿尔托莉雅新档进篝火看名称/图标/背景与点击原版休息/锻造；地图节点图标与悬停文本的完整真机观感；真实跨进程读档后领取流程；多人联机不支持/未测。

## 6.16 第六轮测试记录（圣杯试炼改版第一阶段，2027-01-01）
> 最终构建 `Artoria.dll` **290,304 字节**，SHA-256 **0AACAC2C90AB2255099432DF38271C672A82D8874C61BB65BC2C88D4796CC2C3**；`dotnet build src\Artoria.csproj -c Release` 0 错误（仅既有 MSB3539）。场景文件 `D:\AI\work\ArtoriaTests\r6_*.txt`；日志同名 `.log` 与 `.godot.log`；截图 `D:\AI\work\ArtoriaTests\round6_shots\`。

| 场景 | 耗时 | 关键结果（headless 除注明外；全部 `Scenario completed successfully` + `ERROR/Exception lines: 0`） |
|---|---|---|
| `r6_encs_probe` | 17s | `artoria trial encs` 输出 80 个原版遭遇 ENCS 行（`ArtoriaTests\encs_report.txt`；各遭遇怪物构成/HP/金币范围）；清点四幕原版遭遇与 Boss（`TheKinBoss` 306HP、`KaiserCrabBoss` 408、`WaterfallGiantBoss` 240、`QueenBoss` 599 等） |
| `r6_acts` | 21s | `ACTS`：四幕六轮 `1:FLYCONID_NORMAL:Monster ... 3:GRAIL_TRIAL_OVERGROWTH_R3:Elite ... 6:THE_KIN_BOSS:Boss`（Hive：BOWLBUGS_NORMAL/CHOMPERS_NORMAL/R3–R5/KAISER_CRAB_BOSS；Underdocks：CORPSE_SLUGS_NORMAL/CULTISTS_NORMAL/R3–R5/WATERFALL_GIANT_BOSS；Glory：SCROLLS_OF_BITING_NORMAL/CONSTRUCT_MENAGERIE_NORMAL/R3–R5/QUEEN_BOSS），自定义遭遇已注册；`desc`：baseTiers=[1:Monster,2:Monster,3:Boss,4:Boss,5:Boss,6:Boss]，extras=[1:HealOrUpgrade,2:HealOrUpgrade,3:UncommonCardChoice,4:RelicAndRemoveCard,5:RareCardChoice,6:RelicChoice]；`options count=3`（休息/锻造/圣杯试炼 enabled=1）；`skinprobe shouldShow=1 assets=1` |
| `r6_flow_round1` | 26s | 第1轮 `FLYCONID_NORMAL`（Monster）；win→decision；claim→`BASE-ROLL round=1 tier=Monster rewards=[Gold:17 | Card(Common/Uncommon×2)]`；gold 99→116；pending=cardpick（3 选 1） |
| `r6_round1_heal` | 30s | 先受伤至 68/80；基础卡 `pick 0` → deck 10→11、pending=extra；`extra heal` → hp 74→80（原版 30% 回血）、额外记录 `extras`；granted=1 后 `claimedActs=[OVERGROWTH]`、`canOffer=0 enabled=0`；结算后 hp 80/80、gold 116 |
| `r6_round1_upgrade` | 32s | `extra upgrade` → pending=cardpick(11 张牌组，含新卡) → `pick 1` → `REWARD upgrade card=STRIKE_IRONCLAD level=1`；`upgradedCount=1`、granted=1；证明二选一可走强化分支 |
| `r6_round3_claim` | 47s | 连续 3 轮到 `GRAIL_TRIAL_OVERGROWTH_R3`（Elite、trialCombat=1）；claim 从第1轮补发：BASE-ROLL r1 tier=Monster Gold 17（修正后不再误用最后一轮金币）、r2 Gold 20、r3 tier=Boss `[Gold:100 | Potion:GIGANTIFICATION_POTION | Card(Rare×3)]`；额外 r1/r2 heal、r3 `Uncommon` 3 张（COUNTER_STANCE_CARD/MANA_BURST_CARD/KNIGHTS_COUNTER_CARD 全 Uncommon）→ 选 1；最终 gold 99→236、deck 10→14、claimedActs=[OVERGROWTH] |
| `r6_round4_claim` | 56s | 连续 4 轮到 `GRAIL_TRIAL_OVERGROWTH_R4`（Byrdonis+BygoneEffigy）；claim：r1–r4 依次发放；r4 tier=Boss `[Gold:100 | Potion:BLESSING_OF_THE_FORGE | Card(Rare×3)]`；额外 `singleRelic obtained=ARTORIA-AVALON_RELIC`（个人池优先）+ `removeCard removed=STRIKE_IRONCLAD`（牌组 15→14）；gold 99→336（17+20+100+100）、claimedActs=[OVERGROWTH]；`extras=[1:heal,2:heal]` |
| `r6_full6` | 77s | 六轮：`FLYCONID_NORMAL → OVERGROWTH_CRAWLERS → GRAIL_TRIAL_OVERGROWTH_R3 → R4 → R5 → THE_KIN_BOSS`；第 6 轮 `roomType=Boss trialCombat=1`（真实 Boss 遭遇，无异常/0 ERROR，证明进度补丁生效）；第 6 轮完成提示→ok→自动领 1..6 轮；基础 r3–r6 全为 `tier=Boss`（各 Gold 100 + 药水有时掉落 + 3 张 Rare 卡，r6 无药水掉落符合 Boss 概率）；额外 r3 Uncommon 3 张、r4 Avalon+删 1 牌、r5 Rare 3 张、r6 `relicpick[FAR_AVALON, CANDELABRA, BOWLER_HAT]`（不含已持有 AVALON）；最终 gold 536（99+17+20+100×4）、deck 17、relics `[BURNING_BLOOD, AVALON, FAR_AVALON]`、claimedActs=[OVERGROWTH]；最终构建复验通过 |
| `r6_skin_after_claim` | 32s | 领取前 `skinprobe shouldShow=1`；领取成功后 `shouldShow=0`、`options count=2`（只剩休息/锻造 enabled=1），进入 RestSiteRoom 后 `shouldShow=0` → 完成后外观恢复原版、入口关闭 |
| `r6_ui_rest`（窗口 1600×900 Fast） | 26s | 截图 `round6_shots/r6_rest_trial.png`：篝火界面 Header「圣杯试炼」、金色圣杯背景（1920×1080 TextureRect 在 BgContainer index1）、三个选项：休息（原版绿床图标）、锻造（原版锤砧图标）、圣杯试炼（自定义圣杯图标）；日志 `APPEARANCE rest applied title=圣杯试炼 bg=1`、`APPEARANCE option icon applied`、0 ERROR |
| `r5_*` 回归（失败/阿瓦隆/存档/遗物） | 20–54s | `r5_fail_round1`：hp 1/77、failedAt=OVERGROWTH@3,3、canOffer=1 enabled=0；`r5_fail_round4`：hp 1/70；`r5_fail_round6`（第 6 轮现为真实 Boss 遭遇）：hp 1/64、failedAt、不触发游戏结束；`r5_avalon_revive_trial`：Avalon 优先复活 energy 0/5 revived=True shieldUsed=True hp 20/80、trial active=1 round=1 继续、round2 hp 26/80；`r5_avalon_noenergy_fail`：energy 1/5→不复活→trial active=0 hp 1/77；`r5_save_roundtrip` 3 次 `equal=1`（状态串含 `extras=`）；`r5_save_probe`：落盘 `current_run.save` 44,134 字节，`grail_trial_state_v1` 含 `v=1;active=1;round=2;completed=1;...;extras=`；`r5_relics_personal`：个人遗物优先/排除已持有/补足共享池一致 |
- 已发现并修复的坑：
  1. 领取历史轮次时 `run.CurrentRoom` 是最后一轮房间：不能拿 `room.Encounter.MinGoldReward/MaxGoldReward` 给前面普通轮，普通档金币必须用 `GrailTrialConfig.GetEncounter(run.Act, round)`（否则 r1 曾出现 +42/+45 的错误金币）；`BuildTierRewards` 因此改为按轮次取遭遇。
  2. `room.ExtraRewards` 属于最后一轮房间：只对 `round == _state.Round` 附加，不能每轮重复。
  3. `NRestSiteButton._icon` 在 `Create` 返回时尚未赋值（在 `_Ready→Reload` 才设置）→ 自定义选项图标必须在 `NRestSiteButton._Ready` Postfix 改。
  4. `BgContainer` 子节点的 `Control.Size` 在 `_Ready` 为 0（依赖后续布局/锚点）→ `SetAnchorsAndOffsetsPreset(FullRect)` 得到的 TextureRect size 仅 0.45×0.45、不可见；显式设 `Size=1920×1080` 并插在 `BgContainer` 的 index 1（原背景之上、角色容器之下）后窗口截图可见。
  5. 直接用原版 Boss 遭遇（RoomType=Boss）时，`SaveManager.UpdateProgressAfterCombatWon`→`ProgressSaveManager.UpdateAfterCombatWon` 的 Boss 分支会对自定义角色走到 `CheckFifteenBossesDefeatedEpoch` 并抛出 `ArgumentOutOfRangeException`（它只枚举原版角色）；需要在 `SaveManager.UpdateProgressAfterCombatWon` Prefix 对 `IsTrialCombat(room)` 返回 false（`GrailTrialCombatProgressPatch`）。
  6. 自定义 `EncounterModel` 会被 `ModelDb` 自动注册（`ModelDb.AllAbstractModelSubtypes` 包含 `ReflectionHelper.GetSubtypesInMods<AbstractModel>`），`ModelDb.Encounter<GrailTrialX>()` 可直接获取；复合遭遇以 `slot=null` 生成并避开依赖槽位的怪物（Myte/Exoskeleton/PhantasmalGardener/TwoTailedRat/Ovicopter/Wriggler/Fabricator 等）。
- 复现：`powershell -NoProfile -ExecutionPolicy Bypass -File D:\AI\work\tools\run-artoria-scenario.ps1 -Name <场景名> [-Windowed -Resolution 1600x900] -TimeoutSec 260 -FastMode Fast`；`r6_*` 场景与本轮所有新资产在 `D:\AI\work\ArtoriaTests\`（仓库外，未提交）。
- 注意：`r5_smoke`、`r5_round1_claim`、`r5_round2_claim`、`r5_round4_claim`、`r5_full6`、`r5_ui_*` 等第五轮场景断言的是旧固定奖励表（等待领取的卡牌/金币/强化/遗物顺序），已被本轮 `r6_*` 场景取代，属于历史记录、不再代表当前规则；可继续复用的旧回归场景是 `r5_fail_*`、`r5_avalon_*`、`r5_save_*`、`r5_relics_personal`。

## 3.16 圣杯试炼改版第二阶段（2027-01-01：即时奖励 / 独立奖励记录与失败回滚 / 完整台词）

> 需求：`D:\AI\work\任务要求.md`《圣杯试炼改版·第二阶段：即时奖励、失败回滚与完整台词》。本阶段只改即时发奖、奖励撤回、失败结算、连续失败计数、台词与 UI 文案；六轮真实战斗、四幕遭遇表、奖励档位（普通/Boss）、额外奖励配置、遗物池规则（ArtoriaRelicPool 优先/合法性过滤）、篝火外观全部保持 3.15 第一阶段不变。3.15.3 旧发放时机、3.15.5 旧限制（HP 留 1、无回滚、无台词）均已被本节取代。

### 3.16.1 即时奖励流程与可恢复状态机
1. 每轮战斗胜利 → `GrailTrialRoundRewardPatch`（`CombatRoom.OfferRoomEndRewards` Prefix）接管 → `OnRoundWonAsync`：`CompletedRounds = max(CompletedRounds, Round)` 并保存。
2. `RunRewardFlowAsync`：若本轮尚无奖励记录 → `EnsureRoundRewardsAsync` 生成并记录（原版 `RewardsSet.GenerateWithoutOffering` / `BuildTierRewards` / `RollRarityCardRewardCards` / `BuildRelicCandidates` 全部沿用第一阶段配置与随机规则）→ 保存。
3. 逐项处理 `pending → granting → granted`：
   - 金币：`PlayerCmd.GainGold`，记录实际入账（after−before）。
   - 药水：`PotionCmd.TryToProcure`（药水栏满 → skipped，不替换已有药水），成功记槽位。
   - 基础/额外卡牌三选一：按候选快照重建并显示原版三选一（可跳过 → skipped）；选中后才把状态置 granting，`CardPileCmd.Add(chosen, Deck)` 成功后 granted，记录牌组索引。
   - 第 1/2 轮额外 `choice`：原版二选一弹窗（恢复生命 / 强化卡牌）→ 记录 choice 后转为 `heal` 或 `upgrade` 项；强化走原版 `CardSelectCmd.FromDeckForUpgrade`（可取消）→ `CardCmd.Upgrade`（必要时 `UpgradeInternal` 兜底）并记录目标卡快照/强化前等级。
   - 第 3 轮罕见 / 第 5 轮稀有：同卡牌三选一（`RollRarityCardRewardCards` 配置不变）。
   - 第 4 轮：单遗物（`BuildRelicCandidates(player,1)[0]` → `RelicCmd.Obtain`，不三选一）+ 删牌（`CardSelectCmd.FromDeckForRemoval` 可取消 → `CardPileCmd.RemoveFromDeck`，保存被删卡完整快照与删除前索引、删后牌组长度）。
   - 第 6 轮：基础三选一 + 遗物三选一（`PickRelicAsync` → `RelicCmd.Obtain`）。
4. 本轮所有记录都终结（granted/skipped）后：
   - 第 1–5 轮：抽本轮胜利台词（前期/中期/临门一脚池），显示 `VictoryDialogText`：「第 X / 6 轮胜利！」+「本轮已获得奖励」清单（来自实际发放记录）+「继续挑战 / 结束试炼，保留奖励」+「台词」。
     - 继续挑战（`TryCompleteDecision(false)`）：`Round=next` 保存 → 抽开始/挑衅台词并显示 `RoundStartText` 提示（一次确认）→ `LaunchRoundAsync(next)`。
     - 结束试炼（`TryCompleteDecision(true)`）：`FinishTrialSuccessAsync`：不再发奖、不撤回；`ClaimedActs+=本幕`、清空进行中进度与记录、连败清零 → 保存 → 抽放弃池台词显示 `EndTrialText` 提示（确认）→ 返回地图。已获得的金币/卡/药水/遗物/强化/删牌全部保留。
   - 第 6 轮：`CompleteTrialSuccessAsync`：全部奖励已发 → `ClaimedActs+=本幕`、清空进度、连败清零、记录清空 → 保存 → 抽全通彩蛋台词显示 `FinalVictoryText`（突出全通与最终遗物三选一已完成）→ 确认后返回地图。不再有「是否领取」的选择。
   - `RunRewardFlowAsync` 有重入保护（`_rewardFlowRunning` + 已有挂起界面时跳过）；只有记录中无 pending/granting 项才会进入决策，所以「本轮奖励没处理完」不可能进入下一轮。
- 中断与幂等：每个需要交互的步骤在选择完成时保存；每个发放动作前先置 granting 并保存（若此时崩溃，读档时资源尚未变，重放一次）；发放成功立即在内存置 granted（其后任何自动保存都一致）并保存。已终结项后续流程一律跳过 → 不重复发奖/不重复扣。
- 读档恢复：`src/Patches/GrailTrialLoadPatches.cs`（Harmony Postfix on `NGame.LoadRun`）在真实读档进入游戏后（等 LoadRun 完成 + 200ms）调用 `TryResumeAfterLoadAsync`：
  - `failphase=processing` → `DriveFailureAsync` 续做回滚/扣血/回满/提示；
  - `failphase=notice` → 重新显示失败提示并等待确认；
  - `Active 且 CompletedRounds>=Round` → `RunRewardFlowAsync` 续做发奖/重新显示选牌或决策（读档后回到篝火也一样）；
  - `Active 且 CompletedRounds<Round`（本轮战斗未胜利）→ 保持既有行为：玩家在篝火点「圣杯试炼」重新进入本轮战斗（`ResumeActiveChallengeAsync`）；若本轮已胜利则点击后进入奖励流程。
- `IsRestSiteOptionEnabled` 在 `failphase=processing/notice` 时一律 false：回滚/失败提示未结束前任何篝火都不能开新挑战，不能绕过回滚。

### 3.16.2 独立奖励记录（Run 级扩展存档）
- 新增 `src/Trial/GrailTrialRewards.cs`（`GrailTrialManager` partial），`TrialRewardRecord` 每轮每项一条：`Id`（稳定奖励 ID：`c{挑战序号}-r{轮}-{kind}-{序号}`）、`Round`、`Kind`（gold/potion/card/relic/upgrade/remove/heal/choice）、`Source`（base/extra）、`Status`（pending→granting→granted；回滚 granting→revoking→revoked；skipped=玩家取消/未获得；consumed=已使用或已不持有的不可撤回边界）、`Choice`、`ModelKey`（卡牌/遗物/药水完整 ModelId 字符串）与 `ModelId`（Entry）、`Amount`、`Index`（定位：Deck 索引 / 遗物索引 / 药水槽位）、`BeforeLevel`、`PickedIndex`、`Candidates`（卡牌为 `SerializableCard` 的完整快照 JSON；遗物为 ModelId 列表）、`TargetJson`（强化前/删除时的完整 `SerializableCard` 快照）、`DeckCountAfter`、`LinkedRemoveId`、`ActualRevoked`、`Summary`、`Detail`。
- 状态字段（`GrailTrialState`，`grail_trial_state_v1` 字符串 `v=2`）：新增 `challenge`、`streak`、`failphase`、`failround`、`failline`、`rewards`（Base64Url(JSON List<TrialRewardRecord>)）、`lines`（Base64Url(JSON 台词轮换队列)）、`lastvictory/laststart/lastend/lastfinal/lastfailtext`（Base64Url，调试/测试核对用）；`extras`（ExtraChoices）只保留作旧档兼容/历史信息。旧 `v=1` 读取时将旧 `claiming/target/granted` 置 0（不沿用第一阶段旧领奖状态），保留 ClaimedActs/FailedAt。
- 定位一致性：`GetSave`（每次存档，包括游戏自动保存）与 `SaveAsync` 保存前都会 `RefreshRewardLocators`：进程内优先按对象引用刷新索引；读档后按存档索引 + Id 指纹解析一次并缓存引用。**删除卡牌时**在删除当下按对象引用确认同一张卡上的其它记录（如「先强化、后删除同一张卡」），把其 ID 写入这些记录的 `LinkedRemoveId`；回滚恢复该卡后只按 `LinkedRemoveId` 重新关联恢复出的新实例——不使用会因删牌左移而漂移的 Deck 索引（见 6.17 修复记录）。
- 读档恢复以记录状态驱动：`pending/granting` 项才会发放；`granted/revoking` 项才会回滚；`revoked/consumed/skipped` 不再处理。

### 3.16.3 各类奖励撤回规则与边界
| 奖励 | 发放记录 | 失败撤回（`RevokeAllRewardsAsync` 逆序逐项、每项前 revoking 落盘、后置终态落盘） | 边界/说明 |
|---|---|---|
| 金币 | 记录实际入账 `Amount` | `PlayerCmd.LoseGold(Amount, Lost)` 扣到 0 为止；`ActualRevoked` 记录实扣 | 不恢复试炼前金币快照；已花掉的部分无法区分，最多扣到 0（r7_gold_spend_fail：116→消费 20→96→撤 17→79，不是 99） |
| 卡牌 | 记录牌组索引、所选卡 Id；发放时 `CardPileCmd.Add(chosen, Deck)` | 只移除本次试炼添加的那个实例：先查进程内引用，读档后按索引+Id 定位；若在 Deck → `CardPileCmd.RemoveFromDeck`，并遍历全部战斗牌堆移除同一实例/`CloneOf`/`DupeOf` 克隆（`RemoveFromCombat`） | 同名卡按实例区分，不误删原有同名（r7_samecard_fail：原有 UNMOVING 保留）；找不到 → consumed 不计为撤回 |
| 药水 | 记录药水 ModelId 与发放槽位 | 仅当记录的槽位仍是同一 ModelId 药水（或进程内引用命中）→ `PotionCmd.Discard(potion)`；否则 consumed | 已使用/已丢弃不逆转其效果、不误删其它槽位药水；原有 STRENGTH_POTION 保留（r7_rollback_multi） |
| 遗物 | 记录获得实例的遗物索引+Id | `RelicCmd.Remove(relic)`（原版移除接口）只移除本次试炼获得的实例 | 不按 Id 删除原有同类；已触发的效果不逆转（r7_relic_existing_fail：原有 AVALON 保留，试炼 FAR_AVALON 撤回） |
| 强化 | 记录目标卡完整快照（强化前等级 BeforeLevel）与索引 | 找到原实例（读档后按索引+Id+等级指纹）；`CurrentUpgradeLevel > BeforeLevel` 时 `DowngradeInternal(1)` 只降一级 | 不整体回滚到试炼开始状态；后续正常效果多升的等级保留；被删后恢复的同一张卡经 `LinkedRemoveId` 重关联再撤销（r7_rollback_multi：STRIKE 1→0） |
| 删牌 | 删除时保存被删卡完整 `SerializableCard`（Id/强化等级/附魔/SavedProperties/FloorAddedToDeck）、删除前索引、删后牌组长度 | `RunState.LoadCard(saved, player)` 重建（不是按 Id 造默认卡）→ `CardPileCmd.Add(restored, Deck)` → 恢复原 `FloorAddedToDeck`；成功置 revoked 并记录 index | 防重复生成：恢复前若 deck.Count==DeckCountAfter+1 且末尾卡指纹（忽略 FloorAddedToDeck）匹配快照 → 视为已恢复直接 revoked；或 `LinkedRemoveId` 的后续记录会重关联 |
| 回血 | 记录实际回血量 | 不单独撤销；标 revoked 注明由失败后回满覆盖 | 不恢复 HP 快照、不撤销正常战斗/其它来源 HP 变化 |
- 回滚进行时仍保持玩家存活态（`OnDeathPreventedAsync` 若 HP<1 先临时 `SetCurrentHp(1)`，否则 `CardPileCmd.Add` 的 `creature.IsDead` 检查会拒绝恢复删牌）；最终回满至新最大生命。回滚逐项异常捕获并记 `REVOKE-ERROR`，有任一记录仍 granted/revoking 时 `DriveFailureAsync` 停在此处保存，不进入扣血——读档后可继续，绝不留下半套而结束失败结算。

### 3.16.4 失败结算顺序、数值与生命
- `OnDeathPreventedAsync`（只在 `GrailTrialDeathGuardPatch` 先跑完原版 `ShouldDie`/`ShouldDieLate` 全部监听、仍无法阻止且试炼保护成为 preventer 时被调用；阿瓦隆等正常 preventer 走原版 `AfterPreventingDeath`，不会进来）：
  1. `ConsecutiveFailures += 1`（真正失败才加；阿瓦隆合法复活不加）；`FailPhase=processing`、`FailRound=round`、选定失败台词 `FailLine`；
  2. `Active=false`、`Claiming=false`、`Round/CompletedRounds/ClaimTarget/ClaimGrantedThrough=0`、`CurrentAct=""`、`ExtraChoices=""`、`FailedAt=CoordKey(run)`（不增加 ClaimedActs）；
  3. 保存「失败处理中」；后台 `DriveFailureAsync`（不在伤害/死亡调用链内 await 弹窗/切换房间/回滚）。
- `DriveFailureAsync`：等 ~120ms → 逐项撤回（3.16.3）→ 扣最大生命 `SetMaxHp(max(1, oldMax−penalty))`（沿用 `SetMaxHp`/`SetCurrentHp`，**不用** `CreatureCmd.LoseMaxHp`）→ `SetCurrentHp(creature, MaxHp)` 回满（不足时 `Heal` 兜底）→ 清空进度/记录并保存最终失败状态（`FailPhase=notice`、`FailedAt`、`Round=0…`）→ `EnterRoom(new MapRoom())` 返回地图 → 显示失败提示。
- 扣血表沿用：第 1..6 轮 3/5/7/10/13/16（`GrailTrialConfig.MaxHpPenaltyByRound` 未改）；最大生命最低 1。实测：R1 80→77 hp 77/77；R2 80→75 hp 75/75；R3 80→73 hp 73/73；R4 80→70 hp 70/70；R5 80→67 hp 67/67；R6 80→64 hp 64/64。`hasRunEnded=0`/`inProgress=1`，不触发普通游戏结束。
- 失败提示 `FailureText(round, penalty, maxHpAfter)`：「圣杯试炼失败。本次试炼获得的奖励已撤回；最大生命值 -{penalty}（当前上限 {maxHp}），当前生命已恢复至 {maxHp}/{maxHp}。」+ 失败台词（`{user}` 已替换）。确认提示（`artoria trial ok`）后 `FailPhase=done` 并保存。
- 失败后：本次六轮进度清零、本次已发奖励全部回滚、`FailedAt` 记当前篝火（同 coord 不可再开；换 coord 可重新挑战）、不增加 ClaimedActs；`failphase=processing/notice` 时所有篝火都禁用选项，读档必须先续做回滚。
- 阿瓦隆优先：`GrailTrialDeathGuardPatch` 顺序保持原版遍历；阿瓦隆能量≥2 时正常复活 → 试炼不失败、不回滚、不扣最大生命、不增加连败、试炼继续（r7_avalon_priority：复活后 trial active=1 round=2 completed=1，奖励保留 gold 116/deck 11/max 80，后续 R2 正常领奖）；能量 1 时不能复活 → 试炼失败（r7_avalon_noenergy_fail）。

### 3.16.5 连续失败计数与完整台词
- `ConsecutiveFailures` 为 Run 级（存 `streak=`，读档保留）：真正触发试炼失败 +1；正常复活不加；成功「结束试炼」（第1~5轮）或第六轮全通后重置为 0；只用于选择失败台词。
- 新 `src/Trial/GrailTrialLines.cs`：9 类原句池（共 56 句），逐字照抄任务要求第六节（不润色；保留「你不过是生在没有我的时代的凡夫」句末无标点、「绝对的强者，由此而生的孤独，教会你爱的是——」破折号、「杂口杂口～」、「‘我全都要’」等特殊写法）：
  - `early_win` 7 条（第 1~2 轮胜利决策）；`mid_win` 9 条（第 3~4 轮）；`final_win` 9 条（第 5 轮，含「会赢的！」）；
  - `fail_early` 7 条（第 1~2 轮失败）；`fail_late` 7 条（第 4~6 轮失败）；`fail_streak` 5 条（连续失败 ≥2 时优先）；第 3 轮失败从 fail_early/fail_late 随机选一个池再抽；
  - `start_taunt` 2 条（开始挑战与进入下一轮前的提示）；`abandon` 6 条（玩家选「结束试炼，保留奖励」）；`all_clear` 4 条（第六轮全通）。
- 随机与轮换：每类一个持久化 `LineBag { Remaining, Last }`（`lines=` 字段）；队列非空时依次取；空时 Fisher-Yates 洗牌（独立 `Random.Shared`，不消耗游戏 RNG）；池长>1 时保证新一轮首句不与上次相同。→ 随机抽取、同一分类内轮换、避免连续重复，跨读档保持。实测 r7_lines：early_win 7 条抽完无重复后再洗牌；final_win 9 条全出现（含「会赢的！」）；roundtrip / 落盘读回后 `remaining/last` 完全一致。
- `{user}` 替换：`PlatformUtil.GetPlayerNameRaw(RunManager.Instance.NetService.Platform, player.NetId)`（不是角色名）；空白/异常时回退「御主」；`ResolveUser` 仅替换 `{user}` 占位（「{user}大人」→「Test Host大人」无多余空格）。实测 player 名 Test Host：「我打Test Host，真的假的？」「连一刻都没有为Test Host的死感到悲伤，接下来登场的是…」「很抱歉没让Test Host大人使用全力」「Test Host，希望你喜欢你这几轮以来的全部戏份」。
- 台词只出现在弹窗/结算提示：胜利决策弹窗（本轮胜利池）、开始/轮次前提示（start_taunt）、结束提示（abandon）、全通提示（all_clear）、失败提示（失败池/连续失败池）；规则描述不含台词。不同场景池严格区分：失败台词不进胜利弹窗、全通彩蛋不进主动结束（见校验脚本断言）。
- 台词状态也随 `lines` 持久化，便于「连续失败计数和台词选择状态能正确保存」。

### 3.16.6 UI 文案（`EnsureLoc` 运行时注入，不改全局表）
- `OPTION_GRAIL_TRIAL.description`：「六轮连续挑战。每轮胜利后立即获得本轮奖励；全部奖励处理完后可继续挑战，或结束试炼并保留已得奖励。失败将撤回本次试炼获得的奖励并扣除最大生命值。」
- `OPTION_GRAIL_TRIAL.descriptionDisabled`：「本次篝火已无法进行圣杯试炼（本处已失败，或上一场失败仍在结算中）。」
- `GRAIL_TRIAL_CLAIM`：由「放弃挑战，领取奖励」改为 **「结束试炼，保留奖励」**（仍是 `NGenericPopup` 的 yes 按钮；`GRAIL_TRIAL_CONTINUE`「继续挑战」= no 按钮）。
- `VictoryText(round)`：「第 X / 6 轮胜利！」+「本轮已获得奖励：」逐条列出实际发放 Summary（金币数/药水名/卡牌名/遗物名/强化/删牌/恢复生命实际值）；下一轮说明「继续挑战：下一轮的敌人正等着你。结束试炼，保留奖励：已获得的全部奖励归你，本次挑战结束。」`VictoryDialogText` 再附本轮台词。
- `FinalVictoryText()`：「圣杯试炼完成！六轮全过！你已通过全部六轮考验，包括最终遗物三选一在内的全部奖励均已领取。」+ 全通彩蛋台词。
- `FailureText(round, penalty, maxHpAfter)` 见 3.16.4。
- `EndTrialText`：「试炼结束。你选择结束挑战，已经获得的全部奖励均已保留。」+ 放弃台词；`RoundStartText`：「圣杯试炼 · 第 N / 6 轮即将开始。」+ 挑衅台词；开始提示带开始台词。
- 清除玩家可见的「累计待领取奖励」「放弃并领取奖励」「未领取」等旧文案（`RewardsSummary` 改为已发放摘要；调试 `state` 用 `gotRewards=` 替代 `pendingRewards=`）。

### 3.16.7 文件与构建
- 新增：`src/Trial/GrailTrialRewards.cs`（记录模型/编码/定位刷新/奖励生成/发放/回滚/失败驱动/读档恢复/调试辅助）、`src/Trial/GrailTrialLines.cs`（9 类台词池与轮换、{user} 替换）、`src/Patches/GrailTrialLoadPatches.cs`（`NGame.LoadRun` Postfix → `AfterGameLoadRunAsync`）。
- 修改：`src/Trial/GrailTrialManager.cs`（partial；`GrailTrialState` 新字段与 `v=2` 序列化/旧档兼容；`EnsureLoc` 文案；`IsRestSiteOptionEnabled` 失败处理中禁用；`AskContinueOrClaimAsync` 文本用 `VictoryDialogText`；`OnOptionSelectedAsync` 新挑战初始化 challenge/streak/台词、开始提示；`ResumeActiveChallengeAsync` 已胜利则进入奖励流程；`OnRoundWonAsync` 记录进度后即 `RunRewardFlowAsync`；删除旧 `ClaimRewardsAsync`/`GrantRoundRewardAsync` 统一发奖入口；`ResumePendingClaimAsync` 改为新恢复驱动；`RollBaseRewardsAsync` 读档回篝火时用本轮遭遇构造虚拟 CombatRoom；`OnDeathPreventedAsync` 改为「失败处理中」状态机并后台驱动，删除旧 `FinishFailureAsync`；`GetSave`/`SaveAsync` 前刷新定位、`EnsureBound/SetSave/DebugRebind` 清运行时缓存；`CleanupPopup` 先清模态再释放；类注释更新）。
- 修改：`src/Testing/ArtoriaConsoleCmd.cs`（`state` 新字段 `potions/streak/challenge/failPhase/failRound/failLine/lastVictoryLine/lastStartLine/lastEndLine/lastFinalLine/gotRewards/rewards`；新命令 `lines`、`preview <cat>`、`rewards`、`setstreak <n>`、`recover`、`dumpsave <path>`、`loadfile <path>`、`loadsave`、`addcard <Entry>`、`addrelic <Entry>`、`addpotion <Entry>`、`discardpotion <slot>`、`debugfailstop`、`debugrevokeone`、`spendgold <n>`）；`src/Character/ArtoriaCharacter.cs` 与 `src/Patches/GrailTrialPatches.cs` 仅注释更新。
- 未改：`GrailTrialConfig.cs`（惩罚表/档位/每轮额外奖励/四幕遭遇表）、`GrailTrialCompositeEncounters.cs`、`GrailTrialAppearance.cs`、`GrailTrialRestSiteOption.cs`、`ArtoriaRelicPool.cs`、`AvalonRelic.cs`/`FarAvalonRelic.cs`、所有卡牌/Power/动画/语音；`GrailTrialDeathGuardPatch`/`GrailTrialDeathPreventedPatch` 优先级逻辑未改；`ArtoriaCharacter.AfterPreventingDeath` 调用入口未改。旧发放辅助方法（`GrantBaseRewardsAsync`/`GrantExtraRewardAsync` 等）保留为未调用历史实现（不影响流程）。
- 最终构建：`dotnet build src\Artoria.csproj -c Release` **0 错误**（仅既有 MSB3539）；`Artoria.dll` **381,440 字节**，SHA-256 **620B07570350E1039793BDAE47978F58AE1BB330C5C40BC88FFA683529B7B31D**。部署范围仅隔离测试目录 `D:\AI\work\ArtoriaTests\isolated\game\mods\Artoria`（run 脚本自动同步，哈希核对；未改真实游戏 Mods、独立实例、真实 settings/存档）。

### 3.16.8 已知限制与需人工验收
- **金币**：只能撤回本次试炼实际入账的数额；若玩家在试炼期间花掉了部分金币，无法精确区分哪一部分是试炼所得，采用 `PlayerCmd.LoseGold` 扣到 0 为止的保守处理，不恢复试炼前金币快照、不影响其它来源入账。报告输出实际撤回数（`ActualRevoked`）。
- **药水**：已使用/已丢弃的那瓶只标记 `consumed` 并说明，不逆转已产生的战斗效果、不补发；槽位与 ModelId 相同才视为同一瓶，不误删其它药水。
- **遗物/卡牌/强化的不可逆副作用**：遗物已触发的效果（如一局内的能量/护盾触发）、卡牌已用于战斗的效果不逆转；只撤回本次试炼添加/修改的对象。遗物通过 `RelicCmd.Remove` 移除（原版 AfterRemoved 钩子照常触发）。回血不单独撤销。
- **删牌恢复的 `FloorAddedToDeck`**：`CardPileCmd.Add` 会写成当前层，恢复后手动还原为快照原值（保留完整状态）；若该字段影响运行历史显示，属既有原版行为。
- **旧存档兼容**：第一阶段 `v=1` 的进行中状态在读取时会清掉旧 `claiming/target/granted`（不沿用旧领奖流水）；`ExtraChoices` 仅保留作历史信息；没有为第一阶段「正在领奖中途」的极端存档做流水迁移（第一阶段实际发奖是同一时刻连续完成、中途退出需 `resumeclaim`，正常游玩遇不到）。
- **读档恢复验证方式**：本机 ScenarioRunner 无法在进程内触发完整「主菜单继续」流程，且隔离实例使用 AppID 480 时新进程启动的云同步会删除云端不存在的本地 `current_run.save`；因此恢复逻辑用 `artoria trial recover`（真实 `RunManager.ToSave → RunState.FromSerializable` 往返 + 清运行时挂起界面/引用缓存后走同一 `TryResumeAfterLoadAsync`）验证；跨进程读档用 `saveprobe` 真实写盘后同进程 `loadsave` 读盘 + `dumpsave` 写完整存档 JSON 后**新进程** `loadfile`（游戏自己的 `JsonSerializationUtility` → `RunState.FromSerializable`）验证扩展存档恢复。`NGame.LoadRun` Postfix 真实路径需人工以真实存档「继续」验证一次。
- **无窗口 UI 验证**：本轮所有场景为 headless（测试选择器 + `NGenericPopup`/原版弹窗由 `pick/extra/continue/claim/ok` 驱动）；真实画面（新胜利弹窗文案/结束保留提示/失败惩罚提示/全通提示/台词显示、原版选牌/遗物三选一的真实点击、读档自动恢复后的界面）未做大范围窗口截图；仅验证逻辑与文本。
- 前三轮/第一阶段已知限制（UI 外观、多端、Boss 进度跳过、复合遭遇 RoomType=Elite、药水奖励跳过满栏、第 4 轮单遗物非三选一、美术占位、多人未测等）仍然适用（见 3.15.5 与第七节）。
- 需人工验收：真实以阿尔托莉雅新档完整跑一轮（六轮即时奖励 → 主动结束/全通）；在各轮失败看回滚后的牌组/遗物/药水/金币/HP；阿瓦隆复活与没有能量时失败；真实退出重进「继续」后的恢复（选牌界面/决策弹窗中途退出、失败回滚中途退出）；真实画面核对所有新文案与台词；连续两次失败看连续失败台词；真实玩家的 `{user}` 显示（Steam 名，回退「御主」）。


## 6.17 第二阶段测试记录（圣杯试炼改版第二阶段，2027-01-01）
> 最终构建 `Artoria.dll` **381,440 字节**，SHA-256 **620B07570350E1039793BDAE47978F58AE1BB330C5C40BC88FFA683529B7B31D**；`dotnet build src\Artoria.csproj -c Release` 0 错误（仅既有 MSB3539）。场景 `D:\AI\work\ArtoriaTests\r7_*.txt`（24 个，另有自动校验报告 `r7_verify_report.txt`）；日志同名 `.log` 与归档 `.godot.log`；`r7_verify.ps1` / `r7_verify_report.txt` 为自动断言脚本与输出。全部为 headless，`Scenario completed successfully` + `ERROR/Exception lines: 0`（下列标注的初测失败均已修复并在修复后复跑通过）。

| 场景 | 耗时 | 关键结果 |
|---|---|---|
| `r7_smoke` | 37s | R1 胜利后立即 gold 99→116、deck 10→11（UNMOVING）、`pick 0`→`extra heal`→才 `pending=decision`；continue 后 `CONTINUE next=2`；`lastStartLine` 每轮轮换 |
| `r7_full6` | 124s | 六轮六遭遇（FLYCONID_NORMAL→OVERGROWTH_CRAWLERS→R3→R4→R5→THE_KIN_BOSS）；R1 金17+卡+强化 STRIKE 0→1；R2 金20+卡+回血；R3 金100+药水 GIGANTIFICATION+两张卡（基础+额外罕见）；R4 金100+药水 BLESSING_OF_THE_FORGE+卡+遗物 AVALON+删 STRIKE；R5 金100+药水 BLOCK_POTION+两张 Rare；R6 金100+卡+遗物三选一→FAR_AVALON；`FINAL-PASS claimedActs=[OVERGROWTH] line=[六轮全过，算你狠。]`；最终 gold 536、deck 17、upgraded 1、relics[BURNING_BLOOD,AVALON,FAR_AVALON]、potions 3 瓶、canOffer=0/enabled=0 |
| `r7_heal_r1` | 36s | 先 `hit 12 0 1` 掉血至 74/80；R1 即时发奖后 `extra heal` → `REWARD heal granted hp=74->80 amount=24.0`（实际 +6，上限封顶）；`claim` 结束保留：claimedActs=[OVERGROWTH]、gold 116、deck 11、pending=none、canOffer=0 |
| `r7_end_r1` | 36s | R1 领奖完成后选「结束试炼，保留奖励」：`TRIAL-END round=1 claimedActs=[OVERGROWTH] line=[行吧，总比全输光强。]`；最终 active=0、gold 116、deck 11、pending=none、enabled=0；没有第二次发奖 |
| `r7_end_r3` | 71s | 连续 3 轮领奖后在第 3 轮选结束：`TRIAL-END round=3 ... line=[行吧，总比全输光强。]`；保留 gold 236、deck 14、药水 GIGANTIFICATION；claimedActs=[OVERGROWTH]；canOffer=0 |
| `r7_fail_r2` | 44s | R1 领奖后进入 R2 真实致命伤害：`FAILED-BEGIN round=2 streak=1 line=[很抱歉没让{user}大人使用全力] hp=1/80` → `REVOKE card ... deckCount=10`、`REVOKE gold 17 → gold=99` → `FAILED round=2 penalty=5 hp=1->75/75 max=80->75`；失败提示「…最大生命值 -5（当前上限 75），当前生命已恢复至 75/75。…『很抱歉没让Test Host大人使用全力』」；ok→done；同 coord `enabled=0`、换 coord 4,4 `enabled=1`；`hasRunEnded=0` |
| `r7_fail_r1_streak` | 35s | 第 1 轮失败：80→77、hp 77/77、streak=1、failLine 来自 fail_early（「没事，反正本来也没攒下什么东西。」）；换 coord 新挑战 challenge=2（保留 streak=1）再失败：streak=2、failLine 来自 fail_streak（「别硬撑了，真不行就歇会儿再战。」）、max 77→74、hp 74/74（惩罚按失败轮次不累加） |
| `r7_fail_r3` | 65s | R1（强化+卡）、R2（卡+回血）后 R3 失败：回滚两轮卡各 1 张 deck 12→10、金币 17/20→99、强化 STRIKE 1→0、回血不单独撤；`FAILED round=3 penalty=7 hp=1->73/73 max=80->73 streak=1`；failLine「第一二轮都能翻车，我是真没绷住。」（第 3 轮取 fail_early 池，允许） |
| `r7_fail_r4` | 82s | R1–R3 领奖后 R4 失败：回滚 3 张卡、R3 药水 GIGANTIFICATION 撤回、强化 1→0、金币 17+20+100 逐项撤回→99；`FAILED round=4 penalty=10 hp=1->70/70`；failLine「刚才不是挺顺的吗？怎么这就全没了？」（fail_late）；deck 10/upgraded 0 |
| `r7_rollback_multi` | 107s | **综合回滚**：原始药水 STRENGTH 进槽 0；R1 强化 STRIKE:0→1（index 0）；R3 药水 GIGANTIFICATION 进槽 1（R4 前 `discardpotion 1` 丢弃，已使用）；R4 单遗物 AVALON、删牌 `pick 0` 删掉同一张 STRIKE:1（`linked=[c1-r1-extra-choice-2]`）；R5 设 Avalon 能量 1 后致命：逆序处理 → 恢复删牌（STRIKE lvl=1 → restoredIndex=14）→ `REVOKE relink upgrade -> restoredIndex=14` → 撤销强化 STRIKE 1→0、撤回遗物 AVALON、撤回 R4 卡、R4 药水 BLESSING（剩原有 STRENGTH）、金币 100；R3 两张卡/药水 consumed（已丢）/金币 100；R2 卡/金币 20；R1 强化（level=1→0）/卡/金币 17；`FAILED round=5 penalty=13 hp=1->67/67`；最终 gold 99、deck 10（全 STRIKE/DEFEND/BASH，upgraded 0）、relics[BURNING_BLOOD]、potions[STRENGTH_POTION]、streak 1、failLine fail_late |
| `r7_fail_r6` | 121s | 第 6 轮失败（R4 奖励 AVALON 先设能量 1）：`linked=[]`（R1 强化的是 index1 的第二张 STRIKE，与 R4 删除的 index0 不同卡）→ 撤回 R5 两卡+药水+金100；R4 恢复删 STRIKE:0、撤 AVALON、卡、药水 BLESSING、金100；R3 两卡+药水+金100；R2 卡+金20；R1 强化对原强化卡 `level=1->0`、卡、金17；`FAILED round=6 penalty=16 hp=1->64/64`；最终 gold 99、deck 10、upgraded 0、relics[BURNING_BLOOD]、potions[]、failLine fail_late（「辛苦半天，结果全给空气打工了。」）。本场景日志还出现第 5 轮决策台词「会赢的！」 |
| `r7_samecard_fail` | 45s | 试炼前 `addcard ARTORIA-UNMOVING_CARD`（原有 1 张）→ deck 11→领奖 deck 12（两张同名）→ R2 失败只撤奖励那张 → deck 11、仍含原有 1 张 UNMOVING、gold 99、hp 75/75 |
| `r7_gold_spend_fail` | 44s | R1 后 gold 116；R2 开始 `spendgold 20` → 96；失败回滚只扣 17 → **79**（不是快照 99/116）；hp 75/75、deck 10 |
| `r7_relic_existing_fail` | 101s | 试炼前 `addrelic ARTORIA-AVALON_RELIC`（原有）；R4 个人池候选改为 FAR_AVALON 并即时获得（owned 3 件）；R5 设 Avalon 能量 1 后失败：`REVOKE relic ... removed=ARTORIA-FAR_AVALON_RELIC owned=[BURNING_BLOOD, ARTORIA-AVALON_RELIC]`（原有 Avalon 保留）；gold 99、hp 67/67；deck 10/upgraded 0 |
| `r7_avalon_priority` | 53s | 持有 AVALON（能量 3）进入试炼；R1 领奖后 R2 真实 `hit 999` → 阿瓦隆正常复活（`ARTORIA_AVALON revived=True`；trial 不失败：`active=1 round=2 completed=1 streak=0 failPhase=[]`，奖励保留 gold 116/deck 11/max 80）；随后 `win` 完成 R2 → 即时发卡 COUNTER_STANCE（deck 12）→ `extra heal hp=26->50/80` → `pending=decision`；gold 136、streak 0 |
| `r7_avalon_noenergy_fail` | 27s | `avalon set 1` 后 R1 致命伤无法复活 → 试炼失败：80→77、hp 77/77、streak=1、FAILED line fail_early（「没事，反正本来也没攒下什么东西。」）；阿瓦隆未触发复活 |
| `r7_recover_cardpick` | 41s | 胜利后 `pending=cardpick` 时 `saveprobe` 写盘 → `recover`（往返 equal=1，清运行时挂起）→ 恢复后再次 `pending=cardpick`（记录 gold granted/卡 pending）→ `pick 0` → 重新发卡（deck 11，不重复）→ `extra heal` → `claim` → 结束保留 gold 116/deck 11 |
| `r7_recover_decision` | 42s | 奖励全部发放后等待决策时 `saveprobe` → `recover`（equal=1）→ 再次显示 `pending=decision`，gold 116/deck 11 未重复发；`continue` → 开场提示 → `ok` → R2 战斗（round=2 completed=1，OVERGROWTH_CRAWLERS） |
| `r7_recover_rollback` | 46s | 失败处理后停止（`debugfailstop`，failphase=processing、记录仍 granted）→ `recover` → `DriveFailureAsync` 续做：撤卡/金、扣 max 80→75、回满 75/75、`pending=notice`、failPhase=notice→ok→done；最终 gold 99/deck 10/hp 75/75/claimedActs=[]/failedHere=1/enabled=0 |
| `r7_recover_partial` | 50s | 失败处理后只撤回 1 项（heal→revoked）后停住 → `recover` 续做余下卡/金撤回、扣血、回满；最终 gold 99/deck 10/hp 75/75/failPhase=done（无重复撤回） |
| `r7_streak_roundtrip` | 30s | 一次失败后 `roundtrip equal=1`（含 streak=1、failLine、lines 状态）；`lines` 在往返前后一致（fail_early:last=1,remaining=0,3,6,2,4,5；start_taunt:last=1,remaining=0）；`saveprobe` 写盘后同进程 `loadsave` 读回 `active=0 round=0 streak=1 failPhase=done failRound=1` |
| `r7_save_probe` | 36s | 本轮奖励发完等待决策时 `saveprobe`（真实 `SaveManager.SaveRun`，`grail_trial_state_v1` 写入隔离实例 current_run.save）；同进程 `loadsave` 读回 `active=1 round=1 completed=1 streak=0 rewards=[c1-r1-gold-0 gold granted… / c1-r1-card-1 card granted model=ARTORIA-UNMOVING_CARD idx=10 … / c1-r1-extra-choice-2 heal granted …]`；`dumpsave` 写 46,812 字节 JSON（hasState=1）到 `ArtoriaTests\r7_saved_run.json` |
| `r7_save_load`（新进程） | 17s | 新进程 `loadfile r7_saved_run.json` → `ARTORIA_TRIAL_LOADFILE ok active=1 round=1 completed=1 … rewards=[3 项与 r7_save_probe 完全一致]`（跨进程扩展存档恢复） |
| `r7_lines` | 17s | 各池计数：early_win7/mid_win9/final_win9/fail_early7/fail_late7/fail_streak5/start_taunt2/abandon6/all_clear4（共 56 句，与任务要求逐条一致）；preview：early_win 7 条一轮无重复→第 8 次开启新轮且不与上次相同；final_win 9 条全出现（含「会赢的！」）；`{user}` 替换为 Test Host：`我打Test Host，真的假的？`、`连一刻都没有为Test Host的死感到悲伤，接下来登场的是…`、`很抱歉没让Test Host大人使用全力`、`Test Host，希望你喜欢你这几轮以来的全部戏份`；resolved 无 `{user}` 残留；轮换后 failed lines 状态保留 |
- 已发现并修复的坑：
  1. **删牌恢复后的重关联不能用索引**：第一版 `RelinkRecordsToRestoredCard` 用「同 Id + 删除后刷新过的 Deck 索引」判断同一张卡——当 R1 强化了 index1 的第二张 STRIKE、R4 删除 index0 的第一张 STRIKE 时，删除使升级记录索引左移成 0，与 `deletedIndex` 相等 → 误把强化记录关联到恢复出的另一张卡，撤销强化作用在恢复卡（0→0），真正的强化卡仍为 1（`r7_fail_r6` 初测 `upgradedCount=1` 抓出）。修复：删牌当下按对象引用确认同一张卡上的记录，写入持久字段 `LinkedRemoveId`；恢复时只按 `LinkedRemoveId == remove.Id` 重关联。修复后复跑：`r7_rollback_multi` `linked=[c1-r1-extra-choice-2]`、relink→upgrade 1→0；`r7_fail_r6` `linked=[]`、原强化卡 1→0、恢复的 STRIKE:0 保留，最终均 upgradedCount=0。
  2. **回滚期间 `CardPileCmd.Add` 要求玩家非死亡**（`Creature.IsDead = CurrentHp<=0`）：失败处理时若 HP<1 先 `SetCurrentHp(1)`，否则恢复删牌会 `success=false`。
  3. **`CardCmd.Upgrade`/`Downgrade` 在 `CombatManager.IsEnding` 时跳过**：强化时若 `CardCmd.Upgrade` 未生效则走 `UpgradeInternal/FinalizeUpgradeInternal` 兜底；回滚直接用 `DowngradeInternal(1)`。
  4. **`recover` 同进程模拟时旧 NGenericPopup 必须先从模态容器移除**：`CleanupPopup` 仅 `QueueFree` 会触发 `Screen invariant violated: NModalContainer.OpenModal NGenericPopup was freed`（r7_recover_decision 初测失败）。改为先 `NModalContainer.Instance?.ClearIfOpen(popup)` 再释放；复跑成功。
  5. **隔离实例新进程启动的 Steam 云同步（AppID 480）会删除本地 `current_run.save`**（`Deleting modded/profile1/saves/current_run.save because it does not exist on remote`）→ 新进程 `loadsave` 报 FileNotFound。改用 `dumpsave` 写完整存档 JSON + 新进程 `loadfile`（游戏 `JsonSerializationUtility`→`RunState.FromSerializable`）做跨进程读档验证；真实 `SaveRun` 写盘→同进程 `loadsave` 读回验证落盘内容。
  6. **`GetRewardRecords()` 每次反序列化出新对象**：修改记录一律通过 `ReplaceRewardRecord`/`StoreRewardRecords` 按稳定 ID 写回，避免对象引用不同步覆盖别的记录（例如删牌时给其它记录写 `LinkedRemoveId` 用列表回写）。
  7. **奖励遗物 Avalon 会在后续试炼中正常复活**：R4 即时领到 Avalon 后，R5/R6 的致命伤害先由阿瓦隆复活（`r7_rollback_multi` 初测因此没有触发失败）；要验证后续轮次失败回滚，需先把阿瓦隆能量设为不足（`artoria avalon set 1`）——这本身也是「阿瓦隆优先」的正面证据。
- 复跑：`powershell -NoProfile -ExecutionPolicy Bypass -File D:\AI\work\tools\run-artoria-scenario.ps1 -Name <场景>`。`ArtoriaTests\r7_verify.ps1` 对全部 `r7_*.log` 做场景完成/0 错误、台词池分类、{user} 残留与关键状态数值断言（结果见 `r7_verify_report.txt`）。最终构建上复跑 `r7_rollback_multi`/`r7_recover_cardpick`/`r7_end_r1` 后隔离实例哈希与成品一致。
- 历史场景说明：`r6_*`（第一阶段「继续暂不发放、结束/第6轮补发、失败仅留 1 血、同篝火」）与 `r5_fail_*`/`r5_save_*` 等断言旧时机/旧 HP 的回归已不适用于第二阶段，保留为历史；第二阶段回归以 `r7_*` 为准。`r5_avalon_*`、`r5_relics_personal` 等奖励档位/遗物池规则未变。


## 3.17 黑屏专项修复（2027-01-02：UI 异步等待 / 战斗结束兜底 / 宝具舞台生命周期）

> 本轮对 `sts2-artoria` 做黑屏问题专项修复：不改游戏本体与 BaseLib，不重构无关机制；保留 TestMode / UseTestSelectors / `artoria trial` 调试命令的既有测试驱动方式。

### 3.17.1 根因分析（按修改前代码位置）

1. **`GrailTrialManager.ShowNoticeAsync` / `AskContinueOrClaimAsync` / `AskHealOrUpgradeAsync`（原 `src/Trial/GrailTrialManager.cs` 667–817 行）**
   - `NGenericPopup.Create()` 在正常游戏模式也可能返回 null 或抛异常（场景/资源缺失、预加载失败）；`NModalContainer.Instance == null` 时同样没有 popup。原代码只有 `if (popup != null && NModalContainer.Instance != null) { ... await tcs.Task; }`，其他情况直接走到 finally 返回：`_pendingNotice/_pendingDecision/_pendingExtra` 的 TCS **永远没有完成出口**，调用方 `await tcs.Task` 永久挂起。
   - 原版 `NGenericPopup.WaitForConfirmation` 的 `_confirmationCompletionSource` 只在 yes/no 按钮回调里 `SetResult`；弹窗被外部 `QueueFree`、`NModalContainer.Clear()`、场景切换销毁时不会完成。原 `ContinueWith` 仅在 `t.IsCompletedSuccessfully` 时写入我们的 TCS → 异常/取消分支我们的 TCS 永不完成（永久挂起）。
   - `NModalContainer.Add` 在已有别的模态时**静默 return**（不抛异常、不挂载）；原代码没有核对 `OpenModal == popup` / `popup.IsInsideTree()`，出现“Create 成功但弹窗未挂上”的永久等待。
   - `EnsureBound`（切换 run/读档）与 `DebugResetRuntimeForRecover`（recover）只把 `_pending*` 字段置 null，**不完成旧 TCS**；`CleanupPopup` 只处理 `_activePopup` 且只 `QueueFree`（旧弹窗内 TCS 不完成）。UI 生命周期结束/场景切换/读档没有统一解除机制，旧异步链永久泄漏；恢复后新旧链甚至可能在新一代状态上交错（旧链把新代记录误标 skipped/granted 等）。
   - 测试依赖：`TestMode.IsOn` 时 `NGenericPopup.Create()` 恒为 null（原版 `NGenericPopup.cs:85-92`），r7 headless 场景依赖 `artoria trial ok/continue/claim/extra` 等命令直接完成 TCS；这不是“UI 失败”，不能改为直接返回。

2. **`GrailTrialManager.PickRelicAsync`（原 1736–1793 行）**
   - 正常游戏模式（`!TestMode.IsOn`）`NChooseARelicSelection.ShowScreen(candidates)` 可能返回 null（资源/场景失败）或抛异常；`screen == null` 时原代码没有完成 `pending.Tcs`，`await pending.Tcs.Task` **永久等待**（“正常游戏模式下创建遗物界面失败仍然永久等待”）。
   - `screen.RelicsSelected()` 调用本身若同步抛异常，catch 只 Trace，不完成 `pending.Tcs`；屏幕 `_ExitTree` 的 `SetCanceled` 虽被原 `ContinueWith` 的 else 分支转成 `null`，但 `TryPick` 的 fallback 先 `NOverlayStack.Remove(screen)` 再 `TrySetResult(...)`，与屏幕取消 `ContinueWith` 竞争，可能把选中结果覆盖成 null。
   - `TestMode.IsOn` 时 `ShowScreen` 恒为 null（原版 `NChooseARelicSelection.cs:176-187`），r7 依赖 `artoria trial pick <idx>` 驱动 TCS，必须保留。
   - `PickCardAsync` 正常模式 `screen == null` 原本直接返回 null（跳过，不挂起），但 `await screen.CardsSelected()` 的取消/异常仅以 catch→null 处理，未区分“玩家跳过”与“生命周期中断/场景切换”，且不支持 `artoria trial pick` 驱动真实原版选牌屏（原 r7 用 `TrialCardSelector` 测试选择器）。`TrialCardSelector`/强化/删牌选择器在取消时同样未与读档/场景切换对齐。

3. **战斗结束流程（`GrailTrialRoundRewardPatch` / `OnRoundWonAsync` / `RunRewardFlowAsync` / `ReturnToMapAsync`）**
   - `src/Patches/GrailTrialPatches.cs` 的 `GrailTrialRoundRewardPatch.Prefix` 只在 `IsTrialCombat` 时以 `__result = OnRoundWonAsync(room); return false;` 接管原版 `CombatRoom.OfferRoomEndRewards`（原版 `NCombatUi.OnCombatWon → ShowRewards → await OfferRoomEndRewards`）。接管后原版不再生成/显示奖励屏，回到地图完全依赖模组自己。
   - 原 `OnRoundWonAsync`（原 1083–1112 行）在 `player == null`、`!_state.Active || CurrentAct != ActKey(run)`、异常时直接 return/Trace：原版奖励已被跳过，但没有任何返回地图的出口 → 战斗结束界面可能停在半结算状态无法操作。
   - 原 `RunRewardFlowAsync`（原 776–831 行）catch 只 Trace、finally 只清 `_rewardFlowRunning`；遇到发放 API/序列化异常或 128 次 guard 超限时，已经部分发放（如 gold `granted`、card `pending`）的记录无人继续处理，也没有安全退出 → 卡在战斗结束界面；若直接重放 `granting` 项又有重复发放风险。
   - 原 `ReturnToMapAsync`（原 1795–1812 行）catch 只 `Proceed()`：不按原版顺序清残留弹窗/失效模态，也不做 `EnterRoom(new MapRoom())` 兜底；`Proceed()` 自身异常时无出口。
   - 失败回滚：`DriveFailureAsync` 失败时保持 `failphase=processing`（设计为读档续做）且不返回地图；`ShowFailureNoticeAsync` 在 UI 不可用时 `failphase=notice` 永久保留 → 所有篝火永久禁用。`_rewardFlowRunning/_failureDriveRunning` 在代际切换后可能被旧流程的 finally 误清/阻止恢复。

4. **`NobleTheater` 与 `PlayNobleAtlasAsync`（`src/Anim/NobleTheater.cs` / `src/Anim/ArtoriaAnim.cs`）**
   - `NobleTheater` 把全屏黑底（`CanvasLayer Layer=86` + `Node2D.Draw` 黑色矩形）挂在 `SceneTree.Root`（不是战斗节点下）；`Dispose()` 只 `QueueFree()`（帧末才移除）。若 `PlayNobleAtlasAsync` 的等待不结束，这个全屏黑色 CanvasLayer 不会随场景切换销毁 → **盖住地图/事件/奖励屏/战斗**，表现为黑屏。
   - 原 `PlayNobleAtlasAsync`（原 518–659 行）两段循环（到 12.2s 命中、到 17.5s 收尾）只依赖 `NobleStillValid`（token/玩家存活/`CombatManager.IsInProgress`/sabre 节点有效/`theater.Disposed`）推进 `show`，**没有停滞/超时上限**：若 `show` 不推进（`Engine.TimeScale` 异常、`CombatManager.IsPaused` 状态残留、`ProcessFrame` 恢复异常等）循环永不退出，全屏黑底与 `_nobleActive` 永久保留；`NobleStillValid` 也没有校验“当前房间仍是同一场战斗”。
   - `PlayNobleAsync` 旧库回退路径 finally 里 `await onHit()` 没有 try/catch：若 onHit 抛异常，后续 `UnregisterNoble`/状态复位被跳过 → `_nobleActive` 泄漏 → `ArtoriaNoblePatch` 的 `Hook.ShouldStopCombatFromEnding` 永久返回 true → **任何战斗（不止试炼）都无法结束**（事件/普通战斗结束后黑屏/卡死的跨场景原因）。
   - 两条路径在中断/场景切换时仍可能补调用 `onHit()`（即使已离开原战斗），存在在已结束/新场景补结算（伤害/生成牌）的风险；`sabre.Visible` 一律恢复为 true，未记录原状态；`RegisterNoble` 的静态 `_nobleActive` 若泄漏到下一场战斗会继续污染保护判断。
   - 该缺陷与圣杯试炼无关：在事件战斗或普通战斗中使用 Excalibur（尤其击杀最后敌人/切场景/异常中断）即可触发，所以“事件或战斗结束后黑屏”不能全部归因于圣杯试炼的 TCS。

5. **非圣杯试炼的通用场景切换排查结论**
   - 模组只对 `IsTrialCombat(room)` 为真的战斗接管 `OfferRoomEndRewards`（`GrailTrialRoundRewardPatch`）；普通战斗与事件战斗的奖励/返回/恢复事件房间仍走原版流程（`NCombatUi.OnCombatWon → room.OfferRoomEndRewards → NOverlayStack/NRewardsScreen → RunManager.ProceedFromTerminalRewardsScreenAsync → ResumePreviousRoom/Proceed`），模组没有改写这些入口（已核对 `src/Patches/*` 与反编译原版源码）。
   - 但全屏宝具舞台挂在 Root + 无停滞/超时退出 + `_nobleActive` 泄漏保护是**跨场景**风险，能直接导致非圣杯试炼（普通战斗/事件战斗/奖励屏）黑屏或战斗无法结束；本轮已在宝具层兜底并在 r8 用普通战斗结束→地图、Excalibur 击杀最后敌人（非试炼战斗）窗口场景验证。
   - 原版 `NCombatUi.ShowRewards` 由 `TaskHelper.RunSafely` 启动：若原版自身 `OfferRoomEndRewards`/奖励生成抛异常，只会记录日志并停在战斗结束界面（原版行为，非本模组接管）。若仍有非试炼黑屏，优先查 `godot.log` 的 `TaskHelper` 异常、`NOBLE-*` 日志与 `NobleTheater.ActiveCount`（`artoria trial uistate`）。

### 3.17.2 修复一：统一 UI 等待结果与生命周期解除（`src/Trial/GrailTrialManager.cs`）

- 新增 `UiWaitOutcome { Completed, Unavailable, Interrupted }` 与 `TrialChoiceResult` / `CardPickResult` / `RelicPickResult`：
  - `Completed`：原版 UI 正常完成（按钮/选择/跳过）；
  - `Unavailable`：**正常游戏模式**下 UI 创建失败、挂载被拒绝或同 run 内重试后仍无法显示 → 调用方必须走业务回退（提示跳过 / 决策回退为结束并保留 / 额外奖励或遗物跳过 / 卡牌跳过）；
  - `Interrupted`：run 切换、读档、recover 重置（代际 `_flowGeneration` 改变）→ 旧流程必须中止，不触碰新代状态，由新场景的恢复驱动接管。
- 挂起结构统一为 `PendingBool` / `PendingCardPick` / `PendingRelicPick`，`_pendingNotice/_pendingDecision/_pendingExtra` 改为 `PendingBool`，TCS 均以 `(UiWaitOutcome, 值)` 完成；`HasPending*`、`DescribePending`、`TryCompleteDecision/Notice/ExtraChoice`、`TryPick`、`TryPick` 的 TestMode 命令语义保持不变。
- `TryPresentPopup` + `RunPopupCoreAsync`（三个弹窗方法共用）：
  - `NGenericPopup.Create()` 抛异常或返回 null：`TestMode.IsOn` 时保留等待 `artoria trial ok/continue/claim/extra` 命令（原始行为）；正常模式立即 `Unavailable`（不再等待）；
  - `NModalContainer.Instance == null` → 清理已建节点，`Unavailable`；
  - `NModalContainer.Add(popup)` 后核对 `GodotObject.IsInstanceValid(popup) && popup.IsInsideTree() && ReferenceEquals(mc.OpenModal, popup)`；未挂上/被已有模态静默拒绝 → `Unavailable`；
  - `WaitForConfirmation` 任务用 `ContinueWith(..., TaskContinuationOptions.ExecuteSynchronously)` 统一处理：成功→`Completed`、取消→`Interrupted`、异常→`Unavailable`（原来只处理成功分支）；`ExecuteSynchronously` 保证正常按钮回调里原版 `SetResult` 先写入我们的结果，随后的 `QueueFree/TreeExiting` 不会把成功覆盖成 Interrupted；
  - 每个弹窗节点连接 `TreeExiting`（节点退出树/外部 `QueueFree`/`NModalContainer.Clear()`/场景销毁 → 未完成的 pending 置 `Interrupted`），另启动每帧 `WatchPopupAsync` 核对代际与节点仍有效且在树内（互兜底）；
  - 正常游戏 UI 创建失败/异常/取消：同一次调用内至多再试一次（重试创建）；仍失败 → `Unavailable`。同 run 内节点被销毁/外部清理导致 `Interrupted`：至多重试一次重建；仍被销毁 → 降级 `Unavailable`（保证不无限重试）。代际变化 → 立刻 `Interrupted`。
- 原版生命周期（`NModalContainer.OpenModal` 清理顺序）：
  - 新增 `ReleasePopupNode(popup)`：**先** `NModalContainer.Instance?.ClearIfOpen(popup)`（原版 `Clear()`：把 `OpenModal` 置空、移除 hotkey 阻断、更新 `ActiveScreenContext`、隐藏 backstop、对子节点 `QueueFreeSafely`），**再** 对仍有效的 popup 兜底 `QueueFree()`；绝不在 `ClearIfOpen` 之前摘节点/释放。
  - `ClearStaleModalIfNeeded`：节点已被外部释放但 `OpenModal` 仍指向失效对象时（原版 `Add` 会因 “another modal already open” 静默拒绝），用原版 `Clear()` 复位；有效且不属于本模组的模态不抢占。
  - `PressPopupButton` 保留“反射调用原版 `OnYesButtonPressed/OnNoButtonPressed` → 原版 `QueueFreeSafely` → `ClearIfOpen(popup)`”的原版按钮路径。
  - `InterruptPendingUi(reason)`：先按原版生命周期清弹窗/`NOverlayStack.Remove(screen)` 关闭选牌/遗物屏，再把所有未完成 TCS 置 `Interrupted`；已由按钮/选择完成的不会被覆盖（`TrySetResult` 幂等）。
  - `EnsureBound`（run 改变）与 `DebugResetRuntimeForRecover`（recover）递增 `_flowGeneration` 并调用 `InterruptPendingUi`，再重置 `_rewardFlowRunning/_failureDriveRunning`；旧流程醒来后发现代际不同直接退出，不会误清新一代的 running 标志。
- `PickCardAsync`（三选一）：
  - `UseTestSelectors`：保留 `PushTestSelector` + `ICardSelector`（`TrialCardSelector`）等待 `artoria trial pick`；`WaitSelectorPickAsync` 统一处理输入/取消/不可用；`CardSelectCmd` 返回后代际变化视为 `Interrupted`（不把被中断误当“跳过”写回新代记录）。
  - 正常游戏：真实原版 `NChooseACardSelectionScreen.ShowScreen`，`CardsSelected()` 成功→`Completed`、`TaskCanceledException/SetCanceled`→`Interrupted`、异常→`Unavailable`，并挂 `WatchNodeLifecycleAsync`；`ShowScreen` 返回 null/抛异常 → 重试一次后 `Unavailable`（跳过卡牌奖励）。不再出现 `await` 永久挂起。
  - `TryPick` 支持真实原版选牌屏：反射 `NChooseACardSelectionScreen._cardRow` 的 `NGridCardHolder` 并调用私有 `SelectHolder(holder)`（原版内部 `SetResult` → `CardsSelected()` → 原版 `NOverlayStack.Remove(this)` + `AfterOverlayClosed` QueueFree）；若原版 `SelectHolder` 的 350ms 防误触保护使本次未生效，则完成我们的等待并按原版 `NOverlayStack.Remove` 关闭屏幕（fallback-direct，先完成等待再关屏，避免被 `_ExitTree` 取消覆盖）。
  - `TestMode.IsOn` 且未打开 `UseTestSelectors` 时保留原行为：无卡牌屏、无 `pick` 通道 → 跳过卡牌（不挂起）。
- `PickRelicAsync`（遗物三选一）：
  - `TestMode.IsOn`：保留 `pending` 等待 `artoria trial pick <idx>`（不创建屏幕）；`TryPick` 直接完成候选。
  - 正常游戏：`ShowScreen` 返回 null/抛异常 → 重试一次后 `Unavailable`（`GrantRelicRecordAsync` 记 `skipped`「遗物选择界面不可用，未获得遗物」，不发放、不挂起）；`RelicsSelected()` 成功/取消/异常分别处理；屏幕 `_ExitTree` 取消（原版 `SetCanceled`）与 `WatchNodeLifecycleAsync` 互兜底；同 run 内节点被销毁/移除 → 重试重建一次，仍失败 → `Unavailable`；代际变化 → `Interrupted`。
  - `TryPick`：真实屏幕优先反射原版 `SelectHolder`（原版移除/释放链）；失败时先完成等待（`Completed`+候选）再 `CloseOverlayScreen`（原版 `NOverlayStack.Remove`）→ 选中结果不会被取消覆盖；`CloseOverlayScreen` 走 `NOverlayStack.Remove`（`AfterOverlayClosed` → `QueueFreeSafely`）并兜底 `QueueFree`。
- 强化/删牌/稀有卡选择（`SelectCardForUpgradeAsync` / `SelectCardForRemovalAsync` / `GrantRarityCardChoiceAsync` 等）：
  - 返回值改为 `CardPickResult`；`SelectCardForUpgrade/Removal` 保留原版 `CardSelectCmd`（测试选择器路径仍用 `TrialCardSelector` 等 `pick`），成功/跳过→Completed、取消/节点销毁 → `Interrupted`（同代重试一次→仍失败 `Unavailable` 跳过该项）、UI 创建异常 → `Unavailable` 跳过；代际变化 → `Interrupted` 立即退出。
  - 上层 `GrantCardRecordAsync/GrantRelicRecordAsync/GrantUpgradeRecordAsync/GrantRemoveRecordAsync/ResolveChoiceRecordAsync` 对 `Interrupted` 直接 return（不写记录）；对 `Unavailable` 记 `skipped` 并写明原因，流程继续，不发放该项、不重复。

### 3.17.3 修复二：保留测试模式

- `TestMode.IsOn`：`RunPopupCoreAsync` 的 `TryPresentPopup` 在 `Create()` 返回 null 时**不**完成 TCS，`_pending*` 保持挂起，等待 `artoria trial ok/continue/claim/extra` 调试命令（`TryComplete*` 完成）；`PickRelicAsync` 在 TestMode 不创建屏幕，等待 `artoria trial pick`；`PickCardAsync` 在未开 `UseTestSelectors` 时保持原“跳过卡牌”语义。
- `UseTestSelectors`（`artoria trial testselector on`）：卡牌/强化/删牌走原版 `CardSelectCmd` + `TrialCardSelector`，等待 `artoria trial pick <idx>`；r7 全部场景沿用原脚本与命令，未改断言。
- 调试命令扩展（均为 DebugOnly，不影响正常游玩）：`artoria trial uistate`（模态/Overlay/地图/挂起/代际/宝具舞台计数/立绘可见性探针）、`uifault <none|popup-create|popup-add-reject|relic-create|card-create>`（测试故障注入，仅 DebugOnly 命令设置）、`uikill-popup [direct]`（通过 `NModalContainer.Clear()` 或直接 `QueueFree()` 模拟弹窗节点被外部销毁）、`uikill-overlay`（按原版 Overlay 生命周期移除当前选牌/选遗物屏）。
- 保留原有 `artoria dismiss`（清 Steam 错误框）、`testselector`、`resumeclaim`、`recover`、`saveprobe`、`dumpsave/loadfile`、`debugfailstop`、`debugrevokeone` 等全部命令。

### 3.17.4 修复三：战斗结束流程与防重复发放（`src/Trial/GrailTrialManager.cs` / `GrailTrialRewards.cs`）

- `GrailTrialRoundRewardPatch`（`src/Patches/GrailTrialPatches.cs`）保持只接管 `IsTrialCombat`；普通战斗/事件战斗仍走原版。
- `OnRoundWonAsync`：
  - 入口先校验 `_bound` 未被换成别的 run（是则忽略，不操作新 run）；`EnsureBound` 后记录代际；
  - `player == null` / 非活跃试炼 / 当前幕不匹配：原版奖励已被本 Prefix 跳过 → 直接 `ReturnToMapAsync()`（明确返回地图出口，不再停留在战斗结束画面）；
  - `await SaveAsync()` 后检查代际；异常走 `AbortRewardFlowAfterErrorAsync`，再兜底 `ReturnToMapAsync`。
- `RunRewardFlowAsync`：
  - 入口记录代际、`EnsureBound` 后核对；循环每一步（生成后、每个奖励项处理后）核对代际，旧代立即退出且不误清新一代 `_rewardFlowRunning`；
  - catch（发放 API/序列化等异常）与 guard 超过 128 次 → `AbortRewardFlowAfterErrorAsync(player, reason)`：
    - 把仍为 `pending/granting` 的项标 `skipped` 并注明“未发放/未确认（避免重复发放）”；**不重放 `granting` 项**；`granted` 项保持原样（已得金币/卡牌/遗物/强化/药水保留）；
    - `Active=false`、清进度/记录（`RewardsJson=""` 等）、**不增加 `ClaimedActs`、不宣称六轮全通、不扣最大生命**；
    - 尝试显示说明（UI 不可用则跳过；代际变化则中止）→ `ReturnToMapAsync()`；该路径不调用任何发奖 API。
  - 代际/记录写保护：`_recordWriteGeneration` 守卫 + `ReplaceRewardRecord` 忽略旧代写回；`EnsureRoundRewardsAsync` 基奖生成后核对代际；`GrantGold/Potion/Heal` 在关键 await 后核对代际；`RevokeRecordAsync(player, item, gen)` / `RevokeAllRewardsAsync(player, gen)` 以调用方代际做写保护，旧代回滚醒来不会污染新代记录。
- `ReturnToMapAsync` 多级兜底：
  1. 原版 `RunManager.Instance.ProceedFromTerminalRewardsScreenAsync()`（试炼房间栈深度 1 → `Proceed()` 打开地图；事件子战斗仍按原版 `ResumePreviousRoom()`）；
  2. 异常时按原版生命周期清本模组残留弹窗（`_activePopup` → `ReleasePopupNode`）或失效 `OpenModal`，再 `RunManager.Instance.Proceed()` 直接打开地图；
  3. 再异常 → `await RunManager.Instance.EnterRoom(new MapRoom())` 强制回地图房间；每级都有 `RETURN-MAP-*` Trace。
- 业务回退（`Unavailable`）：
  - `ShowNoticeAsync`：跳过提示、继续后续流程（开始提示/轮次提示/结束提示/全通提示失败都不再阻塞 LaunchRound 或 ReturnToMap）；
  - `AskContinueOrClaimAsync`：`DECISION-FALLBACK end-retain-rewards`——按“结束试炼，保留本轮已得奖励”处理（`FinishTrialSuccessAsync`），不进入下一轮、不重新发奖、不宣称全通；
  - `AskHealOrUpgradeAsync`：`ResolveChoiceRecordAsync` 把 `choice` 记录标 `skipped`（`Choice="unavailable"`，摘要“额外奖励选择界面不可用，跳过该额外奖励”），不回血、不强化、不生成后续强化/删除记录；
  - 遗物/卡牌选择 UI 不可用：对应记录标 `skipped`（「…界面不可用，未获得…」），继续处理后续奖励项与决策；
  - Interrupted（代际变化）：所有 `Ask*/Pick*/Show*` 调用方检查结果并直接 return，不写新代状态、不 Launch/不 Return（新场景 `NGame.LoadRun` → `AfterGameLoadRunAsync` → `TryResumeAfterLoadAsync` 从持久化记录恢复）。
- 失败回滚：`DriveFailureAsync` 入口与每个关键 await 后核对代际；`RevokeAllRewardsAsync(player, gen)`；catch 时若仍在同一代，调用 `ReturnToMapAsync()` 兜底（`failphase` 保持 `processing` 等读档续做，不扣血/不清进度，但界面回到可操作地图）；`ShowFailureNoticeAsync`：UI 不可用仍把 `FailPhase="done"` 保存（避免 `notice` 永久禁用所有篝火）；`Interrupted` 则保持 `notice` 给下次恢复重显；`finally` 仅同代才清 `_failureDriveRunning`。
- `FinishTrialSuccessAsync` / `CompleteTrialSuccessAsync` / `AfterRoundRewardsCompleteAsync`：保存/提示/进入下一轮前核对代际；代际变化直接停止旧流程。

### 3.17.5 修复四：宝具舞台生命周期与 Excalibur 恰好一次结算

- `src/Anim/NobleTheater.cs`：
  - 新增静态 `ActiveCount`（挂在 Root 的舞台计数，调试探针 `nobleTheaters=`）、`IsAlive`（未 disposed 且 `_layer` 有效且在树内）、`volatile _disposed`；
  - `Dispose()`：标记 disposed、递减计数，**立即** `_layer.Visible=false` 并 `RemoveChild` 脱离 Root（不等帧末 QueueFree），再 `QueueFree`；下一帧全屏黑底不再绘制；
  - `Render` 开头发现 `!IsAlive` 时自标记 `Dispose` 并返回，避免场景销毁后继续绘制。
- `src/Anim/ArtoriaAnim.cs`：
  - `PlayNobleAtlasAsync` 两段演出循环加入三道兜底：非暂停但 `show` 连续 3s 不推进（`NOBLE-ATLAS-STALL`）、非暂停活跃墙钟超过 90s（`NOBLE-ATLAS-ACTIVE-LIMIT`）、含暂停总墙钟超过 600s（`NOBLE-ATLAS-WALL-CAP`）→ 退出循环并进入 finally；
  - `NobleStillValid` 除 token/存活/`CombatManager.IsInProgress`/sabre 在树/`theater.IsAlive` 外，新增校验 `creature.GetCreatureNode()` 有效且在树、`RunManager.Instance.DebugOnlyGetState().CurrentRoom` 仍是同一 `CombatRoom.CombatState`（场景切换到地图/事件/读档/新战斗 → 立即收尾）；
  - 新增 `CanSettleNoble`：仅当玩家存活、`CombatManager.IsInProgress`、当前房间仍是同一场战斗时允许调用 `onHit`；场景切换/战斗已结束不补结算，避免在已离开的战斗上补发伤害/生成牌；
  - `hitDone` + 命中点/无舞台/finally 三处互斥：`onHit` 恰好调用一次；finally 中 `onHit` 用 try/catch 包住并仍在 catch 后执行 `theater.Dispose()`、恢复立绘可见性、`UnregisterNoble`、`PlayingNoble=false/BackToIdle`；旧库回退路径同样加 try/catch + `CanSettleNoble`，修复 `UnregisterNoble` 被 onHit 异常跳过的泄漏；
  - 记录 `sabreWasVisible` 并在 finally 恢复原可见性并 Trace `NOBLE-RESTORE sabreVisible=…`（战斗内原本可见 → 一定恢复显示；原本隐藏则保持原状态）；
  - `RegisterNoble`：若旧 `_nobleCombat` 与新战斗不是同一 `CombatState`，重置陈旧 `_nobleActive` 计数并 Trace `NOBLE-STALE-RESET`；`ShouldProtectCombat` 追加 `CombatManager.Instance.IsInProgress` 判断；新增 `ActiveNobleCount` 供探针输出。
  - `PlayNobleAsync` 旧库回退路径的 `finally`：`onHit` 仅 `CanSettleNoble` 为真时调用并 try/catch，随后必定 `UnregisterNoble`、清 `PlayingNoble`、`BackToIdle`。
- `ExcaliburCard.OnPlay` 未改：仍 `await ArtoriaAnim.PlayNobleAsync(me, async () => { 清辉光 → AttackCommand(WithNoAttackerAnim) → 生成新 Excalibur })`；本轮只改表现层的等待/收尾，不新增伤害入口。

### 3.17.6 修改文件与构建

- 源码：`src/Trial/GrailTrialManager.cs`、`src/Trial/GrailTrialRewards.cs`、`src/Anim/NobleTheater.cs`、`src/Anim/ArtoriaAnim.cs`、`src/Testing/ArtoriaConsoleCmd.cs`（仅加 DebugOnly 探针/故障注入命令与 `Args` 文案）。
- 未改：游戏本体、BaseLib、`src/Cards/*`、`src/Relics/*`、`src/Powers/*`、`src/Patches/*`、`src/Trial/GrailTrialLines.cs`、`GrailTrialConfig.cs` 等；未改任何玩家可见文案或奖励配置。
- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → **0 错误**（仅既有 MSB3539 警告）；最终 `Artoria.dll` 418,816 字节，SHA-256 `AC519D01E25B7FB9DF6050CB682CFF1CF3B8EC1E3327DD23DBCB10B17658CF86`。
- 文档：原 `README.md` → `CHANGELOG.md`（更新日志/历史完整记录）；新 `README.md` 为“每次完成任务后的汇报”（本次黑屏修复汇报 + 以后约定）；本轮新增 `## 3.17` / `## 6.18` 到 CHANGELOG。
- 测试资产（仓库外 `D:\AI\work\ArtoriaTests`）：`r8_win_*.txt`、`r8_trial_relic_fault.txt`、`run_r8_all.ps1`、`r8_verify.ps1`、`r8_shots\`、`r8_*` 日志与 `r8_verify_report.txt`。



## 6.18 黑屏专项测试记录（2027-01-02：r7 回归 + r8 真实窗口）

### 6.18.1 构建、环境与范围

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → **0 错误**，仅 1 个既有 `MSB3539` 警告；最终 `Artoria.dll` **418,816 字节**，SHA-256 `AC519D01E25B7FB9DF6050CB682CFF1CF3B8EC1E3327DD23DBCB10B17658CF86`。
- 测试实例：隔离实例 `D:\AI\work\ArtoriaTests\isolated\game`（`run-artoria-scenario.ps1` 自动同步成品目录 DLL/JSON/assets；`APPDATA/LOCALAPPDATA` 私有；Steam AppID 480 隔离）；**未动真实游戏 mods/settings/存档/独立实例**。
- r7 回归：headless（FastMode Fast），24 个原场景，脚本 `run_r7_all.ps1` 顺序重跑；每场景归档 `godot.log` → `<name>.godot.log`；随后运行 `r7_verify.ps1`（报告 `r7_verify_report_rerun.txt`）。
- r8 新增：8 个 `-Windowed -Resolution 1600x900 -FastMode Fast` 真实窗口场景 + 1 个 headless `r8_trial_relic_fault`；`r8_verify.ps1` 自动断言（报告 `r8_verify_report.txt`）；截图从隔离实例 `screenshots` 归档到 `r8_shots\`。
- 试炼窗口场景使用 `artoria trial enterrest` 先进入篝火房间（模拟真实玩家在篝火界面点击「圣杯试炼」，同时关闭 `NMapScreen`，避免原版“地图打开时隐藏 Overlay”把选牌屏遮住）；宝具两个窗口场景以 `ARTORIA_ANIM_TRACE=1` 运行，保留 `NOBLE-*` 证据。
- 旧日志归档：`baseline_51d6ea6\`（上一版 51d6ea6 的 r7 日志/验证报告）用于比对，不覆盖。

### 6.18.2 原有 r7 回归重跑（最终构建）

| 场景 | 结果 | 耗时 |
|---|---|---|
| r7_smoke | PASS（Scenario completed successfully、ERROR/Exception lines: 0） | 35s |
| r7_save_probe | PASS | 39s |
| r7_save_load | PASS | 18s |
| r7_heal_r1 | PASS | 38s |
| r7_end_r1 | PASS | 37s |
| r7_end_r3 | PASS | 73s |
| r7_lines | PASS | 18s |
| r7_avalon_noenergy_fail | PASS | 29s |
| r7_avalon_priority | PASS | 54s |
| r7_fail_r1_streak | PASS | 37s |
| r7_fail_r2 | PASS | 46s |
| r7_fail_r3 | PASS | 65s |
| r7_fail_r4 | PASS | 85s |
| r7_fail_r6 | PASS | 121s |
| r7_rollback_multi | PASS | 108s |
| r7_samecard_fail | PASS | 47s |
| r7_gold_spend_fail | PASS | 46s |
| r7_relic_existing_fail | PASS | 101s |
| r7_streak_roundtrip | PASS | 32s |
| r7_recover_cardpick | PASS | 43s |
| r7_recover_decision | PASS | 44s |
| r7_recover_rollback | PASS | 47s |
| r7_recover_partial | PASS | 50s |
| r7_full6 | PASS | 125s |

- **24/24 场景 PASS**（全部 `Scenario completed successfully` 且 `ERROR/Exception lines: 0`）；`r7_verify.ps1`：**`R7_VERIFY_RESULT pass=324 fail=0`**（报告 `r7_verify_report_rerun.txt`；旧版 51d6ea6 的报告 `r7_verify_report.txt` 307/0 保留为基线）。
- 与本轮改动直接相关的场景观察：
  - `r7_recover_cardpick`：recover 后 `pending=cardpick` 再次出现（日志 `pending=cardpick` 计数 3 ≥ 2）；`UI-INTERRUPT` 记录旧挂起任务被解除；旧流程不再把新代卡牌记录误标 skipped，新恢复流程重新显示选牌并完成；最终 `claimedActs=[OVERGROWTH]`、`gold=116`、`deckCount=11`（无重复发奖/加牌）。
  - `r7_recover_decision`：旧决策弹窗被解除，恢复后重新显示决策，`continue` 继续到 R2、`ok` 进入第 2 轮（`encounter=OVERGROWTH_CRAWLERS`）。
  - `r7_recover_rollback` / `r7_recover_partial`：失败回滚中途读档后重启 `DriveFailureAsync` 续做，旧代回滚写保护不污染新代；最终金/HP/牌组/失败状态与原断言一致。
  - `r7_full6`：沿用原脚本（`testselector on` + 真实弹窗/真实选遗物屏由 `pick` 驱动）仍六轮全通（gold、deck、relics 与原基线一致）。
  - 其余场景（即时奖励/额外奖励/强化/删牌/回滚/连败/台词/存档往返）全部保持原断言通过。
- **关于 `r7_verify.ps1` 的 4 条断言修正（测试本身对随机台词/环境用户名的硬编码，不是产品行为回归）**：首轮自动校验报 4 条 FAIL：
  1. `r7_fail_r1_streak` 把第二次失败台词写死为「别硬撑了，真不行就歇会儿再战。」；实际随机抽到同属 `fail_streak` 池的「怎么越打越顺手……指输得顺手。」（其余台词池断言已确认来自正确池）。
  2. `r7_lines` 的 3 条 `{user}` 断言写死了上一轮隔离环境的玩家名 `Test Host` 以及固定抽取顺序；本轮隔离环境 `PlatformUtil.GetPlayerNameRaw` 返回 `1`，日志实际为「我打1，真的假的？」「很抱歉没让1大人使用全力」「连一刻都没有为1的死感到悲伤…」，替换逻辑正常、无 `{user}` 残留。
  - 已把这 4 条改为语义断言：`FAILED-BEGIN ... streak=2` 的台词必须属于 `$pools['fail_streak']`；`start_taunt/fail_early/all_clear` 的 `resolved` 必须等于该行 `raw` 用日志中的实际 `user=[…]` 自然替换 `{user}`（含「{user}大人」→「<user>大人」无多余空格），且存在含 `{user}` 的样本；其余断言一条未改。
  - 修正后重跑 `r7_verify.ps1`：`pass=324 fail=0`（断言总数比基线 307 多 17，因本轮 24 个场景的 `.godot.log` 全部归档并参与逐行断言）。未为“假绿”放松产品行为要求。

### 6.18.3 新增 r8 真实窗口测试结果

| 场景 | 方式 / 耗时 | 覆盖 | 结果与关键证据 |
|---|---|---|---|
| r8_win_normal_battle | 窗口 1600x900 Fast，35s | 普通（非试炼）战斗结束→原版 `NRewardsScreen`→`press ui_confirm`→地图 | PASS：`PATCH-REWARDS` 未触发（未接管普通战斗）；`overlayTop=NRewardsScreen`；之后 `mapOpen=1 mapVisible=1 modal=none pending=none nobleActive=0 nobleTheaters=0`；截图 `r8_normal_rewards/r8_normal_map`（已人工查看：搜刮奖励屏、地图正常渲染） |
| r8_win_trial_r1 | 窗口，46s | 真实篝火入口 `enterrest` → R1 开始提示/战斗/真实原版 `NChooseACardSelectionScreen`（`pick` 反射 `SelectHolder`）/二选一弹窗/决策弹窗/主动结束提示→地图 | PASS：`pending=notice`+`modal=NGenericPopup` 两次；`pending=cardpick[...]`+`overlays=1 overlayTop=NChooseACardSelectionScreen`；`pending=extra/decision`+`modal=NGenericPopup`；最终 `active=0 claimedActs=[OVERGROWTH] gold=116 deckCount=11 pending=none`、`mapOpen=1 modal=none overlays=0`；`CARD-SCREEN selected=`、`DECISION round=1 end=True`、`RETURN-MAP ok`；截图 `r8_trial_r1_card_screen`（已查看：真实三选一选牌屏）、`r8_trial_r1_combat`（已查看：真实战斗界面+Saber立绘） |
| r8_win_trial_fail | 窗口，34s | 致命伤害→`ShouldDie` 试炼保护→失败回滚→`EnterRoom(new MapRoom())`→失败提示弹窗→确认 | PASS：`FAILED-BEGIN round=1`、`FAILED-ROOM entered`、`FAILED-DONE`；`failPhase=[done] hp=77/77 gold=99 claimedActs=[] pending=none`；`room=MapRoom`、`modal=none overlays=0`；截图 `r8_trial_fail_notice`（已查看：失败提示+77/77） |
| r8_win_ui_fault_popup | 窗口，35s | `uifault popup-create`：正常模式弹窗创建失败→开始提示跳过继续进战斗；卡牌真实选完；二选一→skipped；决策→`DECISION-FALLBACK end-retain-rewards`；结束提示失败→仍回地图 | PASS：`NOTICE-UI result=Unavailable`×2、`EXTRA-UI result=Unavailable`×1、`DECISION-UI result=Unavailable`×1、`REWARD choice unavailable`×1；godot 日志 `REWARD gold granted`×1、`REWARD card granted`×1、无 `REWARD-ABORT`；`active=0 claimedActs=[OVERGROWTH] gold=116 deckCount=11 pending=none`；截图 `r8_ui_fault_after_rewards`（已查看：地图正常、金币 116） |
| r8_win_ui_popup_killed | 窗口，52s | 弹窗被直接 `QueueFree()`（OpenModal 短暂悬挂）或 `NModalContainer.Clear()`（原版清理顺序）销毁：TCS 解除、同代重建、流程完成 | PASS：`DEBUG-UI-POPUP queued-free directly`、`DEBUG-UI-POPUP cleared via NModalContainer.Clear`；`LIFECYCLE-RETRY`×3（notice/extra/decision 各重建一次）；uistate 重建后 `modal=NGenericPopup modalValid=1`；无 `Screen invariant violated`/`was freed`；最终 `active=0 claimedActs=[OVERGROWTH] gold=116 deckCount=11 mapOpen=1 pending=none modal=none overlays=0`；截图含 killed/rebuilt 对照 |
| r8_win_noble_survive | 窗口，46s（`ARTORIA_ANIM_TRACE=1`） | Excalibur 舞台（敌人存活 22/40、33/51）：演出结束→舞台销毁、Saber 立绘可见、战斗可继续 | PASS：`NOBLE-END completed=True`、`NOBLE-THEATER-DISPOSED`、`NOBLE-RESTORE sabreVisible=1`、`NOBLE-DAMAGE-NODE onHit` 均×1；演出中 `nobleActive=1 nobleTheaters=1 saberVisible=0` → 结束后 `nobleActive=0 nobleTheaters=0 saberVisible=1`、`room=CombatRoom`；截图 `r8_noble_survive_after`（已查看：正常战斗界面、Saber立绘恢复正常、敌人在场） |
| r8_win_noble_kill | 窗口，55s（`ARTORIA_ANIM_TRACE=1`） | 非试炼普通战斗：Excalibur 击杀最后一个敌人→保护延后到 17.5s 收招→战斗结束→原版奖励屏→`press ui_confirm`→地图 | PASS：`NOBLE-DAMAGE-NODE onHit`×1、`NOBLE-END completed=True`×1、`NOBLE-THEATER-DISPOSED`×1、`NOBLE-RESTORE sabreVisible=1`×1、无 `NOBLE-SETTLE-SKIPPED`；演出后 `overlayTop=NRewardsScreen nobleActive=0 nobleTheaters=0`；按确认后 `mapOpen=1 mapVisible=1`；截图 `r8_noble_kill_after/r8_noble_kill_map` |
| r8_win_trial_full6 | 窗口，132s | 六轮全通（真实篝火入口；`testselector on` 驱动强化/删牌选择器；真实弹窗 + 真实原版 `NChooseARelicSelection` 遗物三选一；全通提示→地图） | PASS：`FINAL-PASS`×1；`pending=relicpick[...]`+`overlays=1 overlayTop=NChooseARelicSelection`；最终 `active=0 claimedActs=[OVERGROWTH] gold=536 deckCount=17 pending=none failPhase=[]`、`relics` 含 `FAR_AVALON_RELIC`、`mapOpen=1 modal=none overlays=0`；截图 `r8_full6_r6_relic_screen`（已查看：真实「选择一件遗物」三选一）、`r8_full6_r6_final_notice`、`r8_full6_map` |
| r8_trial_relic_fault | headless，126s | R6 `uifault relic-create`：正常模式遗物 UI 创建失败→重试一次仍失败→遗物记录 skipped→流程不挂起→全通提示→地图 | PASS：`RELIC-UI-UNAVAILABLE create-failed`×2、`REWARD relic skipped id=c1-r6-relic-2 outcome=Unavailable`×1、无 R6 `REWARD relic granted`、`FINAL-PASS`×1；最终 `active=0 claimedActs=[OVERGROWTH] pending=none`；无 `REWARD-FLOW-ERROR`/`REWARD-ABORT` |

- 自动断言：`r8_verify.ps1` → **`R8_VERIFY_RESULT pass=114 fail=0`**（报告 `r8_verify_report.txt`）；截图归档 `r8_shots\` 共 **31 张** PNG（2419×1361）；9/9 场景 `Scenario completed successfully` 且 `ERROR/Exception lines: 0`；9 个 `.godot.log` 归档均无 `REWARD-FLOW-ERROR`/`WON-ERROR`/`FAILED-ERROR`/`UI-INTERRUPT-ERROR`/`REWARD-ABORT-ERROR`。
- 说明：本轮“真实窗口测试”指 `-Windowed -Resolution 1600x900` 启动真实游戏窗口/真实渲染，使用原版 UI 节点（`NGenericPopup`、`NChooseACardSelectionScreen`、`NChooseARelicSelection`、`NRewardsScreen`、`NMapScreen` 等）并让原版 `SelectHolder`/按钮回调/`NOverlayStack.Remove`/`NModalContainer.ClearIfOpen` 生命周期真实执行；试炼场景先 `artoria trial enterrest` 模拟真实篝火入口（关闭地图屏幕，Overlay 才真实可见）。驱动方式是 ScenarioRunner 调试命令（`artoria trial ok/continue/claim/extra/pick`、`uifault`、`uikill-popup`、`press ui_confirm` 等），不是 CUA 人工鼠标逐屏点按，也不等价于真实玩家完整通关一局；真实游戏人工验收项见 README 第六节。

### 6.18.4 已证实与仍需真实游戏人工验证（本轮结论）

**已由本轮代码审查 + 编译 + 自动/窗口测试证实：**
1. 正常游戏模式下 `NGenericPopup` 创建失败/返回 null/`NModalContainer` 不可用/`Add` 被静默拒绝时，不再永久等待：`ShowNoticeAsync` 跳过提示继续；`AskContinueOrClaimAsync` 回退为“结束试炼并保留已得奖励”；`AskHealOrUpgradeAsync` 把 `choice` 记录标 skipped（不回血/不强化）；流程最终回到地图（r8_win_ui_fault_popup 实测）。
2. `PickRelicAsync` 正常模式 `ShowScreen` 失败时不再永久等待：重试一次后 `Unavailable` → 遗物记录 `skipped`，后续流程继续；R6 遗物 UI 失败仍可走到全通提示→地图（r8_trial_relic_fault 实测）。
3. 弹窗被外部直接 `QueueFree()`（OpenModal 短暂指向已释放节点）或经 `NModalContainer.Clear()`（原版清理顺序）销毁时，挂起任务被解除、同代重试重建成功、无 `Screen invariant violated`、无残留模态；最终流程完成（r8_win_ui_popup_killed 实测：notice/extra/decision 各重建一次）。
4. 读档/recover 时旧挂起 UI 任务被统一解除（不再永久挂起泄漏），旧代奖励/回滚流程退出且不写新代记录；新代恢复重新显示选牌/决策并完成；无重复发奖（r7_recover_cardpick/decision/partial/rollback 实测）。
5. 奖励流程异常/超限有安全收尾：`pending/granting` 标 skipped 不重放、`granted` 保留、结束本次挑战不冒领全通/不扣血、多级返回地图；`ReturnToMapAsync` 多级兜底（代码审查 + r7 全量回归确认正常路径无回归；**发放 API 异常注入未在真实战斗内直接触发**，属于代码审查/逻辑验证范围）。
6. 失败回滚后回地图并显示/确认失败提示；UI 不可用不再永久锁死篝火（r8_win_trial_fail 实测正常路径 hp=77/77、gold=99、room=MapRoom；**UI 不可用分支为代码审查**）。
7. Excalibur 舞台：演出结束/超时/中断时一定释放全屏黑底 `CanvasLayer`（`nobleTheaters=0`），Saber 原立绘恢复可见（`saberVisible=1`），`_nobleActive=0`（r8_win_noble_survive 实测）；击杀最后敌人时战斗正常进入原版奖励屏并可返回地图，`onHit` 恰好 1 次（r8_win_noble_kill 实测）；旧库回退路径 finally 的异常泄漏已修复（代码审查；本轮窗口测试用新 Atlas）。
8. 六轮试炼全通窗口流程（真实弹窗 + 真实遗物三选一屏）最终 `active=0`、`claimedActs=[OVERGROWTH]`、`gold=536`、`deckCount=17`、`FAR_AVALON_RELIC` 到手、`modal=none/overlays=0/mapOpen=1`（r8_win_trial_full6 实测）。
9. 非圣杯试炼的普通战斗结束→原版奖励屏→地图（r8_win_normal_battle 实测）；普通战斗里 Excalibur 击杀最后敌人→奖励屏→地图（r8_win_noble_kill 实测）；说明本轮修复的宝具舞台/保护计数是跨试炼风险点，且未破坏普通战斗通用流程。
10. 原有 r7 回归 24 场景全部 PASS；`r7_verify.ps1` 的 324 条断言在 4 条随机/用户名硬编码断言语义化后 0 FAIL；TestMode/UseTestSelectors/调试命令驱动路径保留。

**仍需真实游戏人工验证（自动测试不能替代）：**
1. 真实游戏（非 ScenarioRunner）用阿尔托莉雅完整走一轮六轮试炼：真实点击 `NGenericPopup` 按钮（继续/结束/确认/二选一）、原版选牌/遗物/强化/删牌屏的鼠标/手柄操作、第 4 轮单遗物与第 6 轮遗物三选一的真实交互与截图。
2. 真实游玩中事件选项触发战斗 → 使用 Excalibur（含命中前切场景/退出到主菜单/快速结束）→ 事件返回/地图无黑屏；以及普通战斗结束后的原版奖励屏真实点击。
3. 真实“意外 UI 生命周期”场景：游戏内切场景/读档/退出到主菜单恰逢弹窗或选牌/遗物屏显示、模态被其他模组弹窗占用（`NModalContainer.Add` 拒绝）时的实际表现与回退结果。
4. 真实奖励发放 API/序列化异常的触发（正常游戏无法注入）：`AbortRewardFlowAfterErrorAsync` / `ReturnToMapAsync` 兜底与“不重复发奖”目前由代码审查 + 正常路径回归证明；真实故障注入需在开发构建/断点环境验证。
5. 真实游戏中 `Engine.TimeScale`/暂停状态异常或长时间暂停时宝具舞台的强制收尾（当前 3s 停滞/90s 活跃/600s 墙钟为保守阈值，需真实设备确认无误杀/无残留）；旧库回退（新 Atlas 资源缺失）路径的 onHit 异常/中断行为。
6. 真实玩家 Steam 名字的 `{user}` 台词、真实存档退出重进“继续”的 `NGame.LoadRun` 端到端恢复（本轮沿用 `recover`/`dumpsave`/`loadfile` 模拟路径，未变）。
7. 其他已装模组共存下的场景切换/模态交互（本轮隔离实例仅启用 BaseLib/RitsuLib/Artoria 相关依赖）。

**已知边界（不冒充已修复）：**
- 原版 `NCombatUi.ShowRewards`（普通战斗/事件战斗奖励）自身在 `OfferRoomEndRewards` 内抛异常时仍由原版 `TaskHelper.RunSafely` 记录并停住，本模组不接管普通战斗；若真实游戏非试炼黑屏复现，先按 `godot.log`/`artoria trial uistate` 排查是否宝具残留/原版异常。
- 奖励发放 API 抛异常发生在“资源已变更但记录尚未写回”的极窄窗口时：本轮策略是把 `granting` 标 skipped 而不重放（绝不重复发放）；极少数“已实际发放但未记为 granted”的奖励会被保守地留在玩家身上（不会补发、不会撤销），这是有意的防重复发奖边界。
- 决策 UI 不可用时的回退是“结束并保留已得奖励”（不是继续下一轮）；若玩家本意继续挑战，可在篝火重新开启新挑战（未标记本幕已领取）。
- 宝具舞台压在 `SceneTree.Root` 的既有实现未改（未改无关机制）；新增的 IsAlive/房间校验/超时/立即隐藏移除用于保证可靠释放；极端情况下 600s 强制收尾仍可能提前结束超长暂停中的宝具（正常游戏不会）。
- 试炼窗口场景用 `enterrest` 模拟真实篝火入口，但 `ok/continue/claim/extra/pick` 仍是调试命令反射原版按钮/`SelectHolder`；普通战斗窗口场景的 `press ui_confirm` 是真实输入动作（`InputEventAction`），其焦点前提已满足（`NGame.IsGameFocusedWindow`）。
- 未做：真实人工鼠标/手柄整局验收、真实事件链完整回归、与全部已装模组共存回归、旧库（非新 Atlas）窗口实机宝具异常注入。

---

## 3.18 高速多动流三张核心卡牌：星之加护 / 疾风架势 / 王之恩赐（2027-01-02）

**范围**：只实现任务指定的三张牌（星之加护、疾风架势、王之恩赐），不实现辉光转化/辉光引导或其它高速多动流卡牌，不改现有防御反击流玩法（`CounterPhase` / `CounterPower` / 反击伤害 / 卡牌数值零改动），不永久修改牌组的费用/消耗/强化数据。

### 3.18.1 改动的文件

- 新增：
  - `src/Cards/StarBlessingCard.cs`（星之加护，能力牌 `ARTORIA-STAR_BLESSING_CARD`）
  - `src/Powers/StarBlessingPower.cs`（星之加护 Power `ARTORIA-STAR_BLESSING_POWER`：全局费用修正 + 魂缚施加 + 结算位置改消耗堆 + 下回合抽牌前回收）
  - `src/Cards/GaleStanceCard.cs`（疾风架势，技能牌 `ARTORIA-GALE_STANCE_CARD`）
  - `src/Powers/GaleStancePower.cs`（疾风架势 Power `ARTORIA-GALE_STANCE_POWER`：本回合每打出一张牌获得格挡，回合结束移除）
  - `src/Cards/KingsGraceCard.cs`（王之恩赐，技能牌 `ARTORIA-KINGS_GRACE_CARD`：全牌临时强化 + 消耗）
- 修改（仅调试命令，DebugOnly）：
  - `src/Testing/ArtoriaConsoleCmd.cs`：`DumpPile` 每张牌追加 `aff=…|costsX=…|base=…|canonical=…`；`StateLine` 追加 `deck=[…|lvl=…|cost=…]`（Run 永久牌组）；`DumpPowers` 追加 `StarBlessingPower{marked=n}` / `GaleStancePower{pending=n}`；`texts` 列表新增两个 Power；新增 `artoria chains [apply <n>|clear|state]`（模拟原版魂缚锁链施加到玩家）。
- 重新构建 `Artoria.dll`。未改游戏本体、BaseLib、现有卡牌/遗物/反击逻辑/圣杯试炼逻辑。

### 3.18.2 复用的原版机制（以 `tools\decompiled\sts2` 反编译源码核实）

1. **魂缚 = 原版 `Bound` Affliction（`MegaCrit.Sts2.Core.Models.Afflictions.Bound`，BOUND，中文标题「魂缚」）**
   - 原版 `Bound` 自身没有逻辑；规则在 `ChainsOfBindingPower`（魂缚锁链：`AfterCardDrawn` 给玩家抽到的前 Amount 张牌 `CardCmd.AfflictAndPreview<Bound>`、`ShouldPlay`/`BeforeCardPlayed` 限制每回合只能打出 1 张带 Bound 的牌、`BeforeSideTurnEnd(participants.Contains(Owner))` 用 `CardCmd.ClearAffliction` 清掉玩家所有牌的 Bound）。原版由 Queen 等怪物用 `PowerCmd.Apply<ChainsOfBindingPower>(ctx, targets, amount, Creature, null)` 施加到玩家身上。
   - 玩家身上没有魂缚锁链时，`Bound` 只是留在牌上的标记、没有限制、也不会被回合结束清除 → 可以跨回合保留作为回收识别标记。这满足任务「魂缚跨回合识别」的要求；原版「每回合 1 张 + 回合结束清除」的玩法仅在玩家有魂缚锁链时照原版生效，没有改动它。
   - 施加用 `CardCmd.Afflict<Bound>(card, 1m)`；清除用 `CardCmd.ClearAffliction(card)`。原版每张牌只能有一个 Affliction（`AfflictionModel.CanAfflict` 在已有别的 Affliction 时返回 false）。
2. **神化 = 原版 `Apotheosis`**：`OnPlay` 直接 `foreach (CardModel allCard in Owner.PlayerCombatState.AllCards) if (allCard != this && allCard.IsUpgradable) CardCmd.Upgrade(allCard);`。`PlayerCombatState.AllPiles` = Hand / Draw / Discard / Exhaust / Play 五个战斗牌堆；`AllCards` 是五堆全部牌的并集。`CardCmd.Upgrade` 同步 `UpgradeInternal() + FinalizeUpgradeInternal()`，内部再次检查 `IsUpgradable`，并在 `CombatManager.IsEnding` 时直接返回。战斗中的牌是本场战斗的副本，战斗结束 `PlayerCombatState.AfterCombatEnd` 清空全部战斗牌堆 → 升级自然只在本场战斗有效，不写回 Run 牌组。
3. **全局费用修正**：`CardEnergyCost.GetWithModifiers` 在 `_base < 0` 或 `CostsX` 时直接返回 `_base`（X 费牌/负费用牌不会经过全局修正）；其余情况先应用本地 modifiers，再 `Hook.ModifyEnergyCostInCombat`（遍历战斗监听者的 `TryModifyEnergyCostInCombat` 再 `TryModifyEnergyCostInCombatLate`），最后 `Math.Max(0, num)`。原版 `CorruptionPower`（Late 把技能牌设为 0）、`TangledPower`（+1）、`VoidFormPower` 等都用这个钩子。星之加护在早段 `TryModifyEnergyCostInCombat` 里只减本玩家的、`originalCost > 0` 且非 X 费的牌。
4. **打出结果牌堆**：`CardModel.OnPlayWrapper` 在 `GetResultLocationForCardPlay()`（默认：Power 牌或 `IsDupe` → `None` 移出战斗；`ExhaustOnNextPlay` 或有 `CardKeyword.Exhaust` → `Exhaust`；否则 `Discard`）之后调用 `Hook.ModifyCardPlayResultLocation` → 各模型 `ModifyCardPlayResultLocation`。原版 `CorruptionPower` 用它把技能牌改到 `Exhaust`、`FeralPower` 用它把 0 费攻击牌改回 `Hand`。星之加护用同一个钩子把原本进 `Discard` 的牌改到 `Exhaust`。
5. **回收时机**：`CombatManager.StartTurn` 中 `Hook.BeforeSideTurnStart`（748 行）→ `SetupPlayerTurn`（805 行：重置能量 → `Hook.BeforeHandDraw`(928) → `ModifyHandDraw` → `CardPileCmd.Draw`(949) → `Hook.AfterPlayerTurnStart`）→ 之后才是 `Hook.AfterSideTurnStart`(811)。也就是说 `AfterSideTurnStart` 在正常抽牌**之后**，不能用；星之加护的回收放在 `BeforeHandDraw`（早于 `CardPileCmd.Draw`，且 `Hook.BeforeHandDraw` 是按监听者顺序 `await`）。`CardPileCmd.Add(card, PileType.Draw, CardPilePosition.Top)` 把牌插到抽牌堆 `Cards[0]`（顶），下一次抽牌从顶取。
6. **每打一张牌获得格挡**：参考原版 `AfterimagePower`（余像）的写法——`BeforeCardPlayed(CardPlay)` 记录「这张牌开始打出时本 Power 的层数」，`AfterCardPlayed` 再用记录值调用 `CreatureCmd.GainBlock`，因此不会对自己生效前已开始打出的牌触发（疾风架势自身 OnPlay 里才 Apply，故自身不触发）。原版余像用 `ValueProp.Unpowered`（不吃敏捷/虚弱）；本卡按任务「按正常格挡机制结算，遵循现有格挡规则」改用 `ValueProp.Move`：原版 `DexterityPower`/`FrailPower` 只在 `props.IsPoweredCardOrMonsterMoveBlock()`（也就是 Move）时修正格挡，因此疾风架势的格挡正常吃敏捷/虚弱，并按原版规则在回合开始时清空。
7. **能力牌持续时间**：`StarBlessingPower` / `GaleStancePower` 继承模组 `ArtoriaPower : CustomPowerModel`，由 `PowerCmd.Apply` 施加；GaleStancePower 在 `AfterSideTurnEnd(side == CombatSide.Player)` 里 `PowerCmd.Remove(this)`。

### 3.18.3 星之加护（`ARTORIA-STAR_BLESSING_CARD`）

- 能力牌（`CardType.Power`），稀有 `CardRarity.Rare`，目标自己，不消耗。
- 费用：基础 **3**；`+` **2**；`++` **1**（每级 `EnergyCost.UpgradeBy(-1)`）。任务只写了基础 3 费、没有指定强化效果；模组规则所有卡可强化两次，这里只做原版能力牌常见的降费，不改任何机制、卡面文案不随等级变化。
- 效果实现：
  1. **费用降低 1（最低 0）**：`StarBlessingPower.TryModifyEnergyCostInCombat` — 只对本玩家拥有的牌、`!CostsX && originalCost > 0` 时 `modifiedCost = max(0, originalCost - 1)`；不写 `_base` / `Canonical` / 升级数据 / Run 牌组。X 费牌不经过（原版提前返回）；0 费牌保持 0；升级降费牌先由 `CardCmd.Upgrade` 改基础费用再经本钩子减 1；原版 Late 设 0 类修正（如 Corruption）在之后覆盖；最终由原版再钳一次 0。只在本场战斗内存在该 Power 时生效。
  2. **每打出一张牌该牌获得魂缚**：`StarBlessingPower.AfterCardPlayed` — 仅 `cardPlay.Card.Owner == Owner.Player`（只统计本玩家实际打出的牌；未打出的手牌/抽牌堆/弃牌堆/未出场牌不接触）。`CardCmd.Afflict<Bound>(card, 1m)` 施加原版魂缚（Amount=1，不叠加）；已有 Bound 不重复施加；已有其它 Affliction（原版不能再加第二个）时 `Afflict` 返回 null，这张牌不会获得魂缚、也不改成消耗，按原版位置结算。`IsDupe` 复制牌不处理。能力牌打出后原版直接移出战斗，会给它施加 Bound（不记辅助标记），但不在任何牌堆、不会回收。
  3. **实际打出的牌进入消耗堆（临时消耗）**：`ModifyCardPlayResultLocation` — 仅把本玩家打出的、原版结果位置是 `PileType.Discard` 的、非 `CardType.Power`、非 `IsDupe`、且没有其它 Affliction 的牌改成 `PileType.Exhaust`。原本自带 `Exhaust`（或 `ExhaustOnNextPlay`）的牌结果本来就是 `Exhaust` 保持；能力牌/复制牌原版结果 `None`（移出战斗）保持；被其它效果改到 `Hand`/`Draw` 等的保持（尊重其它效果）。所以正常牌与原本自带消耗的牌都在本回合进入消耗堆并带 Bound。
  4. **下一回合开始（正常抽牌前）回收到抽牌堆顶并清除魂缚**：`StarBlessingPower.BeforeHandDraw(player, choiceContext, combatState)` — 仅 `player == Owner.Player`。取 `PlayerCombatState.ExhaustPile.Cards` 中 `c.Affliction is Bound || _boundCards.Contains(c)` 的牌快照；倒序遍历并逐张 `await CardPileCmd.Add(card, PileType.Draw, CardPilePosition.Top)`（消耗堆 `Cards[0]` 是最早进入的，倒序插顶后最早进入的牌位于抽牌堆最顶 → 下回合最先抽到，保持打出/进入消耗堆的顺序）；对仍在消耗堆的牌，`CardCmd.ClearAffliction(card)` 若还有 Bound 则移除；同时从 `_boundCards` 移除。正常抽牌随后进行：回收的牌全部在抽牌堆顶、优先被抽到。每张牌只处理一次（快照 + 移出消耗堆），不会重复加入或丢失。原版自带 `Exhaust` 关键词保持（只移除 Bound，不动卡牌自身的消耗关键词）。
  5. **辅助标记 `_boundCards`**：记录本 Power 成功施加过魂缚（或原版锁链先给了 Bound）的非 Power 卡牌引用。若玩家身上有原版魂缚锁链 `ChainsOfBindingPower`：原版会在 **玩家回合结束（BeforeSideTurnEnd）** 用 `ClearAffliction` 清掉所有 Bound（任务提示的「回合结束提前清除」），此时下回合回收仍凭 `_boundCards` 识别并把牌收回、清标记；不改 `Bound` / `ChainsOfBindingPower` 的任何原版行为（原版的每回合 1 张限制、抽牌时施加、回合结束清除都照旧）。
  6. **不叠加**：`PowerStackType.Single`；卡牌 `OnPlay` 若 `Owner.Creature.Powers.OfType<StarBlessingPower>().Any()` 则直接返回（第二张星之加护不重复施加，也不叠加减费）。表现：`ArtoriaAnim.PlaySpell02`（纯表现）。
- 卡面（`StarBlessingCard.Localization`）：
  - title：`星之加护`；description：`本场战斗中，你的卡牌费用降低 1 点（最低为 0）。\n每当你打出一张牌，使其获得[gold]魂缚[/gold]。在你的下个回合开始时，将消耗堆中所有带有魂缚的牌放回抽牌堆顶，然后移除这些牌的魂缚。`（`[gold]消耗[/gold]` 不由本卡添加；本卡不消耗）。
  - Power 描述同义（`Amount` 占位，canonical 显示 1）。等级标题自动为 `星之加护+` / `星之加护++`。

### 3.18.4 疾风架势（`ARTORIA-GALE_STANCE_CARD`）

- 技能牌（`CardType.Skill`），**罕见 `CardRarity.Uncommon`**（任务未指定稀有度；与同模组「反击架势」及原版同类「余像」同为 Uncommon），目标自己，不消耗，费用 1（+ / ++ 仍 1，不降费）。
- 每张后续牌获得格挡：基础 **2**；`+` **3**；`++` **3**（任务只指定「强化后 3 点」，++ 保持 3，未擅自新增其它效果）。
- `GaleStancePower`（`PowerType.Buff`，`PowerStackType.Counter`，`ArtKey = afterimage_power`）：
  - `Amount` = 每张后续打出的牌获得的格挡（`OnPlay` 用 `PowerCmd.Apply<GaleStancePower>(ctx, Owner.Creature, blockPerPlay, Owner.Creature, this)` 施加）。
  - `BeforeCardPlayed(CardPlay)`：仅 `cardPlay.Card.Owner.Creature == Owner`（本玩家的牌）→ `_pendingAmounts[cardPlay.Card] = Amount`（用索引器，重放同一张牌不抛异常）。
  - `AfterCardPlayed(choiceContext, cardPlay)`：仅本玩家的牌 → `_pendingAmounts.Remove(cardPlay.Card, out int value)` 成功且 `value > 0` → `await CreatureCmd.GainBlock(Owner, value, ValueProp.Move, null, fast: true)`（正常格挡机制：吃 `DexterityPower`/`FrailPower` 等 Move 修正、按原版加格挡、触发格挡相关钩子、回合开始按原版规则清空；不改变敌人或其它来源）。
  - **自身不触发自身效果**：疾风架势是在自己的 `OnPlay` 里才施加本 Power；它自己的 `BeforeCardPlayed` 发生时 Power 还不存在，`_pendingAmounts` 里没有这张牌 → 自己的 `AfterCardPlayed` 不触发。只统计「打出这张牌之后的其他卡牌」（以及之前已存在的层数，见叠加）。
  - **只统计本玩家实际打出的牌**：`Owner.Player` 检查 + `cardPlay.Card.Owner.Creature == Owner`；敌人行动、敌人攻击、遗物/能力直接产生的格挡、非出牌行为都不会进入 `BeforeCardPlayed`/`AfterCardPlayed`。
  - **本回合结束失效**：`AfterSideTurnEnd(choiceContext, side, participants)` 且 `side == CombatSide.Player` 时 `_pendingAmounts.Clear(); await PowerCmd.Remove(this)`。敌方回合结束 / 下一玩家回合不再有本 Power。
  - **无触发次数上限**（不设计数上限）。
  - **多次打出叠加**：`Counter` + `PowerCmd.Apply` 把 Amount 相加（与原版余像一致）。第二张疾风架势在它自己的 `BeforeCardPlayed` 时记录当时 Amount（第一层的值）→ 它会获得第一层给的格挡（它是第一层生效之后打出的「其他牌」），再把自己的层数叠加上去；之后打出的牌按当时 Amount 结算。每张牌用「开始打出时」的 Amount，不会被之后叠层追溯。
  - 表现：`ArtoriaAnim.PlaySpell`（纯表现）。
- 卡面：title `疾风架势`；description `本回合中，每当你打出另一张牌，获得 {BlockPerPlay:diff()} 点格挡。`；基础显示 2，`+`/`++` 显示 3；能力 Power 描述 `本回合中，每当你打出另一张牌，获得 {Amount} 点格挡。`

### 3.18.5 王之恩赐（`ARTORIA-KINGS_GRACE_CARD`）

- 技能牌（`CardType.Skill`），稀有 `CardRarity.Rare`，目标自己；`CanonicalKeywords => { CardKeyword.Exhaust }`（卡面自动带 `[gold]消耗[/gold]`，正文不重复写）。
- 费用：基础 **2**；`+` **1**（`EnergyCost.UpgradeBy(-1)`）；`++` **1**（任务只指定「强化后费用降为 1」，++ 保持 1 费与消耗，未新增其它效果）。
- `OnPlay`（同步，参考原版 `Apotheosis`）：`foreach (CardModel allCard in Owner.PlayerCombatState.AllCards) { if (allCard != this && allCard.IsUpgradable) CardCmd.Upgrade(allCard); }`
  - 覆盖当时战斗中的五个牌堆：手牌、抽牌堆、弃牌堆、消耗堆、出牌堆（`AllCards`）。包括已经在消耗堆里的牌（例如之前打出的牌）。
  - 排除自身（正在打出的王之恩赐不升级自己；随后它凭自带 `Exhaust` 进入消耗堆）。
  - **只强化打出时已经存在的牌**：一次性遍历，不注册任何持续监听/全局强化状态；之后新加入手牌的牌、由其它牌（如风王铁槌生成风王结界）生成的新牌保持 0 级。
  - **已有强化按原版规则**：`CardCmd.Upgrade` 内部 `IsUpgradable` 检查：原版卡（`MaxUpgradeLevel = 1`）已 `+` 的跳过；模组 Artoria 卡（`MaxUpgradeLevel = 2`）`+` 可再升到 `++`；已满级跳过。不重复升级到超出上限。
  - **只在本场战斗有效**：升级的是 `PlayerCombatState` 的战斗牌副本，不触碰 `Player.Deck`（Run 永久牌组）或 `RunState` 牌组；`PlayerCombatState.AfterCombatEnd` 清空五堆后，下一场战斗从永久牌组重新克隆出 0 级牌。本场战斗中 `artoria state` 的 `deck=[…]` 始终显示 Run 牌组 lvl 0。
  - 与其它费用修正叠加：升级可能改 `_base`（如原版 `Apotheosis` 2→1、`Body Slam` 1→0；模组 `风王铁槌` ++ 才降 1），之后星之加护的全局 -1 按原版 `GetWithModifiers` 依次作用，最后原版钳 0（不会负）；X 费牌升级后仍 `CostsX`，不被星之加护减费。
  - 表现：`ArtoriaAnim.PlaySpell02`（纯表现）。
- 卡面：title `王之恩赐`；description `强化当前战斗中所有已存在的卡牌，持续至本场战斗结束。`；`+`/`++` 标题自动为 `王之恩赐+` / `王之恩赐++`。

### 3.18.6 已知限制 / 未覆盖的特殊情况（如实说明）

1. **强化档位的取舍**：模组所有卡可强化两次，但任务只给了星之加护基础 3 费（未指定强化）、疾风架势基础 2/强化 3、王之恩赐基础 2 费/强化 1 费。本轮在不改变设计的前提下补齐两档：星之加护 `+` 2 费 / `++` 1 费；疾风架势 `++` 保持 3；王之恩赐 `++` 保持 1 费与消耗。没有自造其它效果。若产品希望 `++` 有其它效果，需要另行指定。
2. **原版「一张牌只能有一个 Affliction」**：若打出的牌已经有其它 Affliction（例如缠身 Entangled、污染 Tainted、束缚 Bound 以外的…… Bound 本身除外），`CardCmd.Afflict<Bound>` 返回 null；这张牌不获得魂缚，也**不会**被改成进消耗堆（保持原版弃牌/自带消耗位置），因此不会被回收。没有为此引入第二套标记来绕过原版 Affliction 互斥（避免破坏原版规则）。
3. **能力牌 / 复制牌不回收**：原版 `GetResultLocationForCardPlay` 对 `CardType.Power` 或 `IsDupe` 返回 `PileType.None`（打出后移出战斗、不进入任何牌堆）。即使按效果给它们施加了 Bound，它们也不在消耗堆，回收只扫描消耗堆 → 不回收；星之加护/风王结界/风王铁槌等能力牌与双发复制牌保持原版不进牌堆循环的规则。第二张星之加护打出同样不被回收、也不叠加。
4. **尊重其它结算位置修改**：`FeralPower` 等把牌送回 `Hand`/`Draw` 时，本 Power 只在 `location.pileType == PileType.Discard` 时改成 `Exhaust`，其它情况不动 → 这类牌不会进消耗堆，也就不会被回收（按任务「实际打出的牌获得魂缚」仍会施加 Bound 并保留在手中/其它牌堆，直到被原版规则处理；没有制造额外回收）。
5. **原版魂缚锁链（ChainsOfBindingPower）在场**：玩家回合结束原版会清掉所有 Bound → 下一回合回收靠辅助标记 `_boundCards` 完成（已用 `artoria chains apply 1` 场景 `nc_chains` 实测）。回收后正常抽牌时，原版锁链会照它自己的规则给抽到的前 Amount 张牌重新施加 Bound 并限制每回合只能打出 1 张带 Bound 的牌——这是原版玩法，本轮未改动；如果产品希望星之加护抵消魂缚锁链，需要另行明确（当前没有）。
6. **星之加护不叠加；疾风架势叠加**：星之加护为 `Single` + 已存在时不重复施加（第二张白打、不叠减费）；任务未说明叠加，采用模组其它本场能力牌（如永恒的卡美洛）的 Single 做法。疾风架势为 `Counter`，多次打出叠加每次格挡值（与原版余像一致）；任务未说明多次打出的叠加方式，如需要「不叠加」应改为 Single。王之恩赐重复打出会把仍可升级的牌再升一级（原版牌满级自动跳过，模组牌可到 ++）——符合「强化当前战斗中所有已存在的卡牌」，不是 bug。
7. **不实现其它高速多动流组件**：辉光转化、辉光引导等其它卡牌按任务不实现；未触碰 `CounterPhase`/`CounterPower`/反击队列/反击伤害/卡牌数值/圣杯试炼。
8. **自动测试范围**：本轮全部验证为 headless `ScenarioRunner` 真实引擎内的加卡/升级/出牌/真实回合流转 + `artoria state` 日志断言（不是真实窗口鼠标操作）。卡图/ Power 图标暂复用原版占位（卡：星之加护 `demon_form`、疾风架势 `impervious`、王之恩赐 `second_wind`；Power：`demon_form_power`、`afterimage_power`）；没有新增 PNG 资源。多人联机未支持/未测试。

---

## 6.19 新卡测试记录（星之加护 / 疾风架势 / 王之恩赐，2027-01-02）

### 6.19.1 构建

- 命令：`dotnet build src\Artoria.csproj -c Release -v q -nologo`（环境变量按交接文档指向 `D:\AI\work\tools\...`）。
- 结果：**0 错误**，仅既有 `MSB3539`（1 个警告）。
- 产物：`Artoria.dll` **428,544 字节**，SHA-256 `C63AE4652C884B9BA0EA0F5288CD8A94BEA65AA124D933E26D91F41145D369DA`。
- 部署范围：仅隔离测试实例 `D:\AI\work\ArtoriaTests\isolated\game\mods\Artoria`（`run-artoria-scenario.ps1` 运行前自动同步成品目录）；**未动** `ArtoriaStandalone` 与真实游戏 `D:\App\Steam\steamapps\common\Slay the Spire 2\mods\Artoria`，未碰真实 settings/存档。

### 6.19.2 新卡场景（9 个 headless 场景，全部 PASS，`ERROR/Exception lines: 0`）

| 场景 | 耗时 | 关键实测数据 |
| --- | --- | --- |
| `nc_smoke` | 35s | 三张新卡注册成功；星之加护卡面 `星之加护` / Rare；打出星之加护（3 费，23→20，这是干净战斗）后手牌 STRIKE/BASH/DEFEND `cost 1/2/1 → 0/1/0`、`base` 仍 `1/2/1`；打 STRIKE 进消耗堆 `aff=BOUND:1`、`marked=1`；王之恩赐（2 费）打出后当时所有牌 `lvl 0 → 1`（含消耗堆里的 STRIKE），王之恩赐自身 `lvl=0`；疾风架势打出后 `ARTORIA-GALE_STANCE_POWER:2`、`block=0`（自身不触发）；回合结束→下一回合 `exhaust` 空、hand=`STRIKE(回收), KINGS_GRACE_CARD(回收), GALE_STANCE_CARD(回收), DEFEND, DEFEND`、全部 `aff=-`、`GALE_STANCE_POWER` 已清除、`STAR_BLESSING_POWER` 仍在、`marked=0`。 |
| `nc_star_blessing` | 55s | 星之加护前打出的 STRIKE 留在弃牌堆 `aff=-`、`cost 0/base 1`（全局减费也作用于它）；星之加护（基础）后 `energy 23→22→19`；+ 版 `base=2 cost=1`，++ 版 `base=1 cost=0`；`WHIRLWIND costsX=True cost=0/base=0`（未被减费）；`ARTORIA-MANA_BURST_CARD base=0 cost=0`；`APOTHEOSIS base=2 cost=1`；`BODY_SLAM base=1 cost=0`；施加减费后打出的四张牌（STRIKE 普攻 / DEFEND 技能 / MANA_BURST 0 费 / STRIKE_AIR 自带 Exhaust）全部进消耗堆 `aff=BOUND:1`、`marked=4`；未打出的手牌/抽牌堆/弃牌堆/新生成 `INVISIBLE_AIR_CARD`（`lvl=0`）全部 `aff=-`；回合结束→新回合 `exhaust` 清空、`marked=0`、`energy=3`、block=0；回收后手牌顺序 = `STRIKE_IRONCLAD, DEFEND_IRONCLAD, ARTORIA-MANA_BURST_CARD, ARTORIA-STRIKE_AIR_CARD, DEFEND_IRONCLAD`（前 4 张为回收牌，按进入消耗堆的先后依次在最顶、正常抽 5 全部抽到；第 5 张来自旧抽牌堆顶）；STRIKE_AIR 的 `kw={Exhaust}` 仍保留、`aff=-`；弃牌堆旧 STRIKE 仍在（2 张 STRIKE，未回收），draw 剩 `INVISIBLE_AIR_CARD`；每张 `base` 仍 1（回收未改基础费用），`cost=0`（折扣持续）；第二回合再打 STRIKE → 再次 `aff=BOUND:1` 进消耗堆、`marked=1` → 再下一回合 `exhaust=0`、手牌 5 张且 STRIKE 回手、`aff=-`；所有状态 `deck` 全部 `lvl=0`。 |
| `nc_kings_grace` | 58s | 王之恩赐打出前手牌 2 张、draw 6 张（含 `INVISIBLE_AIR_CARD` lvl0）、discard 3 张、exhaust 1 张（STRIKE_AIR lvl0），全部 lvl0；王之恩赐行是 `lvl=0 rarity=Rare kw={Exhaust} cost=2 base=2`；打出后 `energy 19→17`，hand/draw/discard/exhaust 中全部当时存在牌 `lvl=1`（含已有 INVISIBLE_AIR、消耗堆 STRIKE_AIR），王之恩赐自身 `lvl=0`、`aff=-`、`marked` 无（未打星之加护）；Run `deck` 每步全 `lvl=0`；王之恩赐之后新加的 `STRIKE_AIR_CARD` 是 `lvl=0`；它打出后生成的新 `INVISIBLE_AIR_CARD` 是 `lvl=0`，而旧 INVISIBLE_AIR 仍 `lvl=1`；第二张王之恩赐（再支付 2 费 16→14）打出后：原版 STRIKE/BASH `lvl=1` 不变（满级跳过）、STRIKE_AIR `lvl=1→2`（`++` 后 `cost=0/base=0`）、旧 INVISIBLE_AIR `lvl=1→2`（`cost=1`）、新 INVISIBLE_AIR `lvl=0→1`（`kw={Exhaust}`）、先前消耗堆里的 KINGS_GRACE `lvl=0→1`、第二张自身 `lvl=0`；`KINGS_GRACE+` = `lvl=1 base=1 cost=1 kw={Exhaust}`；`KINGS_GRACE++` = `lvl=2 base=1 cost=1 kw={Exhaust}`；杀光敌人后 piles 清空；`fight SLIMES_WEAK` 新战斗 hand 5 张全 `lvl=0`、draw 全 `lvl=0`、powers=[]。 |
| `nc_gale_base` | 35s | 卡面 `lvl=0 rarity=Uncommon kw={} title=疾风架势`，当前描述 `本回合中，每当你打出另一张牌，获得 2 点格挡。`，+ 预览 `获得 [green]3[/green] 点格挡。`；打出（1 费 23→22）后 `ARTORIA-GALE_STANCE_POWER:2{pending=0}`、block=0（自身不触发）；打 STRIKE → block 2；打 DEFEND（牌本身 5 格挡）→ block 9（2+5+2）；打 BASH → block 11；`artoria enemyattack 1 0 1`（敌人攻击 1 点）→ block 10（只被扣 1、未触发 +2），Power 仍 2；`endturn`→`wait turn-started` 后 `powers=[]`（疾风架势已移除）、block 0、energy 3。 |
| `nc_gale_upgraded` | 35s | `疾风架势+ lvl=1` 当前描述 `获得 3 点格挡。`，++ 预览仍 3；打出后 `ARTORIA-GALE_STANCE_POWER:3`、block 0；连续两张 STRIKE → block 3 → 6；DEFEND（5）→ block 14（6+5+3）；下一回合 `powers=[]`、block 0。 |
| `nc_gale_pp` | 34s | `疾风架势++ lvl=2` 当前描述 `获得 3 点格挡。`；打出后 Power:3、block 0；STRIKE → block 3；BASH → block 6；下一回合 `powers=[]`、block 0。 |
| `nc_gale_overlap` | 41s | 一回合内连打两张基础疾风架势：第一张后 Power:2、block 0；第二张后 Power:4、block 2（第二张吃到第一层的 2）；再打 STRIKE → block 6（+4）；回合结束清除；下一回合 `INVISIBLE_AIR_CARD` 后 `DEXTERITY_POWER:1`、block 6；再打疾风架势 → Power:2、block 仍 6（自身不触发）；再打 STRIKE → block 9（疾风架势 2 + 敏捷 1 = 3，证明 `ValueProp.Move` 吃正常格挡修正）。 |
| `nc_combo` | 32s | 加齐特殊费用牌后：星之加护（3 费 23→20）→ `WHIRLWIND costsX=True cost=0/base=0`、`MANA_BURST base=0 cost=0`、`APOTHEOSIS cost=1/base=2`、`BODY_SLAM cost=0/base=1`、STRIKE cost 0/base 1、BASH cost 1/base 2；加王之恩赐 → `lvl=0 cost=1/base=2`；打出（1 费 20→19）→ STRIKE `lvl=1 cost=0/base=1`、BASH `lvl=1 cost=1/base=2`、WHIRLWIND `lvl=1 costsX=True base=0`、APOTHEOSIS `lvl=1 cost=0/base=1`（升级 2→1 再 -1）、BODY_SLAM `lvl=1 cost=0/base=0`（升级 1→0 再 -1 → 仍 0）、MANA_BURST `lvl=1 cost=0/base=0`；draw 全部 lvl1；消耗堆里的王之恩赐 `lvl=0 cost=1/base=2 aff=BOUND:1`（自身排除，并因星之加护获得魂缚）、`marked=1`；`KINGS_GRACE+` → `lvl=1 base=1 cost=0`；`KINGS_GRACE++` → `lvl=2 base=1 cost=0 kw={Exhaust}`；全程无 `cost=-数字` 负费用；`deck` 全 lvl0。 |
| `nc_chains` | 29s | `artoria chains apply 1` → `powers=[CHAINS_OF_BINDING_POWER:1]`；星之加护后才打 STRIKE → 消耗堆 `aff=BOUND:1`、`marked=1`；回合结束原版 `ChainsOfBindingPower` 清掉 Bound → 下一回合 `exhaust=[]`（牌已被辅助标记回收）、hand 第一张是回收的 STRIKE 且 `aff=BOUND:1`（原版锁链在抽牌时重新施加）、`ARTORIA-STAR_BLESSING_POWER:1{marked=0}`、`CHAINS_OF_BINDING_POWER:1` 仍在、energy=3。 |

- 新增自动断言脚本 `ArtoriaTests\nc_verify.ps1`（UTF-8 with BOM）：**`NC_VERIFY_RESULT pass=179 fail=0`**（报告 `nc_verify_report.txt`；每条断言含中文卡面/描述、费用、等级、词缀、顺序、负控）。断言脚本初版曾因 `Get-States` 返回 `,$states` 形成嵌套数组（1 个元素）与 PowerShell 5.1 对 `\|.*\|cost=` 组合理由的匹配异常误报；已改为正常数组返回、逐字段 `Card-Field-Match`，并修正「战斗结束时 piles 清空」的状态索引（`$k12`）后 179/0。
- 运行汇总：`nc_run_summary.txt`（`NC_RUN_START 2027-01-02 04:52:32` → `NC_RUN_END 2027-01-02 04:58:25`，9/9 PASS）；每个场景保留 `nc_*.txt`（场景）、`nc_*.log`（ScenarioRunner 日志）、`nc_*.godot.log`（游戏日志归档）。
- 测试辅助（DebugOnly 输出格式，便于后续复用）：
  - `artoria state` 的 `piles{hand/draw/discard/exhaust=[...]}` 每张牌格式：`ID|Title|lvl=…|cost=…|kw={…}|canplay=…|aff=…|costsX=…|base=…|canonical=…`（`cost` = `EnergyCost.GetResolved()` 含全部修正，`base` = `GetWithModifiers(None)` 升级后的基础费用，`aff` = `-` 或 `BOUND:1` 等）；状态行新增 `deck=[ID|lvl=…|cost=…]`（Run 永久牌组）。
  - `DumpPowers`：`ARTORIA-STAR_BLESSING_POWER:1{marked=n}`、`ARTORIA-GALE_STANCE_POWER:Amount{pending=n}`。
  - `artoria chains [apply <n>|clear|state]`：在隔离测试中把原版 `ChainsOfBindingPower` 施加到玩家（模拟 Queen 的魂缚锁链），用于验证辅助标记回收路径。
- 测试脚本注意事项（踩坑）：PowerShell 5.1 中 `-match` 对 `\|lvl=2\|.*\|cost=0\|` 这类「转义管道 + .* + 转义管道 + 字段」组合会返回 false（`lvl=2\|.*cost=0` 无中间 `\|` 时为 true），断言改用 `Card-Field-Match` 逐字段比较；`Get-States` 必须 `return $states`（不是 `return ,$states`），调用处 `@(...)` 包数组；测试脚本含中文必须带 UTF-8 BOM。

### 6.19.3 现有自动化回归（本轮最终构建复跑，全部 PASS）

- 构建与部署同 6.19.1（`Artoria.dll` 428,544 字节 / `C63AE465…`）。`run_r7_all.ps1`、`run_r8_all.ps1`、`r7_verify.ps1`、`r8_verify.ps1` 及全部 `r7_*/r8_*` 场景脚本**均未修改**，照原样复跑以验证三张新卡与调试输出追加未破坏既有功能。
- **r7 headless 回归：24/24 场景 PASS**（`Scenario completed successfully` + `ERROR/Exception lines: 0`，`r7_rerun_summary.txt`：`R7_RERUN_START 2027-01-02 04:59:30`；各场景耗时：`r7_smoke` 35s、`r7_save_probe` 38s、`r7_save_load` 18s、`r7_heal_r1` 38s、`r7_end_r1` 37s、`r7_end_r3` 73s、`r7_lines` 18s、`r7_avalon_noenergy_fail` 29s、`r7_avalon_priority` 55s、`r7_fail_r1_streak` 37s、`r7_fail_r2` 46s、`r7_fail_r3` 65s、`r7_fail_r4` 83s、`r7_fail_r6` 121s、`r7_rollback_multi` 108s、`r7_samecard_fail` 47s、`r7_gold_spend_fail` 46s、`r7_relic_existing_fail` 102s、`r7_streak_roundtrip` 32s、`r7_recover_cardpick` 43s、`r7_recover_decision` 44s、`r7_recover_rollback` 47s、`r7_recover_partial` 50s、`r7_full6` 125s）；`r7_verify.ps1` → **`R7_VERIFY_RESULT pass=324 fail=0`**（`r7_verify_report_rerun.txt`，24 个场景）。
- **r8 真实窗口回归：9/9 场景 PASS**（8 个 `-Windowed -Resolution 1600x900 -FastMode Fast` 场景 + headless `r8_trial_relic_fault`；`r8_run_summary.txt`：`R8_RUN_START 2027-01-02 05:21:48`；耗时：`r8_win_normal_battle` 34s、`r8_win_trial_r1` 47s、`r8_win_trial_fail` 34s、`r8_win_ui_fault_popup` 34s、`r8_win_ui_popup_killed` 52s、`r8_win_noble_survive` 46s、`r8_win_noble_kill` 55s、`r8_win_trial_full6` 132s、`r8_trial_relic_fault` 126s）；`r8_verify.ps1` → **`R8_VERIFY_RESULT pass=114 fail=0`**（`r8_verify_report.txt`；31 张截图重新归档到 `r8_shots\`）。
- 说明：`run_r7_all.ps1`/`run_r8_all.ps1` 会覆盖旧的 `r7_rerun_summary.txt`/`r7_verify_report_rerun.txt`/`r8_run_summary.txt`/`r8_verify_report.txt`（旧数字仍保留在上轮文档与 CHANGELOG 6.18 节）；`ArtoriaConsoleCmd.cs` 的追加字段（`aff/costsX/base/canonical/deck`、`chains` 命令）不删除旧字段，既有断言全部仍通过。新卡本身仍是 headless 验证，窗口/真实人工 UI 验收见 README 第七节。

## 3.19 商店黑屏根因修复（卡池可售卖 Attack 不足兜底）+ 宝具舞台释放计数修复 + UI 树诊断（2027-01-02）

### 3.19.1 根因：商店库存生成在第二个 Attack 槽抛异常，NStandardMerchantRoom 从未创建
- 原版 `MerchantInventory._coloredCardTypes = { Attack, Attack, Skill, Skill, Power }`；`CreateForNormalMerchant → Setup → foreach cardEntry.Populate(this)`；`MerchantCardEntry.Populate` 用 `inventory.CardEntries` 中已生成的卡构建 `blacklist` 并调 `CardFactory.CreateForMerchant(player, cardPool, blacklist, _cardType)`。
- `CardFactory.CreateForMerchant(..., CardType type)`：`ModifyMerchantCardPool` → 去 Basic → `IsAllowedInRun` → 去 blacklist → 掷稀有度 → `GetNextAllowedRarity`（仅 Common/Uncommon/Rare 循环到有候选）→ 找不到候选抛 `InvalidOperationException("Can't generate valid rarity for merchant card type {type} with card options: …")`。
- Artoria 池中非 Basic/非 Token 的 Attack 只有 `ARTORIA-OPPORTUNITY_PURSUIT_CARD`（Uncommon，破绽追击）。第 1 个 Attack 槽选走它；第 2 个 Attack 槽的 blacklist 已含它 → 无候选 → 异常。完整异常 options 列表正为 15 张（18 张去 2 张 Basic 与已在 blacklist 的破绽追击）。`artoria pools` 证明 `AllCards=18 / GetUnlockedCards=18` 均含破绽追击 → 不是卡池注册缺失。
- 异常发生在 `MerchantRoom.EnterInternal` 的 `MerchantSynchronizer.OnMerchantEntered()`（经 `CreateForNormalMerchant`）期间；尚未执行 `NRun.Instance?.SetCurrentRoom(NStandardMerchantRoom.Create(...))`，所以 `RunState.CurrentRoom` 已是 `MerchantRoom` 而 `NMerchantRoom.Instance==null`、真实 `SceneTree.Root` 无任何 `NMerchantRoom/NStandardMerchantRoom` 节点 → 黑屏/不可点；音频/鼠标由其它系统正常。
- 复现证据（修复前 r9_shop_normal 首跑，godot.log）：`ENTER-SHOP-ERROR InvalidOperationException: Can't generate valid rarity for merchant card type Attack with card options: CARD.ARTORIA-COUNTER_AFTERMATH_CARD,…,CARD.ARTORIA-UNMOVING_CARD`；`ARTORIA_UI … room=MerchantRoom … shopPresent=0`；`ARTORIA_UISCENE_SHOP present=0`。
- `TestMode.IsOn` 下原版 `NStandardMerchantRoom.Create` 直接返回 null（不创建 UI）——与上述异常是两回事；窗口/无头 ScenarioRunner 的 `uiscene` 显示 `testMode=0`，可真实创建。

### 3.19.2 最小修复：`src/Patches/ArtoriaMerchantCardPatch.cs`
- Harmony Prefix on `CardFactory.CreateForMerchant(Player, IEnumerable<CardModel>, IEnumerable<CardModel>, CardType)`。
- 仅当 `player.Character.CardPool is ArtoriaCardPool` 且 `type == CardType.Attack` 时继续：复算原版过滤，若仍有可售卖 Attack（Common/Uncommon/Rare，且 `IsAllowedInRun`，不在 blacklist）返回 true 走原版；若为 0 但池中有可售卖 Attack（被 blacklist 耗尽），则忽略 blacklist，调用原版 rarity 重载 `CardFactory.CreateForMerchant(player, sameRarity, empty, rarity)` 生成（仍走 `Hook.ModifyMerchantCardRarity`/`RollForUpgrade` 等原版逻辑）。池中无可售卖 Attack 或任何异常→ return true 保持原版（照常抛错）。
- 不改稀有度（破绽追击 Uncommon；风王铁槌/Excalibur 仍 Token 不可购买）、不改 5 张彩色卡结构、不伪造卡；原版角色/其他卡池/其他类型/有候选均完全走原版。结果为同店两个 Attack 槽都是破绽追击（重复同卡），商店恢复可用。
- 备选（未做，供后续产品口径）：把 Attack 改补其他类型槽位等；需另行设计，不属于本次最小修复。

### 3.19.3 `src/Anim/NobleTheater.cs` 释放/计数生命周期
- 问题（源码）：`Render()` catch 旧逻辑 `_disposed=true; _layer.QueueFree();`，不隐藏/不从 Root 摘除/不递减 `_activeCount`；后续 `Dispose()` 被 `_disposed` 短路 → 计数永久少减；节点只依赖帧末 QueueFree。`ActiveCount` 是静态计数，不能代表真实树中是否有残留。
- 修复：`_released`/`_counted` + 私有 `Release()`（`Interlocked.Exchange` 幂等）：`_disposed=true`；仅当已计数时 `Interlocked.Decrement(ref _activeCount)`；立即 `_layer.Visible=false` → `Node.GetParent()?.RemoveChild(_layer)` → `QueueFree()`。构造函数 `tree.Root.AddChild(_layer)` 成功后才 `Interlocked.Exchange(ref _counted,1)` + `Increment`；AddChild 失败走 `Release()` 后 rethrow（不计数）。`Dispose()` 与 `Render()` catch 都调 `Release()`。正常演出/异常/重入 Dispose 都正好释放、递减一次。
- 调试命名：`ArtoriaNobleTheaterLayer`/`Stage`/`Backdrop`/`Actor`（`NobleTheater` 构造内）；新增 `public static bool DebugFaultRender`（一次性：Render 开头抛出 `InvalidOperationException("debug noble render fault")` 并复位），由 DebugOnly `artoria trial uifault noble-render` 设置。
- 实测（带 `ARTORIA_ANIM_TRACE=1` 的 `r9_shop_noble_fault`）：`NOBLE-START visual=True token=1 lib=atlas` → `NOBLE-THEATER start speed=3.333` → `NOBLE-THEATER-RENDER-FAIL InvalidOperationException: debug noble render fault` → `NOBLE-THEATER-RELEASED active=0`（+2ms）→ `NOBLE-HITPOINT reached=False live=False show=0.02 … interrupted=True` → `NOBLE-DAMAGE-NODE onHit`（恰好一次）→ 约 0.44s 后 finally `NOBLE-THEATER-DISPOSED`（幂等，不再 RELEASED）→ `ENTER-SHOP done room=MerchantRoom shopUi=1`；`ARTORIA_UI … uiFault=[noble-render] nobleActive=0 nobleTheaters=0 sceneNobleLayers=0`，uiscene 中无 `ArtoriaNobleTheaterLayer`/`ArtoriaNobleTheater*` 节点。

### 3.19.4 UI 诊断（DebugOnly，只读）
- 新增 `src/Testing/ArtoriaUiProbe.cs`：
  - 遍历 `SceneTree.Root` 真实节点（`Node.GetChildren`；跳过 `@SpineMesh*` 子树防 1w+ 节点；MaxNodes=20000、MaxDepth=32；`sceneTruncated` 标志）。
  - 输出 `ARTORIA_UISCENE` 头（room/testMode/viewSize/gMouse/计数）、`--ROOT--`（Root 直接子节点）、`--CANDIDATES--`（可见全屏 Control、Stop 覆盖鼠标、焦点、`NMerchant*/NChooseA*/NRewardsScreen/NMapScreen` 等可疑节点；Node2D 仅 Noble 舞台子节点按名 `ArtoriaNoble*` 记录）、`--LAYERS--`、`--SUSPICIOUS--`、`ARTORIA_UISCENE_SHOP …`、`ARTORIA_UISCENE_MODAL …`、`ARTORIA_UISCENE_OVERLAY …`、`--FOCUS--`、`--HIT--`、`--STOP-FULL--`、`ARTORIA_UISCENE_END …`。
  - 关键教训：`CanvasItem.GetViewportRect()` 返回视口矩形（对所有 CanvasItem 都是 (0,0,视口)），不能判定节点矩形；探针只对 `Control` 用 `GetGlobalRect()`。`Node2D`/`CanvasLayer` 不是 Control、无 `MouseFilter`，不参与 GUI 命中。`Control.HasFocus()` 是唯一公开的焦点来源；引擎内部“实际消费点击的控件”没有公开 API，`--HIT--` 给出可见、在树、`MouseFilter=Stop` 且 `GetGlobalRect().HasPoint(gMouse)` 的候选 + `hitL`（局部鼠标在节点尺寸内），需结合实际画面/引擎语义判断。
  - `ARTORIA_UISCENE_SHOP` 输出：`NMerchantRoom.Instance`(`NStandardMerchantRoom`?)、`shopInTree/Vis/Mouse/Rect/Full/HitG/HitL`、`NProceedButton`/`NMerchantButton`（`Valid/InTree/Vis/VisInTree/Enabled/Mouse/Focus/Rect/Name`）、`NMerchantInventory`（`IsOpen`、`MouseFilter`、`GetAllSlots` 数量/可见/可点候选、`Inventory.AllEntries.Count`）、`PlayerVisuals` 数量/在树/可见、`DefaultFocusedControl`。
  - `ARTORIA_UISCENE_MODAL`：`NModalContainer.Instance`、container 的 Visible/Mouse/Rect、`OpenModal` 类型与节点有效性(Valid/InTree/Vis/Mouse/Rect)。`ARTORIA_UISCENE_OVERLAY`：`NOverlayStack.Instance`、`ScreenCount`、`Peek()` 类型/有效性/InTree/Vis/Mouse/Rect。只读，不清理任何栈/节点。
- `src/Trial/GrailTrialManager.cs`：`DescribeUiProbe` 原字段顺序/名称不变，末尾追加 `ArtoriaUiProbe.Summary()`（`sceneProbe=1 testMode=… sceneRootKids=… sceneSkippedSpine=… sceneTruncated=… sceneCanvasLayers=… sceneNobleLayers=… sceneFullControls=… sceneStopFullControls=… sceneStopHitMouse=… sceneShopNodes=… shopPresent=… proceedEnabled=… merchetEnabled=… shopInvOpen=… shopSlots=…`）。`DebugSetUiFault` 增加 `noble-render`（设置 `NobleTheater.DebugFaultRender`；其它模式清该标志）。
- `src/Testing/ArtoriaConsoleCmd.cs` 新增 DebugOnly：`artoria uiscene`、`artoria trial uiscene`、`artoria shopenter`（先 `NMapScreen.Close(false)`，再 `await RunManager.Instance.EnterRoomDebug(RoomType.Shop, showTransition:false)`；原版会 `ClearScreens()` 清掉奖励屏/地图后再创建房间，避免像早期直接用 `RunManager.EnterRoom` 时把奖励屏 overlay 留在商店上方）、`artoria pools`（打印 `ArtoriaCardPool.AllCards` / `GetUnlockedCards` / `ModelDb.Card<OpportunityPursuitCard>` / `AllCardIds.Contains`）。
- 诊断踩坑：窗口场景里 `press ui_confirm` 过奖励屏后请求进入商店，Focus/热键沿用会让 `NMerchantButton` 收到确认并自动 `OpenInventory`（`shopInvOpen=1`、`proceedEnabled=0/merchetEnabled=0` 是原版“库存打开时禁用两按钮”的行为，不是故障）；干净断言请用 `r9_shop_direct`（不按 confirm 直接 `shopenter`）或等商店焦点稳定后检查。

## 6.20 商店黑屏 / 宝具舞台生命周期 / UI 树诊断测试记录（2027-01-02）

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → 0 错误（仅既有 MSB3539）；`Artoria.dll` 455,680 字节 / SHA-256 `F1C387E2C4FFF4C3E26C05FC21C499CA51F283ECF0C5FDE0C1357F19798F101B`；隔离实例 `ArtoriaTests\isolated\game\mods\Artoria\Artoria.dll` 哈希一致；未改真实游戏/独立实例/真实 mods。
- 新场景（`ArtoriaTests\r9_*`）：
  - `r9_shop_direct.txt`（窗口 `-Windowed -FastMode Fast -Resolution 1600x900`，34s）：`fight SLIMES_WEAK` → `artoria trial win` → `artoria shopenter`（EnterRoomDebug）→ wait 5 → `artoria trial uistate` / `uiscene` / screenshot `r9_shop_direct`。关键结果：`testMode=0`、`room=MerchantRoom`、`shopPresent=1`、`shopType=NStandardMerchantRoom`、`proceedEnabled=1`、`merchetEnabled=1`、`shopInvOpen=0`、`shopSlots=14`、`shopPlayers=1`、`proceedRect=(1583,764,269x108)`、`merchantRect=(1206,468,270x330)`、`sceneNobleLayers=0`、`sceneTruncated=0`、`modal=none/overlays=0`。
  - `r9_shop_headless.txt`（headless，26s）：同路径 → `shopPresent=1`、两按钮 enabled、`shopInvOpen=0`、`invEntries=14`。
  - `r9_shop_noble_fault.txt`（窗口，带 `ARTORIA_ANIM_TRACE=1`，57s）：战斗加卡 → `artoria trial uifault noble-render` → `play ARTORIA-EXCALIBUR_CARD` → 2s 后 uistate/uiscene → wait 8 → `artoria trial win` → wait 6 → `artoria shopenter` → wait 5 → uistate/uiscene/screenshot。trace 见 3.19.3；故障后的 uistate：`uiFault=[noble-render] nobleActive=0 nobleTheaters=0 saberVisible=1 sceneNobleLayers=0`；进入商店后 `shopPresent=1`、`proceedEnabled=1`、`merchetEnabled=1`、`shopInvOpen=0`、`sceneNobleLayers=0`；uiscene 无 `tag=noble-theater` 层/节点。
  - `r9_shop_normal.txt`（窗口，35-39s，历史入口）：先 `press ui_confirm` 过奖励屏再 `artoria shopenter`；修复前首次运行复现上面异常与 `shopPresent=0`；修复后 `ENTER-SHOP done room=MerchantRoom shopUi=1`、`shopPresent=1`、`shopInvOpen=1`（残留 confirm 热键触发原版打开库存；截图见两张破绽追击+14 槽）。只作“旧入口可进店”参考，干净断言用 `r9_shop_direct`。
  - `r9_pools_diag.txt`（headless，17s）：`ARTORIA_POOLS all=18 ids=[…OPPORTUNITY_PURSUIT_CARD…] unlocked=18 … opp=ARTORIA-OPPORTUNITY_PURSUIT_CARD:Uncommon:Attack oppInPool=True`。
  - `r9_verify.ps1`（ASCII，UTF-8 无 BOM）→ **`R9_VERIFY_RESULT pass=47 fail=0`**（`r9_verify_report.txt`）；断言覆盖：直接/无头进商店 UI 与按钮、干净初始库存、旧入口、故障注入前后 uistate/uiscene、godot trace 中 Render 异常→Release(active=0)→onHit 一次→Dispose 幂等（RELEASED 计数=1）、ENTER-SHOP done、卡池诊断。
- 既有回归（本构建）：`r8_win_noble_survive`（窗口 45s）PASS、`r8_win_noble_kill`（窗口 54s）PASS、`r7_smoke`（headless 35s）PASS（均 `Scenario completed successfully` + 0 ERROR/Exception）；`r8_verify.ps1` 对现有 r8 日志 `R8_VERIFY_RESULT pass=114 fail=0`（其中两个窗口宝具日志为本构建重跑，其余旧日志未重跑）；`r7` 仅冒烟，未全量重跑 24 个场景。运行中演出态 uistate 可见 `nobleActive=1 nobleTheaters=1 saberVisible=0 sceneNobleLayers=1 sceneRootKids=5`（说明真实树中舞台存在时被探针识别，结束/异常后回到 0）。
- 归档：`r9_godot_noble_fault.log`（带 trace 的 godot.log 副本，验证用）；截图在隔离实例 `screenshots\` 下（`r9_shop_direct`、`r9_shop_normal`、`r9_noble_fault_after_render`、`r9_shop_after_fault` 等）。
- 未做/限制：真实游戏非隔离环境真实鼠标点击购买/离开、真实异常（非注入）触发条件、真实多模组共存、`r7` 全量 24 场景与 `r8` 全量 9 场景重跑；`CanvasLayer/Node2D` 是否参与引擎 GUI 命中由引擎内部决定（本次未证明它吞点击；已证明的是商店 UI 未创建）。同店两张破绽追击为最小兜底，未改卡池构成/稀有度。

## 3.20 高速多动流·辉光转换体系：龙之炉心 / 先吃饭吧 + 六张转换牌（2027-01-02）

> 依据 `D:\AI\work\任务要求.md`《实现阿尔托莉雅高速多动流的辉光转换体系》实现。只实现两张核心牌与六张衍生牌；未修改星之加护、疾风架势、王之恩赐（第九轮三张高速多动流核心牌）的代码；未实现辉光引导等其它高速多动流卡牌；未改反击流/圣杯试炼/动画/游戏本体。

### 3.20.1 新增与修改的文件

新增源码 9 个（csproj `<EnableDefaultCompileItems>true`，自动纳入编译；`[Pool(typeof(ArtoriaCardPool))]` 在 `ArtoriaCard` 基类上，自动注册进 Artoria 卡池）：

- `src/Cards/GlowConvertCard.cs`：六张转换牌共用基类（抽象 `ArtoriaCard` 子类）。
- `src/Cards/DragonHeartCard.cs`：龙之炉心。
- `src/Cards/EatFirstCard.cs`：先吃饭吧。
- `src/Cards/EnergyConvertSmallCard.cs`、`EnergyConvertMediumCard.cs`、`EnergyConvertLargeCard.cs`：小型/中型/大型转换牌。
- `src/Cards/SushiCard.cs`、`OnigiriCard.cs`、`OchazukeCard.cs`：寿司/饭团/茶泡饭。
- `src/Testing/ArtoriaTestCardSelector.cs`：DebugOnly 测试用原版 `ICardSelector` 实现（仅 `artoria picker on` 时安装到 `CardSelectorStack`，用于自动化驱动原版三选一调用并记录候选清单；不安装时正常游玩完全走原版选牌屏）。

修改 1 个源码文件（全部为 DebugOnly 测试辅助，旧输出字段未删改）：

- `src/Testing/ArtoriaConsoleCmd.cs`：新增 `artoria picker [on [idx]|set <idx>|off|reset|log]`、`artoria glow [get|set <n>|add <n>]`、`artoria tryplay <handIdx>`、`artoria modelinfo <cardId>` 及 `Args` 帮助文本。
- `Artoria.dll` 重新构建；仓库根 `README.md` 汇报替换为本轮，`CHANGELOG.md` 追加 `## 3.20` / `## 6.21`。

未改动：`ArtoriaCard.cs`、`GlowPower.cs`、`ExcaliburRelic.cs`、第九轮三张牌的 Card/Power、`ArtoriaCardPool.cs`、`ArtoriaCharacter.cs`（起始牌组）、`Artoria.json`、`assets/`、游戏本体与 BaseLib、`ArtoriaStandalone`、真实游戏 mods/settings/存档。

### 3.20.2 两张核心牌

| 卡牌 | ID | 类型 / 稀有度 / 费用 / 目标 | 强化 |
|---|---|---|---|
| 龙之炉心 | `ARTORIA-DRAGON_HEART_CARD` | Skill / Uncommon（罕见） / 0 / Self | 任务未指定 → 未自造（OnUpgrade 空） |
| 先吃饭吧 | `ARTORIA-EAT_FIRST_CARD` | Skill / Uncommon（罕见） / 1 / Self | 任务未指定 → 未自造（OnUpgrade 空） |

两张核心牌的 `OnPlay` 流程相同（复用原版战斗内选牌入口，参考原版 `Discovery`）：

1. `ArtoriaAnim.PlaySpell(Owner.Creature)`（纯表现层，headless 安全）。
2. 用 `combatState.CreateCard<T>(player)` 创建三张战斗内临时候选实例：
   - 龙之炉心：`EnergyConvertSmallCard`、`EnergyConvertMediumCard`、`EnergyConvertLargeCard`（固定顺序：小/中/大）。
   - 先吃饭吧：`SushiCard`、`OnigiriCard`、`OchazukeCard`（固定顺序：寿司/饭团/茶泡饭）。
3. `CardModel? chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, candidates, player, canSkip: false);`
   - 原版 `CardSelectCmd.FromChooseACardScreen`（只接受 ≤3 张）：正常游玩时打开原版三选一选牌屏 `NChooseACardSelectionScreen.ShowScreen(cards, canSkip:false)`，不可跳过；本地玩家选择经 `PlayerChoiceSynchronizer` 同步；多人远端玩家走原版 `WaitForRemoteChoice`。
   - 原版 `RunManager.Instance.CardSelectorStack` 的 `ICardSelector`（测试/AutoSlay 注入点）优先于 UI：自动化用 `ArtoriaTestCardSelector` 注入候选记录与选择索引。
4. 仅把选中的那 1 张 `await CardPileCmd.AddGeneratedCardToCombat(chosen, PileType.Hand, player)` 加入手牌（默认 Bottom 位置，同原版 Discovery）：
   - 记录战斗内生成历史（`CombatManager.Instance.History.CardGenerated`）并触发 `AfterCardGeneratedForCombat`；
   - 加入手牌后触发原版 `AfterCardEnteredCombat` / `AfterCardChangedPiles` 等钩子；
   - 满手牌时原版 `CardPileCmd.Add` 会把生成牌改放弃牌堆并提示 `HAND_FULL`（本模组不绕过）；
   - 未选中的两张不加入任何牌堆（无 `Pile`），不会写进永久牌组，也不是 `AddGeneratedCardToCombat` 的输入。
5. 核心牌自身无消耗关键词：结算后进入弃牌堆（战斗内副本，战斗结束清空，不影响 Run `me.Deck`）。
6. 正常游玩不存在「跳过」按钮（`canSkip:false`）；仅当测试选择器返回空或远端异常返回 null 时 `chosen == null` → 不加入任何牌。

### 3.20.3 六张转换牌（数值与实现）

全部为「0 费技能牌、稀有度 Token、目标自己、具有消耗属性」，由 `GlowConvertCard` 基类统一实现，ID 由类名自动生成：

| 卡牌（临时名） | ID | 辉光消耗 | 收益 | 消耗方式 | 原版收益调用 |
|---|---|---|---|---|---|
| 小型转换牌 | `ARTORIA-ENERGY_CONVERT_SMALL_CARD` | 2 | 能量 +1 | 固定（`PowerCmd.Apply<GlowPower>(-2)`） | `PlayerCmd.GainEnergy(1, player)` |
| 中型转换牌 | `ARTORIA-ENERGY_CONVERT_MEDIUM_CARD` | 9 | 能量 +3 | 固定（`-9`） | `PlayerCmd.GainEnergy(3, player)` |
| 大型转换牌 | `ARTORIA-ENERGY_CONVERT_LARGE_CARD` | 全部 | 能量 +⌊辉光/3⌋ | 读取后 `PowerCmd.Remove<GlowPower>` | `PlayerCmd.GainEnergy(glow/3, player)` |
| 寿司 | `ARTORIA-SUSHI_CARD` | 4 | 抽 2 张 | 固定（`-4`） | `CardPileCmd.Draw(ctx, 2, player)` |
| 饭团 | `ARTORIA-ONIGIRI_CARD` | 8 | 抽 4 张 | 固定（`-8`） | `CardPileCmd.Draw(ctx, 4, player)` |
| 茶泡饭 | `ARTORIA-OCHAZUKE_CARD` | 全部 | 抽 ⌊辉光/2⌋ 张 | 读取后 `PowerCmd.Remove<GlowPower>` | `CardPileCmd.Draw(ctx, glow/2, player)` |

基类关键实现（`GlowConvertCard.cs`）：

- 构造：`base(0, CardType.Skill, CardRarity.Token, TargetType.Self)`；`CanonicalKeywords => { CardKeyword.Exhaust }`（卡面自动显示 `[gold]消耗[/gold]。`，描述正文不含关键词重复文本）。
- `IsPlayable`：`Owner != null && (ConsumesAllGlow || GlowPower.GetAmount(Owner.Creature) >= GlowCost)`。
  - 固定消耗牌：辉光不足时不可打出（`CanPlay()=false`）。
  - 全部转换牌：无最低辉光门槛，0 辉光也可打出、收益为 0（不产生负数）。
- `OnPlay`：
  1. `int glow = GlowPower.GetAmount(me);`（复用 `GlowPower`，不新建资源）。
  2. 全部转换：`consumed = glow; await PowerCmd.Remove<GlowPower>(me);`（先读取到局部变量，再清空整个 Power；同 `ExcaliburCard` 清空写法）。
  3. 固定消耗：`if (glow < cost) return;`（二次防御：不支付、不发收益）→ `await PowerCmd.Apply<GlowPower>(choiceContext, me, -(decimal)cost, me, this, silent: true);`（与遗物获得辉光使用同一个 `PowerCmd` 接口；负数扣减；`GlowPower` 默认 `AllowNegative=false`，到 0 时原版 `ShouldRemoveDueToAmount` 自动移除，不会负值）。
  4. 仅当 `consumed > 0` 时调用子类 `GrantRewardAsync(choiceContext, player, consumed)`：
     - 能量类：`PlayerCmd.GainEnergy`（0 收益时不调用）。
     - 抽牌类：`CardPileCmd.Draw(ctx, n, player)`（n=0 时不调用；整数除法 `glow / 3`、`glow / 2` 即向下取整）。
  5. 消耗来源：原版 `CardModel.GetResultLocationForCardPlay()` 对 `Keywords.Contains(Exhaust)` 返回 `PileType.Exhaust` → 结算（`OnPlayWrapper`）后进入消耗堆。基类/子类未在 `OnPlay` 里添加 Exhaust 关键词，也无需改结果位置钩子（不是通过 `ModifyCardPlayResultLocation` 的被动转消耗，而是牌自身带 `Exhaust`）。
- `OnUpgrade`：未覆写（`CardModel.OnUpgrade` 为 virtual 空实现）；`MaxUpgradeLevel` 沿用 `ArtoriaCard=2`，升级仅改标题后缀，不新增效果/数值。任务未指定任何强化档位，因此不自行发明。
- 卡面描述（`Localization`）+ `DynamicVars`：
  - 小型/中型：`消耗 {GlowCost} 点辉光，获得 {GainEnergy} 点能量。`
  - 大型：`消耗全部辉光。每消耗 {GlowPerEnergy} 点辉光，获得 {GainEnergy} 点能量。`
  - 寿司/饭团：`消耗 {GlowCost} 点辉光，抽 {DrawCards} 张牌。`
  - 茶泡饭：`消耗全部辉光。每消耗 {GlowPerDraw} 点辉光，抽 {DrawCards} 张牌。`
- 占位卡图 `ArtKey`（复用原版铁甲卡图键，非专属美术）：小型 `rage`、中型 `inflame`、大型 `demon_form`、寿司 `shrug_it_off`、饭团 `taunt`、茶泡饭 `second_wind`、龙之炉心 `demon_form`、先吃饭吧 `entrench`。

### 3.20.4 与既有机制的交互 / 边界

- **辉光遗物获取兼容**：`ExcaliburRelic.AfterCardPlayed` 在卡牌结算后按原规则给辉光（核心牌/转换牌均为技能牌、不造成伤害、不给 Buff → 各 +2）。因此一轮的辉光表现为「先扣除/清空 → 结算收益 → 遗物再 +2」：
  - 小型在 2 辉光时：2 → 0 →（+1 能量）→ 遗物 +2 → 2；在 5 时：5 → 3 → +2 = 5。
  - 中型在 11 时：11 → 2 → +2 = 4。
  - 大型在 12 时：12 → 0 →（+4 能量）→ +2 = 2。
  - 测试中 `artoria glow set <n>` 只用于在打转换牌前设置辉光以精确验证；无遗物的战斗（gl_zero、gl_fixed_insufficient）可看到纯扣除结果（辉光直接 = 初始 − 消耗）。
- **不进入永久牌组**：候选与选中牌都是 `CombatState.CreateCard<T>` 的战斗内实例；`RunState`/`me.Deck` 不变（`artoria state` 的 `deck=[…]` 始终 10 张原始牌）；战斗结束 `PlayerCombatState.AfterCombatEnd` 清空战斗牌堆，新战斗从 Run 牌组重新克隆，手牌只有基础 5 张 + Excalibur（遗物），无任何转换牌/核心牌泄漏；`CardRarity.Token` 与原版卡池过滤使它们不出现在战斗奖励/商店奖励候选中（沿用 Excalibur/风王铁槌的既有 Token 做法；`artoria pools` 的 `all/unlocked` 会列出 Token 模型属原版卡池枚举，不等于可随机奖励）。
- **消耗堆与洗牌**：六张牌自身带 `Exhaust`，打出后在 exhaust、不在 discard/hand/draw；gl_limits 中连续两次结束回合触发真实洗牌（弃牌堆 15 张洗回、draw 10、手牌 5），普通核心牌龙之炉心回到 draw，转换牌仍只在 exhaust（未参与洗牌）。
- **手牌上限**：`CardPile.MaxCardsInHand=10`。打出核心牌先离手（−1），再加入选中牌（+1）：10 张满手牌打龙之炉心 → 9 → 选一张 → 10，无溢出/丢失（gl_limits）。
  - 若外部效果在生成牌加入时手牌已满，原版 `CardPileCmd.Add(card, Hand)` 会把生成牌改放 `Discard` 并提示 `HAND_FULL`（原版机制；本轮不绕开、不额外加特判）。正常从手牌打核心牌的路径不会触发（手牌打出后至多 9）。
- **抽牌规则**：`CardPileCmd.Draw` 原版：先从抽牌堆顶抽、抽牌堆不足时把弃牌堆洗回（`Hook.ShouldDraw` 等钩子照常触发）、手牌上限即停（`hand.Cards.Count >= CardPile.MaxCardsInHand`）、抽牌数量超过剩余可抽牌按原版少抽/不抽。实测：寿司 4 辉光 draw 5→3、手牌 6→7；饭团 8 辉光 draw 5→1、手牌 6→9；茶泡饭 11 辉光 draw 5→0、手牌 6→10；茶泡饭 1 辉光 draw 5→5（抽 0）；茶泡饭 3 辉光 draw 5→4（抽 1）。
- **能量**：`PlayerCmd.GainEnergy` 走原版能量系统（战斗内 `PlayerCombatState.Energy` 增加，可用于后续出牌；不写 Run 永久数据）。能量只增不减，不存在负能量。
- **星之加护 / 王之恩赐 / 疾风架势（第九轮）**：未改其代码；`StarBlessingPower` 的全局费用修正对 0 费转换牌无影响（仍 0）；转换牌自带消耗，不依赖星之加护的转消耗钩子。星之加护在场时打出的转换牌会按其既有「魂缚回收」规则在下一回合开始被放回抽牌堆顶（带魂缚的消耗牌回收是星之加护的既有机制；转换牌自身不会因洗牌回抽牌堆）。王之恩赐可升级手牌中的转换牌（升级只改标题，无额外效果，见 3.20.3 强化说明）。
- **动画/语音**：核心牌播放 `ArtoriaAnim.PlaySpell`（技能施法姿态+技能语音，headless 安全）；转换牌未加额外动画调用（不改变现有动画系统）。
- **多人**：三选一走原版 `FromChooseACardScreen`，远端玩家经 `PlayerChoiceSynchronizer`；未做多人实测（同既有卡牌）。

### 3.20.5 DebugOnly 测试辅助（`ArtoriaConsoleCmd.cs`）

- `artoria picker [on [idx]|set <idx>|off|reset|log]`：安装/卸载原版 `ICardSelector` 测试选择器（`CardSelectorStack.PushSelector(player, new ArtoriaTestCardSelector())`，安装后一直生效到 `off`）；`set <idx>` 更新自动选择索引（0 起，越界钳制）；`reset` 清空记录；无参数（或 `log`）输出：
  `ARTORIA_PICKER installed=1 index=0 calls=1 optionCount=3 min=0 max=1 options=[ID|Title|type=…|rarity=…|cost=…|kw={…};…] picked=<ID>`
  用于断言「三张候选是什么、每张的类型/稀有度/费用/关键词、min/max、选中了哪张」。不安装时该选择器不存在，正常走原版 UI。
- `artoria glow [get|set <n>|add <n>]`：读取/设置辉光（`set 0` 走 `PowerCmd.Remove<GlowPower>`；>0 走 `PowerCmd.Apply<GlowPower>` 补差值；输出 `ARTORIA_GLOW …`）。仅测试用。
- `artoria tryplay <handIdx>`：先 `card.CanPlay()`，仅当可打出时调用 `card.TryManualPlay(null)`；输出 `ARTORIA_TRYPLAY idx=… id=… canPlay=True/False tryManualPlay=True/False glow=… energy=…`。用于证明固定消耗牌辉光不足时即使走原版手动出牌入口也被拒绝（不支付、不发收益、不移动牌）。注意若 `canPlay=True` 会真的把牌打出队列（gl_large 的 E 轮用它验证 2 辉光大型→+0 能量）。
- `artoria modelinfo <cardId>`：按模型 ID 打印 `ARTORIA_MODEL id=… type=… rarity=… baseCost=… maxUpgrade=… canonicalKw={…} loc=[title=… desc=…]`（不依赖手牌；`loc` 为未格式化的本地化模板；带 `ARTORIA-` 前缀或省略前缀均可）。

### 3.20.6 构建

- `dotnet build src\Artoria.csproj -c Release -v q -nologo` → **0 错误**（仅既有 MSB3539 警告）。
- `Artoria.dll` **471,552 字节**，SHA-256 `A3FDE77E5D058F97B8569B723AD9F2E3A748AA71E81A4BF47556F50AA9018F15`。
- 仅同步到隔离测试实例 `D:\AI\work\ArtoriaTests\isolated\game\mods\Artoria`（run-artoria-scenario.ps1 自动同步）；未动 `ArtoriaStandalone`、真实游戏 mods/settings/存档。


## 6.21 辉光转换体系测试记录（龙之炉心 / 先吃饭吧 + 六张转换牌，2027-01-02）

### 6.21.1 构建与产物

- `dotnet build src\Artoria.csproj -c Release -v q -nologo` → 0 错误（仅既有 MSB3539）。
- `Artoria.dll` 471,552 字节，SHA-256 `A3FDE77E5D058F97B8569B723AD9F2E3A748AA71E81A4BF47556F50AA9018F15`；`run-artoria-scenario.ps1` 同步到隔离实例 `ArtoriaTests\isolated\game\mods\Artoria`；未动真实游戏/独立实例。

### 6.21.2 新卡场景（`ArtoriaTests\gl_*`，全部在隔离实例真实引擎内运行）

headless 场景 13 个（默认参数，`Scenario completed successfully` + `ERROR/Exception lines: 0`）：

| 场景 | 内容 | 耗时 |
|---|---|---|
| `gl_smoke` | 冒烟：龙之炉心 0 费→原版三选一→选小型入手→手牌/辉光/牌组 | 23s |
| `gl_models` | `artoria modelinfo` 八张牌模型元信息 + `artoria pools`（all=26） | 18s |
| `gl_core` | 龙之炉心三次分别选小/中/大；候选清单/选中唯一/属性/能量/辉光/消耗堆/牌组 | 36s |
| `gl_eat_select` | 先吃饭吧：候选 寿司/饭团/茶泡饭，选饭团；1 费；只入手 1 张 | 23s |
| `gl_large` | 大型转换：10/11/12/2 辉光 + 第 5 轮 TryManualPlay（2 辉光→+0） | 47s |
| `gl_sushi` | 寿司：3 辉光不足拒绝；4 辉光抽 2（draw 5→3，hand 6→7） | 26s |
| `gl_onigiri` | 饭团：7 辉光不足拒绝；8 辉光抽 4（draw 5→1，hand 6→9） | 26s |
| `gl_ochazuke` | 茶泡饭：11 辉光抽 5（draw 5→0，hand 6→10=手牌上限） | 24s |
| `gl_ochazuke_small` | 茶泡饭：1 辉光抽 0（draw 5 不变）；3 辉光抽 1（draw 5→4，hand 6→6） | 30s |
| `gl_limits` | 手牌 10 张边界打龙之炉心（10→9→选 1→10）；两次结束回合后洗牌，转换牌只在 exhaust | 38s |
| `gl_newbattle` | 战斗结束清空牌堆；新战斗手牌=5 基础+EXCALIBUR，draw 5，无新卡；deck 10 张原始 | 41s |
| `gl_zero` | 无遗物：0 辉光打大型/茶泡饭（可打出、收益 0、辉光/能量 0、无负数） | 29s |
| `gl_fixed_insufficient` | 无遗物：小型 1/2 辉光、中型 8/9 辉光不足/恰好对照；`TryManualPlay=False`、全不变 | 32s |

窗口场景 2 个（`-Windowed -FastMode Fast -Resolution 1600x900`，未安装测试选择器，真实 UI）：

| 场景 | 关键证据 | 耗时 |
|---|---|---|
| `gl_win_ui` | `ARTORIA_UI … overlays=1 overlayTop=NChooseACardSelectionScreen … room=CombatRoom testMode=0`；截图 `gl_shots\gl_ui_dragon_choice.png`（三张能量转换牌：0 费、技能、消耗，描述与数值正确） | 27s |
| `gl_win_eat` | `ARTORIA_UI … overlays=1 overlayTop=NChooseACardSelectionScreen … room=CombatRoom`；截图 `gl_shots\gl_ui_eat_choice.png`（寿司/饭团/茶泡饭：0 费、技能、消耗，能量 52/3 已付 1 费） | 27s |

断言脚本 `ArtoriaTests\gl_verify.ps1`（UTF-8 BOM）→ **`GL_VERIFY_RESULT pass=221 fail=0`**，报告 `gl_verify_report.txt`。覆盖：

- 所有 15 个 gl 场景日志 `Scenario completed successfully`、无 `[ERROR]`；所有 state 的 `deck` 均不含 8 张新卡中的任何一张。
- `gl_models`：八张牌 `ARTORIA_MODEL` 的 type/rarity/baseCost/canonicalKw/标题/描述模板；池 `all=26` 且列出 8 张新卡。
- `gl_core`：三次三选一 `optionCount=3 min=0 max=1 options=[SMALL;MEDIUM;LARGE]`（每张 `type=Skill|rarity=Token|cost=0|kw={Exhaust}`），`picked` 分别为小/中/大；每次入手牌只多 1 张且只有选中的那张；未选两张不在 hand；核心牌 0 费（能量 53 不变）、弃牌堆有龙之炉心、exhaust 空；desc 核对小/中/大三张实际卡面与 `[gold]消耗[/gold]`；能量 53→54（+1）、54→57（+3）、57→61（+4）；辉光 2→0→+2=2、11→2→+2=4、12→0→+2=2；消耗堆有且只有对应转换牌；`deck=10`。
- `gl_eat_select`：先吃饭吧 cost=1（能量 53→52）、Uncommon；三候选 `[SUSHI;ONIGIRI;OCHAZUKE]`（Skill/Token/cost 0/Exhaust），`picked=ONIGIRI`；只加入饭团；抽牌堆仍 5；desc 核对饭团。
- `gl_large`：10→+3（53→56，辉光 2）、11→+3（56→59）、12→+4（59→63）、2→+0（能量 63、辉光 2）、TryManualPlay 打出的第 5 张 +0（能量 63，exhaust 5 张）；每轮仅一张大型入手；`deck=10`。
- `gl_sushi` / `gl_onigiri`：不足时 `ARTORIA_TRYPLAY … canPlay=False tryManualPlay=False`，之后 state 的 glow/energy/hand/draw/exhaust 全不变（牌仍在手）；恰好时 `ARTORIA_CANPLAY … canplay=True`，打出后能量不变（0 费）、辉光清零后遗物 +2=2、抽牌 2/4 张、draw/hand 精确变化、转换牌仅 exhaust、`deck=10`。
- `gl_ochazuke` / `gl_ochazuke_small`：11 辉光抽 5（draw 5→0、hand 6→10）、1 辉光抽 0（draw 5 不变、hand 6→5）、3 辉光抽 1（draw 5→4、hand 6→6）；能量 52/51；辉光清零→+2=2；exhaust 张数 1/2；picker 一场景两次选择均为茶泡饭；desc 核对茶泡饭。
- `gl_limits`：state 序列 hand 10（含龙之炉心）→ 打核心牌选 1 后 hand=10（含小型）→ 打小型 hand=9、能量 54、exhaust 有小型 → endturn 后 hand 5、draw 0、energy 3、discard 有龙之炉心且 exhaust 仍有小型 → 再次 endturn 后 draw 10、discard 0、hand 5、draw 含龙之炉心但不含小型、小型只在 exhaust；`deck=10`。
- `gl_newbattle`：战斗后牌堆清空（hand 0/draw 0/discard 0/exhaust 0）；新战斗 energy 3、glow 0、hand 6（5 基础+EXCALIBUR）、draw 5；新战斗 hand/draw 不含 8 张新卡；deck 10 张原始 Ironclad 牌（无 `ARTORIA-`）；exhaust 空。
- `gl_zero`：0 辉光 `canplay=True` 对大型与茶泡饭；打出后能量 53/52 不变、辉光 0、收益 0、draw 5 不变、手牌 6→5、牌进 exhaust；`deck=10`。
- `gl_fixed_insufficient`：无遗物时小型 1 辉光、`TRYPLAY … False`，glow=1/energy=53 不变；2 辉光→能量 54、glow 0、exhaust 有小型。中型 8 辉光 `TRYPLAY … False`，glow=8/energy=54 不变、牌仍在手、未进 exhaust；9 辉光→能量 57、glow 0、exhaust 有中型；`deck=10`。
- 窗口：两场景 `overlays=1 overlayTop=NChooseACardSelectionScreen room=CombatRoom` 且日志中无 `ARTORIA_PICKER_CMD on=`；两张截图文件存在。

### 6.21.3 关键实测数值汇总

| 牌 | 设置辉光 | 实际消耗 | 收益 | 结算后辉光（有遗物 +2 / 无遗物） |
|---|---|---|---|---|
| 小型转换牌 | 2 | 2 | 能量 +1（53→54） | 2（2−2+2） / 0（无遗物） |
| 中型转换牌 | 9（打核心牌后 11） | 9 | 能量 +3（54→57） | 4（11−9+2） / 0（无遗物恰好 9） |
| 大型转换牌 | 10 / 11 / 12 / 2 / 0 | 全部 | +3 / +3 / +4 / +0 / +0 | 2 / 2 / 2 / 2 / 2 |
| 寿司 | 4 | 4 | 抽 2（draw 5→3，hand 6→7） | 2 |
| 饭团 | 8 | 8 | 抽 4（draw 5→1，hand 6→9） | 2 |
| 茶泡饭 | 11 / 3 / 1 | 全部 | 抽 5 / 1 / 0（draw 5→0 / 5→4 / 5→5；hand 6→10 / 6→6 / 6→5） | 2 |
| 小型（不足） | 1 | 不支付 | 无收益；canPlay=False，TryManualPlay=False | 1（不变） |
| 中型（不足） | 8 | 不支付 | 无收益；canPlay=False，TryManualPlay=False | 8（不变） |
| 寿司（不足） | 3 | 不支付 | 无收益；canPlay=False，TryManualPlay=False | 3（不变） |
| 饭团（不足） | 7 | 不支付 | 无收益；canPlay=False，TryManualPlay=False | 7（不变） |

（有遗物的场景在打转换牌前用 `artoria glow set` 设值；核心牌本身打出后遗物 +2 已计入上面「中型 9→11」的对照；无遗物对照见 gl_zero / gl_fixed_insufficient。）

### 6.21.4 既有回归（本构建复跑，场景与断言脚本均未改）

- nc：`run_nc_all.ps1`（新写的循环脚本，复用旧 nc 场景）→ 9/9 PASS，`nc_verify.ps1` → **`NC_VERIFY_RESULT pass=179 fail=0`**；覆盖星之加护/疾风架势/王之恩赐与魂缚。`nc_run_summary.txt`。
- r7：`run_r7_all.ps1` → 24/24 场景 PASS，`r7_verify.ps1` → **`R7_VERIFY_RESULT pass=324 fail=0 scenarios=…`**；`r7_rerun_summary.txt` / `r7_verify_report_rerun.txt`。
- r8：`run_r8_all.ps1` → 首次 8/9 PASS；`r8_win_ui_fault_popup` 首次失败：`Line 14: 'artoria trial win' failed: ARTORIA_TRIAL_WIN not in combat`，当时 `ARTORIA_TRIAL … room=null inProgress=1`、`ARTORIA_UI … room=null`（`artoria trial start` 后 wait 4 秒仍未进入战斗，未发生异常；未见与本轮新卡/选择器代码的关联——本轮未改试炼/进入战斗路径，且同批 `r8_win_trial_r1`/`r8_win_trial_fail`/`r8_win_trial_full6` 等试炼窗口场景均通过）。同一构建、同一参数（`-Windowed -FastMode Fast -Resolution 1600x900 -TimeoutSec 600`）单独重跑 `r8_win_ui_fault_popup` → **PASS**，`Scenario completed successfully`、0 ERROR/Exception、35s；重跑后归档 `r8_win_ui_fault_popup.godot.log`、`r8_shots\r8_ui_fault_card_screen.png`、`r8_shots\r8_ui_fault_after_rewards.png`，`r8_run_summary.txt` 保留首次 FAIL 行并追加重跑 PASS 说明；随后 `r8_verify.ps1` → **`R8_VERIFY_RESULT pass=114 fail=0`**（`r8_verify_report.txt`）。首次失败判定为窗口环境偶发（进入试炼战斗延迟），不是产品代码回归。
- 回归时长记录：nc 07:30:04–07:35:57（约 5 分 53 秒）；r7 07:35:57–07:58:17（约 22 分 20 秒）；r8 首轮 07:58:17–08:07:28（约 9 分 11 秒）+ 重跑 35s。

### 6.21.5 未做 / 限制（需人工确认）

- 真实窗口下**用鼠标/手柄点选候选卡**的完整交互未自动化：窗口场景只证明原版三选一屏真实出现（截图/overlayTop）；选择逻辑（经原版 `ICardSelector` 注入）已在 headless 验证（只加入一张、其余两张不入手、手牌上限、消耗堆等）。真实点选、按钮反馈需人工验收。
- 以阿尔托莉雅真实新档从奖励/商店获得核心牌并打出的端到端流程未做（战斗中用 `artoria card` 命令加入手牌 + `artoria model` 窗口只验证了角色动画路径与真实 UI）。
- 未做：多人联机、旧存档迁移（未新增存档字段）、真实长时间对局、专属卡图/美术、强化数值（任务未指定）。
- 王之恩赐升级手牌中的转换牌、星之加护在场时的魂缚回收等组合行为按源码机制推理描述，未单独写自动化场景（相关既有回归已通过）。

---

## 3.21 卡牌与遗物名称统一、描述文本精简优化（2027-01-02）

> 本轮按 `任务要求.md` 执行：只调整名称、本地化描述与必要的文本引用，**不修改任何卡牌数值、费用、稀有度、效果、触发条件、内部 ID、类名或资源文件**。玩家侧详细汇报见 [README.md](README.md)。

### 3.21.1 名称修改（12 项）

| 对象 | 旧名 | 新名 | 本地化位置 |
|---|---|---|---|
| 遗物 `ExcaliburRelic` | Excalibur · 誓约胜利之剑 | `Excalibur` | `src/Relics/ExcaliburRelic.cs` |
| 卡牌 `ExcaliburCard` | Excalibur · 誓约胜利之剑 | `Excalibur` | `src/Cards/ExcaliburCard.cs` |
| 遗物 `FarAvalonRelic` | 遥远的理想城 | `湖之祝福` | `src/Relics/FarAvalonRelic.cs` |
| 卡牌 `KnightsCounterCard` + 状态 `CounterPower` | 骑士王的迎击 | `狮心反击` | `src/Cards/KnightsCounterCard.cs`、`src/Powers/CounterPower.cs` |
| 卡牌 `KnightsChallengeCard` | 骑士的挑战 | `决斗宣告` | `src/Cards/KnightsChallengeCard.cs` |
| 卡牌 `UnmovingCard` + 状态 `UnmovingPower` | 不动如山 | `寸步不让` | `src/Cards/UnmovingCard.cs`、`src/Powers/UnmovingPower.cs` |
| 卡牌 `CounterAftermathCard` | 守势的余波 | `乘势而起` | `src/Cards/CounterAftermathCard.cs` |
| 卡牌 `OpportunityPursuitCard` | 破绽追击 | `乘胜追击` | `src/Cards/OpportunityPursuitCard.cs` |
| 卡牌 `GaleStanceCard` + 状态 `GaleStancePower` | 疾风架势 | `剑风` | `src/Cards/GaleStanceCard.cs`、`src/Powers/GaleStancePower.cs` |
| 卡牌 `KingsGraceCard` | 王之恩赐 | `领袖气质` | `src/Cards/KingsGraceCard.cs` |
| 基础牌 `StrikeArtoria` | 打击 | `斩击` | `src/Cards/ArtoriaBasicCards.cs` |
| 基础牌 `DefendArtoria` | 防御 | `招架` | `src/Cards/ArtoriaBasicCards.cs` |

- 「誓约胜利之剑」解释文字删除：两处 title 改为纯 `Excalibur`；`ArtoriaCharacter` 角色简介「最终解放誓约胜利之剑」→「最终解放 Excalibur」。
- Excalibur 遗物与卡牌同名但为两个独立模型：ID `ARTORIA-EXCALIBUR_RELIC` / `ARTORIA-EXCALIBUR_CARD`，各自的 `Localization`、资源键与生成逻辑独立，未互相覆盖；遗物描述说明辉光来源/用途，卡牌描述说明宝具伤害与最低辉光。
- 未改：内部 ID/类名/文件名/资源路径/图标键/卡池/起始牌组；其他未列出名称保留（直感、反击架势、王之守护、魔力放出、风王结界、风王铁槌、星之加护、龙之炉心、先吃饭吧、小型/中型/大型转换牌、寿司/饭团/茶泡饭、阿瓦隆 · 理想乡、辉光、临时力量、直感的预判、永恒的卡美洛、亚瑟王传奇等）。
- 源码注释中的旧名同步更新；全 `src/**/*.cs` 检索旧名称（`誓约胜利之剑|遥远的理想城|骑士王的迎击|骑士的挑战|不动如山|守势的余波|破绽追击|疾风架势|王之恩赐|"打击"|"防御"`）改后为 0 命中（「防御」仅作为意图名/流派名/角色简介普通用词保留）。

### 3.21.2 卡牌描述重写（全部 26 张卡；最终文本以 `src/Cards` 源码为准）

基础/反击流：
- 斩击：`造成 {Damage:diff()} 点伤害。`（数值 6/9/12 不变）
- 招架：`获得 {Block:diff()} 点格挡。`（数值 5/8/11 不变）
- 直感：`{LevelNote}` 开头（基础/+「选择一名敌人，根据其当前意图获得对应效果：」；++「对所有敌人分别生效，根据各自当前意图获得对应效果：」）；四条：`- 攻击：获得 {Block:diff()} 点格挡。` / `- 防御或强化：获得 {TempStrength:diff()} 点临时力量，持续至反击阶段结束。` / `- 施加减益：获得 {Artifact:diff()} 层神器。` / `- 添加负面牌：阻止其本次行动添加 {NegateCards:diff()} 张负面牌。`
- 魔力放出：`打出时获得 {GainEnergy:diff()} 点能量。\n每次攻击后，获得 {TempStrength:diff()} 点临时力量，持续至反击阶段结束。`
- 狮心反击：`获得 {Block:diff()} 点格挡。\n本场战斗中，你受到敌人攻击后，会在敌方回合结束时的反击阶段对攻击者造成 {CounterDamage:diff()} 点反击伤害。完全格挡该次攻击时，这组反击的每次攻击伤害额外增加 {FullBlockBonus:diff()} 点。\n每名敌人每回合最多触发 3 组反击。`
- 王之守护：`本场战斗中，每次打出使分担比例提高 {SharePerPlay:diff()}%（最多 {ShareCap:diff()}%），盟友受到的攻击伤害按该比例降低，降低的伤害由你承受（经过你的格挡）。\n盟友受到敌人攻击后，会在敌方回合结束后的反击阶段对攻击者触发 1 组反击。`
- 风王结界：`获得 {Dexterity:diff()} 点敏捷和 {Block:diff()} 点格挡。将一张「风王铁槌」加入抽牌堆底。\n本场战斗中，你的每组反击改为造成 {CounterHits:diff()} 次独立攻击伤害。{LevelNote}`；++ `LevelNote`：`生成的「风王铁槌」获得一次强化。`
- 风王铁槌：`对一名敌人造成相当于当前格挡 {Percent:diff()}% 的伤害（向下取整）。将一张「风王结界」加入抽牌堆底。`
- Excalibur（卡牌）：`消耗全部辉光，对所有敌人造成每点辉光 {DamagePerGlow:diff()} 点伤害。需要至少 {GlowCost:diff()} 点辉光。\n打出后，将一张新的 Excalibur 加入手牌。\n当前辉光：{GlowNow}`
- 反击架势：`你的每次反击攻击额外造成 {ExtraPerCounter:diff()} 点伤害，持续至下个反击阶段结束。{LevelNote}`；++ `LevelNote`：`反击阶段结束时，对所有敌人造成伤害：本回合每触发 1 组反击，造成 2 点伤害。`
- 寸步不让：`获得 {Block:diff()} 点格挡。直到敌方回合结束，敌人下一次攻击未对你造成生命伤害时，会在反击阶段额外触发 1 组反击。{LevelNote}`；++ `LevelNote`：`这次额外反击的每次攻击伤害提高 3 点。`
- 决斗宣告：`选择一名敌人。{LevelNote}`；`LevelNote`：基础「接下来的 1 个反击阶段（敌方回合结束后）中，你的反击均攻击该敌人。」；+ 追加「每次反击攻击额外造成 2 点伤害。」；++「接下来的 2 个反击阶段……」。
- 乘势而起：`在敌方回合结束后的反击阶段中，每有 1 组反击造成未被格挡的伤害，获得 1 点敏捷，最多触发 {MaxTriggers:diff()} 次。`
- 乘胜追击：`造成 {Damage:diff()} 点伤害。若目标在上一个反击阶段中受到过你的反击造成的未被格挡伤害，则额外造成 {BonusDamage:diff()} 点伤害，并施加 {Vulnerable:diff()} 层易伤。`
- 永恒的卡美洛：`本场战斗中，你的格挡不会在回合结束时清除。\n敌方回合结束时，若你仍有至少 1 点格挡，获得 1 点敏捷。{LevelNote}`；++ `LevelNote`：`\n打出时，额外获得 9 点格挡。`

高速多动流/转换体系：
- 星之加护：`本场战斗中，你的卡牌费用降低 1 点（最低为 0）。\n每打出 1 张牌，使其获得[gold]魂缚[/gold]；该牌结算后进入消耗堆（能力牌除外）。\n下回合开始时（抽牌前），将消耗堆中所有带有魂缚的牌移至抽牌堆顶，然后移除其魂缚。`
- 剑风：`本回合中，此后每打出 1 张牌，获得 {BlockPerPlay:diff()} 点格挡。`
- 领袖气质：`强化本场战斗中当前已存在的所有可升级卡牌（本牌除外），持续至战斗结束。`
- 龙之炉心：`从 3 张能量转换牌中选择 1 张，加入手牌。`
- 先吃饭吧：`从 3 张食物转换牌中选择 1 张，加入手牌。`
- 小型/中型转换牌：`消耗 {GlowCost} 点辉光，获得 {GainEnergy} 点能量。`（文本不变）
- 大型转换牌：`消耗全部辉光，每消耗 {GlowPerEnergy} 点辉光获得 {GainEnergy} 点能量（向下取整）。`
- 寿司/饭团：`消耗 {GlowCost} 点辉光，抽 {DrawCards} 张牌。`（文本不变）
- 茶泡饭：`消耗全部辉光，每消耗 {GlowPerDraw} 点辉光抽 {DrawCards} 张牌（向下取整）。`

强化：数值沿用 `{...:diff()}` 随等级变化（未改数值）；机制性强化只通过 `LevelNote` 写当前等级新增内容（不重复整段效果）；保留/消耗关键词仍由原版关键字系统自动显示（例如 `[gold]消耗[/gold]`）。

与原描述相比修正的口径：乘势而起补「造成未被格挡的伤害」条件；乘胜追击补「未被格挡伤害」；王之守护补「降低的伤害由你承受（经过你的格挡）」；寸步不让触发条件按代码写「攻击未对你造成生命伤害」（原文仅「完全格挡」）；直感临时力量补持续时间；大型转换牌/茶泡饭/风王铁槌保留「向下取整」；风王结界/风王铁槌明确「加入抽牌堆底」；星之加护补「结算后进入消耗堆（能力牌除外）」与「下回合开始时（抽牌前）」；反击架势/寸步不让/魔力放出改正持续时间/触发时机（原「本回合中」不准确）。

### 3.21.3 遗物与状态说明

遗物：
- Excalibur（遗物）：`每场战斗开始时，辉光归零，并将一张 Excalibur 加入手牌。\n每打出 1 张牌，获得 1 点辉光；若该牌未对敌人造成生命伤害，额外获得 1 点；若该牌使你获得增益状态，再额外获得 1 点。\n辉光可用于打出 Excalibur。`
- 湖之祝福：`在篝火处锻造时，可连续强化 2 次。\n两次强化可以用于同一张牌，也可以分别用于两张牌。`
- 阿瓦隆 · 理想乡：`获得时拥有 3 点阿瓦隆能量，能量上限为 5 点。每次完成篝火访问后，恢复 1 点阿瓦隆能量。\n\n每场战斗中，受到致命伤害时，若拥有至少 2 点阿瓦隆能量，消耗 2 点阿瓦隆能量并阻止死亡：恢复最大生命值 25% 的生命（至少 1 点），获得 2 点敏捷（每场战斗 1 次）。\n\n每场战斗中，若拥有至少 1 点阿瓦隆能量，首次受到未被格挡的敌方伤害时，消耗 1 点阿瓦隆能量，获得 12 点格挡。致命伤害先结算复活，再结算这条效果。\n\n当前能量：{Energy}/{MaxEnergy}`

状态（Power）同步：
- `CounterPower`：title 狮心反击；`敌方回合结束后的反击阶段中，你的反击对攻击者造成 {Amount} 点伤害。{FullBlockLine}\n每名敌人每回合最多触发 3 组反击；一组反击中的多次攻击只计为 1 组。`；FullBlockLine 代码注入改为 `完全格挡一次攻击时，这组反击的每次攻击伤害额外增加 {FullBlockBonus} 点。`
- `UnmovingPower`：title 寸步不让；`直到敌方回合结束，敌人下一次攻击未对你造成生命伤害时，会在反击阶段额外触发 1 组反击。`
- `GaleStancePower`：title 剑风；`本回合中，此后每打出 1 张牌，获得 {Amount} 点格挡。`
- `CounterStancePower`：`你的每次反击攻击额外造成 {Amount} 点伤害，持续至下个反击阶段结束。`
- `KingsGuardPower`：`盟友受到的攻击伤害降低 {Amount}%，降低的伤害由你承受（经过你的格挡）。\n盟友受到敌人攻击后，会在敌方回合结束后的反击阶段对攻击者触发 1 组反击。`
- `InvisibleAirPower`：`本场战斗中，你的每组反击改为造成 {Hits} 次独立攻击伤害。`
- `ManaBurstAuraPower`：`每次攻击后，获得 {Amount} 点临时力量，持续至反击阶段结束。`
- `ManaBurstStrengthPower`：`力量提高 {Amount} 点，持续至反击阶段结束。`
- `StarBlessingPower`：`本场战斗中，你的卡牌费用降低 {Amount} 点（最低为 0）。\n每打出 1 张牌，使其获得[gold]魂缚[/gold]；该牌结算后进入消耗堆（能力牌除外）。\n下回合开始时（抽牌前），将消耗堆中所有带有魂缚的牌移至抽牌堆顶，然后移除其魂缚。`
- `GlowPower`：`每场战斗开始时为 0，通过 Excalibur 遗物获得。\n可用于 Excalibur 和转换牌的消耗。\n当前拥有 {Amount} 点辉光。`
- `EternalCamelotPower`：`本场战斗中，你的格挡不会在回合结束时清除。\n敌方回合结束时，若你仍有至少 1 点格挡，获得 1 点敏捷。`
- `InsightGuardPower`（直感的预判）保持不变。

### 3.21.4 机制说明与术语统一
- **反击阶段**：统一「敌方回合结束后进入反击阶段 / 敌方回合结束后的反击阶段」；出现在狮心反击、寸步不让、决斗宣告、乘势而起、CounterPower、王之守护、反击架势、魔力放出与临时力量的说明中，明确反击不是立即发生。
- **反击组**：`CounterPower` 写「每名敌人每回合最多触发 3 组反击；一组反击中的多次攻击只计为 1 组」；风王结界写「每组反击改为造成 X 次独立攻击伤害」；反击架势 ++ 按「本回合每触发 1 组反击」结算；乘势而起按「每 1 组反击造成未被格挡的伤害」触发 1 点敏捷；避免把一组内多次攻击误读为多个独立反击请求。
- **辉光**：Excalibur 遗物说明来源（每场开始归零；每打出 1 张牌 +1，未造成生命伤害再 +1，给予增益状态再 +1）与用途（可用于打出 Excalibur）；`GlowPower` 悬浮说明给出定义/来源/用途/当前数量；Excalibur 卡给出消耗方式与最低 8 点；六张转换牌只写「消耗 X 点辉光」，不重复解释。
- 原版词条（魂缚、消耗、保留、格挡、敏捷、易伤、神器）不另造解释；魂缚继续使用 `[gold]魂缚[/gold]` 标记。
- 术语：统一「打出」（不再用「使用」）、「获得 X 点能量」（不再用「恢复」）、「每打出 1 张牌」、「抽 X 张牌」、「选择一名敌人」、「移至抽牌堆顶」、「持续至战斗结束 / 反击阶段结束」、「格挡」（不出现「护盾」）、「辉光」。

### 3.21.5 已知过长/歧义（待用户决定）
- 阿瓦隆 · 理想乡（4 段，约 200 字）为保留「复活先于护盾 / 每场 1 次 / 至少 1 点生命 / 复活后再结算首次护盾」而稍长；
- 狮心反击、王之守护、星之加护为 2–3 行；机制完整说明集中在状态（Power）与首次出现处，未在每张牌重复解释；
- Excalibur 卡保留「当前辉光：{GlowNow}」动态行（已删除「（可用：是/否）」）；
- 大型转换牌/茶泡饭/风王铁槌保留「向下取整」；
- 直感沿用游戏意图类别名（攻击 / 防御或强化 / 施加减益 / 添加负面牌）；
- 反击架势/寸步不让/魔力放出按实现改为「持续至下个反击阶段结束 / 直到敌方回合结束 / 持续至反击阶段结束」，而非「本回合中」。

## 6.22 名称统一与描述优化测试记录（2027-01-02）

### 6.22.1 构建
- `dotnet build src\Artoria.csproj -c Release -v q -nologo` → **0 错误**（仅既有 MSB3539）。
- `Artoria.dll` **472,576 字节** / SHA-256 `340CECAC9A9D2F559449F909DDD1D58D1E4805BC2A0DF7FF76D37D3646E821EA`（上一版 471,552 / A3FDE77E…；差异来自字符串长度与内容）。
- 仅同步隔离测试实例 `ArtoriaTests\isolated\game\mods\Artoria`；未动 `ArtoriaStandalone` / 真实游戏 mods/settings/存档。Git 提交与推送状态见交接文档本轮记录。

### 6.22.2 本轮文本相关回归（新构建、隔离实例）
- **nc 全套**：`run_nc_all.ps1` → 9/9 场景 PASS（`nc_smoke`、`nc_star_blessing`、`nc_kings_grace`、`nc_gale_base`、`nc_gale_upgraded`、`nc_gale_pp`、`nc_gale_overlap`、`nc_combo`、`nc_chains`；全部 `Scenario completed successfully` + 0 ERROR/Exception）；`nc_verify.ps1` → **`NC_VERIFY_RESULT pass=179 fail=0`**（`nc_run_summary.txt` / `nc_verify_report.txt`）。
- **gl 全套**：`run_gl_all.ps1`（本轮新增，仓库外）→ 15/15 场景 PASS（13 headless：`gl_models`、`gl_core`、`gl_eat_select`、`gl_large`、`gl_sushi`、`gl_onigiri`、`gl_ochazuke`、`gl_ochazuke_small`、`gl_limits`、`gl_newbattle`、`gl_zero`、`gl_fixed_insufficient`、`gl_smoke`；2 个窗口 `-Windowed -FastMode Fast -Resolution 1600x900`：`gl_win_ui`、`gl_win_eat`）；`gl_verify.ps1` → **`GL_VERIFY_RESULT pass=221 fail=0`**（`gl_run_summary.txt` / `gl_verify_report.txt`）。
- 文本核对（`gl_models`/`gl_core` 等）：龙之炉心/先吃饭吧「从 3 张…选择 1 张，加入手牌。」；大型转换牌「消耗全部辉光，每消耗 3 点辉光获得 1 点能量（向下取整）。」；茶泡饭「消耗全部辉光，每消耗 2 点辉光抽 1 张牌（向下取整）。」；卡面仍由原版自动追加 `[gold]消耗[/gold]。`；窗口截图重新生成 `gl_shots\gl_ui_dragon_choice.png`、`gl_ui_eat_choice.png`。
- 文本断言核对（nc）：星之加护新描述（魂缚/消耗堆/下回合抽牌前移至抽牌堆顶）、领袖气质标题/描述、剑风标题/描述/升级预览（`[green]3[/green]`）全部 PASS。

### 6.22.3 测试环境注意（非产品回归）
- 本轮首次运行 nc 全套时 8/9 场景在第一次 `endturn` 失败：`'endturn' cannot end the turn while something else owns the screen`；`artoria trial uistate` 探针显示 `modal=NGenericPopup`、`room=CombatRoom`；godot 日志显示 `Steam is running: False`——隔离测试实例因 Steam 未运行弹出环境提示框占屏。
- 用模组已有测试辅助命令 `artoria dismiss`（仅清除 `NErrorPopup`/`NGenericPopup`）后，同构建同场景全部通过。随后给仓库外 `ArtoriaTests\nc_*.txt`、`gl_*.txt` 共 22 个场景开头补 `artoria dismiss`（`gl_win_ui`/`gl_win_eat` 与 r7/r8/r9 场景原本已有）；未改产品代码；`nc_verify.ps1`、`gl_verify.ps1` 的文本断言同步更新并重新加 UTF-8 BOM（脚本含中文，Windows PowerShell 5.1 必须带 BOM；编辑后需补回）。
- 本轮在 `ArtoriaTests` 新增的测试资产（仓库外，不提交）：`run_gl_all.ps1`（gl 全套运行脚本）、`txt_audit.txt`（运行时文本审计场景）、`gl_verify_report.txt`/`gl_run_summary.txt` 为本次重跑报告。

### 6.22.4 运行时文本审计（`ArtoriaTests\txt_audit.txt`，仓库外新增）
- 场景：`wait 1; artoria dismiss; fight CULTISTS_NORMAL 12345; wait combat-started; wait 2; artoria texts; artoria pools;` + 26 条 `artoria modelinfo <cardId>` + `artoria state`。
- 结果：**`TXT_AUDIT_RESULT pass=82 fail=0`**（报告 `txt_audit_report.txt`；场景 `Scenario completed successfully` + 0 ERROR/Exception）。核对：26 张卡 title 均为新名（26/26）；9 个旧名称/「誓约胜利之剑」在运行时输出 0 出现，旧 title「打击」「防御」0 出现；`artoria texts` 中角色简介（最终解放 Excalibur）、三件遗物（Excalibur / 阿瓦隆 · 理想乡 / 湖之祝福）与 12 个 Power（狮心反击、反击架势、辉光、直感的预判、风王结界、王之守护、魔力放出、临时力量、寸步不让、永恒的卡美洛、星之加护、剑风）均为新文本；`ARTORIA-EXCALIBUR_RELIC` 与 `ARTORIA-EXCALIBUR_CARD` 两套文本同时存在且互不覆盖；12 条关键描述片段（斩击/招架、守护、乘势而起、乘胜追击、龙之炉心、先吃饭吧、大型转换牌、茶泡饭、领袖气质、星之加护、剑风）均在输出中。

### 6.22.5 既有回归（r7 / r8 / r9）
- **r7（反击流/圣杯试炼 headless）**：`run_r7_all.ps1` → 24/24 场景 PASS（`r7_smoke` … `r7_full6`，全部 `Scenario completed successfully` + 0 ERROR/Exception）；`r7_verify.ps1` → **`R7_VERIFY_RESULT pass=324 fail=0`**（`r7_rerun_summary.txt` / `r7_verify_report_rerun.txt`）。
- **r8（窗口/试炼/宝具）**：`run_r8_all.ps1` → 首轮 8/9 场景 PASS；`r8_win_trial_r1` 在最后一步 `screenshot r8_trial_r1_map` 失败：`'screenshot r8_trial_r1_map' stalled. No frame was drawn within 10s while preparing a capture...`（此前全部状态/弹窗/选牌步骤均已正常推进：`pending=extra→decision→notice→none`、`claimedActs=[OVERGROWTH]`、`modal=none`，仅截图时窗口无新帧）；同构建同参数（`-Windowed -FastMode Fast -Resolution 1600x900 -TimeoutSec 600`）单独重跑 → **PASS**（46s，0 ERROR/Exception，7 张截图重新归档：`r8_shots\r8_trial_r1_start_notice.png` … `r8_trial_r1_map.png`），`r8_run_summary.txt` 保留首次 FAIL 行并追加重跑 PASS；随后 `r8_verify.ps1` → **`R8_VERIFY_RESULT pass=114 fail=0`**（`r8_verify_report.txt`）。
- **r9（商店黑屏 / UI 树）**：`run_r9_all.ps1`（本轮新增，仓库外）→ 5/5 场景 PASS（`r9_shop_headless`、`r9_pools_diag` 2 headless；`r9_shop_direct`、`r9_shop_noble_fault`（带 `ARTORIA_ANIM_TRACE=1`）、`r9_shop_normal` 3 窗口 `-Windowed -FastMode Fast -Resolution 1600x900`）。`r9_verify.ps1` 首跑 46 PASS / 1 FAIL：唯一失败为 `pools: ArtoriaCardPool has 18 cards`——该断言写于第十轮，第十一轮新增 8 张转换体系牌后卡池实际为 26（本轮 `artoria pools all=26 ids=[…] unlocked=26`）；这是**过时测试断言**、与本轮文本改动无关。把该断言改为 `all=26`（其余断言未动）后重跑 → **`R9_VERIFY_RESULT pass=47 fail=0`**（`r9_run_summary.txt` / `r9_verify_report.txt`）。

### 6.22.6 未做 / 限制
- 真实游戏/真实鼠标逐屏验收（图鉴、卡牌收藏、选牌界面实际点击）未做；隔离实例的 `modelinfo` / 卡面 `cur=[…]` / 窗口选择屏截图 / `txt_audit` 作为替代证据。
- 其他未列出名称、机制、数值、内部 ID、资源未改；未做旧存档迁移（本轮未改存档字段）。

---

## 3.22 用户反馈微调：「阿瓦隆」改名与说明、狮心反击说明（2027-01-02）

> 仅改两处本地化文本；未改数值/效果/条件/内部 ID/类名/资源。沿革：3.21 名称统一与描述优化（提交 `b540f6c`）。

- `src/Relics/AvalonRelic.cs`：title `阿瓦隆 · 理想乡` → **`阿瓦隆`**；description → 四条（单条字符串内 `\n` 换行）：
  - `获得时拥有 3 点阿瓦隆能量，上限 5 点。`
  - `每次完成篝火访问，恢复 1 点能量。`
  - `每场战斗首次受到未被格挡的敌方伤害时，消耗 1 点能量，获得 12 点格挡。`
  - `每场战斗中，受到致命伤害时，若拥有至少 2 点能量，消耗 2 点能量，阻止死亡，恢复 25% 最大生命值（至少 1 点），并获得 2 点敏捷。`
  移除了原描述里的动态行 `当前能量：{Energy}/{MaxEnergy}` 与「致命伤害先结算复活，再结算这条效果。」句；**功能/显示未改**：遗物栏计数 `ArtoriaRelicCounterPatch` 仍显示 `当前能量/5`，`ArtoriaRelicDescriptionPatch` 仍向动态描述追加 `{Energy}`（模板不再引用该变量，无报错）。
- `src/Cards/KnightsCounterCard.cs`：title 仍 `狮心反击`；description → **`你受到敌人攻击后，会在敌方回合结束时的反击阶段发动反击。`**。仅改卡牌说明；数值（格挡 6/9/12、反击伤害 2/3/3、完全格挡加成 2/2/3、每敌每回合 3 组）与 `CounterPower` 的详细状态说明未改、未删。
- 其它名称/描述沿用 3.21（Excalibur 遗物/卡牌、湖之祝福、决斗宣告、寸步不让、乘势而起、乘胜追击、剑风、领袖气质、斩击、招架等未动）。
- 文档：README 最近一次汇报更新为本轮（上一轮完整表格保留在 3.21/6.22）；交接文档同步；仓库外新增 `ArtoriaTests\txt_audit_verify.ps1`（固化上一轮内联校验并更新本次断言）。

## 6.23 微调复测记录（2027-01-02）

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → **0 错误**（仅既有 MSB3539）；`Artoria.dll` **472,064 字节** / SHA-256 `5651483A91AC6708B9E780D16468F724C775A802576629035576F73073FC9FF0`；成品与隔离实例哈希一致（`txt_audit` 场景运行后同步）。
- 运行时文本审计：`txt_audit` 场景 `Scenario completed successfully` + 0 ERROR/Exception；`txt_audit_verify.ps1` → **`TXT_AUDIT_RESULT pass=89 fail=0`**（报告 `txt_audit_report.txt`）。断言覆盖：`RELIC[ARTORIA-AVALON_RELIC] title=[阿瓦隆]` 与四条精确文本（以 ` / ` 连接）；运行时无 `阿瓦隆 · 理想乡` / `阿瓦隆·理想乡`、无 `当前能量` / `致命伤害先结算复活` 旧描述句；`ARTORIA-KNIGHTS_COUNTER_CARD` 的 modelinfo `loc=[title=狮心反击 desc=你受到敌人攻击后，会在敌方回合结束时的反击阶段发动反击。]`；`POWER_CANON[ARTORIA-COUNTER_POWER]` 仍含「每名敌人每回合最多触发 3 组反击」；其余 26 张卡 title 与关键描述、Excalibur/湖之祝福、角色简介与上一轮一致。
- 阿瓦隆机制回归：`r7_avalon_priority` PASS（53s）、`r7_avalon_noenergy_fail` PASS（28s）（新构建、隔离实例）；`r7_verify.ps1` → **`R7_VERIFY_RESULT pass=324 fail=0`**（`r7_verify_report_rerun.txt`；这两个场景为本构建重跑，其余 r7 场景日志来自 `b540f6c` 全量通过，本轮未改机制）。
- 未重跑 nc/gl/r8/r9：仅两处描述字符串变化，不涉及这些套件的数值/流程/断言；上一提交 `b540f6c` 的完整结果见 6.22（nc 9/9 + 179/0、gl 15/15 + 221/0、r7 24/24 + 324/0、r8 9/9 + 114/0、r9 5/5 + 47/0）。
- 测试资产（仓库外）：新增 `txt_audit_verify.ps1`（UTF-8 BOM）；重跑 `txt_audit.txt`、`r7_avalon_priority.txt`、`r7_avalon_noenergy_fail.txt`；报告 `txt_audit_report.txt`、`r7_verify_report_rerun.txt`。

---

## 3.23 反击次数按敌方攻击次数计算 + 决斗宣告临时上限 + 狮心反击卡面补伤害数值（2027-01-02）

> 依据用户本次反馈（对话）实现。上接 3.22「阿瓦隆改名/四条说明、狮心反击说明单句化」。

### 需求核对结论
1. **反击次数是否随敌方攻击次数增加**：旧实现以「整次 `AttackCommand`」为粒度，`AfterAttack` 只在整条命令结束时触发一次，`CounterPhase.CollectFromAttackAsync` 把 `command.Results` 的所有命中段汇总成至多 1 组基础请求。因此多段攻击（如 5 连击）只触发 1 组反击，不满足「敌方攻击次数越多，造成伤害次数越多」。**已修改为按每个命中段收集**。
2. **狮心反击卡面是否写伤害数值**：没有（3.22 定稿单句只写触发时机）。**已按用户给定句式补上 `{CounterDamage:diff()}`**。
3. **决斗宣告上限**：旧实现完全没有「提高反击次数上限」的逻辑（`MaxPerEnemyPerTurn=3` 固定；`KnightsChallengeCard` 只调用 `SetFocus`）。**已新增本回合临时上限**。

### 实现
- `src/Powers/CounterPhase.cs`：`CollectFromAttackAsync` 改为遍历 `command.Results` 的每个命中段（`List<DamageResult>`），每段单独判断 `hitOwner` / `allyHit` / `FullyBlocked` / `NoLifeDamage`；每个命中段在 `selfTrigger || guardTrigger` 时经 `counter.TryReserve(attacker)` 入队一组基础请求（同一命中段命中自己与盟友仍只一组）。整次 `AttackCommand` 仍以 `LastCollectedCommand` 幂等。`UnmovingPower`（寸步不让）的判定仍按整次命令汇总：任意一段命中阿尔托莉雅且全部命中段 `UnblockedDamage` 之和为 0 → 消耗 1 层并额外入队一组（`ExtraDamage=BonusDamage`），同样受每敌上限限制。`CleanupAsync` 在阶段结束调用 `counter.ClearTempMaxPerEnemyPerTurn()`；`DescribePowers` 摘要加 `limit=`。
- `src/Powers/CounterPower.cs`：新增 `TempMaxPerEnemyPerTurn`（0 = 未启用）、`CurrentMaxPerEnemyPerTurn`（`Math.Max(TempMax, MaxPerEnemyPerTurn)`）、`SetTempMaxPerEnemyPerTurn(int)`（不低于 3）、`ClearTempMaxPerEnemyPerTurn()`；`TryReserve` 改用 `CurrentMaxPerEnemyPerTurn`。`MaxPerEnemyPerTurn = 3`、`_used` 按攻击者、`AfterSideTurnStart(Enemy)` 清零均未改。
- `src/Cards/KnightsChallengeCard.cs`：`OnPlay` 在 `SetFocus` 后统计 `me.CombatState.Enemies.Count(e => e != null && e.IsAlive)`，调用 `counter.SetTempMaxPerEnemyPerTurn(3 × Math.Max(1, attackerCount))`。注释/`LevelNote` 追加「本回合中，每名敌人每回合的反击次数上限临时提高至 3×敌方攻击者数量。」。集火（目标/1 或 2 阶段/`+` 每击 +2）、无 `CounterPower` 时按伤害 2 建立核心等逻辑未改。
- `src/Cards/KnightsCounterCard.cs`：description 改为 `你受到敌人攻击后，会在敌方回合结束时的反击阶段发动反击，每次反击造成 {CounterDamage:diff()} 点伤害。`；`CanonicalVars`/`OnPlay`/`OnUpgrade` 数值未改（基础 2、`+` 3、`++` 仍 3；格挡 6/9/12；完全格挡加成 2/2/3）。
- `src/Testing/ArtoriaConsoleCmd.cs`：`DumpPowers` 的 `CounterPower` 摘要追加 `limit={cp.CurrentMaxPerEnemyPerTurn}`。
- 未改：伤害公式、完全格挡、集火加成、风王结界击数、逐击 `CreatureCmd.Damage`、反击阶段顺序、动画/语音、其他卡牌与系统。

### 口径说明
- **「敌方攻击次数」= `AttackCommand.Results` 的命中段数**：敌人一次多段攻击（如 5 连击）算 5 次攻击，逐段收集；每名敌人每回合最多 3 组（基础）。单次命令内超过上限的命中段仍造成伤害但不再入队。
- **「敌方攻击者数量」= 打出决斗宣告那一刻场上存活的敌人数**（实现口径）。决斗宣告后本回合每名敌人的上限临时 = `3 × max(1, 存活敌人数)`；持续到该回合反击阶段结束，随后恢复 3。`+`/`++` 的集火阶段数（1/2）不改变临时上限只持续本回合这一事实。
- 一组反击内的多次攻击（风王结界 1/3/4 击）仍只计 1 组（`CounterStancePower.RetaliateCount`、乘势而起、乘胜追击历史、集火等按组计数的语义不变，但组数会因逐段收集而增加）。

### 测试（ArtoriaTests，仓库外；均隔离实例 `Scenario completed successfully` + 0 ERROR/Exception）
- 新增场景 `r13_counter_basic`：一次 5 段攻击 → `collected=3, queue=3, used=DAMP_CULTIST=3`，阶段后 `resolved=3, hits=3`、DAMP 51→45、玩家 80→75；`nextturn` 后 4 次独立攻击 → 只入 3 组（DAMP 45→39，`collected` 累计 6）；再 `nextturn` 后两敌各一次多段（#0 4 段、#1 2 段）→ `used=CALCIFIED_CULTIST=3/DAMP_CULTIST=2`、`queue=5`、阶段后 #0 40→34、#1 39→35（`resolved=11, hits=11`）。
- 新增场景 `r13_counter_challenge`：2 敌人时决斗宣告 → `limit=6`（`focus=DAMP_CULTIST:51, focusStages=1`）；同一敌人一次 8 段攻击 → `collected=6, queue=6, used=DAMP_CULTIST=6`，阶段后 DAMP 51→39、`limit=3`、`focus=-`；`nextturn` 后 5 段攻击 → 只入 3 组（`queue=3, used=3, limit=3`），阶段后 DAMP 39→33（`resolved=9, hits=9`）。
- 新增场景 `r13_counter_text`：`artoria desc` 三档狮心反击 `每次反击造成 2 / 3 / 3 点伤害。`（`+` 预览 `[green]3[/green]`）；决斗宣告基础/`+` 预览含临时上限说明与 `+2` 句。
- `r13_verify.ps1` → `R13_VERIFY_RESULT pass=56 fail=0`（`r13_verify_report.txt`）。
- `txt_audit` 重跑 + `txt_audit_verify.ps1`（`$lionDesc` 改为含 `{CounterDamage:diff()}` 的原始模板）→ `TXT_AUDIT_RESULT pass=89 fail=0`（`txt_audit_report.txt`）。
- 回归（新构建）：`t3_guard_unmoving`、`t4_focus`、`t5_wind`、`t7_stance`、`r4_aftermath_basic` 全部成功、0 ERROR。关键数值：t3 B 段 `enemyattackall 2` 命中两者 → 2 段各一组（+寸步额外 1 组，C 段共 3 组）；t4 集火阶段后 `limit=6→3`、focusStages 2→1；t5 风王 1/3/4 击与每敌 3 组上限（第 4 组被拒、`collected=7` 不变）；t7 架势 2 组各 1 击（+4/击）+ 终结 2×2；r4_aftermath_basic 4 组（12 击）→ DEX 1→4（额度 3）。
- 构建：0 错误（仅既有 MSB3539）；`Artoria.dll` 473,088 字节 / SHA-256 `52CDD106080B8E742CEED59AB0621BBCD266051D3DBBE4CADFAB14179025BB29`；成品与隔离实例哈希一致。

## 6.24 本轮复测记录（2027-01-02）

- 场景耗时：`r13_counter_basic` 39s、`r13_counter_challenge` 33s、`r13_counter_text` 26s、`txt_audit` 18s、`t3_guard_unmoving` 44s、`t4_focus` 36s、`t5_wind` 65s、`t7_stance` 29s、`r4_aftermath_basic` 36s。
- 报告：`r13_verify_report.txt`（56/0）、`txt_audit_report.txt`（89/0）。
- 已知：旧 `t2_phase_basic`/`t3_guard_unmoving` 场景内「多段攻击=1 组」的注释/预期已被本轮新规则取代（未改仓库外旧场景文件）；2026-12-31 的 `challenge_b`/`stance_c`/`unmoving_e` 等场景用 `artoria hit`（直伤不走 `AttackCommand`），2027-01-01 重做后就不产生反击请求，属历史场景。nc/gl/r7/r8/r9 未重跑（本轮未涉及）。

---

## 3.24 微调：CounterPower 状态说明动态显示当前上限 + 决斗宣告卡面口径（2027-01-02）

> 按用户反馈微调（紧接 3.23）。只改文本模板/描述变量注入/注释；未改任何数值或逻辑。

- `src/Powers/CounterPower.cs`：
  - `Localization` 的 description 模板由「每名敌人每回合最多触发 3 组反击」改为「每名敌人每回合最多触发 `{MaxGroups}` 组反击」。
  - `AddDumbVariablesToPowerDescription` 新增 `description.Add("MaxGroups", CurrentMaxPerEnemyPerTurn);`：每次生成 Power 悬浮说明时读取当前上限——基础 3；「决斗宣告」生效的本回合为 `3 × 打出时场上存活的敌人数`（2 敌 → 6，3 敌 → 9 …）；反击阶段结束（`CleanupAsync` 清除临时上限）后恢复 3。与 `artoria state` 的 `limit=` 来源相同（`CurrentMaxPerEnemyPerTurn`）。
  - 注释同步为「3 × 打出时场上存活的敌人数」。
- `src/Cards/KnightsChallengeCard.cs`：`LevelNote` 的临时上限句改为 `本回合中，每名敌人每回合的反击次数上限临时提高至 3×打出时场上存活的敌人数。`；注释同步。
- `src/Powers/CounterPhase.cs`：注释同步为「3 × 打出时场上存活的敌人数」。
- 未改：`SetTempMaxPerEnemyPerTurn` 的算法（`me.CombatState.Enemies.Count(e => e != null && e.IsAlive)`）、`TryReserve`、阶段清理、任何伤害/上限数值或触发逻辑。

### 测试（新构建；隔离实例，全部 `Scenario completed successfully` + 0 ERROR/Exception）
- 构建：0 错误（仅既有 MSB3539）；`Artoria.dll` 473,088 字节 / SHA-256 `C2ACFD4F93E4BCCD7E9C9E1141B9A1E027060F62150F5F313609AC4EF89AB183`。
- 新增场景 `r13_counter_live`（27s）：打出狮心反击后 `artoria texts` 的 `POWER_LIVE[ARTORIA-COUNTER_POWER:2]` 显示「每名敌人每回合最多触发 3 组反击」；打出决斗宣告（2 敌存活）后显示「…最多触发 6 组反击」且 `artoria state` 为 `limit=6`；一次 2 段敌方攻击 → 阶段结算后 `limit=3`，`artoria texts` 显示「…最多触发 3 组反击」。
- 重跑 `r13_counter_text`（26s）：决斗宣告基础/`+` 卡面为 `…上限临时提高至 3×打出时场上存活的敌人数。`，不再出现「敌方攻击者数量」；狮心反击卡面 `2 / 3 / 3` 点伤害不变。
- 重跑 `txt_audit`（18s）+ `txt_audit_verify.ps1` → `TXT_AUDIT_RESULT pass=89 fail=0`：`POWER_CANON[ARTORIA-COUNTER_POWER]` 的 `{MaxGroups}` 已格式化为 3，其余文本断言不变。
- 更新 `r13_verify.ps1`（新增 live 场景与动态描述断言）：`R13_VERIFY_RESULT pass=65 fail=0` → `r13_verify_report.txt`。
- 未重跑 `r13_counter_basic`/`r13_counter_challenge` 与 t3/t4/t5/t7/r4_aftermath_basic：本轮只改描述文本/变量注入与注释，未改逻辑（`limit=6→3` 的生效/恢复已由 `r13_counter_live` 覆盖）。

## 6.25 3.24 微调复测记录（2027-01-02）

- 场景耗时：`r13_counter_live` 27s、`r13_counter_text` 26s、`txt_audit` 18s。
- 报告：`r13_verify_report.txt`（65/0）、`txt_audit_report.txt`（89/0）。
- 运行时悬浮描述顺序（`r13_counter_live.log`）：`POWER_LIVE[ARTORIA-COUNTER_POWER:2] … 每名敌人每回合最多触发 3 组反击` → `… 6 组反击` → `… 3 组反击`（对应 state `limit=6` → `limit=3`）。


---

## 3.25 高速多动流三张新卡 + Excalibur 强化修复 + 初始牌组与遗物调整（2027-01-02）

> 对应 `D:\AI\work\任务要求.md`（《阿尔托莉雅高速多动流新增三张卡牌、Excalibur强化修复与初始配置调整》）。按任务要求直接实施；未改反击、辉光转换、剑风、星之加护、领袖气质、魔力放出、圣杯试炼等既有系统的逻辑与数值。

### 新卡

- 新增 `src/Cards/RoyalCadenceCard.cs` + `src/Powers/RoyalCadencePower.cs`（王之步调，`ARTORIA-ROYAL_CADENCE_CARD` / `ARTORIA-ROYAL_CADENCE_POWER`）
  - 技能 / 罕见 / 1 费 / 自己 / 不消耗。`+` 费用 1→0；`++` 间隔 3→2（`OnUpgrade` 按 `CurrentUpgradeLevel` 分支）。
  - 效果：本回合中，此后每打出第 {Interval} 张牌，获得 1 点能量；无每回合触发次数上限。
  - 计数：`RoyalCadencePower`（Single；Amount=间隔；`IAddDumbVariablesToPowerDescription` 注入 `{Interval}`，规范模型显示 3、`++` 生效时显示 2）在唯一的 `AfterCardPlayed` 钩子里计数；`AfterApplied` 记录 `cardSource`（触发牌自身），第一次 `AfterCardPlayed` 跳过它；只处理 `cardPlay.Card.Owner == Owner.Player` 的本玩家实际打出牌（敌方牌、未实际打出的牌不计）。生效后累计数每达到间隔的整数倍（3/6/9 或 2/4/6…）触发一次并继续累计（无上限），通过原版 `PlayerCmd.GainEnergy(1m, Owner.Player)` 获得能量，不直接改能量字段。`AfterSideTurnEnd(side == Player)` 清空计数并 `PowerCmd.Remove(this)`。同回合再次打出只 `RefreshInterval`（不重置累计数）。
- 新增 `src/Cards/StarGuidanceCard.cs`（星之引导，`ARTORIA-STAR_GUIDANCE_CARD`）
  - 技能 / 罕见 / 1 费 / 自己 / 不消耗。DynamicVars `Draw`=2、`Threshold`=3；`+` Draw 2→3；`++` Threshold 3→2。
  - 效果：抽 {Draw} 张牌；若本回合此前已打出至少 {Threshold} 张牌，额外抽 1 张牌。
  - 「此前已打出」直接读原版出牌历史 `CombatManager.Instance.History.CardPlaysStarted`（同原版 Normality / VelvetChoker）：`e.HappenedThisTurn(combatState) && e.CardPlay.Player == Owner && !ReferenceEquals(e.CardPlay, cardPlay)` —— 只数本回合、本玩家实际开始的 CardPlay，并排除当前这一次（原版 History 在 `OnPlay` 之前记录当前 CardPlay，因此必须排除；星之引导自身不计入此前出牌数），不跨回合、不重复统计。抽牌走原版 `CardPileCmd.Draw`（手牌上限/抽牌堆不足洗弃牌堆均由原版处理，不消耗辉光）。
- 新增 `src/Cards/GlowEchoCard.cs` + `src/Powers/GlowEchoPower.cs`（辉光回响，`ARTORIA-GLOW_ECHO_CARD` / `ARTORIA-GLOW_ECHO_POWER`）
  - 技能 / 稀有 / 1 费 / 自己 / 不消耗。`+` 费用 1→0；`++` 间隔 3→2。
  - 效果：本回合中，此后每打出第 {Interval} 张牌，额外获得 1 点辉光；无次数上限。计数/自身排除/回合清理与王之步调同构（独立 Power，不共用框架）。
  - 触发通过原版 `PowerCmd.Apply<GlowPower>(choiceContext, Owner, 1m, Owner, null, false)` 给已有 GlowPower 加 1 点（cardSource 传 null：不把这次额外辉光记成任何卡牌「给予增益状态」，也不会产生新的 CardPlay → 不递归、不触发遗物计数）。不创建第二套辉光资源。`GlowEchoPower.Type = Buff`，所以遗物在打出辉光回响自身时仍按现有规则判定「获得增益状态」（基础 1 + 未造成生命伤害 1 + 获得增益 1 = 3 点辉光，未做豁免）。

### Excalibur 强化修复

- 根因（排查结论）：
  1. 原版 `CardModel.IsUpgradable` 只看 `CurrentUpgradeLevel < MaxUpgradeLevel`，不看稀有度；`CardRarity.Token` 不影响营火 `SmithRestSiteOption.IsEnabled` / `CardSelectCmd.FromDeckForUpgrade`，也不影响 `CardCmd.Upgrade` 与领袖气质（`AllCards` + `IsUpgradable`）；`ArtoriaCard.MaxUpgradeLevel => 2` 正确。Token 仍不在普通奖励稀有度里，不会进入随机奖励/商店卡池（`artoria rarity` 300 次奖励抽样 `token=0`）。
  2. 真正原因：Excalibur 从未进入初始牌组（旧初始牌组为 4 斩击 + 4 招架 + 狮心反击 + 直感）。它只在战斗内由遗物 `BeforeCombatStart` 用 `combatState.CreateCard<ExcaliburCard>(player)` 生成——营火只从 `Owner.Deck` 的可升级牌里选牌，牌组里根本没有 Excalibur，所以游戏中「无法正常强化」。
  3. 同时：`CombatState.CreateCard<T>` 从 canonical 模板 `ToMutable()`（等级 0），遗物每场战斗生成的 Excalibur 不继承牌组等级；`ExcaliburCard.OnPlay` 命中时点重新生成的牌同样用 `CreateCard`（等级 0），即使强化过也会在打出一次后退回基础等级。
- 修复（`src/Cards/ExcaliburCard.cs`、`src/Relics/ExcaliburRelic.cs`）：
  - 新增 `ExcaliburCard.ApplyUpgradeLevel(CardModel?, int)`：按 `MaxUpgradeLevel` 钳制后循环 `UpgradeInternal(silent: true)` + `FinalizeUpgradeInternal()`（与原版 `CardCmd.Upgrade` 同样的两档重放；不走 `CardCmd.Upgrade` 的 `IsEnding` 早退，保证宝具命中时点生成的新牌也能继承等级）。
  - `OnPlay` 命中时点生成的新 Excalibur 继承被打出卡牌当前的 `CurrentUpgradeLevel`（`++` 打出后新牌仍为 `++`）。
  - 遗物 `BeforeCombatStart` 生成的 Excalibur 继承玩家牌组中 Excalibur 的最高 `CurrentUpgradeLevel`（初始牌组自带 1 张 Excalibur；牌组战斗副本由原版 `CloneCard` 保留等级，遗物额外生成的一张也继承同一等级）。
  - 保持 `Token` 稀有度、全部既有强化方案（基础 2 费/每点 2 伤害/最低 8；`+` 1 费/2/8；`++` 1 费/3/8）、保留+消耗关键词、完整宝具动画/命中时点、消耗全部辉光、使用后生成新牌、遗物每场战斗额外生成一张 Excalibur 的逻辑。
- 初始牌组（`src/Character/ArtoriaCharacter.cs` `BuildStartingDeck`）：4 斩击 + 4 招架 + 1 Excalibur（现有 `ExcaliburCard`）+ 1 魔力放出（现有 `ManaBurstCard`）= 10 张；不再放狮心反击/直感（两者仍留在卡池中可通过正常途径获取）。
- 遗物改名（`src/Relics/ExcaliburRelic.cs` Localization）：显示名 `Excalibur` → `人理的守护者`；内部类名/模型 ID（`ARTORIA-EXCALIBUR_RELIC`）/存档标识未改。描述改为仅一条：`每打出 1 张牌，获得 1 点辉光；若该牌未对敌人造成生命伤害，额外获得 1 点；若该牌使你获得增益状态，再额外获得 1 点。`（删除每场战斗开始辉光归零/加入 Excalibur 的说明与辉光用途说明；实际辉光重置/获取/生成/Excalibur 自身不获辉光的规则均未改）。
- `src/Testing/ArtoriaConsoleCmd.cs`（DebugOnly 测试辅助，不改游戏规则）：
  - 新增 `artoria startdeck`（只读：打印 `ArtoriaCharacter.StartingDeck` 的计数/等级/可升级性/稀有度与 `StartingRelics` 的标题/描述，不依赖 ScenarioRunner 的铁人开局）；`artoria deckadd <cardId>`（把指定卡加入当前玩家永久牌组，供自动化构造牌组场景）；`artoria smith <cardId>`（直接调用原版营火 `SmithRestSiteOption.OnSelect` 真实入口：`Deck.IsUpgradable` 筛选 → `CardSelectCmd.FromDeckForUpgrade` → `CardCmd.Upgrade`；用测试选择器按候选索引选中目标牌，与真实营火同一代码路径）。
  - `artoria state` 的 `deck=[...]` 改为在 `cs == null` 时也输出（战斗外可查看牌组等级/费用）；战斗内输出位置不变。`texts` 增加两个新 Power 的 canonical 条目；`DumpPowers` 增加两个新 Power 的 `{interval=…,played=…}` 诊断摘要。

### 构建与测试（新构建；隔离实例；全部 `Scenario completed successfully` + 0 ERROR/Exception）

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → 0 错误（仅既有 MSB3539 警告）；`Artoria.dll` **484,864 字节** / SHA-256 `2E13E23337BD119D2E10E51BD637D4810DE72B731DE62C1370DF9BB36EFE70E5`；隔离测试实例 DLL 哈希一致；测试只操作隔离实例 `ArtoriaTests\isolated`，未改真实游戏存档/真实游戏安装目录。
- 新增场景（`D:\AI\work\ArtoriaTests\`）：`r14_smoke`（17s）、`r14_text`（42s）、`r14_cadence`（57s）、`r14_echo`（59s）、`r14_echo_relic`（35s）、`r14_guidance_base`（27s）、`r14_guidance_plus`（21s）、`r14_guidance_pp`（30s）、`r14_guidance_edges`（23s）、`r14_excalibur_rest`（21s）、`r14_excalibur_chain`（47s）、`r14_excalibur_kingsgrace`（24s）、`r14_excalibur_reward`（17s）；`r14_verify.ps1` → **`R14_VERIFY_RESULT pass=132 fail=0`**（`r14_verify_report.txt`）。
- 关键实测数据：
  - 王之步调（`r14_cadence`，起手 `energy 50` 后 53）：打出（1 费）52 且 `interval=3, played=0`（自身不计）；后续牌 1/2/3 张后能量 51/50/50（第 3 张 −1+1）、4/5/6 → 49/48/48（第 6 张触发）、7/8/9 → 47/46/46（第 9 张触发，无上限）；`endturn` 新回合后 Power 移除、能量回 3；`++`（0 费，`interval=2`）打出后 3，其后 4 张防御能量 2/2/1/1（第 2、4 张各触发一次），`state` 中 Power 摘要 `interval=2, played=0..4`。
  - 辉光回响（`r14_echo`，无遗物）：打出后辉光仍无（0），自身 `played=0`；第 3/6/9 张后 `GlowPower` = 1/2/3；新回合 Power 消失（GlowPower 保留 3）；`++` 0 费，其后第 2/4 张辉光 3→4→5。
  - 辉光回响 + 人理的守护者（`r14_echo_relic`，`relic add` 后 `fight` 触发 `BeforeCombatStart`）：打出回响后辉光 3（基础 1 + 未造成生命伤害 1 + 获得增益状态 1，遗物按现有规则、无豁免）；之后 6 张防御（每张遗物 +2）辉光 5/7/10/12/14/17 —— 第 3、6 张各只多 +1（回响触发），无递归/重复触发。
  - 星之引导：`r14_guidance_base`（起手 hand 5/draw 5/discard 0，`energy 50`）此前 0 张 → hand 5+1−1+2=7、draw 3（抽 2）；打 1 张防御后此前 2 张 → hand 8、draw 1（抽 2；自身不计入，否则会抽 3）；再打 2 张打击（此前 5 张，≥3）→ hand 9、draw 3、discard 1（抽 3，抽牌堆仅 1 张时经原版洗弃牌堆完成，无异常）。`r14_guidance_plus`：`+`（1 费，抽 3）此前 0 → hand 8、draw 2。`r14_guidance_pp`：`++`（1 费，抽 3/阈值 2）此前 1 → hand 7、draw 2（抽 3；若自身计入会抽 4 → hand 8）；此前 3 → hand 10、draw 1（抽 4）。`r14_guidance_edges`：手牌先填到 10，打出后 9 张手牌仅 1 个空位，选抽 2 实际只抽 1（hand 10、draw 5→4），0 异常。三次引导 `energy` 每条 −1（1 费）。
  - Excalibur 营火（`r14_excalibur_rest`，铁人测试开局用 `artoria deckadd` 加一张到永久牌组，模拟初始牌组里的 Excalibur）：`SmithRestSiteOption` 真实入口第一次 `enabled=True, upgradableCount=11`，候选含 `ARTORIA-EXCALIBUR_CARD:lvl=0:cost=2`（测试选择器 `optionCount=11, picked=ARTORIA-EXCALIBUR_CARD`）；升级后牌组 `lvl=1|cost=1`，第二次候选含 `lvl=1:cost=1`，升级后 `lvl=2|cost=1`；第三次 `candidate-not-found`（候选无 Excalibur，`++` 不再可升级）。即 Token 未被排除在升级资格之外，两次强化成功。
  - Excalibur 继承链（`r14_excalibur_chain`，牌组 Excalibur 先经营火升到 ++，再 `relic add` + `fight`）：战斗开始牌堆中两张 Excalibur 均 `Excalibur++|lvl=2|cost=1`（牌组战斗副本 + 遗物生成），`deck` 条目 `lvl=2|cost=1`；`artoria glow set 9` 后两张均可打出；打出后（等 20s 完整宝具）敌人 `CALCIFIED_CULTIST 40→13`、`DAMP_CULTIST 51→24`（每敌 27 = 9×3，`++` 伤害生效）、能量 53→52（1 费）、`glow 0`（消耗全部）；战斗牌堆仍有 3 张 `Excalibur++|lvl=2|cost=1`（打出的在消耗堆、牌组副本、命中时点新生成的）——新牌继承 `++`。最低辉光 8 的文本断言在 `r14_text` / `txt_audit`。
  - 领袖气质（`r14_excalibur_kingsgrace`，牌组基础 Excalibur + 遗物生成，战斗内 `play 领袖气质`）：打前两张 `Excalibur|lvl=0|cost=2`，打后两张 `Excalibur+|lvl=1|cost=1`（两张战斗牌都被升级）；牌组永久牌仍 `lvl=0|cost=2`（战斗内临时强化不写回牌组）。
  - Token 不进奖励（`r14_excalibur_reward`，`artoria rarity` 100 轮 ×3 张 `CardFactory.CreateForReward` 抽样）：`total=300 basic=0 token=0 byRarity=[Common:155,Rare:17,Uncommon:128]`；池中 `ARTORIA-EXCALIBUR_CARD=(Token/Attack/...)`；`CreateCard<ExcaliburCard>` 仍 `Token`。
  - 初始牌组/遗物（`r14_smoke`）：`ARTORIA_STARTDECK total=10 deck=[ARTORIA-STRIKE_ARTORIA:4,ARTORIA-DEFEND_ARTORIA:4,ARTORIA-EXCALIBUR_CARD:1,ARTORIA-MANA_BURST_CARD:1]`，无狮心反击/直感；Excalibur `rarity=Token, maxUpgrade=2, upgradable=True`；遗物 `title=[人理的守护者]` + 新描述精确匹配；三张新卡 modelinfo（类型/稀有度/费用/模板）与 `texts` 的 `POWER_CANON`（王之步调/辉光回响均显示「第 3 张牌」）匹配。
  - 文本三档/预览（`r14_text`）：王之步调 `+` 仍「第 3 张牌」、`++`「第 2 张牌」；星之引导 `+` 抽 3 张（阈值 3）、`++` 抽 3 张且阈值 2；辉光回响 `+`/`++` 同王之步调间隔；三张 `+` 档费用（王之步调/辉光回响 0，星之引导保持 1，Excalibur `+`/`++` 均 1）由 `state` 与 `desc` 断言；Excalibur 三档 `2/2/3` 伤害、最低 8 点、保留/消耗关键词。
- 重跑并更新的旧测试（新构建）：
  - `txt_audit`（18s）+ 更新后的 `txt_audit_verify.ps1` → **`TXT_AUDIT_RESULT pass=103 fail=0`**（29 张卡 modelinfo：新增三张新卡；遗物断言改为 人理的守护者 + 新描述精确文本 + 不再含旧两句；新增三张新卡描述模板与两个新 Power 的 canonical tooltip 断言；原 89 条断言全部保留，净增 14 条）。
  - `gl_models`（17s）+ `gl_verify.ps1`（卡池断言 `all=26`→`all=29`）→ **`GL_VERIFY_RESULT pass=221 fail=0`**（沿用其余 gl 场景日志）。
  - `r9_pools_diag`（15s）+ `r9_verify.ps1`（卡池断言 `all=26`→`all=29`）→ **`R9_VERIFY_RESULT pass=47 fail=0`**。
  - 回归：`gl_core`（35s，龙之炉心三选一/能量转换牌/辉光相关，`gl_verify` 221/0 含此新日志）；`r13_counter_live`（27s，反击/决斗宣告文本与临时上限，`r13_verify` **pass=65 fail=0**）。
  - 未重跑：`nc_verify`（9 场景）、`r7`（24 场景）、`r8`（9 场景）、`r13_counter_basic/challenge/text`、`t2/t3/t4/t5/t7/r4_*` 等——本轮未改反击/剑风/星之加护/辉光转换/试炼等系统逻辑，沿用历史结果（上一轮 3.24 记录）；`gl_verify`/`r9_verify` 中其余场景读旧日志（未重跑，仍按原断言通过）。`r14_smoke` 在加入 Power tooltip 注入后重跑过一次；`r14_text`/`r14_echo` 的首次场景失败是测试脚本能量/手牌/步骤计数问题（见 `6.26`），修正场景后重跑通过，非产品缺陷。
  - 报告：`r14_verify_report.txt`（132/0）、`txt_audit_report.txt`（103/0）、`gl_verify_report.txt`（221/0）、`r9_verify_report.txt`（47/0）、`r13_verify_report.txt`（65/0）。

## 6.26 3.25 测试记录（2027-01-02）

- 新场景清单与耗时见 `3.25`；全部在隔离实例 `ArtoriaTests\isolated` 运行，`Scenario completed successfully` + `ERROR/Exception lines: 0`。
- 报告：`r14_verify_report.txt`（132/0）、`txt_audit_report.txt`（103/0）、`gl_verify_report.txt`（221/0）、`r9_verify_report.txt`（47/0）、`r13_verify_report.txt`（65/0）。
- 说明：`r14_cadence`/`r14_echo` 初版场景因起手 3 点能量在多次 1 费出牌后耗尽（`play ... cannot be played right now`）与手牌数计算需补 `energy 50` / 补第 9 张防御 / 第 3 次抽牌先空出 2 格后重跑；`r14_echo` 新回合 `++` 测试段补 `energy 50`（辉光回响不回能量）；`r14_guidance_base` 第 3 次抽牌前先打掉 2 张打击避免手牌 10 上限截断；`r14_guidance_pp` 同样补 `energy 50`。均为测试场景设计问题，修正后通过。
- 未改真实游戏存档/真实游戏安装目录；只改 `D:\AI\work\ArtoriaTests\isolated` 测试实例与仓库源码/文档 + `Artoria.dll`；`D:\AI\work\ArtoriaStandalone\...` 未触碰。

## 3.26 高速多动流第二批三张新卡：风王连舞 / 破阵突击 / 骑士的从容（2027-01-02）

> 对应 `D:\AI\work\任务要求.md`（《阿尔托莉雅高速多动流第二批三张卡牌》）。只新增三张牌及必要配套逻辑、测试与文档；未改王之步调、星之引导（仅计数改走共用 helper，行为不变）、辉光回响、Excalibur、初始牌组、遗物，也不改反击 / 辉光转换 / 圣杯试炼等既有系统的数值与生命周期。

### 新卡

- 新增 `src/Cards/WindKingDanceCard.cs`（风王连舞，`ARTORIA-WIND_KING_DANCE_CARD`）
  - 攻击 / 罕见（Uncommon）/ 1 费 / `TargetType.AnyEnemy` / 不消耗；继承 `ArtoriaCard`（`[Pool(typeof(ArtoriaCardPool))]` 自动进卡池，`MaxUpgradeLevel=2`）。
  - DynamicVars：`DamageVar(3, ValueProp.Move)`、`HitCountVar(3)`；`+` `Damage` +1（每次 4 点），`++` 不变（保持每次 4 点、不追加效果）。
  - description：`对一名敌人造成 {HitCount:diff()} 次 {Damage:diff()} 点伤害。`
  - `OnPlay`：`ArtoriaAnim.PerformAttackAsync(me, target, heavy:false, onHit)` 的命中回调中执行**一个** `DamageCmd.Attack(baseDamage).WithHitCount(hits).FromCard(this, cardPlay).WithNoAttackerAnim().Targeting(target).Execute(choiceContext)`。三次伤害来自原版 `AttackCommand.ExecuteInternal` 的逐击独立 `CreatureCmd.Damage`（每击一个 `DamageResult`、一条 `DamageReceivedEntry`），正常受力量/易伤修正；目标死亡/无有效目标时原版循环 break，后续段不再结算。动画复用现有普通剑击（attack_b）。
  - 只产生一次 CardPlay（多段不额外计数）；`AfterAttack` 只在整次 AttackCommand 结束后触发一次（`ManaBurstAuraPower` 一次只 +1 临时力量；本卡不手动触发）；不生成牌、不消耗/不获得辉光。
- 新增 `src/Cards/BreakthroughAssaultCard.cs`（破阵突击，`ARTORIA-BREAKTHROUGH_ASSAULT_CARD`）
  - 攻击 / 罕见 / 1 费 / `TargetType.AnyEnemy` / 不消耗。
  - DynamicVars：`DamageVar(7, ValueProp.Move)`、`PowerVar<WeakPower>(2)`（原版 WeakPower；变量键 `WeakPower`，模板写 `{WeakPower:diff()}`）、`DynamicVar("Threshold", 4)`；`+` Damage +3（10）；`++` Weak +1（3，伤害保持 10）。
  - description：`造成 {Damage:diff()} 点伤害。若本回合此前已打出至少 {Threshold:diff()} 张牌，对目标施加 {WeakPower:diff()} 层虚弱。`
  - `OnPlay`：先读 `PlayedEarlierThisTurn(combatState, cardPlay) >= Threshold`；`PerformAttackAsync` 命中回调先 `DamageCmd.Attack` 一次，再对 `target.IsAlive` 的目标 `PowerCmd.Apply<WeakPower>(choiceContext, target, weakAmount, me, this)`（先伤害后虚弱；使用原版 WeakPower 减伤）。不消耗/不获得辉光、不生成牌。
- 新增 `src/Cards/KnightsComposureCard.cs`（骑士的从容，`ARTORIA-KNIGHTS_COMPOSURE_CARD`）
  - 技能 / 罕见 / 1 费 / `TargetType.Self` / 不消耗。
  - DynamicVars：`BlockVar(6, ValueProp.Move)`、`DynamicVar("Threshold", 3)`；`+` Block +3（9）；`++` Threshold -1（2，格挡保持 9）。
  - description：`获得 {Block:diff()} 点格挡。若本回合此前已打出至少 {Threshold:diff()} 张牌，抽 1 张牌。`
  - `OnPlay`：`ArtoriaAnim.PlaySpell02` → 先读 `PlayedEarlierThisTurn` → `CreatureCmd.GainBlock(me, DynamicVars.Block, cardPlay, false)`（原版，受敏捷/虚弱修正） → 条件满足 `CardPileCmd.Draw(choiceContext, 1m, Owner)`（原版洗牌/手牌上限）。
- 共用计数 helper（`src/Cards/ArtoriaCard.cs`）：`protected int PlayedEarlierThisTurn(ICombatState combatState, CardPlay currentPlay)` = `CombatManager.Instance.History.CardPlaysStarted.Count(e => e.HappenedThisTurn(combatState) && e.CardPlay.Player == Owner && !ReferenceEquals(e.CardPlay, currentPlay))`。星之引导（`StarGuidanceCard`）改为调用它（原表达式逐字等价，行为不变）。只数本回合、本玩家、实际开始的 CardPlay；攻击/技能/能力/0 费/生成牌均计数；当前牌自身排除；不跨回合、不因多段/钩子重复。
- 注册/获取：三张牌均通过基类 `[Pool(typeof(ArtoriaCardPool))]` 自动进入卡池；`ARTORIA_POOLS all=32 unlocked=32`（原 29 + 3，均 Uncommon），正常卡牌奖励可获取；不进初始牌组；无 Exhaust/Retain 等额外关键词；未改其他牌的稀有度/数值/获取方式。卡图占位键：`twin_strike`（风王连舞）、`uppercut`（破阵突击）、`impervious`（骑士的从容）。
- 调试辅助（`src/Testing/ArtoriaConsoleCmd.cs`，DebugOnly，只读）：新增 `artoria hist`（`HistoryLine`/`ActorId`）输出当前回合原版战斗历史：`plays=N[...]`（`CardPlaysStarted`）、`attacks=N[ATTACKER:results=段数:unblocked=[...];...]`（`CreatureAttackedEntry`）、`damages=N[to=...:unblocked=...:blocked=...:src=...]`（`DamageReceivedEntry`）、`blocks=N[...]`（`BlockGainedEntry`），全部按 `HappenedThisTurn` 过滤。用于直接验证「一次出牌 = 一个 AttackCommand = 3 个独立 DamageResult」。

### 构建与测试（新构建；隔离实例；全部 `Scenario completed successfully` + 0 ERROR/Exception）

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → 0 错误（仅既有 MSB3539 警告）；`Artoria.dll` **493,568 字节** / SHA-256 `C888FDE711A28D95C09B6238A162A27889791418592E3E0C2BA35E685FB34AEA`；隔离测试实例 DLL 哈希一致；测试只操作隔离实例 `ArtoriaTests\isolated`，未改真实游戏存档/安装目录。
- 新增场景（`D:\AI\work\ArtoriaTests\`，`r15_run_summary.txt`）：`r15_smoke`（18s）、`r15_text`（36s）、`r15_wind_dance_base`（20s）、`r15_wind_dance_upgrade`（24s）、`r15_wind_dance_death`（27s）、`r15_wind_dance_strength`（21s）、`r15_wind_dance_vulnerable`（21s）、`r15_wind_dance_manaburst`（23s）、`r15_breakthrough_base`（30s）、`r15_breakthrough_plus`（29s）、`r15_breakthrough_pp`（30s）、`r15_breakthrough_turn`（33s）、`r15_breakthrough_count`（26s）、`r15_composure_base`（32s）、`r15_composure_edges`（33s）、`r15_composure_plus`（29s）、`r15_composure_pp`（36s）、`r15_combo_cadence_echo`（29s）、`r15_combo_star_gale`（33s）、`r15_combo_manaburst_all`（26s）；`r15_verify.ps1` → **`R15_VERIFY_RESULT pass=172 fail=0`**（`r15_verify_report.txt`）。
- 关键实测数据：
  - 文本/模型（`r15_smoke`、`r15_text`）：三张卡 `ARTORIA_MODEL` 均 `type=Attack/Attack/Skill, rarity=Uncommon, baseCost=1, maxUpgrade=2, canonicalKw={}`；三档 `desc` 精确断言：风王连舞「3 次 3 点」→「3 次 4 点」→「3 次 4 点」；破阵突击「7 伤害/2 虚弱」→「10 伤害/2 虚弱」→「10 伤害/3 虚弱」；骑士的从容「6 格挡/阈值 3」→「9 格挡/阈值 3」→「9 格挡/阈值 2」；三张 `++` 仍 `cost=1|kw={}` 无关键词。卡池 `ARTORIA_POOLS all=32 unlocked=32`。
  - 风王连舞（`r15_wind_dance_base/upgrade`）：基础一次出牌 `plays=1[ARTORIA-WIND_KING_DANCE_CARD]`、`attacks=1[IRONCLAD:results=3:unblocked=[3,3,3]]`、`damages=3`（三条各自 `src=ARTORIA-WIND_KING_DANCE_CARD`）、`blocks=0`，40→31；`+` / `++` 均 `results=3:unblocked=[4,4,4]`（40→28→16，每张 1 费，`discard` 各 1 张 `lvl=1`/`lvl=2`，不抽牌不生成）。
  - 风王连舞死亡（`r15_wind_dance_death`）：40→（3 张斩击 18）22→（两张风王连舞各 9）4；第三张对 4 血目标 `IRONCLAD:results=2:unblocked=[3,1]`——前两段结算、第二段击杀后第三段不再结算；目标移除、`DAMP_CULTIST` 仍 51/51、`damages=11`、无异常。
  - 风王连舞修正（`r15_wind_dance_strength/vulnerable/manaburst`）：原版 Inflame +2 力量 → `[5,5,5]`（40→25）；Bash 施加易伤 2 → `[4,4,4]`（32→20）；魔力放出后首张 `[3,3,3]` 且 `STRENGTH_POWER:1`/`ARTORIA-MANA_BURST_STRENGTH_POWER:1`，第二张 `[4,4,4]` 后为 2 —— 一次 AttackCommand 只触发一次 `AfterAttack`，不手动触发。
  - 破阵突击（`r15_breakthrough_base/plus/pp/turn/count`）：此前 0 → 7 伤无虚弱（40→33）；此前 3 → 7 伤无虚弱（33→26，自身不计）；此前 4 → 7 伤 + `WEAK_POWER:2`（26→19）；此前 5 → 7 伤 + `WEAK_POWER:4`（19→12）；`+` 此前 4 → 10 伤（40→30）+ 虚弱 2；`++` 此前 4 → 10 伤（40→30）+ 虚弱 3；跨回合：上回合 4 张防御、下回合破阵突击 7 伤无虚弱（第二回合 `plays=1[ARTORIA-BREAKTHROUGH_ASSAULT_CARD]`）；混合计数：0 费技能（魔力放出）+ 攻击（斩击）+ 技能（招架）+ 能力（Inflame）4 张 → 破阵突击施加虚弱 2（`attacks=2`：斩击 6、破阵突击 10）。
  - 骑士的从容（`r15_composure_base/edges/plus/pp`）：此前 0/2 不抽（此前 2 时若计入自身会抽，实际 hand 9→7、draw 5 不变）；此前 4/5/6 各抽 1（draw 5→4→3→2、对应 hand 6/7/8，格挡序列 6/11/17/22/28/34/40）；抽牌堆空：5 张原版 Shrug It Off 把 draw 抽到 0（discard 5）→ 骑士的从容触发洗 6 张弃牌堆并抽 1（draw 5）；手牌满 10 时打出并抽 1 后回到 10（draw 5→4），未超上限；`+` 格挡 9 且阈值仍 3（此前 2 不抽、此前 4 抽 1）；`++` 格挡 9、此前 0/1 不抽、此前 2/4 抽 1（draw 5→4→3）。
  - 组合（`r15_combo_cadence_echo`）：三张新牌各只算 1 次出牌——王之步调 `played` 0→1→2→3→4（第 3 张后 +1 能量）、辉光回响 `played` 0→1→2→3（第 3 张后额外 +1 辉光）；人理的守护者按既有规则给辉光（王之步调 +3〔未造成伤害+获得增益〕、辉光回响 +3、风王连舞 +1、破阵突击 +1、骑士的从容 +2），累计 `0→3→6→7→8→11`；`plays=5[...]`、`attacks=2[IRONCLAD:results=3:unblocked=[3,3,3];IRONCLAD:results=1:unblocked=[7]]`。
  - 组合（`r15_combo_star_gale`）：星之加护下三张新牌费用 0，各获得魂缚并进入消耗堆（`aff=BOUND:1`，剑风同理）；剑风对风王连舞三段只触发一次格挡（`blocks=1[IRONCLAD:2]`；破阵突击后 `blocks=2[IRONCLAD:2;IRONCLAD:2]`；骑士的从容后 `blocks=4[IRONCLAD:2;IRONCLAD:2;IRONCLAD:6;IRONCLAD:2]`）；下回合抽牌前 4 张（剑风 + 三张新牌）回抽牌堆顶并清魂缚（hand 5、draw 3、exhaust 0、`aff=-`、`cost=0`）。
  - 组合（`r15_combo_manaburst_all`）：魔力放出下风王连舞 `[3,3,3]` 只触发一次临时力量（STRENGTH 1）；骑士的从容（非攻击）不触发（STRENGTH 仍 1，且此前 2 < 3 不抽牌）；破阵突击 `[8]`（7+1 力量）后再触发一次（STRENGTH 2），此前 3 < 4 不施加虚弱；`attacks=2[IRONCLAD:results=3:unblocked=[3,3,3];IRONCLAD:results=1:unblocked=[8]]`。
- 重跑并更新的旧测试（新构建）：
  - `txt_audit`（18s）+ 更新后的 `txt_audit_verify.ps1` → **`TXT_AUDIT_RESULT pass=112 fail=0`**（32 张卡 modelinfo；新增三张新卡标题/原始模板断言；卡池数量断言更新）。
  - `gl_models`（17s）+ `gl_verify.ps1`（卡池断言 `all=29`→`all=32`）→ **`GL_VERIFY_RESULT pass=221 fail=0`**（其余 gl 场景读旧日志）。
  - `r9_pools_diag`（15s）+ `r9_verify.ps1`（`all=29`→`all=32`）→ **`R9_VERIFY_RESULT pass=47 fail=0`**。
  - `r14_smoke`（17s）、`r14_text`（42s）、`r14_guidance_base`（27s）、`r14_guidance_plus`（21s）、`r14_guidance_pp`（30s）、`r14_guidance_edges`（23s）重跑成功（星之引导改为复用 `PlayedEarlierThisTurn` 的行为回归）；`r14_verify.ps1` → **`R14_VERIFY_RESULT pass=132 fail=0`**（其余 r14 场景读旧日志）。
  - 首次重跑 `r14_text` 在 `card ARTORIA-ROYAL_CADENCE_CARD` 处报 `NullReferenceException`（日志显示 `Added card ... to 'Hand'` 之后立即抛出，属于原版 ScenarioRunner 内置 `card` 命令的偶发失败，与被测卡牌无关）；原样重跑一次成功、0 ERROR，`r14_verify` 132/0。首次运行 `r15_verify.ps1` 报 45 条失败，是校验脚本本身的问题（`piles{...}` 正则被卡牌字段 `kw={}` 的 `}` 提前截断、两处状态索引写错），修正校验脚本后 172/0；场景日志本身全部成功。
  - 未重跑：`nc_verify`（9 场景）、`r7`（24 场景）、`r8`（9 场景）、`r13_counter_*`、`t2/t3/t4/t5/t7/r4_*`、`gl_core`、`r14_cadence/echo/echo_relic/excalibur_*` 等——本轮未改其系统逻辑，沿用历史结果。

## 6.27 3.26 测试记录（2027-01-02）

- 新场景清单与耗时见 `3.26`；全部在隔离实例 `ArtoriaTests\isolated` 运行，`Scenario completed successfully` + `ERROR/Exception lines: 0`（`r15_run_summary.txt` 20/20）。`r14_text` 首次重跑偶发 NRE、原样重跑成功（见 `3.26`）。
- 报告：`r15_verify_report.txt`（172/0）、`txt_audit_report.txt`（112/0）、`gl_verify_report.txt`（221/0）、`r9_verify_report.txt`（47/0）、`r14_verify_report.txt`（132/0）。
- 仓库外测试资产：`r15_*.txt`（20 场景）、`r15_verify.ps1`、`r15_verify_report.txt`、`r15_run_summary.txt`、`r15_rerun_existing_summary.txt`；更新的 `txt_audit.txt`、`txt_audit_verify.ps1`、`gl_verify.ps1`、`r9_verify.ps1`。
- 未改真实游戏存档/真实游戏安装目录；只改 `D:\AI\work\ArtoriaTests\isolated` 测试实例与仓库源码/文档 + `Artoria.dll`；`D:\AI\work\ArtoriaStandalone\...` 未触碰。

## 3.27 龙之炉心三张能量转换牌改名：微燃 / 炽燃 / 炉心过载（2027-01-02）

> 对应用户要求：「将『龙之炉心』卡牌提供的三种转换牌分别改名为『微燃』、『炽燃』、『炉心过载』，然后提交 GitHub」。只改显示名称（title），不改内部 ID / 类名 / 文件名 / 效果 / 数值 / 稀有度 / 描述 / 卡池 / 存档标识。

### 修改

- `src/Cards/EnergyConvertSmallCard.cs`：Localization title `小型转换牌` → `微燃`（能量转换牌 · 小；0 费技能，消耗，Token；消耗 2 点辉光，获得 1 点能量）。
- `src/Cards/EnergyConvertMediumCard.cs`：Localization title `中型转换牌` → `炽燃`（0 费技能，消耗，Token；消耗 9 点辉光，获得 3 点能量）。
- `src/Cards/EnergyConvertLargeCard.cs`：Localization title `大型转换牌` → `炉心过载`（0 费技能，消耗，Token；消耗全部辉光，每消耗 3 点辉光获得 1 点能量，向下取整）。
- `src/Cards/DragonHeartCard.cs`：仅更新注释中的候选牌名称（`微燃 / 炽燃 / 炉心过载`）；候选顺序、卡牌引用、选择逻辑与描述不变。
- 未改：内部模型 ID（`ARTORIA-ENERGY_CONVERT_SMALL_CARD` / `MEDIUM_CARD` / `LARGE_CARD`）、类名、文件名、描述模板、卡图 key、稀有度 Token、0 费、消耗属性、效果数值、卡池、存档标识；也未改「先吃饭吧」的寿司 / 饭团 / 茶泡饭。

### 构建与测试（新构建；隔离实例）

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → 0 错误（仅既有 MSB3539 警告）；`Artoria.dll` 493,568 字节 / SHA-256 `357DB47A12A765871BD1D97972D8396CE6B9CFF80AF39A1E58AB6EC2B10E32AB`。
- 更新并重跑：`gl_models`（17s）、`gl_core`（35s）、`txt_audit`（18s）全部 `Scenario completed successfully` + `ERROR/Exception lines: 0`（`r16_rename_run_summary.txt`）；同步更新 `gl_verify.ps1`（三张卡标题映射、`pickOptions` 选项串、三张卡 `ARTORIA_DESC` 标题断言）与 `txt_audit_verify.ps1`（三张卡 title 期望）。`gl_verify.ps1` → `GL_VERIFY_RESULT pass=221 fail=0`；`txt_audit_verify.ps1` → `TXT_AUDIT_RESULT pass=112 fail=0`。
- 实测确认：`artoria modelinfo` 三张卡 title 分别为 `微燃` / `炽燃` / `炉心过载`；`gl_core` 选牌屏选项为 `[...|微燃|...;...|炽燃|...;...|炉心过载|...]`，`artoria desc` 与 `state` 中标题为新名；三张卡的描述、类型（Skill/Token/0 费/Exhaust）、效果与内部 ID 不变；`gl_models` 中龙之炉心与寿司/饭团/茶泡饭名称、`txt_audit` 其余 32 张卡断言均通过。
- 未重跑：`r15_*`、`r14_*`、`r9_*`、`r13_*`、`nc_*`、`r7_*`、`r8_*`、`gl_smoke`/`gl_newbattle`/`gl_limits`/`gl_zero` 等（本轮未改其逻辑；`gl_verify` 其余场景读旧日志）。

## 6.28 3.27 改名测试记录（2027-01-02）

- 重跑场景：`gl_models`、`gl_core`、`txt_audit`，全部 `Scenario completed successfully` + `ERROR/Exception lines: 0`（`r16_rename_run_summary.txt`）。
- 报告：`gl_verify_report.txt`（221/0）、`txt_audit_report.txt`（112/0）。
- 更新的测试资产：`gl_verify.ps1`、`txt_audit_verify.ps1`；相关 `.log` 为本次重跑新日志。
- 未改真实游戏存档/真实游戏安装目录；只改 `ArtoriaTests\isolated` 测试实例与仓库源码/文档 + `Artoria.dll`。

## 3.28 第三流派三张核心牌：王者威仪 / 骑士王的加护 / 辉光铸王（2027-01-02）

> 对应 `任务要求.md`（《阿尔托莉雅第三流派的三张核心牌》）：只新增三张稀有核心牌与必要的最小自定义 Power，不改「人理的守护者」辉光规则、不改 Excalibur、不影响前两个流派；按任务要求控制 token，不做完整回归与大量自动化测试。

### 修改（仅新增文件）

- **王者威仪**（`src/Cards/RoyalMajestyCard.cs`、`src/Powers/RoyalMajestyPower.cs`；ID `ARTORIA-ROYAL_MAJESTY_CARD`）：能力牌 / 稀有 / 2 费 / `TargetType.Self` / 不消耗；`Threshold` 基础 8。`+` 阈值 -1（7）；`++` 阈值再 -1（6），且 `LevelNote` 与 OnPlay 给出「打出时额外获得 1 点力量」。`RoyalMajestyPower`（Buff、Single、Amount=阈值、`IAddDumbVariablesToPowerDescription` 注入 `{Threshold}`）：`AfterPowerAmountChanged` 仅当 `power is GlowPower && power.Owner == Owner && amount > 0` 时把增量累计到 `_progress`；`while (_progress >= Threshold)` 扣阈值并按倍数 `PowerCmd.Apply<StrengthPower>`（cardSource=null）；消耗辉光的负增量与 `PowerCmd.Remove<GlowPower>` 不影响进度。卡牌 OnPlay：已有同名 Power 时不重复施加、不重置进度；`++` 额外施加 1 点 `StrengthPower`（cardSource=this）。
- **骑士王的加护**（`src/Cards/KnightKingsBlessingCard.cs`、`src/Powers/KnightKingsBlessingPower.cs`；ID `ARTORIA-KNIGHT_KINGS_BLESSING_CARD`）：能力牌 / 稀有 / 1 费 / `TargetType.Self` / 不消耗；`StrengthGain` 基础 1。`+` 费用 -1（0）；`++` StrengthGain +1（2）。`KnightKingsBlessingPower`（Buff、Counter、Amount=每次触发力量值，多张叠加）：`AfterPowerAmountChanged` 对 `power.Owner == Owner && power.Type == PowerType.Buff && amount > 0 && cardSource.Owner == Owner.Player` 的牌记录进 `HashSet<CardModel>`（ReferenceEqualityComparer）；`BeforeCardPlayed` 先移除该牌残留记录；`AfterCardPlayed` 只对本玩家实际打出的牌 `Remove` 成功后触发一次 `PowerCmd.Apply<StrengthPower>(..., (decimal)Amount, ..., cardSource:null)`。复用遗物「人理的守护者」的「按牌记录增益」口径：一张牌多增益只触发一次；格挡/抽牌/能量不是 Power 不计入；敌人/独立效果施加的增益不落到实际打出的牌上。
- **辉光铸王**（`src/Cards/GlowForgeCard.cs`；ID `ARTORIA-GLOW_FORGE_CARD`）：技能牌 / 稀有 / 1 费 / `TargetType.Self` / 不消耗；`Threshold` 基础 12。`+` 阈值 -2（10）；`++` 阈值再 -2（8）。OnPlay 用 `GlowPower.GetAmount(me) / Threshold`（整数除法向下取整）并以 `PowerCmd.Apply<StrengthPower>(..., me, this)` 施加；只读当前辉光，不修改 `GlowPower`；无自定义 Power/持续效果。
- 三张牌均通过 `ArtoriaCard` 基类 `[Pool(typeof(ArtoriaCardPool))]` 自动进入卡池，未加入初始牌组；未改既有卡牌/遗物/机制/数值。

### 构建与静态核对

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → 0 错误（仅既有 MSB3539 警告）；`Artoria.dll` 500,224 字节 / SHA-256 `D83E77A219CB08DB38006B48892F5A319F3ABF03409F7648CC4D8C97D10458E7`。
- 静态核对：UTF-8 读取源码 + `ilspycmd -t` 反编译产物，确认 5 个新类型均存在、中文 title/description 无乱码；费用 2/1/1、稀有度 Rare、类型 Power/Power/Skill、目标 Self；升级分支与 `{LevelNote}`（仅 ++ 显示「打出时，额外获得 1 点力量。」）。
- 未运行 GL Verify、TXT Audit、完整历史回归、长流程场景；未新增测试框架/测试场景（按 `任务要求.md` 第五节控制 token）。

## 6.29 3.28 测试记录（2027-01-02）

- 本轮未做实机场景测试；只做一次 Release 构建（0 错误，仅既有 MSB3539）与源码/产物静态核对（3 张卡 + 2 个 Power 类型、中文文案、费用、稀有度、升级分支）。
- 提交：`de26e11`（feat(round17)：三张核心牌 + 构建产物与文档）+ 随后一条 docs 提交（记录提交号）；已推送到 `origin/main`。

## 3.29 修复王者威仪重复打出的阈值更新（2027-01-02）

> 局部修复 `RoyalMajestyCard` / `RoyalMajestyPower`：重复打出王者威仪时只允许降低当前生效阈值（不能提高），保留累计进度，并在降低后立即结算已达/超过新阈值的进度；不改其他牌与前两个流派。

### 修改

- `src/Powers/RoyalMajestyPower.cs`：
  - 新增 `public async Task<bool> TryLowerThresholdAsync(PlayerChoiceContext choiceContext, int newThreshold)`：`newThreshold >= Threshold` 时直接返回 false（阈值不变/提高都不改、也不重新结算）；否则调用原版 `SetAmount(newThreshold)` 原地更新 Amount，再 `await SettleAsync(choiceContext)`。`SetAmount` 触发 `DisplayAmountChanged` / `InvokePowerModified`，`IAddDumbVariablesToPowerDescription` 注入的 `{Threshold}` 随 Amount 同步刷新；不删除/不重新施加 Power、不触发 `AfterApplied`、`_progress` 保留。
  - 抽取 `private async Task SettleAsync(PlayerChoiceContext choiceContext)`：`while (_progress >= threshold) { _progress -= threshold; gained++; }`，`gained > 0 && Owner != null && Owner.IsAlive` 时 `PowerCmd.Apply<StrengthPower>(choiceContext, Owner, (decimal)gained, Owner, null, false)`（cardSource=null，与原行为一致）。`AfterPowerAmountChanged` 累计 `_progress += (int)amount` 后复用 `SettleAsync`。
- `src/Cards/RoyalMajestyCard.cs`：OnPlay 读取 `threshold` 后取 `me.Powers.OfType<RoyalMajestyPower>().FirstOrDefault()`：已有实例时 `await existing.TryLowerThresholdAsync(choiceContext, threshold)`，否则走原 `PowerCmd.Apply<RoyalMajestyPower>`（首次打出行为不变）。`++` 的「打出时额外获得 1 点力量」仍是独立的 `PowerCmd.Apply<StrengthPower>(..., me, this, false)`，即使当前阈值已为 6 也照常给予；与阈值是否变化无关。
- 其他文件未改。

### 静态核对（按同一条件推演 + 反编译产物）

- 阈值表：8+8→8、8+7→7、8+6→6、7+8→7、7+6→6、6+8→6、6+7→6。
- 进度溢出（新阈值 6）：进度 7 → 力量 +1、余 1；进度 13 → 力量 +2、余 1；进度恰等于阈值时同样结算并余 0。
- 反编译确认：`TryLowerThresholdAsync` 中 `if (newThreshold >= Threshold)` 提前返回、`SetAmount(newThreshold, false)`、`await SettleAsync(choiceContext)`；`SettleAsync` 中 `while (_progress >= threshold)` 扣减并一次性施加 `StrengthPower`（cardSource null）；`AfterApplied` 仅首次施加时 `_progress = 0`。

### 构建与提交

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → 0 错误（仅既有 MSB3539 警告）；`Artoria.dll` 501,248 字节 / SHA-256 `75F6E4C345681244E3BD22BB3578852EFC46B77C82B333B6805DFB6CCEA2E86A`。
- 只做这一次 Release 构建与静态核对；未运行 GL Verify / TXT Audit / 历史回归 / 长流程场景，未新增测试框架。

## 6.30 3.29 测试记录（2027-01-02）

- 本轮仅一次 Release 构建（0 错误，仅既有 MSB3539 警告）与源码/产物静态核对（阈值 7 种组合、进度 7/13 溢出到阈值 6 的结算与余数、++ 额外力量独立结算）。
- 未做实机场景测试、未新增测试场景/验证脚本。
- 提交：`ff4f831`（fix(round18)：王者威仪重复打出阈值更新）+ 随后一条 docs 提交（记录提交号）；已推送 `origin/main`。

## 3.30 第三流派四张力量与增益牌：加冕仪式 / 湖中仙女的加护 / 不列颠的誓约 / 王之宣言（2027-01-02）

> 对应 `任务要求.md`（《第三流派的四张力量与增益牌》）：只新增四张牌，与现有三张核心牌联动；不扩展其他卡牌、不重构已有系统、不改遗物/Excalibur/前两个流派；按任务要求只做一次 Release 构建 + 静态核对。

### 修改（仅新增四个文件）

- **加冕仪式**（`src/Cards/CoronationRiteCard.cs`；ID `ARTORIA-CORONATION_RITE_CARD`）：技能 / 普通 / 1 费 / Self / 不消耗；`PowerVar<StrengthPower>` 基础 2，描述「获得 {StrengthPower:diff()} 点力量。」；`+` 力量 +1（3）；`++` 费用 -1（0，力量保持 3）。OnPlay：`ArtoriaAnim.PlaySpell02` 后 `PowerCmd.Apply<StrengthPower>(choiceContext, me, strength, me, this)`（cardSource=本牌）。
- **湖中仙女的加护**（`src/Cards/LadyOfTheLakeBlessingCard.cs`；ID `ARTORIA-LADY_OF_THE_LAKE_BLESSING_CARD`）：技能 / 罕见 / 1 费 / Self / 不消耗；`PowerVar<DexterityPower>` 基础 1、`PowerVar<ArtifactPower>` 基础 1、`PowerVar<StrengthPower>` 基础 0；描述「获得 {DexterityPower:diff()} 点敏捷和 {ArtifactPower:diff()} 层神器。{LevelNote}」；`LevelNote` 仅 `CurrentUpgradeLevel >= 2` 返回「获得 1 点力量。」。`+` 敏捷 +1（2）；`++` 力量 +1（1）。OnPlay 依次 `PowerCmd.Apply<DexterityPower/ArtifactPower/StrengthPower>(..., me, ..., me, this)`，基础/+ 力量为 0 时跳过不施加。
- **不列颠的誓约**（`src/Cards/OathOfBritainCard.cs`；ID `ARTORIA-OATH_OF_BRITAIN_CARD`）：技能 / 普通 / 1 费 / Self / 不消耗；`BlockVar(7, ValueProp.Move)` + `PowerVar<StrengthPower>(1)`；描述「获得 {StrengthPower:diff()} 点力量和 {Block:diff()} 点格挡。」；`+` 格挡 +3（10）；`++` 力量 +1（2，格挡保持 10）。OnPlay：`PowerCmd.Apply<StrengthPower>(..., me, strength, me, this)`（cardSource=本牌）与 `CreatureCmd.GainBlock(me, DynamicVars.Block, cardPlay, false)` 各自独立调用。
- **王之宣言**（`src/Cards/KingsDeclarationCard.cs`；ID `ARTORIA-KINGS_DECLARATION_CARD`）：攻击 / 罕见 / 1 费 / AnyEnemy / 不消耗；`DamageVar(7, ValueProp.Move)` + `PowerVar<StrengthPower>(1)`；描述「造成 {Damage:diff()} 点伤害，获得 {StrengthPower:diff()} 点力量。」；`+` 伤害 +3（10）；`++` 力量 +1（2，伤害保持 10）。OnPlay：`ArtoriaAnim.PerformAttackAsync` 的 onHit 内先 `DamageCmd.Attack(baseDamage).FromCard(this, cardPlay).WithNoAttackerAnim().Targeting(target).Execute(choiceContext)`，随后 `PowerCmd.Apply<StrengthPower>(..., me, strength, me, this)`（不依赖命中/实际生命伤害，完全格挡也获得力量）。
- 四张牌均 `ArtKey` 复用原版铁甲占位卡图键（inflame / shrug_it_off / second_wind / pommel_strike，均为既有牌已用键）；经 `ArtoriaCard` 基类 `[Pool(typeof(ArtoriaCardPool))]` 自动入卡池（35 → 39 张），未加入初始牌组；未新增/修改 Power、遗物、角色初始牌组或其他卡牌。
- 联动核对：`KnightKingsBlessingPower`（HashSet 按牌去重）与 `ExcaliburRelic.AfterPowerAmountChanged`（StatFor(cardSource).GaveBuff=true）均只认 `amount > 0`、本玩家 Buff Power、cardSource 属于本玩家；四张牌均传 `this` 作 cardSource。格挡不是 Power，不产生额外增益种类；王之宣言伤害的 DealtHp 由 `AfterDamageGiven` 记录（UnblockedDamage > 0），因此实际命中得 2 辉光、完全格挡得 3 辉光。

### 构建与静态核对

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → 0 错误（仅既有 MSB3539）；`Artoria.dll` 507,904 字节 / SHA-256 `B4AB0982E801575AB79023746E056D0D74BFE4111A7E84FDD854F65D37A40541`。
- 静态核对（`ilspycmd -t` 反编译产物 + 原版枚举核对）：类型（Skill=2 / Attack=1）、稀有度（Common=2 / Uncommon=3）、目标（Self=1 / AnyEnemy=2）、费用 1、ValueProp.Move=8；三档数值推演：加冕仪式 2/3/3（++ 费用 0）；湖中仙女的加护 1+1/2+1/2+1+1；不列颠的誓约 1+7/1+10/2+10；王之宣言 7+1/10+1/10+2。
- 按任务要求未运行完整 GL Verify / TXT Audit / 历史回归 / 长流程场景，未新增测试框架/测试脚本，未做数值平衡测试。

## 6.31 3.30 测试记录（2027-01-02）

- 本轮仅一次 Release 构建（0 错误，仅既有 MSB3539 警告）与源码/产物静态核对（四张牌的标题、类型、稀有度、费用、目标、描述、三档数值、原版 API 调用与 cardSource 传递）。
- 未做实机场景测试、未新增测试场景/验证脚本；该轮改动随后与 3.31 一并在 `50e635c`（round19）提交并推送 `origin/main`。

## 3.31 第三流派最后三张卡牌：坚守王座 / 不列颠壁垒 / 王者的决意（2027-01-02）

> 对应 `任务要求.md`（《阿尔托莉雅第三流派最后三张卡牌》）：只实现这三张牌及「坚守王座」必要的自定义 Power `HoldThronePower`，不扩展其他卡牌、不重构已有系统；保留工作区已有一切改动（含 3.29 王者威仪修复与 3.30 四张牌）；按任务要求只做一次 Release 构建 + 静态核对。

### 修改（新增 3 个卡牌类 + 1 个 Power）

- **坚守王座**（`src/Cards/HoldThroneCard.cs`；ID `ARTORIA-HOLD_THRONE_CARD`）：能力牌 / 罕见 / 1 费 / Self / 不消耗；`PowerVar<HoldThronePower>` 基础 3，描述「本场战斗中，每当你打出一张使你获得增益状态的牌，获得 {HoldThronePower:diff()} 点格挡。」；`+` +1（4）；`++` +1（5）。OnPlay：`ArtoriaAnim.PlaySpell02` 后 `PowerCmd.Apply<HoldThronePower>(choiceContext, me, blockGain, me, this)`。
- **HoldThronePower**（`src/Powers/HoldThronePower.cs`；ID `ARTORIA-HOLD_THRONE_POWER`）：Buff / Counter / Amount = 每次触发格挡；`ArtKey = "afterimage_power"`；描述「本场战斗中，每当你打出一张使你获得增益状态的牌，获得 {Amount} 点格挡。」；完全复用 `KnightKingsBlessingPower` 的判定：`private readonly HashSet<CardModel> _buffedCards`（ReferenceEqualityComparer）；`BeforeCardPlayed` 对本玩家牌 `_buffedCards.Remove(cardPlay.Card)`；`AfterPowerAmountChanged` 仅 `Owner?.Player != null && power != null && cardSource != null && amount > 0m && power.Owner == Owner && power.Type == PowerType.Buff && cardSource.Owner == Owner.Player` 时 `_buffedCards.Add(cardSource)`；`AfterCardPlayed` 对本玩家实际打出的牌 `_buffedCards.Remove(cardPlay.Card)` 成功后（且 `Owner.IsAlive`、`Amount > 0`）调用 `CreatureCmd.GainBlock(Owner, (decimal)Amount, ValueProp.Move, null, fast: true)`。重复打出由原版 PowerCmd.Apply 走 Counter/Amount 相加；每次符合条件的出牌获得当前叠加后的 Amount。一张牌多增益只触发一次；非 Power（格挡/抽牌/能量）不触发；敌人/独立效果（cardSource 为 null 或非本玩家牌）不误归因。
- **不列颠壁垒**（`src/Cards/BritainBulwarkCard.cs`；ID `ARTORIA-BRITAIN_BULWARK_CARD`）：技能牌 / 普通 / 1 费 / Self / 不消耗；`BlockVar(7m, ValueProp.Move)`、`StrengthThreshold` 5、`ExtraBlock` 2；描述「获得 {Block:diff()} 点格挡。每拥有 {StrengthThreshold:diff()} 点力量，额外获得 {ExtraBlock:diff()} 点格挡。」；`+` Block +2（7→9）；`++` StrengthThreshold -2（5→3），Block 保持 9。OnPlay：`me.GetPowerAmount<StrengthPower>()` 读取当前力量（原版读取方式，不建持续监听、不创建自定义 Power）；`if (strength > 0 && extraBlock > 0) bonus = (strength / threshold) * extraBlock`（整数除法向下取整，不足阈值或负力量为 0）；`CreatureCmd.GainBlock(me, DynamicVars.Block.BaseValue + bonus, DynamicVars.Block.Props, cardPlay, false)`。核对：基础 10 力量 7+4=11；`+` 10 力量 9+4=13；`++` 9 力量 9+6=15；力量 4 基础 7+0=7。
- **王者的决意**（`src/Cards/KingsResolveCard.cs`；ID `ARTORIA-KINGS_RESOLVE_CARD`）：技能牌 / 罕见 / 1 费 / Self / 不消耗；`Draw` 2、`StrengthThreshold` 5；描述「抽 {Draw:diff()} 张牌。如果当前力量至少为 {StrengthThreshold:diff()} 点，额外抽 1 张牌。」；`+` Draw +1（2→3）；`++` StrengthThreshold -2（5→3），Draw 保持 3。OnPlay：`me.GetPowerAmount<StrengthPower>()` 读取当前力量一次（不建持续效果、不修改力量）；`if (strength >= threshold) draw += 1`；`CardPileCmd.Draw(choiceContext, (decimal)draw, Owner)`（原版抽牌规则）。三档：基础 2/3（力量≥5 额外）；`+` 3/4（力量≥5 额外）；`++` 3/4（力量≥3 额外）。
- 三张牌经 `ArtoriaCard` 基类 `[Pool(typeof(ArtoriaCardPool))]` 自动入卡池（39 → 42 张），未加入初始牌组；未修改既有卡牌/Power/遗物/角色初始牌组/前两流派与 3.29 修复；卡图占位键 barricade / impervious / second_wind（Power afterimage_power），未新增资源。

### 构建与静态核对

- 构建：`dotnet build src\Artoria.csproj -c Release -v q -nologo` → 0 错误（仅既有 MSB3539）；`Artoria.dll` 513,024 字节 / SHA-256 `DBFB1C3B5C3C094EEAD7C90E9B6A62EA05E349CFAF7CE0C2D55E5EE2315D8C18`。
- 静态核对（`ilspycmd -t` 反编译产物）：`HoldThroneCard` base(1, Power=3, Uncommon=3, Self=1)；`HoldThronePower` Type=Buff(1)、StackType=Counter(1)、`_buffedCards` HashSet 引用比较、`GainBlock((decimal)Amount, ValueProp.Move=8, null, true)`；`BritainBulwarkCard` base(1, Skill=2, Common=2, Self=1)、`GetPowerAmount<StrengthPower>()`、`powerAmount > 0 && num2 > 0` → `powerAmount / num * num2`；`KingsResolveCard` base(1, Skill=2, Uncommon=3, Self=1)、`GetPowerAmount<StrengthPower>() >= threshold` → num++、`CardPileCmd.Draw(...)`。
- 按任务要求未运行完整 GL Verify / TXT Audit / 历史回归 / 长流程场景，未新增测试框架/测试脚本。

## 6.32 3.31 测试记录（2027-01-02）

- 本轮仅一次 Release 构建（0 错误，仅既有 MSB3539 警告）与源码/产物静态核对（三张牌的标题、类型、稀有度、费用、目标、描述、三档数值；`HoldThronePower` 的增益判定/重复打出叠加/多增益去重口径；不列颠壁垒三档阈值向下取整；王者的决意三档抽牌条件）。
- 未做实机场景测试、未新增测试场景/验证脚本；已提交 `50e635c`（feat(round19)）+ 随后 docs 提交并推送 `origin/main`。
## 3.32 Excalibur 宝具演出视觉修复：全屏背景 + 旧 Spine NP_actor 舞台 Actor（2027-01-02）

> 对应任务要求《检查并修复阿尔托莉雅模组 Excalibur 宝具演出中的两个视觉问题》。只处理宝具表现层，不改任何卡牌、伤害、辉光、能量及其他战斗机制。

### 根因（对照实验）

- 背景：NobleTheater 旧实现把 DrawRect(1280×720) 的 Node2D 背景挂在 _stage 下，随 _stage.Scale=(-k,k)/Position 镜像缩放；实测逻辑视口固定 1920×1080（ContentScale size 1920×1080 / CanvasItems / Keep / factor 1，1600×900 与 1280×720 真窗口下 windowPx 分别为 1600×900、1280×720），CanvasTransform 与 CanvasLayer.GetFinalTransform 均单位阵，stage Scale=(-1.5,1.5)、Position=(1920,0)。背景依赖舞台变换，在视口变化时会出现固定 1280×720 黑块。
- 人物与特效：np.geom 相机 (X,Y,Z,F) 与旧 Spine 骨架的原始 NP_actor 配套（参考模组 UnityMeshStage：Position=(X,Y)、Scale=(-1,1)*(F/Z)）。新 Atlas（100100，Spine 4.2.40 Unity 转换，战斗立绘之用）单位/原点/姿态不同，又乘 ActorScaleFactor=2.0：5s 时 cam=(-343,2572,0.604,3.091) → 10.24 倍被放到画外；8.5s 人物在右下与光效分离。对照实验（临时环境变量 ARTORIA_NOBLE_LEGACY_ACTOR=1，已删除）：旧 Spine NP_actor 在 0.5/5/8.5/9.1s 与原始特效对齐（站姿 / 特写脸+圣剑 / 举剑法阵 / 9.07s 后网格接管），结论为坐标体系不兼容。

### 修改

- src/Anim/NobleTheater.cs：① 背景改为 _layer 直接子节点 ColorRect（Anchor 0/1 + Offsets 0 铺满视口，MouseFilter=Ignore，FocusMode=None，先于 _stage 加入），不随 _stage 变换、不硬编码分辨率；② Actor 固定用旧 Spine 骨架（SaberSpine.LegacySkeletonDataForStage()）+ 原始 NP_actor（17.5s，SetTrackTime 逐帧对齐 showTime，time<9.0667 可见，之后网格接管），Position=(X,Y)、Scale=(-s,s)、s=F/Z，删除 ActorScaleFactor=2.0 与 ActorClips/Atlas 分支；③ 保留 ApplyFrame（顶点/材质/Z/时间线）、Release/ActiveCount 幂等释放、stage 的 (-k,k) 变换与渲染异常兜底；④ 新增只读 NOBLE-DIAG trace（首帧与 0.5/5/8.5/9.1/12.2s，仅 ARTORIA_ANIM_TRACE=1）。
- src/Anim/SaberSpine.cs：新增 LegacySkeletonDataForStage()（独立加载旧库 saber.spine-json，供宝具舞台）；战斗立绘仍用新 Atlas（_usingAtlas/SkeletonData/Attach 未改）。
- 未改 src/Anim/ArtoriaAnim.cs 及任何卡牌/伤害/辉光/能量/战斗机制。

### 构建

- dotnet build src\Artoria.csproj -c Release -v q -nologo → 0 错误（仅既有 MSB3539）；Artoria.dll 515,584 字节 / SHA-256 144359DC88A91930B21B2980F86887F3A689AA33FC1911FA86A1A6D02FA3F0C2。

## 6.33 3.32 测试记录（2027-01-02）

- 真实窗口 Normal 1600×900（noble_fix_1600，0 ERROR）：winSize=(1600,900)、visSize=(1920,1080)；t=9.116 actorVis=0；NOBLE-HITPOINT reached=True show=12.2 与 onHit 同 ms（+ms=53009）；NOBLE-COMPLETE reachedEnd=True show=17.513；同 ms RELEASED active=0 / RESTORE sabreVisible=1（+1ms）/ END completed=True（+1ms）；结束 noble=False nobleActive=0；截图 noble_fix_1600_real_shots\（05b 全黑铺满+站姿、50b 5s 特写、88 光效、95 网格阶段、after1/2 奖励屏）。
- 真实窗口 Normal 1280×720（noble_fix_1280，0 ERROR）：winSize=(1280,720)；t=9.104 actorVis=0；NOBLE-HITPOINT show=12.209 与 onHit 同 ms（+ms=53439）；NOBLE-COMPLETE show=17.503；RELEASED active=0 / RESTORE sabreVisible=1 / END completed=True；截图 noble_fix_1280_shots\（实际 1280×720 像素）。
- Fast 回归：r8_win_noble_survive（12.24 命中 / 17.507 结束 / 释放 / sabre 恢复 / UI 无残留）、r8_win_noble_kill（12.22 / 17.507 / 释放 / NRewardsScreen / 地图）均 PASS 0 ERROR。
- 中断回归 noble_interrupt（宝具 1.5s 时 trigger Attack/Idle/ArtoriaSpell/ArtoriaSpell02）：被吞，12.2 命中 / 17.51 完成 / 释放 / 恢复，PASS 0 ERROR。
- 渲染异常释放 r9_shop_noble_fault：NOBLE-THEATER-RENDER-FAIL → 同 ms RELEASED active=0 → interrupted=True → RESTORE → END completed=False；之后奖励屏与商店正常，PASS 0 ERROR。
- 说明：run-artoria-scenario.ps1 -Resolution 会被隔离 settings.save 的 window_size 覆盖；真分辨率验证通过备份并改隔离 settings 的 window_size 完成（settings_backup\ 恢复 2560×1361）。一次 1280 运行因 Steam 未运行启动弹窗 Starting run 超时失败，重试通过（环境偶发）。
- 完整报告：D:\AI\work\ArtoriaTests\noble_visual_fix_report.md。暂停/玩家死亡专项未做新场景（相关代码路径未改）。本轮改动已提交 `69075b9`（feat(round20)）+ 随后 docs 提交并推送 `origin/main`。
