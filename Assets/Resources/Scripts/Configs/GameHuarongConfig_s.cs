using System;
using System.Collections.Generic;

namespace CommonConfig
{
    public class GameHuarongConfig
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
            {"Name", new FieldMetaInfo("关卡名字", "string", 0)},
            {"Difficulty", new FieldMetaInfo("难度（1~5，几颗星）", "int", 60)},
            {"TechPoints", new FieldMetaInfo("首通科技点（首次通关发放）", "int", 60)},
            {"GoalCol", new FieldMetaInfo("出口格列（曹操2x2左上角，0开始）", "int", 60)},
            {"GoalRow", new FieldMetaInfo("出口格行（曹操2x2左上角，0开始）", "int", 60)},
            {"Blocks", new FieldMetaInfo("拼块列表：类型,列,行,英雄Id;...", "string", 0)},
        };

        public static Dictionary<string, FieldMetaInfo> FieldMeta { get { return fieldMeta; } }

        private static List<CellMeta> cellMeta = new List<CellMeta>();
        public static List<CellMeta> CellMetas { get { return cellMeta; } }

        /// <summary>
        ///序列
        /// </summary>
        public int Id;
        /// <summary>
        ///关卡名字
        /// </summary>
        public string Name;
        /// <summary>
        ///难度（1~5，几颗星）
        /// </summary>
        public int Difficulty;
        /// <summary>
        ///首通科技点（首次通关发放）
        /// </summary>
        public int TechPoints;
        /// <summary>
        ///出口格列（曹操2x2左上角，0开始）
        /// </summary>
        public int GoalCol;
        /// <summary>
        ///出口格行（曹操2x2左上角，0开始）
        /// </summary>
        public int GoalRow;
        /// <summary>
        ///拼块列表：类型,列,行,英雄Id;...
        ///（类型 0=2x2 1=2x1横 2=1x2竖 3=1x1；列/行为左上角格坐标，0开始）
        /// </summary>
        public string Blocks;


        public GameHuarongConfig(int Id, string Name, int Difficulty, int TechPoints, int GoalCol, int GoalRow, string Blocks)
        {
            this.Id = Id;
            this.Name = Name;
            this.Difficulty = Difficulty;
            this.TechPoints = TechPoints;
            this.GoalCol = GoalCol;
            this.GoalRow = GoalRow;
            this.Blocks = Blocks;
        }

        public GameHuarongConfig() { }

        private static Dictionary<int, GameHuarongConfig> config = new Dictionary<int, GameHuarongConfig>();
        public static Dictionary<int, GameHuarongConfig>.ValueCollection ConfigList
        {
            get { return config.Values; }
        }

        public static void Refresh(Dictionary<int, GameHuarongConfig> dict)
        {
            config.Clear();
            config = dict;
            RebuildIndex();
        }

        public static void Load()
        {
            config.Clear();
            // 第1关：曹操 + 2 个小兵，5 步可过
            config[31001] = new GameHuarongConfig(31001, "初出茅庐", 1, 1, 1, 3,
                "0,0,0,100002;3,1,2,110003;3,2,1,102005");
            // 第2关：加两名竖将和关羽横块，12 步可过
            config[31002] = new GameHuarongConfig(31002, "三英聚义", 2, 2, 1, 3,
                "0,0,0,100002;2,2,0,101002;2,3,0,101001;1,0,2,101005;3,2,2,110003;3,0,3,102005");
            // 第3关：曹操居中，四将环绕，20 步可过
            config[31003] = new GameHuarongConfig(31003, "五虎下山", 3, 3, 1, 3,
                "0,1,0,100002;2,0,0,101002;2,3,0,101001;2,0,2,101003;1,1,2,101005;3,1,3,110003;3,0,4,102005");
            // 第4关：经典横刀立马简化版，53 步可过
            config[31004] = new GameHuarongConfig(31004, "过关斩将", 4, 4, 1, 3,
                "0,1,0,100002;2,0,0,101002;2,3,0,101001;2,0,2,101003;2,3,2,101008;1,1,2,101005;3,1,3,110003;3,2,3,102005;3,0,4,102007;3,3,4,104001");
            // 第5关：齐头并进，四卒并排卡住底部中路
            config[31005] = new GameHuarongConfig(31005, "齐头并进", 4, 4, 1, 3,
                "0,1,0,100002;2,0,0,101002;2,3,0,101001;2,0,2,101003;2,3,2,101008;1,1,2,101005;3,1,3,0;3,2,3,0;3,1,4,0;3,2,4,0");
            // 第6关：兵分三路，底行四卒一字排开
            config[31006] = new GameHuarongConfig(31006, "兵分三路", 5, 5, 1, 3,
                "0,1,0,100002;2,0,0,101002;2,3,0,101001;2,0,2,101003;2,3,2,101008;1,1,2,101005;3,0,4,0;3,1,4,0;3,2,4,0;3,3,4,0");
            // 第7关：层层设防，中路留口，较易
            config[31007] = new GameHuarongConfig(31007, "层层设防", 3, 3, 1, 3,
                "0,1,0,100002;2,0,0,101002;2,3,0,101001;2,0,2,101003;2,3,2,101008;1,1,2,101005;3,0,4,0;3,1,4,0");
            // 第8关：关门捉贼，两卒把守上方两角
            config[31008] = new GameHuarongConfig(31008, "关门捉贼", 4, 4, 1, 3,
                "0,1,0,100002;3,0,0,0;3,3,0,0;2,0,1,101002;2,3,1,101001;1,1,2,101005;2,0,3,101003;2,3,3,101008;3,1,3,0;3,2,3,0");
            // 第9关：金蝉脱壳，底行全空，容易
            config[31009] = new GameHuarongConfig(31009, "金蝉脱壳", 2, 2, 1, 3,
                "0,1,0,100002;2,0,0,101002;2,3,0,101001;3,1,2,0;3,2,2,0;2,0,2,101003;2,3,2,101008;1,1,3,101005");
            // 第10关：四面楚歌，曹操居中，关羽横在顶上
            config[31010] = new GameHuarongConfig(31010, "四面楚歌", 4, 4, 1, 3,
                "2,0,0,101002;1,1,0,101005;2,3,0,101001;0,1,1,100002;2,0,2,101003;2,3,2,101008;3,1,3,0;3,2,3,0;3,0,4,0;3,3,4,0");
            // 第11关：单骑救主，曹操偏居左侧，上方整行留空，约 8 步可过
            config[31011] = new GameHuarongConfig(31011, "单骑救主", 1, 1, 1, 3,
                "0,0,1,100002;2,2,1,101002;2,3,1,101001;1,0,3,101005;3,0,4,110003;3,3,4,102005");
            // 第12关：空城计，底行整行留空，约 19 步可过
            config[31012] = new GameHuarongConfig(31012, "空城计", 2, 2, 1, 3,
                "0,1,0,100002;2,0,0,101002;2,3,0,101001;1,1,2,101005;2,0,2,101003;2,3,2,101008;3,1,3,110003;3,2,3,102005");
            // 第13关：声东击西，四将贴身夹住曹操，约 22 步可过
            config[31013] = new GameHuarongConfig(31013, "声东击西", 3, 3, 1, 3,
                "0,1,0,100002;2,0,1,101002;2,3,1,101001;1,1,2,101005;2,0,3,101003;2,3,3,101008;3,1,3,110003;3,2,3,102005");
            // 第14关：十面埋伏，曹操困在棋盘正中，约 65 步可过
            config[31014] = new GameHuarongConfig(31014, "十面埋伏", 4, 4, 1, 3,
                "0,1,1,100002;2,0,0,101002;2,3,0,101001;3,1,0,110003;3,2,0,102005;2,0,2,101003;2,3,2,101008;1,1,3,101005;3,0,4,0;3,3,4,0");
            // 第15关：千里走单骑，曹操从左上角出发长途跋涉，约 67 步可过
            config[31015] = new GameHuarongConfig(31015, "千里走单骑", 5, 5, 1, 3,
                "0,0,0,100002;2,2,0,101002;2,3,0,101001;2,0,2,101003;1,1,2,101005;2,3,2,101008;3,1,3,110003;3,2,3,102005;3,1,4,102007;3,2,4,104001");

            RebuildIndex();

        }

        private static void RebuildIndex()
        {
            foreach (var kv in config)
            {
            }
        }

        public static GameHuarongConfig GetConfig(int id)
        {
            GameHuarongConfig data;
            if (config.TryGetValue(id, out data))
            {
                return data;
            }
            throw new NullReferenceException(string.Format("配置表GameHuarongConfig不存在id={0}", id));
        }


        public static bool HasConfig(int id)
        {
            if (config.ContainsKey(id))
            {
                return true;
            }
            return false;
        }

        public static void Assign(int id, GameHuarongConfig configData)
        {
            config[id] = configData; 
        }

        public static void Add(int id, GameHuarongConfig configData)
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
