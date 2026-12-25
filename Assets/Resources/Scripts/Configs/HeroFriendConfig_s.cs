using System;
using System.Collections;
using System.Collections.Generic;

namespace CommonConfig
{
    public class HeroFriendConfig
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
            {"Name", new FieldMetaInfo("名字", "string", 0)},
            {"Level", new FieldMetaInfo("支援级别（3最高，1最低（比如共事））", "int", 60)},
            {"Type", new FieldMetaInfo("羁绊类型（智谋/伤害/状态/辅助等）", "string", 60)},
            {"Heros", new FieldMetaInfo("英雄列表，一组 5-8 人", "int[]", 686)},
            {"SkillId", new FieldMetaInfo("关联技能缩写", "string", 60)},
            {"LineColor", new FieldMetaInfo("连线颜色", "string", 0)},
        };

        public static Dictionary<string, FieldMetaInfo> FieldMeta { get { return fieldMeta; } }

        private static List<CellMeta> cellMeta = new List<CellMeta>();
        public static List<CellMeta> CellMetas { get { return cellMeta; } }

        /// <summary>
        ///序列
        /// </summary>
        public int Id;
        /// <summary>
        ///名字
        /// </summary>
        public string Name;
        /// <summary>
        ///支援级别（3最高，1最低（比如共事））
        /// </summary>
        public int Level;
        /// <summary>
        ///羁绊类型（智谋/伤害/状态/辅助等）
        /// </summary>
        public string Type;
        /// <summary>
        ///英雄列表，一组 5-8 人
        /// </summary>
        public int[] Heros;
        /// <summary>
        ///关联技能（>0 表示特殊连锁：激活该技能且不再加属性；=0 表示普通连线加属性）
        /// </summary>
        public string SkillId;
        /// <summary>
        ///连线颜色（特殊连锁的拉线颜色，HTML色值如 #FF0000）
        /// </summary>
        public string LineColor;


        public HeroFriendConfig(int Id, string Name, int Level, string Type, int[] Heros, string SkillId, string LineColor)
        {
            this.Id = Id;
            this.Name = Name;
            this.Level = Level;
            this.Type = Type;
            this.Heros = Heros;
            this.SkillId = SkillId;
            this.LineColor = LineColor;
        }

        public HeroFriendConfig() { }

        private static Dictionary<int, HeroFriendConfig> config = new Dictionary<int, HeroFriendConfig>();
        public static Dictionary<int, HeroFriendConfig>.ValueCollection ConfigList
        {
            get { return config.Values; }
        }

        public static void Refresh(Dictionary<int, HeroFriendConfig> dict)
        {
            config.Clear();
            config = dict;
            RebuildIndex();
        }

        public static void Load()
        {
            config.Clear();
            config[1] = new HeroFriendConfig(1, "无双", 1, "伤害", new int[]{101002,104001,102006,104006,105005,102026,103010,102029,103009,101035,108006}, "双", "#3399CC");
            config[2] = new HeroFriendConfig(2, "野火", 1, "智谋", new int[]{103008,104003,101012,101018,103024,102001,105017,105025}, "火", "#FF0000");
            config[3] = new HeroFriendConfig(3, "骑射", 1, "伤害", new int[]{104009,102007,101001,108002,102014,102030,103018,101024,102026,110012,106004}, "冷", "#0077FF");
            config[4] = new HeroFriendConfig(4, "风华", 1, "伤害", new int[]{104004,100025,101023,102025,106003,102010,105014,103008,103011,102033,103034}, "华", "#3789C2");
            config[5] = new HeroFriendConfig(5, "仁德", 1, "辅助", new int[]{110003,100001,103007,110011,101005,103013,101042,110012}, "仁", "#FFAA33");
            config[6] = new HeroFriendConfig(6, "异禀", 1, "状态", new int[]{100003,100026,105001,102001,105020,103006,102020,102024,100024,108003,108010,107006}, "异", "#FFCC00");
            config[7] = new HeroFriendConfig(7, "济世", 1, "辅助", new int[]{100005,101012,102022,101031,105014,101004,101014,110011,103012,103031,107010,100026}, "济", "#FFD700");
            config[8] = new HeroFriendConfig(8, "益壮", 1, "状态", new int[]{101008,101022,103005,100002,101026,105017,103006,105024,107001,108007}, "老", "#CC7A00");
            config[9] = new HeroFriendConfig(9, "陷阵", 1, "伤害", new int[]{102004,103019,102009,101007,103030,101008,108011,104002,107003}, "破", "#FF6600");
            config[10] = new HeroFriendConfig(10, "深谋", 1, "智谋", new int[]{102011,104007,106003,106008,102016,105011,102027,105021,101015,102017,101010,100006}, "谋", "#0000FF");
            config[11] = new HeroFriendConfig(11, "严明", 1, "辅助", new int[]{101003,102012,106006,102021,103012,102028,102029,102016,105008,107001,107003,100023,107004,105024}, "律", "#556688");
            config[12] = new HeroFriendConfig(12, "王佐", 1, "辅助", new int[]{102003,105007,105013,105019,102010,102033,102017,101020,103016,107005,108002,108014}, "佐", "#AA8800");
            config[13] = new HeroFriendConfig(13, "迅捷", 1, "伤害", new int[]{106001,110002,104010,103033,104002,108004}, "连", "#339933");
            config[14] = new HeroFriendConfig(14, "悍将", 1, "伤害", new int[]{101005,105009,103021,101033,104009,106002,102019,105010,106005,108005}, "穿", "#FF3399");
            config[15] = new HeroFriendConfig(15, "义胆", 1, "辅助", new int[]{101001,101009,104008,101002,104004,103026,103023,105006,102018,100023,108005}, "护", "#453572");
            config[17] = new HeroFriendConfig(17, "望族", 1, "状态", new int[]{100006,100025,102002,102003,103015,103014,102036,103007,101029,105012}, "族", "#996633");
            config[18] = new HeroFriendConfig(18, "将相", 1, "状态", new int[]{103025,102019,103029,103011,105011,101017,105025,107007,102040,107002,106011,107004}, "兼", "#5588AA");
            config[19] = new HeroFriendConfig(19, "自守", 1, "状态", new int[]{102008,102012,105003,103025,105021,102007,103017,101016,106010,108007,108012}, "刺", "#997757");
            config[21] = new HeroFriendConfig(21, "温良", 1, "状态", new int[]{100007,102023,100011,102008,102038,101033,101034,110006,101006,102039,107006,107002}, "俭", "#88AA66");
            config[22] = new HeroFriendConfig(22, "背水", 1, "辅助", new int[]{102015,102014,101013,103003,103004,102031,105002,104003,100012,108008,108013}, "背", "#773599");
            config[23] = new HeroFriendConfig(23, "偷袭", 1, "伤害", new int[]{105001,101007,103020,103010,102013,104008,101035,101032}, "偷", "#553333");
            config[24] = new HeroFriendConfig(24, "文采", 1, "辅助", new int[]{100002,102024,103013,100008,101004,101020,102037,105026,107008,107009,106012,103031,104010}, "文", "#7A5CB8");
            config[26] = new HeroFriendConfig(26, "铁骑", 1, "伤害", new int[]{101003,106001,106002,102005,101025,102034,105010,103024,101034,101011,102023,108009,108008,107005,108015}, "冲", "#FF9933");
            config[27] = new HeroFriendConfig(27, "智勇", 1, "智谋", new int[]{103004,100003,101006,102005,105022,105006,105005,103022,102009,103032,108006}, "镜", "#CC99CC");
            config[29] = new HeroFriendConfig(29, "虎狼", 1, "伤害", new int[]{100004,102002,103003,102032,100013,105007,101010,102006,104013,104011}, "突", "#FF3366");
            config[31] = new HeroFriendConfig(31, "枭雄", 1, "状态", new int[]{100004,101024,100009,105018,104001,102036,105015,108004,104007,108003}, "枭", "#CC0000");
            config[32] = new HeroFriendConfig(32, "安民", 1, "辅助", new int[]{106007,100001,102004,102018,103014,105023,105002,101019,101040,101041,107007,110006}, "民", "#339933");

            RebuildIndex();

        }

        private static void RebuildIndex()
        {
            foreach (var kv in config)
            {
            }
        }

        public static HeroFriendConfig GetConfig(int id)
        {
            HeroFriendConfig data;
            if (config.TryGetValue(id, out data))
            {
                return data;
            }
            throw new NullReferenceException(string.Format("配置表HeroFriendConfig不存在id={0}", id));
        }


        public static bool HasConfig(int id)
        {
            if (config.ContainsKey(id))
            {
                return true;
            }
            return false;
        }

        public static void Assign(int id, HeroFriendConfig configData)
        {
            config[id] = configData; 
        }

        public static void Add(int id, HeroFriendConfig configData)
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
