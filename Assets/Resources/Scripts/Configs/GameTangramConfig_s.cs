﻿﻿﻿using System;
using System.Collections;
using System.Collections.Generic;

namespace CommonConfig
{
    public class GameTangramConfig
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
            {"Name", new FieldMetaInfo("题目名字", "string", 0)},
            {"Difficulty", new FieldMetaInfo("难度（1~5，几颗星）", "int", 60)},
            {"TechPoints", new FieldMetaInfo("首通科技点（首次完成发放）", "int", 60)},
            {"Slot1", new FieldMetaInfo("第1块：类型,x,y,旋转[,翻转]", "string", 0)},
            {"Slot2", new FieldMetaInfo("第2块：类型,x,y,旋转[,翻转]", "string", 0)},
            {"Slot3", new FieldMetaInfo("第3块：类型,x,y,旋转[,翻转]", "string", 0)},
            {"Slot4", new FieldMetaInfo("第4块：类型,x,y,旋转[,翻转]", "string", 0)},
            {"Slot5", new FieldMetaInfo("第5块：类型,x,y,旋转[,翻转]", "string", 0)},
            {"Slot6", new FieldMetaInfo("第6块：类型,x,y,旋转[,翻转]", "string", 0)},
            {"Slot7", new FieldMetaInfo("第7块：类型,x,y,旋转[,翻转]", "string", 0)},
        };

        public static Dictionary<string, FieldMetaInfo> FieldMeta { get { return fieldMeta; } }

        private static List<CellMeta> cellMeta = new List<CellMeta>();
        public static List<CellMeta> CellMetas { get { return cellMeta; } }

        /// <summary>
        ///序列
        /// </summary>
        public int Id;
        /// <summary>
        ///题目名字
        /// </summary>
        public string Name;
        /// <summary>
        ///难度（1~5，几颗星）
        /// </summary>
        public int Difficulty;
        /// <summary>
        ///首通科技点（首次完成发放）
        /// </summary>
        public int TechPoints;
        /// <summary>
        ///第1块：类型,x,y,旋转[,翻转]（类型 0大三角 1中三角 2小三角 3正方形 4平行四边形；x,y 为重心坐标（格）；旋转填 0/45/.../315；翻转 0 或 1，可省略）
        /// </summary>
        public string Slot1;
        /// <summary>
        ///第2块：类型,x,y,旋转
        /// </summary>
        public string Slot2;
        /// <summary>
        ///第3块：类型,x,y,旋转
        /// </summary>
        public string Slot3;
        /// <summary>
        ///第4块：类型,x,y,旋转
        /// </summary>
        public string Slot4;
        /// <summary>
        ///第5块：类型,x,y,旋转
        /// </summary>
        public string Slot5;
        /// <summary>
        ///第6块：类型,x,y,旋转
        /// </summary>
        public string Slot6;
        /// <summary>
        ///第7块：类型,x,y,旋转
        /// </summary>
        public string Slot7;


        public GameTangramConfig(int Id, string Name, int Difficulty, int TechPoints,
            string Slot1, string Slot2, string Slot3, string Slot4, string Slot5, string Slot6, string Slot7)
        {
            this.Id = Id;
            this.Name = Name;
            this.Difficulty = Difficulty;
            this.TechPoints = TechPoints;
            this.Slot1 = Slot1;
            this.Slot2 = Slot2;
            this.Slot3 = Slot3;
            this.Slot4 = Slot4;
            this.Slot5 = Slot5;
            this.Slot6 = Slot6;
            this.Slot7 = Slot7;
        }

        public GameTangramConfig() { }

        private static Dictionary<int, GameTangramConfig> config = new Dictionary<int, GameTangramConfig>();
        public static Dictionary<int, GameTangramConfig>.ValueCollection ConfigList
        {
            get { return config.Values; }
        }

        public static void Refresh(Dictionary<int, GameTangramConfig> dict)
        {
            config.Clear();
            config = dict;
            RebuildIndex();
        }

        public static void Load()
        {
            config.Clear();
            config[30001] = new GameTangramConfig(30001, "正方形", 1, 1,
                "0,1.3333,4,0", "0,4,6.6667,270", "1,6.6667,1.3333,0", "2,4,2.6667,0",
                "2,7.3333,6,90", "3,6,4,0", "4,3,1,0");
            config[30002] = new GameTangramConfig(30002, "大三角", 2, 2,
                "1,1.3333,1.3333,270", "2,2.6667,4,270", "2,6,0.6667,0", "3,4,2,270",
                "4,1,5,270", "0,1.3333,-4,0", "0,4,-1.3333,270");
            config[30003] = new GameTangramConfig(30003, "平行四边形", 2, 2,
                "1,6.6667,1.3333,0", "2,4,2.6667,0", "2,7.3333,6,90", "3,6,4,0",
                "4,3,1,0", "0,1.3333,-4,0", "0,4,-1.3333,270");
            config[30004] = new GameTangramConfig(30004, "舞者", 3, 3,
                "0,4.7141,8.9559,45,1", "0,6.8099,5.7368,270,0", "1,6.1705,13.3850,270,1", "3,6.8370,10.7187,270,0",
                "4,9.8374,11.7185,0,1", "2,6.5466,2,270,0", "2,1.8856,11.8281,315,0");
            config[30005] = new GameTangramConfig(30005, "数字2", 3, 3,
                "0,7.6131,7.5761,0,1", "1,10.2799,10.6664,180,0", "2,12.5856,10.3053,0,0", "0,10.2797,4,180,1",
                "4,3,3.0775,180,0", "3,6.0116,2.089,270,0", "2,8.0035,1.138,225,0");
            config[30006] = new GameTangramConfig(30006, "人形", 3, 3,
                "0,5.8290,10.6192,90,1", "0,6.8281,4.1618,90,0", "3,5.8707,13.9526,0,0", "4,3.0619,5.0622,270,1",
                "1,5.0048,6.8910,45,0", "2,1.8856,0.9430,225,0", "2,11.4191,1.8856,315,0");
            config[30007] = new GameTangramConfig(30007, "蜡烛", 2, 2,
                "0,4.6569,6.0230,180,0", "0,4,1.3333,270,1", "3,4.086,12.2995,315,0", "4,4.2839,17.4375,90,1",
                "1,3.9988,9.9305,45,1", "2,2.6721,4.0187,270,0", "2,2.6721,8.0273,270,0");
            config[30008] = new GameTangramConfig(30008, "数字0", 3, 3,
                "2,2.248,10.703,0,0", "0,5.771,10.151,45,0", "1,1.334,8.703,270,1", "2,1.333,6.036,90,0",
                "0,2.265,1.886,45,1", "3,5.983,2.054,0,0", "4,6.849,5.187,90,0");
            config[30009] = new GameTangramConfig(30009, "数字1", 2, 2,
                "3,2,12,270,0", "1,4.667,12.667,90,0", "2,3.333,10.001,90,0", "4,5,9,90,0",
                "0,3.334,6,0,0", "2,5.333,4,90,0", "0,4,1.333,270,1");
            config[30010] = new GameTangramConfig(30010, "数字2", 3, 3,
                "4,2.828,11.936,225,1", "3,5.761,11.455,270,0", "0,5.735,7.543,135,1", "0,4.05,3.771,135,0",
                "1,5.026,0.977,225,1", "2,6.912,1.919,315,0", "2,8.798,0.957,135,0");

            RebuildIndex();

        }

        private static void RebuildIndex()
        {
            foreach (var kv in config)
            {
            }
        }

        public static GameTangramConfig GetConfig(int id)
        {
            GameTangramConfig data;
            if (config.TryGetValue(id, out data))
            {
                return data;
            }
            throw new NullReferenceException(string.Format("配置表GameTangramConfig不存在id={0}", id));
        }


        public static bool HasConfig(int id)
        {
            if (config.ContainsKey(id))
            {
                return true;
            }
            return false;
        }

        public static void Assign(int id, GameTangramConfig configData)
        {
            config[id] = configData; 
        }

        public static void Add(int id, GameTangramConfig configData)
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
