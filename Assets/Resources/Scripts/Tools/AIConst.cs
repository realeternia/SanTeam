/// <summary>
/// AI 常量：AI 选牌/评分/买卖/刷新/许愿/锁卡等策略相关数值统一在此维护（调整 AI 强弱优先改这里）
/// </summary>
public static class AIConst
{
    // ---- 许愿(like) ----
    /// <summary>AI 许愿品质5的概率(%)</summary>
    public const int AiWishQuality5Rate = 50;
    /// <summary>AI 许愿品质4的概率(%)，其余情况许愿品质3</summary>
    public const int AiWishQuality4Rate = 40;

    // ---- 卖卡意向 ----
    /// <summary>卖卡意向倍率区间：按"同卡堆总价(单价×张数)÷本家最高总价"归一后线性映射，总价越高越不舍得卖</summary>
    public const float SellValueMultiplierMin = 1f;
    public const float SellValueMultiplierMax = 3f;

    // ---- 淘汰(品质1/2清仓) ----
    /// <summary>淘汰回合的最大偏移量：实际淘汰回合 = 配置基准 ± round((1-smart)×本值)，smart 越高偏移越小</summary>
    public const int EliminateRoundMaxOffset = 5;
    /// <summary>淘汰清仓每回合最多卖出的张数：逐回合渐进剔卡，避免单回合清空导致阵容断档</summary>
    public const int EliminateMaxSellPerRound = 1;

    // ---- 商店刷新 / 金币预算 ----
    /// <summary>"金币充裕"判定阈值：金币 >= 本值视为"钱多"，允许刷新与加大买经验预算（通用规则，不改配置类）</summary>
    public const int RichGoldThreshold = 12;
    /// <summary>买经验的金币预算比例：默认取 Normal，金币充裕("钱多")时取 Rich</summary>
    public const float NormalExpBuyGoldRate = 0.3f;
    public const float RichExpBuyGoldRate = 0.35f;

    // ---- 锁卡 ----
    /// <summary>锁卡门槛：买不起的卡中评分最高的那张，分数达到第二名的该倍数才锁定（品质3/4已在用的上阵卡不受此限制）</summary>
    public const float AiLockScoreRatio = 2f;
    /// <summary>每个商店阶段最多锁定的卡位数（独立买卡商店私有5格）；锁定时长为1回合，下回合结束自动解锁</summary>
    public const int AiLockMaxPerShop = 1;

    // ---- 英雄卡数量上限 ----
    /// <summary>软上限溢出时，非强卡新卡每多囤1张的拒买概率(%)（锁卡判定同样复用该上限配置）</summary>
    public const int AiOverLimitRejectPerCard = 35;

    // ---- 打法风格(PlayerConfig.Strategy 的合法取值) ----
    // 运行时的选牌/刷新/上阵统一走默认口径，各流派差异只在"预设阵容生成"阶段体现
    // （一种打法一个类，见 AI/PresetStrategy*.cs 与 PresetStrategyFactory）
    /// <summary>灵活流（默认）：预设生成只看 Like，配额段内随机</summary>
    public const string StrategyFlex = "flex";
    /// <summary>高品质流：按配额从高品质段往低品质段填充（高段随机+远近搭配，Q2/Q1 段结合 Like 与积累状态）</summary>
    public const string StrategyHighQuality = "highquality";
    /// <summary>好友连线流：先随机一条 LikeFriend 好友组优先，空位用 LikeJob/LikeForce 补</summary>
    public const string StrategyFriendFirst = "friendfirst";
    /// <summary>主公流：本国主公先入名单，本国英雄填到预设数-2，最后两人按职业/好友收益择优</summary>
    public const string StrategyKingdomFirst = "kingdomfirst";
    /// <summary>职业优先流：两个 LikeJob（一近一远）按配额品质段随机填充，空槽先按好友收益补，最后主公+本国收尾</summary>
    public const string StrategyJobFirst = "jobfirst";
    /// <summary>预设远近搭配偏好概率：近战/远程人数差≥2 时，优先补少的一类的概率（highquality/jobfirst 共用）</summary>
    public const float BalancePreferRate = 0.75f;
    /// <summary>清仓例外：品质达到本值（含以上）的卡即使不在预设/主线也保留</summary>
    public const int SellKeepQuality = 4;
    /// <summary>清仓例外：卡等级达到本值（含以上）的卡即使不在预设/主线也保留</summary>
    public const int SellKeepLevel = 3;

    // ---- 羁绊信任倍率 ----
    /// <summary>羁绊信任固定倍率（每档）：friend(2-6)好友连线加成最大、job(0-4)职业次之、force(0-2)强卡/国家护盾加成最小</summary>
    public const float FriendBias = 1.3f;
    public const float JobChainBias = 1.0f;
    public const float ForceBias = 0.6f;
    /// <summary>自发倾向倍率：按"已有阵容"的同职业/好友组/阵营人数加成，恒定生效，
    /// 让 AI 无论 Like 是否覆盖都会顺着已有卡继续成型；数值约为对应 Like 倍率的 1/3</summary>
    public const float SelfJobBias = 0.35f;
    public const float SelfFriendBias = 0.45f;
    public const float SelfForceBias = 0.2f;
    /// <summary>好友"差一人"档收益：仅 1 名同组上阵时给的收益，拉平到接近成团档(0.8)以鼓励补齐第 2 人</summary>
    public const float FriendGainOneShort = 0.7f;
    /// <summary>好友连线好友数量档位(2/3/4/5/6，供好友收益评估取档)</summary>
    public static readonly int[] FriendLineCounts = { 2, 3, 4, 5, 6 };

    // ---- 评分倍率 ----
    /// <summary>品质偏好系数区间：按本回合商店出卡概率线性插值，最高概率品质取上限、最低取下限</summary>
    public const float QualityBiasMax = 2f;
    public const float QualityBiasMin = 0.5f;
    /// <summary>许愿偏好倍率：候选卡是"当前玩家自己许愿(点赞收藏池)的牌"时，拿取意愿乘本倍率</summary>
    public const float WishCardBias = 2f;
    /// <summary>品质4强卡的品质偏好下限：避免低等级阶段 Q4 概率最低被判到 QualityBiasMin 而完全放弃；
    /// 品质面板改次线性后 Q4 每金强度低于低品质，只需保留少量拿取意愿（换格子效率而非金币效率）</summary>
    public const float QualityBias4Floor = 0.8f;
    /// <summary>品质5强卡的品质偏好下限：同上，Q5 的价值在技能机制与上阵格效率，不再按旧曲线给高倍率</summary>
    public const float QualityBias5Floor = 0.9f;
    /// <summary>升星导向信任倍率：重复卡按"距下一星卡数"（越近越高）加权，把资源集中到核心卡升星（阵容价值=价格×星级，升星是乘法收益）</summary>
    public const float StarUpBias = 1.0f;
    /// <summary>升星导向中"预备席卡"的权重系数（上阵主力=1.0，预备席=本值；上阵卡的星级才直接计入阵容价值）</summary>
    public const float StarUpBenchFactor = 0.4f;
    /// <summary>热门卡线性惩罚：每多一名存活对手持有该卡，评分折损 = 本值 × PlayerConfig.OwnTooMuchCardRate（该值越大越回避热门卡）</summary>
    public const float HotCardPenaltyPerPlayer = 0.12f;
    /// <summary>热门卡惩罚下限：无论多少对手持有，评分最多折损到本值，避免热门核心卡被整体挤出候选池</summary>
    public const float HotCardPenaltyFloor = 0.55f;
    /// <summary>预设阵容·上阵加权：名单内的卡强制优先上阵</summary>
    public const float PresetLineupWeight = 9f;
    /// <summary>预设阵容卡评分倍率：名单内的卡（含重复买来升星）在买卡评分里乘本值，商店出现时优先拿走</summary>
    public const float PresetCardBias = 10f;
    /// <summary>预设保位折扣：预设卡还没拿齐、且当前有空卡种类位时，非预设的新英雄卡评分乘本值，把空位留给预设卡</summary>
    public const float PresetSlotReserveDiscount = 0.3f;
}
