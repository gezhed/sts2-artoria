# 阿尔托莉雅（Saber）模组 · 任务汇报

> 《Slay the Spire 2》v0.115.0（Godot + C#/.NET 9）角色模组，模组 ID `Artoria`，依赖 BaseLib 3.4.10+。
>
> **本文件从本次起作为「每次完成任务后的汇报」**：只保留项目简介、最近一次任务汇报、以及往期任务索引。
> 历次任务的完整实现说明与实机测试记录已迁移到 **[CHANGELOG.md](CHANGELOG.md)**（原 README 全文作为更新日志，不再丢弃历史）。
> 以后每完成一次任务，先更新下方「最近一次任务汇报」，把上一期汇报移入「往期任务汇报索引」，完整细节追加到 CHANGELOG。

---

## 最近一次任务汇报：高速多动流三张核心卡牌（星之加护 / 疾风架势 / 王之恩赐）（2027-01-02）

**任务**：按 `D:\AI\work\任务要求.md` 实现阿尔托莉雅高速多动流的三张核心卡牌。**只实现这三张牌，不提前实现辉光转化、辉光引导等其它高速多动流卡牌，不修改现有防御反击流的玩法（反击阶段/反击队列/反击伤害零改动），不永久修改牌组数据。** 完整实现说明与实测记录见 [CHANGELOG.md `## 3.18` / `## 6.19`](CHANGELOG.md)。

### 一、修改了哪些文件

- 新增（5 个源码文件）：
  - `src/Cards/StarBlessingCard.cs` — 星之加护（能力牌）
  - `src/Powers/StarBlessingPower.cs` — 星之加护 Power（战斗内全局减费 + 给打出的牌施加原版魂缚 + 结算位置改消耗堆 + 下回合抽牌前回收）
  - `src/Cards/GaleStanceCard.cs` — 疾风架势（技能牌）
  - `src/Powers/GaleStancePower.cs` — 疾风架势 Power（本回合每打出一张后续牌获得格挡，回合结束移除）
  - `src/Cards/KingsGraceCard.cs` — 王之恩赐（技能牌，带消耗）
- 修改（1 个，仅 DebugOnly 调试输出/测试命令，不影响游戏逻辑）：
  - `src/Testing/ArtoriaConsoleCmd.cs` — `artoria state` 的牌堆输出每张牌追加 `aff=…|costsX=…|base=…|canonical=…`、状态行追加 Run 永久牌组 `deck=[…]`；`DumpPowers` 追加 `StarBlessingPower{marked=n}` / `GaleStancePower{pending=n}`；`artoria texts` 列出两个新 Power；新增 `artoria chains [apply <n>|clear|state]`（隔离测试用，模拟原版魂缚锁链施加到玩家）。
- 重新构建 `Artoria.dll`。**未改**游戏本体、BaseLib、现有卡牌/遗物/Power、反击逻辑、圣杯试炼逻辑；没有新增图片/音频资源（卡图与 Power 图标暂复用原版铁甲战士占位：星之加护 `demon_form` / `demon_form_power`、疾风架势 `impervious` / `afterimage_power`、王之恩赐 `second_wind`）。

### 二、三张牌的实际实现方式

三张牌都继承模组 `ArtoriaCard`（可强化两次：标题 `名称` / `名称+` / `名称++`；`CanonicalVars` + `{X:diff()}` 描述随等级变化；`OnUpgrade` 按 `CurrentUpgradeLevel` 分支）。

#### 1. 星之加护 `ARTORIA-STAR_BLESSING_CARD`

- 能力牌 `CardType.Power`、稀有 `CardRarity.Rare`、目标自己、不消耗。
- 费用：**3** 费；`+` **2** 费；`++` **1** 费（`EnergyCost.UpgradeBy(-1)` 每级 -1）。任务只写了基础 3 费、未指定强化；按模组两次强化规则只做能力牌常见的降费，不改机制。
- **费用降低 1（最低 0）**：`StarBlessingPower` 覆写原版全局费用修正钩子 `TryModifyEnergyCostInCombat`：仅本玩家拥有的牌且 `!card.EnergyCost.CostsX && originalCost > 0` → `modifiedCost = max(0, originalCost - 1)`。不写卡牌 `_base`/`Canonical`/升级/Run 牌组。
  - X 费牌：原版 `CardEnergyCost.GetWithModifiers` 对 `CostsX` 直接返回，不经过此钩子 → 不受影响（如 `WHIRLWIND` 保持 X）。
  - 0 费牌：`originalCost <= 0` 不减 → 保持 0，不会负。
  - 升级降费牌 / 其它费用修正：先由卡牌自身的升级/本地修正得到当前费用，再经本钩子 -1；原版 `TryModifyEnergyCostInCombatLate`（如 `CorruptionPower` 把技能设为 0）在之后生效；最后原版 `Math.Max(0, num)` 再钳 0。只在本场战斗存在该 Power 时生效，战斗结束恢复。
- **每打出一张牌，该牌获得魂缚**：`StarBlessingPower.AfterCardPlayed`，仅 `cardPlay.Card.Owner == Owner.Player`（本玩家实际打出的牌）；调用原版 `CardCmd.Afflict<Bound>(card, 1m)`（**原版魂缚 = `Bound` Affliction**，Amount=1，不叠加）。未打出的手牌/抽牌堆/弃牌堆不接触。已有 Bound（例如原版魂缚锁链先给的）不重复施加；`IsDupe` 复制牌不处理。
  - 原版「魂缚（BOUND）」的行为：只有玩家身上有原版 `ChainsOfBindingPower`（魂缚锁链，由 Queen 等怪物施加）时才有「每回合只能打出 1 张魂缚牌」和「玩家回合结束时清除所有 Bound」；没有该 Power 时 Bound 只是留在牌上的标记、会跨回合保留 → 可以承担下一回合的识别标记。原版规则未改。
- **临时消耗（进入消耗堆）**：`StarBlessingPower.ModifyCardPlayResultLocation`（原版 `CorruptionPower`/`FeralPower` 同款钩子）：仅把本玩家打出的、原版结果位置为 `PileType.Discard` 的、非 `CardType.Power`、非 `IsDupe`、且没有其它 Affliction 的牌改为 `PileType.Exhaust`。原本自带 `Exhaust` 的牌保持 Exhaust；能力牌/复制牌原版结果 None 保持；被其它效果送回手牌等的保持。
- **回收（下一回合抽牌前）**：`StarBlessingPower.BeforeHandDraw(player, choiceContext, combatState)`（在 `CombatManager.SetupPlayerTurn` 内、`CardPileCmd.Draw` 之前；`AfterSideTurnStart` 在抽牌之后，不能用）：对本玩家的 `ExhaustPile.Cards` 中 `Affliction is Bound || _boundCards.Contains(card)` 的牌快照，**倒序**逐张 `CardPileCmd.Add(card, PileType.Draw, CardPilePosition.Top)` → 消耗堆中先进入（Cards[0]）的牌最终位于抽牌堆最顶，下一次抽牌优先抽到；随后对仍有 Bound 的牌 `CardCmd.ClearAffliction(card)` 移除魂缚，并从辅助标记移除。原本自带消耗的牌同样回收（自带 `Exhaust` 关键词保留，只移除 Bound）；只处理仍在消耗堆的牌，不丢失/不重复。
- **辅助标记 `_boundCards`**：记录由本 Power 成功施加过魂缚（或原版锁链先给了 Bound）的非 Power 牌引用。若玩家有原版魂缚锁链：原版在玩家回合结束清掉 Bound → 下一回合仍凭 `_boundCards` 识别并把牌收回（已用 `artoria chains apply 1` 实测 `nc_chains`）；不改锁链/魂缚原版玩法。
- **不叠加**：`PowerStackType.Single`，卡牌 `OnPlay` 若已有 `StarBlessingPower` 不再施加（第二张星之加护不叠加减费）。
- 卡面：title `星之加护`；description `本场战斗中，你的卡牌费用降低 1 点（最低为 0）。\n每当你打出一张牌，使其获得[gold]魂缚[/gold]。在你的下个回合开始时，将消耗堆中所有带有魂缚的牌放回抽牌堆顶，然后移除这些牌的魂缚。`（本卡不消耗；`+`/`++` 仅降费，文案不变）。

#### 2. 疾风架势 `ARTORIA-GALE_STANCE_CARD`

- 技能牌 `CardType.Skill`、罕见 `CardRarity.Uncommon`（任务未指定稀有度；与同模组「反击架势」及原版同类「余像」同为 Uncommon）、目标自己、不消耗、费用 1（+ / ++ 仍 1）。
- 每张后续牌获得格挡：基础 **2**；`+` **3**；`++` **3**（任务只指定强化后 3 点；`++` 保持 3，未擅自加其它效果）。
- `GaleStancePower`（`PowerType.Buff`、`PowerStackType.Counter`）参考原版 `AfterimagePower`（余像）写法：
  - `BeforeCardPlayed(CardPlay)`：仅 `cardPlay.Card.Owner.Creature == Owner`（本玩家实际打出的牌）→ `_pendingAmounts[cardPlay.Card] = Amount`（记录这张牌开始打出时的层数；索引器写入，重放同一张牌也不抛异常）。
  - `AfterCardPlayed`：仅本玩家的牌 → `_pendingAmounts.Remove(cardPlay.Card, out int value)` 成功且 `value > 0` → `CreatureCmd.GainBlock(Owner, value, ValueProp.Move, null, fast: true)`。
  - **自身不触发自身效果**：疾风架势在自身 `OnPlay` 里才 `PowerCmd.Apply<GaleStancePower>`；它自己的 `BeforeCardPlayed` 执行时该 Power 还不存在，`_pendingAmounts` 里没有这张牌 → 不触发。只统计打出这张牌之后的其他牌。
  - **只统计玩家出牌**：敌人行动/敌人攻击/遗物或能力的直接效果/其它非出牌行为都不会触发（不进 `BeforeCardPlayed`/`AfterCardPlayed`；且检查 `Owner.Player` 与牌的主人）。
  - **本回合结束失效**：`AfterSideTurnEnd(choiceContext, side, participants)` 且 `side == CombatSide.Player` → `_pendingAmounts.Clear(); await PowerCmd.Remove(this)`。下一玩家回合/敌方回合不再有本 Power。
  - **无触发次数上限**；**正常格挡机制**：`ValueProp.Move` → 原版 `DexterityPower`/`FrailPower` 等正常修正（已实测敏捷 +1 时 2 点变 3 点）；按原版规则在回合开始清空格挡。
  - **多次打出叠加**：`Counter` 累加 Amount（与原版余像一致）；每张牌按它「开始打出时」记录的 Amount 结算，不追溯。第二张疾风架势是「第一张之后打出的其他牌」，会得到第一层给的格挡，然后自身层数叠加上去。
- 卡面：title `疾风架势`；description `本回合中，每当你打出另一张牌，获得 {BlockPerPlay:diff()} 点格挡。`（基础 2，+ / ++ 3）；Power 描述 `本回合中，每当你打出另一张牌，获得 {Amount} 点格挡。`

#### 3. 王之恩赐 `ARTORIA-KINGS_GRACE_CARD`

- 技能牌 `CardType.Skill`、稀有 `CardRarity.Rare`、目标自己；`CanonicalKeywords => { CardKeyword.Exhaust }`（带消耗，卡面自动追加 `[gold]消耗[/gold]`）。
- 费用：**2** 费；`+` **1** 费（`EnergyCost.UpgradeBy(-1)`）；`++` **1** 费（任务只指定强化后降为 1；++ 保持 1 费与消耗，未新增其它效果）。
- `OnPlay`（同步，**参考并照原版「神化」`Apotheosis` 的写法**）：
  `foreach (CardModel allCard in Owner.PlayerCombatState.AllCards) { if (allCard != this && allCard.IsUpgradable) CardCmd.Upgrade(allCard); }`
  - 覆盖当时战斗内的五个牌堆：手牌、抽牌堆、弃牌堆、消耗堆、出牌堆（`AllCards`）；包含已在消耗堆里的牌；排除正在打出的自己（`allCard != this`）。
  - **只强化打出时已经存在的牌**：一次性遍历，没有持续监听；之后新加入手牌或由其它牌生成的新牌保持 0 级（已实测：风王铁槌打出后生成的第二张风王结界为 `lvl=0`，而之前已存在的第一张为 `lvl=1`）。
  - **已有强化遵循原版**：`CardCmd.Upgrade` 内部再次检查 `IsUpgradable`：原版牌（`MaxUpgradeLevel=1`）已 `+` 的自动跳过；模组牌（`MaxUpgradeLevel=2`）`+` → `++`；满级跳过，不会超限（已实测连打两张王之恩赐：原版 `STRIKE/BASH` 保持 `lvl=1`，模组 `风王铁槌/风王结界/王之恩赐` 正常 `+1` 级）。
  - **仅本场战斗有效**：升级的是 `PlayerCombatState` 的战斗牌副本，不写 `Player.Deck`/`RunState` 永久牌组；`PlayerCombatState.AfterCombatEnd` 清空战斗牌堆后，下一场战斗从 Run 牌组重新克隆出 0 级牌（已实测：战斗内 `artoria state` 的 `deck=[…]` 全程 `lvl=0`；结束后 `fight SLIMES_WEAK` 新战斗手牌/抽牌堆全部 `lvl=0`）。
  - **费用叠加**：升级可能改基础费用（如原版 `Apotheosis` 2→1、`BODY_SLAM` 1→0；模组风王铁槌 ++ 才 1→0），再由星之加护全局 -1、最后原版钳 0；X 费牌升级后仍 `CostsX` 不被减费（均已实测，见测试结果）。
- 卡面：title `王之恩赐`；description `强化当前战斗中所有已存在的卡牌，持续至本场战斗结束。`；`+`/`++` 标题自动为 `王之恩赐+` / `王之恩赐++`，都保持消耗。

### 三、存在的无法覆盖 / 未覆盖特殊情况

1. **强化档位**：模组所有卡可强化两次，任务只给了部分档位。本轮取舍：星之加护 `+` 2 费 / `++` 1 费；疾风架势 `++` 保持 3 点格挡；王之恩赐 `++` 保持 1 费与消耗。没有自造其它 `++` 效果；若需要不同 `++` 设计需另行指定。
2. **原版「一张牌只能有一个 Affliction」**：若打出的牌已有其它 Affliction（非 Bound，如原版缠身/污染等），`CardCmd.Afflict<Bound>` 不生效 → 该牌不获得魂缚、保持原版结算位置（不被改为消耗堆）→ 不会被星之加护回收。这是原版限制，没有引入第二套标记去绕过（避免破坏原版 Affliction 互斥规则）。
3. **能力牌与复制牌不回收**：原版 `GetResultLocationForCardPlay` 对 `CardType.Power`、`IsDupe` 返回 `PileType.None`（打出后移出战斗、不进任何牌堆）。它们不在消耗堆，回收只扫消耗堆 → 不回收；星之加护/风王结界等能力牌与双发复制牌保持原版规则。第二张星之加护同样不被回收，也不会叠加。
4. **其它改变结算位置的效果**：如 `FeralPower` 把牌送回手牌时，本 Power 只在 `location.pileType == PileType.Discard` 时才改成消耗堆；其它位置保持（这类牌不回消耗堆、不回收；仍按效果获得 Bound 留在它原本去的牌堆）。
5. **原版魂缚锁链（`ChainsOfBindingPower`）在场**：玩家回合结束原版清除所有 Bound → 下回合回收靠辅助标记 `_boundCards` 完成（`nc_chains` 实测）。回收后正常抽牌时，原版锁链会按它自己的规则给抽到的前 Amount 张牌重新施加 Bound 并限制每回合只能打出 1 张带 Bound 的牌——这是原版玩法，本轮未改。若希望星之加护压制/抵消魂缚锁链，需要另行明确。
6. **叠加语义**：星之加护不叠加（`Single`，重复打出第二张不生效、不叠减费）；疾风架势多次打出叠加每张格挡值（`Counter`，同原版余像）；王之恩赐重复打出会让仍可升级的牌再升一级（原版牌满级跳过）。任务未明确这些叠加规则，本轮采用与模组/原版最一致的做法，已在 CHANGELOG 3.18.6 写明。
7. **未实现其它高速多动流组件**：辉光转化、辉光引导等其它牌按任务不实现；未触碰反击阶段/反击队列/反击伤害/既有卡牌数值/圣杯试炼；多人联机未支持/未测试。
8. **卡图/图标占位**：没有新画卡图/Power 图标，沿用原版铁甲战士占位（见第一节）；卡面中文描述由 `Localization` 注入。

### 四、构建结果

- 命令：`D:\AI\work\tools\dotnet-sdk9\dotnet.exe build "D:\AI\work\Artoria mod\Artoria\src\Artoria.csproj" -c Release -v q -nologo`（DOTNET_CLI_HOME / NUGET_PACKAGES / TEMP / TMP / APPDATA / DOTNET_ROOT 按交接文档指向 `D:\AI\work\tools\...`）。
- 结果：**0 错误**，仅既有 `MSB3539` 警告（1 个警告）。
- 产物：`Artoria.dll` **428,544 字节**，SHA-256 `C63AE4652C884B9BA0EA0F5288CD8A94BEA65AA124D933E26D91F41145D369DA`。
- 部署：仅隔离测试实例 `D:\AI\work\ArtoriaTests\isolated\game\mods\Artoria`（`run-artoria-scenario.ps1` 自动同步）；**未动** `ArtoriaStandalone` 与真实游戏 `D:\App\Steam\steamapps\common\Slay the Spire 2\mods\Artoria`，未碰真实 settings/存档。

### 五、测试结果（三张新卡，headless ScenarioRunner 真实引擎内）

新增 9 个场景（`D:\AI\work\ArtoriaTests\nc_*.txt`），全部 `Scenario completed successfully` + `ERROR/Exception lines: 0`（`nc_run_summary.txt`，`NC_RUN_START 2027-01-02 04:52:32` → `NC_RUN_END 2027-01-02 04:58:25`）；自动断言脚本 `nc_verify.ps1`：**`NC_VERIFY_RESULT pass=179 fail=0`**（`nc_verify_report.txt`）。每个场景保留 `nc_*.log` 与 `nc_*.godot.log`。

- **星之加护**（`nc_star_blessing` 55s、`nc_chains` 29s、`nc_combo` 32s、`nc_smoke` 35s）：
  - 费用：打出基础星之加护（3 费）后，手牌 STRIKE 1→0、BASH 2→1、DEFEND 1→0（`base` 仍 1/2/1）；抽牌堆/弃牌堆的牌同样减费；星之加护 `+` 基础 2 费（折扣后 cost 1）、`++` 基础 1 费（折扣后 cost 0）；`WHIRLWIND`（X 费）`costsX=True` 保持不变；`MANA_BURST`（0 费）保持 0；`APOTHEOSIS`（2 费）→1；`BODY_SLAM`（1 费）→0；全程无负费用。Run 牌组 `deck` 全程 `lvl=0`、原始费用。
  - 魂缚与消耗：星之加护之前打出的 STRIKE 留在弃牌堆 `aff=-`；之后打出的 STRIKE（普攻）、DEFEND（技能）、MANA_BURST（0 费）、STRIKE_AIR（自带 Exhaust）全部进入消耗堆且 `aff=BOUND:1`，`marked=4`；未打出的手牌/抽牌堆/弃牌堆/生成的风王结界（`lvl=0`）全部 `aff=-`。
  - 回收：回合结束→下一回合（`wait turn-started`）`exhaust=[]`、`marked=0`、`aff` 全部清除、`energy=3`、block=0；回收后的手牌前 4 张顺序正是消耗堆进入顺序 `STRIKE_IRONCLAD → DEFEND_IRONCLAD → MANA_BURST_CARD → STRIKE_AIR_CARD`（都在抽牌堆顶、被正常抽 5 全部抽到），第 5 张是旧抽牌堆顶 `DEFEND`；回收后 STRIKE_AIR 仍带 `kw={Exhaust}`、基础费用仍 1（折扣仍生效 cost 0）；旧弃牌堆的 STRIKE 留在原地（未被回收）；第二回合再打 STRIKE 再次得 Bound 进消耗堆、再下一回合再次回收；星之加护 Power 跨回合持续生效。
  - 原版魂缚锁链在场（`nc_chains`）：`CHAINS_OF_BINDING_POWER:1` 时，回合结束原版清掉 Bound，但下回合 `exhaust` 仍清空（牌已被辅助标记回收回手牌顶）、`marked=0`；回收后抽到的第一张被原版锁链重新施加 `aff=BOUND:1`（原版玩法保留）。
- **疾风架势**（`nc_gale_base` 35s、`nc_gale_upgraded` 35s、`nc_gale_pp` 34s、`nc_gale_overlap` 41s）：
  - 基础：卡面 2 点；打出后 `ARTORIA-GALE_STANCE_POWER:2`，block=0（自身不触发）；打 STRIKE → block 2；打 DEFEND（5 格挡）→ 9（+2 架势 +5）；打 BASH → 11；敌人攻击 1 点 → block 10（只扣 1，不触发）；回合结束→下回合 `powers=[]`、block 0。
  - 强化：`+` 卡面 3 点 → Power:3，block 0→3→6→14（+5 DEFEND）→ 回合结束清除；`++` 仍 3 点，block 0→3→6→清除。
  - 叠加与敏捷：一回合两张基础 → Power 2→4，第二张打出后 block 2（第一层给的），再打 STRIKE block 6（+4）；回合结束清除。下回合风王结界给 `DEXTERITY_POWER:1` + 6 格挡后，疾风架势自身不触发（block 仍 6），再打 STRIKE → block 9（2+1 敏捷=3，证明 `ValueProp.Move` 正常吃格挡修正）。
- **王之恩赐**（`nc_kings_grace` 58s、`nc_combo` 32s）：
  - 打出前布局：手牌 2 张、抽牌堆 6 张（含生成的风王结界 `lvl=0`）、弃牌堆 3 张、消耗堆 1 张（风王铁槌 `lvl=0`）；王之恩赐卡面 `lvl=0 rarity=Rare kw={Exhaust} cost=2/base=2`。
  - 打出（2 费 19→17）后：手牌/抽牌堆/弃牌堆/消耗堆里当时存在的牌**全部 `lvl=1`**（含消耗堆里的风王铁槌、之前生成的风王结界）；王之恩赐自身 `lvl=0`（排除自身）、进消耗堆带 `kw={Exhaust}`；Run `deck` 全程 `lvl=0`。
  - 后续新牌：王之恩赐之后新加的 `STRIKE_AIR_CARD` 为 `lvl=0`；它打出后生成的新风王结界 `lvl=0`，而旧的（王之恩赐前已存在）仍是 `lvl=1`。
  - 重复强化：第二张王之恩赐打出后，原版 `STRIKE/BASH` 保持 `lvl=1`（满级跳过），模组 `STRIKE_AIR` `lvl=1→2`（++ 后 `cost=0`）、旧风王结界 `1→2`、新风王结界 `0→1`、之前消耗堆里的王之恩赐 `0→1`；无异常。
  - 强化档：王之恩赐 `+` = `lvl=1 base=1 cost=1 kw={Exhaust}`；`++` = `lvl=2 base=1 cost=1 kw={Exhaust}`。
  - 战斗结束恢复：杀光敌人后战斗内五堆清空；`fight SLIMES_WEAK` 新战斗手牌 5 张与抽牌堆全部 `lvl=0`、`powers=[]`。
  - 与星之加护叠加（`nc_combo`）：星之加护生效后 `WHIRLWIND costsX=True cost=0/base=0`、`MANA_BURST 0`、`APOTHEOSIS 2→1`、`BODY_SLAM 1→0`、`STRIKE 1→0`、`BASH 2→1`；打出王之恩赐（2→1 费 20→19）后：STRIKE `lvl=1 cost=0/base=1`、BASH `lvl=1 cost=1/base=2`、WHIRLWIND `lvl=1 costsX=True base=0`、APOTHEOSIS `lvl=1 cost=0/base=1`（升级 2→1 再 -1）、BODY_SLAM `lvl=1 cost=0/base=0`（升级 1→0 再 -1 → 0，不出现负数）、MANA_BURST `lvl=1 cost=0/base=0`；抽牌堆全部 `lvl=1`；王之恩赐自身 `lvl=0 cost=1/base=2 aff=BOUND:1`（排除自身、因星之加护得魂缚）；`+` 版王之恩赐 `lvl=1 base=1 cost=0`、`++` 版 `lvl=2 base=1 cost=0 kw={Exhaust}`；全程无 `cost=-数字`；Run `deck` 全 `lvl=0`。

详细逐状态数值表见 [CHANGELOG.md `## 6.19`](CHANGELOG.md)。

### 六、现有自动化测试（回归）结果

本轮最终构建（428,544 字节 / `C63AE465…`）上复跑既有回归，全部通过（`run_r7_all.ps1` 与 `run_r8_all.ps1` 原脚本未改）：
- **r7 headless 回归 24/24 场景 PASS**（`Scenario completed successfully` + `ERROR/Exception lines: 0`；`r7_rerun_summary.txt`：`R7_RERUN_START 2027-01-02 04:59:30` → 结束；场景：`r7_smoke`、`r7_save_probe`、`r7_save_load`、`r7_heal_r1`、`r7_end_r1`、`r7_end_r3`、`r7_lines`、`r7_avalon_noenergy_fail`、`r7_avalon_priority`、`r7_fail_r1_streak`、`r7_fail_r2`、`r7_fail_r3`、`r7_fail_r4`、`r7_fail_r6`、`r7_rollback_multi`、`r7_samecard_fail`、`r7_gold_spend_fail`、`r7_relic_existing_fail`、`r7_streak_roundtrip`、`r7_recover_cardpick`、`r7_recover_decision`、`r7_recover_rollback`、`r7_recover_partial`、`r7_full6`）；`r7_verify.ps1` → **`R7_VERIFY_RESULT pass=324 fail=0`**（`r7_verify_report_rerun.txt`）。
- **r8 真实窗口回归 9/9 场景 PASS**（8 个 `-Windowed -Resolution 1600x900 -FastMode Fast` 场景 + headless `r8_trial_relic_fault`；`r8_run_summary.txt`：`R8_RUN_START 2027-01-02 05:21:48`）；`r8_verify.ps1` → **`R8_VERIFY_RESULT pass=114 fail=0`**（`r8_verify_report.txt`；31 张窗口截图归档 `r8_shots\`）。
- 说明：r7/r8 是上一轮（黑屏专项修复）的回归基线，本轮未改其场景/断言脚本；本轮对 `ArtoriaConsoleCmd.cs` 只做 DebugOnly 输出追加字段（不删旧字段），并新增卡牌/Power，回归证明未破坏既有机制与既有测试。**新卡本身没有窗口/真实 UI 截图测试**（仅 headless 场景 + `artoria state` 日志断言，见第七节人工验收）。

### 七、仍需人工实机验收的内容

自动测试是 headless ScenarioRunner 真实引擎内的加卡/升级/出牌/真实回合流转与 `artoria state` 日志断言（固定铁甲战士开局 + 直接加卡，不等价于以阿尔托莉雅开新档真实游玩）。仍需真实游戏里人工确认：
1. **UI 与操作**：阿尔托莉雅真实牌组/奖励/商店中三张新卡的卡面（名称、费用、描述换行、`+`/`++` 预览绿色数值）；打牌动画（星之加护/王之恩赐 `spell02`、疾风架势 `spell`）与真实鼠标点击/拖拽。
2. **魂缚显示**：打出的牌在消耗堆中卡面是否按原版显示「魂缚」标签/叠层（`Bound` 的 `extraCardText`）；下回合回收后魂缚消失、牌出现在抽牌堆顶/被优先抽到；消耗堆整理界面与实际抽牌顺序的观感。
3. **王之恩赐视觉**：打出后战斗内不同牌堆（手牌/抽牌堆/弃牌堆/消耗堆）的卡牌等级/数值/描述是否即时刷新；新生成的牌未强化在 UI 上可辨；战斗前后 Run 牌组界面无永久变化。
4. **原版魂缚锁链真实交互**：真实 Queen 等敌人施加魂缚锁链时，星之加护的回收与辅助标记表现、每回合 1 张限制是否按原版出现。
5. **叠加/费用**：X 费牌在星之加护下的真实费用显示（应仍为 X）、0 费牌不变负、与其它遗物/能力（如 Corruption 类）叠加的 UI 显示。
6. **其它**：多人联机（未支持）；与全部已装模组共存；真实窗口截图（本轮没有任何窗口截图）。

### 八、交付物与复现

- 源码：新增 `src/Cards/StarBlessingCard.cs`、`src/Powers/StarBlessingPower.cs`、`src/Cards/GaleStanceCard.cs`、`src/Powers/GaleStancePower.cs`、`src/Cards/KingsGraceCard.cs`；修改 `src/Testing/ArtoriaConsoleCmd.cs`（DebugOnly）；重新构建 `Artoria.dll`。
- 文档：本 README（任务汇报）；`CHANGELOG.md` 追加 `## 3.18`（实现）与 `## 6.19`（测试记录）；`D:\AI\work\交接文档.md` 追加本轮（第九轮）记录。
- 测试资产（仓库外 `D:\AI\work\ArtoriaTests`）：`nc_smoke.txt`、`nc_star_blessing.txt`、`nc_kings_grace.txt`、`nc_gale_base.txt`、`nc_gale_upgraded.txt`、`nc_gale_pp.txt`、`nc_gale_overlap.txt`、`nc_combo.txt`、`nc_chains.txt`；各 `nc_*.log` / `nc_*.godot.log`；`nc_verify.ps1`（UTF-8 BOM）、`nc_verify_report.txt`（179 PASS / 0 FAIL）、`nc_run_summary.txt`（9/9 PASS）。
- 复现：
  - 构建：`D:\AI\work\tools\dotnet-sdk9\dotnet.exe build "D:\AI\work\Artoria mod\Artoria\src\Artoria.csproj" -c Release -v q -nologo`（环境变量按交接文档 2.4 节）。
  - 单场景：`powershell -NoProfile -ExecutionPolicy Bypass -File D:\AI\work\tools\run-artoria-scenario.ps1 -Name nc_star_blessing -TimeoutSec 300`（其余 `nc_*` 同理）。
  - 新卡断言：`powershell -NoProfile -ExecutionPolicy Bypass -File D:\AI\work\ArtoriaTests\nc_verify.ps1`（输出 `NC_VERIFY_RESULT pass=179 fail=0`）。
  - 现有回归：`powershell -NoProfile -ExecutionPolicy Bypass -File D:\AI\work\ArtoriaTests\run_r7_all.ps1`；`powershell -NoProfile -ExecutionPolicy Bypass -File D:\AI\work\ArtoriaTests\run_r8_all.ps1`。

---

## 往期任务汇报索引

历史完整实现/测试记录见 **[CHANGELOG.md](CHANGELOG.md)**；按时间从新到旧：

- `## 3.18` / `## 6.19` — 2027-01-02 高速多动流三张核心卡牌：星之加护 / 疾风架势 / 王之恩赐（本轮）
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
