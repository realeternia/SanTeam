using System;
using System.Collections;
using System.Collections.Generic;

namespace CommonConfig
{
    public class StudentTalentConfig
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
            {"Des", new FieldMetaInfo("效果说明", "string", 360)},
            {"Shape", new FieldMetaInfo("形状（1=圆形属性，2=方形装备）", "int", 60)},
            {"Category", new FieldMetaInfo("分支（Battle/Development/Institution/Engineering，决定节点颜色）", "string", 0)},
            {"Cost", new FieldMetaInfo("每级消耗科技点", "int", 60)},
            {"MaxLevel", new FieldMetaInfo("最高等级（方形装备固定1级）", "int", 60)},
            {"EffectAttr", new FieldMetaInfo("属性键（atk/ap/hp/armor/magicres/atkspeed/crit/mpRegen/movespeed；方形留空）", "string", 0)},
            {"TargetType", new FieldMetaInfo("作用对象（0=全体武将，1=指定职业）", "int", 60)},
            {"TargetValue", new FieldMetaInfo("职业短名（TargetType=1时填，如 锤/弓/扇；全体留空）", "string", 0)},
            {"ValuePerLevel", new FieldMetaInfo("每级数值（攻速/暴击按百分比填，如3=+3%；方形留0）", "int", 60)},
            {"ItemId", new FieldMetaInfo("装备道具Id（方形必填，ItemConfig.Id）", "int", 60)},
            {"Prerequisites", new FieldMetaInfo("前置天赋Id（逗号分隔，全部点亮后才可解锁；空=无）", "string", 0)},
            {"PosX", new FieldMetaInfo("科技树布局X（UI单位）", "int", 60)},
            {"PosY", new FieldMetaInfo("科技树布局Y（UI单位）", "int", 60)},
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
        ///效果说明
        /// </summary>
        public string Des;
        /// <summary>
        ///形状（1=圆形属性，2=方形装备）
        /// </summary>
        public int Shape;
        /// <summary>
        ///分支（Battle/Development/Institution/Engineering，决定节点颜色）
        /// </summary>
        public string Category;
        /// <summary>
        ///每级消耗科技点
        /// </summary>
        public int Cost;
        /// <summary>
        ///最高等级（方形装备固定1级）
        /// </summary>
        public int MaxLevel;
        /// <summary>
        ///属性键（atk/ap/hp/armor/magicres/atkspeed/crit/mpRegen/movespeed；方形留空）
        /// </summary>
        public string EffectAttr;
        /// <summary>
        ///作用对象（0=全体武将，1=指定职业）
        /// </summary>
        public int TargetType;
        /// <summary>
        ///职业短名（TargetType=1时填，如 锤/弓/扇；全体留空）
        /// </summary>
        public string TargetValue;
        /// <summary>
        ///每级数值（攻速/暴击按百分比填，如3=+3%；方形留0）
        /// </summary>
        public int ValuePerLevel;
        /// <summary>
        ///装备道具Id（方形必填，ItemConfig.Id）
        /// </summary>
        public int ItemId;
        /// <summary>
        ///前置天赋Id（逗号分隔，全部点亮后才可解锁；空=无）
        /// </summary>
        public string Prerequisites;
        /// <summary>
        ///科技树布局X（UI单位）
        /// </summary>
        public int PosX;
        /// <summary>
        ///科技树布局Y（UI单位）
        /// </summary>
        public int PosY;


        public StudentTalentConfig(int Id, string Name, string Des, int Shape, string Category, int Cost, int MaxLevel, string EffectAttr, int TargetType, string TargetValue, int ValuePerLevel, int ItemId, string Prerequisites, int PosX, int PosY)
        {
            this.Id = Id;
            this.Name = Name;
            this.Des = Des;
            this.Shape = Shape;
            this.Category = Category;
            this.Cost = Cost;
            this.MaxLevel = MaxLevel;
            this.EffectAttr = EffectAttr;
            this.TargetType = TargetType;
            this.TargetValue = TargetValue;
            this.ValuePerLevel = ValuePerLevel;
            this.ItemId = ItemId;
            this.Prerequisites = Prerequisites;
            this.PosX = PosX;
            this.PosY = PosY;
        }

        public StudentTalentConfig() { }

        private static Dictionary<int, StudentTalentConfig> config = new Dictionary<int, StudentTalentConfig>();
        public static Dictionary<int, StudentTalentConfig>.ValueCollection ConfigList
        {
            get { return config.Values; }
        }

        public static void Refresh(Dictionary<int, StudentTalentConfig> dict)
        {
            config.Clear();
            config = dict;
            RebuildIndex();
        }

        public static void Load()
        {
            config.Clear();

            // ---- 中心根节点（六向发散的起点） ----
            config[1301] = new StudentTalentConfig(1301, "科技树核心", "扇职业武将法强 +2/级（最高+6）；点亮后开启六向分支", 1, "Institution", 3, 3, "ap", 1, "扇", 2, 0, "", 1300, 920);

            // ---- 六向一级节点 ----
            config[1101] = new StudentTalentConfig(1101, "锤·攻击", "锤职业武将攻击 +1/级（最高+3）", 1, "Battle", 3, 3, "atk", 1, "锤", 1, 0, "1301", 1080, 920);
            config[1102] = new StudentTalentConfig(1102, "枪·攻击", "枪职业武将攻击 +1/级（最高+3）", 1, "Battle", 3, 3, "atk", 1, "枪", 1, 0, "1301", 1520, 920);
            config[1201] = new StudentTalentConfig(1201, "盾·生命", "盾职业武将生命 +40/级（最高+120）", 1, "Development", 3, 3, "hp", 1, "盾", 40, 0, "1301", 1190, 1100);
            config[1202] = new StudentTalentConfig(1202, "士·护甲", "士职业武将护甲 +2/级（最高+6）", 1, "Development", 3, 3, "armor", 1, "士", 2, 0, "1301", 1410, 1100);
            config[1302] = new StudentTalentConfig(1302, "相·法强", "相职业武将法强 +2/级（最高+6）", 1, "Institution", 3, 3, "ap", 1, "相", 2, 0, "1301", 1190, 740);
            config[1303] = new StudentTalentConfig(1303, "棋·法强", "棋职业武将法强 +2/级（最高+6）", 1, "Institution", 3, 3, "ap", 1, "棋", 2, 0, "1301", 1410, 740);

            // ---- Battle：向上/向左扩散 ----
            config[1103] = new StudentTalentConfig(1103, "戟·攻击", "戟职业武将攻击 +1/级（最高+3）", 1, "Battle", 3, 3, "atk", 1, "戟", 1, 0, "1105", 1190, 1460);
            config[1104] = new StudentTalentConfig(1104, "马·攻击", "马职业武将攻击 +1/级（最高+3）", 1, "Battle", 3, 3, "atk", 1, "马", 1, 0, "1106", 1410, 1460);
            config[1105] = new StudentTalentConfig(1105, "弓·攻击", "弓职业武将攻击 +1/级（最高+3）", 1, "Battle", 3, 3, "atk", 1, "弓", 1, 0, "1201", 1080, 1280);
            config[1106] = new StudentTalentConfig(1106, "弩·攻击", "弩职业武将攻击 +1/级（最高+3）", 1, "Battle", 3, 3, "atk", 1, "弩", 1, 0, "1201", 1300, 1280);
            config[1107] = new StudentTalentConfig(1107, "炮·攻击", "炮职业武将攻击 +1/级（最高+3）", 1, "Battle", 3, 3, "atk", 1, "炮", 1, 0, "1202", 1520, 1280);
            config[1108] = new StudentTalentConfig(1108, "全体攻击", "全体武将攻击 +1/级（最高+3）", 1, "Battle", 5, 3, "atk", 0, "", 1, 0, "1102", 1630, 1100);
            config[1109] = new StudentTalentConfig(1109, "全体攻速", "全体武将攻速 +3%/级（最高+9%）", 1, "Battle", 5, 3, "atkspeed", 0, "", 3, 0, "1110", 420, 920);
            config[1110] = new StudentTalentConfig(1110, "全体暴击", "全体武将暴击 +3%/级（最高+9%）", 1, "Battle", 5, 3, "crit", 0, "", 3, 0, "1203", 640, 920);

            // ---- Development：沿中心行与上/下扩散 ----
            config[1203] = new StudentTalentConfig(1203, "锤·护甲", "锤职业武将护甲 +2/级（最高+6）", 1, "Development", 3, 3, "armor", 1, "锤", 2, 0, "1101", 860, 920);
            config[1204] = new StudentTalentConfig(1204, "全体生命", "全体武将生命 +50/级（最高+100）", 1, "Development", 6, 2, "hp", 0, "", 50, 0, "1102", 1740, 920);
            config[1205] = new StudentTalentConfig(1205, "全体护甲", "全体武将护甲 +2/级（最高+4）", 1, "Development", 6, 2, "armor", 0, "", 2, 0, "1204", 1960, 920);
            config[1206] = new StudentTalentConfig(1206, "全体魔抗", "全体武将魔抗 +2/级（最高+4）", 1, "Development", 6, 2, "magicres", 0, "", 2, 0, "1205", 2180, 920);
            config[1207] = new StudentTalentConfig(1207, "全体移速", "全体武将移速 +1/级（最高+2）", 1, "Development", 8, 2, "movespeed", 0, "", 1, 0, "1102", 1630, 740);

            // ---- Institution：向下/向右扩散 ----
            config[1304] = new StudentTalentConfig(1304, "鼓·回蓝", "鼓职业武将回蓝 +8%/级（最高+24%）", 1, "Institution", 3, 3, "mpRegen", 1, "鼓", 8, 0, "1302", 1080, 560);
            config[1305] = new StudentTalentConfig(1305, "琴·法强", "琴职业武将法强 +2/级（最高+6）", 1, "Institution", 3, 3, "ap", 1, "琴", 2, 0, "1302", 1300, 560);
            config[1306] = new StudentTalentConfig(1306, "医·回蓝", "医职业武将回蓝 +8%/级（最高+24%）", 1, "Institution", 3, 3, "mpRegen", 1, "医", 8, 0, "1303", 1520, 560);
            config[1307] = new StudentTalentConfig(1307, "全体法强", "全体武将法强 +2/级（最高+4）", 1, "Institution", 6, 2, "ap", 0, "", 2, 0, "1304", 1190, 380);
            config[1308] = new StudentTalentConfig(1308, "全体回蓝", "全体武将回蓝 +5%/级（最高+10%）", 1, "Institution", 6, 2, "mpRegen", 0, "", 5, 0, "1305", 1410, 380);

            // ---- Engineering：装备图纸（方形，分布在外缘） ----
            config[1401] = new StudentTalentConfig(1401, "长刀图纸", "解锁后可在局内带入「长刀」（攻击+10）", 2, "Engineering", 8, 1, "", 0, "", 0, 402001, "1109", 200, 920);
            config[1402] = new StudentTalentConfig(1402, "皮革甲图纸", "解锁后可在局内带入「皮革甲」（护甲+20）", 2, "Engineering", 8, 1, "", 0, "", 0, 402002, "1206", 2400, 920);
            config[1403] = new StudentTalentConfig(1403, "檀木弓图纸", "解锁后可在局内带入「檀木弓」（攻速+10%）", 2, "Engineering", 8, 1, "", 0, "", 0, 402003, "1101", 970, 1100);
            config[1404] = new StudentTalentConfig(1404, "长袍图纸", "解锁后可在局内带入「长袍」（魔抗+20）", 2, "Engineering", 8, 1, "", 0, "", 0, 402004, "1204", 1850, 1100);
            config[1405] = new StudentTalentConfig(1405, "葫芦图纸", "解锁后可在局内带入「葫芦」（回蓝+20%）", 2, "Engineering", 8, 1, "", 0, "", 0, 402005, "1101", 970, 740);
            config[1406] = new StudentTalentConfig(1406, "护手图纸", "解锁后可在局内带入「护手」（暴击+15%）", 2, "Engineering", 8, 1, "", 0, "", 0, 402006, "1207", 1850, 740);
            config[1407] = new StudentTalentConfig(1407, "羽扇图纸", "解锁后可在局内带入「羽扇」（法强+10）", 2, "Engineering", 8, 1, "", 0, "", 0, 402007, "1103", 1300, 1640);
            config[1408] = new StudentTalentConfig(1408, "名马图纸", "解锁后可在局内带入「名马」（生命+150）", 2, "Engineering", 8, 1, "", 0, "", 0, 402008, "1307", 1300, 200);

            RebuildIndex();

        }

        private static void RebuildIndex()
        {
            foreach (var kv in config)
            {
            }
        }

        public static StudentTalentConfig GetConfig(int id)
        {
            StudentTalentConfig data;
            if (config.TryGetValue(id, out data))
            {
                return data;
            }
            throw new NullReferenceException(string.Format("配置表StudentTalentConfig不存在id={0}", id));
        }


        public static bool HasConfig(int id)
        {
            if (config.ContainsKey(id))
            {
                return true;
            }
            return false;
        }

        public static void Assign(int id, StudentTalentConfig configData)
        {
            config[id] = configData;
        }

        public static void Add(int id, StudentTalentConfig configData)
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
