# Checklist

- [x] PlayerConfig 中旺仔 Id=200、爸爸 Id=201、魔童 Id=105、钱多 Id=106，且 `CanPlay` 后已新增 `SavePlayerId` 列
- [x] 旺仔/爸爸的 `SavePlayerId` 分别为 200/201，其余配置为 0
- [x] `PlayerBook` 默认玩家为 200，随机 AI 池不会抽到存档玩家与 999
- [x] 新增 `AccountData` 账号数据结构，包含科技点/科技树/历史战绩/PvP 胜率/分数等字段
- [x] 账号数据按玩家分别保存到独立文件，旺仔与爸爸的科技点、科技树、战绩互不影响
- [x] 旧 `student_save.json` / `meta_save.json` 能迁移到旺仔账号
- [x] 单局存档写入 `ownerPlayerId`，读档后当前账号正确切换为存档归属玩家
- [x] 存档列表显示归属玩家头像与名字，旧存档缺省旺仔
- [x] 旧存档 playerId 兼容映射（1→200、100→105、101→106）仅在缺少 ownerPlayerId 时生效
- [x] 新增 `GamePlayerSelectPanel` prefab 构建脚本与 `PlayerSelectPanelControl`/`PlayerSelectCellControl`，能列出可选存档玩家并支持确定/取消（prefab 由 Editor 构建脚本在 Unity 下次域重载时自动落盘；当前工程被已打开的 Unity 编辑器锁定，未强行批处理生成）
- [x] 剧本选择面板右下有"选择"按钮，默认旺仔头像，点击能打开玩家选择面板并回写头像
- [x] 新游戏 pid0 使用所选玩家身份、头像与账号，新存档归属该玩家
- [x] 局内 AI 切玩家时弹出玩家选择面板，仅能选择本局未在场的存档玩家
- [x] 绑定后席位头像/名字切换为所选玩家；交还 AI 后头像与身份保持不变
- [x] 一局最多绑定一个 AI 席位，绑定过后其他 AI 不再允许切为玩家（同一已绑定席位可再次接管）
- [x] 绑定席位每胜一场科技点、PvP 胜/负、分数与结算名次记录到其归属玩家账号
- [x] 新增脚本已加入 `Assembly-CSharp.csproj`/`Assembly-CSharp-Editor.csproj`，未手写或修改 `.meta`
