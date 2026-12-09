# 玩家身份切换与账号存档 Spec

## Why
旺仔和爸爸共用一台设备，但目前只有一份全局场外账号存档（科技点/科技树/历史战绩）和一个默认人类玩家（旺仔 id=1）。需要让两个存档玩家各自拥有独立的账号数据，并支持一局内让第二位存档玩家接管一个 AI 席位一起玩。

## What Changes
- **PlayerConfig 玩家 Id 调整**：旺仔 `1 → 200`；新增 `201 爸爸`；原 `100 魔童` 避让为 `105`；`CanPlay` 之后新增一列 `SavePlayerId`（0=非存档玩家，>0=该配置是存档玩家并绑定对应账号）。
- **新增账号维度数据结构 AccountData**：按玩家分别持有科技点、科技树、每日答题、小游戏首通、最近战绩，以及新增的 PvP 胜/负场、分数累计。
- **账号存档按玩家拆分**：`account_save_<playerId>.json`；`StudentManager` 支持按玩家切换当前账号；旧 `student_save.json` / `meta_save.json` 迁移到旺仔账号。
- **单局存档记录归属玩家**：`SaveData` 增加 `ownerPlayerId`；读档时自动切换到该玩家账号；存档列表展示归属玩家头像与名字。
- **新增玩家选择全屏面板 prefab**（`PlayerSelectPanel`）+ 控制脚本 + `PanelManager.ShowPlayerSelect`。
- **新游戏流程**：剧本选择面板右下新增"选择"按钮（显示当前玩家头像，默认旺仔），点击打开玩家选择面板；新游戏的 pid0 使用所选玩家身份与其账号。
- **局内 AI 接管**：AI→玩家切换不再直接改 `isAI`，改为弹出玩家选择面板，绑定一个本局未在场的存档玩家；绑定后头像/名字立即切换；交还 AI 后保持该身份与头像；一局最多绑定一个 AI 席位。
- **场外结算按玩家归属**：绑定席位的每胜科技点、PvP 胜负、分数、结算名次分别累计到该席位归属玩家的账号。

## Impact
- Affected specs: 玩家配置、账号存档、单局存档、玩家选择 UI、局内 AI 接管、场外结算。
- Affected code:
  - `Assets/Resources/Scripts/Configs/PlayerConfig_s.cs`
  - `Assets/Resources/Scripts/Tools/PlayerBook.cs`
  - `Assets/Resources/Scripts/PlayerInfo.cs`
  - `Assets/Resources/Scripts/GameManager.cs`
  - `Assets/Resources/Scripts/UIs/SaveLoadPanelControl.cs`
  - `Assets/Resources/Scripts/UIs/LoadGameItem.cs`
  - `Assets/Resources/Scripts/UIs/PanelManager.cs`
  - `Assets/Resources/Scripts/UIs/BagControl.cs`
  - `Assets/Resources/Scripts/Tools/StudentManager.cs`
  - `Assets/Resources/Scripts/PO/StudentSaveData.cs`（改造为 `AccountData.cs`）
  - 新增 `Assets/Resources/Scripts/UIs/PlayerSelectPanelControl.cs`
  - 新增 `Assets/Resources/Prefabs/UIs/PlayerSelectPanel.prefab`
  - `Assembly-CSharp.csproj`

## ADDED Requirements

### Requirement: 存档玩家配置列
`PlayerConfig` SHALL 在 `CanPlay` 之后新增 `int SavePlayerId` 列，用于标识该配置是否为存档玩家（0=普通 AI 配置）。

#### Scenario: 存档玩家配置
- **WHEN** 读取配置表
- **THEN** 旺仔 Id=200、SavePlayerId=200；爸爸 Id=201、SavePlayerId=201；其余配置 SavePlayerId=0

#### Scenario: 普通 AI 随机池排除存档玩家
- **WHEN** `PlayerBook.GetRandomN` 抽取随机 AI
- **THEN** 不会抽到 `SavePlayerId > 0` 的配置，也不会抽到 999 怪物

#### Scenario: 旧单局存档兼容
- **WHEN** 读取 `ownerPlayerId` 缺失的旧存档
- **THEN** `playerId=1` 映射为 200、`playerId=100` 映射为 105、`playerId=101` 映射为 106，避免旧 AI 被误认为存档玩家

### Requirement: 账号维度数据 AccountData
系统 SHALL 提供账号维度数据结构 `AccountData`，每个存档玩家独立一份，独立持久化。

#### Scenario: 独立科技树与科技点
- **WHEN** 旺仔点亮科技树节点或获得科技点
- **THEN** 只影响旺仔账号；切到爸爸账号时科技点与科技树互不影响

#### Scenario: 独立历史战绩
- **WHEN** 旺仔完成一局
- **THEN** 只在旺仔账号的最近战绩中新增记录，爸爸账号不变

#### Scenario: 账号存档文件
- **WHEN** 保存账号数据
- **THEN** 写入 `Application.persistentDataPath/account_save_<playerId>.json`（或等价按玩家命名文件）

#### Scenario: 旧账号档迁移
- **WHEN** 首次运行时存在旧的 `student_save.json` 或 `meta_save.json` 且没有旺仔账号文件
- **THEN** 旧数据迁移为旺仔（200）账号，不丢失科技点/天赋/战绩

#### Scenario: 当前账号切换
- **WHEN** 读档的存档归属爸爸，或新游戏选择了爸爸
- **THEN** 当前账号切换为爸爸，背包"世界"页签与科技树展示爸爸的数据

### Requirement: 对局累计数据
每个存档玩家账号 SHALL 累计：PvP 胜场、PvP 负场、分数（战力/生命/金币）、结算名次对应的最近战绩与科技点。

#### Scenario: 每胜一场科技点
- **WHEN** 某个存档玩家席位赢下一场 PvP
- **THEN** 该席位归属玩家的账号科技点 +1，PvP 胜场 +1；失败则 PvP 负场 +1

#### Scenario: 分数记录
- **WHEN** 发生 PvP 结算
- **THEN** 将该席位的战力、剩余生命、金币记录到其账号的对局分数数据

#### Scenario: 结算名次记录
- **WHEN** 打开游戏结算面板
- **THEN** 每个在场的存档玩家按各自名次写入本人账号的最近战绩与名次科技点奖励

#### Scenario: 场外加成按归属账号
- **WHEN** 计算某席位英雄的场外科技加成
- **THEN** 使用该席位绑定玩家（`SavePlayerId>0`）的账号数据，而不是固定使用 pid0 的账号

### Requirement: 单局存档归属玩家
单局存档 SHALL 记录归属玩家，并在读档时恢复对应账号。

#### Scenario: 新建存档写入归属
- **WHEN** 以爸爸身份开新游戏并首次写档
- **THEN** 存档中的 `ownerPlayerId` 为 201

#### Scenario: 读档切换账号
- **WHEN** 读取归属爸爸的存档
- **THEN** pid0 为爸爸配置，当前账号切换为爸爸，科技树/科技点/战绩均为爸爸的数据

#### Scenario: 存档列表展示归属
- **WHEN** 存档列表展示某存档
- **THEN** 显示该存档归属玩家的头像与名字，老存档缺省按旺仔显示

### Requirement: 玩家选择全屏面板
系统 SHALL 提供一个全屏玩家选择面板 prefab（`Prefabs/UIs/PlayerSelectPanel`），列出可选的存档玩家头像与名字，支持选中高亮、确定与取消。

#### Scenario: 新游戏选择玩家
- **WHEN** 在剧本选择面板点击右下"选择"按钮
- **THEN** 打开玩家选择面板，默认选中旺仔，选中并确定后按钮头像更新为所选玩家

#### Scenario: 取消选择
- **WHEN** 在玩家选择面板点击取消
- **THEN** 关闭面板且不改变当前选择

#### Scenario: 新游戏应用玩家
- **WHEN** 选定玩家后点击剧本面板"确定"
- **THEN** pid0 使用所选玩家配置与头像，账号切换到该玩家，新存档归属该玩家

### Requirement: 局内 AI 接管绑定
游戏中把 AI 切换为玩家时 SHALL 打开玩家选择面板绑定一个存档玩家，而不是直接切换控制权。

#### Scenario: 弹出可选玩家
- **WHEN** 对某个 AI 席位点击切换为玩家模式
- **THEN** 弹出玩家选择面板，仅列出 `SavePlayerId>0` 且本局尚未在场的存档玩家

#### Scenario: 绑定后头像切换
- **WHEN** 确认绑定爸爸
- **THEN** 该席位 `playerId` 变为 201，头像与名字立即切换为爸爸，`isAI=false`

#### Scenario: 交还 AI 保持身份
- **WHEN** 把已绑定的席位切回 AI
- **THEN** 该席位继续使用爸爸的身份与头像，仅控制权变回 AI

#### Scenario: 一局只能绑定一个 AI
- **WHEN** 本局已经绑定过一个 AI 席位
- **THEN** 其他 AI 席位不再允许切换为玩家，即使原席位已交还 AI

#### Scenario: 绑定席位战绩归属
- **WHEN** 绑定席位赢下 PvP 或完成结算
- **THEN** 科技点、胜率、分数、名次记录到爸爸账号，不影响旺仔账号

## MODIFIED Requirements

### Requirement: 人类玩家默认身份
`GameManager` / `PlayerBook` 的默认人类玩家由旺仔 id=1 改为 id=200；pid0 的身份由"当前选择的存档玩家"决定，默认为旺仔。

### Requirement: 存档列表摘要
`GameManager.SaveSummary` 增加归属玩家信息；`LoadGameItem` 展示归属玩家头像与名字，其余年份/剧本/生命展示保持不变。

## REMOVED Requirements
### Requirement: 直接切换 AI 控制权
**Reason**: 直接翻转 `isAI` 无法绑定存档身份，导致 AI 席位头像与账号数据无法归属。
**Migration**: 切换 AI→玩家改为先弹出玩家选择面板；玩家→AI 仍保留原身份与头像。
