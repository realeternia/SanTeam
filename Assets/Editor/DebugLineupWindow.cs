using System.Collections.Generic;
using System.IO;
using CommonConfig;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 调试阵容配置窗口（菜单：Tools/调试阵容配置窗口）。
/// 在窗口里配置当前场景 GameManager 的左侧(1号位)/右侧(2号位)上阵武将、士兵：
/// 任一方填入武将或士兵即视为调试开局，启动游戏后跳过选牌/商店流程直接开战（见 WorldManager.SpawnDebugHeroes）；
/// 两方留空则走正常对局流程。点「开始战斗」会先保存场景再进入 Play。
/// 武将按各自配置的品质标记（阵营色块 + 品质色块 + 品质文本），下拉菜单按阵营分组、组内按品质倒排。
/// 武将按近战/远程分前后排摆入中间英雄格（近战顶排=前排、远程底排=后排），等级取各自配置值(1~5级)。
/// 每名武将可在同行末尾另配 1 个开局Buff（BuffConfig 全表下拉 + 时长，默认10秒），进战斗后自动挂载。
/// 士兵按射程自动摆入前排(row0)/后排(row4)空格，可选小兵/召唤物/怪物；其中「木桩」不移动、不攻击，血量等数值在 SoldierConfig 的 590099 行配置，刷新时初始生命为最大生命的 90%、同侧多个按 20 米间距横向散布。
/// 英雄列表与下拉菜单同时显示职业；「羁绊起效」区可分别开关职业连锁 / 国家护盾 / 好友连锁（默认全部生效）。
/// 「随机阵容」可一键为两侧各生成 3 近战 + 3 远程，共 12 名互不重复的 1 级武将。
/// </summary>
public class DebugLineupWindow : EditorWindow
{
    private const string MenuPath = "Tools/调试阵容配置窗口";
    private const string GameScenePath = "Assets/Scenes/MainGame.unity";
    private const string PropSide1 = "debugHeroesSide1";
    private const string PropSide2 = "debugHeroesSide2";
    private const string PropSoldiers1 = "debugSoldiersSide1";
    private const string PropSoldiers2 = "debugSoldiersSide2";
    private const string PropFullMp = "debugFullMp";
    private const string PropJobLink = "debugJobLink";
    private const string PropFactionShield = "debugFactionShield";
    private const string PropFriendLine = "debugFriendLine";

    // 面板配色
    private static readonly Color SectionBg = new Color(0.24f, 0.26f, 0.34f, 0.6f);
    private static readonly Color SectionAccent = new Color(1f, 0.75f, 0.2f);
    private static readonly Color Side1Accent = new Color(0.35f, 0.65f, 1.0f);
    private static readonly Color Side2Accent = new Color(1f, 0.45f, 0.45f);
    private static readonly Color HintColor = new Color(0.75f, 0.75f, 0.75f);

    private class HeroItem
    {
        public int Id;
        public string Name;
        public int Side;
        public string SideName;
        public int Quality;
        public string Job;      // 职业短名（HeroConfig.Job，如"枪"）
        public string JobName;  // 职业全名（JobConfig.Name，如"枪兵"）
    }

    private class BuffItem
    {
        public int Id;
        public string Label;
    }

    private class SoldierItem
    {
        public int Id;
        public string Name;
        public string Category; // 小兵 / 召唤物 / 怪物 / 木桩
    }

    private static List<HeroItem> heroes;
    private static List<BuffItem> buffs;
    private static List<SoldierItem> soldiers;

    private GUIStyle titleStyle;
    private GUIStyle hintStyle;
    private bool stylesInitialized;

    private GameManager gm;
    private SerializedObject so;
    private Vector2 scrollPos;

    [MenuItem(MenuPath)]
    private static void Open()
    {
        var win = GetWindow<DebugLineupWindow>("调试阵容");
        win.minSize = new Vector2(660f, 380f);
        win.RefreshTarget();
    }

    private void OnEnable()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorSceneManager.activeSceneChangedInEditMode += OnActiveSceneChangedInEditMode;
        RefreshTarget();
    }

    private void OnDisable()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorSceneManager.activeSceneChangedInEditMode -= OnActiveSceneChangedInEditMode;
    }

    private void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        Repaint();
    }

    private void OnActiveSceneChangedInEditMode(Scene oldScene, Scene newScene)
    {
        RefreshTarget();
        Repaint();
    }

    // 当前活动场景里的 GameManager（GameManager.Instance 只在运行时 Awake 赋值，编辑器下不可用）
    private static GameManager FindGameManager()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
            return null;
        foreach (var root in scene.GetRootGameObjects())
        {
            var found = root.GetComponentInChildren<GameManager>(true);
            if (found != null)
                return found;
        }
        return null;
    }

    private void RefreshTarget()
    {
        gm = FindGameManager();
        so = gm != null ? new SerializedObject(gm) : null;
    }

    private void InitStyles()
    {
        if (stylesInitialized) return;
        stylesInitialized = true;

        titleStyle = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft };
        titleStyle.normal.textColor = new Color(0.85f, 0.88f, 1.0f);

        hintStyle = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true };
        hintStyle.normal.textColor = HintColor;
    }

    // 编辑器下按需加载配置表：统一走 ConfigManager.Init()（内部含 PostModify），
    // 使 HeroConfig.Range 等次级面板写回为职业基准绝对值，与运行时判定一致；
    // 若只 Load 原始表，Range 还是百分比修正值（多为0），会把所有英雄误判为近战。Init 有 hasInit 保护，重复调用无副作用。
    private static List<HeroItem> GetHeroes()
    {
        ConfigManager.Init();

        if (heroes != null)
            return heroes;

        heroes = new List<HeroItem>();
        foreach (var cfg in HeroConfig.ConfigList)
        {
            if (cfg == null || cfg.Id <= 0) continue;
            var side = HeroScenario.GetSide(cfg);
            var force = ConfigManager.GetForceConfig(side);
            var jobCfg = ConfigManager.GetJobConfig(cfg.Job);
            heroes.Add(new HeroItem
            {
                Id = cfg.Id,
                Name = cfg.Name,
                Side = side,
                SideName = force != null ? force.Name : ("阵营" + side),
                Quality = HeroScenario.GetQuality(cfg),
                Job = cfg.Job,
                JobName = jobCfg != null ? jobCfg.Name : cfg.Job
            });
        }
        // 按阵营分组，同阵营内按品质倒排（品质相同再按 ID 升序），方便下拉菜单分组显示
        heroes.Sort((a, b) => a.Side != b.Side ? a.Side.CompareTo(b.Side)
            : (b.Quality != a.Quality ? b.Quality.CompareTo(a.Quality) : a.Id.CompareTo(b.Id)));
        return heroes;
    }

    // Buff 下拉数据源（BuffConfig 全表，按 Id 升序）
    private static List<BuffItem> GetBuffs()
    {
        ConfigManager.Init();

        if (buffs != null)
            return buffs;

        buffs = new List<BuffItem>();
        foreach (var cfg in BuffConfig.ConfigList)
        {
            if (cfg == null || cfg.Id <= 0) continue;
            buffs.Add(new BuffItem
            {
                Id = cfg.Id,
                Label = string.Format("{0}（{1}）", cfg.Name, cfg.Id)
            });
        }
        buffs.Sort((a, b) => a.Id.CompareTo(b.Id));
        return buffs;
    }

    private static string BuffLabel(int buffId)
    {
        foreach (var b in GetBuffs())
            if (b.Id == buffId)
                return b.Label;
        return buffId > 0 ? ("未知Buff（" + buffId + "）") : "（未选择Buff）";
    }

    // 弹出 Buff 选择菜单（按 Id 升序平铺）
    private static void ShowBuffMenu(System.Action<int> onPick)
    {
        var menu = new GenericMenu();
        menu.AddItem(new GUIContent("（未选择Buff）"), false, () => onPick(0));
        foreach (var b in GetBuffs())
        {
            int id = b.Id;
            menu.AddItem(new GUIContent(b.Label), false, () => onPick(id));
        }
        menu.ShowAsContext();
    }

    // 士兵下拉数据源：排除法术场/影分身等纯技能载体，木桩单独归类
    private static List<SoldierItem> GetSoldiers()
    {
        ConfigManager.Init();

        if (soldiers != null)
            return soldiers;

        soldiers = new List<SoldierItem>();
        foreach (var cfg in SoldierConfig.ConfigList)
        {
            if (cfg == null || cfg.Id <= 0 || cfg.IsShadow)
                continue;
            // 501xxx 为法术场/影分身等技能载体，不作为可上阵兵种
            if (cfg.Id >= 501000 && cfg.Id < 502000)
                continue;
            string category;
            if (cfg.Id == CombatConst.DummySoldierId)
                category = "木桩";
            else if (cfg.Id >= 590000)
                category = "怪物";
            else if (cfg.Id >= 502000)
                category = "召唤物";
            else
                category = "小兵";
            soldiers.Add(new SoldierItem { Id = cfg.Id, Name = cfg.Name, Category = category });
        }
        soldiers.Sort((a, b) => a.Id.CompareTo(b.Id));
        return soldiers;
    }

    private static SoldierItem GetSoldier(int soldierId)
    {
        foreach (var s in GetSoldiers())
            if (s.Id == soldierId)
                return s;
        return null;
    }

    private static string SoldierLabel(int soldierId)
    {
        var s = GetSoldier(soldierId);
        if (s != null)
            return string.Format("{0}·{1} ({2})", s.Category, s.Name, soldierId);
        return soldierId > 0 ? ("未知士兵 (" + soldierId + ")") : "（未选择）";
    }

    // 弹出按类别分组的士兵菜单（GenericMenu 的 "/" 路径自动形成子菜单）
    private static void ShowSoldierMenu(System.Action<int> onPick)
    {
        var menu = new GenericMenu();
        foreach (var s in GetSoldiers())
        {
            int id = s.Id;
            menu.AddItem(new GUIContent(string.Format("{0}/{1} ({2})", s.Category, s.Name, id)), false, () => onPick(id));
        }
        menu.ShowAsContext();
    }

    private void OnGUI()
    {
        InitStyles();
        if (gm == null)
            RefreshTarget();

        DrawHeader();

        if (gm == null)
        {
            EditorGUILayout.HelpBox(
                "当前活动场景（" + SceneManager.GetActiveScene().name + "）没有找到 GameManager，无法配置调试阵容。",
                MessageType.Warning);
            if (File.Exists(GameScenePath)
                && GUILayout.Button("打开场景 " + GameScenePath, GUILayout.Height(24)))
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    EditorSceneManager.OpenScene(GameScenePath);
            }
            return;
        }

        so.Update();
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);
        DrawHeroList("左侧（1号位）", PropSide1, PropSoldiers1, Side1Accent);
        GUILayout.Space(4);
        DrawHeroList("右侧（2号位）", PropSide2, PropSoldiers2, Side2Accent);
        GUILayout.Space(4);
        DrawOptions();
        so.ApplyModifiedProperties();
        EditorGUILayout.EndScrollView();

        DrawLineupWarning();

        GUILayout.Space(4);
        GUILayout.Label("任一方填入武将或士兵即视为调试开局；两方留空则走正常对局流程。武将按各自设置的等级(1~5级)生成，按顺序摆入布阵格；士兵按射程自动摆入前排(row0)/后排(row4)空格。每名武将可在同行末尾挂 1 个开局Buff，进战斗后自动挂载（时长默认10秒）。士兵可选「木桩」（不移动、不攻击，血量在 SoldierConfig 590099 行配置，初始生命 90%、多个木桩按 20 米间距横向散布），放到敌方侧即可当 DPS 靶子。配置写入当前场景，点「开始战斗」时自动保存场景。", hintStyle);

        GUILayout.Space(6);
        GUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledScope(!gm.HasDebugLineup() || EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("开始战斗", GUILayout.Height(28)))
                StartBattle();
        }
        if (GUILayout.Button("随机阵容", GUILayout.Height(28), GUILayout.Width(90)))
            RandomLineup();
        if (GUILayout.Button("清空两侧", GUILayout.Height(28), GUILayout.Width(90)))
            ClearBoth();
        GUILayout.EndHorizontal();
    }

    // 顶部状态：场景名 / GameManager 是否找到 / 是否已配置调试阵容
    private void DrawHeader()
    {
        Rect header = GUILayoutUtility.GetRect(0, 24);
        EditorGUI.DrawRect(header, SectionBg);
        EditorGUI.DrawRect(new Rect(header.x, header.y, 3, header.height), SectionAccent);
        GUI.Label(new Rect(header.x + 8, header.y, header.width - 8, header.height),
            "调试阵容（配置后启动直接开战，不走选牌/商店）", titleStyle);

        GUILayout.Space(2);
        string state = gm == null
            ? "未找到 GameManager"
            : (gm.HasDebugLineup()
                ? string.Format("已配置：甲 {0} 英雄 + {1} 士兵 / 乙 {2} 英雄 + {3} 士兵",
                    gm.debugHeroesSide1.Count, gm.debugSoldiersSide1.Count,
                    gm.debugHeroesSide2.Count, gm.debugSoldiersSide2.Count)
                : "未配置（启动走正常对局流程）");
        GUILayout.Label("场景：" + SceneManager.GetActiveScene().name + "    " + state, hintStyle);
        GUILayout.Space(2);
    }

    // 调试选项：开局是否直接拉满技能MP / 三类羁绊机制是否生效
    private void DrawOptions()
    {
        SerializedProperty fullMpProp = so.FindProperty(PropFullMp);
        SerializedProperty jobLinkProp = so.FindProperty(PropJobLink);
        SerializedProperty factionShieldProp = so.FindProperty(PropFactionShield);
        SerializedProperty friendLineProp = so.FindProperty(PropFriendLine);
        if (fullMpProp == null || jobLinkProp == null || factionShieldProp == null || friendLineProp == null)
        {
            GameLog.Error($"DebugLineupWindow 未找到调试字段 {PropFullMp}/{PropJobLink}/{PropFactionShield}/{PropFriendLine}");
            return;
        }

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUI.BeginChangeCheck();
        fullMpProp.boolValue = EditorGUILayout.ToggleLeft("开局技能MP拉满", fullMpProp.boolValue);
        GUILayout.Space(2);
        GUILayout.Label("羁绊起效（仅调试阵容生效，正常对局不受影响）", EditorStyles.boldLabel);
        jobLinkProp.boolValue = EditorGUILayout.ToggleLeft("职业连锁（同职业 Hero 数 → 职业技能档位/属性加成）", jobLinkProp.boolValue);
        factionShieldProp.boolValue = EditorGUILayout.ToggleLeft("国家护盾（同阵营 Hero 数 → 阵营护盾）", factionShieldProp.boolValue);
        friendLineProp.boolValue = EditorGUILayout.ToggleLeft("好友连锁（在场好友数 → 关联技能/连线）", friendLineProp.boolValue);
        bool changed = EditorGUI.EndChangeCheck();
        EditorGUILayout.EndVertical();

        if (changed)
            MarkSceneDirty();
        GUILayout.Label("勾选后调试战斗开局所有技能即为满MP（默认勾选）。三项羁绊开关默认全部起效，取消勾选可在调试战斗中单独关闭对应机制做对比验证。", hintStyle);
    }

    private void DrawHeroList(string title, string propName, string soldierPropName, Color accent)
    {
        SerializedProperty listProp = so.FindProperty(propName);
        if (listProp == null)
        {
            GameLog.Error($"DebugLineupWindow 未找到字段 {propName}");
            return;
        }

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        Rect titleRect = GUILayoutUtility.GetRect(0, 20);
        EditorGUI.DrawRect(new Rect(titleRect.x, titleRect.y, 3, titleRect.height), accent);
        GUI.Label(new Rect(titleRect.x + 8, titleRect.y, titleRect.width - 8, titleRect.height),
            string.Format("{0}   共 {1} 名", title, listProp.arraySize), titleStyle);

        for (int i = 0; i < listProp.arraySize; i++)
        {
            SerializedProperty elem = listProp.GetArrayElementAtIndex(i);
            SerializedProperty heroProp = elem.FindPropertyRelative("heroId");
            SerializedProperty lvProp = elem.FindPropertyRelative("level");
            SerializedProperty buffIdProp = elem.FindPropertyRelative("buffId");
            SerializedProperty buffTimeProp = elem.FindPropertyRelative("buffTime");
            EditorGUILayout.BeginHorizontal();
            DrawSideSwatch(heroProp.intValue);
            DrawQualitySwatch(heroProp.intValue);
            if (GUILayout.Button(HeroLabel(heroProp.intValue), EditorStyles.popup))
            {
                int index = i;
                ShowHeroMenu(id =>
                {
                    if (so == null)
                        return;
                    var p = so.FindProperty(propName);
                    if (p != null && index < p.arraySize)
                        p.GetArrayElementAtIndex(index).FindPropertyRelative("heroId").intValue = id;
                    so.ApplyModifiedProperties();
                    MarkSceneDirty();
                });
            }
            GUILayout.Label("等级", GUILayout.Width(28));
            lvProp.intValue = EditorGUILayout.IntSlider(lvProp.intValue, 1, HeroSelectionTool.MaxHeroCardLevel, GUILayout.Width(110));
            // 开局Buff（最多一个）：Buff下拉 + 时长
            GUILayout.Label("Buff", GUILayout.Width(30));
            if (GUILayout.Button(BuffLabel(buffIdProp.intValue), EditorStyles.popup, GUILayout.Width(160)))
            {
                int index = i;
                ShowBuffMenu(id =>
                {
                    if (so == null)
                        return;
                    var p = so.FindProperty(propName);
                    if (p == null || index >= p.arraySize)
                        return;
                    p.GetArrayElementAtIndex(index).FindPropertyRelative("buffId").intValue = id;
                    so.ApplyModifiedProperties();
                    MarkSceneDirty();
                });
            }
            GUILayout.Label("时长", GUILayout.Width(30));
            buffTimeProp.floatValue = EditorGUILayout.FloatField(buffTimeProp.floatValue, GUILayout.Width(46));
            GUILayout.Label("秒", GUILayout.Width(16));
            if (GUILayout.Button("×", GUILayout.Width(22)))
            {
                EditorGUILayout.EndHorizontal();
                RemoveElement(listProp, i);
                so.ApplyModifiedProperties();
                MarkSceneDirty();
                break;
            }
            EditorGUILayout.EndHorizontal();
        }

        if (GUILayout.Button("＋ 添加英雄", GUILayout.Height(20)))
        {
            ShowHeroMenu(id =>
            {
                if (so == null)
                    return;
                var p = so.FindProperty(propName);
                if (p == null)
                    return;
                int n = p.arraySize;
                p.InsertArrayElementAtIndex(n);
                var elem = p.GetArrayElementAtIndex(n);
                elem.FindPropertyRelative("heroId").intValue = id;
                elem.FindPropertyRelative("level").intValue = 1;
                // 插入的元素会复制上一个元素（含其Buff设置），这里重置为不挂Buff
                elem.FindPropertyRelative("buffId").intValue = 0;
                elem.FindPropertyRelative("buffTime").floatValue = WorldManager.DebugBuffDefaultTime;
                so.ApplyModifiedProperties();
                MarkSceneDirty();
            });
        }

        DrawSoldierSection(soldierPropName, accent);

        EditorGUILayout.EndVertical();
    }

    // 士兵列表：兵种下拉（小兵/召唤物/怪物/木桩），数值全部取自 SoldierConfig；删改与武将列表一致
    private void DrawSoldierSection(string propName, Color accent)
    {
        SerializedProperty listProp = so.FindProperty(propName);
        if (listProp == null)
        {
            GameLog.Error($"DebugLineupWindow 未找到字段 {propName}");
            return;
        }

        GUILayout.Space(4);
        Rect titleRect = GUILayoutUtility.GetRect(0, 18);
        EditorGUI.DrawRect(new Rect(titleRect.x, titleRect.y, 3, titleRect.height), accent);
        GUI.Label(new Rect(titleRect.x + 8, titleRect.y, titleRect.width - 8, titleRect.height),
            string.Format("士兵   共 {0} 个", listProp.arraySize), titleStyle);

        for (int i = 0; i < listProp.arraySize; i++)
        {
            SerializedProperty elem = listProp.GetArrayElementAtIndex(i);
            SerializedProperty soldierIdProp = elem.FindPropertyRelative("soldierId");
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(SoldierLabel(soldierIdProp.intValue), EditorStyles.popup))
            {
                int index = i;
                ShowSoldierMenu(id =>
                {
                    if (so == null)
                        return;
                    var p = so.FindProperty(propName);
                    if (p == null || index >= p.arraySize)
                        return;
                    p.GetArrayElementAtIndex(index).FindPropertyRelative("soldierId").intValue = id;
                    so.ApplyModifiedProperties();
                    MarkSceneDirty();
                });
            }
            if (GUILayout.Button("×", GUILayout.Width(22)))
            {
                EditorGUILayout.EndHorizontal();
                RemoveElement(listProp, i);
                so.ApplyModifiedProperties();
                MarkSceneDirty();
                break;
            }
            EditorGUILayout.EndHorizontal();
        }

        if (GUILayout.Button("＋ 添加士兵", GUILayout.Height(20)))
        {
            ShowSoldierMenu(id =>
            {
                if (so == null)
                    return;
                var p = so.FindProperty(propName);
                if (p == null)
                    return;
                int n = p.arraySize;
                p.InsertArrayElementAtIndex(n);
                p.GetArrayElementAtIndex(n).FindPropertyRelative("soldierId").intValue = id;
                so.ApplyModifiedProperties();
                MarkSceneDirty();
            });
        }
    }

    // 阵营色块（颜色统一取自 SysColor）
    private void DrawSideSwatch(int heroId)
    {
        Rect r = GUILayoutUtility.GetRect(12, 18, GUILayout.Width(12));
        EditorGUI.DrawRect(new Rect(r.x + 1, r.y + 3, 10, 12), SysColor.GetSideColor(GetHero(heroId)?.Side ?? 0));
    }

    // 品质色块（颜色统一取自 SysColor，1白 2绿 3浅蓝 4淡紫 5金）
    private void DrawQualitySwatch(int heroId)
    {
        var hero = GetHero(heroId);
        if (hero == null)
            return;
        Rect r = GUILayoutUtility.GetRect(12, 18, GUILayout.Width(12));
        EditorGUI.DrawRect(new Rect(r.x + 1, r.y + 3, 10, 12), SysColor.GetQualityColor(hero.Quality));
    }

    private static HeroItem GetHero(int heroId)
    {
        foreach (var h in GetHeroes())
            if (h.Id == heroId)
                return h;
        return null;
    }

    private static string HeroLabel(int heroId)
    {
        var h = GetHero(heroId);
        if (h != null)
            return string.Format("{0}·{1}  职业{2}  品质{3}  ({4})", h.SideName, h.Name, h.JobName, h.Quality, heroId);
        return heroId > 0 ? ("未知英雄 (" + heroId + ")") : "（未选择）";
    }

    // 弹出按阵营分组的英雄菜单（GenericMenu 的 "/" 路径自动形成子菜单），同阵营内已按品质倒排
    private static void ShowHeroMenu(System.Action<int> onPick)
    {
        var menu = new GenericMenu();
        foreach (var h in GetHeroes())
        {
            int id = h.Id;
            menu.AddItem(new GUIContent(string.Format("{0}/{1}  职业{2}  品质{3} ({4})", h.SideName, h.Name, h.JobName, h.Quality, id)), false, () => onPick(id));
        }
        menu.ShowAsContext();
    }

    // 超出布阵格数量的单位（英雄+士兵）不会被生成，提前提示
    private void DrawLineupWarning()
    {
        if (gm == null)
            return;
        int side1 = gm.debugHeroesSide1.Count + gm.debugSoldiersSide1.Count;
        int side2 = gm.debugHeroesSide2.Count + gm.debugSoldiersSide2.Count;
        int over = Mathf.Max(side1, side2) - GameConst.FormationCellCount;
        if (over > 0)
            EditorGUILayout.HelpBox(
                "布阵格只有 " + GameConst.FormationCellCount + " 格，超出的 " + over + " 个单位不会生成。",
                MessageType.Warning);
    }

    // 删除列表元素：DebugHeroEntry 是自定义可序列化类（引用类型），Unity 的
    // DeleteArrayElementAtIndex 对引用类型元素第一次只会将其置空、不改变数组长度，需再删一次才真正移除。
    private static void RemoveElement(SerializedProperty listProp, int index)
    {
        int sizeBefore = listProp.arraySize;
        listProp.DeleteArrayElementAtIndex(index);
        if (listProp.arraySize == sizeBefore)
            listProp.DeleteArrayElementAtIndex(index);
    }

    private void MarkSceneDirty()
    {
        if (gm == null)
            return;
        var scene = gm.gameObject.scene;
        if (scene.IsValid())
            EditorSceneManager.MarkSceneDirty(scene);
    }

    private void ClearBoth()
    {
        if (so == null)
            return;
        var p1 = so.FindProperty(PropSide1);
        var p2 = so.FindProperty(PropSide2);
        var s1 = so.FindProperty(PropSoldiers1);
        var s2 = so.FindProperty(PropSoldiers2);
        if (p1 != null) p1.ClearArray();
        if (p2 != null) p2.ClearArray();
        if (s1 != null) s1.ClearArray();
        if (s2 != null) s2.ClearArray();
        so.ApplyModifiedProperties();
        MarkSceneDirty();
    }

    // 随机阵容：双方各随机 6 名武将（3 近战=前排 + 3 远程=后排），共 12 名互不重复，等级统一为 1 级
    private void RandomLineup()
    {
        if (so == null)
            return;

        var melee = new List<HeroItem>();
        var ranged = new List<HeroItem>();
        foreach (var h in GetHeroes())
        {
            if (!ConfigManager.IsHeroCard(h.Id) || !HeroConfig.HasConfig(h.Id))
                continue;
            if (HeroSelectionTool.IsRangedHero(HeroConfig.GetConfig(h.Id)))
                ranged.Add(h);
            else
                melee.Add(h);
        }
        if (melee.Count < 6 || ranged.Count < 6)
        {
            GameLog.Warn($"调试阵容：随机阵容至少需要 6 名近战与 6 名远程英雄（当前近战 {melee.Count} / 远程 {ranged.Count}）");
            return;
        }

        Shuffle(melee);
        Shuffle(ranged);

        // 每侧 3 近战(前排) + 3 远程(后排)，两侧共 12 名不重复
        FillSide(so.FindProperty(PropSide1),
            new List<HeroItem> { melee[0], melee[1], melee[2], ranged[0], ranged[1], ranged[2] });
        FillSide(so.FindProperty(PropSide2),
            new List<HeroItem> { melee[3], melee[4], melee[5], ranged[3], ranged[4], ranged[5] });
        so.ApplyModifiedProperties();
        MarkSceneDirty();
        GameLog.Info("调试阵容：已生成随机阵容（甲 6 名 / 乙 6 名，各 3 前排 3 后排）");
    }

    // 用指定英雄覆盖某一侧的调试列表，等级统一 1 级、不挂Buff（新插入元素会复制上一个元素，需显式重置）
    private static void FillSide(SerializedProperty listProp, List<HeroItem> picks)
    {
        if (listProp == null)
            return;
        listProp.ClearArray();
        for (int i = 0; i < picks.Count; i++)
        {
            listProp.InsertArrayElementAtIndex(i);
            var elem = listProp.GetArrayElementAtIndex(i);
            elem.FindPropertyRelative("heroId").intValue = picks[i].Id;
            elem.FindPropertyRelative("level").intValue = 1;
            elem.FindPropertyRelative("buffId").intValue = 0;
            elem.FindPropertyRelative("buffTime").floatValue = WorldManager.DebugBuffDefaultTime;
        }
    }

    // Fisher-Yates 洗牌（使用工程统一的 SysRandom）
    private static void Shuffle(List<HeroItem> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = SysRandom.Range(0, i + 1);
            var tmp = list[i];
            list[i] = list[j];
            list[j] = tmp;
        }
    }

    // 保存场景后进入 Play：GameManager.HasDebugLineup 为真时 WorldManager 会跳过选牌/商店直接开战
    private void StartBattle()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            GameLog.Warn("调试阵容：编辑器正在编译/刷新或已处于运行状态，暂不能开始战斗");
            return;
        }
        if (gm == null)
        {
            GameLog.Warn("调试阵容：当前场景未找到 GameManager");
            return;
        }
        if (!gm.HasDebugLineup())
        {
            GameLog.Warn("调试阵容：左右两侧都没有武将或士兵，无法进入调试战斗");
            return;
        }

        so.ApplyModifiedProperties();
        var scene = gm.gameObject.scene;
        if (scene.IsValid() && !string.IsNullOrEmpty(scene.path))
            EditorSceneManager.SaveScene(scene);
        GameLog.Info(string.Format("调试阵容：进入战斗（甲 {0} 英雄 + {1} 士兵 / 乙 {2} 英雄 + {3} 士兵）",
            gm.debugHeroesSide1.Count, gm.debugSoldiersSide1.Count,
            gm.debugHeroesSide2.Count, gm.debugSoldiersSide2.Count));
        EditorApplication.EnterPlaymode();
    }
}