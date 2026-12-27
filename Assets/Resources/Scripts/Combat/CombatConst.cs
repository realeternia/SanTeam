/// <summary>
/// 战斗层跨类共享常量：技能/Buff Id、伤害类型/标签、叠加模式、抗性与通用机制数值。
/// 只被单个类/单个机制使用的常量不要放这里：放实现类的 private const（光环间隔、疲劳参数、调试Id 等）。
/// </summary>
public static class CombatConst
{
    // ---- BuffId ----
    /// <summary>护盾(BuffShield)</summary>
    public const int ShieldBuffId = 300001;
    /// <summary>法术暴击(BuffMagicCrit)：法术技能伤害按概率翻倍</summary>
    public const int MagicCritBuffId = 300020;
    /// <summary>技能暴击(BuffSkillCrit)：技能伤害按施法者暴击率判定暴击（道具「技能暴击」使用）</summary>
    public const int SkillCritBuffId = 301019;
    /// <summary>嘲讽(BuffTaunt，负面效果)：被挂者强制把嘲讽者(BuffTaunt.caster)作为索敌目标，索敌判定见 Chess.FindTarget</summary>
    public const int TauntBuffId = 301010;
    /// <summary>眩晕(BuffNoAction，负面效果，短名"乱")：无法行动；威震(BuffVengefulStance)普攻触发眩晕时使用</summary>
    public const int StunBuffId = 301001;
    /// <summary>陷阵(BuffNoMove，负面效果，短名"停")：无法移动；张昭·筑垒把敌方英雄拖回其己方出生点后用它定身数秒</summary>
    public const int BuffNoMoveId = 301005;
    /// <summary>隐匿(BuffStealth，正面效果，短名"隐")：嘲讽的反效果，敌方索敌(Chess.FindTarget)与单体技能锁定不到；
    /// 甘宁·劫营每次释放给自己挂 5 秒，并切半透明材质</summary>
    public const int StealthBuffId = 300030;
    /// <summary>士兵士气(BuffMorale，正面效果，短名"气")：仅对我方小兵生效，每层提升攻击/护甲，可叠加</summary>
    public const int SoldierMoraleBuffId = 300031;

    // ---- Buff 叠加模式(BuffConfig.StackMode) ----
    /// <summary>1 共存：同 Id 允许多个实例并存，数值各自生效（如减甲、减攻）</summary>
    public const int BuffStackCoexist = 1;
    /// <summary>2 数值融合：保留单个实例，数值合并到同一 Buff（如护盾）</summary>
    public const int BuffStackMerge = 2;
    /// <summary>3 时间延长：保留单个实例与原数值，延长时长并按被控期间第 N 次延长衰减（0.9/0.8/…）</summary>
    public const int BuffStackExtend = 3;
    /// <summary>4 刷新：单实例，时间重置并用新实例顶掉旧实例（数值/施法者/配置全部换新）</summary>
    public const int BuffStackRefresh = 4;
    /// <summary>时间延长模式：每次延长的衰减步长（第1次×0.9、第2次×0.8…）</summary>
    public const float BuffStackExtendDecayStep = 0.1f;
    /// <summary>时间延长模式：单次延长的最低系数</summary>
    public const float BuffStackExtendMinFactor = 0.1f;

    // ---- 士兵士气(相职业·技能组件) ----
    /// <summary>士兵士气每层提供的攻击力</summary>
    public const int SoldierMoraleAtk = 5;
    /// <summary>士兵士气每层提供的护甲</summary>
    public const int SoldierMoraleArmor = 5;
    /// <summary>士兵士气持续时间(秒)：战斗内近似永久</summary>
    public const float SoldierMoraleTime = 999f;
    /// <summary>士兵回蓝单次回复上限（点）：组件只写 Strength2.soldierMpRestore，上限由运行时常量约束</summary>
    public const float SoldierMpRestoreMax = 3f;

    // ---- 技能折射 ----
    /// <summary>折射默认搜索半径（未配置 refractRadius 时使用，0 表示全图）</summary>
    public const float DefaultRefractRadius = 40f;
    /// <summary>折射飞弹默认速度（未配置 refractSpeed 时使用）</summary>
    public const float DefaultRefractMissileSpeed = 20f;

    // ---- 伤害标签(SkillConfig.HurtTag) ----
    /// <summary>AntiShield：绕过护盾直接打血（破盾类技能，BuffShield 判定该标签不吸收）</summary>
    public const string AntiShieldHurtTag = "AntiShield";
    /// <summary>LockChain：连锁(BuffLock)传递的伤害标签，避免锁链伤害二次扩散成循环放大</summary>
    public const string LockChainHurtTag = "LockChain";
    /// <summary>Reflect：反伤(物理/魔法反弹)产生的伤害标签，避免双方反伤互相递归</summary>
    public const string ReflectHurtTag = "Reflect";
    /// <summary>Refract：技能折射追加的伤害标签，派生伤害不再二次折射/回蓝/触发连锁</summary>
    public const string RefractHurtTag = "Refract";

    /// <summary>
    /// 是否派生伤害：连锁(LockChain)/破盾(AntiShield)/反伤(Reflect)/折射(Refract)这类由其他伤害二次派生的伤害。
    /// 派生伤害不得再生出派生伤害（连锁/生命链接/破盾/反伤/折射），否则机制会互相触发形成无限递归
    /// </summary>
    public static bool IsDerivedHurtTag(string hurtTag)
    {
        return hurtTag == LockChainHurtTag || hurtTag == AntiShieldHurtTag || hurtTag == ReflectHurtTag
            || hurtTag == RefractHurtTag;
    }

    // ---- 跳跃链(SkillComDamageJumpChain) ----
    /// <summary>跳跃链每跳衰减系数默认值（Strength2 未配 jumpDecay 时使用）</summary>
    public const float JumpChainDecay = 0.85f;
    /// <summary>跳跃链衰减系数在 Strength2 中的键名（模板默认写 0.85，组件可覆盖为 1/0.7/0.5）</summary>
    public const string JumpChainDecayKey = "jumpDecay";

    // ---- 伤害类型(SkillConfig.DamageType) ----
    /// <summary>0=法术：ap 成长，受魔抗减免</summary>
    public const int DamageTypeMagic = 0;
    /// <summary>1=物理：atk 成长，受护甲减免</summary>
    public const int DamageTypeAttack = 1;
    /// <summary>2=真实：无视抗性，护盾不吸收</summary>
    public const int DamageTypeReal = 2;

    // ---- 技能初始MP ----
    /// <summary>战斗开始时技能MP是否直接拉满（默认关闭；开启则所有技能从满MP开局，关闭则按常规从0开始充能）</summary>
    public static bool FullMpAtBattleBegin = false;

    // ---- 法力获取（金铲铲式：普攻与受击获取，mpRegen 为百分比加成） ----
    /// <summary>每次普攻命中为攻击者提供的基础法力（未计 mpRegen 加成）</summary>
    public const float MpPerAttack = 10f;
    /// <summary>受到伤害时按伤害量获得法力的比例（0.05=每点伤害回 0.05 点法力，护盾吸收部分同样计入）</summary>
    public const float MpPerDamageRate = 0.05f;
    /// <summary>单次受击最多获得的法力（防止一次高伤害直接回满）</summary>
    public const float MpPerDamageCap = 20f;

    // ---- 国家护盾机制(同阵营连线，数值参考金铲铲神盾使羁绊) ----
    /// <summary>同阵营英雄数量档位(2/3/4/5/6，对应国家护盾技能 Lv1~5)</summary>
    public static readonly int[] FactionShieldCounts = { 2, 3, 4, 5, 6 };
    /// <summary>国家护盾技能缩写（技能Id按 Lv 取 SkillConfig 2000001~2000005，护盾=最大生命×Strength2[shield]）</summary>
    public const string FactionShieldSkillSname = "国";

    // ---- 抗性减伤公式（参考金铲铲：实际伤害 = 原伤害 × 100/(100+抗性)） ----
    /// <summary>抗性减伤基准值（减伤% = 抗性/(抗性+基准值)，如50点抗性≈减伤33%）</summary>
    public const float ResistBase = 100f;

    /// <summary>按抗性计算伤害系数（护甲/魔抗通用，抗性越高受到伤害越低）</summary>
    public static float ResistMultiplier(int resist)
    {
        return ResistBase / (ResistBase + resist);
    }

    // ---- 移动避障(转向制：互斥力+短程寻路，不再锁单位格子) ----
    /// <summary>敌方(非目标)单位分离推力权重(0~1，线性衰减，顺滑擦身而过)</summary>
    public const float MoveSeparationForce = 1.0f;
    /// <summary>同阵营单位恒定推力(必须>1才能压住前进意图，防止跟屁股堆叠黏在一起)</summary>
    public const float MoveSeparationAllyForce = 1.4f;
    /// <summary>短程寻路重规划间隔(秒)：目标远距离移动过程中环境变化大，定期重算</summary>
    public const float MoveReplanInterval = 0.5f;
    /// <summary>单位侧向错位权重(拥挤时叠加横向分量打散同向队列；独行时不偏移)</summary>
    public const float MoveLaneBias = 0.4f;
    /// <summary>"叛逃"移动速度保留比例：叛逃期间移动速度乘以本值(0.5=减半)</summary>
    public const float DefectMoveSpeedRate = 0.5f;
    /// <summary>短程寻路最大搜索深度(格)，超过预算取最接近目标的一步继续推进</summary>
    public const int MovePathMaxDepth = 6;

    // ---- 单位间距松弛(位置级硬约束：射程内/被位移后的单位同样互斥，防止堆叠) ----
    /// <summary>英雄实体尺寸(米)：对应 UnitHero 预制体水平缩放10；无头模拟器无预制体缩放时以此为准</summary>
    public const float HeroEntitySize = 10f;
    /// <summary>单位占位半径兜底值(米)：取不到实际模型尺寸时使用</summary>
    public const float DefaultUnitRadius = 3f;
    /// <summary>单位间距余量(米)：最小中心距 = 两单位占位半径之和 + 该余量</summary>
    public const float UnitSpacingPadding = 1.5f;
    /// <summary>单位间距邻居查询半径(米)：需覆盖最大单位直径+余量(英雄直径10米)，供邻居扫描</summary>
    public const float UnitSpacingQueryMeters = 15f;
    /// <summary>单位间距松弛每 tick 单次最大位移(米)：逐步推开，避免瞬移抖动</summary>
    public const float UnitSpacingMaxStep = 0.5f;

    // ---- 技能召唤物(士兵Id) ----
    /// <summary>法术场(501001)：技能场/火攻场/火墙的召唤物载体（类型用 SummonTag 区分，如"火"/"雷"）</summary>
    public const int SoldierMagicField = 501001;
    /// <summary>影子(501002)：分兵/影技能召唤的分身</summary>
    public const int SoldierShadow = 501002;

    // ---- 调试用木桩 ----
    /// <summary>木桩怪(590099)：调试阵容用的固定靶，血量/攻防走 SoldierConfig，刷新时初始生命 90%、同侧按 20 米间距横向散布，不移动也不攻击（见 Chess.isDummy）</summary>
    public const int DummySoldierId = 590099;

    // ---- 卡牌属性成长 ----
    /// <summary>星级系数表（按已升星数 Lv1~Lv5 直接取总值，非复利）：Lv1=×1.0、Lv2=×1.55、Lv3=×2.40、Lv4=×3.35、Lv5=×5.00，作用于 Atk/Ap/Hp。
    /// Lv1~Lv3 维持每星 ×1.55；Lv4 起增量递减（Lv3→Lv4 ×1.40、Lv4→Lv5 ×1.49），压掉原 1.55^4=5.77 的满级膨胀，同时保留满星爽感。
    /// 每 1 金强度 = 系数² ÷ 累计张数，阶梯 1/4/8/13/20 时 Lv1~Lv5 依次为 0.50/0.30/0.36/0.43/0.63</summary>
    public static readonly float[] StarStatFactors = { 1f, 1.55f, 2.4f, 3.35f, 5f };
    /// <summary>品质系数表（按品质 Q1~Q5 直接取总值，非复利）：Q1=×1.0、Q2=×1.31、Q3=×1.51、Q4=×1.65、Q5=×1.76，仅作用于 Atk/Hp。
    /// 同等级下高品质每 1 金强度依次下降 −14%/−11%/−10%/−9%（Q1 归一 = 1.00/0.86/0.76/0.68/0.62）。每 1 金强度 = 系数² ÷ 价格，
    /// 单卡面板乘积 Q5≈Q1 的 3.10 倍；高品质靠上阵格效率、技能机制与羁绊取胜，不靠金币效率</summary>
    public static readonly float[] QualityAttrFactors = { 1f, 1.31f, 1.51f, 1.65f, 1.76f };

    // ---- 英雄专属技能数值修正 ----
    /// <summary>技能伤害品质系数表（按品质 Q1~Q5 直接取总值，非复利）：作用于英雄专属技能 DamageStrength，Q1=×1.5、Q2=×2.4、Q3=×3.3、Q4=×4.5、Q5=×5.7（原表 1/1.6/2.2/3 整体 ×1.5）</summary>
    public static readonly float[] QualitySkillDamageFactors = { 1.5f, 2.4f, 3.3f, 4.5f, 5.7f };
    /// <summary>技能治疗品质系数表（按品质 Q1~Q5 直接取总值，非复利）：作用于英雄专属技能 HealStrength，为伤害系数回调 15%（×0.85），Q1=×1.275、Q2=×2.04、Q3=×2.805、Q4=×3.825、Q5=×4.845，避免治疗量随技能伤害一起膨胀</summary>
    public static readonly float[] QualitySkillHealFactors = { 1.275f, 2.04f, 2.805f, 3.825f, 4.845f };
    /// <summary>Buff 数值品质系数表（按品质 Q1~Q5 直接取总值，非复利）：作用于 BuffConfig.IsQualityBonus=true、键在 BuffAttrDynamic 中且由英雄专属技能（HeroConfig.Skill1）施加的 Buff 数值槽，按施法者英雄品质取，Q1=×1、Q2=×1.25、Q3=×1.5、Q4=×2、Q5=×2.5；BuffAttrConst 与职业/连接/道具技能不参与</summary>
    public static readonly float[] QualityBuffFactors = { 1f, 1.25f, 1.5f, 2f, 2.5f };
    /// <summary>技能MP消耗修正基准：MpCost=本值时系数=1.0，伤害/治疗按 MpCost/本值 等比例放大或缩小（MP消耗越高、释放越慢，单次数值越高）</summary>
    public const float SkillMpStandard = 100f;
    /// <summary>技能MP消耗修正系数下限（MpCost很低时的最小倍率）</summary>
    public const float SkillMpFactorMin = 0.2f;
    /// <summary>技能MP消耗修正系数上限（MpCost很高时的最大倍率）</summary>
    public const float SkillMpFactorMax = 2f;

    // ---- 其他 ----
    /// <summary>近战/远程士兵射程判定阈值</summary>
    public const float MeleeRange = 25f;

    // ---- 好友连锁·特殊 ----
    /// <summary>好友特殊(关联助益)技能起始等级（默认没有该技能=0级，每多一个好友+1级）</summary>
    public const int FriendSpecialBaseLevel = 0;
    /// <summary>代友道具的 ItemConfig.Effect 标记：装备后视为指代羁绊组在场1人，参与人数计算、连线与关联技能授予</summary>
    public const string FriendProxyItemEffect = "friendrep";
}
