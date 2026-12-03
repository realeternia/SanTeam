using System;
using System.Collections;
using System.Collections.Generic;

namespace CommonConfig
{
    public class EndRewardConfig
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
            {"Name", new FieldMetaInfo("名次名称（第一名/第六名/其他）", "string", 0, "", true)},
            {"TechPoints", new FieldMetaInfo("额外科技点奖励", "int", 60)},
        };

        public static Dictionary<string, FieldMetaInfo> FieldMeta { get { return fieldMeta; } }

        private static List<CellMeta> cellMeta = new List<CellMeta>();
        public static List<CellMeta> CellMetas { get { return cellMeta; } }

        /// <summary>
        ///序列
        /// </summary>
        public int Id;
        /// <summary>
        ///名次名称（第一名/第六名/其他）
        /// </summary>
        public string Name;
        /// <summary>
        ///额外科技点奖励
        /// </summary>
        public int TechPoints;


        public EndRewardConfig(int Id, string Name, int TechPoints)
        {
            this.Id = Id;
            this.Name = Name;
            this.TechPoints = TechPoints;
        }

        public EndRewardConfig() { }

        private static Dictionary<int, EndRewardConfig> config = new Dictionary<int, EndRewardConfig>();
        public static Dictionary<int, EndRewardConfig>.ValueCollection ConfigList
        {
            get { return config.Values; }
        }

        public static void Refresh(Dictionary<int, EndRewardConfig> dict)
        {
            config.Clear();
            config = dict;
            RebuildIndex();
        }

        public static void Load()
        {
            config.Clear();
            config[1] = new EndRewardConfig(1, "第一名", 10);
            config[2] = new EndRewardConfig(2, "第二名", 7);
            config[3] = new EndRewardConfig(3, "第三名", 5);
            config[4] = new EndRewardConfig(4, "第四名", 3);
            config[5] = new EndRewardConfig(5, "第五名", 2);
            config[6] = new EndRewardConfig(6, "第六名", 1);
            config[7] = new EndRewardConfig(7, "其他", 0);

            RebuildIndex();
        }

        private static void RebuildIndex()
        {
            idxname.Clear();
            foreach (var kv in config)
            {
                if (!string.IsNullOrEmpty(kv.Value.Name)) idxname[kv.Value.Name] = kv.Key;
            }
        }

        public static EndRewardConfig GetConfig(int id)
        {
            EndRewardConfig data;
            if (config.TryGetValue(id, out data))
            {
                return data;
            }
            throw new NullReferenceException(string.Format("配置表EndRewardConfig不存在id={0}", id));
        }

        private static Dictionary<string, int> idxname = new Dictionary<string, int>();
        public static EndRewardConfig GetConfigByname(string val)
        {
            return GetConfig(idxname[val]);
        }

        public static bool HasConfig(int id)
        {
            if (config.ContainsKey(id))
            {
                return true;
            }
            return false;
        }

        public static void Assign(int id, EndRewardConfig configData)
        {
            config[id] = configData;
        }

        public static void Add(int id, EndRewardConfig configData)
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
