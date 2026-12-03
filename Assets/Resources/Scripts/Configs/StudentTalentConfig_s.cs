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
            {"Category", new FieldMetaInfo("分支（Melee=近战/Defense=防御/Archer=弓箭/Mage=法师/Soldier=士兵/Support=辅助/Core=核心，决定节点颜色）", "string", 0)},
            {"Cost", new FieldMetaInfo("学习消耗科技点（点亮一次）", "int", 60)},
            {"EffectAttr", new FieldMetaInfo("属性键（atk/ap/hp/armor/magicres/atkspeed/crit/mpRegen/movespeed；方形留空）", "string", 0)},
            {"TargetType", new FieldMetaInfo("作用对象（0=全体武将，1=指定职业，2=士兵）", "int", 60)},
            {"TargetValue", new FieldMetaInfo("职业短名（TargetType=1时填，如 锤/弓/扇；全体/士兵留空）", "string", 0)},
            {"Value", new FieldMetaInfo("学会后数值（攻速/暴击按百分比填，如3=+3%；方形留0）", "int", 60)},
            {"ItemId", new FieldMetaInfo("装备道具Id（方形必填，ItemConfig.Id）", "int", 60)},
            {"Prerequisites", new FieldMetaInfo("前置天赋Id（逗号分隔，全部学会后才可学习；空=无）", "string", 0)},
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
        ///学习消耗科技点（点亮一次）
        /// </summary>
        public int Cost;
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
        ///学会后数值（攻速/暴击按百分比填，如3=+3%；方形留0）
        /// </summary>
        public int Value;
        /// <summary>
        ///装备道具Id（方形必填，ItemConfig.Id）
        /// </summary>
        public int ItemId;
        /// <summary>
        ///前置天赋Id（逗号分隔，全部学会后才可学习；空=无）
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


        public StudentTalentConfig(int Id, string Name, string Des, int Shape, string Category, int Cost, string EffectAttr, int TargetType, string TargetValue, int Value, int ItemId, string Prerequisites, int PosX, int PosY)
        {
            this.Id = Id;
            this.Name = Name;
            this.Des = Des;
            this.Shape = Shape;
            this.Category = Category;
            this.Cost = Cost;
            this.EffectAttr = EffectAttr;
            this.TargetType = TargetType;
            this.TargetValue = TargetValue;
            this.Value = Value;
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

            // ---- 中心根节点（六向发散的起点，默认已学会且无属性效果） ----
            config[7001] = new StudentTalentConfig(7001, "科技树核心", "科技树起点，默认已学会，无需学习", 1, "Core", 0, "", 0, "", 0, 0, "", 1300, 920);

            // ---- 全格网天赋（95 格，无空格；点亮一次即学会，无等级） ----
            config[9003] = new StudentTalentConfig(9003, "穿云弓图纸", "解锁后可在局内带入穿云弓(攻速+15%，暴击+22%)", 2, "Archer", 10, "", 0, "", 0, 400021, "1002", 200, 1640);
            config[1002] = new StudentTalentConfig(1002, "全体·攻击", "全体武将攻击 +3", 1, "Melee", 10, "atk", 0, "枪", 3, 402002, "1003", 420, 1640);
            config[1003] = new StudentTalentConfig(1003, "枪·生命", "枪职业武将生命 +120", 1, "Melee", 10, "hp", 1, "枪", 120, 0, "1008", 640, 1640);
            config[9004] = new StudentTalentConfig(9004, "方天画戟图纸", "解锁后可在局内带入方天画戟(攻击+30，暴击+22%)", 2, "Melee", 10, "", 0, "", 0, 400002, "1004,1009", 860, 1640);
            config[1004] = new StudentTalentConfig(1004, "马·生命", "马职业武将生命 +120", 1, "Melee", 10, "hp", 1, "马", 120, 0, "1010", 1080, 1640);
            config[1001] = new StudentTalentConfig(1001, "锤·攻击", "锤职业武将攻击 +3", 1, "Melee", 10, "atk", 1, "锤", 3, 0, "1011", 1300, 1640);
            config[1005] = new StudentTalentConfig(1005, "车·生命", "车职业武将生命 +120", 1, "Melee", 10, "hp", 1, "车", 120, 0, "1011", 1520, 1640);
            config[9005] = new StudentTalentConfig(9005, "爪电飞黄图纸", "解锁后可在局内带入爪电飞黄(护甲+40，生命+500)", 2, "Soldier", 10, "", 0, "", 0, 400020, "5003,1005", 1740, 1640);
            config[5001] = new StudentTalentConfig(5001, "士兵·回血", "士兵回血 +6", 1, "Soldier", 10, "hpRegen", 2, "", 6, 0, "5004", 1960, 1640);
            config[5002] = new StudentTalentConfig(5002, "士兵·护甲", "士兵护甲 +3", 1, "Soldier", 10, "armor", 2, "", 3, 402019, "5005", 2180, 1640);
            config[9006] = new StudentTalentConfig(9006, "大宛宝马图纸", "解锁后可在局内带入大宛宝马(生命+500)", 2, "Soldier", 10, "", 0, "", 0, 400040, "5002,5006", 2400, 1640);
            config[1006] = new StudentTalentConfig(1006, "枪·生命", "枪职业武将生命 +120", 1, "Melee", 10, "hp", 1, "枪", 120, 0, "1007", 310, 1460);
            config[1007] = new StudentTalentConfig(1007, "锤·魔抗", "锤职业武将魔抗 +6", 1, "Melee", 10, "magicres", 1, "锤", 6, 0, "1012", 530, 1460);
            config[1008] = new StudentTalentConfig(1008, "枪·攻击", "枪职业武将攻击 +3", 1, "Melee", 10, "atk", 1, "枪", 3, 0, "1013", 750, 1460);
            config[1009] = new StudentTalentConfig(1009, "戟·护甲", "戟职业武将护甲 +6", 1, "Melee", 10, "armor", 1, "戟", 6, 0, "1014,1008", 970, 1460);
            config[1010] = new StudentTalentConfig(1010, "马·生命", "马职业武将生命 +120", 1, "Melee", 10, "hp", 1, "马", 120, 0, "1015", 1190, 1460);
            config[1011] = new StudentTalentConfig(1011, "车·攻击", "车职业武将攻击 +3", 1, "Melee", 10, "atk", 1, "车", 3, 0, "1015", 1410, 1460);
            config[5003] = new StudentTalentConfig(5003, "士兵·闪避", "士兵闪避 +8%", 1, "Soldier", 10, "dodge", 2, "", 8, 0, "5007", 1630, 1460);
            config[5004] = new StudentTalentConfig(5004, "士兵·魔抗", "士兵魔抗 +4", 1, "Soldier", 10, "magicres", 2, "", 4, 0, "5008", 1850, 1460);
            config[5005] = new StudentTalentConfig(5005, "士兵·攻击", "士兵攻击 +3", 1, "Soldier", 10, "atk", 2, "", 3, 0, "5009", 2070, 1460);
            config[5006] = new StudentTalentConfig(5006, "士兵·攻速", "士兵攻速 +9%", 1, "Defense", 10, "atkspeed", 2, "", 9, 0, "2003", 2290, 1460);
            config[9007] = new StudentTalentConfig(9007, "李广弓图纸", "解锁后可在局内带入李广弓(攻速+10%，法力回复+40%)", 2, "Archer", 10, "", 0, "", 0, 400042, "3002,3003", 200, 1280);
            config[3003] = new StudentTalentConfig(3003, "枪·暴击", "枪职业武将暴击 +9%", 1, "Melee", 10, "crit", 1, "枪", 9, 0, "1012", 420, 1280);
            config[1012] = new StudentTalentConfig(1012, "锤·生命", "锤职业武将生命 +120", 1, "Melee", 10, "hp", 1, "锤", 120, 0, "1013", 640, 1280);
            config[1013] = new StudentTalentConfig(1013, "枪·生命", "枪职业武将生命 +120", 1, "Melee", 10, "hp", 1, "枪", 120, 0, "1016", 860, 1280);
            config[1014] = new StudentTalentConfig(1014, "戟·攻击", "戟职业武将攻击 +3", 1, "Melee", 10, "atk", 1, "戟", 3, 0, "1017", 1080, 1280);
            config[1015] = new StudentTalentConfig(1015, "马·攻击", "马职业武将攻击 +3", 1, "Melee", 10, "atk", 1, "马", 3, 0, "1017", 1300, 1280);
            config[5007] = new StudentTalentConfig(5007, "士兵·暴击", "士兵暴击 +9%", 1, "Soldier", 10, "crit", 2, "", 9, 0, "5010", 1520, 1280);
            config[5008] = new StudentTalentConfig(5008, "士兵·攻速", "士兵攻速 +9%", 1, "Soldier", 10, "atkspeed", 2, "", 9, 0, "5011", 1740, 1280);
            config[5009] = new StudentTalentConfig(5009, "士兵·攻击", "士兵攻击 +3", 1, "Soldier", 10, "atk", 2, "", 3, 0, "5008", 1960, 1280);
            config[2003] = new StudentTalentConfig(2003, "士·回血", "士职业武将回血 +6", 1, "Defense", 10, "hpRegen", 1, "士", 6, 0, "2005", 2180, 1280);
            config[9008] = new StudentTalentConfig(9008, "重装玄甲图纸", "解锁后可在局内带入重装玄甲(护甲+40)", 2, "Defense", 10, "", 0, "", 0, 400034, "2003,2001", 2400, 1280);
            config[3002] = new StudentTalentConfig(3002, "炮·攻速", "炮职业武将攻速 +9%", 1, "Archer", 10, "atkspeed", 1, "炮", 9, 0, "3004", 310, 1100);
            config[3004] = new StudentTalentConfig(3004, "弓·生命", "弓职业武将生命 +120", 1, "Archer", 10, "hp", 1, "弓", 120, 0, "3005", 530, 1100);
            config[3005] = new StudentTalentConfig(3005, "弩·生命", "弩职业武将生命 +120", 1, "Archer", 10, "hp", 1, "弩", 120, 0, "3008", 750, 1100);
            config[1016] = new StudentTalentConfig(1016, "车·生命", "车职业武将生命 +120", 1, "Melee", 10, "hp", 1, "车", 120, 0, "1017", 970, 1100);
            config[1017] = new StudentTalentConfig(1017, "锤·生命", "锤职业武将生命 +120", 1, "Melee", 10, "hp", 1, "锤", 120, 0, "7001", 1190, 1100);
            config[5010] = new StudentTalentConfig(5010, "士兵·生命", "士兵生命 +80", 1, "Soldier", 10, "hp", 2, "", 80, 0, "7001", 1410, 1100);
            config[5011] = new StudentTalentConfig(5011, "士兵·生命", "士兵生命 +80", 1, "Soldier", 10, "hp", 2, "", 80, 0, "5010", 1630, 1100);
            config[2004] = new StudentTalentConfig(2004, "盾·生命", "盾职业武将生命 +120", 1, "Defense", 10, "hp", 1, "盾", 120, 0, "2007", 1850, 1100);
            config[2005] = new StudentTalentConfig(2005, "王·生命", "王职业武将生命 +120", 1, "Defense", 10, "hp", 1, "王", 120, 0, "2004", 2070, 1100);
            config[2001] = new StudentTalentConfig(2001, "盾·魔抗", "盾职业武将魔抗 +6", 1, "Defense", 10, "magicres", 1, "盾", 6, 0, "2005", 2290, 1100);
            config[9001] = new StudentTalentConfig(9001, "养由基弓图纸", "解锁后可在局内带入养由基弓(攻速+15%，生命+250)", 2, "Archer", 10, "", 0, "", 0, 400041, "3006,3001", 200, 920);
            config[3006] = new StudentTalentConfig(3006, "炮·攻击", "炮职业武将攻击 +3", 1, "Archer", 10, "atk", 1, "炮", 3, 0, "3007", 420, 920);
            config[3007] = new StudentTalentConfig(3007, "弓·攻击", "弓职业武将攻击 +3", 1, "Archer", 10, "atk", 1, "弓", 3, 0, "3008", 640, 920);
            config[3008] = new StudentTalentConfig(3008, "弩·生命", "弩职业武将生命 +120", 1, "Archer", 10, "hp", 1, "弩", 120, 0, "3009", 860, 920);
            config[3009] = new StudentTalentConfig(3009, "炮·生命", "炮职业武将生命 +120", 1, "Archer", 10, "hp", 1, "炮", 120, 0, "7001", 1080, 920);
            config[2006] = new StudentTalentConfig(2006, "士·攻击", "士职业武将攻击 +3", 1, "Defense", 10, "atk", 1, "士", 3, 0, "7001", 1520, 920);
            config[2007] = new StudentTalentConfig(2007, "盾·攻击", "盾职业武将攻击 +3", 1, "Defense", 10, "atk", 1, "盾", 3, 0, "2006", 1740, 920);
            config[2008] = new StudentTalentConfig(2008, "王·攻击", "王职业武将攻击 +3", 1, "Defense", 10, "atk", 1, "王", 3, 0, "2007", 1960, 920);
            config[2009] = new StudentTalentConfig(2009, "士·生命", "士职业武将生命 +120", 1, "Defense", 10, "hp", 1, "士", 120, 0, "2008,2011", 2180, 920);
            config[9002] = new StudentTalentConfig(9002, "明光铠图纸", "解锁后可在局内带入明光铠(护甲+30，魔抗+30)", 2, "Defense", 10, "", 0, "", 0, 400017, "2001,2009", 2400, 920);
            config[3001] = new StudentTalentConfig(3001, "弩·暴击", "弩职业武将暴击 +9%", 1, "Archer", 10, "crit", 1, "弩", 9, 0, "3010", 310, 740);
            config[3010] = new StudentTalentConfig(3010, "弓·攻击", "弓职业武将攻击 +3", 1, "Archer", 10, "atk", 1, "弓", 3, 0, "3011", 530, 740);
            config[3011] = new StudentTalentConfig(3011, "弩·攻击", "弩职业武将攻击 +3", 1, "Archer", 10, "atk", 1, "弩", 3, 0, "3008", 750, 740);
            config[4002] = new StudentTalentConfig(4002, "相·生命", "相职业武将生命 +120", 1, "Mage", 10, "hp", 1, "相", 120, 0, "4003", 970, 740);
            config[4003] = new StudentTalentConfig(4003, "棋·攻击", "棋职业武将攻击 +3", 1, "Mage", 10, "atk", 1, "棋", 3, 0, "7001", 1190, 740);
            config[6001] = new StudentTalentConfig(6001, "鼓·生命", "鼓职业武将生命 +120", 1, "Support", 10, "hp", 1, "鼓", 120, 0, "7001", 1410, 740);
            config[6002] = new StudentTalentConfig(6002, "琴·攻击", "琴职业武将攻击 +3", 1, "Support", 10, "atk", 1, "琴", 3, 0, "6001", 1630, 740);
            config[2010] = new StudentTalentConfig(2010, "盾·生命", "盾职业武将生命 +120", 1, "Defense", 10, "hp", 1, "盾", 120, 0, "2007", 1850, 740);
            config[2011] = new StudentTalentConfig(2011, "王·生命", "王职业武将生命 +120", 1, "Defense", 10, "hp", 1, "王", 120, 0, "2010", 2070, 740);
            config[2002] = new StudentTalentConfig(2002, "王·护甲", "王职业武将护甲 +6", 1, "Defense", 10, "armor", 1, "王", 6, 0, "2011", 2290, 740);
            config[9009] = new StudentTalentConfig(9009, "赤兔马图纸", "解锁后可在局内带入赤兔马(攻速+20%，魔法抗性+30，移速+2)", 2, "Archer", 10, "", 0, "", 0, 400013, "3012,4008", 200, 560);
            config[3012] = new StudentTalentConfig(3012, "弓·生命", "弓职业武将生命 +120", 1, "Archer", 10, "hp", 1, "弓", 120, 0, "3010", 420, 560);
            config[4004] = new StudentTalentConfig(4004, "工·生命", "工职业武将生命 +120", 1, "Mage", 10, "hp", 1, "工", 120, 0, "4005", 640, 560);
            config[4005] = new StudentTalentConfig(4005, "扇·生命", "扇职业武将生命 +120", 1, "Mage", 10, "hp", 1, "扇", 120, 0, "4002", 860, 560);
            config[4006] = new StudentTalentConfig(4006, "相·攻击", "相职业武将攻击 +3", 1, "Mage", 10, "atk", 1, "相", 3, 0, "4003", 1080, 560);
            config[4007] = new StudentTalentConfig(4007, "棋·生命", "棋职业武将生命 +120", 1, "Mage", 10, "hp", 1, "棋", 120, 0, "4003", 1300, 560);
            config[6003] = new StudentTalentConfig(6003, "医·生命", "医职业武将生命 +120", 1, "Support", 10, "hp", 1, "医", 120, 0, "6001", 1520, 560);
            config[6004] = new StudentTalentConfig(6004, "鼓·生命", "鼓职业武将生命 +120", 1, "Support", 10, "hp", 1, "鼓", 120, 0, "6002", 1740, 560);
            config[6005] = new StudentTalentConfig(6005, "琴·生命", "琴职业武将生命 +120", 1, "Support", 10, "hp", 1, "琴", 120, 0, "6004", 1960, 560);
            config[6006] = new StudentTalentConfig(6006, "医·回血", "医职业武将回血 +6", 1, "Support", 10, "hpRegen", 1, "医", 6, 0, "6005", 2180, 560);
            config[9010] = new StudentTalentConfig(9010, "玉玺图纸", "解锁后可在局内带入玉玺(法力回复+40%)", 2, "Support", 10, "", 0, "", 0, 400037, "6006,2002", 2400, 560);
            config[4008] = new StudentTalentConfig(4008, "工·生命", "工职业武将生命 +120", 1, "Mage", 10, "hp", 1, "工", 120, 0, "4009", 310, 380);
            config[4009] = new StudentTalentConfig(4009, "扇·法强", "扇职业武将法强 +6", 1, "Mage", 10, "ap", 1, "扇", 6, 0, "4004", 530, 380);
            config[4010] = new StudentTalentConfig(4010, "相·生命", "相职业武将生命 +120", 1, "Mage", 10, "hp", 1, "相", 120, 0, "4005", 750, 380);
            config[4011] = new StudentTalentConfig(4011, "棋·攻击", "棋职业武将攻击 +3", 1, "Mage", 10, "atk", 1, "棋", 3, 0, "4006", 970, 380);
            config[4012] = new StudentTalentConfig(4012, "工·生命", "工职业武将生命 +120", 1, "Mage", 10, "hp", 1, "工", 120, 0, "4007", 1190, 380);
            config[4013] = new StudentTalentConfig(4013, "扇·生命", "扇职业武将生命 +120", 1, "Mage", 10, "hp", 1, "扇", 120, 0, "4007", 1410, 380);
            config[6007] = new StudentTalentConfig(6007, "琴·攻击", "琴职业武将攻击 +3", 1, "Support", 10, "atk", 1, "琴", 3, 0, "6003", 1630, 380);
            config[6008] = new StudentTalentConfig(6008, "医·生命", "医职业武将生命 +120", 1, "Support", 10, "hp", 1, "医", 120, 0, "6004", 1850, 380);
            config[6009] = new StudentTalentConfig(6009, "鼓·法强", "鼓职业武将法强 +6", 1, "Support", 10, "ap", 1, "鼓", 6, 0, "6005", 2070, 380);
            config[6010] = new StudentTalentConfig(6010, "琴·回血", "琴职业武将回血 +6", 1, "Support", 10, "hpRegen", 1, "琴", 6, 0, "6009", 2290, 380);
            config[9011] = new StudentTalentConfig(9011, "长信宫灯图纸", "解锁后可在局内带入长信宫灯(法强+25)", 2, "Mage", 10, "", 0, "", 0, 400039, "4014", 200, 200);
            config[4014] = new StudentTalentConfig(4014, "相·回蓝", "相职业武将回蓝 +24", 1, "Mage", 10, "mpRegen", 1, "相", 24, 0, "4009,4015", 420, 200);
            config[4015] = new StudentTalentConfig(4015, "棋·魔抗", "棋职业武将魔抗 +6", 1, "Mage", 10, "magicres", 1, "棋", 6, 0, "4010", 640, 200);
            config[9012] = new StudentTalentConfig(9012, "道德经图纸", "解锁后可在局内带入道德经(法强+15，魔法抗性+30)", 2, "Mage", 10, "hp", 1, "工", 120, 400012, "4016,4010,4011", 860, 200);
            config[4016] = new StudentTalentConfig(4016, "扇·攻击", "扇职业武将攻击 +3", 1, "Mage", 10, "atk", 1, "扇", 3, 0, "4012", 1080, 200);
            config[4001] = new StudentTalentConfig(4001, "扇·法强", "扇职业武将法强 +6", 1, "Mage", 10, "ap", 1, "扇", 6, 0, "4016", 1300, 200);
            config[9013] = new StudentTalentConfig(9013, "诗经图纸", "解锁后可在局内带入诗经(法强+15，生命+250)", 2, "Mage", 10, "mpRegen", 1, "相", 24, 400008, "4013,6011", 1520, 200);
            config[6011] = new StudentTalentConfig(6011, "医·攻击", "医职业武将攻击 +3", 1, "Support", 10, "atk", 1, "医", 3, 0, "6007", 1740, 200);
            config[6012] = new StudentTalentConfig(6012, "鼓·攻速", "鼓职业武将攻速 +9%", 1, "Support", 10, "atkspeed", 1, "鼓", 9, 0, "6008", 1960, 200);
            config[6013] = new StudentTalentConfig(6013, "琴·生命", "琴职业武将生命 +120", 1, "Support", 10, "hp", 1, "琴", 120, 0, "6012", 2180, 200);
            config[9014] = new StudentTalentConfig(9014, "的卢马图纸", "解锁后可在局内带入的卢马(生命+250，生命回复+2)", 2, "Support", 10, "", 0, "", 0, 400014, "6010,6013", 2400, 200);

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
