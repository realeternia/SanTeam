using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CommonConfig;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 七巧板关卡编辑器（菜单：Tools/七巧板关卡编辑器）。
/// 左侧是题目列表，中间是拼图预览（沿用游戏内七巧板的拼图板底色、轮廓色与拼块配色），右侧是可编辑的题目字段与单块数据。
/// 拼图预览里可以直接鼠标左键拖动拼块，Q/E 左右转、F 翻转，拖拽时按 1/3 格自动对齐；
/// 「校验」检查七块是否齐全、总面积是否为 64、块之间是否重叠；「保存到配置」直接重写
/// Assets/Resources/Scripts/Configs/GameTangramConfig_s.cs 里 Load() 的数据行。
/// </summary>
public class TangramLevelEditorWindow : EditorWindow
{
    private const string MenuPath = "Tools/七巧板关卡编辑器";
    private const string ConfigPath = "Assets/Resources/Scripts/Configs/GameTangramConfig_s.cs";
    private const int SlotCount = 7;
    /// <summary>拼块顶点落点格距（1/3 格）</summary>
    private const float SnapStep = 1f / 3f;
    /// <summary>七块面积总和（格²）</summary>
    private const float TotalArea = 64f;
    /// <summary>贴边吸附触发距离（像素）</summary>
    private const float EdgeSnapPixels = 16f;

    private const int TypeLarge = 0;
    private const int TypeMedium = 1;
    private const int TypeSmall = 2;
    private const int TypeSquare = 3;
    private const int TypeParallelogram = 4;

    private static readonly string[] TypeNames = { "大三角", "中三角", "小三角", "正方形", "平行四边形" };
    /// <summary>七块标准配置（与大三角各 2 块、中/小三角与正方形/平行四边形各若干一致）</summary>
    private static readonly int[] RequireCount = { 2, 1, 2, 1, 1 };

    // 重心在原点的标准拼块顶点（单位：格），与 StudentTangramView 一致
    private static readonly Vector2[] CenteredLarge =
    {
        new Vector2(-4f / 3f, -4f), new Vector2(-4f / 3f, 4f), new Vector2(8f / 3f, 0f)
    };
    private static readonly Vector2[] CenteredMedium =
    {
        new Vector2(-8f / 3f, -4f / 3f), new Vector2(4f / 3f, -4f / 3f), new Vector2(4f / 3f, 8f / 3f)
    };
    private static readonly Vector2[] CenteredSmall =
    {
        new Vector2(-2f, -2f / 3f), new Vector2(2f, -2f / 3f), new Vector2(0f, 4f / 3f)
    };
    private static readonly Vector2[] CenteredSquare =
    {
        new Vector2(-2f, 0f), new Vector2(0f, -2f), new Vector2(2f, 0f), new Vector2(0f, 2f)
    };
    private static readonly Vector2[] CenteredParallelogram =
    {
        new Vector2(-3f, -1f), new Vector2(1f, -1f), new Vector2(3f, 1f), new Vector2(-1f, 1f)
    };

    /// <summary>新建题目用的默认摆法（与 30001 正方形一致，保证开局就是可通关的题）</summary>
    private static readonly string[] DefaultSlots =
    {
        "0,1.3333,4,0", "0,4,6.6667,270", "1,6.6667,1.3333,0", "2,4,2.6667,0",
        "2,7.3333,6,90", "3,6,4,0", "4,3,1,0"
    };

    private class SlotData
    {
        public int type;
        public float cx;
        public float cy;
        public int rot;
        public bool flipped;
    }

    private class LevelData
    {
        public int id;
        public string name = "";
        public int difficulty = 1;
        public int techPoints = 1;
        public string remark = "";
        public SlotData[] slots = new SlotData[SlotCount];
    }

    private readonly List<LevelData> levels = new List<LevelData>();
    private int selectedIndex = -1;
    private int selectedSlot = -1;
    private bool snapGrid = true;
    /// <summary>贴边吸附：拖动时把拼块顶点/边中点吸附到其它拼块的顶点/边中点，便于严丝合缝拼上</summary>
    private bool snapEdge = true;
    private bool showGhost = true;
    private bool showTypeLabel = true;
    /// <summary>游戏内轮廓预览：只画游戏里「未放置」时的整片目标剪影（块间无缝）</summary>
    private bool gamePreview;

    private string parseError = "";
    private bool dirty;
    private string statusMessage = "";
    private MessageType statusType = MessageType.Info;

    private Vector2 listScroll;
    private Vector2 inspectorScroll;

    // 预览相关（每帧 OnGUI 计算）
    private Rect boardRect;
    private float boardScale = 1f;
    private Vector2 boardCenterGrid;
    private Vector2 boardCenterGui;
    private readonly List<Vector2[]> slotGuiPolys = new List<Vector2[]>();

    // 拖拽状态
    private bool dragging;
    private Vector2 dragGrabGrid;
    private Vector2 dragRaw;
    private readonly List<Vector2> targetAnchors = new List<Vector2>();

    private GUIStyle sectionStyle;
    private GUIStyle pieceLabelStyle;
    private GUIStyle hintStyle;

    [MenuItem(MenuPath, false, 200)]
    private static void Open()
    {
        var win = GetWindow<TangramLevelEditorWindow>("七巧板关卡编辑器");
        win.minSize = new Vector2(1020f, 620f);
        win.Reload();
        win.Show();
    }

    private void OnEnable()
    {
        if (levels.Count == 0)
            Reload();
    }

    private void OnDisable()
    {
        if (dirty && levels.Count > 0)
            GameLog.Warn("七巧板关卡编辑器：存在未保存的修改（重新打开窗口会以配置文件为准）。");
    }

    // ---------------- 数据读写 ----------------

    /// <summary>从配置表重新载入（丢弃窗口内未保存的修改）。</summary>
    private void Reload()
    {
        levels.Clear();
        parseError = "";
        dirty = false;
        selectedSlot = -1;

        if (!File.Exists(ConfigPath))
        {
            parseError = "找不到配置文件：" + ConfigPath;
            selectedIndex = -1;
            return;
        }

        string text = File.ReadAllText(ConfigPath);
        ParseConfigText(text);

        levels.Sort((a, b) => a.id.CompareTo(b.id));
        selectedIndex = levels.Count > 0 ? Mathf.Clamp(selectedIndex, 0, levels.Count - 1) : -1;
        if (levels.Count > 0 && selectedIndex < 0)
            selectedIndex = 0;

        SetStatus(parseError.Length > 0 ? parseError : string.Format("已载入 {0} 关", levels.Count),
            parseError.Length > 0 ? MessageType.Error : MessageType.Info);
        Repaint();
    }

    /// <summary>解析 GameTangramConfig_s.cs 中 Load() 里的 config[Id] = new GameTangramConfig(...) 数据行。</summary>
    private void ParseConfigText(string text)
    {
        string[] lines = text.Replace("\r\n", "\n").Split('\n');
        var pendingRemark = new List<string>();
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            string trimmed = line.Trim();
            if (trimmed.StartsWith("//", StringComparison.Ordinal))
            {
                pendingRemark.Add(trimmed.Substring(2).Trim());
                continue;
            }

            if (trimmed.IndexOf("new GameTangramConfig(", StringComparison.Ordinal) < 0)
            {
                if (trimmed.Length > 0)
                    pendingRemark.Clear();
                continue;
            }

            // 数据行可能跨多行，拼到 ); 结束
            var entry = new StringBuilder(trimmed);
            while (entry.ToString().IndexOf(");", StringComparison.Ordinal) < 0 && i + 1 < lines.Length)
            {
                i++;
                entry.Append(' ').Append(lines[i].Trim());
            }

            var level = ParseEntry(entry.ToString());
            if (level == null)
            {
                parseError = "第 " + (i + 1) + " 行数据解析失败：" + entry;
                GameLog.Error("七巧板关卡编辑器：" + parseError);
                continue;
            }
            level.remark = string.Join(" ", pendingRemark.ToArray());
            pendingRemark.Clear();
            levels.Add(level);
        }
    }

    /// <summary>解析一条 "new GameTangramConfig(id, "名字", 难度, 科技点, 七块...)"。</summary>
    private LevelData ParseEntry(string entry)
    {
        int open = entry.IndexOf('(');
        if (open < 0)
            return null;
        string body = entry.Substring(open + 1);

        var tokens = new List<string>();
        int i2 = 0;
        while (i2 < body.Length)
        {
            char c = body[i2];
            if (c == ')' || c == ';')
                break;
            if (c == ',' || char.IsWhiteSpace(c))
            {
                i2++;
                continue;
            }
            if (c == '"')
            {
                var sb = new StringBuilder();
                i2++;
                while (i2 < body.Length && body[i2] != '"')
                {
                    if (body[i2] == '\\' && i2 + 1 < body.Length)
                    {
                        i2++;
                        sb.Append(body[i2]);
                    }
                    else
                    {
                        sb.Append(body[i2]);
                    }
                    i2++;
                }
                i2++;
                tokens.Add(sb.ToString());
                continue;
            }
            int start = i2;
            while (i2 < body.Length && body[i2] != ',' && body[i2] != ')' && body[i2] != ';')
                i2++;
            tokens.Add(body.Substring(start, i2 - start).Trim());
        }

        if (tokens.Count < 4 + SlotCount)
            return null;

        int id, difficulty, techPoints;
        if (!int.TryParse(tokens[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out id)
            || !int.TryParse(tokens[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out difficulty)
            || !int.TryParse(tokens[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out techPoints))
            return null;

        var level = new LevelData
        {
            id = id,
            name = tokens[1],
            difficulty = Mathf.Clamp(difficulty, 1, 5),
            techPoints = techPoints
        };
        for (int i = 0; i < SlotCount; i++)
        {
            level.slots[i] = ParseSlotText(tokens[4 + i]);
            if (level.slots[i] == null)
                return null;
        }
        return level;
    }

    /// <summary>解析单块 "类型,cx,cy,旋转[,翻转]"，失败返回 null。</summary>
    private static SlotData ParseSlotText(string text)
    {
        if (string.IsNullOrEmpty(text))
            return null;
        string[] p = text.Split(',');
        if (p.Length != 4 && p.Length != 5)
            return null;

        int type;
        float cx, cy, rot;
        int flipped = 0;
        if (!int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out type)
            || !float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out cx)
            || !float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out cy)
            || !float.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out rot)
            || (p.Length == 5 && !int.TryParse(p[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out flipped)))
            return null;

        return new SlotData
        {
            type = Mathf.Clamp(type, TypeLarge, TypeParallelogram),
            cx = cx,
            cy = cy,
            rot = Mathf.RoundToInt(rot),
            flipped = flipped != 0
        };
    }

    /// <summary>把窗口内的关卡数据写回配置文件（只替换 Load() 里的数据段，保留其它代码与注释）。</summary>
    private void SaveToConfig()
    {
        var validate = ValidateAll();
        if (!validate.ok)
        {
            bool ok = EditorUtility.DisplayDialog("校验未通过",
                validate.message + "\n\n仍然写入配置文件？", "仍然保存", "取消");
            if (!ok)
            {
                SetStatus("已取消保存：" + validate.message, MessageType.Warning);
                return;
            }
        }

        string text = File.ReadAllText(ConfigPath);
        int loadIdx = text.IndexOf("public static void Load()", StringComparison.Ordinal);
        int clearIdx = loadIdx < 0 ? -1 : text.IndexOf("config.Clear();", loadIdx, StringComparison.Ordinal);
        int rebuildIdx = clearIdx < 0 ? -1 : text.IndexOf("RebuildIndex();", clearIdx, StringComparison.Ordinal);
        if (loadIdx < 0 || clearIdx < 0 || rebuildIdx < 0)
        {
            SetStatus("配置结构未识别（找不到 Load()/config.Clear()/RebuildIndex()），未写入", MessageType.Error);
            return;
        }

        levels.Sort((a, b) => a.id.CompareTo(b.id));

        var body = new StringBuilder();
        body.Append("            config.Clear();\n");
        for (int i = 0; i < levels.Count; i++)
        {
            var lv = levels[i];
            if (!string.IsNullOrEmpty(lv.remark))
                body.Append("            // ").Append(lv.remark.Replace("\n", " ")).Append('\n');
            body.AppendFormat(CultureInfo.InvariantCulture,
                "            config[{0}] = new GameTangramConfig({0}, \"{1}\", {2}, {3},\n",
                lv.id, Escape(lv.name), lv.difficulty, lv.techPoints);

            var slotTexts = new string[SlotCount];
            for (int s = 0; s < SlotCount; s++)
                slotTexts[s] = "\"" + FormatSlot(lv.slots[s]) + "\"";

            body.Append("                ");
            body.Append(string.Join(", ", slotTexts, 0, 4));
            body.Append(",\n                ");
            body.Append(string.Join(", ", slotTexts, 4, 3));
            body.Append(");\n");
        }
        body.Append('\n');
        body.Append("            RebuildIndex();");

        string head = text.Substring(0, clearIdx);
        string tail = text.Substring(rebuildIdx + "RebuildIndex();".Length);
        string result = head + body + tail;

        bool hasBom = HasUtf8Bom(ConfigPath);
        File.WriteAllText(ConfigPath, result, new UTF8Encoding(hasBom));
        AssetDatabase.ImportAsset(ConfigPath, ImportAssetOptions.ForceUpdate);
        // 让运行时代码读到最新数据（选关列表、题库都在运行时从配置读）
        GameTangramConfig.Load();

        dirty = false;
        SetStatus(string.Format("已保存 {0} 关到 {1}", levels.Count, ConfigPath), MessageType.Info);
        AssetDatabase.Refresh();
        Repaint();
    }

    private static bool HasUtf8Bom(string path)
    {
        var bytes = File.ReadAllBytes(path);
        return bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
    }

    private static string Escape(string s)
    {
        return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    private static string FormatSlot(SlotData s)
    {
        string result = string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3}",
            s.type, FormatCoord(s.cx), FormatCoord(s.cy), s.rot);
        if (s.flipped)
            result += ",1";
        return result;
    }

    private static string FormatCoord(float v)
    {
        string s = v.ToString("0.######", CultureInfo.InvariantCulture);
        return s == "-0" ? "0" : s;
    }

    // ---------------- 校验 ----------------

    private struct ValidateResult
    {
        public bool ok;
        public string message;
    }

    /// <summary>校验七块是否齐全、总面积、块间是否重叠；返回是否可保存及说明。</summary>
    private ValidateResult ValidateAll()
    {
        var result = new ValidateResult { ok = true, message = "" };
        if (levels.Count == 0)
        {
            result.ok = false;
            result.message = "没有任何关卡";
            return result;
        }

        var usedIds = new HashSet<int>();
        for (int i = 0; i < levels.Count; i++)
        {
            var lv = levels[i];
            if (!usedIds.Add(lv.id))
            {
                result.ok = false;
                result.message = string.Format("关卡 Id {0} 重复", lv.id);
                return result;
            }
            string err = ValidateLevel(lv);
            if (err.Length > 0)
            {
                result.ok = false;
                result.message = string.Format("关卡 {0}[{1}]：{2}", lv.id, lv.name, err);
                return result;
            }
        }
        return result;
    }

    /// <summary>校验单关，返回空串表示通过。</summary>
    private static string ValidateLevel(LevelData lv)
    {
        var counts = new int[TypeNames.Length];
        float area = 0f;
        var polys = new Vector2[SlotCount][];
        for (int i = 0; i < SlotCount; i++)
        {
            var slot = lv.slots[i];
            if (slot == null)
                return string.Format("第 {0} 块数据为空", i + 1);
            counts[slot.type]++;
            polys[i] = SlotPoints(slot);
            area += Mathf.Abs(PolygonArea(polys[i]));
        }

        for (int t = 0; t < counts.Length; t++)
        {
            if (counts[t] != RequireCount[t])
                return string.Format("{0} 数量为 {1}，应为 {2}", TypeNames[t], counts[t], RequireCount[t]);
        }

        if (Mathf.Abs(area - TotalArea) > 0.05f)
            return string.Format("总面积 {0:0.##}，应为 {1:0.##}", area, TotalArea);

        for (int i = 0; i < SlotCount; i++)
        {
            for (int j = i + 1; j < SlotCount; j++)
            {
                if (PolygonsOverlap(polys[i], polys[j]))
                    return string.Format("第 {0} 块与第 {1} 块重叠", i + 1, j + 1);
            }
        }
        return "";
    }

    /// <summary>凸多边形分离轴检测：容差内相切不算重叠。</summary>
    private static bool PolygonsOverlap(Vector2[] a, Vector2[] b)
    {
        return OverlapOnAxes(a, b) && OverlapOnAxes(b, a);
    }

    private static bool OverlapOnAxes(Vector2[] from, Vector2[] other)
    {
        for (int i = 0; i < from.Length; i++)
        {
            Vector2 p1 = from[i];
            Vector2 p2 = from[(i + 1) % from.Length];
            Vector2 n = new Vector2(p2.y - p1.y, p1.x - p2.x);
            float len = n.magnitude;
            if (len < 1e-6f)
                continue;
            n /= len;

            float minA = float.MaxValue, maxA = float.MinValue;
            float minB = float.MaxValue, maxB = float.MinValue;
            for (int k = 0; k < from.Length; k++)
            {
                float d = Vector2.Dot(from[k], n);
                minA = Mathf.Min(minA, d);
                maxA = Mathf.Max(maxA, d);
            }
            for (int k = 0; k < other.Length; k++)
            {
                float d = Vector2.Dot(other[k], n);
                minB = Mathf.Min(minB, d);
                maxB = Mathf.Max(maxB, d);
            }
            if (maxA <= minB + 0.02f || maxB <= minA + 0.02f)
                return false;
        }
        return true;
    }

    private static float PolygonArea(Vector2[] points)
    {
        float sum = 0f;
        for (int i = 0; i < points.Length; i++)
            sum += points[i].x * points[(i + 1) % points.Length].y - points[(i + 1) % points.Length].x * points[i].y;
        return sum * 0.5f;
    }

    // ---------------- 自动微调 ----------------

    /// <summary>
    /// 自动微调：把互相重叠的拼块沿「最小分离方向」各退一半，重复到不再重叠为止。
    /// 只处理小误差（默认 ≤0.35 格，通常是坐标只保留 4 位小数带来的舍入重叠），
    /// 超过上限或微调后仍不通过则整关还原，避免把题目改坏。
    /// </summary>
    private void AutoNudge()
    {
        var level = CurrentLevel;
        if (level == null)
            return;

        var backup = new SlotData[SlotCount];
        for (int i = 0; i < SlotCount; i++)
            backup[i] = CloneSlot(level.slots[i]);

        const float threshold = 0.02f;   // 与校验容差一致：小于该值视为相切，不算重叠
        const float maxPenetration = 0.35f;
        const float extra = 0.002f;

        int moves = 0;
        float totalMove = 0f;
        string failMessage = "";

        for (int iter = 0; iter < 400; iter++)
        {
            bool movedThisRound = false;
            for (int i = 0; i < SlotCount && !movedThisRound; i++)
            {
                for (int j = i + 1; j < SlotCount; j++)
                {
                    Vector2 mtv;
                    float depth;
                    if (!ComputeMTV(SlotPoints(level.slots[i]), SlotPoints(level.slots[j]), threshold, out mtv, out depth))
                        continue;

                    if (depth > maxPenetration)
                    {
                        failMessage = string.Format("第 {0} 块与第 {1} 块重叠 {2:0.###} 格，超过自动微调上限 {3} 格",
                            i + 1, j + 1, depth, maxPenetration);
                        break;
                    }

                    Vector2 step = mtv.normalized * (depth * 0.5f + extra);
                    level.slots[i].cx -= step.x;
                    level.slots[i].cy -= step.y;
                    level.slots[j].cx += step.x;
                    level.slots[j].cy += step.y;
                    moves++;
                    totalMove += step.magnitude * 2f;
                    movedThisRound = true;
                    break;
                }
            }
            if (failMessage.Length > 0 || !movedThisRound)
                break;
        }

        if (failMessage.Length > 0)
        {
            RestoreSlots(level, backup);
            SetStatus(failMessage + "，需要手动调整", MessageType.Error);
            Repaint();
            return;
        }

        // 抹掉浮点噪声，避免坐标越调越脏
        for (int i = 0; i < SlotCount; i++)
        {
            level.slots[i].cx = Mathf.Round(level.slots[i].cx * 10000f) / 10000f;
            level.slots[i].cy = Mathf.Round(level.slots[i].cy * 10000f) / 10000f;
        }

        string error = ValidateLevel(level);
        if (error.Length > 0)
        {
            RestoreSlots(level, backup);
            SetStatus("自动微调未成功（" + error + "），已还原", MessageType.Error);
        }
        else if (moves == 0)
        {
            SetStatus("没有检测到重叠，无需微调", MessageType.Info);
        }
        else
        {
            dirty = true;
            SetStatus(string.Format("自动微调完成：调整 {0} 次，累计位移 {1:0.####} 格", moves, totalMove), MessageType.Info);
        }
        Repaint();
    }

    private static void RestoreSlots(LevelData level, SlotData[] backup)
    {
        for (int i = 0; i < SlotCount; i++)
            level.slots[i] = CloneSlot(backup[i]);
    }

    /// <summary>计算两块之间的最小平移向量（SAT），重叠深度不超过 threshold 时视为不重叠。</summary>
    private static bool ComputeMTV(Vector2[] a, Vector2[] b, float threshold, out Vector2 mtv, out float depth)
    {
        mtv = Vector2.zero;
        depth = float.MaxValue;
        if (!ScanAxes(a, b, threshold, ref mtv, ref depth))
            return false;
        if (!ScanAxes(b, a, threshold, ref mtv, ref depth))
            return false;
        return depth < float.MaxValue && depth > threshold;
    }

    private static bool ScanAxes(Vector2[] from, Vector2[] other, float threshold, ref Vector2 mtv, ref float depth)
    {
        for (int i = 0; i < from.Length; i++)
        {
            Vector2 p1 = from[i];
            Vector2 p2 = from[(i + 1) % from.Length];
            Vector2 n = new Vector2(p2.y - p1.y, p1.x - p2.x);
            float len = n.magnitude;
            if (len < 1e-6f)
                continue;
            n /= len;

            float minA = float.MaxValue, maxA = float.MinValue;
            float minB = float.MaxValue, maxB = float.MinValue;
            for (int k = 0; k < from.Length; k++)
            {
                float d = Vector2.Dot(from[k], n);
                minA = Mathf.Min(minA, d);
                maxA = Mathf.Max(maxA, d);
            }
            for (int k = 0; k < other.Length; k++)
            {
                float d = Vector2.Dot(other[k], n);
                minB = Mathf.Min(minB, d);
                maxB = Mathf.Max(maxB, d);
            }

            float overlap = Mathf.Min(maxA, maxB) - Mathf.Max(minA, minB);
            if (overlap <= threshold)
                return false;   // 该轴已分离

            if (overlap < depth)
            {
                depth = overlap;
                float ca = Vector2.Dot(Centroid(from), n);
                float cb = Vector2.Dot(Centroid(other), n);
                mtv = (cb >= ca ? n : -n) * overlap;
            }
        }
        return true;
    }

    // ---------------- 界面 ----------------

    private void OnGUI()
    {
        EnsureStyles();
        DrawToolbar();

        if (parseError.Length > 0)
        {
            EditorGUILayout.HelpBox(parseError, MessageType.Error);
            return;
        }

        EditorGUILayout.BeginHorizontal();
        DrawLevelList();
        DrawPreviewArea();
        DrawInspector();
        EditorGUILayout.EndHorizontal();

        DrawStatusBar();
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

        if (GUILayout.Button("重新载入", EditorStyles.toolbarButton, GUILayout.Width(70)))
        {
            if (!dirty || EditorUtility.DisplayDialog("重新载入", "将丢弃窗口内未保存的修改，继续？", "重新载入", "取消"))
                Reload();
        }

        using (new EditorGUI.DisabledScope(selectedIndex < 0 || selectedIndex >= levels.Count))
        {
            if (GUILayout.Button("新增关卡", EditorStyles.toolbarButton, GUILayout.Width(70)))
                AddLevel(false);
            if (GUILayout.Button("复制关卡", EditorStyles.toolbarButton, GUILayout.Width(70)))
                AddLevel(true);
            if (GUILayout.Button("删除关卡", EditorStyles.toolbarButton, GUILayout.Width(70)))
                DeleteLevel();
        }

        GUILayout.Space(12f);
        snapGrid = GUILayout.Toggle(snapGrid, "1/3 格对齐", EditorStyles.toolbarButton, GUILayout.Width(90));
        snapEdge = GUILayout.Toggle(snapEdge, "贴边吸附", EditorStyles.toolbarButton, GUILayout.Width(70));
        showGhost = GUILayout.Toggle(showGhost, "显示轮廓", EditorStyles.toolbarButton, GUILayout.Width(70));
        showTypeLabel = GUILayout.Toggle(showTypeLabel, "显示编号", EditorStyles.toolbarButton, GUILayout.Width(70));
        gamePreview = GUILayout.Toggle(gamePreview, "游戏内轮廓", EditorStyles.toolbarButton, GUILayout.Width(90));

        GUILayout.FlexibleSpace();
        GUI.backgroundColor = dirty ? new Color(1f, 0.85f, 0.4f) : Color.white;
        if (GUILayout.Button(dirty ? "保存到配置 *" : "保存到配置", EditorStyles.toolbarButton, GUILayout.Width(110)))
            SaveToConfig();
        GUI.backgroundColor = Color.white;

        EditorGUILayout.EndHorizontal();
    }

    private void DrawLevelList()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(180f));
        EditorGUILayout.LabelField("题目列表", EditorStyles.boldLabel);

        listScroll = EditorGUILayout.BeginScrollView(listScroll, EditorStyles.helpBox, GUILayout.ExpandHeight(true));
        for (int i = 0; i < levels.Count; i++)
        {
            var lv = levels[i];
            string label = string.Format("{0} {1}", lv.id, lv.name);
            var style = new GUIStyle(EditorStyles.label)
            {
                normal = { textColor = i == selectedIndex ? new Color(1f, 0.85f, 0.3f) : EditorStyles.label.normal.textColor },
                wordWrap = false
            };
            if (GUILayout.Button(label, style, GUILayout.Height(22f)))
            {
                selectedIndex = i;
                selectedSlot = -1;
                dragging = false;
                GUI.FocusControl(null);
            }
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    private void DrawPreviewArea()
    {
        EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true));
        EditorGUILayout.LabelField("拼图预览（左键拖动 / Q 左转 / E 右转 / F 翻转）", EditorStyles.boldLabel);

        Rect rect = GUILayoutUtility.GetRect(100f, 100f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        if (rect.width < 10f || rect.height < 10f)
        {
            EditorGUILayout.EndVertical();
            return;
        }

        boardRect = new Rect(rect.x + 4f, rect.y + 4f, rect.width - 8f, rect.height - 8f);
        DrawBoard(boardRect);
        HandleBoardEvents(boardRect);

        EditorGUILayout.EndVertical();
    }

    /// <summary>画拼图板：底部底色、题目轮廓（灰）、七个拼块（按类型配色）、当前选中块高亮。</summary>
    private void DrawBoard(Rect rect)
    {
        EditorGUI.DrawRect(rect, SysColor.Tangram.BoardBg);

        var level = CurrentLevel;
        if (level == null)
        {
            GUI.Label(rect, "没有题目", EditorStyles.centeredGreyMiniLabel);
            slotGuiPolys.Clear();
            return;
        }

        // 计算网格包围盒，等比缩放到面板内
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        var gridPolys = new Vector2[SlotCount][];
        for (int i = 0; i < SlotCount; i++)
        {
            gridPolys[i] = level.slots[i] != null ? SlotPoints(level.slots[i]) : new Vector2[0];
            for (int k = 0; k < gridPolys[i].Length; k++)
            {
                minX = Mathf.Min(minX, gridPolys[i][k].x);
                minY = Mathf.Min(minY, gridPolys[i][k].y);
                maxX = Mathf.Max(maxX, gridPolys[i][k].x);
                maxY = Mathf.Max(maxY, gridPolys[i][k].y);
            }
        }

        boardCenterGrid = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
        boardCenterGui = new Vector2(rect.center.x, rect.center.y);

        float width = Mathf.Max(0.001f, maxX - minX);
        float height = Mathf.Max(0.001f, maxY - minY);
        boardScale = Mathf.Min(rect.width * 0.86f / width, rect.height * 0.86f / height);

        slotGuiPolys.Clear();
        for (int i = 0; i < SlotCount; i++)
            slotGuiPolys.Add(GridToGui(gridPolys[i]));

        if (gamePreview)
        {
            DrawGameGhost(rect);
            return;
        }

        Handles.BeginGUI();

        // 题目轮廓（灰）
        if (showGhost)
        {
            var ghostColor = SysColor.Tangram.Ghost;
            ghostColor.a = 0.35f;
            Handles.color = ghostColor;
            for (int i = 0; i < slotGuiPolys.Count; i++)
            {
                if (slotGuiPolys[i].Length >= 3)
                    Handles.DrawAAConvexPolygon(ToVec3(slotGuiPolys[i]));
            }
        }

        // 七个拼块
        for (int i = 0; i < slotGuiPolys.Count; i++)
        {
            var poly = slotGuiPolys[i];
            if (poly.Length < 3)
                continue;

            bool selected = i == selectedSlot;
            var color = PieceColor(level.slots[i].type);
            color.a = selected ? 1f : 0.82f;
            Handles.color = color;
            Handles.DrawAAConvexPolygon(ToVec3(poly));

            var outline = selected ? Color.white : new Color(0f, 0f, 0f, 0.55f);
            Handles.color = outline;
            Handles.DrawAAPolyLine(selected ? 3f : 1.5f, ToVec3(CloseLoop(poly)));
        }

        Handles.EndGUI();

        // 编号
        if (showTypeLabel)
        {
            for (int i = 0; i < slotGuiPolys.Count; i++)
            {
                var poly = slotGuiPolys[i];
                if (poly.Length < 3)
                    continue;
                Vector2 c = Centroid(poly);
                var labelRect = new Rect(c.x - 12f, c.y - 8f, 24f, 16f);
                var oldColor = GUI.color;
                GUI.color = i == selectedSlot ? Color.white : new Color(1f, 1f, 1f, 0.75f);
                GUI.Label(labelRect, (i + 1).ToString(), pieceLabelStyle);
                GUI.color = oldColor;
            }
        }
    }

    /// <summary>
    /// 预览游戏里「一块都没放」时的目标轮廓：游戏是把七个目标格合成一张同色网格画出来的，
    /// 块与块之间没有描边缝；这里把半透明轮廓与底色合成成不透明色，再用同色描边盖住抗锯齿缝来还原。
    /// </summary>
    private void DrawGameGhost(Rect rect)
    {
        var ghost = SysColor.Tangram.Ghost;
        var bg = SysColor.Tangram.BoardBg;
        var silhouette = new Color(
            bg.r * (1f - ghost.a) + ghost.r * ghost.a,
            bg.g * (1f - ghost.a) + ghost.g * ghost.a,
            bg.b * (1f - ghost.a) + ghost.b * ghost.a,
            1f);

        Handles.BeginGUI();
        for (int i = 0; i < slotGuiPolys.Count; i++)
        {
            var poly = slotGuiPolys[i];
            if (poly.Length < 3)
                continue;
            Handles.color = silhouette;
            Handles.DrawAAConvexPolygon(ToVec3(poly));
            Handles.color = silhouette;
            Handles.DrawAAPolyLine(3f, ToVec3(CloseLoop(poly)));
        }
        Handles.EndGUI();

        var oldColor = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, 0.7f);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 8f, rect.width - 20f, 22f),
            "游戏内「未放置」轮廓预览（整片剪影，块间无缝）", EditorStyles.boldLabel);
        GUI.color = oldColor;
    }

    /// <summary>预览区鼠标交互：点选、拖动（1/3 格对齐）、快捷键旋转翻转。</summary>
    private void HandleBoardEvents(Rect rect)
    {
        var level = CurrentLevel;
        if (level == null || gamePreview)
            return;

        Event e = Event.current;
        if (e == null)
            return;

        if (e.type == EventType.MouseDown && e.button == 0 && rect.Contains(e.mousePosition))
        {
            Vector2 grid = GuiToGrid(e.mousePosition);
            int hit = HitTest(grid);
            if (hit >= 0)
            {
                selectedSlot = hit;
                dragging = true;
                dragGrabGrid = grid;
                dragRaw = new Vector2(level.slots[hit].cx, level.slots[hit].cy);
            }
            else
            {
                selectedSlot = -1;
                dragging = false;
            }
            GUI.FocusControl(null);
            e.Use();
            Repaint();
            return;
        }

        if (e.type == EventType.MouseDrag && dragging && selectedSlot >= 0)
        {
            Vector2 grid = GuiToGrid(e.mousePosition);
            Vector2 delta = grid - dragGrabGrid;
            dragGrabGrid = grid;
            // 记录未对齐的原始位置，避免每帧对齐导致小位移被抹掉
            dragRaw += delta;
            var slot = level.slots[selectedSlot];
            Vector2 snapped = SnapDragPosition(level, selectedSlot, dragRaw);
            slot.cx = snapped.x;
            slot.cy = snapped.y;
            dirty = true;
            e.Use();
            Repaint();
            return;
        }

        if (e.type == EventType.MouseUp && dragging)
        {
            dragging = false;
            e.Use();
            return;
        }

        if (e.type == EventType.KeyDown && focusedWindow == this)
        {
            if (e.keyCode == KeyCode.Q)
            {
                RotateSelected(45);
                e.Use();
            }
            else if (e.keyCode == KeyCode.E)
            {
                RotateSelected(-45);
                e.Use();
            }
            else if (e.keyCode == KeyCode.F)
            {
                FlipSelected();
                e.Use();
            }
        }
    }

    private int HitTest(Vector2 grid)
    {
        var level = CurrentLevel;
        if (level == null)
            return -1;
        // 后画的在上层，倒序命中
        for (int i = SlotCount - 1; i >= 0; i--)
        {
            if (level.slots[i] != null && PointInPolygon(grid, SlotPoints(level.slots[i])))
                return i;
        }
        return -1;
    }

    private static bool PointInPolygon(Vector2 p, Vector2[] poly)
    {
        bool inside = false;
        int j = poly.Length - 1;
        for (int i = 0; i < poly.Length; i++)
        {
            if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                inside = !inside;
            j = i;
        }
        return inside;
    }

    private void DrawInspector()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(330f));
        inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll, GUILayout.ExpandHeight(true));

        var level = CurrentLevel;
        if (level == null)
        {
            EditorGUILayout.HelpBox("请选择或新增一个关卡。", MessageType.Info);
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            return;
        }

        EditorGUILayout.LabelField("关卡数据", sectionStyle);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        int newId = EditorGUILayout.IntField("Id（序列）", level.id);
        if (newId != level.id)
        {
            level.id = newId;
            dirty = true;
        }
        string newName = EditorGUILayout.TextField("题目名字", level.name);
        if (newName != level.name)
        {
            level.name = newName;
            dirty = true;
        }
        int newDiff = EditorGUILayout.IntSlider("难度（星）", level.difficulty, 1, 5);
        if (newDiff != level.difficulty)
        {
            level.difficulty = newDiff;
            dirty = true;
        }
        int newTech = EditorGUILayout.IntField("首通科技点", level.techPoints);
        if (newTech != level.techPoints)
        {
            level.techPoints = newTech;
            dirty = true;
        }
        string newRemark = EditorGUILayout.TextField("备注（写入为 // 注释）", level.remark);
        if (newRemark != level.remark)
        {
            level.remark = newRemark;
            dirty = true;
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("拼块（点选预览里的拼块，或点下面的编号）", sectionStyle);
        EditorGUILayout.BeginHorizontal();
        for (int i = 0; i < SlotCount; i++)
        {
            var oldBg = GUI.backgroundColor;
            GUI.backgroundColor = i == selectedSlot ? new Color(1f, 0.85f, 0.35f) : Color.white;
            if (GUILayout.Button((i + 1).ToString(), GUILayout.Width(30f), GUILayout.Height(22f)))
                selectedSlot = i;
            GUI.backgroundColor = oldBg;
        }
        EditorGUILayout.EndHorizontal();

        if (selectedSlot >= 0 && selectedSlot < SlotCount)
        {
            var slot = level.slots[selectedSlot];
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            int newType = EditorGUILayout.Popup("类型", slot.type, TypeNames);
            if (newType != slot.type)
            {
                slot.type = newType;
                dirty = true;
            }
            float newCx = EditorGUILayout.FloatField("重心 X（格）", slot.cx);
            if (!Mathf.Approximately(newCx, slot.cx))
            {
                slot.cx = newCx;
                dirty = true;
            }
            float newCy = EditorGUILayout.FloatField("重心 Y（格）", slot.cy);
            if (!Mathf.Approximately(newCy, slot.cy))
            {
                slot.cy = newCy;
                dirty = true;
            }
            int newRot = EditorGUILayout.IntSlider("旋转（度）", NormalizeRot(slot.rot), -360, 360);
            if (newRot != slot.rot)
            {
                slot.rot = NormalizeRot(newRot);
                dirty = true;
            }
            bool newFlip = EditorGUILayout.Toggle("左右翻转", slot.flipped);
            if (newFlip != slot.flipped)
            {
                slot.flipped = newFlip;
                dirty = true;
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("左转 45°(Q)"))
                RotateSelected(45);
            if (GUILayout.Button("右转 45°(E)"))
                RotateSelected(-45);
            if (GUILayout.Button("翻转(F)"))
                FlipSelected();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.LabelField("配置文本", EditorStyles.miniLabel);
            EditorGUILayout.SelectableLabel(FormatSlot(slot), EditorStyles.textField, GUILayout.Height(18f));
            EditorGUILayout.EndVertical();
        }

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("校验", sectionStyle);
        string levelError = ValidateLevel(level);
        if (levelError.Length == 0)
            EditorGUILayout.HelpBox("通过：七块齐全、总面积 64、无重叠。", MessageType.Info);
        else
            EditorGUILayout.HelpBox(levelError, MessageType.Warning);

        if (GUILayout.Button("自动微调（消除重叠）", GUILayout.Height(24f)))
            AutoNudge();

        var all = ValidateAll();
        if (!all.ok)
            EditorGUILayout.HelpBox("整表：" + all.message, MessageType.Error);

        EditorGUILayout.Space(4f);
        EditorGUILayout.HelpBox("提示：拖动时「贴边吸附」会把拼块的顶点/边中点吸到相邻拼块上，斜边也能严丝合缝贴住；" +
                               "「1/3 格对齐」只在附近没有可贴目标时生效。七块互不重叠、总面积 64 时校验通过。",
            MessageType.None);

        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    private void DrawStatusBar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
        var oldColor = GUI.color;
        switch (statusType)
        {
            case MessageType.Error:
                GUI.color = new Color(1f, 0.6f, 0.55f);
                break;
            case MessageType.Warning:
                GUI.color = new Color(1f, 0.85f, 0.5f);
                break;
            default:
                GUI.color = new Color(0.75f, 0.85f, 0.95f);
                break;
        }
        EditorGUILayout.LabelField(statusMessage, hintStyle);
        GUI.color = oldColor;
        GUILayout.FlexibleSpace();
        if (CurrentLevel != null)
            EditorGUILayout.LabelField(string.Format("当前：{0} {1}（难度 {2}）",
                CurrentLevel.id, CurrentLevel.name, CurrentLevel.difficulty), hintStyle, GUILayout.Width(240f));
        EditorGUILayout.EndHorizontal();
    }

    // ---------------- 编辑操作 ----------------

    private LevelData CurrentLevel
    {
        get
        {
            if (selectedIndex < 0 || selectedIndex >= levels.Count)
                return null;
            return levels[selectedIndex];
        }
    }

    private void AddLevel(bool copyCurrent)
    {
        int maxId = 0;
        for (int i = 0; i < levels.Count; i++)
            maxId = Mathf.Max(maxId, levels[i].id);

        var level = new LevelData
        {
            id = maxId + 1,
            name = "新题目",
            difficulty = 1,
            techPoints = 1,
            remark = ""
        };

        if (copyCurrent && CurrentLevel != null)
        {
            var src = CurrentLevel;
            level.name = src.name + "副本";
            level.difficulty = src.difficulty;
            level.techPoints = src.techPoints;
            level.remark = src.remark;
            for (int i = 0; i < SlotCount; i++)
                level.slots[i] = CloneSlot(src.slots[i]);
        }
        else
        {
            for (int i = 0; i < SlotCount; i++)
                level.slots[i] = ParseSlotText(DefaultSlots[i]);
        }

        levels.Add(level);
        selectedIndex = levels.Count - 1;
        selectedSlot = -1;
        dirty = true;
        SetStatus(string.Format("已新增关卡 {0}，编辑后点「保存到配置」写入文件", level.id), MessageType.Info);
        Repaint();
    }

    private void DeleteLevel()
    {
        var level = CurrentLevel;
        if (level == null)
            return;
        if (!EditorUtility.DisplayDialog("删除关卡",
                string.Format("删除 {0} {1}？保存后配置文件里也会移除该行。", level.id, level.name), "删除", "取消"))
            return;

        levels.RemoveAt(selectedIndex);
        selectedIndex = Mathf.Clamp(selectedIndex, 0, levels.Count - 1);
        selectedSlot = -1;
        dirty = true;
        SetStatus(string.Format("已删除关卡 {0}", level.id), MessageType.Warning);
        Repaint();
    }

    private static SlotData CloneSlot(SlotData s)
    {
        if (s == null)
            return null;
        return new SlotData { type = s.type, cx = s.cx, cy = s.cy, rot = s.rot, flipped = s.flipped };
    }

    private void RotateSelected(int delta)
    {
        var level = CurrentLevel;
        if (level == null || selectedSlot < 0 || selectedSlot >= SlotCount)
            return;
        var slot = level.slots[selectedSlot];
        slot.rot = NormalizeRot(slot.rot + delta);
        dirty = true;
        Repaint();
    }

    private void FlipSelected()
    {
        var level = CurrentLevel;
        if (level == null || selectedSlot < 0 || selectedSlot >= SlotCount)
            return;
        level.slots[selectedSlot].flipped = !level.slots[selectedSlot].flipped;
        dirty = true;
        Repaint();
    }

    private static int NormalizeRot(int rot)
    {
        int r = rot % 360;
        if (r < 0)
            r += 360;
        return r;
    }

    private void SetStatus(string message, MessageType type)
    {
        statusMessage = message;
        statusType = type;
    }

    // ---------------- 几何 ----------------

    private static Vector2[] SlotPoints(SlotData slot)
    {
        return SlotPoints(slot, new Vector2(slot.cx, slot.cy));
    }

    private static Vector2[] SlotPoints(SlotData slot, Vector2 position)
    {
        var points = GetCenteredPoints(slot.type);
        if (slot.flipped)
            points = MirrorX(points);
        var result = new Vector2[points.Length];
        for (int i = 0; i < points.Length; i++)
            result[i] = Rotate(points[i], slot.rot) + position;
        return result;
    }

    /// <summary>
    /// 拖动吸附：先把本块的顶点贴到相邻拼块的顶点/边中点，再让本块的边与相邻块的平行边共线
    /// （只沿边做最小滑动），两种候选里取位移最小且不会压到别人的那个；都没有才退回 1/3 格对齐。
    /// </summary>
    private Vector2 SnapDragPosition(LevelData level, int slotIndex, Vector2 raw)
    {
        var slot = level.slots[slotIndex];
        if (!snapEdge)
            return snapGrid ? SnapToGrid(raw, slot.rot) : raw;

        float threshold = EdgeSnapPixels / Mathf.Max(boardScale, 0.0001f);
        Vector2 best = raw;
        float bestCost = float.MaxValue;
        bool found = false;

        var moving = SlotPoints(slot, raw);

        // 1) 顶点吸附：本块顶点 → 相邻块顶点/边中点。优先级更高（更窄的阈值），方便把角对上
        CollectNeighborAnchors(level, slotIndex, targetAnchors);
        float vertexThreshold = threshold * 0.7f;
        Vector2 vertexBest = raw;
        float vertexCost = vertexThreshold;
        bool vertexFound = false;
        for (int i = 0; i < moving.Length; i++)
        {
            for (int j = 0; j < targetAnchors.Count; j++)
            {
                Vector2 delta = targetAnchors[j] - moving[i];
                float dist = delta.magnitude;
                if (dist >= vertexCost)
                    continue;
                if (OverlapsNeighbor(level, slotIndex, raw + delta))
                    continue;
                vertexCost = dist;
                vertexBest = raw + delta;
                vertexFound = true;
            }
        }
        if (vertexFound)
            return vertexBest;

        // 2) 边对齐：找与相邻块平行的边，先共线、再沿边最小滑动
        for (int i = 0; i < moving.Length; i++)
        {
            Vector2 p1 = moving[i];
            Vector2 p2 = moving[(i + 1) % moving.Length];
            Vector2 d1 = p2 - p1;
            float len1 = d1.magnitude;
            if (len1 < 1e-5f)
                continue;
            Vector2 dir1 = d1 / len1;

            for (int k = 0; k < SlotCount; k++)
            {
                if (k == slotIndex || level.slots[k] == null)
                    continue;
                var neighbor = SlotPoints(level.slots[k]);
                for (int m = 0; m < neighbor.Length; m++)
                {
                    Vector2 q1 = neighbor[m];
                    Vector2 q2 = neighbor[(m + 1) % neighbor.Length];
                    Vector2 d2 = q2 - q1;
                    float len2 = d2.magnitude;
                    if (len2 < 1e-5f)
                        continue;
                    Vector2 dir2 = d2 / len2;
                    if (Mathf.Abs(dir1.x * dir2.y - dir1.y * dir2.x) > 0.02f)
                        continue;   // 不平行，贴不上

                    Vector2 normal = new Vector2(-dir2.y, dir2.x);
                    float distance = Vector2.Dot(q1 - p1, normal);
                    if (Mathf.Abs(distance) >= threshold)
                        continue;

                    // 沿边滑动量：让本块两端的顶点/中点对上相邻边的顶点/中点，取最近的一个
                    float slide = 0f;
                    float slideAbs = float.MaxValue;
                    var fromPoints = new[] { p1, p2, (p1 + p2) * 0.5f };
                    var toPoints = new[] { q1, q2, (q1 + q2) * 0.5f };
                    for (int a = 0; a < fromPoints.Length; a++)
                    {
                        for (int b = 0; b < toPoints.Length; b++)
                        {
                            float s = Vector2.Dot(toPoints[b] - fromPoints[a], dir2);
                            if (Mathf.Abs(s) < slideAbs)
                            {
                                slideAbs = Mathf.Abs(s);
                                slide = s;
                            }
                        }
                    }

                    Vector2 delta2 = normal * distance + dir2 * slide;
                    if (delta2.magnitude >= threshold)
                        continue;
                    TrySnapCandidate(level, slotIndex, raw + delta2, delta2.magnitude, ref best, ref bestCost, ref found);
                }
            }
        }

        if (found)
            return best;
        return snapGrid ? SnapToGrid(raw, slot.rot) : raw;
    }

    /// <summary>接受候选位置：位移更小且不压到其它拼块。</summary>
    private void TrySnapCandidate(LevelData level, int slotIndex, Vector2 candidate, float cost,
        ref Vector2 best, ref float bestCost, ref bool found)
    {
        if (cost >= bestCost)
            return;
        if (OverlapsNeighbor(level, slotIndex, candidate))
            return;
        bestCost = cost;
        best = candidate;
        found = true;
    }

    /// <summary>判断某块放在指定重心处是否会与其它拼块重叠（容差同校验）。</summary>
    private static bool OverlapsNeighbor(LevelData level, int slotIndex, Vector2 position)
    {
        var mine = SlotPoints(level.slots[slotIndex], position);
        for (int i = 0; i < SlotCount; i++)
        {
            if (i == slotIndex || level.slots[i] == null)
                continue;
            if (OverlapDepth(mine, SlotPoints(level.slots[i])) > 0f)
                return true;
        }
        return false;
    }

    /// <summary>SAT 最小穿透深度，返回 0 表示分离或仅在容差内相切。</summary>
    private static float OverlapDepth(Vector2[] a, Vector2[] b)
    {
        float depth = float.MaxValue;
        for (int pass = 0; pass < 2; pass++)
        {
            var src = pass == 0 ? a : b;
            for (int i = 0; i < src.Length; i++)
            {
                Vector2 p1 = src[i];
                Vector2 p2 = src[(i + 1) % src.Length];
                Vector2 n = new Vector2(p2.y - p1.y, p1.x - p2.x);
                float len = n.magnitude;
                if (len < 1e-6f)
                    continue;
                n /= len;

                float minA = float.MaxValue, maxA = float.MinValue;
                float minB = float.MaxValue, maxB = float.MinValue;
                for (int k = 0; k < a.Length; k++)
                {
                    float d = Vector2.Dot(a[k], n);
                    minA = Mathf.Min(minA, d);
                    maxA = Mathf.Max(maxA, d);
                }
                for (int k = 0; k < b.Length; k++)
                {
                    float d = Vector2.Dot(b[k], n);
                    minB = Mathf.Min(minB, d);
                    maxB = Mathf.Max(maxB, d);
                }

                float overlap = Mathf.Min(maxA, maxB) - Mathf.Max(minA, minB);
                if (overlap <= 0.02f)
                    return 0f;
                depth = Mathf.Min(depth, overlap);
            }
        }
        return depth < float.MaxValue ? depth : 0f;
    }

    /// <summary>其它拼块的顶点与边中点（贴边吸附的参考点）。</summary>
    private static void CollectNeighborAnchors(LevelData level, int skipIndex, List<Vector2> result)
    {
        result.Clear();
        for (int i = 0; i < SlotCount; i++)
        {
            if (i == skipIndex || level.slots[i] == null)
                continue;
            var poly = SlotPoints(level.slots[i]);
            for (int k = 0; k < poly.Length; k++)
            {
                result.Add(poly[k]);
                result.Add((poly[k] + poly[(k + 1) % poly.Length]) * 0.5f);
            }
        }
    }

    /// <summary>1/3 格对齐：45° 类拼块先在自身坐标系里取整，避免重心落在永远贴不上的错位点。</summary>
    private static Vector2 SnapToGrid(Vector2 position, int rot)
    {
        int r = NormalizeRot(rot);
        if (r % 90 == 0)
            return new Vector2(RoundToStep(position.x), RoundToStep(position.y));
        Vector2 local = Rotate(position, -r);
        local = new Vector2(RoundToStep(local.x), RoundToStep(local.y));
        return Rotate(local, r);
    }

    private static float RoundToStep(float value)
    {
        return Mathf.Round(value / SnapStep) * SnapStep;
    }

    private static Vector2[] GetCenteredPoints(int type)
    {
        switch (type)
        {
            case TypeLarge: return CenteredLarge;
            case TypeMedium: return CenteredMedium;
            case TypeSmall: return CenteredSmall;
            case TypeSquare: return CenteredSquare;
            default: return CenteredParallelogram;
        }
    }

    private static Vector2[] MirrorX(Vector2[] points)
    {
        var result = new Vector2[points.Length];
        for (int i = 0; i < points.Length; i++)
            result[i] = new Vector2(-points[i].x, points[i].y);
        return result;
    }

    private static Vector2 Rotate(Vector2 p, float deg)
    {
        float rad = deg * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        return new Vector2(p.x * cos - p.y * sin, p.x * sin + p.y * cos);
    }

    private Vector2 GridToGui(Vector2 grid)
    {
        return new Vector2(
            boardCenterGui.x + (grid.x - boardCenterGrid.x) * boardScale,
            boardCenterGui.y - (grid.y - boardCenterGrid.y) * boardScale);
    }

    private Vector2[] GridToGui(Vector2[] grid)
    {
        var result = new Vector2[grid.Length];
        for (int i = 0; i < grid.Length; i++)
            result[i] = GridToGui(grid[i]);
        return result;
    }

    private Vector2 GuiToGrid(Vector2 gui)
    {
        return new Vector2(
            boardCenterGrid.x + (gui.x - boardCenterGui.x) / boardScale,
            boardCenterGrid.y - (gui.y - boardCenterGui.y) / boardScale);
    }

    private static Vector3[] ToVec3(Vector2[] points)
    {
        var result = new Vector3[points.Length];
        for (int i = 0; i < points.Length; i++)
            result[i] = new Vector3(points[i].x, points[i].y, 0f);
        return result;
    }

    private static Vector2[] CloseLoop(Vector2[] points)
    {
        var result = new Vector2[points.Length + 1];
        Array.Copy(points, result, points.Length);
        result[points.Length] = points[0];
        return result;
    }

    private static Vector2 Centroid(Vector2[] points)
    {
        Vector2 sum = Vector2.zero;
        for (int i = 0; i < points.Length; i++)
            sum += points[i];
        return sum / points.Length;
    }

    private static Color PieceColor(int type)
    {
        switch (type)
        {
            case TypeLarge: return SysColor.Tangram.LargePiece;
            case TypeMedium: return SysColor.Tangram.MediumPiece;
            case TypeSmall: return SysColor.Tangram.SmallPiece;
            case TypeSquare: return SysColor.Tangram.SquarePiece;
            default: return SysColor.Tangram.ParallelogramPiece;
        }
    }

    private void EnsureStyles()
    {
        if (sectionStyle == null)
        {
            sectionStyle = new GUIStyle(EditorStyles.boldLabel);
            sectionStyle.normal.textColor = new Color(1f, 0.8f, 0.35f);
        }
        if (pieceLabelStyle == null)
        {
            pieceLabelStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11
            };
        }
        if (hintStyle == null)
        {
            hintStyle = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true };
        }
    }
}
