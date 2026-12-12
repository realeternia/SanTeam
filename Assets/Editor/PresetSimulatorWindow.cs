using System.Collections.Generic;
using System.Linq;
using CommonConfig;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 预设阵容模拟器（菜单：Tools/预设模拟器）。
/// 选择剧本后随机抽 7 个玩家配置（PlayerConfig.Id &lt; 200），直接按各玩家配置里的 FixCardQuota 生成预设名单：
/// 表格每行一个玩家，按品质分列展示名单（Q1/Q2/Q3/Q4Q5，中文名，可能多个），
/// 并把名单能达成的好友组/国家/职业档位各列一组（口径与战斗日志一致：
/// 职业 Lv=同职业人数、国家 Lv=同阵营人数-1、好友 Lv=同组成员数-1，均只显示 Lv≥1）。
/// 「随机 7 个玩家」只换一批玩家，配额始终取配置表原值（如 332 就是 3/3/2）。
/// 生成逻辑直接复用 PlayerAI.BuildPresetCards，与开局实际生成的名单完全一致。
/// </summary>
public class PresetSimulatorWindow : EditorWindow
{
    private const string MenuPath = "Tools/预设模拟器";
    private const int PlayerRowCount = 7;
    private const int RandomPlayerMaxId = 200;

    private class Row
    {
        public PlayerConfig Cfg;
        public int Quota;
        public List<int> Cards = new List<int>();
        public string Q1 = "-";
        public string Q2 = "-";
        public string Q3 = "-";
        public string Q45 = "-";
        public string Friends = "-";
        public string Sides = "-";
        public string Jobs = "-";
    }

    private static readonly float[] ColWidths = { 250f, 220f, 200f, 200f, 170f };
    private static readonly string[] ColTitles = { "玩家 / 配额", "Q1", "Q2", "Q3", "Q4/Q5" };
    private static readonly float[] BondWidths = { 420f, 330f, 330f };

    private GUIStyle cellStyle;
    private GUIStyle headStyle;

    private static List<int> scenarioIds;

    private int scenarioId = GameConst.DefaultScenarioId;
    private readonly List<Row> rows = new List<Row>();
    private Vector2 scroll;

    [MenuItem(MenuPath)]
    private static void Open()
    {
        var win = GetWindow<PresetSimulatorWindow>("预设模拟器");
        win.minSize = new Vector2(1100f, 480f);
    }

    private void OnEnable()
    {
        // 编辑器下统一走 ConfigManager.Init()（含 PostModify），保证品质/阵营/面板与运行时一致
        ConfigManager.Init();
        scenarioId = HeroScenario.CurrentId;
        ApplyScenario();
        if (rows.Count == 0)
            RandomPlayers();
    }

    // 剧本可选项（0 = 老存档口径「剧本1+2并集」，其余取 ScenarioConfig）
    private static List<int> GetScenarioIds()
    {
        if (scenarioIds != null)
            return scenarioIds;
        scenarioIds = new List<int> { HeroScenario.LegacyId };
        foreach (var cfg in ScenarioConfig.ConfigList)
        {
            if (cfg != null && cfg.Id > 0)
                scenarioIds.Add(cfg.Id);
        }
        scenarioIds.Sort();
        return scenarioIds;
    }

    // 切换剧本：重算英雄面板/技能强度，并用新剧本的英雄重建商店池（预设生成只取池内卡）
    private void ApplyScenario()
    {
        if (!HeroScenario.IsValidScenarioId(scenarioId))
            scenarioId = GameConst.DefaultScenarioId;
        HeroScenario.SetCurrent(scenarioId);
        HeroSelectionTool.UpdateHeroPoolCache(HeroScenario.GetHeroIds());
    }

    private void OnGUI()
    {
        InitStyles();
        DrawToolbar();
        if (rows.Count == 0)
        {
            EditorGUILayout.HelpBox("点「随机 7 个玩家(<200)」开始。", MessageType.Info);
            return;
        }
        DrawTable();
        GUILayout.Space(4);
        GUILayout.Label("表头为四位配额码 千位(Q1)+百位(Q2)+十位(Q3)+个位(Q4Q5)。档位口径与战斗日志一致：职业 Lv=同职业人数、国家 Lv=同阵营人数-1（野阵营不参与）、好友 Lv=好友组成员数-1；只统计 Lv≥1 的组合。★=该玩家 Like 命中的好友组/国家/职业。", EditorStyles.miniLabel);
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

        GUILayout.Label("剧本", EditorStyles.miniLabel, GUILayout.Width(32));
        var ids = GetScenarioIds();
        var labels = ids.Select(id => HeroScenario.GetScenarioName(id)).ToArray();
        int cur = Mathf.Max(0, ids.IndexOf(scenarioId));
        int next = EditorGUILayout.Popup(cur, labels, EditorStyles.toolbarPopup, GUILayout.Width(160));
        if (next != cur)
        {
            scenarioId = ids[next];
            ApplyScenario();
            if (rows.Count > 0)
                RebuildAll();
        }

        if (GUILayout.Button("随机 7 个玩家(<200)", EditorStyles.toolbarButton, GUILayout.Width(150)))
            RandomPlayers();
        if (GUILayout.Button("刷新（按配置配额）", EditorStyles.toolbarButton, GUILayout.Width(120)))
            BuildWithConfigQuota();

        GUILayout.FlexibleSpace();
        GUILayout.Label("共 " + rows.Count + " 名玩家", EditorStyles.miniLabel);
        EditorGUILayout.EndHorizontal();
    }

    private void InitStyles()
    {
        if (cellStyle != null)
            return;
        // 编辑器默认 miniLabel 字号偏小，这里统一放大到 12，长文本自动换行
        cellStyle = new GUIStyle(EditorStyles.label) { fontSize = 12, wordWrap = true };
        cellStyle.normal.textColor = new Color(0.82f, 0.85f, 0.9f);
        headStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 12 };
    }

    // 每个玩家占两行：第一行=玩家(配额/打法) + 各品质名单；第二行=好友/国家/职业档位
    private void DrawTable()
    {
        EditorGUILayout.BeginHorizontal();
        for (int i = 0; i < ColTitles.Length; i++)
            GUILayout.Label(ColTitles[i], headStyle, GUILayout.Width(ColWidths[i]));
        EditorGUILayout.EndHorizontal();

        scroll = EditorGUILayout.BeginScrollView(scroll);
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];

            EditorGUILayout.BeginHorizontal();
            DrawCell(string.Format("{0} ({1})  配额{2}({3}张)  [{4}]", row.Cfg.Name, row.Cfg.Id, row.Quota, GetQuotaTotal(row.Quota), row.Cfg.Strategy), 0);
            DrawCell("Q1：" + row.Q1, 1);
            DrawCell("Q2：" + row.Q2, 2);
            DrawCell("Q3：" + row.Q3, 3);
            DrawCell("Q4/Q5：" + row.Q45, 4);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            DrawBondCell("好友：" + row.Friends, 0);
            DrawBondCell("国家：" + row.Sides, 1);
            DrawBondCell("职业：" + row.Jobs, 2);
            EditorGUILayout.EndHorizontal();

            Rect line = GUILayoutUtility.GetRect(0, 1);
            EditorGUI.DrawRect(new Rect(line.x, line.y, position.width, 1), new Color(1f, 1f, 1f, 0.08f));
            GUILayout.Space(2);
        }
        EditorGUILayout.EndScrollView();
    }

    private void DrawCell(string text, int col)
    {
        GUILayout.Label(text, cellStyle, GUILayout.Width(ColWidths[col]));
    }

    private void DrawBondCell(string text, int col)
    {
        GUILayout.Label(text, cellStyle, GUILayout.Width(BondWidths[col]));
    }

    // 随机 7 个玩家（Id<200），并按各玩家配置的固定配额生成预设
    private void RandomPlayers()
    {
        var pool = new List<PlayerConfig>();
        foreach (var cfg in PlayerConfig.ConfigList)
        {
            if (cfg != null && cfg.Id > 0 && cfg.Id < RandomPlayerMaxId)
                pool.Add(cfg);
        }
        if (pool.Count == 0)
        {
            GameLog.Warn("预设模拟器：没有找到 Id<200 的玩家配置");
            return;
        }

        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = SysRandom.Range(0, i + 1);
            var tmp = pool[i];
            pool[i] = pool[j];
            pool[j] = tmp;
        }

        rows.Clear();
        int count = Mathf.Min(PlayerRowCount, pool.Count);
        for (int i = 0; i < count; i++)
            rows.Add(new Row { Cfg = pool[i] });
        BuildWithConfigQuota();
    }

    // 按玩家配置里自带的 FixCardQuota 生成（332 就是 Q1=3/Q2=3/Q4Q5=2，不做随机）
    private void BuildWithConfigQuota()
    {
        foreach (var row in rows)
            row.Quota = row.Cfg.FixCardQuota;
        RebuildAll();
    }

    private void RebuildAll()
    {
        foreach (var row in rows)
            Rebuild(row);
        Repaint();
    }

    // 生成名单并统计各品质分组与好友/国家/职业档位
    private void Rebuild(Row row)
    {
        // 临时用行的配额生成，之后恢复配置原值（避免污染配置对象）
        int original = row.Cfg.FixCardQuota;
        row.Cfg.FixCardQuota = row.Quota;
        row.Cards = PlayerAI.BuildPresetCards(row.Cfg);
        row.Cfg.FixCardQuota = original;

        var q1 = new List<string>();
        var q2 = new List<string>();
        var q3 = new List<string>();
        var q45 = new List<string>();
        var sideCounts = new Dictionary<int, int>();
        var jobCounts = new Dictionary<string, int>();
        foreach (var heroId in row.Cards)
        {
            var heroCfg = HeroConfig.GetConfig(heroId);
            if (heroCfg == null)
                continue;
            int quality = HeroScenario.GetQuality(heroCfg);
            if (quality <= 1)
                q1.Add(heroCfg.Name);
            else if (quality == 2)
                q2.Add(heroCfg.Name);
            else if (quality == 3)
                q3.Add(heroCfg.Name);
            else
                q45.Add(heroCfg.Name);

            int side = HeroScenario.GetSide(heroCfg);
            sideCounts[side] = sideCounts.TryGetValue(side, out var sc) ? sc + 1 : 1;
            if (!string.IsNullOrEmpty(heroCfg.Job))
                jobCounts[heroCfg.Job] = jobCounts.TryGetValue(heroCfg.Job, out var jc) ? jc + 1 : 1;
        }

        row.Q1 = JoinOrDash(q1);
        row.Q2 = JoinOrDash(q2);
        row.Q3 = JoinOrDash(q3);
        row.Q45 = JoinOrDash(q45);

        // 好友组档位：同组名单人数-1（2 人起算 Lv1）
        var friendParts = new List<string>();
        foreach (var group in HeroFriendConfig.ConfigList)
        {
            if (group == null || group.Heros == null)
                continue;
            int memberCount = 0;
            foreach (var heroId in row.Cards)
            {
                if (group.Heros.Contains(heroId))
                    memberCount++;
            }
            if (memberCount >= 2)
                friendParts.Add((IsLiked(row.Cfg.LikeFriend, group.Id) ? "★" : "") + group.Name + "Lv" + (memberCount - 1));
        }
        row.Friends = JoinOrDash(friendParts);

        // 国家档位：同阵营人数-1（野阵营 10 不参与护盾，不显示）
        var sideParts = new List<string>();
        foreach (var kv in sideCounts)
        {
            if (kv.Key <= 0 || kv.Key >= 10 || kv.Value < 2)
                continue;
            var forceCfg = ConfigManager.GetForceConfig(kv.Key);
            string sideName = forceCfg != null ? forceCfg.Name : ("阵营" + kv.Key);
            sideParts.Add((IsLiked(row.Cfg.LikeForce, kv.Key) ? "★" : "") + sideName + "Lv" + (kv.Value - 1));
        }
        row.Sides = JoinOrDash(sideParts);

        // 职业档位：同职业人数（1 人 Lv1，最高 5 档）
        var jobParts = new List<string>();
        foreach (var kv in jobCounts)
        {
            var jobCfg = ConfigManager.GetJobConfig(kv.Key);
            string jobName = jobCfg != null ? jobCfg.Name : kv.Key;
            bool liked = jobCfg != null && IsLiked(row.Cfg.LikeJob, jobCfg.Id);
            jobParts.Add((liked ? "★" : "") + jobName + "Lv" + Mathf.Min(kv.Value, 5));
        }
        row.Jobs = JoinOrDash(jobParts);
    }

    // 该好友组/国家/职业是否命中玩家配置里的 Like（命中时在档位前标★）
    private static bool IsLiked(int[] likes, int id)
    {
        return likes != null && likes.Contains(id);
    }

    // 四位配额码的总张数：千位Q1 + 百位Q2 + 十位Q3 + 个位Q4Q5
    private static int GetQuotaTotal(int quota)
    {
        return (quota / 1000) % 10 + (quota / 100) % 10 + (quota / 10) % 10 + quota % 10;
    }

    private static string JoinOrDash(List<string> parts)
    {
        return parts.Count > 0 ? string.Join("、", parts) : "-";
    }
}
