---
name: uihelp
description: 《三国卡牌》UI 开发规范：面板/弹窗/全屏界面必须以 prefab 资源文件落盘（禁止运行时用代码拼静态 UI），以及 prefab 命名与存放、编辑器构建设计、SerializeField 绑定、PanelManager 生命周期、动态列表与对象池、颜色/图标/字体、csproj 与 .meta 等约定。当新增或修改 Assets/Resources/Scripts/UIs/ 下界面、创建 UI prefab、给面板加控件时使用。
---

# UI 开发规范

本 skill 承接 `project_rules.md` 的 UI 部分，全局规范（日志、随机数、配置类、文档）仍以 `.trae/rules/project_rules.md` 为准。

## 一、铁律（硬约束）

1. **prefab 必须以资源文件形式生成并落盘**：所有界面（全屏面板、弹窗、Tooltip、列表项）的静态布局都必须存在于 `Assets/Resources/Prefabs/` 下的 `.prefab` 文件里，能在 Project 窗口看到、能双击进 Prefab Mode 编辑。
2. **禁止运行时用代码拼静态 UI**：不允许在 `Show()/Awake()/Start()` 里用 `new GameObject(...)` + `AddComponent<Image>()/AddComponent<TMP_Text>()/AddComponent<Button>()` 现场搭标题、背景、按钮、文本、固定格子等静态结构。
3. **固定结构必须写进 prefab，运行时只实例化数据项**：面板/页签/标题/按钮/固定容器（如剧本选择面板 `ScenarioPanel` 及其标题、描述、按钮、容器）一律作为 prefab 中的静态节点存在，运行时不得用代码创建；运行时只允许以 prefab 内的 cell/模板节点（`Instantiate` 模板）生成「随数据变化」的列表项（剧本格子、英雄头像等）。
4. **运行时只做「加载 + 实例化 + 绑定」**：`Resources.Load<GameObject>(路径)` → `Instantiate` → 取组件 → 填数据/绑事件。

> 反例：在 `BuildUi()` 里逐个 `CreateText/CreateButton/CreateImage` 搭一整个面板。
> 正例：`StudentQuizView` / `StudentTangramView`，静态布局全在 `Prefabs/UIs/*.prefab`，脚本只有 `[SerializeField]` 引用和 `Resources.Load`。

## 二、prefab 命名与存放

- 面板/界面 prefab 统一放 `Assets/Resources/Prefabs/UIs/`，文件名 `GameXxxPanel.prefab`（如 `GameTangramPanel`、`GameResultPanel`），**必须带 `Game` 前缀**。
- 面板内复用的 cell / 子项放 `Assets/Resources/Prefabs/UIs/Cells/`（如 `BagCellHero`、`LoadGameItem`）。
- Tooltip 放 `Assets/Resources/Prefabs/`（如 `ToolTipHero`、`ToolTipItem`）。
- 脚本里的路径常量只写 Resources 相对路径且不带扩展名，例如：
  ```csharp
  private const string PrefabPath = "Prefabs/UIs/GameTangramPanel";
  ```
- 修改已有 prefab 直接编辑 `.prefab`；新增 prefab 优先在 Unity 中创建并保存，**不要手写 `.meta`**：`.meta` 一律由 Unity 导入时自动生成，禁止手工指定 guid。

## 三、prefab 怎么生成

按优先级选一种，**结果必须是一个真实存在、可维护的 prefab 文件**：

### 方式 A：直接修改 `.prefab`（唯一推荐方式）

界面节点的增删改、布局调整一律直接改对应 `.prefab` 资源文件（Unity Prefab Mode 编辑，或直接编辑 prefab YAML）：

- **禁止为界面修改编写或扩展 Editor Builder 脚本（`*PrefabBuilder.cs`）来生成/补齐 prefab 节点**；
- 已有 `*PrefabBuilder.cs` 属于历史遗留，不再新增、不再扩展，能删则不再依赖；
- 需要把子节点引用交给面板脚本时，用 Inspector / `SerializedObject` + `FindProperty("字段名")` 绑定 `[SerializeField]` 字段，不要改成 public；
- 修改后通过 Unity 保存 prefab，禁止手工创建/修改 `.meta` 文件。

### 方式 B：新建 prefab 手工搭建

新建面板可在场景里/Alt 新建 UI 节点搭好层级，拖入 `Assets/Resources/Prefabs/UIs/` 生成 prefab，再删除场景临时节点。

### 方式 C：运行时代码拼「动态内容」

只有**数量/内容随数据变化**的元素才允许运行时创建，且必须：

- 用 prefab 作为模板（列表 cell、拼块、行、特效），`Instantiate` 模板而不是 `new GameObject` 从零搭；
- 走对象池或虚拟滚动，避免反复 Instantiate/Destroy（大数据量列表必须虚拟滚动，只实例化可见 cell）。

允许运行时创建的典型：战斗拼块 `Piece`/`Ghost`、背包 cell、存档项、飘字、特效挂点。禁止运行时创建：面板背景、标题、关闭按钮、固定文本、固定布局容器。

## 四、面板脚本约定

- 面板组件与 prefab 根节点同名脚本，`Show` 用静态工厂：
  ```csharp
  public static void Show(Transform parent, Action onClosed)
  {
      var prefab = Resources.Load<GameObject>(PrefabPath);
      if (prefab == null) { GameLog.Error("XxxView.Show: 预制体加载失败 " + PrefabPath); return; }
      var go = Instantiate(prefab, parent, false);
      var comp = go.GetComponent<XxxView>();
      if (comp == null) { GameLog.Error("XxxView.Show: 预制体缺少 XxxView 组件"); Destroy(go); return; }
      comp.onClosed = onClosed;
      comp.transform.SetAsLastSibling();
      comp.Initialize();
  }
  ```
- 所有 prefab 内控件用 `[SerializeField] private` 字段引用，不写 public 字段、不在运行时 `transform.Find("路径")` 找控件（路径一改就断）。
- 控件引用可能为空时按「配置缺失」处理：`GameLog.Error` 明确报出缺哪个控件，不要静默 `null` 返回。
- 按钮事件在 `Initialize()` 里统一 `onClick.AddListener`，加 `buttonsBound` 之类的幂等保护，避免重复打开重复叠加监听。
- 面板根节点使用拉伸锚点铺满父节点：`anchorMin=0, anchorMax=1, offsetMin/offsetMax=0`。

## 五、生命周期与打开方式

- 由 `PanelManager` 统一管理：`ShowXxx()/HideXxx()` 调 `LoadPanel("Prefab名")` 从 `Prefabs/UIs/` 加载并 `ChangePanelCount(panel, true/false)`。
- 覆盖式面板（Bag/背包、星图等）打开前先关闭下层遮挡、播配音 `GameManager.Instance.PlaySound("Sounds/deck")`。
- 面板刷新接口 `OnShow()/OnHide()` 由 PanelManager 调用，组件自己不要在其他地方直接 `SetActive` 面板根。
- 关闭回调统一走 `onClosed`，关闭时 `Destroy` 实例并清空静态 `instance`。

## 六、布局与分辨率

- 参考分辨率目标 **1600×1080**（CanvasScaler：Scale With Screen Size，按高度匹配，`matchWidthOrHeight = 1`）。
- 固定区域用锚点 + offset 布局，不用绝对像素硬贴；全屏遮罩铺满、内容区居中或按锚点定位。
- 关闭/确认按钮放在固定角落（右上关闭、底部居中操作区），避免和小屏/异形屏冲突。
- Tooltip 定位一律在 Canvas 本地空间用 UI 单位计算，边界用 `canvasRect.rect` 判断，禁止拿 `Screen.height`（像素）直接和 UI 单位比较。

## 七、视觉资源约定

- **颜色**：禁止硬编码，统一用 `SysColor`（主题/UI 常用色在 `SysColor.UI`、`SysColor.Theme` 等嵌套类；新增颜色加到对应嵌套类，不要在面板脚本里写 `new Color(...)`）。
- **图标**：优先复用 `IconLoader` 组件（Inspector 配 `sourceType`：Path / HeroAttr / SysAttr），不要散落 `Resources.Load<Sprite>`。
- **字体**：TextMeshPro，工程字体资源 `Assets/Resources/Fonts/HeiTi SDF.asset`；编辑器构建脚本取不到时回退 `TMP_Settings.defaultFontAsset`。
- **资源路径**：图标在 `Textures/Icons/`，图片在 `Skins/ SkinsBig/ ItemPic/ SkillPic/ PlayerPic/`，音效在 `BGMs/`。

### 按钮统一规范（按现有 prefab 统计归纳，新增/调整界面必须遵守）

- **背景图**：常规按钮统一使用 `Assets/Resources/Textures/buttonbg.png`（guid `638604f062584fb99229dbba50003456`，prefab 中 `m_Sprite: {fileID: 21300000, guid: ..., type: 3}`），Image `m_Color` 默认白色；禁止用无 sprite 的纯色块当常规按钮。
- **选中/强调**：不换背景图，用 Image 颜色 tint 区分（选中/高亮用金色，配深色文字；文字颜色和 tint 从 `SysColor` 取，新增颜色加到 `SysColor.Theme`/`SysColor.UI`）。
- **文字与底图对比（硬约束）**：`buttonbg` 是浅色底图，白色 tint 或金色 tint 都属于**淡色底，必须配深色文字**（如 `SysColor.Theme.ButtonLightBgText`、副文案 `ButtonLightBgSubText`、选中文字 `StartOptionTextSelected`），禁止浅底白字；深色底图/深色面板/深色 tint 才配浅色/白色文字。新增按钮或改 tint 时必须同时检查文字颜色对比度。
- **尺寸与字号档位**（新界面只使用以下几档，不新增零散尺寸）：
  - 小按钮 S：`120×60`，文字 `30`（单行短操作）
  - 中按钮 M：`160×60`，文字 `30`（弹窗确认/取消、下拉列表项）
  - 大按钮 L：`300×80`，文字 `32`（面板主操作/底部确认、模式选择触发按钮、玩家选择卡片）
  - 关闭按钮：`80×80`，文字/图标 `24`，使用关闭图标底图（guid `267a0ef47fa04722966a0fd8e07cab8f`）
  - 长条选项：`1000×74`，文字 `30`（答题选项等整行条目）
- **文字**：统一 TextMeshPro，按钮文案居中（水平居中 `m_HorizontalAlignment: 2`、垂直居中 `m_VerticalAlignment: 512`），标准字号 `30`（L 档 `32`）；浅色 `buttonbg` 底默认深色文字（`ButtonLightBgText`），深色底才用浅色/白色文字；副文案/提示可用 `20~24`。
- **玩家选择卡片按钮**：复用 L 档 `300×80` + `buttonbg` 背景，左侧头像 `62×62`，右侧两行左对齐文本（玩家名 `30` 用深色 `ButtonLightBgText`、提示 `20` 用 `ButtonLightBgSubText`），禁止再做 200×200 的大方块卡片。
- **下拉选择器**：触发按钮用 L 档 `300×80`；选项列表用 M 档 `160×60` 竖向排列，选中项用 `SysColor.Theme.StartOptionSelected` 金色 tint 并改深色文字；打开时显示透明全屏遮罩按钮，点击遮罩或选中选项后关闭，菜单靠右下与触发按钮同一右边界对齐。
- 历史 prefab 中零散尺寸（`140×60`、`150×60`、`180×60`、`220×90`、`240×64`、`280×110` 等）属于旧实现，新改动不照抄，逐步向上述档位收敛。

## 八、自定义 Graphic / 点击

- 自定义 `MaskableGraphic` 不会自动带 `CanvasRenderer`，必须给类加 `[RequireComponent(typeof(CanvasRenderer))]`，或创建节点时显式传 `typeof(CanvasRenderer)`。缺少会运行时抛 `MissingComponentException`。
- 精确多边形点击实现 `ICanvasRaycastFilter.IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)`，不要 `override`（`Graphic` 本身未实现该接口）。
- 默认 `StandaloneInputModule` 不派发右键 `IPointerClickHandler`；需要右键时在 `Update` 里用 `EventSystem.current.RaycastAll` + `Input.GetMouseButtonDown(1)` 自行检测。
- UI 射线关闭用 `raycastTarget = false`，纯装饰节点务必关掉以省性能。

## 九、工程登记与提交

- 新增 `.cs` 必须加入 `Assembly-CSharp.csproj` 的 `<Compile Include>`；Editor 脚本加入 `Assembly-CSharp-Editor.csproj`。
- 禁止手工创建/修改 `.meta`（含手写 guid）；新增 prefab 只需落源文件，让 Unity 导入生成 meta。
- 新增资源放对应 `Resources/` 子目录，禁止放仓库根目录或临时目录。

## 十、自检清单

- [ ] 界面静态布局是否已存在于 `Assets/Resources/Prefabs/UIs/GameXxxPanel.prefab`？
- [ ] 文件名是否 `Game` 前缀、路径是否 `Prefabs/UIs/`？
- [ ] 面板脚本是否只用 `[SerializeField]` 接引用，没有任何运行时拼静态 UI 的代码？
- [ ] 固定面板/页签/标题/按钮/容器是否都已写进 prefab？运行时是否只按模板实例化数据列表项（剧本格子、英雄头像等）而没有用 `new GameObject` 搭固定结构？
- [ ] `Show()` 是否做了 prefab 加载失败 / 组件缺失 / 控件缺失的 `GameLog.Error`？
- [ ] 按钮监听是否幂等、关闭是否 `Destroy` 并清 `instance`？
- [ ] 颜色是否走 `SysColor`、图标是否走 `IconLoader`？
- [ ] 自定义 Graphic 是否有 `CanvasRenderer`、右键是否单独检测？
- [ ] 新脚本是否已登记进对应 `.csproj`、`.meta` 是否交给 Unity 生成？
