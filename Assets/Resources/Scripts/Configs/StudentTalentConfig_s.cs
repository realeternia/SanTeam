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
            config[1301] = new StudentTalentConfig(1301, "科技树核心", "扇职业武将法强 +2/级(最高+6);点亮后开启六向分支", 1, "Institution", 3, 3, "ap", 1, "扇", 2, 0, "", 1300, 920);

            // ---- 全格网天赋（95 格，无空格） ----
            config[3001] = new StudentTalentConfig(3001, "锤·护甲", "锤职业武将护甲 +2/级(最高+6)", 1, "Battle", 3, 3, "armor", 1, "锤", 2, 0, "3011", 200, 1640);
            config[3002] = new StudentTalentConfig(3002, "枪·生命", "枪职业武将生命 +40/级(最高+120)", 1, "Battle", 3, 3, "hp", 1, "枪", 40, 0, "3012", 420, 1640);
            config[3003] = new StudentTalentConfig(3003, "戟·攻击", "戟职业武将攻击 +1/级(最高+3)", 1, "Battle", 3, 3, "atk", 1, "戟", 1, 0, "3013", 640, 1640);
            config[3004] = new StudentTalentConfig(3004, "马·生命", "马职业武将生命 +40/级(最高+120)", 1, "Battle", 3, 3, "hp", 1, "马", 40, 0, "3014", 860, 1640);
            config[3005] = new StudentTalentConfig(3005, "车·生命", "车职业武将生命 +40/级(最高+120)", 1, "Battle", 3, 3, "hp", 1, "车", 40, 0, "3015", 1080, 1640);
            config[1408] = new StudentTalentConfig(1408, "名马图纸", "解锁后可在局内带入名马(生命+150)", 2, "Engineering", 8, 1, "", 0, "", 0, 402008, "3015", 1300, 1640);
            config[3006] = new StudentTalentConfig(3006, "弩·攻击", "弩职业武将攻击 +1/级(最高+3)", 1, "Development", 3, 3, "atk", 1, "弩", 1, 0, "3016", 1520, 1640);
            config[3007] = new StudentTalentConfig(3007, "炮·攻击", "炮职业武将攻击 +1/级(最高+3)", 1, "Development", 3, 3, "atk", 1, "炮", 1, 0, "3017", 1740, 1640);
            config[3008] = new StudentTalentConfig(3008, "士·魔抗", "士职业武将魔抗 +2/级(最高+6)", 1, "Development", 3, 3, "magicres", 1, "士", 2, 0, "3018", 1960, 1640);
            config[3009] = new StudentTalentConfig(3009, "全体·生命", "全体武将生命 +40/级(最高+80)", 1, "Development", 6, 2, "hp", 0, "", 40, 0, "3019", 2180, 1640);
            config[3010] = new StudentTalentConfig(3010, "扇·回蓝", "扇职业武将回蓝 +8/级(最高+24)", 1, "Development", 3, 3, "mpRegen", 1, "扇", 8, 0, "3020", 2400, 1640);
            config[3011] = new StudentTalentConfig(3011, "弓·暴击", "弓职业武将暴击 +3%/级(最高+9%)", 1, "Battle", 3, 3, "crit", 1, "弓", 3, 0, "3012", 310, 1460);
            config[3012] = new StudentTalentConfig(3012, "弩·攻击", "弩职业武将攻击 +1/级(最高+3)", 1, "Battle", 3, 3, "atk", 1, "弩", 1, 0, "3023", 530, 1460);
            config[3013] = new StudentTalentConfig(3013, "炮·攻击", "炮职业武将攻击 +1/级(最高+3)", 1, "Battle", 3, 3, "atk", 1, "炮", 1, 0, "3024", 750, 1460);
            config[3014] = new StudentTalentConfig(3014, "士·魔抗", "士职业武将魔抗 +2/级(最高+6)", 1, "Battle", 3, 3, "magicres", 1, "士", 2, 0, "3025", 970, 1460);
            config[3015] = new StudentTalentConfig(3015, "盾·生命", "盾职业武将生命 +40/级(最高+120)", 1, "Battle", 3, 3, "hp", 1, "盾", 40, 0, "3026", 1190, 1460);
            config[3016] = new StudentTalentConfig(3016, "扇·回蓝", "扇职业武将回蓝 +8/级(最高+24)", 1, "Development", 3, 3, "mpRegen", 1, "扇", 8, 0, "3026", 1410, 1460);
            config[3017] = new StudentTalentConfig(3017, "相·回蓝", "相职业武将回蓝 +8/级(最高+24)", 1, "Development", 3, 3, "mpRegen", 1, "相", 8, 0, "3027", 1630, 1460);
            config[3018] = new StudentTalentConfig(3018, "全体·护甲", "全体武将护甲 +2/级(最高+4)", 1, "Development", 6, 2, "armor", 0, "", 2, 0, "3028", 1850, 1460);
            config[3019] = new StudentTalentConfig(3019, "鼓·生命", "鼓职业武将生命 +40/级(最高+120)", 1, "Development", 3, 3, "hp", 1, "鼓", 40, 0, "3029", 2070, 1460);
            config[3020] = new StudentTalentConfig(3020, "琴·攻速", "琴职业武将攻速 +3%/级(最高+9%)", 1, "Development", 3, 3, "atkspeed", 1, "琴", 3, 0, "3019", 2290, 1460);
            config[3021] = new StudentTalentConfig(3021, "扇·法强", "扇职业武将法强 +2/级(最高+6)", 1, "Battle", 3, 3, "ap", 1, "扇", 2, 0, "3022", 200, 1280);
            config[3022] = new StudentTalentConfig(3022, "相·魔抗", "相职业武将魔抗 +2/级(最高+6)", 1, "Battle", 3, 3, "magicres", 1, "相", 2, 0, "3023", 420, 1280);
            config[3023] = new StudentTalentConfig(3023, "棋·回蓝", "棋职业武将回蓝 +8/级(最高+24)", 1, "Battle", 3, 3, "mpRegen", 1, "棋", 8, 0, "3024", 640, 1280);
            config[3024] = new StudentTalentConfig(3024, "鼓·法强", "鼓职业武将法强 +2/级(最高+6)", 1, "Battle", 3, 3, "ap", 1, "鼓", 2, 0, "3034", 860, 1280);
            config[3025] = new StudentTalentConfig(3025, "琴·回蓝", "琴职业武将回蓝 +8/级(最高+24)", 1, "Battle", 3, 3, "mpRegen", 1, "琴", 8, 0, "3035", 1080, 1280);
            config[3026] = new StudentTalentConfig(3026, "医·回蓝", "医职业武将回蓝 +8/级(最高+24)", 1, "Development", 3, 3, "mpRegen", 1, "医", 8, 0, "3035", 1300, 1280);
            config[3027] = new StudentTalentConfig(3027, "全体·魔抗", "全体武将魔抗 +2/级(最高+4)", 1, "Development", 6, 2, "magicres", 0, "", 2, 0, "3036", 1520, 1280);
            config[3028] = new StudentTalentConfig(3028, "工·攻速", "工职业武将攻速 +3%/级(最高+9%)", 1, "Development", 3, 3, "atkspeed", 1, "工", 3, 0, "3037", 1740, 1280);
            config[3029] = new StudentTalentConfig(3029, "锤·生命", "锤职业武将生命 +40/级(最高+120)", 1, "Development", 3, 3, "hp", 1, "锤", 40, 0, "3028", 1960, 1280);
            config[3030] = new StudentTalentConfig(3030, "枪·攻击", "枪职业武将攻击 +1/级(最高+3)", 1, "Development", 3, 3, "atk", 1, "枪", 1, 0, "3029", 2180, 1280);
            config[3031] = new StudentTalentConfig(3031, "戟·护甲", "戟职业武将护甲 +2/级(最高+6)", 1, "Development", 3, 3, "armor", 1, "戟", 2, 0, "3030", 2400, 1280);
            config[1405] = new StudentTalentConfig(1405, "葫芦图纸", "解锁后可在局内带入葫芦(回蓝+20%)", 2, "Engineering", 8, 1, "", 0, "", 0, 402005, "3032", 310, 1100);
            config[3032] = new StudentTalentConfig(3032, "王·生命", "王职业武将生命 +40/级(最高+120)", 1, "Battle", 3, 3, "hp", 1, "王", 40, 0, "3033", 530, 1100);
            config[3033] = new StudentTalentConfig(3033, "工·法强", "工职业武将法强 +2/级(最高+6)", 1, "Battle", 3, 3, "ap", 1, "工", 2, 0, "3034", 750, 1100);
            config[3034] = new StudentTalentConfig(3034, "锤·护甲", "锤职业武将护甲 +2/级(最高+6)", 1, "Battle", 3, 3, "armor", 1, "锤", 2, 0, "3035", 970, 1100);
            config[3035] = new StudentTalentConfig(3035, "枪·生命", "枪职业武将生命 +40/级(最高+120)", 1, "Battle", 3, 3, "hp", 1, "枪", 40, 0, "1301", 1190, 1100);
            config[3036] = new StudentTalentConfig(3036, "全体·法强", "全体武将法强 +2/级(最高+4)", 1, "Development", 6, 2, "ap", 0, "", 2, 0, "1301", 1410, 1100);
            config[3037] = new StudentTalentConfig(3037, "马·生命", "马职业武将生命 +40/级(最高+120)", 1, "Development", 3, 3, "hp", 1, "马", 40, 0, "3036", 1630, 1100);
            config[3038] = new StudentTalentConfig(3038, "车·生命", "车职业武将生命 +40/级(最高+120)", 1, "Development", 3, 3, "hp", 1, "车", 40, 0, "3037", 1850, 1100);
            config[3039] = new StudentTalentConfig(3039, "弓·攻击", "弓职业武将攻击 +1/级(最高+3)", 1, "Development", 3, 3, "atk", 1, "弓", 1, 0, "3038", 2070, 1100);
            config[1404] = new StudentTalentConfig(1404, "长袍图纸", "解锁后可在局内带入长袍(魔抗+20)", 2, "Engineering", 8, 1, "", 0, "", 0, 402004, "3039", 2290, 1100);
            config[1401] = new StudentTalentConfig(1401, "长刀图纸", "解锁后可在局内带入长刀(攻击+10)", 2, "Engineering", 8, 1, "", 0, "", 0, 402001, "3040", 200, 920);
            config[3040] = new StudentTalentConfig(3040, "马·生命", "马职业武将生命 +40/级(最高+120)", 1, "Battle", 3, 3, "hp", 1, "马", 40, 0, "3041", 420, 920);
            config[3041] = new StudentTalentConfig(3041, "车·生命", "车职业武将生命 +40/级(最高+120)", 1, "Battle", 3, 3, "hp", 1, "车", 40, 0, "3042", 640, 920);
            config[3042] = new StudentTalentConfig(3042, "弓·攻击", "弓职业武将攻击 +1/级(最高+3)", 1, "Battle", 3, 3, "atk", 1, "弓", 1, 0, "3043", 860, 920);
            config[3043] = new StudentTalentConfig(3043, "弩·暴击", "弩职业武将暴击 +3%/级(最高+9%)", 1, "Battle", 3, 3, "crit", 1, "弩", 3, 0, "1301", 1080, 920);
            config[3044] = new StudentTalentConfig(3044, "士·魔抗", "士职业武将魔抗 +2/级(最高+6)", 1, "Development", 3, 3, "magicres", 1, "士", 2, 0, "1301", 1520, 920);
            config[3045] = new StudentTalentConfig(3045, "全体·攻速", "全体武将攻速 +3%/级(最高+6%)", 1, "Development", 6, 2, "atkspeed", 0, "", 3, 0, "3044", 1740, 920);
            config[3046] = new StudentTalentConfig(3046, "扇·回蓝", "扇职业武将回蓝 +8/级(最高+24)", 1, "Development", 3, 3, "mpRegen", 1, "扇", 8, 0, "3045", 1960, 920);
            config[3047] = new StudentTalentConfig(3047, "相·回蓝", "相职业武将回蓝 +8/级(最高+24)", 1, "Development", 3, 3, "mpRegen", 1, "相", 8, 0, "3046", 2180, 920);
            config[1402] = new StudentTalentConfig(1402, "皮革甲图纸", "解锁后可在局内带入皮革甲(护甲+20)", 2, "Engineering", 8, 1, "", 0, "", 0, 402002, "3047", 2400, 920);
            config[1403] = new StudentTalentConfig(1403, "檀木弓图纸", "解锁后可在局内带入檀木弓(攻速+10%)", 2, "Engineering", 8, 1, "", 0, "", 0, 402003, "3048", 310, 740);
            config[3048] = new StudentTalentConfig(3048, "士·护甲", "士职业武将护甲 +2/级(最高+6)", 1, "Institution", 3, 3, "armor", 1, "士", 2, 0, "3049", 530, 740);
            config[3049] = new StudentTalentConfig(3049, "盾·护甲", "盾职业武将护甲 +2/级(最高+6)", 1, "Institution", 3, 3, "armor", 1, "盾", 2, 0, "3050", 750, 740);
            config[3050] = new StudentTalentConfig(3050, "扇·生命", "扇职业武将生命 +40/级(最高+120)", 1, "Institution", 3, 3, "hp", 1, "扇", 40, 0, "3051", 970, 740);
            config[3051] = new StudentTalentConfig(3051, "相·法强", "相职业武将法强 +2/级(最高+6)", 1, "Institution", 3, 3, "ap", 1, "相", 2, 0, "1301", 1190, 740);
            config[3052] = new StudentTalentConfig(3052, "棋·暴击", "棋职业武将暴击 +3%/级(最高+9%)", 1, "Institution", 3, 3, "crit", 1, "棋", 3, 0, "1301", 1410, 740);
            config[3053] = new StudentTalentConfig(3053, "鼓·回蓝", "鼓职业武将回蓝 +8/级(最高+24)", 1, "Institution", 3, 3, "mpRegen", 1, "鼓", 8, 0, "3052", 1630, 740);
            config[3054] = new StudentTalentConfig(3054, "全体·暴击", "全体武将暴击 +3%/级(最高+6%)", 1, "Institution", 6, 2, "crit", 0, "", 3, 0, "3053", 1850, 740);
            config[3055] = new StudentTalentConfig(3055, "医·回血", "医职业武将回血 +2/级(最高+6)", 1, "Institution", 3, 3, "hpRegen", 1, "医", 2, 0, "3054", 2070, 740);
            config[1406] = new StudentTalentConfig(1406, "护手图纸", "解锁后可在局内带入护手(暴击+15%)", 2, "Engineering", 8, 1, "", 0, "", 0, 402006, "3055", 2290, 740);
            config[3056] = new StudentTalentConfig(3056, "棋·回蓝", "棋职业武将回蓝 +8/级(最高+24)", 1, "Institution", 3, 3, "mpRegen", 1, "棋", 8, 0, "3057", 200, 560);
            config[3057] = new StudentTalentConfig(3057, "鼓·法强", "鼓职业武将法强 +2/级(最高+6)", 1, "Institution", 3, 3, "ap", 1, "鼓", 2, 0, "3058", 420, 560);
            config[3058] = new StudentTalentConfig(3058, "琴·回蓝", "琴职业武将回蓝 +8/级(最高+24)", 1, "Institution", 3, 3, "mpRegen", 1, "琴", 8, 0, "3059", 640, 560);
            config[3059] = new StudentTalentConfig(3059, "医·回蓝", "医职业武将回蓝 +8/级(最高+24)", 1, "Institution", 3, 3, "mpRegen", 1, "医", 8, 0, "3050", 860, 560);
            config[3060] = new StudentTalentConfig(3060, "王·攻击", "王职业武将攻击 +1/级(最高+3)", 1, "Institution", 3, 3, "atk", 1, "王", 1, 0, "3051", 1080, 560);
            config[3061] = new StudentTalentConfig(3061, "工·攻速", "工职业武将攻速 +3%/级(最高+9%)", 1, "Institution", 3, 3, "atkspeed", 1, "工", 3, 0, "3051", 1300, 560);
            config[3062] = new StudentTalentConfig(3062, "锤·生命", "锤职业武将生命 +40/级(最高+120)", 1, "Institution", 3, 3, "hp", 1, "锤", 40, 0, "3052", 1520, 560);
            config[3063] = new StudentTalentConfig(3063, "全体·回蓝", "全体武将回蓝 +8/级(最高+16)", 1, "Institution", 6, 2, "mpRegen", 0, "", 8, 0, "3053", 1740, 560);
            config[3064] = new StudentTalentConfig(3064, "戟·护甲", "戟职业武将护甲 +2/级(最高+6)", 1, "Institution", 3, 3, "armor", 1, "戟", 2, 0, "3063", 1960, 560);
            config[3065] = new StudentTalentConfig(3065, "马·攻速", "马职业武将攻速 +3%/级(最高+9%)", 1, "Institution", 3, 3, "atkspeed", 1, "马", 3, 0, "3064", 2180, 560);
            config[3066] = new StudentTalentConfig(3066, "车·攻击", "车职业武将攻击 +1/级(最高+3)", 1, "Institution", 3, 3, "atk", 1, "车", 1, 0, "3065", 2400, 560);
            config[3067] = new StudentTalentConfig(3067, "工·攻速", "工职业武将攻速 +3%/级(最高+9%)", 1, "Institution", 3, 3, "atkspeed", 1, "工", 3, 0, "3068", 310, 380);
            config[3068] = new StudentTalentConfig(3068, "锤·生命", "锤职业武将生命 +40/级(最高+120)", 1, "Institution", 3, 3, "hp", 1, "锤", 40, 0, "3058", 530, 380);
            config[3069] = new StudentTalentConfig(3069, "枪·攻击", "枪职业武将攻击 +1/级(最高+3)", 1, "Institution", 3, 3, "atk", 1, "枪", 1, 0, "3059", 750, 380);
            config[3070] = new StudentTalentConfig(3070, "戟·护甲", "戟职业武将护甲 +2/级(最高+6)", 1, "Institution", 3, 3, "armor", 1, "戟", 2, 0, "3060", 970, 380);
            config[3071] = new StudentTalentConfig(3071, "马·攻速", "马职业武将攻速 +3%/级(最高+9%)", 1, "Institution", 3, 3, "atkspeed", 1, "马", 3, 0, "3061", 1190, 380);
            config[3072] = new StudentTalentConfig(3072, "全体·攻击", "全体武将攻击 +1/级(最高+2)", 1, "Institution", 6, 2, "atk", 0, "", 1, 0, "3061", 1410, 380);
            config[3073] = new StudentTalentConfig(3073, "弓·攻速", "弓职业武将攻速 +3%/级(最高+9%)", 1, "Institution", 3, 3, "atkspeed", 1, "弓", 3, 0, "3062", 1630, 380);
            config[3074] = new StudentTalentConfig(3074, "弩·攻速", "弩职业武将攻速 +3%/级(最高+9%)", 1, "Institution", 3, 3, "atkspeed", 1, "弩", 3, 0, "3063", 1850, 380);
            config[3075] = new StudentTalentConfig(3075, "炮·法强", "炮职业武将法强 +2/级(最高+6)", 1, "Institution", 3, 3, "ap", 1, "炮", 2, 0, "3064", 2070, 380);
            config[3076] = new StudentTalentConfig(3076, "士·生命", "士职业武将生命 +40/级(最高+120)", 1, "Institution", 3, 3, "hp", 1, "士", 40, 0, "3075", 2290, 380);
            config[3077] = new StudentTalentConfig(3077, "车·生命", "车职业武将生命 +40/级(最高+120)", 1, "Institution", 3, 3, "hp", 1, "车", 40, 0, "3067", 200, 200);
            config[3078] = new StudentTalentConfig(3078, "弓·攻击", "弓职业武将攻击 +1/级(最高+3)", 1, "Institution", 3, 3, "atk", 1, "弓", 1, 0, "3068", 420, 200);
            config[3079] = new StudentTalentConfig(3079, "弩·暴击", "弩职业武将暴击 +3%/级(最高+9%)", 1, "Institution", 3, 3, "crit", 1, "弩", 3, 0, "3069", 640, 200);
            config[3080] = new StudentTalentConfig(3080, "炮·攻速", "炮职业武将攻速 +3%/级(最高+9%)", 1, "Institution", 3, 3, "atkspeed", 1, "炮", 3, 0, "3070", 860, 200);
            config[3081] = new StudentTalentConfig(3081, "全体·生命", "全体武将生命 +40/级(最高+80)", 1, "Institution", 6, 2, "hp", 0, "", 40, 0, "3071", 1080, 200);
            config[1407] = new StudentTalentConfig(1407, "羽扇图纸", "解锁后可在局内带入羽扇(法强+10)", 2, "Engineering", 8, 1, "", 0, "", 0, 402007, "3071", 1300, 200);
            config[3082] = new StudentTalentConfig(3082, "扇·回蓝", "扇职业武将回蓝 +8/级(最高+24)", 1, "Institution", 3, 3, "mpRegen", 1, "扇", 8, 0, "3072", 1520, 200);
            config[3083] = new StudentTalentConfig(3083, "相·回蓝", "相职业武将回蓝 +8/级(最高+24)", 1, "Institution", 3, 3, "mpRegen", 1, "相", 8, 0, "3073", 1740, 200);
            config[3084] = new StudentTalentConfig(3084, "棋·法强", "棋职业武将法强 +2/级(最高+6)", 1, "Institution", 3, 3, "ap", 1, "棋", 2, 0, "3074", 1960, 200);
            config[3085] = new StudentTalentConfig(3085, "鼓·生命", "鼓职业武将生命 +40/级(最高+120)", 1, "Institution", 3, 3, "hp", 1, "鼓", 40, 0, "3075", 2180, 200);
            config[3086] = new StudentTalentConfig(3086, "琴·攻速", "琴职业武将攻速 +3%/级(最高+9%)", 1, "Institution", 3, 3, "atkspeed", 1, "琴", 3, 0, "3076", 2400, 200);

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
