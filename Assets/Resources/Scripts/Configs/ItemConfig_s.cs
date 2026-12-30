using System;
using System.Collections;
using System.Collections.Generic;

namespace CommonConfig
{
    public class ItemConfig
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
            {"Des", new FieldMetaInfo("效果说明", "string", 317)},
            {"Quality", new FieldMetaInfo("品质", "int", 60)},
            {"Effect", new FieldMetaInfo("效果", "string", 0)},
            {"Attrs", new FieldMetaInfo("属性加成", "string", 210)},
            {"MainAttr", new FieldMetaInfo("主属性（该道具的主导属性名，取值见 HeroAttrConfig.name，如 atk/hp/ap/armor/magicres/atkspeed/crit/mpRegen；玩家级道具用其自身属性名，无属性留空）", "string", 0)},
            {"SkillId", new FieldMetaInfo("技能（Sname缩写，空=无技能效果）", "string", 0)},
            {"RefSkillSname", new FieldMetaInfo("指代技能（好友羁绊技能缩写，代友道具专用；空=无）", "string", 0)},
            {"LimitSkillSname", new FieldMetaInfo("使用限制技能（空=不限；目标英雄需属于该技能的好友羁绊组）", "string", 0)},
            {"RemoveWhenUse", new FieldMetaInfo("使用后消失", "bool", 0)},
            {"UseSound", new FieldMetaInfo("使用音效（Resources/Sounds 下的文件名，如 metalhit；空=不播放，仅在使用消耗时播放）", "string", 0)},
            {"CombineId", new FieldMetaInfo("合成目标", "int", 60)},
            {"CombineNeed", new FieldMetaInfo("合成数量", "int", 60)},
            {"DropStartRound", new FieldMetaInfo("开始掉落回合数（当前回合数 ≥ 该值时该道具进入掉落池）", "int", 60)},
            {"DropWeight", new FieldMetaInfo("掉落权重（相对权重，≤0=不参与掉落）", "int", 60)},
            {"Icon", new FieldMetaInfo("背景图", "string", 0)},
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
        ///品质（1白 2绿 3蓝 4紫，同英雄品质）
        /// </summary>
        public int Quality;
        /// <summary>
        ///效果
        /// </summary>
        public string Effect;
        /// <summary>
        ///属性加成（Attrs 格式：逗号分隔多条 "attr+value,attr+value"；比例属性如攻速/暴击直接配比例，0.1=+10%；禁止用空格分隔）
        /// </summary>
        public string Attrs;
        /// <summary>
        ///主属性（该道具的主导属性名，取值见 HeroAttrConfig.name，如 atk/hp/ap/armor/magicres/atkspeed/crit/mpRegen；玩家级道具用其自身属性名，无属性留空）
        /// </summary>
        public string MainAttr;
        /// <summary>
        ///技能（Sname缩写，空=无技能效果）
        /// </summary>
        public string SkillId;
        /// <summary>
        ///指代技能（代友道具专用：装备后视为 SkillId 缩写对应羁绊组的在场1人，参与人数计算、连线与关联技能授予）
        /// </summary>
        public string RefSkillSname;
        /// <summary>
        ///使用限制技能（空=不限；仅可对属于该技能好友羁绊组的英雄卡使用）
        /// </summary>
        public string LimitSkillSname;
        /// <summary>
        ///使用后消失
        /// </summary>
        public bool RemoveWhenUse;
        /// <summary>
        ///使用音效（Resources/Sounds 下的文件名，如 metalhit；空=不播放；仅在使用消耗时播放）
        /// </summary>
        public string UseSound;
        /// <summary>
        ///合成目标（0=不参与合成；达到合成数量时自动合成1个该道具）
        /// </summary>
        public int CombineId;
        /// <summary>
        ///合成数量（合成1个目标所需的本道具数量）
        /// </summary>
        public int CombineNeed;
        /// <summary>
        ///开始掉落回合数（当前回合数 ≥ 该值时该道具进入掉落池）
        /// </summary>
        public int DropStartRound;
        /// <summary>
        ///掉落权重（相对权重，≤0=不参与掉落）
        /// </summary>
        public int DropWeight;
        /// <summary>
        ///背景图
        /// </summary>
        public string Icon;


        public ItemConfig(int Id, string Name, string Des, int Quality, string Effect, string Attrs, string MainAttr, string SkillId, string RefSkillSname, string LimitSkillSname, bool RemoveWhenUse, string UseSound, int CombineId, int CombineNeed, int DropStartRound, int DropWeight, string Icon)
        {
            this.Id = Id;
            this.Name = Name;
            this.Des = Des;
            this.Quality = Quality;
            this.Effect = Effect;
            this.Attrs = Attrs;
            this.MainAttr = MainAttr;
            this.SkillId = SkillId;
            this.RefSkillSname = RefSkillSname;
            this.LimitSkillSname = LimitSkillSname;
            this.RemoveWhenUse = RemoveWhenUse;
            this.UseSound = UseSound;
            this.CombineId = CombineId;
            this.CombineNeed = CombineNeed;
            this.DropStartRound = DropStartRound;
            this.DropWeight = DropWeight;
            this.Icon = Icon;
        }

        public ItemConfig() { }

        private static Dictionary<int, ItemConfig> config = new Dictionary<int, ItemConfig>();
        public static Dictionary<int, ItemConfig>.ValueCollection ConfigList
        {
            get { return config.Values; }
        }

        public static void Refresh(Dictionary<int, ItemConfig> dict)
        {
            config.Clear();
            config = dict;
            RebuildIndex();
        }

        public static void Load()
        {
            config.Clear();
            config[400001] = new ItemConfig(400001, "关王刀", "攻击+20，护甲+20", 2, "attr", "atk+20,armor+20", "atk", "破盾", "", "", false, "", 0, 0, 999, 0, "guanwangdao");
            config[400002] = new ItemConfig(400002, "方天画戟", "攻击+20，暴击+10%", 2, "attr", "atk+20,crit+0.1", "atk", "枭雄", "", "", false, "", 0, 0, 999, 0, "fangtian");
            config[400003] = new ItemConfig(400003, "丈八蛇矛", "攻击+15，生命+150", 2, "attr", "atk+15,hp+150", "atk", "减防", "", "", false, "", 0, 0, 999, 0, "zhangba");
            config[400007] = new ItemConfig(400007, "孙子兵法", "法强+15，攻击+15", 2, "attr", "ap+15,atk+15", "ap", "谋定", "", "", false, "", 0, 0, 999, 0, "sunzi");
            config[400008] = new ItemConfig(400008, "诗经", "法强+15，生命+300", 2, "attr", "ap+15,hp+300", "ap", "", "", "", false, "", 0, 0, 999, 0, "shijing");
            config[400011] = new ItemConfig(400011, "易经", "法强+10，法力回复+30%", 2, "attr", "ap+10,mpRegen+30", "ap", "浩然", "", "", false, "", 0, 0, 999, 0, "yijing");
            config[400012] = new ItemConfig(400012, "道德经", "法强+15，魔法抗性+40", 2, "attr", "ap+15,magicres+40", "ap", "", "", "", false, "", 0, 0, 999, 0, "daode");
            config[400013] = new ItemConfig(400013, "赤兔马", "攻速+10%，魔法抗性+20，移速+2", 2, "attr", "atkspeed+0.1,magicres+20,movespeed+2", "atkspeed", "闪避", "", "", false, "", 0, 0, 999, 0, "chitu");
            config[400014] = new ItemConfig(400014, "的卢马", "生命+350，生命回复+2", 2, "attr", "hp+350,hpRegen+2", "hp", "吸血", "", "", false, "", 0, 0, 999, 0, "ma5");
            config[400015] = new ItemConfig(400015, "长生镜", "生命+150", 1, "attr", "hp+150", "hp", "", "", "", false, "", 0, 0, 999, 0, "jingzi");
            config[400016] = new ItemConfig(400016, "飞羽甲", "护甲+40，攻速+15%", 2, "attr", "armor+40,atkspeed+0.15", "armor", "", "", "", false, "", 0, 0, 999, 0, "jia3");
            config[400017] = new ItemConfig(400017, "明光铠", "护甲+30，魔抗+30", 2, "attr", "armor+30,magicres+30", "armor", "反伤", "", "", false, "", 0, 0, 999, 0, "jia2");
            config[400018] = new ItemConfig(400018, "兽面吞头铠", "护甲+30，暴击+15%", 2, "attr", "armor+30,crit+0.15", "armor", "叠防", "", "", false, "", 0, 0, 999, 0, "jia4");
            config[400019] = new ItemConfig(400019, "凤凰羽衣", "法强+15，护甲+20", 2, "attr", "ap+15,armor+20", "ap", "全能吸血", "", "", false, "", 0, 0, 999, 0, "pao4");
            config[400020] = new ItemConfig(400020, "爪电飞黄", "护甲+30，生命+150", 2, "attr", "armor+30,hp+150", "armor", "增伤", "", "", false, "", 0, 0, 999, 0, "ma3");
            config[400021] = new ItemConfig(400021, "穿云弓", "攻速+20%，暴击+15%", 2, "attr", "atkspeed+0.2,crit+0.15", "atkspeed", "减速", "", "", false, "", 0, 0, 999, 0, "gong4");
            config[400022] = new ItemConfig(400022, "白玉环", "暴击+15%，魔抗+30", 2, "attr", "crit+0.15,magicres+30", "crit", "法暴", "", "", false, "", 0, 0, 999, 0, "huan1");
            config[400023] = new ItemConfig(400023, "玉龙壁", "魔抗+30，法力回复+40%", 2, "attr", "magicres+30,mpRegen+40", "magicres", "", "", "", false, "", 0, 0, 999, 0, "huan2");
            config[400024] = new ItemConfig(400024, "绝影", "生命+300，魔抗+30", 2, "attr", "hp+300,magicres+30", "hp", "", "", "", false, "", 0, 0, 999, 0, "ma2");
            config[400025] = new ItemConfig(400025, "古锭刀", "攻击+20，法力回复+10%", 2, "attr", "atk+20,mpRegen+10", "atk", "减攻", "", "", false, "", 0, 0, 999, 0, "jian2");
            config[400026] = new ItemConfig(400026, "淬毒飞刀", "攻击+15，攻速+10%", 2, "attr", "atk+15,atkspeed+0.1", "atk", "毒伤", "", "", false, "", 0, 0, 999, 0, "feidao");
            config[400027] = new ItemConfig(400027, "破军铁锤", "攻击+15，魔抗+20", 2, "attr", "atk+15,magicres+20", "atk", "破军", "", "", false, "", 0, 0, 999, 0, "chui");
            config[400028] = new ItemConfig(400028, "大克鼎", "护甲+30，法力回复+20%", 2, "attr", "armor+30,mpRegen+20", "armor", "开局回蓝", "", "", false, "", 0, 0, 999, 0, "ding1");
            config[400029] = new ItemConfig(400029, "金马枪", "暴击+15%，法强+15", 2, "attr", "crit+0.15,ap+15", "crit", "技能暴击", "", "", false, "", 0, 0, 999, 0, "mao1");
            config[400030] = new ItemConfig(400030, "博山炉", "暴击+15%，生命+225", 2, "attr", "crit+0.15,hp+225", "crit", "火箭", "", "", false, "", 0, 0, 999, 0, "lu1");
            config[400031] = new ItemConfig(400031, "象鞭", "暴击+15%，法力回复+30%", 2, "attr", "crit+0.15,mpRegen+30", "crit", "军威", "", "", false, "", 0, 0, 999, 0, "bian1");
            config[400032] = new ItemConfig(400032, "牛灯", "法强+15，攻速+20%", 2, "attr", "ap+15,atkspeed+0.2", "ap", "", "", "", false, "", 0, 0, 999, 0, "deng1");
            config[400033] = new ItemConfig(400033, "双股剑", "攻击+30", 2, "attr", "atk+30", "atk", "重伤", "", "", false, "", 0, 0, 999, 0, "jian3");
            config[400034] = new ItemConfig(400034, "重装玄甲", "护甲+40", 2, "attr", "armor+40", "armor", "开局护盾", "", "", false, "", 0, 0, 999, 0, "jia5");
            config[400035] = new ItemConfig(400035, "连环弩", "攻速+25%", 2, "attr", "atkspeed+0.25", "atkspeed", "叠速", "", "", false, "", 0, 0, 999, 0, "gong5");
            config[400036] = new ItemConfig(400036, "玄光法袍", "魔抗+70", 2, "attr", "magicres+70", "magicres", "", "", "", false, "", 0, 0, 999, 0, "pao3");
            config[400037] = new ItemConfig(400037, "玉玺", "法力回复+40%", 2, "attr", "mpRegen+40", "mpRegen", "玄盾", "", "", false, "", 0, 0, 999, 0, "yuxi");
            config[400038] = new ItemConfig(400038, "铜奔马", "暴击+20%，暴伤+20%", 2, "attr", "crit+0.2,critDamageMulti+0.2", "crit", "会心", "", "", false, "", 0, 0, 999, 0, "deng2");
            config[400039] = new ItemConfig(400039, "长信宫灯", "法强+25", 2, "attr", "ap+25", "ap", "法力燃烧", "", "", false, "", 0, 0, 999, 0, "deng3");
            config[400040] = new ItemConfig(400040, "大宛宝马", "生命+500", 2, "attr", "hp+500", "hp", "", "", "", false, "", 0, 0, 999, 0, "ma4");
            config[400041] = new ItemConfig(400041, "养由基弓", "攻速+15%，生命+225", 2, "attr", "atkspeed+0.15,hp+225", "atkspeed", "速射", "", "", false, "", 0, 0, 999, 0, "gong3");
            config[400042] = new ItemConfig(400042, "李广弓", "攻速+15%，法力回复+40%", 2, "attr", "atkspeed+0.15,mpRegen+40", "atkspeed", "", "", "", false, "", 0, 0, 999, 0, "gong2");
            config[401009] = new ItemConfig(401009, "西洋镜", "拖到英雄卡上，将该英雄的所有装备随机改铸为同系列的另一件", 2, "tpreroll", "", "", "", "", "", true, "metalhit", 0, 0, 22, 10, "jingzi2");
            config[401010] = new ItemConfig(401010, "无字天书", "英雄经验+1（仅限品质1~3英雄）", 2, "tpexp", "", "", "", "", "", true, "yell", 0, 0, 15, 10, "tianshu");
            config[401011] = new ItemConfig(401011, "分解锤", "可将合成装备分解为合成前的两件材料", 2, "tpsplit", "", "", "", "", "", true, "metalhit", 0, 0, 22, 10, "fenjie");
            config[401012] = new ItemConfig(401012, "万民书", "护甲+3，魔法抗性+3（仅限拥有仁的英雄）", 1, "tpattr", "armor+3,magicres+3", "armor", "", "", "仁", true, "yell", 401013, 5, 999, 0, "wanming1");
            config[401013] = new ItemConfig(401013, "万民书·精", "护甲+15，魔法抗性+15（仅限拥有仁的英雄）", 2, "tpattr", "armor+15,magicres+15", "armor", "", "", "仁", true, "yell", 0, 0, 999, 0, "wanming2");
            config[401014] = new ItemConfig(401014, "文赋", "法术强度+2，魔法抗性+4", 1, "tpattr", "ap+2,magicres+4", "ap", "", "", "", true, "yell", 401015, 5, 999, 0, "wenfu1");
            config[401015] = new ItemConfig(401015, "文赋·精", "法术强度+10，魔法抗性+20", 2, "tpattr", "ap+10,magicres+20", "ap", "", "", "", true, "yell", 0, 0, 999, 0, "wenfu2");
            config[401016] = new ItemConfig(401016, "无字天书·精", "英雄经验+2（仅限品质3~5英雄）", 3, "tpexp2", "", "", "", "", "", true, "yell", 0, 0, 999, 0, "tianshu");
            config[401017] = new ItemConfig(401017, "装备礼盒", "点击打开，从全部合成装备中任选1件；可关闭后在背包中再次打开", 5, "giftbox:0:equipall", "", "", "", "", "", false, "yell", 0, 0, 999, 0, "giftbox_equip");
            config[401018] = new ItemConfig(401018, "羁绊礼盒", "点击打开，从随机5个羁绊道具中任选1个；可关闭后在背包中再次打开", 5, "giftbox:0:bond:5", "", "", "", "", "", false, "yell", 0, 0, 999, 0, "giftbox_bond");
            config[401019] = new ItemConfig(401019, "剑之工匠礼盒", "打开后从由【长刀】合成的成装中任选1件；可关闭后在背包中再次打开", 5, "giftbox:0:equipsmith:402001", "", "", "", "", "", false, "yell", 0, 0, 999, 0, "giftbox_sword");
            config[401020] = new ItemConfig(401020, "带之工匠礼盒", "打开后从由【名马】合成的成装中任选1件；可关闭后在背包中再次打开", 5, "giftbox:0:equipsmith:402008", "", "", "", "", "", false, "yell", 0, 0, 999, 0, "giftbox_belt");
            config[401021] = new ItemConfig(401021, "杖之工匠礼盒", "打开后从由【羽扇】合成的成装中任选1件；可关闭后在背包中再次打开", 5, "giftbox:0:equipsmith:402007", "", "", "", "", "", false, "yell", 0, 0, 999, 0, "giftbox_rod");
            config[401022] = new ItemConfig(401022, "弈子礼盒", "打开后获得6个随机2费英雄", 5, "giftbox:0:hero:2:6", "", "", "", "", "", false, "yell", 0, 0, 999, 0, "giftbox_hero");
            config[401023] = new ItemConfig(401023, "弈子礼盒·+", "打开后获得6个随机3费英雄", 5, "giftbox:0:hero:3:6", "", "", "", "", "", false, "yell", 0, 0, 999, 0, "giftbox_hero");
            config[401024] = new ItemConfig(401024, "弈子礼盒·++", "打开后获得6个随机4费英雄", 5, "giftbox:0:hero:4:6", "", "", "", "", "", false, "yell", 0, 0, 999, 0, "giftbox_hero");
            config[401025] = new ItemConfig(401025, "扩展礼盒", "打开后获得4个随机3费英雄", 5, "giftbox:0:hero:3:4", "", "", "", "", "", false, "yell", 0, 0, 999, 0, "giftbox_hero");
            config[401026] = new ItemConfig(401026, "扩展礼盒·+", "打开后获得3个随机4费英雄", 5, "giftbox:0:hero:4:3", "", "", "", "", "", false, "yell", 0, 0, 999, 0, "giftbox_hero");
            config[401027] = new ItemConfig(401027, "扩展礼盒·++", "打开后获得2个随机5费英雄", 5, "giftbox:0:hero:5:2", "", "", "", "", "", false, "yell", 0, 0, 999, 0, "giftbox_hero");
            config[401028] = new ItemConfig(401028, "生日聚会礼盒", "9级才能开启；开启后获得1个2星2费英雄、1件随机基础材料、1个2星5费英雄", 5, "giftbox:9:reward:hero:2:1:2+material:1+hero:5:1:2", "", "", "", "", "", false, "yell", 0, 0, 999, 0, "giftbox_birthday");
            config[402001] = new ItemConfig(402001, "长刀", "攻击+10", 1, "attr", "atk+10", "atk", "", "", "", false, "", 0, 0, 1, 20, "jian1");
            config[402002] = new ItemConfig(402002, "皮革甲", "护甲+20", 1, "attr", "armor+20", "armor", "", "", "", false, "", 0, 0, 1, 20, "jia1");
            config[402003] = new ItemConfig(402003, "檀木弓", "攻速+10%", 1, "attr", "atkspeed+0.1", "atkspeed", "", "", "", false, "", 0, 0, 1, 20, "gong1");
            config[402004] = new ItemConfig(402004, "长袍", "魔抗+20", 1, "attr", "magicres+20", "magicres", "", "", "", false, "", 0, 0, 1, 20, "pao1");
            config[402005] = new ItemConfig(402005, "葫芦", "法力回复+20%", 1, "attr", "mpRegen+20", "mpRegen", "", "", "", false, "", 0, 0, 1, 20, "hulu");
            config[402006] = new ItemConfig(402006, "护手", "暴击+15%", 1, "attr", "crit+0.15", "crit", "", "", "", false, "", 0, 0, 1, 20, "hushou");
            config[402007] = new ItemConfig(402007, "羽扇", "法强+10", 1, "attr", "ap+10", "ap", "", "", "", false, "", 0, 0, 1, 20, "yushan");
            config[402008] = new ItemConfig(402008, "名马", "生命+150", 1, "attr", "hp+150", "hp", "", "", "", false, "", 0, 0, 1, 20, "ma1");
            config[403001] = new ItemConfig(403001, "代-无双", "视为无双羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "双", "", false, "", 0, 0, 20, 1, "SkillPic/shuang");
            config[403002] = new ItemConfig(403002, "代-野火", "视为野火羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "火", "", false, "", 0, 0, 20, 1, "SkillPic/huo");
            config[403003] = new ItemConfig(403003, "代-骑射", "视为骑射羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "冷", "", false, "", 0, 0, 20, 1, "SkillPic/leng");
            config[403004] = new ItemConfig(403004, "代-风华", "视为风华羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "华", "", false, "", 0, 0, 20, 1, "SkillPic/hua");
            config[403005] = new ItemConfig(403005, "代-仁德", "视为仁德羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "仁", "", false, "", 0, 0, 20, 1, "SkillPic/shu");
            config[403006] = new ItemConfig(403006, "代-异禀", "视为异禀羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "异", "", false, "", 0, 0, 20, 1, "SkillPic/yi");
            config[403007] = new ItemConfig(403007, "代-济世", "视为济世羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "济", "", false, "", 0, 0, 20, 1, "SkillPic/ji2");
            config[403008] = new ItemConfig(403008, "代-益壮", "视为益壮羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "老", "", false, "", 0, 0, 20, 1, "SkillPic/lao");
            config[403009] = new ItemConfig(403009, "代-陷阵", "视为陷阵羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "破", "", false, "", 0, 0, 20, 1, "SkillPic/po");
            config[403010] = new ItemConfig(403010, "代-深谋", "视为深谋羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "谋", "", false, "", 0, 0, 20, 1, "SkillPic/mou2");
            config[403011] = new ItemConfig(403011, "代-严明", "视为严明羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "律", "", false, "", 0, 0, 20, 1, "SkillPic/lv");
            config[403012] = new ItemConfig(403012, "代-王佐", "视为王佐羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "佐", "", false, "", 0, 0, 20, 1, "SkillPic/zuo");
            config[403013] = new ItemConfig(403013, "代-迅捷", "视为迅捷羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "连", "", false, "", 0, 0, 20, 1, "SkillPic/lian");
            config[403014] = new ItemConfig(403014, "代-悍将", "视为悍将羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "穿", "", false, "", 0, 0, 20, 1, "SkillPic/chuan");
            config[403015] = new ItemConfig(403015, "代-义胆", "视为义胆羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "护", "", false, "", 0, 0, 20, 1, "SkillPic/hu");
            config[403017] = new ItemConfig(403017, "代-望族", "视为望族羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "族", "", false, "", 0, 0, 20, 1, "SkillPic/zu2");
            config[403018] = new ItemConfig(403018, "代-将相", "视为将相羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "兼", "", false, "", 0, 0, 20, 1, "SkillPic/jian4");
            config[403019] = new ItemConfig(403019, "代-自守", "视为自守羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "刺", "", false, "", 0, 0, 20, 1, "SkillPic/ci");
            config[403021] = new ItemConfig(403021, "代-温良", "视为温良羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "俭", "", false, "", 0, 0, 20, 1, "SkillPic/jian3");
            config[403022] = new ItemConfig(403022, "代-背水", "视为背水羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "背", "", false, "", 0, 0, 20, 1, "SkillPic/bei");
            config[403023] = new ItemConfig(403023, "代-偷袭", "视为偷袭羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "偷", "", false, "", 0, 0, 20, 1, "SkillPic/tou");
            config[403024] = new ItemConfig(403024, "代-文采", "视为文采羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "文", "", false, "", 0, 0, 20, 1, "SkillPic/wen");
            config[403026] = new ItemConfig(403026, "代-铁骑", "视为铁骑羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "冲", "", false, "", 0, 0, 20, 1, "SkillPic/chong");
            config[403027] = new ItemConfig(403027, "代-智勇", "视为智勇羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "镜", "", false, "", 0, 0, 20, 1, "SkillPic/jing");
            config[403029] = new ItemConfig(403029, "代-虎狼", "视为虎狼羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "突", "", false, "", 0, 0, 20, 1, "SkillPic/tu");
            config[403030] = new ItemConfig(403030, "代-枭雄", "视为枭雄羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "枭", "", false, "", 0, 0, 20, 1, "SkillPic/xiao");
            config[403031] = new ItemConfig(403031, "代-安民", "视为安民羁绊组在场1人", 2, "friendrep", "hp+30,atk+3", "", "", "民", "", false, "", 0, 0, 20, 1, "SkillPic/min");
            config[409001] = new ItemConfig(409001, "火尖枪", "攻击+20", 5, "attr", "atk+20", "atk", "", "", "", false, "", 0, 0, 999, 0, "huojianqiang");
            config[409002] = new ItemConfig(409002, "聚宝盆", "每年额外获得2金币", 5, "pattr", "roundgold+2", "", "", "", "", false, "", 0, 0, 999, 0, "jubaopeng");
            config[409003] = new ItemConfig(409003, "虎王重甲", "护甲+20，士兵生命+100", 5, "attr", "armor+20,soldierHp+100", "armor", "", "", "", false, "", 0, 0, 999, 0, "armor");
            config[409004] = new ItemConfig(409004, "玉如意", "卖卡交税超过2金时，返还一半税金（向下取整）", 5, "sellhigh", "", "", "", "", "", false, "", 0, 0, 999, 0, "ruyi");
            config[409005] = new ItemConfig(409005, "酒", "攻击+10，法强+10", 5, "attr", "atk+10,ap+10", "atk", "", "", "", false, "", 0, 0, 999, 0, "jiu");
            config[409006] = new ItemConfig(409006, "福袋", "每次手动刷新商店，50%概率保底出一张预设卡", 5, "refreshpity", "", "", "", "", "", false, "", 0, 0, 999, 0, "fudai");
            config[409007] = new ItemConfig(409007, "禄印", "攻击+25，法术强度+25", 5, "attr", "atk+25,ap+25", "atk", "", "", "", false, "", 0, 0, 999, 0, "luyin");
            config[409008] = new ItemConfig(409008, "寿桃", "生命+600，生命回复+6", 5, "attr", "hp+600,hpRegen+6", "hp", "", "", "", false, "", 0, 0, 999, 0, "shoutao");
            config[409009] = new ItemConfig(409009, "哮天犬", "攻击+10，护甲+10；装备后开战时召唤哮天犬（随玩家等级成长）", 5, "attr", "atk+10,armor+10", "atk", "", "", "", false, "", 0, 0, 999, 0, "xiaotianquan");

            RebuildIndex();

        }

        private static void RebuildIndex()
        {
            foreach (var kv in config)
            {
            }
        }

        public static ItemConfig GetConfig(int id)
        {
            ItemConfig data;
            if (config.TryGetValue(id, out data))
            {
                return data;
            }
            throw new NullReferenceException(string.Format("配置表ItemConfig不存在id={0}", id));
        }


        public static bool HasConfig(int id)
        {
            if (config.ContainsKey(id))
            {
                return true;
            }
            return false;
        }

        public static void Assign(int id, ItemConfig configData)
        {
            config[id] = configData; 
        }

        public static void Add(int id, ItemConfig configData)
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
