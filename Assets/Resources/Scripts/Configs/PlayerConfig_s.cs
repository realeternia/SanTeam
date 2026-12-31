using System;
using System.Collections;
using System.Collections.Generic;

namespace CommonConfig
{
    public class PlayerConfig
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
            {"Personality", new FieldMetaInfo("性格描述（备注用，游戏内不参与逻辑）", "string", 172)},
            {"Imgpath", new FieldMetaInfo("图标", "string", 194)},
            {"Colorstr", new FieldMetaInfo("颜色", "string", 0)},
            {"CanPlay", new FieldMetaInfo("是否可选", "bool", 0)},
            {"Strategy", new FieldMetaInfo("整体思维(打法风格)：决定开局预设阵容的生成取向（一种打法一个类，见 PresetStrategyFactory），运行时的买卡/刷新/上阵统一走默认口径。flex=灵活(按Like随机)；highquality=高品质优先(按配额从高品质段往低品质段填充，高段随机+远近搭配，Q2/Q1段结合Like补充)；friendfirst=好友优先(随机一条LikeFriend好友组优先，空位用LikeJob/LikeForce补)；kingdomfirst=主公优先(本国主公+本国英雄到预设数-2，最后两人按职业/好友收益择优)；jobfirst=职业优先(LikeJob配一近一远两个职业，按配额品质段随机填充，空槽先按好友收益补，最后主公+本国收尾)", "string", 300)},
            {"FixCardQuota", new FieldMetaInfo("预设阵容配额（四位数：千位=Q1 张数、百位=Q2 张数、十位=Q3 张数、个位=Q4/Q5 张数，0=该段不取；如 1222=Q1 一张、Q2 两张、Q3 两张、Q4Q5 两张；0=不预设）", "int", 60)},
            {"SavePlayerId", new FieldMetaInfo("绑定存档玩家Id（0=普通AI配置；>0=存档玩家，绑定该Id的账号存档）", "int", 60)},
            {"InitItems", new FieldMetaInfo("初始道具列表", "int[]", 0)},
            {"SameCardRate", new FieldMetaInfo("同卡倍率", "float", 60)},
            {"Cardherolimit", new FieldMetaInfo("英雄卡上限额外数", "int", 60)},
            {"LikeJob", new FieldMetaInfo("喜欢的职业Id列表(1-2个，取 JobConfig.Id；用于预设阵容生成、许愿加权与卖卡价值评估)", "int[]", 200, "pick:job")},
            {"LikeForce", new FieldMetaInfo("喜欢的势力Id列表(固定1个，只能取 ForceConfig.Id 中 1=蜀国/2=魏国/3=吴国；用于预设阵容生成、许愿加权与卖卡价值评估)", "int[]", 160, "pick:force")},
            {"LikeFriend", new FieldMetaInfo("喜欢的好友组Id列表(2-3个，取 HeroFriendConfig.Id；用于预设阵容生成、许愿加权与卖卡价值评估；同一好友组最多被2名玩家选用，避免开局互抢)", "int[]", 260, "pick:friend")},
            {"UpgradeSoldierRate", new FieldMetaInfo("士兵强化概率(0-1)：每局商店开始时随机0-1，小于该值时花金币强化1级士兵", "float", 80)},
            {"OwnTooMuchCardRate", new FieldMetaInfo("卡牌风险把控", "float", 60)},
            {"BalanceFactor", new FieldMetaInfo("远近因子", "float", 60)},
            {"Intelligence", new FieldMetaInfo("聪明度（1-99，越高越能正确评估羁绊价值、越少手滑）", "int", 60)},
            {"AccumulatedCostBias", new FieldMetaInfo("累积购卡倾向（越大上升越快，1.0 时 target≈sqrt(year)）", "float", 60)},
            {"ExpCheckOff", new FieldMetaInfo("经验期望系数（AI经验检查用，0.2~1，仅正；期望总经验=round×2.5×本系数）", "float", 60)},
            {"EliminateQuality1", new FieldMetaInfo("淘汰品质1卡回合（基准值，实际回合=基准±round((1-smart)×5)；到达后非主力上阵的品质1卡不再买、立刻卖；0=不淘汰）", "int", 60)},
            {"EliminateQuality2", new FieldMetaInfo("淘汰品质2卡回合（基准值，同上；到达后非主力上阵的品质2及以下卡不再买、立刻卖；0=不淘汰）", "int", 60)},
            {"Luck", new FieldMetaInfo("幸运值（0~100）：占卜时幸运越高，随机到高品质强化符文的概率越高", "int", 60)},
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
        ///性格描述（仅备注，游戏内不参与逻辑）
        /// </summary>
        public string Personality;
        /// <summary>
        ///图标
        /// </summary>
        public string Imgpath;
        /// <summary>
        ///颜色
        /// </summary>
        public string Colorstr;
        /// <summary>
        ///是否可选
        /// </summary>
        public bool CanPlay;
        public string Strategy;
        /// <summary>
        ///预设阵容配额（四位数：千位=Q1 张数、百位=Q2 张数、十位=Q3 张数、个位=Q4/Q5 张数，0=该段不取；0=不预设）
        /// </summary>
        public int FixCardQuota;
        /// <summary>
        ///绑定存档玩家Id（0=普通AI配置；>0=存档玩家，绑定该Id的账号存档）
        /// </summary>
        public int SavePlayerId;
        /// <summary>
        ///初始道具列表
        /// </summary>
        public int[] InitItems;
        /// <summary>
        ///同卡倍率
        /// </summary>
        public float SameCardRate;
        /// <summary>
        ///英雄卡上限额外数（当前等级卡片上限基础上额外+多少）
        /// </summary>
        public int Cardherolimit;
        /// <summary>
        ///喜欢的职业Id列表(1-2个，取 JobConfig.Id)：用于预设阵容生成、许愿加权与卖卡价值评估
        /// </summary>
        public int[] LikeJob;
        /// <summary>
        ///喜欢的势力Id列表(固定1个，只能取 1=蜀国/2=魏国/3=吴国)：用于预设阵容生成、许愿加权与卖卡价值评估
        /// </summary>
        public int[] LikeForce;
        /// <summary>
        ///喜欢的好友组Id列表(2-3个，取 HeroFriendConfig.Id)：用于预设阵容生成、许愿加权与卖卡价值评估；同一好友组最多被2名玩家选用
        /// </summary>
        public int[] LikeFriend;
        /// <summary>
        ///士兵强化概率（0-1）：每局商店开始时随机 0-1，小于该值时花金币强化 1 级士兵
        /// </summary>
        public float UpgradeSoldierRate;
        /// <summary>
        ///卡牌风险把控
        /// </summary>
        public float OwnTooMuchCardRate;
        /// <summary>
        ///远近因子（近战远程搭配权重，越大越讲究前后排平衡）
        /// </summary>
        public float BalanceFactor;
        /// <summary>
        ///聪明度（1-99，越高越能正确评估羁绊价值、越少手滑）
        /// </summary>
        public int Intelligence;
        /// <summary>
        ///累积购卡倾向参数（越大上升越快，1.0 时 target≈sqrt(year)）
        /// </summary>
        public float AccumulatedCostBias;
        /// <summary>
        ///经验期望系数（AI经验检查用，范围 0.2~1，仅正；期望总经验 = round×2.5×本系数，弱的角色偏 0.2）
        /// </summary>
        public float ExpCheckOff;
        /// <summary>
        ///淘汰品质1卡回合（基准值；实际回合 = 基准 ± round((1-smart)×5)，smart=聪明度/99；到达后"非主力上阵"的品质1卡不再买、手上的立刻卖；0=不淘汰）
        /// </summary>
        public int EliminateQuality1;
        /// <summary>
        ///淘汰品质2卡回合（基准值，同上；到达后"非主力上阵"的品质2及以下卡不再买、手上的立刻卖；0=不淘汰）
        /// </summary>
        public int EliminateQuality2;
        /// <summary>
        ///幸运值（0~100）：占卜时幸运越高，随机到高品质强化符文的概率越高
        /// </summary>
        public int Luck;


        public PlayerConfig(int Id, string Name, string Personality, string Imgpath, string Colorstr, bool CanPlay, string Strategy, int FixCardQuota, int SavePlayerId, int[] InitItems, float SameCardRate, int Cardherolimit, int[] LikeJob, int[] LikeForce, int[] LikeFriend, float UpgradeSoldierRate, float OwnTooMuchCardRate, float BalanceFactor, int Intelligence, float AccumulatedCostBias, float ExpCheckOff, int EliminateQuality1, int EliminateQuality2, int Luck)
        {
            this.Id = Id;
            this.Name = Name;
            this.Personality = Personality;
            this.Imgpath = Imgpath;
            this.Colorstr = Colorstr;
            this.CanPlay = CanPlay;
            this.Strategy = Strategy;
            this.FixCardQuota = FixCardQuota;
            this.SavePlayerId = SavePlayerId;
            this.InitItems = InitItems;
            this.SameCardRate = SameCardRate;
            this.Cardherolimit = Cardherolimit;
            this.LikeJob = LikeJob;
            this.LikeForce = LikeForce;
            this.LikeFriend = LikeFriend;
            this.UpgradeSoldierRate = UpgradeSoldierRate;
            this.OwnTooMuchCardRate = OwnTooMuchCardRate;
            this.BalanceFactor = BalanceFactor;
            this.Intelligence = Intelligence;
            this.AccumulatedCostBias = AccumulatedCostBias;
            this.ExpCheckOff = ExpCheckOff;
            this.EliminateQuality1 = EliminateQuality1;
            this.EliminateQuality2 = EliminateQuality2;
            this.Luck = Luck;
        }

        public PlayerConfig() { }

        private static Dictionary<int, PlayerConfig> config = new Dictionary<int, PlayerConfig>();
        public static Dictionary<int, PlayerConfig>.ValueCollection ConfigList
        {
            get { return config.Values; }
        }

        public static void Refresh(Dictionary<int, PlayerConfig> dict)
        {
            config.Clear();
            config = dict;
            RebuildIndex();
        }

        public static void Load()
        {
            config.Clear();
            config[2] = new PlayerConfig(2, "布布", "爱攒同卡急升星", "PlayerPic/bubu", "#333333", true, "jobfirst", 433, 0, new int[0], 1.5f, 3, new int[]{101,201}, new int[]{1}, new int[]{7,12,19}, 0.1f, 0.7f, 0.4f, 75, 0.95f, .5f, 14, 28, 50);
            config[3] = new PlayerConfig(3, "翔阳", "热血青年", "PlayerPic/xiangyang", "#FF8000", true, "kingdomfirst", 222, 0, new int[0], 1.5f, 3, new int[]{101}, new int[]{2}, new int[]{9,29,22}, 0.1f, 0.7f, 0.5f, 60, 1.00f, 0.5f, 10, 23, 45);
            config[4] = new PlayerConfig(4, "屁屁", "侦探机制又果决", "PlayerPic/pp", "#F9BEB0", true, "highquality", 433, 0, new int[0], 1.5f, 2, new int[]{202,403}, new int[]{2}, new int[]{10,23}, 0.1f, 0.7f, 0.5f, 60, 0.9f, 0.5f, 10, 22, 55);
            config[5] = new PlayerConfig(5, "八戒", "呆头呆脑四肢发达", "PlayerPic/bajie", "#FFCC99", true, "kingdomfirst", 222, 0, new int[0], 1.5f, 3, new int[]{101}, new int[]{2}, new int[]{14,26,3}, 0.1f, 0.7f, 0.6f, 50, 1.1f, .35f, 11, 24, 40);
            config[6] = new PlayerConfig(6, "艾沙", "勇敢美丽的少女", "PlayerPic/aisha", "#2BD9F9", true, "friendfirst", 332, 0, new int[0], 1.5f, 2, new int[]{503}, new int[]{1}, new int[]{5,15,19}, 0.1f, 0.7f, 0.8f, 55, 0.85f, 0.5f, 11, 24, 60);
            config[7] = new PlayerConfig(7, "大雄", "憧憬勇武 爱逞强自大", "PlayerPic/daxiong", "#FF9900", true, "highquality", 433, 0, new int[0], 1.5f, 2, new int[]{601,602}, new int[]{2}, new int[]{1,14}, 0.1f, 0.5f, 0.3f, 15, 0.6f, 0.2f, 14, 28, 25);
            config[8] = new PlayerConfig(8, "巴爸", "稳重和谐幽默", "PlayerPic/baba", "#FF73FF", true, "friendfirst", 422, 0, new int[0], 1.5f, 3, new int[]{301,402}, new int[]{1}, new int[]{11,21}, 0.3f, 0.85f, 0.6f, 65, 1.05f, .5f, 9, 21, 55);
            config[9] = new PlayerConfig(9, "巴妈", "重情护友聪明憨厚", "PlayerPic/bama", "#333333", true, "friendfirst", 332, 0, new int[0], 1.5f, 3, new int[]{501,402}, new int[]{1}, new int[]{21,32,5}, 0.3f, 0.5f, 0.5f, 45, 0.88f, 0.45f, 12, 25, 50);
            config[10] = new PlayerConfig(10, "朱迪", "爱凑热闹 横冲直撞", "PlayerPic/zhudi", "#FF6600", true, "friendfirst", 433, 0, new int[0], 1.5f, 2, new int[]{203}, new int[]{1}, new int[]{2,9,22}, 0.1f, 0.5f, 0.4f, 30, 0.7f, 0.3f, 13, 27, 45);
            config[11] = new PlayerConfig(11, "光头", "鬼点子多 爱出风头", "PlayerPic/guangtou", "#00CC00", true, "flex", 222, 0, new int[0], 1.5f, 2, new int[]{602}, new int[]{3}, new int[]{3,12,29}, 0.1f, 0.5f, 0.3f, 18, 0.65f, 0.2f, 14, 28, 20);
            config[12] = new PlayerConfig(12, "可霏", "温婉重情 乐善好施", "PlayerPic/kefei", "#0099CC", true, "friendfirst", 422, 0, new int[0], 1.5f, 2, new int[]{502}, new int[]{3}, new int[]{7,15,32}, 0.1f, 0.45f, 0.5f, 40, 0.75f, 0.4f, 12, 26, 55);
            config[13] = new PlayerConfig(13, "绵宝", "乐天派横冲直撞 永远元气满满", "PlayerPic/haianbaobao", "#FFE135", true, "friendfirst", 433, 0, new int[0], 1.5f, 3, new int[]{501,402}, new int[]{1}, new int[]{11,21,32}, 0.1f, 0.8f, 0.5f, 50, 0.8f, .5f, 10, 22, 60);
            config[14] = new PlayerConfig(14, "大星", "呆萌懒散 福大命大", "PlayerPic/paidaxing", "#FF6699", true, "highquality", 332, 0, new int[0], 1.5f, 3, new int[]{601}, new int[]{3}, new int[]{14,1,29}, 0.1f, 0.6f, 0.4f, 30, 0.7f, .35f, 12, 26, 65);
            config[15] = new PlayerConfig(15, "马里", "水管工勇者 踩你一脚", "PlayerPic/mali", "#FF4444", true, "jobfirst", 433, 0, new int[0], 1.5f, 3, new int[]{101,501}, new int[]{1}, new int[]{21,32,11}, 0.1f, 0.8f, 0.5f, 55, 0.8f, .5f, 10, 22, 50);
            config[16] = new PlayerConfig(16, "皮卡", "十万伏特 电光一闪", "PlayerPic/pikaqiu", "#FFCC00", true, "highquality", 332, 0, new int[0], 1.5f, 3, new int[]{302,601}, new int[]{2}, new int[]{11,21,24}, 0.1f, 0.75f, 0.55f, 70, 0.85f, .55f, 10, 22, 65);
            config[17] = new PlayerConfig(17, "光年", "宇宙战警 飞向宇宙", "PlayerPic/basiguangnian", "#7CFC66", true, "kingdomfirst", 433, 0, new int[0], 1.5f, 3, new int[]{302,101}, new int[]{2}, new int[]{21,24,32}, 0.1f, 0.8f, 0.5f, 65, 0.85f, .55f, 10, 22, 60);
            config[18] = new PlayerConfig(18, "黄人", "香蕉军团 叽叽喳喳", "PlayerPic/xiaohuangren", "#FFD400", true, "flex", 433, 0, new int[0], 1.5f, 3, new int[]{501,302}, new int[]{5}, new int[]{11,21,32}, 0.1f, 0.7f, 0.45f, 40, 0.75f, .45f, 12, 26, 45);
            config[102] = new PlayerConfig(102, "黄眉", "法力无边目中无人", "PlayerPic/huangmei", "#5555FF", false, "highquality", 222, 0, new int[]{409004}, 1.5f, 3, new int[]{401}, new int[]{2}, new int[]{10,11}, 0.1f, 0.85f, 0.6f, 90, 1.2f, .85f, 8, 20, 70);
            config[103] = new PlayerConfig(103, "无量", "法力无边和蔼莽撞", "PlayerPic/wuliang", "#FF3333", false, "friendfirst", 422, 0, new int[]{409005}, 1.5f, 3, new int[]{401,302}, new int[]{2}, new int[]{6,27}, 0.1f, 0.9f, 0.6f, 85, 1.15f, 0.9f, 8, 20, 65);
            config[104] = new PlayerConfig(104, "大虎", "聪明军师", "PlayerPic/dahu", "#006633", false, "highquality", 432, 0, new int[]{409003}, 1.5f, 4, new int[]{302,401}, new int[]{2}, new int[]{27,24}, 0.1f, 0.9f, 0.5f, 90, 0.7f, .75f, 8, 20, 70);
            config[105] = new PlayerConfig(105, "魔童", "野性难驯小魔头", "PlayerPic/nezha", "#8C0000", false, "jobfirst", 433, 0, new int[]{409001}, 1.5f, 3, new int[]{102,203}, new int[]{2}, new int[]{13,31,2}, 0.1f, 0.9f, 0.5f, 50, 0.75f, 0.6f, 11, 24, 40);
            config[106] = new PlayerConfig(106, "钱多", "多金老练出手阔少爷", "PlayerPic/qian", "#FFFFFF", false, "kingdomfirst", 322, 0, new int[]{409002}, 1.5f, 4, new int[]{102,402}, new int[]{3}, new int[]{17,24,6}, 0.1f, 0.7f, 0.4f, 80, 0.8f, 0.9f, 8, 20, 78);
            config[107] = new PlayerConfig(107, "福星", "笑口常开 福气缠身（反派三星·福）", "PlayerPic/fu", "#FFCC33", false, "friendfirst", 433, 0, new int[]{409006}, 1.5f, 4, new int[]{501,402}, new int[]{1}, new int[]{11,21,32}, 0.1f, 0.9f, 0.6f, 88, 0.85f, .85f, 8, 20, 85);
            config[108] = new PlayerConfig(108, "禄星", "官运亨通 加官进禄（反派三星·禄）", "PlayerPic/lu", "#33CC66", false, "kingdomfirst", 432, 0, new int[]{409007}, 1.5f, 3, new int[]{401,302}, new int[]{2}, new int[]{10,23,27}, 0.1f, 0.9f, 0.5f, 92, 0.8f, .9f, 8, 20, 75);
            config[109] = new PlayerConfig(109, "寿星", "童颜鹤发 寿与天齐（反派三星·寿）", "PlayerPic/shou", "#FF9966", false, "highquality", 433, 0, new int[]{409008}, 1.5f, 4, new int[]{302,401}, new int[]{3}, new int[]{7,15,19}, 0.1f, 0.85f, 0.6f, 85, 0.75f, .85f, 8, 20, 70);
            config[110] = new PlayerConfig(110, "杨戬", "二郎真君 三眼冷面战神", "PlayerPic/yangjian", "#66CCFF", false, "kingdomfirst", 433, 0, new int[]{409009}, 1.5f, 4, new int[]{601,101}, new int[]{2}, new int[]{13,31,26}, 0.1f, 0.9f, 0.5f, 95, 0.9f, .9f, 8, 20, 60);
            config[200] = new PlayerConfig(200, "旺仔", "元气满满的小吉祥物", "PlayerPic/wang", "#00FF00", false, "flex", 222, 200, new int[0], 0f, 0, new int[0], new int[0], new int[0], 0.1f, 0f, 0f, 0, 0f, 0f, 0, 0, 75);
            config[201] = new PlayerConfig(201, "老张", "稳重和谐幽默", "PlayerPic/ba", "#FF73FF", false, "flex", 222, 201, new int[0], 0f, 0, new int[0], new int[0], new int[0], .1f, 0f, 0f, 0, 0f, 0f, 0, 0, 50);
            config[999] = new PlayerConfig(999, "怪物", "守关无名怪物", "PlayerPic/tower", "#FF0000", false, "flex", 222, 0, new int[0], 0f, 0, new int[0], new int[0], new int[0], 0.1f, 0f, 0f, 0, 0f, 0f, 0, 0, 50);

            RebuildIndex();

        }

        private static void RebuildIndex()
        {
            foreach (var kv in config)
            {
            }
        }

        public static PlayerConfig GetConfig(int id)
        {
            PlayerConfig data;
            if (config.TryGetValue(id, out data))
            {
                return data;
            }
            throw new NullReferenceException(string.Format("配置表PlayerConfig不存在id={0}", id));
        }


        public static bool HasConfig(int id)
        {
            if (config.ContainsKey(id))
            {
                return true;
            }
            return false;
        }

        public static void Assign(int id, PlayerConfig configData)
        {
            config[id] = configData; 
        }

        public static void Add(int id, PlayerConfig configData)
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
