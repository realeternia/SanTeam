using System;
using System.Collections;
using System.Collections.Generic;

namespace CommonConfig
{
    public class SoldierLevelConfig
    {
        /// <summary>
        ///等级（1~30，最高30级；属性加成为每级增量，按 1~当前等级累加）
        /// </summary>
        public int Id;
        /// <summary>
        ///从本级升到下一级所需金币（满级为0）
        /// </summary>
        public int Cost;
        /// <summary>
        ///步兵每级攻击增量
        /// </summary>
        public float MeleeAtkAdd;
        /// <summary>
        ///步兵每级生命增量
        /// </summary>
        public float MeleeHpAdd;
        /// <summary>
        ///弓兵每级攻击增量
        /// </summary>
        public float RangedAtkAdd;
        /// <summary>
        ///弓兵每级生命增量
        /// </summary>
        public float RangedHpAdd;


        public SoldierLevelConfig(int Id, int Cost, float MeleeAtkAdd, float MeleeHpAdd, float RangedAtkAdd, float RangedHpAdd)
        {
            this.Id = Id;
            this.Cost = Cost;
            this.MeleeAtkAdd = MeleeAtkAdd;
            this.MeleeHpAdd = MeleeHpAdd;
            this.RangedAtkAdd = RangedAtkAdd;
            this.RangedHpAdd = RangedHpAdd;

        }

        public SoldierLevelConfig() { }

        private static Dictionary<int, SoldierLevelConfig> config = new Dictionary<int, SoldierLevelConfig>();
        public static Dictionary<int, SoldierLevelConfig>.ValueCollection ConfigList
        {
            get
            {
                return config.Values;
            }
        }

        public static void Refresh(Dictionary<int, SoldierLevelConfig> dict)
        {
            config.Clear();
            config = dict;
            RebuildIndex();
        }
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
            {"Id", new FieldMetaInfo("等级", "int", 60)},
            {"Cost", new FieldMetaInfo("升级到下一级花费金币（满级为0）", "int", 60)},
            {"MeleeAtkAdd", new FieldMetaInfo("步兵每级攻击增量", "float", 60)},
            {"MeleeHpAdd", new FieldMetaInfo("步兵每级生命增量", "float", 60)},
            {"RangedAtkAdd", new FieldMetaInfo("弓兵每级攻击增量", "float", 60)},
            {"RangedHpAdd", new FieldMetaInfo("弓兵每级生命增量", "float", 60)},
        };

        public static Dictionary<string, FieldMetaInfo> FieldMeta { get { return fieldMeta; } }

        private static List<CellMeta> cellMeta = new List<CellMeta>();
        public static List<CellMeta> CellMetas { get { return cellMeta; } }

        public static void Load()
        {
            config.Clear();
            // 士兵等级 = 玩家等级自然升级 + 花金币额外升级，数量由玩家等级(PlayerLevelConfig)决定
            // 花费从 5 金起、每 2 级 +1 金；属性加成为每级增量并按 10 级段递增，PlayerInfo 累加 1~当前等级
            // 非步兵/弓兵(召唤物、怪物)不享受
            config[1] = new SoldierLevelConfig(1, 5, 5f, 60f, 7f, 45f);
            config[2] = new SoldierLevelConfig(2, 5, 5f, 60f, 7f, 45f);
            config[3] = new SoldierLevelConfig(3, 6, 5f, 60f, 7f, 45f);
            config[4] = new SoldierLevelConfig(4, 6, 5f, 60f, 7f, 45f);
            config[5] = new SoldierLevelConfig(5, 7, 5f, 60f, 7f, 45f);
            config[6] = new SoldierLevelConfig(6, 7, 5f, 60f, 7f, 45f);
            config[7] = new SoldierLevelConfig(7, 8, 5f, 60f, 7f, 45f);
            config[8] = new SoldierLevelConfig(8, 8, 5f, 60f, 7f, 45f);
            config[9] = new SoldierLevelConfig(9, 9, 5f, 60f, 7f, 45f);
            config[10] = new SoldierLevelConfig(10, 9, 5f, 60f, 7f, 45f);
            config[11] = new SoldierLevelConfig(11, 10, 7f, 85f, 9f, 60f);
            config[12] = new SoldierLevelConfig(12, 10, 7f, 85f, 9f, 60f);
            config[13] = new SoldierLevelConfig(13, 11, 7f, 85f, 9f, 60f);
            config[14] = new SoldierLevelConfig(14, 11, 7f, 85f, 9f, 60f);
            config[15] = new SoldierLevelConfig(15, 12, 7f, 85f, 9f, 60f);
            config[16] = new SoldierLevelConfig(16, 12, 7f, 85f, 9f, 60f);
            config[17] = new SoldierLevelConfig(17, 13, 7f, 85f, 9f, 60f);
            config[18] = new SoldierLevelConfig(18, 13, 7f, 85f, 9f, 60f);
            config[19] = new SoldierLevelConfig(19, 14, 7f, 85f, 9f, 60f);
            config[20] = new SoldierLevelConfig(20, 14, 7f, 85f, 9f, 60f);
            config[21] = new SoldierLevelConfig(21, 15, 9f, 110f, 11f, 75f);
            config[22] = new SoldierLevelConfig(22, 15, 9f, 110f, 11f, 75f);
            config[23] = new SoldierLevelConfig(23, 16, 9f, 110f, 11f, 75f);
            config[24] = new SoldierLevelConfig(24, 16, 9f, 110f, 11f, 75f);
            config[25] = new SoldierLevelConfig(25, 17, 9f, 110f, 11f, 75f);
            config[26] = new SoldierLevelConfig(26, 17, 9f, 110f, 11f, 75f);
            config[27] = new SoldierLevelConfig(27, 18, 9f, 110f, 11f, 75f);
            config[28] = new SoldierLevelConfig(28, 18, 9f, 110f, 11f, 75f);
            config[29] = new SoldierLevelConfig(29, 19, 9f, 110f, 11f, 75f);
            config[30] = new SoldierLevelConfig(30, 0, 9f, 110f, 11f, 75f);

            RebuildIndex();

        }

        private static void RebuildIndex()
        {
            foreach (var kv in config)
            {
            }
        }

        public static SoldierLevelConfig GetConfig(int id)
        {
            SoldierLevelConfig data;
            if (config.TryGetValue(id, out data))
            {
                return data;
            }
            throw new NullReferenceException(string.Format("配置表SoldierLevelConfig不存在id={0}", id));
        }


        public static bool HasConfig(int id)
        {
            if (config.ContainsKey(id))
            {
                return true;
            }
            return false;
        }

        public static void Assign(int id, SoldierLevelConfig configData)
        {
            config[id] = configData; 
        }

        public static void Add(int id, SoldierLevelConfig configData)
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
