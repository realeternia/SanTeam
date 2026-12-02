using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace TechAdjustTool
{
    /// <summary>读取/回写 Assets/Resources/Scripts/Configs/StudentTalentConfig_s.cs（只改数据行，保留文件其余内容）。</summary>
    public static class ConfigIO
    {
        private const string ConfigFile = "StudentTalentConfig_s.cs";

        private static readonly string[] Categories = { "Battle", "Development", "Institution", "Engineering" };

        /// <summary>从 exe 目录/当前目录逐级向上查找仓库根（含 Assets/Resources/Scripts/Configs）。</summary>
        public static string LocateRoot()
        {
            return SearchRoot(AppContext.BaseDirectory) ?? SearchRoot(Environment.CurrentDirectory);
        }

        private static string SearchRoot(string startPath)
        {
            if (string.IsNullOrEmpty(startPath))
                return null;
            DirectoryInfo dir;
            try
            {
                dir = new DirectoryInfo(startPath);
            }
            catch
            {
                return null;
            }
            for (int i = 0; i < 8 && dir != null; i++, dir = dir.Parent)
            {
                string configDir = Path.Combine(dir.FullName, "Assets", "Resources", "Scripts", "Configs");
                if (File.Exists(Path.Combine(configDir, ConfigFile)))
                    return dir.FullName;
            }
            return null;
        }

        public static TechStore Load(string rootDir)
        {
            if (string.IsNullOrEmpty(rootDir))
                throw new InvalidOperationException("未找到仓库根目录（需包含 Assets/Resources/Scripts/Configs）");

            string path = Path.Combine(rootDir, "Assets", "Resources", "Scripts", "Configs", ConfigFile);
            if (!File.Exists(path))
                throw new FileNotFoundException("找不到科技配置表：" + path, path);

            string text = ReadText(path);
            var store = new TechStore();
            store.RootDir = rootDir;
            store.ConfigPath = path;

            int order = 0;
            foreach (Match m in IterRows(text))
            {
                List<string> args = SplitArgs(m.Groups[1].Value);
                if (args.Count < 15)
                    continue;

                var node = new TechNode();
                node.Order = order++;
                node.Id = ParseInt(args[0]);
                node.Name = Unquote(args[1]);
                node.Des = Unquote(args[2]);
                node.Shape = ParseInt(args[3]);
                node.Category = Unquote(args[4]);
                node.Cost = ParseInt(args[5]);
                node.MaxLevel = ParseInt(args[6]);
                node.EffectAttr = Unquote(args[7]);
                node.TargetType = ParseInt(args[8]);
                node.TargetValue = Unquote(args[9]);
                node.ValuePerLevel = ParseInt(args[10]);
                node.ItemId = ParseInt(args[11]);
                node.Prerequisites = Unquote(args[12]);
                node.PosX = ParseInt(args[13]);
                node.PosY = ParseInt(args[14]);

                if (store.ById.ContainsKey(node.Id))
                    continue;
                store.Nodes.Add(node);
            }

            foreach (TechNode node in store.Nodes)
                store.ById[node.Id] = node;

            return store;
        }

        private static string ReadText(string path)
        {
            byte[] raw = File.ReadAllBytes(path);
            bool hasBom = raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF;
            return Encoding.UTF8.GetString(raw, hasBom ? 3 : 0, raw.Length - (hasBom ? 3 : 0));
        }

        private static IEnumerable<Match> IterRows(string text)
        {
            // 单行匹配：效果说明里可能出现 ")；" 之类片段，必须贪婪取到行尾的 ");"
            var rx = new Regex(@"config\[[^\]]+\]\s*=\s*new\s+StudentTalentConfig\(([^\r\n]*)\)\s*;");
            foreach (Match m in rx.Matches(text))
            {
                int lineStart = text.LastIndexOf('\n', m.Index) + 1;
                string prefix = text.Substring(lineStart, m.Index - lineStart);
                if (prefix.Contains("//"))
                    continue;
                yield return m;
            }
        }

        /// <summary>按顶层逗号切分构造参数（忽略引号内的逗号）。</summary>
        private static List<string> SplitArgs(string argstr)
        {
            var args = new List<string>();
            var cur = new StringBuilder();
            bool inQuote = false;
            char quoteChar = '\0';
            bool escape = false;
            int depth = 0;

            foreach (char ch in argstr)
            {
                if (escape)
                {
                    cur.Append(ch);
                    escape = false;
                    continue;
                }
                if (ch == '\\')
                {
                    cur.Append(ch);
                    escape = true;
                    continue;
                }
                if (inQuote)
                {
                    cur.Append(ch);
                    if (ch == quoteChar)
                        inQuote = false;
                    continue;
                }
                if (ch == '"' || ch == '\'')
                {
                    inQuote = true;
                    quoteChar = ch;
                    cur.Append(ch);
                    continue;
                }
                if (ch == '(' || ch == '[' || ch == '{')
                    depth++;
                else if (ch == ')' || ch == ']' || ch == '}')
                    depth--;

                if (ch == ',' && depth == 0)
                {
                    args.Add(cur.ToString().Trim());
                    cur.Length = 0;
                    continue;
                }
                cur.Append(ch);
            }
            if (cur.Length > 0)
                args.Add(cur.ToString().Trim());
            return args;
        }

        private static string Unquote(string s)
        {
            if (s == null)
                return "";
            s = s.Trim();
            if (s.Length >= 2 && s[0] == s[s.Length - 1] && (s[0] == '"' || s[0] == '\''))
                return s.Substring(1, s.Length - 2);
            return s;
        }

        private static int ParseInt(string s)
        {
            int v;
            return int.TryParse(s.Trim(), out v) ? v : 0;
        }

        // ---------- 校验 ----------

        /// <summary>保存前校验；返回错误列表（为空表示可保存）。</summary>
        public static List<string> Validate(TechStore store)
        {
            var errors = new List<string>();
            var ids = new HashSet<int>();

            foreach (TechNode node in store.Nodes)
            {
                if (!ids.Add(node.Id))
                    errors.Add(string.Format("Id {0} 重复", node.Id));
                if (string.IsNullOrWhiteSpace(node.Name))
                    errors.Add(string.Format("Id {0} 名称为空", node.Id));
                if (node.Shape != 1 && node.Shape != 2)
                    errors.Add(string.Format("Id {0} 形状必须为 1（圆形）或 2（方形）", node.Id));
                if (Array.IndexOf(Categories, node.Category) < 0)
                    errors.Add(string.Format("Id {0} 分支非法：{1}（可选 Battle/Development/Institution/Engineering）", node.Id, node.Category));
                if (node.MaxLevel < 1)
                    errors.Add(string.Format("Id {0} 最高等级必须 ≥ 1", node.Id));
                if (node.TargetType != 0 && node.TargetType != 1)
                    errors.Add(string.Format("Id {0} 作用对象必须为 0 或 1", node.Id));
            }

            foreach (TechNode node in store.Nodes)
            {
                var seen = new HashSet<int>();
                foreach (string part in node.Prerequisites.Split(new[] { ',', '，' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int preId;
                    if (!int.TryParse(part.Trim(), out preId))
                    {
                        errors.Add(string.Format("Id {0} 前置包含非法内容：{1}", node.Id, part.Trim()));
                        continue;
                    }
                    if (preId == node.Id)
                        errors.Add(string.Format("Id {0} 不能以自己为前置", node.Id));
                    else if (!store.ById.ContainsKey(preId))
                        errors.Add(string.Format("Id {0} 的前置 {1} 不存在", node.Id, preId));
                    if (!seen.Add(preId))
                        errors.Add(string.Format("Id {0} 的前置 {1} 重复", node.Id, preId));
                }
            }

            if (errors.Count == 0)
            {
                List<int> cycle = FindCycle(store);
                if (cycle.Count > 0)
                    errors.Add("前置关系存在环：" + string.Join(" → ", cycle.ConvertAll(x => x.ToString()).ToArray()));
            }

            return errors;
        }

        /// <summary>在“前置 → 节点”的有向图上找环；返回环上的 Id（无环返回空列表）。</summary>
        private static List<int> FindCycle(TechStore store)
        {
            var state = new Dictionary<int, int>(); // 0 未访问 1 访问中 2 完成
            var stack = new List<int>();

            foreach (TechNode start in store.Nodes)
            {
                if (state.ContainsKey(start.Id))
                    continue;

                int found = DfsFindCycle(start.Id, store, state, stack);
                if (found > 0)
                {
                    int at = stack.IndexOf(found);
                    if (at >= 0)
                        return stack.GetRange(at, stack.Count - at);
                    return new List<int>(stack);
                }
            }
            return new List<int>();
        }

        private static int DfsFindCycle(int id, TechStore store, Dictionary<int, int> state, List<int> stack)
        {
            int st;
            if (state.TryGetValue(id, out st))
                return st == 1 ? id : 0;

            state[id] = 1;
            stack.Add(id);

            TechNode node = store.Get(id);
            if (node != null)
            {
                foreach (int pre in node.GetPrerequisiteIds())
                {
                    if (!store.ById.ContainsKey(pre))
                        continue;
                    int found = DfsFindCycle(pre, store, state, stack);
                    if (found > 0)
                        return found;
                }
            }

            stack.RemoveAt(stack.Count - 1);
            state[id] = 2;
            return 0;
        }

        // ---------- 写回 ----------

        /// <summary>把待保存节点写回配置表，保留文件其余文本与换行/BOM。返回写入行数。</summary>
        public static int Save(TechStore store)
        {
            if (store == null || string.IsNullOrEmpty(store.ConfigPath))
                throw new InvalidOperationException("没有可保存的配置表");

            byte[] raw = File.ReadAllBytes(store.ConfigPath);
            bool hasBom = raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF;
            string text = Encoding.UTF8.GetString(raw, hasBom ? 3 : 0, raw.Length - (hasBom ? 3 : 0));

            var rx = new Regex(@"config\[[^\]]+\]\s*=\s*new\s+StudentTalentConfig\(([^\r\n]*)\)\s*;");
            int written = 0;

            string result = rx.Replace(text, m =>
            {
                int lineStart = text.LastIndexOf('\n', m.Index) + 1;
                string indent = text.Substring(lineStart, m.Index - lineStart);
                if (indent.Contains("//"))
                    return m.Value;

                List<string> args = SplitArgs(m.Groups[1].Value);
                if (args.Count < 15)
                    return m.Value;

                int id = ParseInt(args[0]);
                if (!store.DirtyIds.Contains(id) || !store.ById.ContainsKey(id))
                    return m.Value;

                written++;
                return FormatRow(store.ById[id]);
            });

            File.WriteAllText(store.ConfigPath, result, new UTF8Encoding(hasBom));
            return written;
        }

        private static string FormatRow(TechNode n)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "config[{0}] = new StudentTalentConfig({0}, \"{1}\", \"{2}\", {3}, \"{4}\", {5}, {6}, \"{7}\", {8}, \"{9}\", {10}, {11}, \"{12}\", {13}, {14});",
                n.Id, Escape(n.Name), Escape(n.Des), n.Shape, Escape(n.Category), n.Cost, n.MaxLevel,
                Escape(n.EffectAttr), n.TargetType, Escape(n.TargetValue), n.ValuePerLevel, n.ItemId,
                Escape(n.Prerequisites), n.PosX, n.PosY);
        }

        private static string Escape(string s)
        {
            if (s == null)
                return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}
