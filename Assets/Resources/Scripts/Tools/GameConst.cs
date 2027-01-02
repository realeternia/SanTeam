/// <summary>
/// 玩法常量：非战斗的通用玩法规则（许愿/好友金币/布阵/等级经验/卡上限/买经验/士兵等级）统一在此维护
/// 战斗相关的技能/Buff Id 与机制数值仍放 CombatConst，AI 策略数值放 AIConst
/// </summary>
public static class GameConst
{
    // ---- 剧本(Scenario) ----
    /// <summary>新游戏的默认剧本Id（1 黄巾起义(180)；老存档为0，英雄池取剧本1+2+3并集）</summary>
    public const int DefaultScenarioId = 1;
    /// <summary>剧本配置缺失时的兜底开始年份</summary>
    public const int DefaultScenarioStartYear = 180;

    // ---- 对局人数 ----
    /// <summary>一局玩家数量（1 名人类 + 15 名 AI）</summary>
    public const int PlayerCount = 16;
    /// <summary>
    /// 顶栏展示组人数上限（= 前台真实战斗组 = 共享商店组）：
    /// 玩家 1、2 固定占位；PVP 回合由全部存活玩家打散后尽量平均分出前台组（前台取多的一半，上限本值），
    /// PVE 回合其余按排名补齐；展示组之外的玩家后台模拟结算
    /// </summary>
    public const int DisplaySlotCount = 8;

    // ---- 玩家池·福禄寿三星 ----
    /// <summary>福禄寿三星整组登场概率（0~1）：命中时三人占满全部高级角色位，同局不再出其他 CanPlay=false 角色</summary>
    public const float TrioBossAppearChance = 0.3f;
    /// <summary>福禄寿三星玩家配置Id（福107/禄108/寿109）：只能整组登场，不参与高级角色的单个随机</summary>
    public static readonly int[] TrioBossPlayerIds = { 107, 108, 109 };

    // ---- 许愿(wish)机制 ----
    /// <summary>每名玩家的许愿槽位数量（对应背包 loveBtn 的 3 个按钮）</summary>
    public const int WishSlotCount = 3;
    /// <summary>各许愿槽位解锁的玩家等级（4/6/8 级，与占卜 3/5/7 级交替解锁）</summary>
    public static readonly int[] WishUnlockLevels = { 4, 6, 8 };
    /// <summary>许愿英雄在商店的出卡权重倍率（正常为1，许愿为3倍）</summary>
    public const int WishHeroWeightMultiplier = 3;

    // ---- 好友·每回合金币(济) ----
    /// <summary>好友·每回合金币技能缩写（技能Id按 Lv 取 SkillConfig 2010091~2010095；Dumb技能，金币在回合发钱时结算，不在战斗内生效）</summary>
    public const string FriendGoldSkillSname = "济";
    /// <summary>好友·每回合金币技能的每人金币数（每名上阵同组英雄+1金）</summary>
    public const int FriendGoldPerMember = 1;
    /// <summary>好友·每回合金币技能的最少上阵人数（1人不成团，默认2人起生效）</summary>
    public const int FriendGoldMinCount = 2;

    // ---- 布阵图(5x5) ----
    // 布阵图坐标(索引 0~24, 行优先)：
    //   行0: 0  1  2  3  4      兵  兵  兵  兵  兵
    //   行1: 5  6  7  8  9      x  H  H  H  x
    //   行2: 10 11 12 13 14     x  H  H  H  x
    //   行3: 15 16 17 18 19     x  H  H  H  x
    //   行4: 20 21 22 23 24     弓  x  弓  x  弓
    /// <summary>布阵图边长(5x5)</summary>
    public const int FormationGridSize = 5;
    /// <summary>布阵图总格数</summary>
    public const int FormationCellCount = FormationGridSize * FormationGridSize; // 25
    /// <summary>近战小兵所在行(布阵图第0行，前排)</summary>
    public const int SoldierMeleeRow = 0;
    /// <summary>远程小兵所在行(布阵图第4行，后排)</summary>
    public const int SoldierRangedRow = 4;
    /// <summary>
    /// 小兵按数量(1~5人)在5列行内摆放的列号(0基，从左到右)：
    /// 1人居中(第3列)；2人占2、4列；3人占1、3、5列；4人占1~4列；5人满列
    /// </summary>
    public static readonly int[][] SoldierColumnsByCount =
    {
        new[] { 2 },
        new[] { 1, 3 },
        new[] { 0, 2, 4 },
        new[] { 0, 1, 2, 3 },
        new[] { 0, 1, 2, 3, 4 },
    };
    /// <summary>英雄自动布阵占用的格(中间3x3区域，最多9格)</summary>
    public static readonly int[] HeroCells = { 6, 7, 8, 11, 12, 13, 16, 17, 18 };
    /// <summary>上阵格加成解锁的额外英雄格（按顺序取用：先中排两侧，再上/下排两侧；不含小兵行与小兵列，避免与小兵占位冲突）</summary>
    public static readonly int[] HeroExtraCells = { 10, 14, 5, 9, 15, 19 };

    // ---- 玩家等级体系（参考金铲铲，节奏放慢一倍） ----
    /// <summary>玩家最高等级（10级后9个上阵格全解锁）</summary>
    public const int PlayerMaxLevel = 10;
    /// <summary>布阵图总格数(5x5)，上阵上限由 PlayerLevelConfig.SlotCount 控制(最多9)</summary>
    public const int PlayerMaxSlot = FormationCellCount;
    /// <summary>战斗获胜获得经验（胜利给3，失败给2）</summary>
    public const int BattleWinExp = 3;
    /// <summary>战斗失败获得经验（失败给2）</summary>
    public const int BattleLoseExp = 2;
    /// <summary>背包英雄卡上限（最多持有15种不同英雄，重复卡计入经验不占位）</summary>
    public const int PlayerMaxHeroCards = 15;
    /// <summary>玩家初始生命值：每轮战斗失败按 GameRoundConfig.DamageCount 扣除，生命≤0 淘汰移出游戏</summary>
    public const int PlayerInitLife = 100;
    /// <summary>玩家排行展示的最近 PvP 战绩场数（1=胜 0=负 -1=无记录）</summary>
    public const int PvpRecentCount = 10;

    // ---- 买经验（金铲铲式：4金币买4经验，1金币=1经验；入口见背包 buyExpBtn / PlayerInfo.BuyExp） ----
    /// <summary>购买经验所需金币</summary>
    public const int ExpBuyGoldCost = 4;
    /// <summary>购买一次获得的经验</summary>
    public const int ExpBuyAmount = 4;

    // ---- 道具使用限制 ----
    /// <summary>经验消耗品(tpexp)可对英雄使用的最高品质（1~3：白/绿/蓝；4紫及以上不可使用）</summary>
    public const int ExpItemMaxHeroQuality = 3;

    // ---- 士兵等级体系 ----
    /// <summary>士兵最高等级(30级，每级成长读 SoldierLevelConfig 表；数量由玩家等级决定)</summary>
    public const int SoldierMaxLevel = 30;
    /// <summary>步兵单位Id（SoldierConfig 500001，享受士兵等级加成）</summary>
    public const int SoldierMeleeId = 500001;
    /// <summary>弓兵单位Id（SoldierConfig 500002，享受士兵等级加成）</summary>
    public const int SoldierRangedId = 500002;
    /// <summary>精锐步兵单位Id（SoldierConfig 500003，占卜强化后的近战士兵）</summary>
    public const int SoldierMeleeEliteId = 500003;
    /// <summary>精锐弓兵单位Id（SoldierConfig 500004，占卜强化后的远程士兵）</summary>
    public const int SoldierRangedEliteId = 500004;

    // ---- 占卜(divination，强化符文)机制 ----
    /// <summary>每名玩家的占卜槽位数量（与背包许愿按钮并排显示）</summary>
    public const int DivinationSlotCount = 3;
    /// <summary>各占卜槽位解锁的玩家等级（3/5/7 级，与许愿 4/6/8 级交替解锁）</summary>
    public static readonly int[] DivinationUnlockLevels = { 3, 5, 7 };
    /// <summary>每次占卜提供的选项数（3选1）</summary>
    public const int DivinationChoiceCount = 3;
    /// <summary>占卜面板刷新一次的金币花费</summary>
    public const int DivinationRefreshCost = 2;
    /// <summary>占卜品质权重基准（银/金/彩，对应幸运值=0 时）</summary>
    public static readonly float[] DivinationBaseQualityWeights = { 80f, 18f, 2f };
    /// <summary>每1点幸运值对品质权重的修正（银/金/彩）：幸运值越高，高品质权重越高</summary>
    public static readonly float[] DivinationLuckQualityShift = { -0.6f, 0.35f, 0.25f };
    /// <summary>玩家默认幸运值（0~100，PlayerConfig.Luck 缺失时兜底）</summary>
    public const int DivinationDefaultLuck = 50;
    /// <summary>英雄最前排中心格（布阵图索引：行1列2）</summary>
    public const int DivinationFrontCenterCell = 7;
    /// <summary>8 种 Q1 基础材料道具Id（占卜随机材料用）</summary>
    public static readonly int[] DivinationBaseMaterials = { 402001, 402002, 402003, 402004, 402005, 402006, 402007, 402008 };
    /// <summary>占卜“每阶段”映射：每 8 回合为一个阶段（阶段起始回合为 1/9/17/...，对应 PVE 打怪回合；描述文案统一写“每次打怪后”）</summary>
    public const int DivinationStageLength = 8;

    // ---- 无字天书高级版（tpexp2） ----
    /// <summary>高级经验消耗品可对英雄使用的品质下限（3：蓝）</summary>
    public const int ExpItemHighMinHeroQuality = 3;
    /// <summary>高级经验消耗品可对英雄使用的品质上限（5：紫金）</summary>
    public const int ExpItemHighMaxHeroQuality = 5;
    /// <summary>高级经验消耗品每本增加的英雄卡经验（与普通无字天书同为+1，仅可作用的品质范围更高）</summary>
    public const int ExpItemHighGain = 1;

    // ---- 礼盒道具（giftbox）机制 ----
    /// <summary>礼盒效果前缀（ItemConfig.Effect 格式：giftbox:&lt;开启等级&gt;:&lt;类型&gt;:&lt;参数...&gt;）</summary>
    public const string GiftBoxEffectPrefix = "giftbox";
    /// <summary>羁绊礼盒候选数量</summary>
    public const int GiftBoxBondChoiceCount = 5;
    /// <summary>礼盒固定随机种子（羁绊礼盒候选 / 英雄开箱 / 奖励开箱随机结果，保证关闭后重开不变）</summary>
    public const int GiftBoxBondSeed = 20261230;
}
