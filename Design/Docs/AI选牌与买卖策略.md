# AI 选牌与买卖策略（PlayerAI）

> 整理日期：2026-12-13（按当前 [PlayerAI.cs](../../Assets/Resources/Scripts/PlayerAI.cs)、[AI/PresetStrategies/](../../Assets/Resources/Scripts/AI/PresetStrategies/)、[AIConst.cs](../../Assets/Resources/Scripts/Tools/AIConst.cs) 重写，替换 2026-10-27 旧版：旧版的"点赞 like / 聚焦机制 / 刷新次数上限 / 价格偏好"已从代码移除）
> 范围：预设名单生成（五种打法）、商店开场、买卡评分、卖卡/腾位、刷新、锁卡、许愿、上阵权重
> 相关文档：[职业与兵种连锁配置](./职业与兵种连锁配置.md)、[好友羁绊与武将分组](./好友羁绊与武将分组.md)、[done 商店双模式抽象方案](./done%20商店双模式抽象方案.md)

---

## 一、总览与调用链路

AI 的核心思路只有两条：**开局生成一张"预设名单"作为长期目标**，**每回合在商店里按评分买卡**。预设通过"腾位 / 保位 / 预设优先（两段式评分）/ 预设卡强制先上阵 / 淘汰豁免"贯穿买卡全过程。

| 时机 | 入口 | 作用 |
| --- | --- | --- |
| 商店阶段开始（每个存活 AI） | `PlayerAI.ShopBegin` | ① 生成/同步预设 ② 为预设腾位 ③ 士兵强化 ④ 淘汰清仓 ⑤ 回收超软上限 ⑥ 经验检查买经验 |
| 第 10/25/40 回合 | `PlayerAI.CheckWish` | 自动许愿：第 1 次许预设名单里的蓝卡(Q3)，第 2/3 次只许 **Q4/Q5** 预设卡；出卡权重 ×3 + 买卡评分 ×2 |
| AI 回合买卡 | `PlayerAI.AiCheckBuyCard` | 过滤 → 评分 → 加权随机 → 逐张尝试购买 |
| 买不动时 | `PlayerAI.ShouldAiRefresh` | 无可用卡（或金币≥12）且付得起 2 金才刷新 |
| 回合末 | `PlayerAI.TryAiLockCard` | 仅独立商店：把买不起的**预设卡**锁到下回合（非预设卡不锁） |
| 需要腾位/超上限 | `PlayerAI.FindWeakCard` | 按"阵容价值"找最该卖的卡 |
| AI 布阵 | `PlayerInfo.GetStrongCardList` | 预设卡先占位，剩余名额按价格×卡等级降序补满 |
| 批量验证 | `Tools/PostGameSimulator`、Editor `Tools/预设模拟器` | 后台跑完整对局 / 直接查看各玩家预设名单 |

生成预设的入口：`PlayerAI.BuildPresetCards(PlayerConfig)` → `PresetStrategyFactory.Build`；开局生成与 Editor 模拟器共用同一条路径，不依赖 `PlayerInfo`。

---

## 二、预设名单生成（长期目标）

### 2.1 触发与存放

- `CardShopManager.ShopBegin` 里对每个存活 AI 调 `PlayerAI.ShopBegin` → `EnsureFixCards`。
- 只在 `PlayerInfo.fixCards` 为空时生成一次；结果同时写入 `PlayerInfo.fixCards`（随存档保存）和静态缓存 `fixCardCache[PlayerConfig.Id]`。`FixCardQuota <= 0` 的玩家不生成。
- 读档时 `ClearFixCardCache` 清空缓存，进入商店再按当前配置重新生成。

### 2.2 配额解析

`PlayerConfig.FixCardQuota` 是四位码：

| 位 | 含义 |
| --- | --- |
| 千位 | Q1（品质≤1）张数 |
| 百位 | Q2 张数 |
| 十位 | Q3 张数 |
| 个位 | Q4+Q5 合并张数 |

例：`332` → Q1=0 / Q2=3 / Q3=3 / Q4Q5=2，共 8 张。总张数 = 四位相加；某段池子不足时该段少取，**不跨品质段补足**（最后一步才随机补满总张数）。

### 2.3 候选池

只取**本局商店真实会出的英雄**：`HeroSelectionTool.GetHeroPoolCache()` 中"当前剧本可用 + 有配置 + 非主公"的英雄，排序后作为 pool；商店池为空（如 Editor 未初始化）时回退到 `HeroScenario.GetHeroIds()`。

### 2.4 五种打法（`PlayerConfig.Strategy`）

`PresetStrategyFactory` 按字符串分发，未知值按 flex 处理并告警。**打法只影响预设名单的取向**，买卡/刷新/上阵仍走统一评分。

| `Strategy` | 类 | 填充顺序 |
| --- | --- | --- |
| `flex`（默认/空） | `PresetStrategyFlex` | 按 Q1→Q2→Q3→Q4Q5 逐段填配额；段内优先命中 LikeJob/LikeForce/LikeFriend，不足则同段任意随机 |
| `highquality` | `PresetStrategyHighQuality` | 先 Q4Q5、再 Q3，纯随机但兼顾远近搭配；Q2、Q1 段才看 Like（先筛命中 LikeForce/LikeFriend），再按职业/好友/国家/远近收益择优；最后随机补满 |
| `friendfirst` | `PresetStrategyFriendFirst` | 先在 LikeFriend 里挑"按当前配额各品质段能装进名单成员最多"的目标组（至少 2 人，否则全部候选随机）；逐段优先取该组成员，空位用 LikeJob/LikeForce 补，再随机补齐 |
| `kingdomfirst` | `PresetStrategyKingdomFirst` | 先把 LikeForce[0] 势力的主公放进名单 → 本国英雄随机补到"目标-2" → 最后 2 格按职业/好友收益择优（取收益更高的一路）→ 不足兜底随机 |
| `jobfirst` | `PresetStrategyJobFirst` | LikeJob 命中的职业逐段随机（兼顾远近）→ 空槽按好友收益补（收益 ≤0.02 即停）→ 主公 + 本国英雄收尾 → 随机补齐 |

### 2.5 生成期收益口径

生成时用的评估与买卡评分同源：

- 国家：`CombatConst.FactionShieldCounts`（2/3/4/5/6 人 → Lv1~5）推进程度；主公同阵营已有英雄额外 +0.6。
- 职业：同职业人数即等级，`0.3 × (人数+1)`，5 人封顶。
- 好友：成团（≥2 人）`0.8 + 0.25×(档位-1)`；只差 1 人 `FriendGainOneShort=0.7`；特殊连锁 `0.5+0.2×min(在场,3)`，金币组 `0.25`，普通组 `0.3`。
- 远近：名单人数差 ≥2 时，按 `BalancePreferRate=0.75` 概率优先补少的一类。
- 随机全部走 `SysRandom`；同分加 0~0.01 微抖避免固定顺序。

### 2.6 验证工具

Editor 菜单 `Tools/预设模拟器` 复用 `PlayerAI.BuildPresetCards`：随机抽 7 个 `PlayerConfig.Id < 200` 的玩家，按各自 `FixCardQuota` 生成名单，按 Q1/Q2/Q3/Q4Q5 分列展示，并列出可达的好友组/国家/职业档位（口径与战斗日志一致），★= 命中该玩家 Like。

---

## 三、商店开场（买卡前，`PlayerAI.ShopBegin`）

顺序固定：

1. **确保预设**：`EnsureFixCards`（见 2.1）。
2. **为预设腾位** `MakeRoomForFixCards`：先算预设缺口数，**已有空位先抵扣**，只腾 `min(缺口-空位, FixRoomMaxSellPerRound(3))` 张——卖到"软上限 - 缺口"为止，不会把阵容卖空。优先卖"总价最低的非预设卡"。**腾位可打破常规卖卡保护：主公 / 初始卡 / 3 星主力都可卖；但预设卡本身不卖，上阵卡先"锁定"（可锁多张），只有战力排后三的才允许卖**。只按总价（品质×张数）从低到高优先，品质 ≥`SellKeepQuality(4)` 或张数 ≥`SellKeepLevel(3)` 加 `FixRoomProtectedPenalty(1000)` 惩罚尽量后卖。
3. **士兵强化**：`SysRandom.Value < UpgradeSoldierRate` 时花金币强化 1 级士兵（满 30 级或金币不足则记日志跳过）。
4. **淘汰清仓** `EliminateOutdatedCards`：见 3.1。
5. **回收超软上限** `TrimHeroCardsToSoftCap`：超过软上限时反复卖最弱卡直到回到上限。
6. **经验检查**（`nextSkip` 玩家到此为止）：
   - 期望总经验 = `round × (2.5 + ExpCheckOff)`（`BattleWinExp=3`、`BattleLoseExp=2`）。
   - 触发概率 = `min(0.7, 缺口/期望)`，缺口越大越可能买。
   - 预算 = 金币 × 30%（金币 ≥`RichGoldThreshold(12)` 时 35%），`4 金=1 次`；金币够时至少买 1 次。

> 注意：该行代码实际是"2.5 + ExpCheckOff"（加法），`PlayerConfig_s` 里 `ExpCheckOff` 注释写的"round×2.5×系数"是旧口径。

### 3.1 淘汰清仓

- 淘汰线：`EliminateQuality1/2` 为基准回合，实际回合 = `基准 ± round((1-smart)×EliminateRoundMaxOffset(5))`，`smart=Intelligence/99`，偏移方向按 `pid` 奇偶固定（一局内稳定）。取已生效的更高档。
- 到线后：品质 ≤ 淘汰线的卡不再买入（`FilterOffers`），手上的按品质升序逐回合卖出，每回合最多 `EliminateMaxSellPerRound(1)` 张，避免阵容断档。
- 不卖：主力上阵、初始卡（`InitCards`）、当回合买入（`boughtThisShopCards`）。**主公不再豁免**。
- **预设卡豁免淘汰线**：名单卡即使低品质也继续买、不按此规则清掉。

---

## 四、买卡（`AiCheckBuyCard`）

### 4.1 候选过滤 `FilterOffers`

按顺序剔除：

1. 买不起（`gold < price`）——锁卡判定时传 `ignoreGold=true` 保留。**例外：买不起的预设卡不剔除**（由 `AddUnaffordablePresetOffers` 补回候选，购买前走"卖卡凑钱"，见 4.4）；
2. 非英雄卡（商店不卖道具）；
3. 已满级（Lv5）的同卡：再买不涨经验，纯亏金币。两种商店刷牌时都会排除刷牌者的满级英雄（见 4.7），此处是对共享板面上别人刷出的卡、锁卡残留等场景的兜底过滤；
4. 淘汰期：品质 ≤ 淘汰线且**非上阵、非预设**的卡。

### 4.2 英雄卡数量上限

- 软上限 = `GetSlotCount()`（当前上阵格） + `Cardherolimit`：日常持有量，超出要立刻卖回。
- 硬上限 = `min(软上限+1, GameConst.PlayerMaxHeroCards(15))`：达到后不再买新英雄种类。
- 位于软/硬上限之间时，非预设新卡还必须"比最弱卡贵"且满足 `year>8` 时的价格差门槛，否则不参与评分；**预设卡豁免这两道门槛**（否则中后期预设永远换不进来）。
- 买不起的预设卡允许越过硬上限参与评分（`allowHeroCapBySell`）：买前会先卖卡，卖掉后自然腾出卡位。

### 4.3 评分链 `ScoreOffer`

基准 1.0，按代码顺序相乘（`includeNoise=false` 用于锁卡比较真实分差）：

| 步骤 | 条件 | 倍率/规则 |
| --- | --- | --- |
| 同卡 | 已拥有 | `× SameCardRate` |
| 品质偏好 | 所有英雄卡 | 按本回合**真实出卡概率**线性插值：概率最高品质 `2.0`、最低 `0.5`；Q4 地板 `0.8`、Q5 地板 `0.9`（独立商店读 `PlayerLevelConfig`，共享商店按存活最高等级推算并做小幅平移；后台模拟 `PostGameSimulator` 传 `forceIndependentRates=true`，固定按玩家等级走独立口径） |
| 每金强度 | 所有英雄卡 | `× sqrt(2 × 品质系数² ÷ 价格)`，品质系数取 `CombatConst.QualityAttrFactors`（与战斗面板同源） |
| 许愿 | 是本玩家许愿英雄 | `× WishCardBias(2.0)` |
| 预设 | 在预设名单内（含重复买来升星） | **不再乘倍率**：预设优先交给 4.4 的两段式处理（候选里有预设卡就只在预设卡内比高低） |
| 保位 | 非预设新英雄，且名单未齐、当前还有空种类位 | `× PresetSlotReserveDiscount(0.3)`，把空位留给预设 |
| 升星 | 已有同卡且未满级 | `× (1 + StarUpBias(1.0) × starGain)`；starGain 按距下一星还差 1/2/3/更远 = 1.0/0.6/0.35/0.15，上阵 ×1、预备席 ×`StarUpBenchFactor(0.4)` |
| 阵营自发 | 新英雄 | `× (1 + SelfForceBias(0.2) × 同阵营护盾档位收益)` |
| 职业自发 | 新英雄 | `× (1 + SelfJobBias(0.35) × 职业收益)`（人数即等级，5 人封顶） |
| 好友自发 | 名单外卡按阵容连线 | `× (1 + SelfFriendBias(0.45) × 好友收益)` |
| 远近搭配 | 上阵 ≥3 人 | `× (1 + BalanceFactor × gain × smart)` |
| 热门惩罚 | 非同卡 | `× max(0.55, 1 - 0.12 × OwnTooMuchCardRate × 存活对手持有数)` |
| 聪明度抖动 | 仅买卡（锁卡不加） | `× (1 + rand(-1,1) × (1-smart) × 0.5)` |

> 自发倾向（SelfXxxBias）恒定生效、不要求命中 Like：各流派的取向已在预设生成阶段决定，运行时只顺着已有阵容继续成型。

### 4.4 选卡与成交

1. **预设优先（两段式）**：候选里只要出现预设卡（买得起，或可卖卡凑钱的），就只在**预设卡内部**比较分数、从高到低逐张尝试购买——只有 1 张时直接买它；≥2 张时买分数最高的一张。预设卡全部买不进时，才进入下面"其他卡"的流程（`TryBuyCandidate` 统一处理卖卡凑钱、卡位上限与腾位）。
2. 特殊加权：候选 ≥5 且最高分 <1.6 时，把**价格** top3 的分数分别乘 `1.6 / 1.4 / 1.2`（避免全场低分时只挑最便宜的废卡）。
3. 按分数降序，按聪明度收窄候选池：`smart≥0.7` 取前 3、`≥0.4` 取前 4、否则前 6。
4. 池内按分数**加权随机**抽一张。
5. **买不起的预设卡：先卖卡凑钱再买**（`TrySellCardsToAfford`）：
   - 可卖：非预设、非初始卡、非当回合买入、卡级 <3（**主公不再豁免**）；未上阵优先，上阵卡仅当战力（`价格×卡等级`，与布阵同口径）在上阵阵容中排**后三**才允许卖（上阵 ≤3 人时都算后三）。
   - 按 `PlayerInfo.GetSellGold`（卖卡实际返还公式：总价 ≤5 全额、否则约 80%）累计，**凑够才卖**；凑不够则一张不卖、换下一张候选。
   - 卖掉后金币与卡位同时释放，再执行购买。
6. 逐张尝试 `CardShopManager.BuyOffer`：新英雄达硬上限直接换下一张；达软上限先 `SellWeakCards` 腾位；购买失败（如满包无弱卡可卖）移除后继续，全部失败返回 false。
7. 返回 false 后由外层模式决定"pass / 停止刷新"（防死循环）。

### 4.5 刷新 `ShouldAiRefresh`

- `nextSkip` 玩家不刷新。
- **价值门槛（否决）**：`FilterOffers` 非空且非"钱多"（金币 <12）→ 不刷：此时买不动是卡包/金币问题，刷新解决不了。
- **预设保护（否决）**：货架上有买不起的预设卡时不刷新——刷掉就再也拿不回来，留给买卡阶段卖卡凑钱或回合末锁卡。
- **付费门槛（必要条件）**：通过价值门槛后，金币 ≥ `CardShopManager.RefreshGoldCost(2)` 才可刷，不设保留金（想留的卡用锁卡）。即"金币够"只是必要条件，不能越过价值门槛。
- 刷新后重新拉报价重估，循环上限按"初始金币 ÷ 2 + 10"防死循环。

### 4.6 锁卡 `TryAiLockCard`（仅独立商店）

- **只锁预设名单内的卡**：先按 `FilterOffers(ignoreGold=true)` 取"含买不起"的候选，再用 `IsPresetCard` 过滤；非预设卡一律不锁。
- 预设候选内按不带抖动的评分排序，取最高分的一张；买得起就不锁（买卡阶段已处理，卖卡能凑够的也已在买卡阶段结算）。
- 每个 AI 最多锁 `AiLockMaxPerShop(1)` 格，时长 1 回合（下回合保留原卡位，下回合结束自动解锁）。
- 下回合生成私有商店时，若该锁定卡在 AI 手里已满级，则丢弃该锁定、保留本回合新刷的卡（满级再买不涨经验）。

### 4.7 两种商店模式的差异

| | 独立买卡 `IndependentShopMode` | 共享轮换 `SharedShopMode` |
| --- | --- | --- |
| 商店 | 每人私有 5 格 | 8 人共用 15 格 |
| AI 节奏 | 人类结束后依次结算，`while` 买/刷直到买不动 | 按积分低→高轮转，每次轮到买 1 张后交棒 |
| 刷新 | 花 2 金重刷自己 5 格 | 花 2 金重刷"未售出卡随机 6 张" |
| 锁卡 | 支持 | 不支持 |
| 满级卡出卡 | 刷牌时排除该玩家已满级的英雄（`GetRandomHeroIdByLevel`，品质池全满时回退原候选；旧锁定卡若已满级也会被丢弃） | 同样按**刷牌者**排除（开局按首个玩家、刷新按付款玩家，`GetRandomHeroIdForSharedShop`）；但板面共用，仍可能看到别人刷出、而自己已满级的卡，这类卡买入会失败 |
| 表现 | 默认后台结算 | 有 AI 选牌过程展示 |

---

## 五、卖卡与腾位

### 5.1 保护（不卖）

当回合买入、卡级 ≥3、已有 ≥2 张且卡级 ≥2、初始卡。预设卡本身永不参与卖卡/回收（`FindWeakCard` 直接跳过）。（**主公不再豁免**：卖卡 / 裁剪 / 淘汰清仓 / 卖卡凑钱都不保护主公）

> 例外：`MakeRoomForFixCards` 为预设腾位时上述保护可打破——主公 / 初始卡 / 3 星主力可卖；但预设卡本身不卖，**上阵卡先"锁定"（可锁多张），只有战力后三可卖**（与 `TrySellCardsToAfford` 卖卡凑钱口径一致）。

### 5.2 阵容价值 `GetLineupValue`

`价值 = 价格 × (1 + 阵营贡献×ForceBias + 职业贡献×JobChainBias + 好友贡献×FriendBias)`（仅命中对应 Like 时计入；`ForceBias=0.6 / JobChainBias=1.0 / FriendBias=1.3`）。

### 5.3 卖卡排序

- 卡堆倍率：`价格×张数 ÷ 本家最高卡堆总价` 线性映射到 `[SellValueMultiplierMin(1), SellValueMultiplierMax(3)]`，总价越高越不舍得卖。
- 卖卡倾向 `GetSellCostBias`：目标费 `target = round(AccumulatedCostBias × sqrt(year))`
  - 价格 ≤ target：`-0.6 - (target-价格)×0.25`
  - 价格 = target+1：`-0.25`
  - 更高：`+0.2`
- 远近：堆得多的那一类价值 ×`(1 - min(差额,3)×0.1)`。
- 价值升序取最低者；`TrimHeroCardsToSoftCap` / `SellWeakCards` 反复调用。

---

## 六、上阵权重

`PlayerInfo.GetStrongCardList` 里 AI 玩家**先把名单内的预设卡全部占位**（按 `价格 × 卡等级` 降序），剩余名额再按 `价格 × 卡等级` 降序补满前 N 张——名单卡拿了就上，不再依赖加权，不会被更高价杂卡挤出。买卡后 `AutoEquipBoughtHero` 还会把新英雄自动填到空英雄格。

---

## 七、PlayerConfig 关键参数

| 字段 | 作用 |
| --- | --- |
| `Strategy` | 打法：flex / highquality / friendfirst / kingdomfirst / jobfirst，只影响预设生成 |
| `FixCardQuota` | 预设配额四位码（Q1/Q2/Q3/Q4Q5），0=不预设 |
| `Intelligence` | 聪明度 1~99；影响淘汰回合偏移、评分抖动、候选池宽度、远近因子生效程度 |
| `SameCardRate` | 同卡（升星）倍率 |
| `Cardherolimit` | 软上限额外张数（上阵格 + 本值） |
| `LikeJob` / `LikeForce` / `LikeFriend` | 偏好职业 Id / 势力 side / 好友组 Id：用于预设生成、许愿、卖卡价值 |
| `UpgradeSoldierRate` | 商店开场强化士兵的概率（0~1） |
| `OwnTooMuchCardRate` | 热门卡惩罚强度（每人折损 0.12 × 本值） |
| `BalanceFactor` | 近战/远程搭配权重 |
| `AccumulatedCostBias` | 目标费增长系数（`sqrt(year)` 映射） |
| `ExpCheckOff` | 经验期望偏移（期望 = round×(2.5+本值)） |
| `EliminateQuality1/2` | 淘汰品质 1 / 品质 ≤2 的基准回合（0=不淘汰） |
| `InitCards` | 初始卡（不卖） |

---

## 八、AIConst 常量一览

| 分组 | 常量 | 值 |
| --- | --- | --- |
| 卖卡意向 | `SellValueMultiplierMin/Max` | 1 / 3 |
| 淘汰 | `EliminateRoundMaxOffset` / `EliminateMaxSellPerRound` | 5 / 1 |
| 金币 | `RichGoldThreshold` | 12 |
| 买经验 | `NormalExpBuyGoldRate` / `RichExpBuyGoldRate` | 0.3 / 0.35 |
| 锁卡 | `AiLockMaxPerShop` | 1（只锁买不起的预设卡） |
| 清仓保护 | `SellKeepQuality` / `SellKeepLevel` | 4 / 3 |
| 羁绊信任（卖卡计价） | `ForceBias` / `JobChainBias` / `FriendBias` | 0.6 / 1.0 / 1.3 |
| 自发倾向（评分） | `SelfForceBias` / `SelfJobBias` / `SelfFriendBias` | 0.2 / 0.35 / 0.45 |
| 好友档位 | `FriendLineCounts` / `FriendGainOneShort` | {2,3,4,5,6} / 0.7 |
| 品质偏好 | `QualityBiasMin/Max` / `QualityBias4Floor` / `QualityBias5Floor` | 0.5/2.0 / 0.8 / 0.9 |
| 评分倍率 | `WishCardBias` / `PresetSlotReserveDiscount` | 2 / 0.3 |
| 升星 | `StarUpBias` / `StarUpBenchFactor` | 1.0 / 0.4 |
| 热门 | `HotCardPenaltyPerPlayer` / `HotCardPenaltyFloor` | 0.12 / 0.55 |
| 上阵 | （无加权常量，预设卡直接优先占位） | — |
| 预设远近 | `BalancePreferRate` | 0.75 |

> 软上限改由 `ScoreOffer` 直接返回 null 处理，`AiOverLimitRejectPerCard` 已删除。

---

## 九、调试与日志

- `AiCheckBuyCard`：输出候选数量、每张卡的 `ID/名称/分数/价格/品质/品质系数`、加权 roll 值与最终选中卡；购买失败记录"买卡失败跳过"。
- `FindWeakCard`：输出卖卡候选的 `等级/数量/价格/价值/sellBias`。
- `ShopBegin`：记录士兵强化、经验检查（实际/期望/系数/概率/次数）、预设名单生成结果。
- 淘汰清仓逐条记录"卖出 XX 品质N 淘汰线M 回合K"。
- 锁卡记录分数、第二名分数、金币、价格、是否升星卡。
- 全部走 `GameLog.Debug/Info/Warn`，排查时直接搜这些关键字。

---

## 十、代码索引

| 内容 | 位置 |
| --- | --- |
| 商店开场/预设确保/腾位/买经验 | [PlayerAI.cs](../../Assets/Resources/Scripts/PlayerAI.cs) `ShopBegin` / `EnsureFixCards` / `MakeRoomForFixCards` |
| 预设生成入口 | [PlayerAI.cs](../../Assets/Resources/Scripts/PlayerAI.cs) `BuildPresetCards` / `GetFixCards` / `ClearFixCardCache` |
| 预设策略基类与候选池/配额/收益 | [PresetStrategyBase.cs](../../Assets/Resources/Scripts/AI/PresetStrategies/PresetStrategyBase.cs) |
| 五种打法 | [PresetStrategyFlex.cs](../../Assets/Resources/Scripts/AI/PresetStrategies/PresetStrategyFlex.cs) / [HighQuality](../../Assets/Resources/Scripts/AI/PresetStrategies/PresetStrategyHighQuality.cs) / [FriendFirst](../../Assets/Resources/Scripts/AI/PresetStrategies/PresetStrategyFriendFirst.cs) / [KingdomFirst](../../Assets/Resources/Scripts/AI/PresetStrategies/PresetStrategyKingdomFirst.cs) / [JobFirst](../../Assets/Resources/Scripts/AI/PresetStrategies/PresetStrategyJobFirst.cs) |
| 策略分发 | [PresetStrategyFactory.cs](../../Assets/Resources/Scripts/AI/PresetStrategies/PresetStrategyFactory.cs) |
| 许愿 | [PlayerAI.cs](../../Assets/Resources/Scripts/PlayerAI.cs) `CheckWish` / `PickFirstWishHero` / `PickPresetWishHero` |
| 淘汰清仓 | [PlayerAI.cs](../../Assets/Resources/Scripts/PlayerAI.cs) `EliminateOutdatedCards` / `GetEliminateMaxQuality` / `GetEliminateRound` |
| 候选过滤 | [PlayerAI.cs](../../Assets/Resources/Scripts/PlayerAI.cs) `FilterOffers` |
| 买卡评分与购买 | [PlayerAI.cs](../../Assets/Resources/Scripts/PlayerAI.cs) `AiCheckBuyCard` / `ScoreOffer` / `TryBuyCandidate` / `GetQualityBias` / `GetStarUpGain` |
| 买不起预设卡卖卡凑钱 | [PlayerAI.cs](../../Assets/Resources/Scripts/PlayerAI.cs) `AddUnaffordablePresetOffers` / `TrySellCardsToAfford` / `GetCardPower`、[PlayerInfo.cs](../../Assets/Resources/Scripts/PlayerInfo.cs) `GetSellGold` |
| 刷新判定 | [PlayerAI.cs](../../Assets/Resources/Scripts/PlayerAI.cs) `ShouldAiRefresh` / `IsRichGold` |
| 锁卡 | [PlayerAI.cs](../../Assets/Resources/Scripts/PlayerAI.cs) `TryAiLockCard`、[IndependentShopMode.cs](../../Assets/Resources/Scripts/Shop/IndependentShopMode.cs) `TryLockAiCard` |
| 卖卡 | [PlayerAI.cs](../../Assets/Resources/Scripts/PlayerAI.cs) `FindWeakCard` / `GetLineupValue` / `GetSellCostBias` / `TrimHeroCardsToSoftCap` |
| 上阵权重 | [PlayerInfo.cs](../../Assets/Resources/Scripts/PlayerInfo.cs) `GetStrongCardList` / `GetBattleCardList` |
| 商店模式 | [IndependentShopMode.cs](../../Assets/Resources/Scripts/Shop/IndependentShopMode.cs) / [SharedShopMode.cs](../../Assets/Resources/Scripts/Shop/SharedShopMode.cs) |
| 商店出卡（许愿 ×3 权重、品质概率、刷牌排除满级） | [HeroSelectionTool.cs](../../Assets/Resources/Scripts/Tools/HeroSelectionTool.cs) `GetRandomHeroIdByLevel` / `GetRandomHeroIdForSharedShop` / `FilterPlayerMaxLevelHeroes` / `GetPickWeight` |
| 全部 AI 常量 | [AIConst.cs](../../Assets/Resources/Scripts/Tools/AIConst.cs) |
| 玩家 AI 参数 | [PlayerConfig_s.cs](../../Assets/Resources/Scripts/Configs/PlayerConfig_s.cs) |
| 批量模拟 | [PostGameSimulator.cs](../../Assets/Resources/Scripts/Tools/PostGameSimulator.cs) |
| 预设模拟器（Editor） | [PresetSimulatorWindow.cs](../../Assets/Editor/PresetSimulatorWindow.cs) |
