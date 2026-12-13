using System;
using System.Collections;
using System.Collections.Generic;

namespace CommonConfig
{
    public class PlayerLevelConfig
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
            {"ExpToNext", new FieldMetaInfo("升级所需经验", "int", 60)},
            {"SlotCount", new FieldMetaInfo("上阵格子数", "int", 60)},
            {"MeleeCount", new FieldMetaInfo("步兵数量", "int", 60)},
            {"RangedCount", new FieldMetaInfo("弓兵数量", "int", 60)},
            {"Quality2Rate", new FieldMetaInfo("品质2概率（独立买卡按等级刷牌；品质1=100-品质2-品质3-品质4-品质5，无需填）", "int", 60)},
            {"Quality3Rate", new FieldMetaInfo("品质3概率（独立买卡按等级刷牌）", "int", 60)},
            {"Quality4Rate", new FieldMetaInfo("品质4概率（独立买卡按等级刷牌）", "int", 60)},
            {"Quality5Rate", new FieldMetaInfo("品质5概率（独立买卡按等级刷牌）", "int", 60)},
            {"SummonCoef", new FieldMetaInfo("召唤物属性系数（专属道具召唤单位：攻击/生命 = SoldierConfig 基础值 × 该系数，随玩家等级成长）", "float", 60)},
        };

        public static Dictionary<string, FieldMetaInfo> FieldMeta { get { return fieldMeta; } }

        private static List<CellMeta> cellMeta = new List<CellMeta>();
        public static List<CellMeta> CellMetas { get { return cellMeta; } }

        /// <summary>
        ///序列（即玩家等级，1~10，最高10级）
        /// </summary>
        public int Id;
        /// <summary>
        ///升级所需经验（达到该值升到下一级；满级10级为0）
        /// </summary>
        public int ExpToNext;
        /// <summary>
        ///上阵格子数（10级后9个格子全解锁）
        /// </summary>
        public int SlotCount;
        /// <summary>
        ///步兵数量（10级达到最大5）
        /// </summary>
        public int MeleeCount;
        /// <summary>
        ///弓兵数量（10级达到最大3）
        /// </summary>
        public int RangedCount;
        /// <summary>
        ///品质2概率（独立买卡按等级刷牌；品质1=100-品质2-品质3-品质4-品质5）
        /// </summary>
        public int Quality2Rate;
        /// <summary>
        ///品质3概率（独立买卡按等级刷牌）
        /// </summary>
        public int Quality3Rate;
        /// <summary>
        ///品质4概率（独立买卡按等级刷牌）
        /// </summary>
        public int Quality4Rate;
        /// <summary>
        ///品质5概率（独立买卡按等级刷牌）
        /// </summary>
        public int Quality5Rate;
        /// <summary>
        ///召唤物属性系数（专属道具召唤单位：攻击/生命 = SoldierConfig 基础值 × 该系数）
        /// </summary>
        public float SummonCoef;


        public PlayerLevelConfig(int Id, int ExpToNext, int SlotCount, int MeleeCount, int RangedCount, int Quality2Rate, int Quality3Rate, int Quality4Rate, int Quality5Rate, float SummonCoef)
        {
            this.Id = Id;
            this.ExpToNext = ExpToNext;
            this.SlotCount = SlotCount;
            this.MeleeCount = MeleeCount;
            this.RangedCount = RangedCount;
            this.Quality2Rate = Quality2Rate;
            this.Quality3Rate = Quality3Rate;
            this.Quality4Rate = Quality4Rate;
            this.Quality5Rate = Quality5Rate;
            this.SummonCoef = SummonCoef;
        }

        public PlayerLevelConfig() { }

        private static Dictionary<int, PlayerLevelConfig> config = new Dictionary<int, PlayerLevelConfig>();
        public static Dictionary<int, PlayerLevelConfig>.ValueCollection ConfigList
        {
            get { return config.Values; }
        }

        public static void Refresh(Dictionary<int, PlayerLevelConfig> dict)
        {
            config.Clear();
            config = dict;
            RebuildIndex();
        }

        public static void Load()
        {
            config.Clear();
            config[1] = new PlayerLevelConfig(1, 2, 1, 1, 0, 0, 0, 0, 0, 1.0f);
            config[2] = new PlayerLevelConfig(2, 6, 2, 1, 0, 15, 0, 0, 0, 1.2f);
            config[3] = new PlayerLevelConfig(3, 10, 3, 2, 0, 25, 5, 0, 0, 1.4f);
            config[4] = new PlayerLevelConfig(4, 16, 4, 2, 1, 28, 12, 0, 0, 1.6f);
            config[5] = new PlayerLevelConfig(5, 24, 5, 3, 1, 30, 17, 3, 0, 1.8f);
            config[6] = new PlayerLevelConfig(6, 36, 6, 3, 2, 30, 21, 6, 1, 2.0f);
            config[7] = new PlayerLevelConfig(7, 50, 7, 4, 2, 29, 24, 9, 2, 2.2f);
            config[8] = new PlayerLevelConfig(8, 64, 8, 4, 3, 29, 25, 10, 3, 2.4f);
            config[9] = new PlayerLevelConfig(9, 80, 9, 5, 3, 29, 26, 11, 4, 2.6f);
            config[10] = new PlayerLevelConfig(10, 0, 10, 5, 4, 28, 26, 13, 6, 2.8f);

            RebuildIndex();

        }

        private static void RebuildIndex()
        {
            foreach (var kv in config)
            {
            }
        }

        public static PlayerLevelConfig GetConfig(int id)
        {
            PlayerLevelConfig data;
            if (config.TryGetValue(id, out data))
            {
                return data;
            }
            throw new NullReferenceException(string.Format("配置表PlayerLevelConfig不存在id={0}", id));
        }


        public static bool HasConfig(int id)
        {
            if (config.ContainsKey(id))
            {
                return true;
            }
            return false;
        }

        public static void Assign(int id, PlayerLevelConfig configData)
        {
            config[id] = configData; 
        }

        public static void Add(int id, PlayerLevelConfig configData)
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
