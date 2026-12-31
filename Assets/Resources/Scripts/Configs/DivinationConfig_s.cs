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
            {"Id", new FieldMetaInfo("序列", "int", 60, "", true)},
            {"GroupId", new FieldMetaInfo("效果组ID", "int", 60)},
            {"Name", new FieldMetaInfo("名称", "string", 0)},
            {"Des", new FieldMetaInfo("描述", "string", 513)},
            {"Quality", new FieldMetaInfo("品质(1白2蓝3黄)", "int", 60, "qs,1:#7F858C,2:#2F6DB5,3:#8C7A2F")},
            {"Category", new FieldMetaInfo("分类", "string", 0, "经济:#8C7A2F,英雄:#9E3B3B,战斗:#A0561E,装备:#355F8F,商店:#2F7D4E,羁绊:#6B4A8F")},
            {"Effect", new FieldMetaInfo("效果串", "string", 675)},
            {"Value", new FieldMetaInfo("价值预估(金币)", "int", 60)},
            {"Weight", new FieldMetaInfo("抽取权重", "int", 60)},
            {"Slots", new FieldMetaInfo("可出现的占卜次数(逗号分隔，如1,2,3)", "string", 0)},
            {"Icon", new FieldMetaInfo("图标", "string", 246)},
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
        ///品质(1白2蓝3黄)
        /// </summary>
        public int Quality;
        /// <summary>
        ///分类
        /// </summary>
        public string Category;
        /// <summary>
        ///效果串
        /// </summary>
        public string Effect;
        /// <summary>
        ///价值预估(金币)
        /// </summary>
        public int Value;
        /// <summary>
        ///抽取权重
        /// </summary>
        public int Weight;
        /// <summary>
        ///可出现的占卜次数(逗号分隔，如1,2,3)
        /// </summary>
        public string Slots;
        /// <summary>
        ///图标
        /// </summary>
        public string Icon;


        public DivinationConfig(int Id, int GroupId, string Name, string Des, int Quality, string Category, string Effect, int Value, int Weight, string Slots, string Icon)
        {
            this.Id = Id;
            this.GroupId = GroupId;
            this.Name = Name;
            this.Des = Des;
            this.Quality = Quality;
            this.Category = Category;
            this.Effect = Effect;
            this.Value = Value;
            this.Weight = Weight;
            this.Slots = Slots;
            this.Icon = Icon;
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
            RebuildIndex();
        }

        public static void Load()
        {
            config.Clear();
            // 占卜（强化符文）配置：同一效果的不同品质档位共用一个 GroupId；Quality：1=白 2=蓝 3=黄
            // ID/GroupId 按分类分段：经济50000/5000、英雄51000/5100、战斗52000/5200、装备53000/5300、商店54000/5400、羁绊55000/5500；同组各行 ID 仅个位数不同
            // Effect 为效果串：逗号分隔多个 key=value，如 gold=8,battleAttr=crit:1
            // Value 为价值预估（单位：金币），估值口径：
            //   1金币=1；1经验=1金（4金买4经验）；1次免费刷新=2金（商店刷新2金）；1玩家生命=1金（生命祝福20/30与获得20/30金币同档）
            //   英雄卡：单价=品质×2（1费2/2费4/3费6/4费8/5费10）；星级折算张数 1星=1张、2星=4张、3星=8张
            //   装备：基础材料(402xxx)=10金；成装=20金（=2材料）
            //   道具：无字天书·精=8金（+1经验=1张品质3~5卡，均价8）；西洋镜=8金；装备礼盒=20金（自选成装）；羁绊礼盒=20金
            //   时间类：按剩余约20回合估算；每回合类效果按75%使用率折算；每阶段(8回合)≈2.5次
            //   无直接金币产出的战斗/羁绊类：按品质基准估值 银(Q1)=20、金(Q2)=30、彩(Q3)=45，含材料/金币等资源时按资源叠加调整
            //   概率/条件类：按期望值折算（如 goldChance 8:50 → +4）
            config[50000] = new DivinationConfig(50000, 5000, "获得20金币", "获得20金币。", 1, "经济", "gold=20", 20, 100, "1,2,3", "windfall1");
            config[50001] = new DivinationConfig(50001, 5000, "获得30金币", "获得30金币。", 2, "经济", "gold=30", 30, 100, "2,3", "windfall1");
            config[50010] = new DivinationConfig(50010, 5001, "知识下载 I", "获得20点经验。", 1, "经济", "exp=20", 20, 100, "2,3", "knowledgedownload1");
            config[50011] = new DivinationConfig(50011, 5001, "知识下载 II", "获得30点经验。", 2, "经济", "exp=30", 30, 100, "2,3", "knowledgedownload1");
            config[50020] = new DivinationConfig(50020, 5002, "银汤匙", "获得20点经验。", 1, "经济", "exp=20", 20, 100, "1,2,3", "silverspoon1");
            config[50030] = new DivinationConfig(50030, 5003, "手气不错", "获得16金币，随后抛硬币，正面再获得8金币。", 1, "经济", "gold=16,goldChance=8:50", 20, 100, "2,3", "feelinglucky1");
            config[50031] = new DivinationConfig(50031, 5003, "手气不错+", "获得24金币，随后抛硬币，正面再获得12金币。", 2, "经济", "gold=24,goldChance=12:50", 30, 100, "2,3", "feelinglucky1");
            config[50040] = new DivinationConfig(50040, 5004, "摇钱树", "立刻获得7金币，并在本局剩余时间内每回合额外获得2金币。", 3, "经济", "gold=7,roundGold=2", 47, 100, "3", "money-monsoon1");
            config[50060] = new DivinationConfig(50060, 5006, "后期专家", "到达9级时，获得20金币。", 1, "经济", "levelReward=9:gold:20", 20, 100, "1,2,3", "lategamespecialist1");
            config[50070] = new DivinationConfig(50070, 5007, "四分之三拍", "立刻获得3金币、3点生命和3次免费刷新，4回合后获得1个随机3费英雄。", 1, "经济", "gold=3,life=3,refresh=3,delayed=4|hero:3:1:1", 18, 100, "1,2,3", "34time1");
            config[50071] = new DivinationConfig(50071, 5007, "四分之四拍", "立刻获得8金币、5点生命和4次免费刷新，4回合后获得1个随机4费英雄。", 2, "经济", "gold=8,life=5,refresh=4,delayed=4|hero:4:1:1", 29, 100, "1,2,3", "44time1");
            config[50080] = new DivinationConfig(50080, 5008, "存心失利", "输掉战斗后，获得1金币和1次免费刷新。", 2, "经济", "loseGold=1,loseRefresh=1", 30, 100, "1,2,3", "calculatedloss1");
            config[50090] = new DivinationConfig(50090, 5009, "跟上节奏", "赢得玩家对战后，获得1次免费刷新。", 1, "经济", "winRefresh=1", 20, 100, "1,2,3", "keepingtempo1");
            config[50100] = new DivinationConfig(50100, 5010, "耐心学习", "玩家对战结束后，赢了获得1经验，输了获得2经验。", 2, "经济", "winExp=1,loseExp=2", 30, 100, "1,2,3", "learningfromexperience1");
            config[50110] = new DivinationConfig(50110, 5011, "上进心", "购买经验的费用降低1。每次升级获得2点生命和2次免费刷新。", 3, "经济", "expBuyCostDelta=-1,onLevelLife=2,onLevelRefresh=2", 40, 100, "2,3", "upwardmobility1");
            config[50120] = new DivinationConfig(50120, 5012, "升级咯！", "立刻获得8经验。购买经验时额外获得2经验。", 3, "经济", "exp=8,expBuyBonus=2", 38, 100, "2,3", "levelup1");
            config[50130] = new DivinationConfig(50130, 5013, "数星星", "获得5金币。每当有英雄升至3星，按当前3星英雄数量各获得5金币。", 2, "经济", "gold=5,onStar3Gold=5", 25, 100, "1,2,3", "countingstars1");
            config[50140] = new DivinationConfig(50140, 5014, "高瞻远瞩", "失去20点玩家生命，5回合后获得3个随机4费英雄和15金币。", 1, "经济", "life=-20,delayed=5|hero:4:3:1+gold:15", 19, 100, "1,2,3", "futurefocused1");
            config[50150] = new DivinationConfig(50150, 5015, "认知过载", "获得5金币、1个2星1费英雄、1个2费英雄、2个3费英雄、1经验和1次免费刷新。", 2, "经济", "gold=5,hero=1:1:2,hero=2:1:1,hero=3:2:1,exp=1,refresh=1", 32, 100, "2,3", "cognitiveoverload1");
            config[50160] = new DivinationConfig(50160, 5016, "金蛋", "获得1个金蛋，11回合后孵化并提供战利品（15金币、1件随机成装、1件随机基础材料）。", 3, "经济", "delayed=11|gold:15+equip:1+material:1", 45, 100, "2,3", "thegoldenegg1");
            config[50170] = new DivinationConfig(50170, 5017, "新纪元", "立刻获得4经验和2次免费刷新；每次打怪后获得2经验和1次免费刷新。", 1, "经济", "exp=4,refresh=2,stageExp=2,stageRefresh=1", 18, 100, "1,2,3", "epoch1");
            config[50171] = new DivinationConfig(50171, 5017, "新纪元+", "立刻获得6经验和3次免费刷新；每次打怪后获得4经验和1次免费刷新。", 2, "经济", "exp=6,refresh=3,stageExp=4,stageRefresh=1", 27, 100, "1,2,3", "epoch1");
            config[50180] = new DivinationConfig(50180, 5018, "贪财", "立刻获得5金币；每次打怪后获得5金币。", 1, "经济", "gold=5,stageGold=5", 18, 100, "1,2,3", "moneyhungry1");
            config[50181] = new DivinationConfig(50181, 5018, "贪财+", "立刻获得8金币；每次打怪后获得7金币。", 2, "经济", "gold=8,stageGold=7", 26, 100, "2,3", "moneyhungry1");
            config[50190] = new DivinationConfig(50190, 5019, "投资+", "获得10金币。每个回合开始时，金币超过50的部分每10金币获得1次免费刷新（最多1次）。", 2, "经济", "gold=10,interestRefresh=1", 12, 100, "2,3", "invested1");
            config[50191] = new DivinationConfig(50191, 5019, "投资++", "获得20金币。每个回合开始时，金币超过50的部分每10金币获得1次免费刷新（最多2次）。", 3, "经济", "gold=20,interestRefresh=2", 24, 100, "3", "invested1");
            config[50200] = new DivinationConfig(50200, 5020, "天书秘卷", "获得2本【无字天书·精】，可为品质3~5的英雄各增加1点经验。", 2, "经济", "item=401016,item=401016", 16, 100, "1,2,3", "tianshu");
            config[50210] = new DivinationConfig(50210, 5021, "生命祝福 I", "获得20点玩家生命。", 1, "经济", "life=20", 20, 100, "1,2,3", "plotarmor1");
            config[50211] = new DivinationConfig(50211, 5021, "生命祝福 II", "获得30点玩家生命。", 2, "经济", "life=30", 30, 100, "1,2,3", "plotarmor1");
            config[51000] = new DivinationConfig(51000, 5100, "弈子配送", "获得6个随机2费英雄。", 1, "英雄", "hero=2:6:1", 24, 100, "1,2,3", "champdelivery1");
            config[51001] = new DivinationConfig(51001, 5100, "弈子配送+", "获得6个随机3费英雄。", 2, "英雄", "hero=3:6:1", 36, 100, "1,2,3", "champdelivery1");
            config[51002] = new DivinationConfig(51002, 5100, "弈子配送++", "获得6个随机4费英雄。", 3, "英雄", "hero=4:6:1", 48, 100, "2,3", "champdelivery1");
            config[51010] = new DivinationConfig(51010, 5101, "扩展包", "获得4个随机3费英雄。", 1, "英雄", "hero=3:4:1", 24, 100, "1,2,3", "boosterpack1");
            config[51011] = new DivinationConfig(51011, 5101, "扩展包+", "获得3个随机4费英雄和12金币。", 2, "英雄", "hero=4:3:1,gold=12", 36, 100, "2,3", "boosterpack1");
            config[51012] = new DivinationConfig(51012, 5101, "扩展包++", "获得2个随机5费英雄和28金币。", 3, "英雄", "hero=5:2:1,gold=28", 48, 100, "2,3", "boosterpack1");
            config[51020] = new DivinationConfig(51020, 5102, "自我补给 I", "随机获得总价值为15的己方英雄卡。", 2, "英雄", "greedyCard=15", 15, 100, "1,2,3", "worththewait1");
            config[51021] = new DivinationConfig(51021, 5102, "自我补给 II", "随机获得总价值为22的己方英雄卡。", 3, "英雄", "greedyCard=22", 22, 100, "2,3", "worththewait1");
            config[51030] = new DivinationConfig(51030, 5103, "双排", "获得2个随机5费英雄和1件随机基础材料。", 2, "英雄", "hero=5:2:1,materialSame=1", 30, 100, "2,3", "douqueue1");
            config[51040] = new DivinationConfig(51040, 5104, "来个好伙计！", "获得1个随机3星1费英雄和24金币。", 3, "英雄", "hero=1:1:3,gold=24", 40, 100, "1", "goodfriend1");
            config[51050] = new DivinationConfig(51050, 5105, "生日聚会", "到达9级后，点击占卜图标领取1个2星5费英雄。", 3, "英雄", "levelReward=9:hero:5:1:2", 40, 100, "2,3", "birthdayreunion1");
            config[52000] = new DivinationConfig(52000, 5200, "暴击符文", "获得15金币。全队获得4%暴击几率。", 1, "战斗", "gold=15,battleAttr=crit:4", 20, 100, "1,2,3", "critquintessence1");
            config[52001] = new DivinationConfig(52001, 5200, "暴击符文+", "获得22金币。全队获得6%暴击几率。", 2, "战斗", "gold=22,battleAttr=crit:6", 30, 100, "1,2,3", "critquintessence1");
            config[52010] = new DivinationConfig(52010, 5201, "珠光莲花 I", "全队获得8%暴击几率。", 2, "战斗", "battleAttr=crit:8", 30, 100, "1,2,3", "jeweledlotus1");
            config[52011] = new DivinationConfig(52011, 5201, "珠光莲花 II", "全队获得12%暴击几率和15%暴击伤害。", 3, "战斗", "battleAttr=crit:12+critDamage:0.15", 45, 100, "2,3", "jeweledlotus1");
            config[52020] = new DivinationConfig(52020, 5202, "成吨的属性！", "全队获得44生命、4%攻击、4%法强、4护甲、4魔抗、4%攻速、4%法力回复。", 2, "战斗", "battleAttr=hp:44+atkPct:4+apPct:4+armor:4+magicres:4+atkspeedPct:4+mpRegen:4", 30, 100, "1,2,3", "tonsofstats1");
            config[52021] = new DivinationConfig(52021, 5202, "成吨的属性！", "全队获得66生命、6%攻击、6%法强、6护甲、6魔抗、6%攻速、6%法力回复。", 3, "战斗", "battleAttr=hp:66+atkPct:6+apPct:6+armor:6+magicres:6+atkspeedPct:6+mpRegen:6", 45, 100, "2,3", "tonsofstats1");
            config[52030] = new DivinationConfig(52030, 5203, "大而有力", "全队获得150生命和8%最大生命。", 3, "战斗", "battleAttr=hp:150+hpPct:8", 45, 100, "2,3", "giantandmighty1");
            config[52040] = new DivinationConfig(52040, 5204, "后期收益", "每回合开始获得1经验；5费英雄获得6%生命和6%攻速。", 2, "战斗", "roundExp=1,battleCond=quality:5|hpPct:6+atkspeedPct:6", 30, 100, "1,2,3", "lategamescaling1");
            config[52050] = new DivinationConfig(52050, 5205, "源计划上行链路", "携带至少1件装备的英雄获得100生命和2%法力回复。获得1个【葫芦】。", 2, "战斗", "material=402005,battleCond=equipped|hp:100+mpRegen:2", 30, 100, "1,2,3", "cyberneticuplink1");
            config[52060] = new DivinationConfig(52060, 5206, "源计划植入", "携带至少1件装备的英雄获得100生命和8%攻击。获得1个【长刀】。", 2, "战斗", "material=402001,battleCond=equipped|hp:100+atkPct:8", 30, 100, "1,2,3", "cybernetic1");
            config[52070] = new DivinationConfig(52070, 5207, "泪流成河", "获得2件【葫芦】。全队获得20%法力回复。", 2, "战斗", "material=402005,material=402005,battleAttr=mpRegen:20", 30, 100, "1,2,3", "crymeariver1");
            config[52080] = new DivinationConfig(52080, 5208, "浓缩咖啡", "获得1个【檀木弓】。全队获得15%攻击速度。", 2, "战斗", "material=402003,battleAttr=atkspeedPct:15", 30, 100, "1,2,3", "espresso1");
            config[52090] = new DivinationConfig(52090, 5209, "应急护甲 I", "没有携带任何装备的英雄获得15护甲和15魔抗。", 1, "战斗", "battleCond=noEquip|armor:15+magicres:15", 20, 100, "1,2,3", "makeshift1");
            config[52091] = new DivinationConfig(52091, 5209, "应急护甲 II", "没有携带任何装备的英雄获得25护甲和25魔抗。", 2, "战斗", "battleCond=noEquip|armor:25+magicres:25", 30, 100, "1,2,3", "makeshift1");
            config[52100] = new DivinationConfig(52100, 5210, "应急护盾", "全队获得20护甲和20魔抗。", 2, "战斗", "battleAttr=armor:20+magicres:20", 30, 100, "1,2,3", "emergencyshield1");
            config[52110] = new DivinationConfig(52110, 5211, "双子守护神", "如果第一排有且只有2个英雄，为他们提供100额外生命、35护甲和35魔抗。", 1, "战斗", "battleCond=firstRow2|hp:100+armor:35+magicres:35", 20, 100, "1,2,3", "twinguardians1");
            config[52120] = new DivinationConfig(52120, 5212, "纵深 I", "每有1名同职业友军，该英雄获得3%攻击、3%法强、3护甲和3魔抗。", 1, "战斗", "battleCond=sameJobPer|atkPct:3+apPct:3+armor:3+magicres:3", 20, 100, "1,2,3", "verticality1");
            config[52121] = new DivinationConfig(52121, 5212, "纵深 II", "每有1名同职业友军，该英雄获得4.5%攻击、4.5%法强、5护甲和5魔抗。", 2, "战斗", "battleCond=sameJobPer|atkPct:4.5+apPct:4.5+armor:5+magicres:5", 30, 100, "1,2,3", "verticality1");
            config[52122] = new DivinationConfig(52122, 5212, "纵深 III", "每有1名同职业友军，该英雄获得6%攻击、6%法强、6护甲和6魔抗。", 3, "战斗", "battleCond=sameJobPer|atkPct:6+apPct:6+armor:6+magicres:6", 45, 100, "2,3", "verticality1");
            config[52130] = new DivinationConfig(52130, 5213, "绝境反击", "每损失1点玩家生命，全队获得4生命和0.4%攻速。", 3, "战斗", "perMissingLife=hp:4+atkspeedPct:0.4", 45, 100, "2,3", "comebackstory1");
            config[52140] = new DivinationConfig(52140, 5214, "宝宝学院", "全队获得3%攻击和3%法强；每场玩家对战结束后提升0.5%。", 2, "战斗", "battleAttr=atkPct:3+apPct:3,perBattle=atkPct:0.5+apPct:0.5", 30, 100, "1,2,3", "earlylearning1");
            config[52150] = new DivinationConfig(52150, 5215, "利落保镖", "全队获得15护甲和15魔抗，每次升级额外提升2。", 2, "战斗", "battleAttr=armor:15+magicres:15,perLevel=armor:2+magicres:2", 30, 100, "1,2,3", "bodyguardstraining1");
            config[52160] = new DivinationConfig(52160, 5216, "有用之材 I", "未携带装备的英雄倒下时，有60%几率掉落2金币。", 1, "战斗", "onAllyDeathGold=60:2", 20, 100, "1,2,3", "goodforsomething1");
            config[52170] = new DivinationConfig(52170, 5217, "治疗法球 I", "敌人倒下时，相距最近的己方单位获得250治疗。", 1, "战斗", "onEnemyDeathHeal=250", 20, 100, "1,2,3", "healingorbs1");
            config[52171] = new DivinationConfig(52171, 5217, "治疗法球 II", "敌人倒下时，相距最近的己方单位获得375治疗。", 2, "战斗", "onEnemyDeathHeal=375", 30, 100, "1,2,3", "healingorbs1");
            config[52180] = new DivinationConfig(52180, 5218, "士兵强化 I", "所有己方士兵获得8%攻击和8%生命。", 1, "战斗", "soldierAttr=atkPct:8+hpPct:8", 20, 100, "1,2,3", "soldierboost1");
            config[52181] = new DivinationConfig(52181, 5218, "士兵强化 II", "所有己方士兵获得12%攻击和12%生命。", 2, "战斗", "soldierAttr=atkPct:12+hpPct:12", 30, 100, "1,2,3", "soldierboost1");
            config[52182] = new DivinationConfig(52182, 5218, "士兵强化 III", "所有己方士兵获得18%攻击和18%生命。", 3, "战斗", "soldierAttr=atkPct:18+hpPct:18", 45, 100, "2,3", "soldierboost1");
            config[52190] = new DivinationConfig(52190, 5219, "精锐步兵", "将1名近战小兵变为更强的【精锐步兵】。", 1, "战斗", "soldierUpgrade=melee", 20, 100, "1,2,3", "eliteinfantry1");
            config[52200] = new DivinationConfig(52200, 5220, "精锐弓兵", "将1名远程小兵变为更强的【精锐弓兵】。", 1, "战斗", "soldierUpgrade=ranged", 20, 100, "1,2,3", "elitearcher1");
            config[53000] = new DivinationConfig(53000, 5300, "剑之工匠", "从由【长刀】合成的成装中任选1件。", 1, "装备", "choice=equipsmith:402001", 20, 100, "1,2,3", "swordsmith1");
            config[53001] = new DivinationConfig(53001, 5300, "剑之工匠", "从由【长刀】合成的成装中任选1件，并获得10金币。", 2, "装备", "choice=equipsmith:402001,gold=10", 30, 100, "1,2,3", "swordsmith1");
            config[53010] = new DivinationConfig(53010, 5301, "带之工匠 I", "从由【名马】合成的成装中任选1件。", 1, "装备", "choice=equipsmith:402008", 20, 100, "1,2,3", "beltsmith1");
            config[53011] = new DivinationConfig(53011, 5301, "带之工匠 II", "从由【名马】合成的成装中任选1件，并获得10金币。", 2, "装备", "choice=equipsmith:402008,gold=10", 30, 100, "1,2,3", "beltsmith1");
            config[53020] = new DivinationConfig(53020, 5302, "杖之工匠", "从由【羽扇】合成的成装中任选1件。", 1, "装备", "choice=equipsmith:402007", 20, 100, "1,2,3", "rodsmith1");
            config[53021] = new DivinationConfig(53021, 5302, "杖之工匠", "从由【羽扇】合成的成装中任选1件，并获得10金币。", 2, "装备", "choice=equipsmith:402007,gold=10", 30, 100, "1,2,3", "rodsmith1");
            config[53030] = new DivinationConfig(53030, 5303, "装备百宝袋 I", "获得1件随机成装。", 1, "装备", "equip=1", 20, 100, "1,2,3", "itemgrabbag1");
            config[53040] = new DivinationConfig(53040, 5304, "大百宝袋", "获得2件随机基础材料、2金币和1个【西洋镜】（可重铸英雄装备）。", 2, "装备", "material=2,gold=2,item=401009", 30, 100, "1,2,3", "grabbag1");
            config[53050] = new DivinationConfig(53050, 5305, "小小福袋", "获得2件随机基础材料。", 1, "装备", "material=2", 20, 100, "1,2,3", "smallgrabbag1");
            config[53060] = new DivinationConfig(53060, 5306, "可大可小", "获得4件随机基础材料和4金币。", 3, "装备", "material=4,gold=4", 44, 100, "2,3", "minmax1");
            config[53070] = new DivinationConfig(53070, 5307, "精心打造", "每当你合成一件成装时，获得2次免费刷新。", 1, "装备", "combineRefresh=2", 20, 100, "1,2,3", "craftedcrafting1");
            config[53080] = new DivinationConfig(53080, 5308, "装备礼盒", "从全部合成装备中任选1件，并获得10金币。", 2, "装备", "choice=equipall,gold=10", 30, 100, "1,2,3", "giftbox_equip");
            config[54000] = new DivinationConfig(54000, 5400, "嘀嘀街区", "每回合开始时获得1次免费商店刷新（仅本回合有效，不累加到下回合）。", 2, "商店", "roundRefresh=1", 30, 100, "1,2,3", "trade1");
            config[54001] = new DivinationConfig(54001, 5400, "嘀嘀街区加强版", "每回合开始时获得2次免费商店刷新（仅本回合有效，不累加到下回合）。", 3, "商店", "roundRefresh=2", 60, 100, "2,3", "trade1");
            config[54010] = new DivinationConfig(54010, 5401, "贸易中心", "立刻获得10次免费刷新；每回合开始时获得1次免费刷新（仅本回合有效，不累加到下回合）。", 3, "商店", "refresh=10,roundRefresh=1", 50, 100, "2,3", "tradecenter1");
            config[54020] = new DivinationConfig(54020, 5402, "耐心是一种美德", "立刻获得2次免费刷新。每回合若上一回合未购买任何英雄，则获得1次免费刷新。", 1, "商店", "refresh=2,noBuyRefresh=1", 16, 100, "1,2,3", "patienceisavirtue1");
            config[54030] = new DivinationConfig(54030, 5403, "大买特买", "每次升级时获得2次免费刷新。获得25金币。", 3, "商店", "onLevelRefresh=2,gold=25", 45, 100, "2,3", "bigshopping1");
            config[54040] = new DivinationConfig(54040, 5404, "锻造挚友", "你购买的下个1费英雄直接变为3星。获得5金币。", 1, "商店", "nextCardStar=1:3,gold=5", 19, 100, "1", "constructacompanion1");
            config[54041] = new DivinationConfig(54041, 5404, "挑个好伙计！", "你购买的下个1费英雄直接变为3星。获得16金币。", 2, "商店", "nextCardStar=1:3,gold=16", 30, 100, "1", "constructacompanion1");
            config[54050] = new DivinationConfig(54050, 5405, "棱彩门票", "每当商店刷新时，有15%几率获得1次免费刷新。", 3, "商店", "refreshChanceFree=15", 14, 100, "2,3", "goldenticket1");
            config[54060] = new DivinationConfig(54060, 5406, "嘀个痛快！ I", "获得10次免费商店刷新。", 1, "商店", "refresh=10", 20, 100, "1,2,3", "rollingfordays1");
            config[54070] = new DivinationConfig(54070, 5407, "8级嘀干的传说", "到达8级时，获得15次免费商店刷新。", 2, "商店", "levelReward=8:refresh:15", 30, 100, "1,2,3", "epicrolldown1");
            config[54080] = new DivinationConfig(54080, 5408, "刷新.exe", "立刻获得4次免费刷新；每次打怪后获得4次免费刷新。", 2, "商店", "refresh=4,stageRefresh=4", 28, 100, "1,2,3", "rerollsexe1");
            config[54090] = new DivinationConfig(54090, 5409, "顶尖构筑", "获得10次免费商店刷新。到达9级时，获得3次免费商店刷新和1本【无字天书·精】。", 2, "商店", "refresh=10,levelReward=9:refresh:3,levelReward=9:item:401016", 34, 100, "2,3", "maxbuild1");
            config[55000] = new DivinationConfig(55000, 5500, "羁绊礼盒", "从随机5个羁绊道具中任选1个，并获得10金币。", 2, "羁绊", "choice=bond,gold=10", 30, 100, "1,2,3", "giftbox_bond");
            config[55010] = new DivinationConfig(55010, 5501, "龙脉 I", "国家护盾提供的护盾量提升20%。", 1, "羁绊", "factionShieldPct=20", 20, 100, "1,2,3", "dragonvein1");
            config[55011] = new DivinationConfig(55011, 5501, "龙脉 II", "国家护盾提供的护盾量提升30%。", 2, "羁绊", "factionShieldPct=30", 30, 100, "1,2,3", "dragonvein1");
            config[55020] = new DivinationConfig(55020, 5502, "龙威", "国家羁绊生效时，该阵营英雄额外获得15%攻击。", 2, "羁绊", "factionShieldAtk=15", 30, 100, "1,2,3", "factionblade1");
            RebuildIndex();

        }

        private static void RebuildIndex()
        {
            idxId.Clear();
            foreach (var kv in config)
            {
                idxId[kv.Value.Id] = kv.Key;
            }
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

        private static Dictionary<int, int> idxId = new Dictionary<int, int>();
        public static DivinationConfig GetConfigById(int val)
        {
            return GetConfig(idxId[val]);
        }


        public static bool HasConfig(int id)
        {
            if (config.ContainsKey(id))
            {
                return true;
            }
            return false;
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
