# Tasks

- [x] Task 1: 调整 PlayerConfig 存档玩家配置
  - [x] SubTask 1.1: 旺仔 Id 由 1 改为 200，`SavePlayerId=200`；原 100"魔童"改为 105；原 101"钱多"改为 106
  - [x] SubTask 1.2: 新增 Id=201"爸爸"配置行（头像默认复用 `PlayerPic/baba`，AI 参数取常规基准值，`SavePlayerId=201`）
  - [x] SubTask 1.3: 在 `CanPlay` 之后新增 `SavePlayerId` 的 FieldMeta、公共字段与构造参数，并同步更新全部数据行
  - [x] SubTask 1.4: 更新 `PlayerBook`：默认玩家改为 200；`GetRandomN` 排除 `SavePlayerId>0` 的配置与 999

- [x] Task 2: 引入账号维度数据结构 AccountData 并按玩家持久化
  - [x] SubTask 2.1: 将 `PO/StudentSaveData.cs` 改造为 `PO/AccountData.cs`（`[System.Serializable]`），增加 `PlayerId`、`PvpWinCount`、`PvpLoseCount`、`LastFightMark/LastMark/LastGold`，保留科技点/天赋/答题/小游戏/最近战绩字段
  - [x] SubTask 2.2: `StudentManager` 改为按玩家加载/保存 `account_save_<playerId>.json`，新增 `CurrentPlayerId` 与 `SwitchPlayer(int playerId)`
  - [x] SubTask 2.3: 首次运行迁移旧 `student_save.json` / `meta_save.json` 到旺仔（200）账号
  - [x] SubTask 2.4: 场外累计接口支持指定玩家账号：每胜科技点、PvP 胜/负、分数记录、结算名次与名次科技点
  - [x] SubTask 2.5: `ApplyHeroBonuses` 按席位绑定玩家（`SavePlayerId`）取对应账号天赋结算，而非仅 pid0

- [x] Task 3: 单局存档记录归属玩家并联动账号
  - [x] SubTask 3.1: `GameManager` 增加 `currentPlayerId`（默认 200）；`SaveData` 增加 `ownerPlayerId`；`SaveToFile` 写入、`LoadFromSave` 读取后调用 `StudentManager.SwitchPlayer`
  - [x] SubTask 3.2: `SaveSummary` 增加归属玩家 Id/头像/名字，`GetSaveSummary` 解析（旧存档缺省 200）
  - [x] SubTask 3.3: 旧存档兼容映射：仅在 `ownerPlayerId` 缺失时把玩家 `1→200 / 100→105 / 101→106`
  - [x] SubTask 3.4: `LoadGameItem` 展示归属玩家头像与名字

- [x] Task 4: 新增玩家选择全屏面板
  - [x] SubTask 4.1: 新增 `Prefabs/UIs/GamePlayerSelectPanel.prefab`（全屏遮罩 + 标题 + 玩家头像格子 + 确定/取消按钮），遵循 uihelp 规范（由 Editor 构建脚本自动生成）
  - [x] SubTask 4.2: 新增 `UIs/PlayerSelectPanelControl.cs` 与 `UIs/PlayerSelectCellControl.cs`：按候选玩家列表构建头像格子、选中高亮、确定/取消回调
  - [x] SubTask 4.3: `PanelManager` 增加 `ShowPlayerSelect(List<int> candidates, int defaultSelectedId, Action<int> onConfirm, Action onCancel)` 与关闭逻辑
  - [x] SubTask 4.4: 在 `Assembly-CSharp.csproj` / `Assembly-CSharp-Editor.csproj` 注册新增脚本

- [x] Task 5: 新游戏流程接入玩家选择
  - [x] SubTask 5.1: 剧本选择面板右下新增"选择"按钮，显示当前玩家头像，默认旺仔
  - [x] SubTask 5.2: 点击按钮打开玩家选择面板，确定后更新 `GameManager.currentPlayerId` 与按钮头像
  - [x] SubTask 5.3: `StartNewGame` 使用所选玩家：pid0 配置/头像、账号切换、存档归属

- [x] Task 6: 局内 AI 接管绑定流程
  - [x] SubTask 6.1: `BagControl` 切换为玩家模式时打开玩家选择面板，候选=存档玩家中本局未在场者
  - [x] SubTask 6.2: 绑定成功后设置席位 `playerId`、刷新 `SetPlayerData`/`UpdateView` 头像与名字、置 `isAI=false`
  - [x] SubTask 6.3: 交还 AI 时保留 `playerId` 与头像；`GameManager.GetBoundAiSeatPid` 记录本局已绑定席位，禁止再绑定第二个 AI；同一席位可再次接管
  - [x] SubTask 6.4: PvP 胜负/科技点/分数与结算名次按绑定玩家账号累计

# Task Dependencies
- Task 2 依赖 Task 1
- Task 3 依赖 Task 2
- Task 5 依赖 Task 4
- Task 6 依赖 Task 2、Task 4
- Task 4 可与 Task 2、Task 3 并行（仅依赖 Task 1 的配置列）
