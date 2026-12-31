# 阿尔托莉雅（Saber）· 亚瑟王传奇 — 防御反击流 V0.1

《Slay the Spire 2》角色模组交付说明与测试报告。

- 目标游戏版本：**v0.115.0**（Godot + .NET 9，Windows）
- 依赖：**BaseLib 3.4.10+**
- 模组 ID：`Artoria`，版本 `0.1.0`
- 范围：仅实现防御反击流（6 张核心牌 + 2 张起始基础牌 + 1 张宝具牌 + 3 件遗物 + 1 个角色），未实现其他流派，未扩充其他卡牌。

---

## 一、安装与运行

1. 确保游戏为 v0.115.0，且已安装并启用 BaseLib（≥3.4.10）。
2. 将 `Artoria.dll` 与 `Artoria.json` 放入 `<游戏目录>/mods/Artoria/`（本机已部署到 `D:\App\Steam\steamapps\common\Slay the Spire 2\mods\Artoria\`）。
3. 启动游戏，在模组列表中启用 `Artoria`（无需额外 pck 资源，`has_pck=false`）。
4. 角色选择界面选择「阿尔托莉雅」开始游戏。

> 美术为占位：角色模型复用 BaseLib `PlaceholderCharacterModel`（铁甲战士素材），卡图/遗物图标/Power 图标复用原版同名或相近资源。模组不含独立立绘、卡面、音效资源。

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
| `Artoria.dll` | 编译产物（Release，.NET 9，约 65 KB） |
| `Artoria.json` | 模组清单（id、版本、依赖 BaseLib 3.4.10、min_game_version 0.115.0） |
| `Artoria.pdb` | 调试符号（可选，随构建生成） |
| `README.md` | 本文件（交付说明 + 测试报告） |
| `src/` | 全部源码（见下表） |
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
| `Cards/ManaBurstCard.cs` | 魔力放出（技能，1 费，罕见） |
| `Cards/InvisibleAirCard.cs` | 风王结界（能力，1 费，罕见，消耗） |
| `Cards/StrikeAirCard.cs` | 风王铁槌（攻击，1 费，罕见，消耗） |
| `Cards/InstinctCard.cs` | 直感（技能，1 费，罕见） |
| `Cards/ExcaliburCard.cs` | Excalibur 宝具卡（Token 攻击，2 费，保留 + 消耗） |
| `Character/ArtoriaCharacter.cs` | 角色模型：75 起始生命、起始牌组、起始遗物、卡池/遗物池/药水池、中文文案 |
| `Character/ArtoriaCardPool.cs` | 卡池（蓝色，复用原版能量图标路径） |
| `Character/ArtoriaRelicPool.cs` | 遗物池 |
| `Character/ArtoriaPotionPool.cs` | 药水池 |
| `Powers/ArtoriaPower.cs` | 自定义 Power 基类（Buff、图标复用原版 Power 图） |
| `Powers/CounterPower.cs` | 反击核心：每敌每回合 3 次、完全格挡加成、共享计数 |
| `Powers/KingsGuardPower.cs` | 王之守护：伤害分担、经自身格挡、盟友受击反击 |
| `Powers/GlowPower.cs` | 辉光（战斗内 Buff 资源） |
| `Powers/ManaBurstAuraPower.cs` | 魔力放出光环：本回合每次攻击后给临时力量 |
| `Powers/ManaBurstStrengthPower.cs` | 临时力量：持续到敌方回合结束（同时清除对应力量） |
| `Powers/InsightGuardPower.cs` | 直感：登记某敌人本回合要添加的负面牌张数，生成时立即移除 |
| `Relics/ArtoriaRelic.cs` | 遗物基类（自定义图标键） |
| `Relics/ExcaliburRelic.cs` | 固有遗物 Excalibur：战斗开始发牌 + 辉光获取统计 |
| `Relics/AvalonRelic.cs` | 阿瓦隆：格挡保留、复活、篝火恢复 |
| `Relics/FarAvalonRelic.cs` | 遥远的理想城：篝火双锻造选项 |
| `Patches/TestScenarioGatePatch.cs` | 测试辅助：仅在环境变量 `ARTORIA_TEST_SCENARIO=1` 或模组目录存在 `test_scenario.flag` 时放开游戏自带 ScenarioRunner；正常游玩不生效 |
| `Testing/ArtoriaConsoleCmd.cs` | 测试辅助：DebugOnly 控制台命令 `artoria ...`（状态查看、`artoria desc` 卡面描述查看、模拟受击、加同侧盟友等）；正常游玩不触发 |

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

> 说明：原版卡（其他角色或事件给的通用牌）仍遵循原版一次强化上限；「两次强化」只适用于本模组的 `ArtoriaCard` 家族（含 2 张起始基础牌、6 张核心牌、3 张生成/宝具牌）。

> **卡面文案规则（2026-12-31 修正）**：早期版本用 `{TierText}` 在每张卡描述末尾固定附加「强化（+）/（++）」说明，导致未强化卡面也直接写出强化后的效果；同时正文手写的「消耗。」与游戏按 `CanonicalKeywords` 自动追加的关键字提示重复（截图中风王铁槌底部出现两次「消耗」）。现已移除 `TierText` 与手写关键字：
> - 未强化卡面只写基础效果与基础数值；`+`、`++` 卡面由动态变量显示对应等级数值（直感 6→9→9 格挡、迎击 6→9→12 格挡、铁槌 75%→90%→100% 且费用 1→1→0、魔力放出 1→1→2 能量与 1→2→2 临时力量、结界 1→1→2 敏捷与 6→9→9 格挡）。
> - 只有真正存在机制变化的等级才出现对应文字：直感 `++`「对所有敌人分别生效」；王之守护 `++`「可重复打出，继续叠加分担比例」（且 `++` 关键字中不再有「消耗」）；风王结界 `++`「生成的风王铁槌自带一次强化」。这些文本由每张卡按 `CurrentUpgradeLevel` 返回的 `LevelNote` 注入。
> - 「消耗」「保留」等关键字由游戏根据 `CanonicalKeywords` 自动追加（卡面金色显示），不再写进正文。
> - 升级预览（牌组/奖励界面的升级对比、牌组选牌预览等）走原版 `CloneCard` + `UpgradeInternal` + `GetDescriptionForUpgradePreview`：预览卡是下一档模型，因此显示下一档的数值与 `LevelNote`，数值差异为绿色；已满 `++` 的卡不可再预览升级。

### 3.3 六张核心卡牌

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

### 3.4 遗物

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
| 攻击触发 | 原版 `AfterAttack(AttackCommand)`（按一次攻击命令计，多段只一次） |
| 力量/敏捷/神器 | 原版 `StrengthPower`、`DexterityPower`、`ArtifactPower`、`PowerType`/`PowerStackType` |
| 意图识别 | 原版 `monster.NextMove.Intents`、`IntentType`、`Monster.IsPerformingMove` |
| 持久化 | BaseLib `SavedSpireField<TModel,T>`（阿瓦隆冷却）、原版 `CurrentUpgradeLevel`（强化学） |
| 控制台命令 | 游戏原版控制台命令框架（仅 DebugOnly 测试命令） |
| 场景测试 | 游戏自带 `ScenarioRunner` 与 `fight`/`play`/`card`/`upgrade`/`relic`/`energy`/`block` 等脚本命令 |

### 4.2 需要自定义实现的部分

| 自定义 | 原因与说明 |
|---|---|
| `MaxUpgradeLevel=2` + 分等级 `OnUpgrade` + `Title` / `LevelNote` | 原版只有一次强化；通过原生虚成员扩展，不复制卡牌、不改原版牌；卡面只显示当前等级效果，机制变化文本（`LevelNote`）按当前等级注入，数值由原版 `DynamicVars` 自动显示 |
| `CounterPower` | 原版没有「共享每敌每回合 3 次计数 + 完全格挡加成 + 仅敌人攻击触发」的反击机制；普通 `ThornsPower` 的时机、计次、数值规则都不满足需求 |
| `KingsGuardPower` | 原版没有「队友伤害分担 + 转移经自身格挡 + 共享反击上限」机制；用 `ModifyDamageAdditive` + `AfterDamageGiven` 组合实现 |
| `ManaBurstAuraPower`、`ManaBurstStrengthPower` | 原版 `TemporaryStrengthPower`（或等价物）在自身回合结束即清除，不满足「持续到敌方回合结束」；故自写临时力量并在敌方回合结束时移除与扣回 |
| `GlowPower` 与辉光统计逻辑 | 原版没有按卡牌结算的辉光资源与「无伤 / 给予 Buff」加分规则 |
| `InsightGuardPower` | 原版没有「阻止敌人本次行动添加的负面牌」的通用机制；用生成后立即移除并计次的方式实现（见限制） |
| `AvalonRelic` 的复活逻辑 | 原版没有复活遗物；用原生死亡预防链实现；`ReviveReady` 用 `SavedSpireField` 持久化 |
| `FarAvalonSmithOption` | 原版篝火「锻造」固定只升一次；替换同 `OptionId` 的原生选项以复用标题/图标/描述，并连续执行两次原生的选择 + 升级流程 |
| `StrikeArtoria` / `DefendArtoria` | 原版打击/防御属于铁甲战士卡池且上限 1 次强化；为满足「阿尔托莉雅的所有卡牌可强化两次」，新建两张起始基础牌（数值仍为原版打击 6/+3/+3、防御 5/+3/+3） |
| 测试辅助 `TestScenarioGatePatch`、`artoria` 命令 | 仅用于在正式版 exe 上跑游戏自带 ScenarioRunner 做真实引擎内测试；正常游玩不激活（需环境变量或 `test_scenario.flag`），且不改变任何游戏规则 |

---

## 五、编译结果

- 工具链：.NET SDK 9.0.321（`dotnet build -c Release`），目标 `net9.0`；引用游戏目录 `sts2.dll`、`GodotSharp.dll`、`0Harmony.dll` 与 BaseLib 3.4.10 的 `BaseLib.dll`。
- 结果：**已成功生成，0 个错误**。仅 1 个非功能性警告 `MSB3539`（`BaseIntermediateOutputPath` 在 csproj 内设置晚于 MSBuild 使用，只影响中间产物缓存位置，不影响产物）。
- 产物：`Artoria.dll` 65,536 字节（2026-12-31 19:37 最终构建：清理诊断日志代码；风王铁槌 `++` 为 100% 倍率 + 0 费；卡面描述改为按当前强化等级显示，移除 `TierText` 与重复关键字；测试命令增加 `artoria desc`）。已同步部署到游戏 `mods/Artoria/`，部署文件与成品目录 SHA-256 一致（`09F3696EB26FB567…`）。
- 清理确认：`grep Logger.Info` 仅剩 `ModEntry.cs` 的「模组加载」信息；无 `RetaliatePreview`/调试日志残留。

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

### 6.3 需求测试清单对照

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

---

## 八、需要人工进入游戏验证的部分

1. 在角色选择界面能看到并选择「阿尔托莉雅」，以她开始新游戏：起始 75 HP、起始牌组（4 打击、4 防御、迎击、直感各一）与起始遗物 Excalibur；战斗开始手牌中有一张 Excalibur。
2. 角色立绘/卡图/图标/能量 UI 在真实界面中的显示（当前为占位资源），以及卡牌描述文本、`+`/`++` 标题与数值在卡面、牌组、奖励、商店中的显示。
3. 正常篝火：无「遥远的理想城」时锻造仍只有**一次**；持有后锻造可选择两次（同一张牌升到 ++ 或两张牌各升一次），达到 ++ 后不能再选；两次锻造后阿瓦隆复活机会被恢复；双锻造过程中的原生选牌面板操作是否顺畅（取消/确认）。
4. 以阿尔托莉雅存档后退出再读档：已强化的 `+`/`++` 卡牌保持等级与效果；阿瓦隆冷却状态（用掉复活后存档再读）保持。
5. 用阿尔托莉雅完整打几场战斗（普通战斗/精英/Boss）：格挡保留、复活、辉光与宝具、反击与魔放在真实敌人 AI 意图（含 Debuff 意图）下的体验。
6. 若进行多人联机：王之守护对真实队友（同侧玩家）的伤害分担、经自身格挡、反击、共享上限与网络同步；以及队友/宠物等同侧生物场景。
7. 实机中让阿瓦隆「同场复活一次后再死亡」确认正常死亡；以及在冷却中进入下一场战斗确认不可复活、在篝火后确认恢复。

---

## 九、复现测试（可选）

- 测试脚本目录 `D:\AI\work\ArtoriaTests\`：`counter_g.txt`（最终反击回归）、`wind_c.txt`（最终铁槌 ++ 验证）、`manaburst_a.txt`、`wind_a.txt`、`wind_b.txt`、`instinct_a.txt`/`instinct_ctrl.txt`、`cultists_a.txt`、`excalibur_a.txt`/`excalibur_b.txt`、`avalon_a.txt`/`avalon_b.txt`、`guard_a.txt`/`guard_b.txt`、`restsite_a.txt` 等；对应 `*.log` 为实机日志。
- 一次性初始化隔离环境（只需一次；工坊更新 BaseLib/RitsuLib 后重跑以刷新副本；加 `-ResetSettings` 可重置测试设置）：
  `powershell -NoProfile -ExecutionPolicy Bypass -File D:\AI\work\tools\setup-artoria-testenv.ps1`
- 运行方式（默认无窗口 `--headless`；会同步成品 DLL/JSON 到隔离实例自己的 mods；不需要 `test_scenario.flag`，也不需要退出你正在玩的游戏）：
  `powershell -NoProfile -ExecutionPolicy Bypass -File D:\AI\work\tools\run-artoria-scenario.ps1 -Name counter_g`
- 可选开关：`-Windowed` 用 800×450 小窗口运行；`-NoSync` 不覆盖隔离实例的 Artoria.dll（默认从成品目录同步）；`-TimeoutSec` 调整超时（默认 200 秒）。脚本只结束自己启动的测试 PID。
- 隔离实例位置：`D:\AI\work\ArtoriaTests\isolated\`（`game\` 是硬链接/junction + 独立 mods；`userdata\` 是私有 APPDATA/LOCALAPPDATA）。删除整个 `isolated` 后重跑 setup 即可重建。
- 应急工具：`D:\AI\work\tools\steam-cloud-restore\`（`RestoreCloud.exe <本地存档> 'modded/profile1/saves/progress.save'`，用 Steamworks 把真实本地存档回写云端并回读校验；正常测试不会用到）。
- 测试脚本与调试命令不随模组正常游玩激活；交付的游戏目录保持你原来的设置且不含 `test_scenario.flag`。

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
