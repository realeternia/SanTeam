using System;
using System.Collections.Generic;

namespace CommonConfig
{
    public class DivinationConfig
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
            {"Id", new FieldMetaInfo("序列", "int", 0, "", true)},
            {"GroupId", new FieldMetaInfo("效果组ID", "int", 0)},
            {"Name", new FieldMetaInfo("名称", "string", 0)},
            {"Des", new FieldMetaInfo("描述", "string", 0)},
            {"Quality", new FieldMetaInfo("品质(1银2金3彩)", "int", 0)},
            {"Category", new FieldMetaInfo("分类", "string", 0)},
            {"Icon", new FieldMetaInfo("图标", "string", 0)},
            {"Effect", new FieldMetaInfo("效果串", "string", 0)},
            {"Weight", new FieldMetaInfo("抽取权重", "int", 0)},
            {"Slots", new FieldMetaInfo("可出现的占卜次数(逗号分隔，如1,2,3)", "string", 0)},
        };

        public static Dictionary<string, FieldMetaInfo> FieldMeta { get { return fieldMeta; } }

        private static List<CellMeta> cellMeta = new List<CellMeta>();
        public static List<CellMeta> CellMetas { get { return cellMeta; } }

        /// <summary>
        ///序列
        /// </summary>
        public int Id;
        /// <summary>
        ///效果组ID
        /// </summary>
        public int GroupId;
        /// <summary>
        ///名称
        /// </summary>
        public string Name;
        /// <summary>
        ///描述
        /// </summary>
        public string Des;
        /// <summary>
        ///品质(1银2金3彩)
        /// </summary>
        public int Quality;
        /// <summary>
        ///分类
        /// </summary>
        public string Category;
        /// <summary>
        ///图标
        /// </summary>
        public string Icon;
        /// <summary>
        ///效果串
        /// </summary>
        public string Effect;
        /// <summary>
        ///抽取权重
        /// </summary>
        public int Weight;
        /// <summary>
        ///可出现的占卜次数(逗号分隔，如1,2,3)
        /// </summary>
        public string Slots;

        public DivinationConfig(int Id, int GroupId, string Name, string Des, int Quality, string Category, string Icon, string Effect, int Weight, string Slots)
        {
            this.Id = Id;
            this.GroupId = GroupId;
            this.Name = Name;
            this.Des = Des;
            this.Quality = Quality;
            this.Category = Category;
            this.Icon = Icon;
            this.Effect = Effect;
            this.Weight = Weight;
            this.Slots = Slots;
        }

        public DivinationConfig() { }

        private static Dictionary<int, DivinationConfig> config = new Dictionary<int, DivinationConfig>();
        public static Dictionary<int, DivinationConfig>.ValueCollection ConfigList
        {
            get { return config.Values; }
        }

        public static void Refresh(Dictionary<int, DivinationConfig> dict)
        {
            config.Clear();
            config = dict;
        }

        public static void Load()
        {
            config.Clear();
            // 占卜（强化符文）配置：同一效果的不同品质档位共用一个 GroupId；Quality：1=白银 2=黄金 3=棱彩
            // Effect 为效果串：逗号分隔多个 key=value，如 gold=8,battleAttr=crit:1
            config[1] = new DivinationConfig(1, 1001, "获得21金币", "获得21金币。", 2, "经济", "windfall1", "gold=21", 100, "2,3");
            config[2] = new DivinationConfig(2, 1001, "获得28金币", "获得28金币。", 2, "经济", "windfall1", "gold=28", 100, "2,3");
            config[3] = new DivinationConfig(3, 1002, "知识下载 I", "获得20点经验。", 1, "经济", "knowledgedownload1", "exp=20", 100, "2,3");
            config[4] = new DivinationConfig(4, 1002, "知识下载 II", "获得30点经验。", 2, "经济", "knowledgedownload1", "exp=30", 100, "2,3");
            config[5] = new DivinationConfig(5, 1003, "银汤匙", "获得10点经验。", 1, "经济", "silverspoon1", "exp=10", 100, "1,2,3");
            config[6] = new DivinationConfig(6, 1004, "暴击符文", "获得8金币。全队获得1%暴击几率。", 1, "战斗", "critquintessence1", "gold=8,battleAttr=crit:1", 100, "1,2,3");
            config[7] = new DivinationConfig(7, 1004, "暴击符文+", "获得14金币。全队获得1%暴击几率。", 1, "战斗", "critquintessence1", "gold=14,battleAttr=crit:1", 100, "1,2,3");
            config[8] = new DivinationConfig(8, 1005, "珠光莲花 I", "全队获得15%暴击几率和【技能暴击】：技能伤害可产生暴击。", 2, "战斗", "jeweledlotus1", "battleAttr=crit:15,battleSkillCrit=1", 100, "1,2,3");
            config[9] = new DivinationConfig(9, 1005, "珠光莲花 II", "全队获得25%暴击几率、10%暴击伤害和【技能暴击】。", 3, "战斗", "jeweledlotus1", "battleAttr=crit:25+critDamage:0.1,battleSkillCrit=1", 100, "2,3");
            config[10] = new DivinationConfig(10, 1006, "手气不错", "获得12金币，随后抛硬币，正面再获得4金币。", 1, "经济", "feelinglucky1", "gold=12,goldChance=4:50", 100, "2,3");
            config[11] = new DivinationConfig(11, 1006, "手气不错+", "获得18金币，随后抛硬币，正面再获得6金币。", 1, "经济", "feelinglucky1", "gold=18,goldChance=6:50", 100, "2,3");
            config[12] = new DivinationConfig(12, 1007, "剑之工匠", "获得1个【剑之工匠礼盒】，打开后从由【长刀】合成的成装中任选1件。", 1, "装备", "swordsmith1", "item=401019", 100, "1,2,3");
            config[13] = new DivinationConfig(13, 1007, "剑之工匠", "获得2个【剑之工匠礼盒】，每个可从由【长刀】合成的成装中任选1件。", 2, "装备", "swordsmith1", "item=401019,item=401019", 100, "1,2,3");
            config[14] = new DivinationConfig(14, 1008, "带之工匠 I", "获得1个【带之工匠礼盒】，打开后从由【名马】合成的成装中任选1件。", 1, "装备", "beltsmith1", "item=401020", 100, "1,2,3");
            config[15] = new DivinationConfig(15, 1008, "带之工匠 II", "获得2个【带之工匠礼盒】，每个可从由【名马】合成的成装中任选1件。", 2, "装备", "beltsmith1", "item=401020,item=401020", 100, "1,2,3");
            config[16] = new DivinationConfig(16, 1009, "杖之工匠", "获得1个【杖之工匠礼盒】，打开后从由【羽扇】合成的成装中任选1件。", 1, "装备", "rodsmith1", "item=401021", 100, "1,2,3");
            config[17] = new DivinationConfig(17, 1009, "杖之工匠", "获得2个【杖之工匠礼盒】，每个可从由【羽扇】合成的成装中任选1件。", 2, "装备", "rodsmith1", "item=401021,item=401021", 100, "1,2,3");
            config[18] = new DivinationConfig(18, 1010, "装备百宝袋 I", "获得1件随机成装。", 1, "装备", "itemgrabbag1", "equip=1", 100, "1,2,3");
            config[19] = new DivinationConfig(19, 1011, "大百宝袋", "获得3件随机基础材料、2金币和1个【西洋镜】（可重铸英雄装备）。", 2, "装备", "grabbag1", "material=3,gold=2,item=401009", 100, "1,2,3");
            config[20] = new DivinationConfig(20, 1012, "小小福袋", "获得2件随机基础材料。", 1, "装备", "smallgrabbag1", "material=2", 100, "1,2,3");
            config[21] = new DivinationConfig(21, 1013, "可大可小", "获得4件随机基础材料和4金币。", 3, "装备", "minmax1", "material=4,gold=4", 100, "2,3");
            config[22] = new DivinationConfig(22, 1014, "成吨的属性！", "全队获得44生命、4%攻击、4%法强、4护甲、4魔抗、4%攻速、4法力回复。", 2, "战斗", "tonsofstats1", "battleAttr=hp:44+atkPct:4+apPct:4+armor:4+magicres:4+atkspeedPct:4+mpRegen:4", 100, "1,2,3");
            config[23] = new DivinationConfig(23, 1014, "成吨的属性！", "全队获得88生命、8%攻击、8%法强、8护甲、8魔抗、8%攻速、8法力回复。", 3, "战斗", "tonsofstats1", "battleAttr=hp:88+atkPct:8+apPct:8+armor:8+magicres:8+atkspeedPct:8+mpRegen:8", 100, "2,3");
            config[24] = new DivinationConfig(24, 1015, "大而有力", "全队获得225生命和10%最大生命。", 3, "战斗", "giantandmighty1", "battleAttr=hp:225+hpPct:10", 100, "2,3");
            config[25] = new DivinationConfig(25, 1016, "摇钱树", "立刻获得7金币，并在本局剩余时间内每回合额外获得7金币。", 3, "经济", "money-monsoon1", "gold=7,roundGold=7", 100, "3");
            config[26] = new DivinationConfig(26, 1017, "珍藏财宝III", "立刻以及接下来的6个回合开始时，获得1件随机基础材料。", 3, "经济", "buriedtreasureslegend1", "material=1,periodic=1:6|material:1", 100, "2,3");
            config[27] = new DivinationConfig(27, 1018, "后期专家", "到达9级时，获得27金币。", 1, "经济", "lategamespecialist1", "levelReward=9:gold:27", 100, "1,2,3");
            config[28] = new DivinationConfig(28, 1019, "四分之三拍", "立刻获得3金币、3点生命和3次免费刷新，4回合后获得1个随机3费英雄。", 1, "经济", "34time1", "gold=3,life=3,refresh=3,delayed=4|hero:3:1:1", 100, "1,2,3");
            config[29] = new DivinationConfig(29, 1019, "四分之四拍", "立刻获得4金币、4点生命和4次免费刷新，4回合后获得1个随机4费英雄。", 1, "经济", "44time1", "gold=4,life=4,refresh=4,delayed=4|hero:4:1:1", 100, "1,2,3");
            config[30] = new DivinationConfig(30, 1020, "弈子配送", "获得1个【弈子礼盒】，打开后获得6个随机2费英雄。", 1, "英雄", "champdelivery1", "item=401022", 100, "1,2,3");
            config[31] = new DivinationConfig(31, 1020, "弈子配送+", "获得1个【弈子礼盒·+】，打开后获得6个随机3费英雄。", 1, "英雄", "champdelivery1", "item=401023", 100, "1,2,3");
            config[32] = new DivinationConfig(32, 1020, "弈子配送++", "获得1个【弈子礼盒·++】，打开后获得6个随机4费英雄。", 1, "英雄", "champdelivery1", "item=401024", 100, "2,3");
            config[33] = new DivinationConfig(33, 1021, "扩展包", "获得1个【扩展礼盒】，打开后获得4个随机3费英雄。", 2, "英雄", "boosterpack1", "item=401025", 100, "1,2,3");
            config[34] = new DivinationConfig(34, 1021, "扩展包+", "获得1个【扩展礼盒·+】，打开后获得3个随机4费英雄。", 2, "英雄", "boosterpack1", "item=401026", 100, "2,3");
            config[35] = new DivinationConfig(35, 1021, "扩展包++", "获得1个【扩展礼盒·++】，打开后获得2个随机5费英雄。", 2, "英雄", "boosterpack1", "item=401027", 100, "2,3");
            config[36] = new DivinationConfig(36, 1022, "后期收益", "每回合开始获得2经验；5费英雄获得12%生命和12%攻速。", 2, "战斗", "lategamescaling1", "roundExp=2,battleCond=quality:5|hpPct:12+atkspeedPct:12", 100, "1,2,3");
            config[37] = new DivinationConfig(37, 1023, "嘀嘀街区", "每回合获得1次免费商店刷新。获得2金币。", 2, "商店", "trade1", "freeRefreshRound=1,gold=2", 100, "1,2,3");
            config[38] = new DivinationConfig(38, 1023, "嘀嘀街区加强版", "每回合获得1次免费商店刷新。获得8金币。", 2, "商店", "trade1", "freeRefreshRound=1,gold=8", 100, "1,2,3");
            config[39] = new DivinationConfig(39, 1024, "贸易中心", "立刻获得16次免费刷新，并在本局剩余时间内每回合获得3次免费刷新。", 3, "商店", "trade1", "refresh=16,freeRefreshRound=3", 100, "2,3");
            config[40] = new DivinationConfig(40, 1025, "耐心是一种美德", "立刻获得5次免费刷新。每回合若上一回合未购买任何英雄，则获得1次免费刷新。", 1, "商店", "patienceisavirtue1", "refresh=5,noBuyRefresh=1", 100, "1,2,3");
            config[41] = new DivinationConfig(41, 1026, "存心失利", "输掉战斗后，获得2金币和1次免费刷新。", 2, "经济", "calculatedloss1", "loseGold=2,loseRefresh=1", 100, "1,2,3");
            config[42] = new DivinationConfig(42, 1027, "跟上节奏", "赢得玩家对战后，获得1次免费刷新。", 1, "经济", "keepingtempo1", "winRefresh=1", 100, "1,2,3");
            config[43] = new DivinationConfig(43, 1028, "耐心学习", "玩家对战结束后，赢了获得2经验，输了获得3经验。", 2, "经济", "learningfromexperience1", "winExp=2,loseExp=3", 100, "1,2,3");
            config[44] = new DivinationConfig(44, 1029, "上进心", "购买经验的费用降低1。每次升级获得2点生命和2次免费刷新。", 3, "经济", "upwardmobility1", "expBuyCostDelta=-1,onLevelLife=2,onLevelRefresh=2", 100, "2,3");
            config[45] = new DivinationConfig(45, 1030, "升级咯！", "立刻获得8经验。购买经验时额外获得2经验。", 3, "经济", "levelup1", "exp=8,expBuyBonus=2", 100, "2,3");
            config[46] = new DivinationConfig(46, 1031, "大买特买", "升级时获得（等级+1）次免费刷新。获得7金币。", 3, "商店", "trade1", "onLevelRefreshPlusLevel=1,gold=7", 100, "2,3");
            config[47] = new DivinationConfig(47, 1032, "值得等待", "获得1个随机1费英雄；每回合开始时获得该英雄1个1星版本。", 2, "英雄", "worththewait1", "roundHero=1", 100, "1,2,3");
            config[48] = new DivinationConfig(48, 1032, "值得等待 II", "获得1个随机2费英雄的2个1星版本；每回合开始时获得该英雄1个1星版本。", 3, "英雄", "worththewait1", "hero=2:2:1,roundHero=2", 100, "2,3");
            config[49] = new DivinationConfig(49, 1033, "锻造挚友", "你购买的下个1费英雄直接变为3星。获得5金币。", 1, "商店", "constructacompanion1", "nextCardStar=1:3,gold=5", 100, "1,2,3");
            config[50] = new DivinationConfig(50, 1033, "挑个好伙计！", "你购买的下个1费英雄直接变为3星。获得2金币。", 2, "商店", "constructacompanion1", "nextCardStar=1:3,gold=2", 100, "1,2,3");
            config[51] = new DivinationConfig(51, 1034, "数星星", "获得5金币。每当有英雄升至3星，按当前3星英雄数量各获得5金币。", 2, "经济", "countingstars1", "gold=5,onStar3Gold=5", 100, "1,2,3");
            config[52] = new DivinationConfig(52, 1035, "源计划上行链路", "携带至少1件装备的英雄获得100生命和2法力回复。获得1个【葫芦】。", 2, "战斗", "cyberneticuplink1", "material=402005,battleCond=equipped|hp:100+mpRegen:2", 100, "1,2,3");
            config[53] = new DivinationConfig(53, 1036, "源计划植入", "携带至少1件装备的英雄获得100生命和15%攻击。获得1个【长刀】。", 2, "战斗", "cybernetic1", "material=402001,battleCond=equipped|hp:100+atkPct:15", 100, "1,2,3");
            config[54] = new DivinationConfig(54, 1037, "泪流成河", "获得1个【葫芦】。全队获得1法力回复。", 2, "战斗", "crymeariver1", "material=402005,battleAttr=mpRegen:1", 100, "1,2,3");
            config[55] = new DivinationConfig(55, 1038, "浓缩咖啡", "获得1个【檀木弓】。全队获得10%攻击速度。", 2, "战斗", "espresso1", "material=402003,battleAttr=atkspeedPct:10", 100, "1,2,3");
            config[56] = new DivinationConfig(56, 1039, "应急护甲 I", "没有携带任何装备的英雄获得30护甲和30魔抗。", 1, "战斗", "makeshift1", "battleCond=noEquip|armor:30+magicres:30", 100, "1,2,3");
            config[57] = new DivinationConfig(57, 1039, "应急护甲 II", "没有携带任何装备的英雄获得55护甲和55魔抗。", 2, "战斗", "makeshift1", "battleCond=noEquip|armor:55+magicres:55", 100, "1,2,3");
            config[58] = new DivinationConfig(58, 1040, "应急护盾", "全队获得10护甲和10魔抗。", 2, "战斗", "plotarmor1", "battleAttr=armor:10+magicres:10", 100, "1,2,3");
            config[59] = new DivinationConfig(59, 1041, "双子守护神", "如果第一排有且只有2个英雄，为他们提供100额外生命、35护甲和35魔抗。", 1, "战斗", "twinguardians1", "battleCond=firstRow2|hp:100+armor:35+magicres:35", 100, "1,2,3");
            config[60] = new DivinationConfig(60, 1042, "纵深 I", "每有1名同职业友军，该英雄获得1%攻击、1%法强、1护甲和1魔抗。", 1, "战斗", "verticality1", "battleCond=sameJobPer|atkPct:1+apPct:1+armor:1+magicres:1", 100, "1,2,3");
            config[61] = new DivinationConfig(61, 1042, "纵深 II", "每有1名同职业友军，该英雄获得2%攻击、2%法强、2护甲和2魔抗。", 2, "战斗", "verticality1", "battleCond=sameJobPer|atkPct:2+apPct:2+armor:2+magicres:2", 100, "1,2,3");
            config[62] = new DivinationConfig(62, 1042, "纵深 III", "每有1名同职业友军，该英雄获得3.5%攻击、3.5%法强、3护甲和3魔抗。", 3, "战斗", "verticality1", "battleCond=sameJobPer|atkPct:3.5+apPct:3.5+armor:3+magicres:3", 100, "2,3");
            config[63] = new DivinationConfig(63, 1043, "绝境反击", "每损失1点玩家生命，全队获得4生命和0.4%攻速。", 3, "战斗", "comebackstory1", "perMissingLife=hp:4+atkspeedPct:0.4", 100, "2,3");
            config[64] = new DivinationConfig(64, 1044, "宝宝学院", "全队获得3%攻击和3%法强；每场玩家对战结束后提升1%。", 2, "战斗", "earlylearning1", "battleAttr=atkPct:3+apPct:3,perBattle=atkPct:1+apPct:1", 100, "1,2,3");
            config[65] = new DivinationConfig(65, 1045, "利落保镖", "全队获得15护甲和15魔抗，每次升级额外提升2。", 2, "战斗", "bodyguardstraining1", "battleAttr=armor:15+magicres:15,perLevel=armor:2+magicres:2", 100, "1,2,3");
            config[66] = new DivinationConfig(66, 1046, "有用之材 I", "未携带装备的英雄倒下时，有45%几率掉落1金币。", 1, "战斗", "goodforsomething1", "onAllyDeathGold=45:1", 100, "1,2,3");
            config[67] = new DivinationConfig(67, 1047, "治疗法球 I", "敌人倒下时，相距最近的己方单位获得250治疗。", 1, "战斗", "healingorbs1", "onEnemyDeathHeal=250", 100, "1,2,3");
            config[68] = new DivinationConfig(68, 1047, "治疗法球 II", "敌人倒下时，相距最近的己方单位获得575治疗。", 2, "战斗", "healingorbs1", "onEnemyDeathHeal=575", 100, "1,2,3");
            config[69] = new DivinationConfig(69, 1048, "双排", "获得2个随机5费英雄和2件相同的随机基础材料。", 2, "英雄", "douqueue1", "hero=5:2:1,materialSame=2", 100, "2,3");
            config[70] = new DivinationConfig(70, 1049, "高瞻远瞩", "失去20点玩家生命，5回合后获得3个随机4费英雄和5金币。", 1, "经济", "futurefocused1", "life=-20,delayed=5|hero:4:3:1+gold:5", 100, "1,2,3");
            config[71] = new DivinationConfig(71, 1050, "来个好伙计！", "获得1个随机3星1费英雄和9金币。", 3, "英雄", "constructacompanion1", "hero=1:1:3,gold=9", 100, "2,3");
            config[72] = new DivinationConfig(72, 1051, "认知过载", "获得11金币、1个2星1费英雄、1个2费英雄、2个3费英雄、1经验和1次免费刷新。", 2, "经济", "cognitiveoverload1", "gold=11,hero=1:1:2,hero=2:1:1,hero=3:2:1,exp=1,refresh=1", 100, "2,3");
            config[73] = new DivinationConfig(73, 1052, "生日聚会", "获得1个【生日聚会礼盒】（9级才能开启），开启后获得1个2星2费英雄、1件随机基础材料、1个2星5费英雄。", 2, "英雄", "birthdayreunion1", "item=401028", 100, "1,2,3");
            config[74] = new DivinationConfig(74, 1053, "金蛋", "获得1个金蛋，11回合后孵化并提供大量战利品（40金币、2件随机成装、3件随机基础材料）。", 3, "经济", "thegoldenegg1", "delayed=11|gold:40+equip:2+material:3", 100, "2,3");
            config[75] = new DivinationConfig(75, 1054, "棱彩门票", "每当商店刷新时，有45%几率获得1次免费刷新。", 3, "商店", "goldenticket1", "refreshChanceFree=45", 100, "2,3");
            config[76] = new DivinationConfig(76, 1055, "嘀个痛快！ I", "获得10次免费商店刷新。", 1, "商店", "rollingfordays1", "refresh=10", 100, "1,2,3");
            config[77] = new DivinationConfig(77, 1056, "精心打造", "每当你合成一件成装时，获得2次免费刷新。", 1, "装备", "craftedcrafting1", "combineRefresh=2", 100, "1,2,3");
            config[78] = new DivinationConfig(78, 1057, "8级嘀干的传说", "到达8级时，获得20次免费商店刷新。", 2, "商店", "epicrolldown1", "levelReward=8:refresh:20", 100, "1,2,3");
            config[79] = new DivinationConfig(79, 1058, "刷新.exe", "每阶段开始时（以及当前阶段），获得2次免费刷新。", 2, "商店", "rerollsexe1", "refresh=2,stageRefresh=2", 100, "1,2,3");
            config[80] = new DivinationConfig(80, 1059, "新纪元", "立刻获得4经验和3次免费刷新；每个阶段开始时获得4经验和3次免费刷新。", 2, "经济", "epoch1", "exp=4,refresh=3,stageExp=4,stageRefresh=3", 100, "1,2,3");
            config[81] = new DivinationConfig(81, 1059, "新纪元+", "立刻获得8经验和3次免费刷新；每个阶段开始时获得8经验和3次免费刷新。", 2, "经济", "epoch1", "exp=8,refresh=3,stageExp=8,stageRefresh=3", 100, "1,2,3");
            config[82] = new DivinationConfig(82, 1060, "贪财", "立刻获得7金币；每个阶段开始时获得7金币。", 2, "经济", "moneyhungry1", "gold=7,stageGold=7", 100, "2,3");
            config[83] = new DivinationConfig(83, 1060, "贪财+", "立刻获得13金币；每个阶段开始时获得7金币。", 2, "经济", "moneyhungry1", "gold=13,stageGold=7", 100, "2,3");
            config[84] = new DivinationConfig(84, 1061, "顶尖构筑", "获得10次免费商店刷新。到达9级时，获得3次免费商店刷新和1个英雄复制器（随机复制1张已拥有的英雄卡）。", 2, "商店", "maxbuild1", "refresh=10,levelReward=9:refresh:3,levelReward=9:heroCopy:1", 100, "2,3");
            config[85] = new DivinationConfig(85, 1062, "投资+", "获得26金币。每个回合开始时，金币超过50的部分每10金币获得1次免费刷新（最多按80金币计）。", 3, "经济", "invested1", "gold=26,interestRefresh=3", 100, "2,3");
            config[86] = new DivinationConfig(86, 1062, "投资++", "获得45金币。每个回合开始时，金币超过50的部分每10金币获得1次免费刷新（最多按80金币计）。", 3, "经济", "invested1", "gold=45,interestRefresh=3", 100, "3");
            config[87] = new DivinationConfig(87, 1063, "天书秘卷", "获得2本【无字天书·精】，可为品质3~5的英雄各增加2点经验。", 2, "经济", "tianshu", "item=401016,item=401016", 100, "1,2,3");
            config[88] = new DivinationConfig(88, 1064, "装备礼盒", "获得1个【装备礼盒】，打开后从全部合成装备中任选1件。", 2, "装备", "giftbox_equip", "item=401017", 100, "1,2,3");
            config[89] = new DivinationConfig(89, 1065, "羁绊礼盒", "获得1个【羁绊礼盒】，打开后从随机5个羁绊道具中任选1个。", 2, "羁绊", "giftbox_bond", "item=401018", 100, "1,2,3");
            RebuildIndex();
        }

        private static void RebuildIndex()
        {
            // 空实现：以 Id 为主键，无需额外索引
        }

        public static DivinationConfig GetConfig(int id)
        {
            DivinationConfig data;
            if (config.TryGetValue(id, out data))
            {
                return data;
            }
            throw new NullReferenceException(string.Format("配置表DivinationConfig不存在id={0}", id));
        }

        public static bool HasConfig(int id)
        {
            return config.ContainsKey(id);
        }

        public static void Assign(int id, DivinationConfig configData)
        {
            config[id] = configData;
        }

        public static void Add(int id, DivinationConfig configData)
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
