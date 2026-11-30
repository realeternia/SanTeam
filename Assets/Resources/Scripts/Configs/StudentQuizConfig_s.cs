using System;
using System.Collections;
using System.Collections.Generic;

namespace CommonConfig
{
    public class StudentQuizConfig
    {
        public class FieldMetaInfo
        {
            public string fieldName;
            public string fieldType;
            public int fieldWidth;
            public string fieldRule;
            public bool fieldIndex;
            public FieldMetaInfo(string name, string type, int width = 0, string rule = "", bool index = false)
            {
                fieldName = name;
                fieldType = type;
                fieldWidth = width;
                fieldRule = rule;
                fieldIndex = index;
            }
        }

        public class CellMeta
        {
            public int row;
            public int col;
            public int? foreColor;
            public int? backColor;
            public CellMeta(int row, int col, int? foreColor, int? backColor)
            {
                this.row = row;
                this.col = col;
                this.foreColor = foreColor;
                this.backColor = backColor;
            }
        }

        private static Dictionary<string, FieldMetaInfo> fieldMeta = new Dictionary<string, FieldMetaInfo>()
        {
            {"Id", new FieldMetaInfo("序列", "int", 60)},
            {"Grade", new FieldMetaInfo("年级（小学年级，如2）", "int", 60)},
            {"Category", new FieldMetaInfo("分类（语文/数学）", "string", 0)},
            {"Question", new FieldMetaInfo("题目", "string", 0)},
            {"Option1", new FieldMetaInfo("选项1", "string", 0)},
            {"Option2", new FieldMetaInfo("选项2", "string", 0)},
            {"Option3", new FieldMetaInfo("选项3", "string", 0)},
            {"Option4", new FieldMetaInfo("选项4", "string", 0)},
            {"Answer", new FieldMetaInfo("正确答案（1~4，对应选项1~4）", "int", 60)},
        };

        public static Dictionary<string, FieldMetaInfo> FieldMeta { get { return fieldMeta; } }

        private static List<CellMeta> cellMeta = new List<CellMeta>();
        public static List<CellMeta> CellMetas { get { return cellMeta; } }

        /// <summary>
        ///序列
        /// </summary>
        public int Id;
        /// <summary>
        ///年级（小学年级，如2）
        /// </summary>
        public int Grade;
        /// <summary>
        ///分类（语文/数学）
        /// </summary>
        public string Category;
        /// <summary>
        ///题目
        /// </summary>
        public string Question;
        /// <summary>
        ///选项1
        /// </summary>
        public string Option1;
        /// <summary>
        ///选项2
        /// </summary>
        public string Option2;
        /// <summary>
        ///选项3
        /// </summary>
        public string Option3;
        /// <summary>
        ///选项4
        /// </summary>
        public string Option4;
        /// <summary>
        ///正确答案（1~4，对应选项1~4）
        /// </summary>
        public int Answer;


        public StudentQuizConfig(int Id, int Grade, string Category, string Question, string Option1, string Option2, string Option3, string Option4, int Answer)
        {
            this.Id = Id;
            this.Grade = Grade;
            this.Category = Category;
            this.Question = Question;
            this.Option1 = Option1;
            this.Option2 = Option2;
            this.Option3 = Option3;
            this.Option4 = Option4;
            this.Answer = Answer;
        }

        public StudentQuizConfig() { }

        private static Dictionary<int, StudentQuizConfig> config = new Dictionary<int, StudentQuizConfig>();
        public static Dictionary<int, StudentQuizConfig>.ValueCollection ConfigList
        {
            get { return config.Values; }
        }

        public static void Refresh(Dictionary<int, StudentQuizConfig> dict)
        {
            config.Clear();
            config = dict;
            RebuildIndex();
        }

        public static void Load()
        {
            config.Clear();

            // ---- 语文（小学二年级） ----
            config[2001] = new StudentQuizConfig(2001, 2, "语文", "“小”的拼音是？", "xiāo", "xiǎo", "xiào", "xáo", 2);
            config[2002] = new StudentQuizConfig(2002, 2, "语文", "“春”的部首是？", "日", "三", "人", "木", 1);
            config[2003] = new StudentQuizConfig(2003, 2, "语文", "下面哪个词是“大”的反义词？", "多", "小", "高", "长", 2);
            config[2004] = new StudentQuizConfig(2004, 2, "语文", "“苹果”的“苹”读音是？", "pín", "píng", "pīng", "pǐng", 2);
            config[2005] = new StudentQuizConfig(2005, 2, "语文", "“我们”的“们”读音是？", "mén", "mēn", "men", "mèn", 3);
            config[2006] = new StudentQuizConfig(2006, 2, "语文", "“弯弯的月儿”中“弯弯”是？", "动词", "叠词", "名词", "数词", 2);
            config[2007] = new StudentQuizConfig(2007, 2, "语文", "“一只小鸟”中的量词是？", "个", "只", "条", "张", 2);
            config[2008] = new StudentQuizConfig(2008, 2, "语文", "“妈妈在做饭”中“做饭”是？", "名词", "动词", "形容词", "量词", 2);
            config[2009] = new StudentQuizConfig(2009, 2, "语文", "“拍”的偏旁是？", "木", "扌", "氵", "口", 2);
            config[2010] = new StudentQuizConfig(2010, 2, "语文", "下面词语书写正确的是？", "朋有", "朋友", "朋佑", "碰友", 2);
            config[2011] = new StudentQuizConfig(2011, 2, "语文", "“花”的拼音是？", "huā", "huá", "huà", "hā", 1);
            config[2012] = new StudentQuizConfig(2012, 2, "语文", "“水”的部首是？", "水", "氵", "木", "火", 1);
            config[2013] = new StudentQuizConfig(2013, 2, "语文", "“他跑得很快”中“很快”是？", "名词", "动词", "形容词", "数词", 3);
            config[2014] = new StudentQuizConfig(2014, 2, "语文", "与“高兴”意思相近的词是？", "伤心", "快乐", "生气", "难过", 2);
            config[2015] = new StudentQuizConfig(2015, 2, "语文", "“太阳”的“阳”读音是？", "yán", "yáng", "yǎng", "yàng", 2);
            config[2016] = new StudentQuizConfig(2016, 2, "语文", "“一本书”中的量词是？", "支", "本", "只", "条", 2);
            config[2017] = new StudentQuizConfig(2017, 2, "语文", "“天”的笔画数是？", "3画", "4画", "5画", "6画", 2);
            config[2018] = new StudentQuizConfig(2018, 2, "语文", "“叶”的部首是？", "木", "口", "十", "叶", 2);
            config[2019] = new StudentQuizConfig(2019, 2, "语文", "“小鸟在树上唱歌”中“唱歌”是？", "名词", "动词", "形容词", "量词", 2);
            config[2020] = new StudentQuizConfig(2020, 2, "语文", "“白”的反义词是？", "红", "黑", "蓝", "绿", 2);

            // ---- 数学（小学二年级） ----
            config[2101] = new StudentQuizConfig(2101, 2, "数学", "35 + 27 = ？", "52", "62", "63", "72", 2);
            config[2102] = new StudentQuizConfig(2102, 2, "数学", "84 - 39 = ？", "45", "44", "55", "35", 1);
            config[2103] = new StudentQuizConfig(2103, 2, "数学", "6 × 7 = ？", "36", "42", "48", "49", 2);
            config[2104] = new StudentQuizConfig(2104, 2, "数学", "56 ÷ 8 = ？", "6", "7", "8", "9", 2);
            config[2105] = new StudentQuizConfig(2105, 2, "数学", "3 × 8 + 10 = ？", "24", "32", "34", "38", 3);
            config[2106] = new StudentQuizConfig(2106, 2, "数学", "100 - 46 = ？", "44", "54", "64", "56", 2);
            config[2107] = new StudentQuizConfig(2107, 2, "数学", "9 × 9 = ？", "72", "81", "89", "99", 2);
            config[2108] = new StudentQuizConfig(2108, 2, "数学", "72 ÷ 9 = ？", "7", "8", "9", "6", 2);
            config[2109] = new StudentQuizConfig(2109, 2, "数学", "1 元 = （ ）角", "10", "100", "5", "20", 1);
            config[2110] = new StudentQuizConfig(2110, 2, "数学", "1 米 = （ ）厘米", "10", "50", "100", "1000", 3);
            config[2111] = new StudentQuizConfig(2111, 2, "数学", "小明有 24 颗糖，平均分给 6 个小朋友，每人几颗？", "3颗", "4颗", "5颗", "6颗", 2);
            config[2112] = new StudentQuizConfig(2112, 2, "数学", "一盒有 8 支笔，5 盒共有多少支？", "13支", "32支", "40支", "45支", 3);
            config[2113] = new StudentQuizConfig(2113, 2, "数学", "45 + 38 = ？", "73", "83", "82", "93", 2);
            config[2114] = new StudentQuizConfig(2114, 2, "数学", "70 - 28 = ？", "42", "48", "38", "52", 1);
            config[2115] = new StudentQuizConfig(2115, 2, "数学", "4 × 6 = ？", "20", "24", "28", "26", 2);
            config[2116] = new StudentQuizConfig(2116, 2, "数学", "36 ÷ 4 = ？", "6", "7", "8", "9", 4);
            config[2117] = new StudentQuizConfig(2117, 2, "数学", "一个角有几条边？", "1条", "2条", "3条", "4条", 2);
            config[2118] = new StudentQuizConfig(2118, 2, "数学", "时针从 12 走到 3，经过几小时？", "2小时", "3小时", "4小时", "12小时", 2);
            config[2119] = new StudentQuizConfig(2119, 2, "数学", "25 + 25 + 25 = ？", "50", "65", "75", "85", 3);
            config[2120] = new StudentQuizConfig(2120, 2, "数学", "8 × 7 - 6 = ？", "48", "50", "56", "62", 2);

            RebuildIndex();

        }

        private static void RebuildIndex()
        {
            foreach (var kv in config)
            {
            }
        }

        public static StudentQuizConfig GetConfig(int id)
        {
            StudentQuizConfig data;
            if (config.TryGetValue(id, out data))
            {
                return data;
            }
            throw new NullReferenceException(string.Format("配置表StudentQuizConfig不存在id={0}", id));
        }


        public static bool HasConfig(int id)
        {
            if (config.ContainsKey(id))
            {
                return true;
            }
            return false;
        }

        public static void Assign(int id, StudentQuizConfig configData)
        {
            config[id] = configData;
        }

        public static void Add(int id, StudentQuizConfig configData)
        {
            if (!config.ContainsKey(id))
            {
                config.Add(id, configData);
            }
        }

        public static void Remove(int id)
        {
            if (config.ContainsKey(id))
            {
                config.Remove(id);
            }
        }
    }
}
