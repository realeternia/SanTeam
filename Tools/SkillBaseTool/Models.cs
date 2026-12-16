using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace SkillBaseTool
{
    /// <summary>SkillConfig / SkillBaseConfig 的 44 列索引。</summary>
    public static class Col
    {
        public const int Id = 0;
        public const int Name = 1;
        public const int Sname = 2;
        public const int Version = 3;
        public const int Descript = 4;
        public const int Type = 5;
        public const int SelectOnly = 6;
        public const int SelectFirst = 7;
        public const int Template = 8;
        public const int Modules = 9;
        public const int Lv = 10;
        public const int Rate = 11;
        public const int CD = 12;
        public const int MpCost = 13;
        public const int StartMpRate = 14;
        public const int MpLimit = 15;
        public const int TriggerCondition = 16;
        public const int DamageType = 17;
        public const int HurtTag = 18;
        public const int Range = 19;
        public const int Area = 20;
        public const int TargetType = 21;
        public const int TargetCount = 22;
        public const int DamageStrength = 23;
        public const int HealStrength = 24;
        public const int Strength2 = 25;
        public const int StrengthBuff1 = 26;
        public const int BuffId = 27;
        public const int BuffTime = 28;
        public const int SummonTag = 29;
        public const int SummonCount = 30;
        public const int SummonTime = 31;
        public const int SummonHitInterval = 32;
        public const int SummonSpeed = 33;
        public const int ItemId = 34;
        public const int ScriptName = 35;
        public const int Action = 36;
        public const int SelfEffect = 37;
        public const int HitEffect = 38;
        public const int AreaEffect = 39;
        public const int Icon = 40;
        public const int LinkSelf = 41;
        public const int LinkTeam = 42;
        public const int AuraMpRate = 43;
        public const int Count = 44;
    }

    /// <summary>配置行字符串工具：解析/格式化 C# 源码里的构造参数。</summary>
    public static class CfgUtil
    {
        public static string Unquote(string s)
        {
            if (s == null)
                return "";
            s = s.Trim();
            if (s.Length >= 2 && s[0] == s[s.Length - 1] && (s[0] == '"' || s[0] == '\''))
                return s.Substring(1, s.Length - 2);
            return s;
        }

        public static string Quote(string s)
        {
            return "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }

        public static int ParseInt(string s)
        {
            if (string.IsNullOrEmpty(s))
                return 0;
            s = s.Trim().TrimEnd('f', 'F');
            int v;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        public static float ParseFloat(string s)
        {
            if (string.IsNullOrEmpty(s))
                return 0f;
            s = s.Trim().TrimEnd('f', 'F');
            float v;
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0f;
        }

        public static float[] ParseFloats(string s)
        {
            var list = new List<float>();
            foreach (Match m in Regex.Matches(s ?? "", @"-?\d+\.?\d*"))
                list.Add(ParseFloat(m.Value));
            return list.ToArray();
        }

        /// <summary>逗号分隔的名字列表（模板 Modules 字段）。</summary>
        public static string[] ParseNames(string s)
        {
            return (s ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
        }

        /// <summary>new string[]{"a","b"} → ["a","b"]。</summary>
        public static string[] ParseStringArray(string s)
        {
            if (string.IsNullOrEmpty(s) || !s.Contains("{"))
                return new string[0];
            var list = new List<string>();
            foreach (Match m in Regex.Matches(s, "\"((?:[^\"\\\\]|\\\\.)*)\""))
                list.Add(m.Groups[1].Value);
            return list.ToArray();
        }

        public static string BuildStringArray(IEnumerable<string> names)
        {
            var arr = names == null ? new string[0] : names.Where(x => !string.IsNullOrEmpty(x)).ToArray();
            if (arr.Length == 0)
                return "new string[]{}";
            return "new string[]{" + string.Join(",", arr.Select(Quote)) + "}";
        }

        /// <summary>浮点输出保持原有风格：整数补 f（80f），小数最多三位。</summary>
        public static string NumF(float v)
        {
            if (Math.Abs(v - Math.Round(v)) < 0.000001)
                return ((long)Math.Round(v)).ToString(CultureInfo.InvariantCulture) + "f";
            return v.ToString("0.###", CultureInfo.InvariantCulture) + "f";
        }

        public static string NumI(int v)
        {
            return v.ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>SkillConfig_s.cs 的一行（保留 44 列原始参数以便写回）。</summary>
    public sealed class SkillRow
    {
        public int Id;
        public string[] Args;
        /// <summary>英雄品质（按当前剧本解析：全剧本取各剧本最高品质，不出场/非英雄技能为 0）。</summary>
        public int Quality;
        /// <summary>英雄职业（Sname 对应 HeroConfig.Job，非英雄技能为空）。</summary>
        public string Job;

        public SkillRow(int id, string[] args)
        {
            Id = id;
            Args = args;
        }

        public int Lv { get { return CfgUtil.ParseInt(Args[Col.Lv]); } }
        public float Version
        {
            get { return CfgUtil.ParseFloat(Args[Col.Version]); }
            set { Args[Col.Version] = CfgUtil.NumF(value); }
        }
        public string Name { get { return CfgUtil.Unquote(Args[Col.Name]); } }
        public string Sname { get { return CfgUtil.Unquote(Args[Col.Sname]); } }
        public string Type { get { return CfgUtil.Unquote(Args[Col.Type]); } }
        public string ScriptName { get { return CfgUtil.Unquote(Args[Col.ScriptName]); } }
        public string SelectOnly { get { return CfgUtil.Unquote(Args[Col.SelectOnly]); } }
        public string SelectFirst { get { return CfgUtil.Unquote(Args[Col.SelectFirst]); } }
        public string TargetType { get { return CfgUtil.Unquote(Args[Col.TargetType]); } }
        public string BuffId { get { return CfgUtil.Unquote(Args[Col.BuffId]); } }
        public string StrengthBuff1 { get { return CfgUtil.Unquote(Args[Col.StrengthBuff1]); } }
        public string Strength2 { get { return CfgUtil.Unquote(Args[Col.Strength2]); } }
        public float BuffTime { get { return CfgUtil.ParseFloat(Args[Col.BuffTime]); } }
        public float DamageStrength { get { return CfgUtil.ParseFloat(Args[Col.DamageStrength]); } }
        public float HealStrength { get { return CfgUtil.ParseFloat(Args[Col.HealStrength]); } }

        public string TemplateName
        {
            get { return CfgUtil.Unquote(Args[Col.Template]); }
            set { Args[Col.Template] = CfgUtil.Quote(value); }
        }

        public string[] Modules
        {
            get { return CfgUtil.ParseStringArray(Args[Col.Modules]); }
            set { Args[Col.Modules] = CfgUtil.BuildStringArray(value); }
        }

        public string Display
        {
            get
            {
                string q = Quality > 0 ? " · Q" + Quality : "";
                string body = Name == Sname ? Name : Sname + " · " + Name;
                return body + q;
            }
        }
    }

    /// <summary>SkillTemplateConfig_s.cs 一行。</summary>
    public sealed class TemplateRow
    {
        public int Id;
        public string Name;
        /// <summary>模板分类（伤害 / heal / buff / 防御 等），用于工具里按类别筛选。</summary>
        public string Type;
        /// <summary>唯一绑定的技能类名（对应 SkillTemplateConfig.Script）。</summary>
        public string Script;
        public string Des;
        public string[] Modules;
        /// <summary>效果 k-v（分号多绑定，列[:子键]=Lv1~5数值，None=不写列）。</summary>
        public string Effect;
        public int Quality;
        public float Score;
        public float Range;
        public float Area;
        /// <summary>标准态目标数（群体默认3，单体1）；生成 SkillBase 时写入 TargetCount 列。</summary>
        public int TargetCount;
        public int MpCost;
        public float CD;
    }

    /// <summary>SkillTemplateComponentConfig_s.cs 一行。</summary>
    public sealed class ComponentRow
    {
        public int Id;
        public string Name;
        public string Category;
        /// <summary>适用大类列表（Damage / Heal / Buff，空=通用）。</summary>
        public string[] Templates;
        /// <summary>效果 k-v（分号多绑定，列[:子键]=Lv1~5数值，None=不写列）。</summary>
        public string Effect;
        public int Quality;
        public float Score;
        public string Des;
        public string PriceNote;
        public bool IsSpecial;

        public override string ToString()
        {
            return Name;
        }
    }

    /// <summary>一次加载得到的全部数据。</summary>
    public sealed class DataStore
    {
        /// <summary>剧本过滤：全剧本。</summary>
        public const int ScenarioAll = 0;

        public string RootDir;
        public string SkillPath;
        public string BasePath;
        public string TemplatePath;
        public string ComponentPath;
        public string HeroPath;
        public string BuffPath;

        public List<SkillRow> Skills = new List<SkillRow>();
        public Dictionary<int, SkillRow> SkillById = new Dictionary<int, SkillRow>();
        /// <summary>剧本过滤：0=全剧本，1~4=对应剧本。</summary>
        public int Scenario;
        /// <summary>剧本名（索引 0~3 对应剧本 1~4）。</summary>
        public List<string> ScenarioNames = new List<string>();
        /// <summary>英雄名 → 各剧本品质（索引 0~3 对应剧本 1~4，0=该剧本不出场）。</summary>
        public Dictionary<string, int[]> HeroScenarioQuality = new Dictionary<string, int[]>();
        /// <summary>技能名（HeroConfig 指向的技能）→ 各剧本品质（持有它的英雄在该剧本的最低品质，0=无）。</summary>
        public Dictionary<string, int[]> SkillScenarioQuality = new Dictionary<string, int[]>();
        /// <summary>英雄名 → 当前剧本品质（全剧本取各剧本最高品质；不出场不收录）。</summary>
        public Dictionary<string, int> HeroQuality = new Dictionary<string, int>();
        /// <summary>英雄名 → 职业（HeroConfig.Job）。</summary>
        public Dictionary<string, string> HeroJob = new Dictionary<string, string>();
        /// <summary>技能名（HeroConfig 指向的技能）→ 当前剧本品质；用于 Sname 不是英雄名的技能（如「才干」）。</summary>
        public Dictionary<string, int> SkillQuality = new Dictionary<string, int>();
        /// <summary>技能名 → 持有它的英雄职业。</summary>
        public Dictionary<string, string> SkillJob = new Dictionary<string, string>();

        public List<TemplateRow> Templates = new List<TemplateRow>();
        public Dictionary<string, TemplateRow> TemplateByName = new Dictionary<string, TemplateRow>();
        public List<ComponentRow> Components = new List<ComponentRow>();
        public Dictionary<string, ComponentRow> ComponentByName = new Dictionary<string, ComponentRow>();
        /// <summary>BuffConfig 里已存在的 Buff 短名（校验 Effect 用）。</summary>
        public HashSet<string> BuffTokens = new HashSet<string>();
        /// <summary>Buff 短名 → 是否正面（BuffConfig.IsPositive）；伤害模板上正面 Buff 自动改为挂自身（selfBuff），
        /// 正负 Buff 时长不同时负面 Buff 单独写 Strength2[debuffTime]。</summary>
        public Dictionary<string, bool> BuffPositives = new Dictionary<string, bool>();
        /// <summary>Buff 短名 → BuffConfig.BuffAttrDynamic 列表（受品质/等级影响，参与 BuffEffectRate 乘算）。</summary>
        public Dictionary<string, string[]> BuffAttrDynamics = new Dictionary<string, string[]>();
        /// <summary>Buff 短名 → BuffConfig.BuffAttrConst 列表（不受品质/等级影响）。</summary>
        public Dictionary<string, string[]> BuffAttrConsts = new Dictionary<string, string[]>();
        /// <summary>Buff 短名 → Dynamic+Const 并集（校验 SkillConfig 引用 Buff 时数值槽是否齐全）。</summary>
        public Dictionary<string, string[]> BuffAttrNames = new Dictionary<string, string[]>();

        /// <summary>当前 SkillBaseConfig_s.cs 里已有的行（Id → 43 列参数）。</summary>
        public Dictionary<int, string[]> BaseRows = new Dictionary<int, string[]>();

        public int GetQuality(string sname)
        {
            int q;
            return !string.IsNullOrEmpty(sname) && HeroQuality.TryGetValue(sname, out q) ? q : 0;
        }

        /// <summary>按英雄名取职业，非英雄技能返回空串。</summary>
        public string GetJob(string sname)
        {
            string job;
            return !string.IsNullOrEmpty(sname) && HeroJob.TryGetValue(sname, out job) ? job : "";
        }

        /// <summary>按技能名取持有英雄的最低品质（Sname 不是英雄名时使用），取不到返回 0。</summary>
        public int GetSkillQuality(string name)
        {
            int q;
            return !string.IsNullOrEmpty(name) && SkillQuality.TryGetValue(name, out q) ? q : 0;
        }

        /// <summary>按技能名取持有英雄的职业，取不到返回空串。</summary>
        public string GetSkillJob(string name)
        {
            string job;
            return !string.IsNullOrEmpty(name) && SkillJob.TryGetValue(name, out job) ? job : "";
        }

        /// <summary>当前剧本过滤的显示名（如「全剧本」「剧本2·群雄割据」）。</summary>
        public string ScenarioLabel
        {
            get { return ScenarioOptionText(Scenario, Scenario <= 0 || Scenario > ScenarioNames.Count ? "" : ScenarioNames[Scenario - 1]); }
        }

        /// <summary>剧本下拉选项文本：0=全剧本，1~4=剧本N·剧本名。</summary>
        public static string ScenarioOptionText(int scenario, string name)
        {
            if (scenario <= 0)
                return "全剧本";
            return string.IsNullOrEmpty(name) ? "剧本" + scenario : "剧本" + scenario + "·" + name;
        }

        /// <summary>取某剧本的品质：0=全剧本取各剧本最高品质，1~4=对应剧本（不出场为 0）。</summary>
        public static int ResolveScenarioQuality(int[] qualities, int scenario)
        {
            if (qualities == null)
                return 0;
            if (scenario >= 1 && scenario <= qualities.Length)
                return qualities[scenario - 1];
            int best = 0;
            foreach (int q in qualities)
            {
                if (q > best)
                    best = q;
            }
            return best;
        }

        /// <summary>切换剧本过滤（0=全剧本），重算各英雄/技能品质并刷新所有技能行的品质与职业。</summary>
        public void SetScenario(int scenario)
        {
            Scenario = scenario;
            HeroQuality.Clear();
            foreach (var kv in HeroScenarioQuality)
            {
                int q = ResolveScenarioQuality(kv.Value, scenario);
                if (q > 0)
                    HeroQuality[kv.Key] = q;
            }
            SkillQuality.Clear();
            foreach (var kv in SkillScenarioQuality)
            {
                int q = ResolveScenarioQuality(kv.Value, scenario);
                if (q > 0)
                    SkillQuality[kv.Key] = q;
            }
            foreach (var s in Skills)
            {
                int quality = GetQuality(s.Sname);
                if (quality == 0)
                    quality = GetSkillQuality(s.Sname);
                string job = GetJob(s.Sname);
                if (job.Length == 0)
                    job = GetSkillJob(s.Sname);
                s.Quality = quality;
                s.Job = job;
            }
        }

        public IEnumerable<SkillRow> LevelOneSkills
        {
            get { return Skills.Where(s => s.Lv == 1); }
        }

        public IEnumerable<SkillRow> QualityHeroSkills
        {
            get { return LevelOneSkills.Where(s => s.Quality >= 1 && s.Quality <= 5); }
        }
    }
}
