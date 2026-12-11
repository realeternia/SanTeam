using System;
using System.Collections;
using System.Collections.Generic;
using CommonConfig;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class Chess : MonoBehaviour
{
    public int id;
    public int playerId;

    public int maxHp = 100;  // 最大生命值
    private Canvas canvas;
    private ChessHUD hud;
    public int side;
    /// <summary>表现层是否可见：由WorldManager按玩家战斗是否在镜头内下发；false时跳过动画/音效等纯表现逻辑（战斗逻辑照常）</summary>
    public bool presentationVisible = true;
    public bool isHero;
    public int heroId;
    /// <summary>英雄技能专有色（HeroConfig.EffectColor；alpha=0 表示未配置，不染色）</summary>
    public Color heroEffectColor;
    public string chessName = "0";
    public int pos;
    /// <summary>战斗初始(出生)位置，Init 时记录；"叛逃"后退的参考点</summary>
    public Vector3 spawnPosition;
    public bool sneakSwapped; // 偷袭交换标记：每个敌方英雄整场只可能被交换一次（战斗内Chess实例每次新建，天然按场重置）


    // 目标单位
    public Chess targetChess;
    // 移动速度
    public float moveSpeed = 5f;
    public float attackRange = 10f;
    public int ap;      // 法术强度（原智力）
    public int atk;     // 攻击（原统王；无双强度已并入此值）
    public int level = 1;
    public bool isShadow;
    public bool isFakeHero;
    /// <summary>木桩标记：调试阵容用的固定靶，不移动、不攻击、不被强制位移</summary>
    public bool isDummy;
    public float dodgeRate; //闪避
    public float missRate; //命中率下降（普攻落空概率，0.75=75%落空）
    public float critRate; //暴击
    public float critDamageMulti = 0.8f; //暴击伤害倍率
    public float healRate; //治疗强化系数（0.1=治疗效果+10%）
    public float healedRate; //受治疗系数（可为负，-0.1=受到的治疗-10%，减疗）
    public float auroEffectRate = 1f; //光环效果加成系数（1=无加成，鼓等光环效果值乘算）


    public int lastDamagedPlayerId = -1;
    /// <summary>最近一次实际受到伤害的时间(Time.time，无受伤为负无穷)，供"最近受伤"判定</summary>
    public float lastDamagedTime = float.NegativeInfinity;
    /// <summary>最近一次伤害来源的位置快照（受击瞬间记录攻击者位置，供"身前"方向判定；来源已阵亡仍可用）</summary>
    public Vector3 lastDamagedSourcePos;
    // 本伤害事件中受护盾吸收的伤害量（>0 表示部分/全部被盾抵挡，供战斗模拟器区分"盾降低"与"实际受伤")
    public int lastShieldAbsorb;
    // 最近一次实际受到伤害的伤害类型（CombatConst.DamageTypeMagic/Attack/Real），
    // 在伤害结算处统一记录，供飘字等表现层直接读取，避免各技能重复判断（真实伤害=紫字）
    public int lastDamageType;
    // 伤害结算事件：attacker, victim, damage, skillId(0=普攻)。供战斗模拟器精确捕获每次伤害（飘字/日志），避免逐帧血量差分漏记
    public static event System.Action<Chess, Chess, int, int> OnDamageDealt;
    // 治疗结算事件：healer, target, effectiveHeal(不超过目标生命缺口的有效治疗量)。仅真实治疗(isHeal=true)触发，供战斗模拟器统计治疗榜
    public static event System.Action<Chess, Chess, int> OnHealDealt;

    private Vector3? moveDest = null;
    // 挤人：后方单位本 tick 传来的前推方向(被推单位处理完即清零；顺序不同最多延后一帧)
    private Vector3 pendingPush;
    // 临时诊断：每个单位只打一条"本单位为什么不动"的日志（定位完删除）
    private bool diagDone;
    // 临时诊断：最近一次步长计算失败原因（定位完删除）
    private string lastStepFail = "";
    // 本 tick 是否已通过寻路移动过(移动单位由移动互斥力控制间距，未移动的走位置级间距松弛，避免重复施加)
    private bool movedThisTick;
    // 上次短程寻路重规划时间(移动目标远距离变化大，定期重算途经点)
    private float moveDestPlanTime = -1f;
    // 单位侧向错位方向(±1，按id奇偶分边)：拥挤时叠加横向分量打散同向队列，独行不偏移
    private float laneBias;
    // 地面基准高度与微调偏移：贴脸单位按id微调y错开(0/0.15/0.3三档)，避免模型重叠z-fighting闪面
    public float baseY;
    public float heightOffset;

    /// <summary>单位实体尺寸(米)：水平占位尺寸，英雄默认10、士兵由 SoldierConfig.EntitySize 决定；用于命中判距与移动重叠</summary>
    public float entitySize = 10f;

    /// <summary>单位占位半径(米)：实体尺寸的一半(英雄10→半径5，小兵5→半径2.5，不足兜底)；供命中判距与单位间距计算</summary>
    public float UnitRadius
    {
        get { return Mathf.Max(CombatConst.DefaultUnitRadius, entitySize * 0.5f); }
    }

    /// <summary>
    /// 普攻/技能命中判定：中心距离 ≤ 射程 + 自身半径 + 目标半径（即"双方 size 各取一半"折算到边到边距离）。
    /// 技能判距统一走这里，避免普攻扩距后近战技能反而打不到。
    /// </summary>
    public bool CheckInAttackRange(Chess target, float range)
    {
        return WorldManager.Instance.CheckInRange(this, target, range);
    }

    /// <summary>
    /// 应用士兵配置的实体尺寸：按「配置值 / 预制体水平缩放」比例缩放 x/z（y 不缩放），
    /// 使不同模型的士兵在世界中的水平占位与配置一致；与预制体原生尺寸一致或未配置(<=0)时不缩放。
    /// </summary>
    private void ApplyEntitySize(float size)
    {
        if (size <= 0f)
            return;
        var s = transform.localScale;
        var native = Mathf.Max(s.x, s.z);
        if (native <= 0f || Mathf.Abs(size - native) < 0.01f)
            return;
        var factor = size / native;
        transform.localScale = new Vector3(s.x * factor, s.y, s.z * factor);
    }

    // 是否正在使用偏移路径
    public int hp = 100;
    public float soldierAtkRate = 1f; // 士兵攻击加成系数（相的职业羁绊：全军士兵攻击+%，ApplyJobLinks 末尾结算时折算进 atk）
    public float soldierHpRate = 1f; // 士兵生命加成系数（相的职业羁绊：全军士兵生命+%，由 JobLinkManager 累加系数后统一结算）
    public int soldierBaseMaxHp; // 士兵初始生命基准快照（Init 末尾记录，JobLinkManager 按此基数统一结算生命系数）

    // 护甲/魔抗：英雄与士兵初始化时从配置赋值
    public int armor;
    public int magicRes;
    public string hitEffect;
    public int missileSpeed = 10;
    public float missileHight;
    public int soldierId;
    /// <summary>召唤物标签（技能召唤时由 SkillConfig.SummonTag 标记，如"火"，用于技能识别场景中的召唤物类型）</summary>
    public string SummonTag;


    // 攻击冷却时间
    public float attackPoint;
    public float attackSpeed; //攻击频率（每秒攻击次数，=攻速值/30；攻速20=1.5秒/次，15=2秒/次）
    public float attackSpeedRate; //攻速比例加成（0.1=+10%，最终攻速=attackSpeed×(1+attackSpeedRate)）
    private float lastAttackTime = 0f;
    private float lastTargetUpdateTime = 0f; // 上次更新目标的时间
    // 邻居/间距查询复用列表：每 tick 调用，避免重复分配
    private readonly List<Chess> nearUnitsBuffer = new List<Chess>();
    // 索敌复用缓冲：FindTarget 每3秒/单位调用，避免生成多个临时 List
    private readonly List<Chess> enemyBuffer = new List<Chess>();
    private readonly List<(Chess chess, float distance)> targetCandidates = new List<(Chess, float)>();
    private readonly List<(Chess chess, float distance)> targetFiltered = new List<(Chess, float)>();
    private readonly List<(Chess chess, float score)> targetScored = new List<(Chess, float)>();

    public HeroInfo heroInfo;

    public List<Skill> skills = new List<Skill>();

    public List<Buff> buffs = new List<Buff>();
    public int noMoveCount = 0;
    public int noActionCount = 0;
    /// <summary>跳跃中标记：技能跳跃/空中位移期间为 true，外部位移(MoveTo)会被忽略，保证跳跃过程完整播完，由 Skill 维护</summary>
    public bool isJumping;
    /// <summary>叛逃状态计数：&gt;0 时不受控制，持续朝初始位置后退(不索敌/不攻击)，由 BuffDefect 维护</summary>
    public int fleeCount = 0;
    /// <summary>混乱状态计数：&gt;0 时索敌改为攻击最近的己方单位，由 BuffChaos 维护</summary>
    public int chaosCount = 0;
    /// <summary>引导状态：当前正在持续施法(引导)的技能Id，0=未施法。&gt;0 时该单位无法移动/普攻，且会被晕眩/死亡打断</summary>
    public int castingSkillId = 0;
    // 当前引导协程引用（供 BreakCasting 停止）
    private Coroutine castingCoroutine = null;

    public Renderer rend;
    public Material material;
    public Material materialEffect; // 「切材质」效果实例（如冰冻 Buff），移除时销毁并还原 material
    public Renderer rendFlag;
    public Material materialFlag;    
    private Coroutine colorEffectCoroutine; // 协程引用，用于追踪颜色效果协程

    private bool dieAfterLifeTime;
    private float lifeTime;

    private float secondTimer; //每秒事件计时，满1s触发一次OnSecond
    public float hpRegen; //生命回复/秒（正=回复，负=扣减；来源：属性羁绊或复原/药仙技能加成，OnSecond事件结算）
    public float mpRegen; //法力获取加成（百分比，0=无加成；普攻/受击获得法力时 ×(1+mpRegen/100)，可为负）

    // Start is called before the first frame update
    void Start()
    {
        // 创建HUD
        CreateHUD();
    }

    public void Init(int pid, int posId, Color c)
    {
        playerId = pid;
        pos = posId;
        if (isHero)
        {
            // 英雄实体尺寸固定为预制体 UnitHero 的水平缩放(10)；无头模拟器没有预制体缩放也能取到同一口径
            entitySize = CombatConst.HeroEntitySize;
        }
        else
        {
            // 士兵实体尺寸：配置值与本模型预制体水平缩放不一致时按比例缩放 x/z（高度 y 保持不变）
            ApplyEntitySize(SoldierConfig.GetConfig(soldierId).EntitySize);
            entitySize = Mathf.Max(transform.localScale.x, transform.localScale.z);
        }
        // 侧向错位方向按id奇偶分边，避免同向部队整齐排队成一条线
        laneBias = id % 2 == 0 ? 1f : -1f;
        // 记录地面基准高度并微调y错开：贴脸单位高度差0.15m三档，避免模型重叠z-fighting闪面
        baseY = transform.position.y;
        heightOffset = (id % 10) * 0.0015f;
        var initPos = transform.position;
        initPos.y = baseY + heightOffset;
        transform.position = initPos;
        spawnPosition = initPos;
        // 创建材质实例
        material = new Material(rend.sharedMaterial);
        if (!string.IsNullOrEmpty(chessName))
        {
            if (chessName.StartsWith("Textures/"))
                material.mainTexture = Resources.Load<Texture>(chessName);
            else if (chessName.StartsWith("PlayerPic") || chessName.StartsWith("MonsterPic"))
                material.mainTexture = Resources.Load<Texture>("Textures/" + chessName);
            else
                material.mainTexture = Resources.Load<Texture>("Textures/Skins/" + chessName);
        }
        material.SetColor("_OutlineColor", c);

        var hasSKill = false;

        if (isHero)
        {
            GameLog.Debug("Init Hero" + heroId);

            var heroCfg = HeroConfig.GetConfig(heroId);
            var jobCfg = ConfigManager.GetJobConfig(heroCfg.Job);
            var jobSkillSname = jobCfg != null ? jobCfg.NameS : "";
            // 英雄技能专有色：仅配置了 EffectColor 的英雄（品质>=4）在释放个人技能时染色
            if (EffectTintColor.TryParseHex(heroCfg.EffectColor, out var heroColor))
                heroEffectColor = heroColor;
            var playerInfo = GameManager.Instance.GetPlayer(playerId);
            // 当前个人专属技能（玩家可切换；AI/无记录回退 Skill1）
            string personalSkillSname = ConfigManager.GetHeroSkillSname(heroCfg, playerInfo);
            // 初始化技能：默认取1级行创建，随后按来源修正等级——
            // 个人技能(Skill1)等级 = 卡片等级（即单位等级 level，正常对局与调试阵容同源）；兵种技能为占位技能(Dumb)，职业被动加成由 JobLinkManager 按同职业英雄数直接施加；
            // 好友特殊技能由 FriendLineManager 按在场好友数计算。
            foreach (var skillCfg in ConfigManager.GetHeroSkillConfigs(heroCfg, playerInfo))
            {
                var skill = SkillManager.CreateSkill(skillCfg.Id, this);
                if (skillCfg.Sname != jobSkillSname)
                    skill.SetLevel(level);
                // 个人技能继承英雄专有色，并按当前英雄（非技能原拥有者）的品质/法术倍率烘焙独立配置：
                // 换技能后数值随当前英雄走，多个英雄同时使用同一技能行也互不影响
                if (skillCfg.Sname == personalSkillSname)
                {
                    skill.skillCfg = HeroScenario.BuildHeroSkillConfig(heroCfg.Id, skill.skillCfg);
                    skill.effectTint = heroEffectColor;
                }
                skills.Add(skill);
            }

            // 棋子上叠加的第二个纹理用职业图标（取该职业对应技能的 Icon，资源在 Textures/SkillPic/）
            var jobSkillCfg = ConfigManager.GetSkillConfig(jobSkillSname);
            if (jobSkillCfg != null && !string.IsNullOrEmpty(jobSkillCfg.Icon))
            {
                material.SetTexture("_SecondTex", Resources.Load<Texture>("Textures/SkillPic/" + jobSkillCfg.Icon));
                hasSKill = true;
            }

            materialFlag = new Material(rendFlag.sharedMaterial);
            materialFlag.mainTexture = Resources.Load<Texture>(playerInfo.imgPath);
            rendFlag.material = materialFlag;
            GameLog.Debug("Init Hero done " + heroId);
        }
        else
        {
            // 士兵/召唤物技能：SoldierConfig.Skill 填技能缩写（Sname，与英雄 Skill1 同口径），
            // 按单位等级取对应等级行（如喷火兽lv2 → 喷火 Lv2；无该等级行时回退默认行）。
            var soldierCfg = SoldierConfig.GetConfig(soldierId);
            if (soldierCfg != null && !string.IsNullOrEmpty(soldierCfg.Skill))
            {
                var soldierSkillLv = Mathf.Max(1, soldierCfg.Lv);
                var soldierSkillCfg = ConfigManager.GetSkillConfig(soldierCfg.Skill, soldierSkillLv)
                    ?? ConfigManager.GetSkillConfig(soldierCfg.Skill);
                if (soldierSkillCfg != null)
                    skills.Add(SkillManager.CreateSkill(soldierSkillCfg.Id, this));
                else
                    GameLog.Error($"Chess.Init: 士兵[{soldierCfg.Name}]配置的技能[{soldierCfg.Skill}]不存在（Lv={soldierSkillLv}）");
            }
        }

        if (!hasSKill)
            material.SetFloat("_SecondTexSize", 0.1f);
        rend.material = material; // 这会为这个渲染器创建一个独立的材质实例

        if (!isHero)
        {
            var soldierCfg = SoldierConfig.GetConfig(soldierId);
            // playerId=999为PVE怪物(虚拟玩家，无PlayerInfo实体)，不享受任何玩家加成
            var playerInfo = (playerId >= 0 && playerId < GameManager.Instance.players.Length) ? GameManager.Instance.GetPlayer(playerId) : null;
            if (playerInfo != null)
            {
                maxHp += playerInfo.GetItemPAttr("shp") + playerInfo.GetSoldierHpAdd(soldierCfg);
                atk += playerInfo.GetSoldierAtkAdd(soldierCfg);
                // 旗帜(Banner)：非英雄单位（如召唤的影分身）也需按所属玩家头像着色，避免沿用预制体默认贴图
                if (rendFlag != null && rendFlag.sharedMaterial != null)
                {
                    materialFlag = new Material(rendFlag.sharedMaterial);
                    materialFlag.mainTexture = Resources.Load<Texture>(playerInfo.imgPath);
                    rendFlag.material = materialFlag;
                }
            }
        }
        // 记录士兵初始生命基准：职业生命系数结算始终以它为基数（士兵无其他生命来源，此值即为战斗前最终生命）
        soldierBaseMaxHp = maxHp;
        hp = maxHp;
        if (heroInfo != null) // 英雄
            heroInfo.SetHpRate(hp, maxHp);
        
        attackPoint = SysRandom.Range(0f, 1f); // 随机获得初始气力
        // attackSpeed 已在 SpawnUnitsForRegion/SpawnHerosForRegion 中按配置设置（攻速值/30），此处不能覆盖
    }

    // 创建血条HUD
    private void CreateHUD()
    {
        // 影分身等隐藏单位不显示血条
        if (isShadow)
            return;

        // 查找或创建Canvas
        canvas = FindObjectOfType<Canvas>();

        // 加载Hud预制体
        GameObject hudPrefab = Resources.Load<GameObject>(isHero || isFakeHero ? "Prefabs/Hud" : "Prefabs/HudSmall");

        // 实例化HUD对象
        GameObject hudObj = Instantiate(hudPrefab, WorldManager.Instance.HudNode.transform);
        hudObj.name = "ChessHUD";

        // 获取ChessHUD组件
        hud = hudObj.GetComponent<ChessHUD>();
        if (hud == null)
        {
            GameLog.Error("ChessHUD component not found on Hud.prefab");
            return;
        }

        // 设置属性
        hud.chessUnit = this;
        //  hud.canvas = canvas;

        // 初始化血条显示
        hud.UpdateHealthDisplay();

    }


    public void LogicUpdate(float deltaTime)
    {
        if (hp <= 0)
            return;

        // 技能持续逻辑（光环计时/MP 消耗等）
        SkillManager.Tick(this, deltaTime);

        // 过期按实例移除：共存模式下同 Id 可能有多个实例（倒序删除，避免每 tick 生成临时列表）
        for (int i = buffs.Count - 1; i >= 0; i--)
        {
            if (i >= buffs.Count)
                continue;
            var buff = buffs[i];
            if (buff != null && Time.time > buff.endTime)
                BuffManager.RemoveBuff(this, buff);
        }

        // 每秒计时，满1s触发一次OnSecond事件（回复/充能等按秒结算的逻辑统一在该事件处理）
        secondTimer += deltaTime;
        while (secondTimer >= 1)
        {
            secondTimer -= 1;
            OnSecond();
        }

        MoveAndFight(deltaTime);

        // 挤人：被后方单位顶着时，前方有空隙就慢慢往前挤让位
        ApplyPush();

        // 单位间距松弛：射程内/引导/眩晕等已停止移动的单位同样执行，防止围拢堆叠、位移后叠点
        // (本 tick 已移动的单位普通贴边接触由移动步长限制接管，这里只校正瞬移/位移造成的重度叠点)
        ResolveUnitSpacing(movedThisTick ? 1f : 0f);

        // 兜底落地：移动/间距只改 x/z，y 一旦被写成空中高度就不会自动回落，此处每 tick 校正一次
        EnsureOnGround();

        if (dieAfterLifeTime)
        {
            lifeTime -= deltaTime;
            if (lifeTime <= 0)
            {
                Ondying();
            }
        }
    }

    // 每秒事件：hpRegen 等按秒结算的逻辑统一在此处理
    private void OnSecond()
    {
        // 战斗已结束的一方（自身无存活敌方）冻结：不再回血
        var world = WorldManager.Instance;
        if (world != null && world.IsSideBattleOver(side))
            return;

        if (hpRegen != 0)
        {
            // 生命回复属性：正=回复，负=扣减（可为负=持续扣减）
            hp = (int)Mathf.Clamp(hp + hpRegen, 0, maxHp);
            OnHpChanged();
            if (hp <= 0)
                Ondying();
        }
    }

    /// <summary>法力获取加成倍率：1 + mpRegen/100（mpRegen 为百分比属性，最低 0 倍）</summary>
    public float MpGainMultiplier
    {
        get { return Mathf.Max(0f, 1f + mpRegen / 100f); }
    }

    /// <summary>
    /// 法力获取统一入口（金铲铲式）：基础获取量 × mpRegen 百分比加成后，施加到自身所有 MpCost>0 的技能。
    /// 普攻命中、受到伤害等来源都走这里；MpCost<=0 的技能不受影响。
    /// </summary>
    public void GainMp(float baseGain)
    {
        if (baseGain <= 0f)
            return;
        var gain = baseGain * MpGainMultiplier;
        if (gain <= 0f)
            return;
        foreach (var skill in skills)
            skill.AddMp(gain);
    }


    void Update()
    {

    }

    public void CheckInitAttr(PlayerInfo player, int lv)
    {
        level = lv;

        var heroConfig = HeroConfig.GetConfig(heroId);
        var attr = HeroSelectionTool.GetCardAttr(player, heroId, lv);

        maxHp = attr.Hp;
        // 次级面板（移速/射程/攻速/护甲/魔抗）已由 PostModify 写回为 职业基准×(1+修正%/100)
        // 消耗品加成（attrAddons，如移速）叠加
        moveSpeed = heroConfig.MoveSpeed + attr.MoveSpeed;
        attackRange = heroConfig.Range;
        attackSpeed = heroConfig.AtkSpeed / 30f; // 攻速值→每秒攻击次数（30=1次/秒；攻速20=1.5秒/次，15=2秒/次）
        ap = attr.Ap;
        atk = attr.Atk;
        // 次级面板基础值同样由 PostModify 写回职业基准，再叠加消耗品加成（PlayerInfo.attrAddons，如万民书 armor+1/magicres+1）；
        // 装备加成在下方继续累加
        armor = heroConfig.Armor + attr.Armor;
        magicRes = heroConfig.MagicRes + attr.MagicRes;
        // 生命回复由 PostModify 写回职业基准（OnSecond 中按秒结算）；法力获取加成（%）为职业基准 + 修正，
        // 仅在普攻/受击获取法力时作为百分比倍率；消耗品/装备加成在此累加
        hpRegen = heroConfig.HpRegen + attr.HpRegen;
        mpRegen = heroConfig.MpRegen + attr.MpRegen;
        attackSpeedRate = attr.AttackSpeedRate;
        critRate = attr.CritRate;

        // 装备升级机制已移除：装备属性固定，不再按持有数量计算等级；最多3件装备属性累加
        var equipIds = player != null ? player.GetItemIdsOnHero(heroId) : new List<int>();
        if (player != null)
        {
            foreach (var equipId in equipIds)
            {
                if (equipId == 0)
                    continue;
                var equipAttr = HeroSelectionTool.GetCardAttr(player, equipId, 1);

                ap += equipAttr.Ap;
                atk += equipAttr.Atk;
                maxHp += equipAttr.Hp;
                // 金铲铲式基础组件扩展属性：护甲/魔抗/攻速/暴击/回蓝
                armor += equipAttr.Armor;
                magicRes += equipAttr.MagicRes;
                attackSpeedRate += equipAttr.AttackSpeedRate;
                critRate += equipAttr.CritRate;
                mpRegen += equipAttr.MpRegen;
                moveSpeed += equipAttr.MoveSpeed;

                // 装备技能：ItemConfig.SkillId 按 sname 引用（空=无），此处为该英雄卡添加对应技能（固定1级）
                var equipCfg = ItemConfig.GetConfig(equipId);
                if (equipCfg != null && !string.IsNullOrEmpty(equipCfg.SkillId))
                {
                    var equipSkillCfg = ConfigManager.GetSkillConfig(equipCfg.SkillId, 1) ?? ConfigManager.GetSkillConfig(equipCfg.SkillId);
                    if (equipSkillCfg != null)
                        AddSkill(equipSkillCfg.Id, equipSkillCfg.Id, 1);
                    else
                        GameLog.Warn($"装备所属技能未配置：itemId={equipId} SkillId={equipCfg.SkillId}");
                }
            }
        }

        hp = maxHp;

        if (heroInfo != null)
            heroInfo.SetAttr(ap, atk);
    }

    // 刷新英雄属性显示(连线加成在战斗开始时应用后调用)
    public void RefreshHeroAttr()
    {
        if (heroInfo != null)
            heroInfo.SetAttr(ap, atk);
    }

    public void UpdateAttr(int ap, int atk)
    {
        if (ap > 0)
            this.ap = ap;
        if (atk > 0)
            this.atk = atk;
        if (heroInfo != null)
            heroInfo.SetAttr(this.ap, this.atk);
    }

    public void LockTarget(Chess target1)
    {
        targetChess = target1;
        lastTargetUpdateTime = Time.time;
    }

    // 寻找side不等于自己的单位
    public void FindTarget()
    {
        if (attackRange == 0)
            return;

        // 混乱：索敌改为最近的己方单位（攻击自己人）
        if (chaosCount > 0)
        {
            FindChaosTarget();
            return;
        }

        // 嘲讽：身上挂着嘲讽 Buff(BuffTaunt) 时强制把嘲讽者(BuffTaunt.caster)作为目标；
        // 嘲讽者已阵亡/已离场则忽略该嘲讽，回落到常规索敌（Buff 由技能 BuffId="嘲" 命中时施加）；
        // 嘲讽者带隐匿(BuffStealth)时同样忽略（隐匿是嘲讽的反效果，无法被锁定）
        var tauntBuff = GetBuff(CombatConst.TauntBuffId);
        if (tauntBuff != null && tauntBuff.caster != null && tauntBuff.caster.hp > 0
            && !tauntBuff.caster.HasBuff(CombatConst.StealthBuffId))
        {
            targetChess = tauntBuff.caster;
            return;
        }

        // 获取所有敌方单位：range传0表示全地图索敌（单位必须知道远处敌人的位置才能向其推进，近战单位射程近不能因此失去索敌能力）
        WorldManager.Instance.GetEnemyInRange(transform.position, 0, side, enemyBuffer);

        // 收集所有有效目标及其距离（复用缓冲，避免每3秒生成临时 List）
        targetCandidates.Clear();
        foreach (Chess chess in enemyBuffer)
        {
            if (chess == this || chess == null)
                continue;
            // 隐匿：身上挂着隐匿 Buff 的敌方单位无法被锁定（嘲讽的反效果），直接跳过
            if (chess.HasBuff(CombatConst.StealthBuffId))
                continue;
            float distance = WorldManager.Instance.GetRange(transform.position, chess.transform.position);
            targetCandidates.Add((chess, distance));
        }

        // 组队模式（两大阵营）：优先锁定与自己号位配对的 1v1 对手（1↔2、3↔4、5↔6、7↔8），
        // 配对对手全部阵亡/隐匿后再回落到其他号位的敌人
        if (WorldManager.Instance.MapRule == 1)
        {
            bool hasPaired = false;
            for (int i = 0; i < targetCandidates.Count; i++)
            {
                if ((targetCandidates[i].chess.side + 1) / 2 == (side + 1) / 2)
                {
                    hasPaired = true;
                    break;
                }
            }
            if (hasPaired)
            {
                int write = 0;
                for (int i = 0; i < targetCandidates.Count; i++)
                {
                    var candidate = targetCandidates[i];
                    if ((candidate.chess.side + 1) / 2 == (side + 1) / 2)
                        targetCandidates[write++] = candidate;
                }
                targetCandidates.RemoveRange(write, targetCandidates.Count - write);
            }
        }

        // 如果没有有效目标，直接返回
        if (targetCandidates.Count == 0)
        {
            targetChess = null;
            return;
        }

        // 按距离排序
        targetCandidates.Sort((a, b) => a.distance.CompareTo(b.distance));

        // 获取最近单位的距离
        float nearestDistance = targetCandidates[0].distance;
        // 判定"射程内"同样叠加双方占位半径，与 CheckInAttackRange 的命中口径保持一致
        float nearestReach = attackRange + UnitRadius + targetCandidates[0].chess.UnitRadius;

        targetFiltered.Clear();
        if (nearestDistance <= nearestReach)
        {
            // 有射程内的，就继续找一个射程内的
            float reach = attackRange + UnitRadius;
            for (int i = 0; i < targetCandidates.Count; i++)
            {
                var candidate = targetCandidates[i];
                if (candidate.distance <= reach + candidate.chess.UnitRadius)
                    targetFiltered.Add(candidate);
            }
        }
        else
        {
            float limit = nearestDistance + 10f;
            for (int i = 0; i < targetCandidates.Count; i++)
            {
                var candidate = targetCandidates[i];
                if (candidate.distance <= limit)
                    targetFiltered.Add(candidate);
            }
        }

        // 如果筛选后不足3个，则取全部；只对前3个打分
        int takeCount = Mathf.Min(3, targetFiltered.Count);
        targetScored.Clear();
        for (int i = 0; i < takeCount; i++)
        {
            var candidate = targetFiltered[i];
            targetScored.Add((candidate.chess, CalculateTargetScore(candidate.chess)));
        }

        // 按分数降序排序
        targetScored.Sort((a, b) => b.score.CompareTo(a.score));

        // 选择分数最高的作为目标
        targetChess = targetScored[0].chess;
    }

    // 混乱：在己方存活单位中选最近的作为攻击目标
    private void FindChaosTarget()
    {
        WorldManager.Instance.GetUnitsInRangeAll(transform.position, 0, side, nearUnitsBuffer);
        var allUnits = nearUnitsBuffer;
        Chess nearest = null;
        float nearestDist = float.MaxValue;
        foreach (var other in allUnits)
        {
            if (other == null || other == this || other.hp <= 0 || other.side != side)
                continue;
            float d = WorldManager.Instance.GetRange(transform.position, other.transform.position);
            if (d < nearestDist)
            {
                nearestDist = d;
                nearest = other;
            }
        }
        targetChess = nearest;
    }

    // 计算目标分数
    private float CalculateTargetScore(Chess target)
    {
        float score = target.isHero ? 10 : 30;

        // 生命值权重（生命值越低分数越高）
        var targetHpRate = (float)target.hp / target.maxHp;
        if (targetHpRate < 0.5f)
            score += (0.5f - targetHpRate) * 100f + 10;

        return score;
    }

    private void MoveAndFight(float deltaTime)
    {
        movedThisTick = false;

        // 眩晕(noActionCount>0)或引导中(castingSkillId>0)都无法移动/普攻
        if (noActionCount > 0 || castingSkillId > 0)
        {
            DiagOnce("眩晕/引导");
            return;
        }

        // 空中位移（跳跃/俯冲）期间位置由技能协程接管，屏蔽寻路、普攻与叛逃回退
        if (isJumping)
        {
            DiagOnce("空中位移");
            return;
        }

        // 木桩：调试用固定靶，不索敌、不移动也不攻击
        if (isDummy)
        {
            DiagOnce("木桩");
            return;
        }

        // 叛逃：不受控制，持续朝初始位置后退（不索敌/不攻击）
        if (fleeCount > 0)
        {
            DiagOnce("叛逃后退");
            MoveBackToSpawn();
            return;
        }

        // 每3秒重新寻找目标
        if (Time.time - lastTargetUpdateTime >= 3f)
        {
            FindTarget();
            lastTargetUpdateTime = Time.time;
        }

        // 检查目标是否存在（目标阵亡或进入隐匿后需立即重新索敌，避免继续锁定无法被选中的单位）
        if (targetChess == null || targetChess.hp <= 0 || targetChess.HasBuff(CombatConst.StealthBuffId))
        {
            // 如果没有目标，尝试寻找新目标
            FindTarget();

            if (targetChess == null)
            {
                DiagOnce("无目标(索敌为空)");
                return;
            }
        }

        // 检查是否有辅助技能
        if (SkillManager.CheckAidSkill(this))
        {
            DiagOnce("辅助技能接管");
            return;
        }

        // 检查目标是否在攻击范围内（射程 + 双方占位半径，见 CheckInAttackRange）
        if (CheckInAttackRange(targetChess, attackRange))
        {
            attackPoint += deltaTime * attackSpeed * (1 + attackSpeedRate);
            // 检查攻击冷却（攻击频率累积满1次即可出手，attackSpeed=攻速值/30，attackSpeedRate为乘法比例加成）
            if (attackPoint >= 1f)
            {
                // 普攻统一播放 sway 动画（近战出手与远程发射导弹时各播一次）
                PlayerAnim("sway");
                attackPoint = 0;
                SkillManager.AimTarget(this, targetChess);
                if (attackRange >= 20)
                {
                    WorldManager.Instance.CreateAttackMissile(this, targetChess, hitEffect);
                }
                else
                {
                    Attack(targetChess, hitEffect); // 普通攻击

                }
            }
            lastAttackTime = Time.time;
            DiagOnce("已在射程内普攻");
            return;
        }

        if (noMoveCount > 0 || moveSpeed == 0)
        {
            DiagOnce("强制位移/移速为0");
            return;
        }

        // 短程寻路重规划：无目的地/到达途经点/定期重算，绕墙取下一格
        float now = Time.time;
        if (moveDest == null
            || now - moveDestPlanTime >= CombatConst.MoveReplanInterval
            || WorldManager.Instance.GetRange(transform.position, moveDest.Value) <= moveSpeed * 0.1f)
        {
            ReplanMoveDest();
        }

        if (moveDest != null)
        {
            // 基础移动方向：朝向途经点(直线通畅时途经点即目标位置)
            Vector3 moveDir = moveDest.Value - transform.position;
            moveDir.y = 0;
            float dist = moveDir.magnitude;
            if (dist < 0.01f)
            {
                DiagOnce("已到途经点");
                return;
            }
            moveDir /= dist;

            // 互斥力：与周围过近的单位互相推开(目标除外)，防止贴脸黏住、顺势绕人
            float step = moveSpeed * 0.05f;
            Vector3 separation = GetSeparationPush();
            if (separation.sqrMagnitude > 0.0001f)
            {
                // 只保留侧向分量：去掉与前进方向相反的推力，否则被前方单位顶住时会被反复推回
                float backward = Vector3.Dot(separation, moveDir);
                if (backward < 0f)
                    separation -= moveDir * backward;
                if (separation.sqrMagnitude > 0.0001f)
                    moveDir = (moveDir + separation).normalized;
            }

            // 侧向错位：拥挤(存在互斥力)时叠加横向分量，打散同向队列；独行时不偏移
            Vector3 lateral = Vector3.Cross(Vector3.up, moveDir) * laneBias
                * CombatConst.MoveLaneBias * Mathf.Min(separation.magnitude, 1f);
            moveDir = (moveDir + lateral).normalized;

            // 直行→左右包抄→挤人：直行被单位/墙挡住时先尝试从两侧绕(不往后方绕，太远)，
            // 两侧都走不通才原地停住，并请正前方挡路的同阵营单位往前挤让位
            Vector3 sideDir = Vector3.Cross(Vector3.up, moveDir) * laneBias;
            if (TryGetStepDelta(moveDir * step, step * 0.3f, false, out var delta, out Chess blocker)
                || TryGetStepDelta((moveDir + sideDir).normalized * step, step * 0.3f, false, out delta, out _)
                || TryGetStepDelta((moveDir - sideDir).normalized * step, step * 0.3f, false, out delta, out _))
            {
                DiagOnce($"移动成功 delta={delta} moveDir={moveDir} step={step}");
                transform.position += delta;
                movedThisTick = true;
                return;
            }

            // 前后左右都被堵死：向正前方同阵营单位传递挤推(由它自行判断前方是否有空隙，有空隙才慢慢前移)
            DiagOnce($"三方向全堵 blocker={ (blocker != null ? blocker.name : "null" ) } moveDir={moveDir} step={step} fail={lastStepFail}");
            if (blocker != null && blocker.side == side)
                blocker.RequestPush(moveDir);
        }
    }

    // 临时诊断：每个单位只记录第一条决策日志，用于定位"原地不动"卡在哪个分支（定位完删除）
    private void DiagOnce(string reason)
    {
        if (diagDone)
            return;
        diagDone = true;
        var targetName = targetChess != null ? targetChess.name : "null";
        var destText = moveDest.HasValue ? moveDest.Value.ToString() : "null";
        GameLog.Debug($"[MoveDiag] {name} side={side} hp={hp} pos={transform.position} target={targetName} " +
            $"moveDest={destText} moveSpeed={moveSpeed} attackSpeed={attackSpeed} attackRange={attackRange} " +
            $"moveDirCountdown={noMoveCount} noAction={noActionCount} casting={castingSkillId} reason={reason}");
    }

    // 计算某个方向的移动步长：按前方单位的最小间距收紧，只削掉"朝对方推进"的分量、保留切向分量(可贴着对方侧身绕行)；
    // 收得太狠(<minStep)或下一位置踩墙都视为走不通，返回 false。
    // includeTarget=true 时连自身目标/以自身为目标的单位也参与收紧(挤推用：不能把单位挤进对方身体)
    private bool TryGetStepDelta(Vector3 dir, float minStep, bool includeTarget, out Vector3 delta, out Chess blocker)
    {
        delta = dir;
        blocker = null;
        float step = dir.magnitude;
        if (step < 0.0001f)
            return false;

        var queryRange = Mathf.Max(CombatConst.UnitSpacingQueryMeters,
            UnitRadius * 2f + CombatConst.UnitSpacingPadding + step);
        WorldManager.Instance.GetUnitsInRangeAll(transform.position, queryRange, side, nearUnitsBuffer);
        float removedMax = 0f;
        foreach (var other in nearUnitsBuffer)
        {
            if (other == this || other.hp <= 0 || other.isShadow)
                continue;
            // 与自身目标/以自身为目标的单位、完全重合的单位不做间距收紧(与 ResolveUnitSpacing 的豁免一致，
            // 否则被顶住又没人能推开，会永久卡死)
            if (!includeTarget && (other == targetChess || other.targetChess == this))
                continue;
            Vector3 offset = other.transform.position - transform.position;
            offset.y = 0f;
            float dist = offset.magnitude;
            if (dist < 0.01f)
                continue;
            float minDist = UnitRadius + other.UnitRadius + CombatConst.UnitSpacingPadding;
            float gap = dist - minDist;
            Vector3 u = offset / dist;
            float along = Vector3.Dot(delta, u);
            if (along <= 0f || gap >= along)
                continue;
            float allowed = Mathf.Max(0f, gap);
            delta -= u * (along - allowed);
            if (along - allowed > removedMax)
            {
                removedMax = along - allowed;
                blocker = other;
            }
        }

        if (delta.magnitude < minStep)
        {
            lastStepFail = $"步长不足 delta={delta.magnitude:0.###}<minStep={minStep:0.###}";
            return false;
        }
        if (WorldManager.Instance.CheckPositionBlocked(this, transform.position + delta))
        {
            lastStepFail = $"踩墙 next={transform.position + delta}";
            return false;
        }
        return true;
    }

    /// <summary>
    /// 挤推请求：后方单位被堵住且两侧都绕不过去时调用，请前方单位往前让位。
    /// 这里只记录前推方向，实际位移由被推单位在自己逻辑里判断"前方是否有空隙"后执行。
    /// </summary>
    public void RequestPush(Vector3 dir)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
            return;
        pendingPush = dir.normalized;
    }

    // 挤人：被后方单位顶着时，前方有空隙就慢慢往前挤让位(近战已贴脸/前方无空隙则不动)
    private void ApplyPush()
    {
        Vector3 pushDir = pendingPush;
        pendingPush = Vector3.zero;
        if (pushDir.sqrMagnitude < 0.0001f)
            return;
        // 自己本 tick 已经在走的单位不需要被推(避免叠加加速)，只挤站在原地不动的单位
        if (movedThisTick)
            return;
        // 眩晕/引导/空中/强制位移/静止单位不响应挤推
        if (noActionCount > 0 || castingSkillId > 0 || isJumping || noMoveCount > 0 || moveSpeed <= 0f || isDummy)
            return;

        // 只能往自身目标方向挤：否则会被挤出射程/推离目标后再自己走回来，形成来回晃
        if (targetChess != null && targetChess.hp > 0)
        {
            Vector3 toTarget = targetChess.transform.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.0001f && Vector3.Dot(pushDir, toTarget.normalized) < 0.2f)
                return;
        }

        // 慢慢挤：单次挤推位移只有正常移动步长的一小段；挤推连自身目标也算间距，不会把单位挤进对方身体
        float step = moveSpeed * 0.05f * 0.4f;
        if (!TryGetStepDelta(pushDir * step, step * 0.5f, true, out var delta, out _))
            return;
        transform.position += delta;
        movedThisTick = true;
    }

    // 叛逃后退：朝初始位置直线移动（不寻路），踩墙则本次不动
    private void MoveBackToSpawn()
    {
        if (moveSpeed <= 0f)
            return;
        Vector3 dir = spawnPosition - transform.position;
        dir.y = 0f;
        float dist = dir.magnitude;
        if (dist < 0.05f)
            return;
        dir /= dist;
        Vector3 next = transform.position + dir * moveSpeed * 0.05f;
        if (WorldManager.Instance.CheckPositionBlocked(this, next))
            return;
        transform.position = next;
        movedThisTick = true;
    }

    // 短程寻路重规划：朝目标绕墙取下一个途经点；直线通畅则直接朝目标
    private void ReplanMoveDest()
    {
        moveDestPlanTime = Time.time;

        // 隐匿期间：移动到离自己最远的敌方单位身后，再外推自身攻击射程（深入敌后偷袭，落点被挡则回退到该单位位置）
        if (HasBuff(CombatConst.StealthBuffId) && TryGetStealthMoveDest(out var stealthDest))
        {
            moveDest = stealthDest;
            return;
        }

        var wp = WorldManager.Instance.FindMoveWaypoint(transform.position, targetChess.transform.position);
        if (wp.HasValue)
        {
            var p = wp.Value;
            p.y = transform.position.y;
            moveDest = p;
        }
        else
        {
            // 直线通畅(或无法寻路时直接朝目标)，由踩墙校验兜底
            moveDest = targetChess.transform.position;
        }
    }

    /// <summary>
    /// 隐匿移动目的点：取全地图离自身最远的存活敌方单位，目的点 = 该单位位置 + 沿"自身→该单位"方向外推自身攻击射程。
    /// 落点踩墙时回退到该单位位置；找不到敌人返回 false。
    /// </summary>
    private bool TryGetStealthMoveDest(out Vector3 dest)
    {
        dest = Vector3.zero;
        WorldManager.Instance.GetEnemyInRange(transform.position, 0, side, enemyBuffer);
        var enemies = enemyBuffer;
        Chess farthest = null;
        float farthestDist = -1f;
        foreach (var e in enemies)
        {
            if (e == null || e.hp <= 0)
                continue;
            float d = WorldManager.Instance.GetRange(transform.position, e.transform.position);
            if (d > farthestDist)
            {
                farthestDist = d;
                farthest = e;
            }
        }
        if (farthest == null)
            return false;

        var dir = farthest.transform.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
            return false;

        var farPos = farthest.transform.position;
        var target = farPos + dir.normalized * attackRange;
        target.y = transform.position.y;
        dest = WorldManager.Instance.CheckPositionBlocked(this, target) ? farPos : target;
        dest.y = transform.position.y;
        return true;
    }

    // 互斥力：与周围过近的单位互相推开(目标除外)，防止贴脸黏住导致移动卡死
    private Vector3 GetSeparationPush()
    {
        Vector3 push = Vector3.zero;
        // 邻居查询半径按自身占位尺寸扩展，确保大体积单位也能扫到会重叠的对象
        var queryRange = Mathf.Max(CombatConst.UnitSpacingQueryMeters, UnitRadius * 2f + CombatConst.UnitSpacingPadding);
        WorldManager.Instance.GetUnitsInRangeAll(transform.position, queryRange, side, nearUnitsBuffer);
        var nearUnits = nearUnitsBuffer;
        foreach (var other in nearUnits)
        {
            if (other == this || other == targetChess || other.hp <= 0 || other.isShadow)
                continue;
            Vector3 offset = transform.position - other.transform.position;
            offset.y = 0;
            float dist = offset.magnitude;
            // 间距阈值按双方占位半径计算（与 ResolveUnitSpacing 的最小中心距同一口径）
            float minDist = UnitRadius + other.UnitRadius + CombatConst.UnitSpacingPadding;
            if (dist < 0.01f || dist >= minDist)
                continue;
            // 同阵营：恒定强推力(>1 压住前进意图)，防止跟屁股堆叠黏住；
            // 敌方(非目标)：线性衰减推开，顺滑擦身而过
            float strength = other.side == side
                ? CombatConst.MoveSeparationAllyForce
                : CombatConst.MoveSeparationForce * (1f - dist / minDist);
            push += offset / dist * strength;
        }
        return push;
    }

    // 单位间距松弛(位置级硬约束)：与过近单位沿连线各退一步(本方法负责自身那一半)，
    // 每 tick 执行，覆盖射程内/引导/眩晕/被位移后等所有状态，避免单位围拢成一坨或位移后叠点。
    // minOverlap：只处理重叠深度超过该值的邻居(本 tick 已移动的单位传正值，仅校正瞬移/位移后的重度叠点，
    // 普通贴边接触已由移动步长限制接管，避免重复施加)
    private void ResolveUnitSpacing(float minOverlap)
    {
        // 静止召唤物(法术场等 moveSpeed=0)、影子不参与；被强制位移中(noMoveCount>0)交由位移协程控制，避免互相打架
        if (moveSpeed <= 0 || isShadow || noMoveCount > 0)
            return;

        var queryRange = Mathf.Max(CombatConst.UnitSpacingQueryMeters, UnitRadius * 2f + CombatConst.UnitSpacingPadding);
        WorldManager.Instance.GetUnitsInRangeAll(transform.position, queryRange, side, nearUnitsBuffer);
        var nearUnits = nearUnitsBuffer;
        Vector3 push = Vector3.zero;
        Vector3 self = transform.position;
        foreach (var other in nearUnits)
        {
            if (other == this || other.hp <= 0 || other.isShadow || other.moveSpeed <= 0)
                continue;
            // 与自身目标(及以自身为目标的单位)不互斥：否则会被推出攻击距离，来回抖动
            if (other == targetChess || other.targetChess == this)
                continue;

            Vector3 offset = self - other.transform.position;
            offset.y = 0;
            float dist = offset.magnitude;
            float minDist = UnitRadius + other.UnitRadius + CombatConst.UnitSpacingPadding;
            if (dist >= minDist || minDist - dist < minOverlap)
                continue;
            // 完全重合时按 id 奇偶分边给一个固定方向，避免除零且能分开
            if (dist < 0.01f)
                offset = new Vector3(laneBias, 0f, 0f);
            push += offset.normalized * ((minDist - dist) * 0.5f);
        }

        if (push.sqrMagnitude < 0.0001f)
            return;
        // 限制单 tick 位移，逐步推开，避免瞬移抖动
        if (push.magnitude > CombatConst.UnitSpacingMaxStep)
            push = push.normalized * CombatConst.UnitSpacingMaxStep;

        Vector3 next = self + push;
        if (WorldManager.Instance.CheckPositionBlocked(this, next))
            return; // 推开方向踩墙则本次不动，等下次重规划
        transform.position = next;
    }

    /// <summary>地面高度容差(米)：y 超出「地面基准 + 该容差」即视为异常悬空</summary>
    private const float MaxGroundYOffset = 1f;

    /// <summary>
    /// 兜底落地检查：单位移动/间距/寻路只改 x/z，y 一旦被写成空中高度（如落点取自空中单位的位置、
    /// 位移协程异常中断未复位）就不会自行回落，会永久悬停在地面上方。
    /// 对不在空中位移状态、且明显高于自身地面高度的单位贴回地面并告警。
    /// </summary>
    private void EnsureOnGround()
    {
        // 空中位移(飞行/俯冲/跳跃)与强制位移(抛物线冲刺/击退锁定等)期间高度由对应逻辑接管，不干预
        if (isJumping || noMoveCount > 0 || jumpCoroutine != null)
            return;

        var groundY = baseY + heightOffset;
        var pos = transform.position;
        if (pos.y <= groundY + MaxGroundYOffset)
            return;

        var airY = pos.y;
        pos.y = groundY;
        transform.position = pos;
        GameLog.Warn($"单位异常悬空已落回地面 id={id} heroId={heroId} 悬空高度={airY:F2} 地面高度={groundY:F2}");
    }

    // 攻击目标
    public void Attack(Chess victim, string hitEffectName)
    {
        if (victim == null)
            return;

        // 本次受击的盾吸收量先清零：闪避分支不进来，避免沿用上一次结算的残留值
        victim.lastShieldAbsorb = 0;

        // 普攻伤害类型：默认物理(atk)，可被 buff（如威震"震"）覆写为真实伤害
        var atkDamageType = GetBasicAttackDamageType();

        // 普攻基准统一为 atk（英雄取攻击；士兵加成系数已折算进atk）：
        // 物理普攻受目标护甲减免（实际伤害 = 攻击 × 100/(100+等效护甲)）；真实伤害无视护甲
        var damage = atkDamageType == CombatConst.DamageTypeReal
            ? atk
            : Math.Max(1, (int)(atk * CombatConst.ResistMultiplier(victim.GetEffectiveArmor(this))));
        var effect = hitEffectName;
        var damageBase = damage;
        var damageMulti = 1f;

        // 暴击
        if (critRate > 0 && SysRandom.Value < critRate)
        {
            damageMulti += critDamageMulti;
            WorldManager.Instance.AddBattleText("暴!", transform.position, new UnityEngine.Vector2(0, 40), Color.red, 3);
        }

        // 失准：攻击方命中率下降，按 missRate 概率直接落空（不结算伤害，也不触发目标闪避）
        if (missRate > 0f && SysRandom.Value < missRate)
        {
            damage = 0;
            WorldManager.Instance.AddBattleText("落空", transform.position, new UnityEngine.Vector2(0, 40), Color.gray, 3);
        }
        else if (victim.dodgeRate > 0 && SysRandom.Value < victim.dodgeRate)
        {
            damage = 0;
            WorldManager.Instance.AddBattleText("闪!", victim.transform.position, new UnityEngine.Vector2(0, 40), Color.red, 3);
        }
        else
        {
            // 伤害计算阶段·统一入口：普攻与技能伤害都进入，调整伤害基数与倍率（增伤/减伤/破甲/连锁等）
                SkillManager.BeforeCalDamaged(this, victim, null, ref damageBase, ref damageMulti, ref effect, "", false);
            damage = (int)(damageBase * damageMulti);
            // 结算阶段·受击方：只做伤害吸收（护盾），不做伤害放大
            // 真实伤害普攻：护盾不吸收（与技能真实伤害一致）
            SkillManager.DuringCalDamage(this, victim, null, ref damage, "", false, atkDamageType == CombatConst.DamageTypeReal);
        }

        if (damage > 0 || victim.lastShieldAbsorb > 0)
        {
            if (damage > 0)
            {
                victim.hp -= damage;
                if (victim != this)
                {
                    victim.lastDamagedPlayerId = playerId;
                }
                // 记录最近受伤时间与伤害来源位置（供"最近受伤"判定与"身前"方向计算）
                victim.lastDamagedTime = Time.time;
                victim.lastDamagedSourcePos = transform.position;
                // 记录战斗统计
                if (isHero)
                    BattleStatManager.AddBattleStat(playerId, heroId, damage, true, victim.isHero);

                SkillManager.OnAttack(this, victim, damage);

                // 真实伤害普攻飘紫字（与暴击"暴!"同一套飘字机制）
                if (atkDamageType == CombatConst.DamageTypeReal)
                    WorldManager.Instance.AddBattleText("-" + damage, victim.transform.position, new UnityEngine.Vector2(0, 60), SysColor.BattleText.RealDamage, 3);
            }
            victim.lastDamageType = atkDamageType; // 记录本次伤害类型（真实伤害普攻飘紫字）
            // 金铲铲式法力获取：攻击者命中得固定法力，受击者按计入伤害（含护盾吸收）得法力
            GainMp(CombatConst.MpPerAttack);
            victim.GainMp(Mathf.Min((damage + victim.lastShieldAbsorb) * CombatConst.MpPerDamageRate,
                CombatConst.MpPerDamageCap));

            var evt = OnDamageDealt;
            if (evt != null) evt(this, victim, damage, 0);
        }

        if(!string.IsNullOrEmpty(effect))
            EffectManager.PlayHitEffect(this, victim, effect);
        victim.OnHpChanged();
    }

    public void OnSkillDamaged(Chess caster, int skillId, int damage, bool isFeedback = false, string hurtTag = "")
    {
        // 伤害<=0 视为本次不结算（如技能倍率向下取整为0、减伤压到0）：
        // 记录日志后直接返回，避免抛出异常中断整场战斗（批量模拟会因单场异常终止）
        if (damage <= 0)
        {
            GameLog.Error("OnSkillDamaged 收到非正伤害(" + damage + ")，技能id=" + skillId
                + "，施法者heroId=" + (caster != null ? caster.heroId.ToString() : "null") + "，已跳过结算");
            return;
        }

        // 抗性减免（英雄与士兵统一结算，参考金铲铲）：法术受魔抗减免；物理(atk)受护甲减免；真实伤害无视抗性
        var skillCfg = SkillConfig.GetConfig(skillId);
        if (skillCfg != null)
        {
            if (skillCfg.DamageType == CombatConst.DamageTypeMagic)
                damage = Math.Max(1, (int)(damage * CombatConst.ResistMultiplier(magicRes))); // 法术：魔抗减免
            else if (skillCfg.DamageType == CombatConst.DamageTypeAttack)
                damage = Math.Max(1, (int)(damage * CombatConst.ResistMultiplier(GetEffectiveArmor(caster)))); // 物理(atk)：等效护甲减免（攻方破甲可无视守方护甲）
            // DamageType == DamageTypeReal（真实伤害）：不做抗性减免

        }

        // 伤害计算阶段·统一入口：普攻与技能伤害都进入，调整伤害基数与倍率（增伤/减伤/破甲/连锁等；跳过当前施放技能自身）
        var effect = "";
        var damageBase = damage;
        var damageMulti = 1f;
        SkillManager.BeforeCalDamaged(caster, this, skillCfg, ref damageBase, ref damageMulti, ref effect, hurtTag, isFeedback);
        damage = (int)(damageBase * damageMulti);
        if (damage <= 0)
            return; // 减伤把伤害压到0，不再结算（护盾无需吸收）

        // 伤害结算阶段·受击方：只做伤害吸收（护盾），不做伤害放大
        lastShieldAbsorb = 0; // 记录本次结算的盾吸收量，供战斗模拟器日志区分
        SkillManager.DuringCalDamage(caster, this, skillCfg, ref damage, hurtTag, isFeedback);

        if(hp <= 0)
            return;

        if (damage > 0 || lastShieldAbsorb > 0)
        {
            if (damage > 0)
            {
                hp -= damage;
                if (caster != this)
                    lastDamagedPlayerId = caster.playerId;
                // 记录最近受伤时间与伤害来源位置（供"最近受伤"判定与"身前"方向计算）
                lastDamagedTime = Time.time;
                lastDamagedSourcePos = caster.transform.position;

                // 记录战斗统计
                if (caster.isHero)
                    BattleStatManager.AddBattleStat(caster.playerId, caster.heroId, damage, false, isHero);

                // 真实伤害技能飘紫字
                if (skillCfg != null && skillCfg.DamageType == CombatConst.DamageTypeReal)
                    WorldManager.Instance.AddBattleText("-" + damage, transform.position, new UnityEngine.Vector2(0, 60), SysColor.BattleText.RealDamage, 3);
            }
            lastDamageType = skillCfg != null ? skillCfg.DamageType : CombatConst.DamageTypeAttack; // 记录本次伤害类型
            // 金铲铲式受击法力：按计入伤害（含护盾吸收）获得法力；连锁/破盾等派生伤害不再触发，避免反复派生
            if (!CombatConst.IsDerivedHurtTag(hurtTag))
                GainMp(Mathf.Min((damage + lastShieldAbsorb) * CombatConst.MpPerDamageRate,
                    CombatConst.MpPerDamageCap));

            var evt = OnDamageDealt;
            if (evt != null) evt(caster, this, damage, skillId);
        }

        OnHpChanged();
    }


    /// <summary>疲劳伤害：真实伤害直接扣血，不走任何伤害结算（无视抗性/护盾/减伤/闪避）；不致死，最多扣到 1 血</summary>
    public void TakeFatigueDamage(int damage)
    {
        if (hp <= 0 || damage <= 0)
            return;
        // 疲劳不致死：最多扣到 1 血
        int actual = UnityEngine.Mathf.Min(damage, hp - 1);
        if (actual <= 0)
            return;
        hp -= actual;
        // 疲劳也是真实伤害，统一用紫色
        WorldManager.Instance.AddBattleText("疲劳-" + actual, transform.position, new UnityEngine.Vector2(0, 40), SysColor.BattleText.RealDamage, 3);
        OnHpChanged();
    }

    public void OnHpChanged()
    {
        if (heroInfo != null) // 英雄
            heroInfo.SetHpRate(hp, maxHp);
        if (hp <= 0)
        {
            Ondying();
        }
    }

    public void Ondying()
    {
        // 显式打断持续施法(引导)：死亡时随 GameObject 销毁协程自停，此处清理引导状态并输出日志
        BreakCasting();

        SkillManager.OnDeath(this);
        buffs.Clear();
        WorldManager.Instance.OnUnitDying(this, lastDamagedPlayerId);

        Destroy(gameObject);

        if (presentationVisible && (side == 1 || side == 2 && !isShadow))
            GameManager.Instance.PlaySound("Sounds/tnt", 7);
    }

    /// <summary>
    /// 开启持续施法(引导)：记录 castingSkillId 并运行引导协程。
    /// 协程体需在每段 yield 后校验 owner.castingSkillId == id，若不匹配（被打断/死亡/换技能）即提前退出；
    /// 引导自然跑完或被打断时清空 castingSkillId。
    /// </summary>
    public void StartCasting(int skillId, IEnumerator coroutine)
    {
        // 若已在引导其它技能，先打断旧的再开始新的
        if (castingSkillId > 0)
            BreakCasting();

        castingSkillId = skillId;
        GameLog.Debug("StartCasting 开始引导 skillId=" + skillId + " id=" + id);
        castingCoroutine = StartCoroutine(CastingTrack(skillId, coroutine));
    }

    // 引导跟踪协程：手动逐段推进内部协程（兼容 Unity 与 headless 桩协程运行时，二者都按每段 yield 推进），
    // 内部协程跑完后（自然结束或协程体内被置0后 return）清理引导状态。
    private IEnumerator CastingTrack(int skillId, IEnumerator coroutine)
    {
        while (coroutine.MoveNext())
            yield return coroutine.Current;
        // 仅当仍是该技能引导时复位（若已被 BreakCasting 置0则无需复位，避免覆盖打断标记）
        if (castingSkillId == skillId)
            castingSkillId = 0;
        castingCoroutine = null;
    }

    /// <summary>
    /// 打断当前持续施法(引导)：停止引导协程并清空引导状态。晕眩(BuffNoAction)、死亡等调此打断。
    /// </summary>
    public void BreakCasting()
    {
        if (castingSkillId > 0)
        {
            GameLog.Debug("BreakCasting 打断引导 skillId=" + castingSkillId + " id=" + id);
            castingSkillId = 0;
        }
        if (castingCoroutine != null)
        {
            StopCoroutine(castingCoroutine);
            castingCoroutine = null;
        }
    }

    /// <summary>
    /// 当前普攻的伤害类型：默认物理(CombatConst.DamageTypeAttack)；
    /// 若身上有 buff 覆写(OverrideAttackDamageType，如威震"震"转真实伤害)则按其返回类型。
    /// </summary>
    public int GetBasicAttackDamageType()
    {
        foreach (var buff in buffs)
        {
            var type = buff.OverrideAttackDamageType();
            if (type >= 0)
                return type;
        }
        return CombatConst.DamageTypeAttack;
    }

    /// <summary>
    /// 物理伤害结算时受击方的等效护甲：原始护甲 × (1 + Σ攻击方破甲增量 + Σ受击方加甲增量)，多技能按加法叠加
    /// </summary>
    private int GetEffectiveArmor(Chess attacker)
    {
        var delta = 0f;
        foreach (var s in attacker.skills)
            delta += s.GetArmorDelta(true);
        foreach (var s in skills)
            delta += s.GetArmorDelta(false);
        var rate = Mathf.Max(0f, 1f + delta);
        return (int)(armor * rate);
    }

    // 加血底层：仅 HealTarget 内部调用，禁止 skill/buff 直接加血（统一走 HealTarget 决定是否吃治疗加成）
    private void AddHp(int addon)
    {
        if(addon <= 0)
            throw new Exception("添加的血量不能小于等于0");

        hp = Mathf.Clamp(hp + addon, 0, maxHp);
        OnHpChanged();
    }

    // 治疗入口：isHeal=true 视为真实治疗（触发治疗扩散 OnHealTarget 挂钩，并套用 healRate/healedRate 加成）；
    // isHeal=false（如吸血、持续回血等不享受治疗强化的回血）仅落血，不套加成、不扩散。
    public void HealTarget(Chess target, int checkSkillId, int addon, bool isHeal)
    {
        if (isHeal)
        {
            SkillManager.OnHealTarget(this, target, checkSkillId, ref addon);
            // 治疗强化系数（治疗者）与受治疗系数（目标，可为负=减疗）
            addon = Mathf.RoundToInt(addon * (1f + healRate + target.healedRate));
        }
        if (addon > 0)
        {
            // 有效治疗量 = 不超过目标生命缺口（供战斗模拟器统计治疗榜，避免满血过量治疗虚高）
            int effective = Mathf.Min(addon, Mathf.Max(0, target.maxHp - target.hp));
            target.AddHp(addon);
            if (isHeal && effective > 0)
            {
                var evt = OnHealDealt;
                if (evt != null) evt(this, target, effective);
            }
        }
    }

    public void Cooldown(float time)
    {
        // 冷却进度按百分比填充（1=完全冷却），最大不超过1
        attackPoint = Mathf.Min(attackPoint + time, 1f);
    }

    public void SetLifeTime(float time)
    {
        dieAfterLifeTime = true;
        lifeTime = time;
    }

    public PlayerInfo GetPlayerInfo()
    {
        // playerId=999为PVE怪物(虚拟玩家，无PlayerInfo实体)
        if (playerId < 0 || playerId >= GameManager.Instance.players.Length)
            return null;
        return GameManager.Instance.GetPlayer(playerId);
    }

    public bool IsInFight()
    {
        return Time.time < lastAttackTime + 0.3f;
    }

    /// <summary>是否在最近 within 秒内受到过伤害（默认1秒），供技能筛选"最近受伤"的友军</summary>
    public bool IsRecentlyDamaged(float within = 1f)
    {
        return Time.time - lastDamagedTime <= within;
    }

    public void AddBuff(Buff buff, Chess caster, float time)
    {
        // 未配置/非法叠加模式按最常见的"共存"处理
        int mode = buff.buffCfg != null && buff.buffCfg.StackMode >= CombatConst.BuffStackCoexist && buff.buffCfg.StackMode <= CombatConst.BuffStackRefresh
            ? buff.buffCfg.StackMode
            : CombatConst.BuffStackCoexist;

        // 1 共存：同 Id 允许多个实例并存，各自 OnAdd 结算数值（如减甲/减攻叠加）
        if (mode == CombatConst.BuffStackCoexist)
        {
            buffs.Add(buff);
            buff.OnAdd(this, caster);
            return;
        }

        var existing = GetBuff(buff.id);
        if (existing == null)
        {
            buffs.Add(buff);
            buff.OnAdd(this, caster);
            return;
        }

        switch (mode)
        {
            case CombatConst.BuffStackMerge:
                // 2 数值融合：保留单实例，数值由施加方追加到该实例（护盾走 BuffShield.AddHp），施法者换成最新
                existing.caster = caster;
                existing.skillCfg = buff.skillCfg;
                existing.endTime = Math.Max(existing.endTime, Time.time + time);
                break;

            case CombatConst.BuffStackExtend:
                // 3 时间延长：保留原数值，按被控期间第 N 次延长衰减（第1次0.9、第2次0.8…最低0.1）
                existing.caster = caster;
                existing.extendCount++;
                float factor = Math.Max(CombatConst.BuffStackExtendMinFactor,
                    1f - CombatConst.BuffStackExtendDecayStep * existing.extendCount);
                existing.endTime += time * factor;
                break;

            default:
                // 4 刷新：时间重置，用新实例顶掉旧实例（数值/施法者/技能配置全部换新）
                BuffManager.RemoveBuff(this, existing);
                buffs.Add(buff);
                buff.OnAdd(this, caster);
                break;
        }
    }

    // buff 移除事件分发：参考技能体系，虚方法派发到本单位的各技能（技能覆写 OnBuffRemoved 响应，如天人守城护盾破爆炸）
    public virtual void OnBuffRemoved(Buff buff)
    {
        foreach (var skill in skills)
            skill.OnBuffRemoved(this, buff);
    }

    public void AddColorEffect(Color start, Color end)
    {
        // 如果协程已经在运行，则直接返回
        if (colorEffectCoroutine != null)
            return;
        
        colorEffectCoroutine = StartCoroutine(ColorLerpCoroutine(start, end));
    }

    public void RemoveColorEffect()
    {
        // 停止颜色效果协程
        if (colorEffectCoroutine != null)
        {
            StopCoroutine(colorEffectCoroutine);
            colorEffectCoroutine = null;
        }
        
        // 恢复默认颜色
            material.SetColor("_Color", Color.white);
        }

        /// <summary>
        /// 切材质效果：Buff 配置了「切材质」时，把本单位渲染器材质换成 Resources/Materials 下的指定材质
        /// （如冰冻 Buff"缓" → BuffFrozen）。名称为空或资源缺失时记录日志并跳过。
        /// 新材质会从原英雄材质(material)拷入 _MainTex（英雄头像），并随机设置冰晶偏移(_FrostOffset)做个体差异。
        /// </summary>
        public void AddMaterialEffect(string materialName)
        {
            if (rend == null || string.IsNullOrEmpty(materialName))
                return;

            var baseMat = Resources.Load<Material>("Materials/" + materialName);
            if (baseMat == null)
            {
                GameLog.Warn("切材质失败：未找到材质 Resources/Materials/" + materialName);
                return;
            }

            // 实例化，避免修改到共享资源；仅拷入英雄头像贴图，其余属性由材质自身控制
            var mat = new Material(baseMat);
            if (material != null && material.HasProperty("_MainTex") && mat.HasProperty("_MainTex"))
                mat.mainTexture = material.mainTexture;

            // 保留原材质的第二纹理(职业技能图标)及显示开关，避免切材质后单位上的技能图标消失
            if (material != null && mat.HasProperty("_SecondTex") && material.HasProperty("_SecondTex"))
                mat.SetTexture("_SecondTex", material.GetTexture("_SecondTex"));
            if (material != null && mat.HasProperty("_SecondTexSize") && material.HasProperty("_SecondTexSize"))
                mat.SetFloat("_SecondTexSize", material.GetFloat("_SecondTexSize"));

            // 每个棋子随机冰晶偏移，避免所有冰冻单位冰纹完全一致
            if (mat.HasProperty("_FrostOffset"))
                mat.SetVector("_FrostOffset", new Vector4(SysRandom.Range(0f, 100f), SysRandom.Range(0f, 100f), 0f, 0f));

            materialEffect = mat;
            rend.material = materialEffect;
        }

        /// <summary>
        /// 恢复默认材质：Buff 移除时销毁切材质实例并还原为本单位原始材质实例（material 字段）。
        /// </summary>
        public void RemoveMaterialEffect()
        {
            if (materialEffect != null)
            {
                Destroy(materialEffect);
                materialEffect = null;
            }
            if (rend != null && material != null)
                rend.material = material;
        }

        IEnumerator ColorLerpCoroutine(Color start, Color end)
    {
        float time = 0f;
        while (true)
        {
            // 使用正弦函数实现颜色平滑过渡
            float t = Mathf.Sin(time*20) * 0.5f + 0.5f;
            var color = Color.Lerp(start, end, t);
            //GameLog.Debug("ColorLerpCoroutine " + color + " start=" + start + " end=" + end);

            material.SetColor("_Color", color);
            time += Time.deltaTime;
            yield return new WaitForSeconds(0.1f);

        }
    }

    public int GetAttr(string attr)
    {
        switch (attr)
        {
            case "ap":
                return ap;
            case "atk":
            case "might": // 无双已并入攻击：老配置(未同步源表的 might 键)兼容为 atk
                return atk;
            case "hp":
                return hp;
            case "hprate":
                return (int)(HpRate * 100f);
            default:
                throw new ArgumentException("Invalid attribute name: " + attr);
        }
    }

    public int GetAttrTotal()
    {
        return ap + atk;
    }

    public void AddAttr(string attr, int value)
    {
        switch (attr)
        {
            case "ap":
                ap += value;
                break;
            case "atk":
            case "might": // 无双已并入攻击：老配置(未同步源表的 might 键)兼容为加攻击
                atk += value;
                break;
        }
        if(heroInfo != null)
            heroInfo.SetAttr(ap, atk);
    }

    public float HpRate{ get { return (float)hp / maxHp; } }

    public bool HasBuff(int id)
    {
        // Use Exists method since buffs is a List<Buff>
        return buffs.Exists(buff => buff.id == id);
    }

    public Buff GetBuff(int id)
    {
        return buffs.Find(buff => buff.id == id);
    }

    /// <summary>
    /// 取该 Id 最新施加的 Buff 实例：共存模式(StackMode=1)下同 Id 可能有多个实例，
    /// 刚 AddBuff 完需要修改本次施加实例时用这个（列表尾部即最新）
    /// </summary>
    public Buff GetLastBuff(int id)
    {
        return buffs.FindLast(buff => buff.id == id);
    }

    // 当前全部护盾剩余值之和（供战斗模拟器在单位上绘制盾圈；>0 表示有盾）
    public int GetShieldValue()
    {
        if (buffs == null || buffs.Count == 0)
            return 0;
        int total = 0;
        for (int i = 0; i < buffs.Count; i++)
        {
            var b = buffs[i];
            if (b is BuffShield)
                total += ((BuffShield)b).GetHp();
        }
        return total;
    }

    public bool MoveTo(Vector3 targetPosition, bool isForce = false)
    {
        // 跳跃中不受位移技能打断：击退/拖拽/换位等外部位移一律忽略，保证跳跃动作完整播完
        if (isJumping)
        {
            GameLog.Debug("跳跃中忽略外部位移 id=" + id);
            return false;
        }
        return WorldManager.Instance.MoveTo(this, targetPosition, isForce);
    }

    private Coroutine jumpCoroutine = null;

    public void PlayerAnim(string name)
    {
        if (string.IsNullOrEmpty(name))
            return;
        if (!presentationVisible)
            return;
        var animator = GetComponent<Animator>();
        if(animator == null)
            return;
        animator.Play(name);
    }

    /// <summary>
    /// 更新表现层可见性：场外战斗停止Animator采样，回到镜头内恢复；
    /// 其它表现入口（飘字/特效/音效）通过 presentationVisible 自行判断。
    /// </summary>
    public void SetPresentationVisible(bool visible)
    {
        if (presentationVisible == visible)
            return;
        presentationVisible = visible;

        var animator = GetComponent<Animator>();
        if (animator != null)
            animator.cullingMode = visible ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullCompletely;

        // 单位身上已挂载的持续/buff特效：场外暂停粒子与拖尾，回到镜头内恢复，避免后台持续模拟
        var particles = GetComponentsInChildren<ParticleSystem>(true);
        foreach (var ps in particles)
        {
            if (visible)
            {
                if (ps.isPaused)
                    ps.Play();
            }
            else if (ps.isPlaying && !ps.isPaused)
            {
                ps.Pause();
            }
        }

        var trails = GetComponentsInChildren<TrailRenderer>(true);
        foreach (var trail in trails)
            trail.enabled = visible;
    }

    public void StartJump(float time)
    {
        // 技能脚本已接管空中位移（isJumping）时，动画事件不再叠加跳跃，避免两套位移互相覆盖
        if (isJumping)
            return;
        var height = 15;
        GameLog.Debug("StartJump " + height + " " + id + " " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"));

        // 如果已经在跳跃，先打断当前跳跃
        if (jumpCoroutine != null)
        {
            StopCoroutine(jumpCoroutine);
            jumpCoroutine = null;
            transform.position = new Vector3(transform.position.x, baseY + heightOffset, transform.position.z); // 恢复到原始位置
        }
        
        jumpCoroutine = StartCoroutine(JumpCoroutine(height, time));
    }

    public void StopJump()
    {
        if (jumpCoroutine != null)
        {
            StopCoroutine(jumpCoroutine);
            jumpCoroutine = null;
            transform.position = new Vector3(transform.position.x, baseY + heightOffset, transform.position.z); // 恢复到原始位置
        }
    }

    IEnumerator JumpCoroutine(int jumpHeight, float jumpDuration)
    {
        float elapsedTime = 0f;
        
        Vector3 originalPosition = transform.position;
        while (elapsedTime < jumpDuration)
        {
            float progress = elapsedTime / jumpDuration;
            
            // 使用抛物线运动：y = 4h * (x - x²) 其中h是最大高度
            float height = 4f * jumpHeight * (progress - progress * progress) + 7;
            
            // 更新位置
            Vector3 newPosition = originalPosition;
            newPosition.y += height;
            transform.position = Vector3.Lerp(originalPosition, newPosition, progress);
            
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        
        // 确保最终回到原始位置
        transform.position = new Vector3(transform.position.x, baseY + heightOffset, transform.position.z);
        jumpCoroutine = null;
    }

    /// <summary>
    /// 法力燃烧：对所有设置了 MpCost 的技能扣减当前MP，返回实际燃烧总量。
    /// </summary>
    public int BurnMp(float amount)
    {
        var total = 0;
        foreach (var skill in skills)
            total += skill.BurnMp(amount);
        return total;
    }

    public void AddSkill(int skillId, int parentSkillId, int level = 0)
    {
        if(skills.Find(skill => skill.id == skillId || skill.id == parentSkillId) != null)
            return;

        var skillAdd = SkillManager.CreateSkill(skillId, this);
        if (level > 0)
            skillAdd.SetLevel(level);
        skills.Add(skillAdd);
    }

    /// <summary>
    /// 按技能行Id取该单位实际使用的技能配置：个人技能返回按当前英雄烘焙的克隆（换技能后数值随当前英雄），
    /// 未拥有该技能时返回 null（调用方回退全局配置）。
    /// </summary>
    public SkillConfig GetOwnedSkillConfig(int skillId)
    {
        foreach (var skill in skills)
        {
            if (skill.id == skillId || skill.skillCfg.Id == skillId)
                return skill.skillCfg;
        }
        return null;
    }


}
