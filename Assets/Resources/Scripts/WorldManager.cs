using System.Collections;
using System.Collections.Generic;
using CommonConfig;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Linq;

public class WorldManager : MonoBehaviour
{
    public static WorldManager Instance;

    public Camera uiCamera;
    public GameObject Units;
    public int gridCellSize = 3; // 每个格子的实际大小(米)

    private HashSet<Vector2Int> wallGrids = new HashSet<Vector2Int>(); // 墙占用的格子(静态障碍，单位不可入，踩墙校验用)
    private HashSet<Vector2Int> pathBlockedGrids = new HashSet<Vector2Int>(); // 墙膨胀2格后的寻路障碍(短程寻路/直线通畅判定用)
    // 短程寻路复用容器：移动单位每 tick 调用，避免重复分配 Queue/Dictionary
    private readonly Queue<(Vector2Int node, int depth)> pathQueue = new Queue<(Vector2Int, int)>();
    private readonly Dictionary<Vector2Int, Vector2Int> pathParent = new Dictionary<Vector2Int, Vector2Int>();
    // 短程寻路共享缓存：目标格 → 反向 BFS 流场(格子 → 朝目标格的下一步格子)，同目标格的单位共用一次寻路
    // 墙为静态障碍(只在 SpawnUnitsInRegions 重建)，故流场整场有效，在该处随墙一起清空
    private readonly Dictionary<Vector2Int, Dictionary<Vector2Int, Vector2Int>> movePathFields = new Dictionary<Vector2Int, Dictionary<Vector2Int, Vector2Int>>();
    private readonly Queue<Vector2Int> pathFieldQueue = new Queue<Vector2Int>();
    /// <summary>共享寻路流场的最大扩展格数：超出预算不再扩展，未覆盖的起点回退到逐单位寻路</summary>
    private const int MovePathShareMaxCells = 600;
    /// <summary>共享寻路缓存的目标格上限：超出后整体清空重算(控制字典内存)</summary>
    private const int MovePathShareMaxGoals = 64;

    private List<Chess> chessList = new List<Chess>(); // 所有棋子
    private readonly List<Chess> updateSnapshot = new List<Chess>(); // 战斗 tick 复用的单位快照，避免每帧 ToArray 分配
    /// <summary>一场对局内的单位与飞弹集合（如 rule0 的 1v1 配对、PVE 的玩家-怪物组）：范围/阵营检索只遍历本局，避免扫全场</summary>
    private class BattleMatch
    {
        public readonly List<Chess> chesses = new List<Chess>();
        public readonly List<Missile> missiles = new List<Missile>();
    }
    /// <summary>按对局分组的单位/飞弹集合，索引见 GetBattleMatchIndex（最多8局）</summary>
    private readonly BattleMatch[] battleMatches = new BattleMatch[8];
    // 各号位存活单位数（下标=side，1~16；0未用）：阵亡判定 O(1) 读取，避免每次遍历全场
    private readonly int[] aliveUnitCount = new int[17];
    private int[] killMark = new int[GameConst.PlayerCount]; // 战果分（下标=pid，含后台组）
    private int[] deathOrder = new int[8]; // 记录各阵营的死亡顺序，0表示未死亡
    private int deathCount = 0; // 记录已死亡的阵营数量
    private bool[] sideBattleOver = new bool[8]; // 各阵营战斗是否已结束（无存活敌方：如地图规则0 独立配对中对手先被全灭）
    private bool[] sideDefeated = new bool[8]; // 各阵营是否已战败（本场参战过且已无存活单位），战败表现只处理一次
    private bool[] sideHadUnits = new bool[8]; // 各阵营本场是否参战过（避免从未参战的空阵营被判战败）
    /// <summary>玩家自己的战斗全部结束后，剩余（其他玩家/AI）战斗的加速倍率（作用于 Time.timeScale）</summary>
    private const float RemainingBattleSpeed = 4f;
    private bool remainingBattleSpeedApplied; // 剩余战斗加速是否已生效（避免每 tick 重复设置与重复日志）
    // 城堡被消融替换前的原始材质（Renderer -> 原始材质数组），下一场开局恢复
    private readonly Dictionary<Renderer, Material[]> castleOriginalMats = new Dictionary<Renderer, Material[]>();
    // 本场被战败消融隐藏的城堡，下一场开局重新显示
    private readonly HashSet<GameObject> hiddenCastles = new HashSet<GameObject>();

    private bool gameFinish = false;
    private bool hasWin;
    private int battleVersion = 0; // 每场战斗自增，用于让上一场的城堡消融协程在新一场开始时自动失效
    private MapInfo mapInfo;
    private int[] currentMatch = null; // 本场战斗的1-8号位随机分配结果
    private bool isPveRound = false; // 本场是否为PVE（打怪物拿掉落）
    private List<System.Tuple<int, int>> pveMonsterSpawns = null; // PVE怪物布阵（怪物id, 布阵格0~24：0=左上，24=右下）
    private int oddPlayerSide = 0; // 单数存活玩家时随机选中的玩家号位（0=本场没有）
    private int oddMonsterSide = 0; // 与该玩家对应的野怪号位（rule0为对手；rule1为独立1v1对手，不与两队交战）
    /// <summary>PVE怪物每回合的攻防成长系数：属性 = 配置值 × (1 + 系数 × (回合-1))，怪物配置本身不带等级成长</summary>
    private const float MonsterRoundGrowthPerRound = 0.06f;
    /// <summary>PVE怪物号位相对玩家号位的偏移：玩家号位1~8对应的怪物使用9~16号位，IsEnemy按差值8配对</summary>
    private const int PveMonsterSideOffset = 8;
    /// <summary>PVE怪物阵型中心相对玩家阵型中心的正前方距离(米)</summary>
    private const float PveMonsterSpawnDistance = 50f;
    /// <summary>点击玩家头像切镜头时的平滑时长(秒)</summary>
    private const float CameraFocusDuration = 0.5f;
    /// <summary>切镜头焦点从玩家阵型中心向阵前偏移的距离(米)：让己方前排与正前方怪物/敌人同时入镜</summary>
    private const float CameraFocusForwardOffset = 30f;
    /// <summary>分屏中缝灰色分隔线厚度(UI单位)</summary>
    private const float SplitDividerThickness = 4f;
    /// <summary>上下分屏时上方镜头对焦点沿画面正上方额外偏移的距离(米)：让上方取景整体上移，避免战场贴着分屏中缝</summary>
    private const float SplitTopCameraLookForwardOffset = 10f;
    private RectTransform splitDivider; // 分屏中缝分隔线，退出分屏时销毁
    private bool isBattleActive; // 战斗是否进行中（点击玩家头像切镜头用）
    private Tween cameraTween; // 切镜头补间
    private Vector3 defaultCameraPos; // 战斗开始时相机复位位置
    private Quaternion defaultCameraRot; // 战斗开始时相机复位朝向
    private float defaultFieldOfView = 60f; // 场景默认相机垂直FOV（分屏时临时改小，退出分屏恢复）
    private bool defaultCameraCaptured; // 是否已记录默认相机位置
    private Camera dualRightCamera; // 双玩家分屏时的右侧相机
    private Camera[] battleCameras; // 双玩家分屏时参与世界渲染的相机（左/右）
    private float uiCameraOriginalDepth; // 分屏前UI相机depth，退出分屏时恢复
    private bool uiCameraDepthOverridden; // 是否已为分屏抬高UI相机depth
    private int dualRightPid = -1; // 分屏右侧对应的被控AI玩家pid
    // 按阵营记录该场战斗当前是否在任一战场相机内：用来屏蔽场外战斗的飘字/特效/动画/音效等表现
    private bool[] sidePresentationVisible = Enumerable.Repeat(true, 17).ToArray();
    private List<Tuple<GameObject, PlayerInfo, int>> bagDrops = new List<Tuple<GameObject, PlayerInfo, int>>(); // 怪物掉落包（BagDrop模型，获得玩家，首个掉落物id用于显示图标）

    // 调试阵容·开局Buff：记录"调试单位 → 配置条目"，在 BattleBegin 全部技能结算后统一施加（见 ApplyDebugBuffs）
    /// <summary>调试阵容给武将挂Buff时使用的临时技能配置Id：Buff 的效果数值统一取自 SkillConfig，该配置行数值全为0，仅保证 Buff 能正常构造</summary>
    public const int DebugBuffSkillId = 999999;
    /// <summary>调试阵容挂Buff的默认时长(秒)：条目未填时长时使用</summary>
    public const float DebugBuffDefaultTime = 10f;
    /// <summary>调试木桩初始生命比例：刷新木桩时以最大生命的 90% 作为初始生命</summary>
    private const float DummyInitialHpRate = 0.9f;
    /// <summary>调试木桩散布间距(米)：同侧多个木桩以阵型中心为基准沿横向按此间距居中排开</summary>
    private const float DummySpawnSpacing = 20f;
    private List<Tuple<Chess, GameManager.DebugHeroEntry>> debugBuffTargets = new List<Tuple<Chess, GameManager.DebugHeroEntry>>();
   
    public HeroInfoGroup heroInfoGroup; // 旧阵容面板（场景 PanelSide1，已停用，仅用于关闭旧节点）
    private HeroInfoGroup battleInfoBar; // 战场底部信息栏（Prefabs/BattleInfoBar 实例）
    private readonly int[] infoColumnSides = new int[4]; // 信息栏各栏对应阵营，0=空
    private int infoColumnCount; // 当前启用栏数：2=单屏（己方|对手），4=分屏（左半屏己方|对手+右半屏己方|对手）
    private bool infoSplitMode; // 信息栏是否为四栏（分屏或团队战斗双玩家）
    private bool infoTeamBattleMode; // 信息栏是否为团队战斗四栏：玩家1|对手1 + 玩家2|对手2（玩家栏固定，只切对手）
    private int singleFocusSide; // 单屏时当前观看/己方阵营
    private int leftFocusSide; // 分屏左半屏当前观看阵营
    private int rightFocusSide; // 分屏右半屏当前观看阵营
    private float soldierBarTimer; // 小兵总血条刷新计时
    private const float SoldierBarRefreshInterval = 0.1f;
    private const string BattleInfoBarPrefabPath = "Prefabs/BattleInfoBar";
    public BattleDefeatTip battleDefeatTip;
    public Button buttonRestart;
    public TMP_Text textRestart;
    public Button buttonInfo;
    public GameObject BattleResultPanel;
    public ScrollRect BattleResultScroll; // 结算玩家列表滚动区域（人数多时滚动查看，不再整体缩放）
    public GameObject BattleResultCellPrefab; // 用于显示玩家战斗结果的单元格预制体
    public GameObject BattleResultHeroCellPrefab; // 用于显示玩家战斗结果的单元格预制体
    private List<GameObject> battleResultCells = new List<GameObject>(); // 维护创建的结果单元格列表

    /// <summary>结算列表单元格行高（与 BattleResultCell 预制体高度一致）</summary>
    private const float BattleResultRowHeight = 50f;
    /// <summary>结算列表内容区宽度（与场景中 ResultScroll 宽度一致），单元格按此宽度水平居中</summary>
    private const float BattleResultContentWidth = 500f;

    public GameObject HudNode;
    public GameObject BattleTextNode;
    private int idCounter = 100;

    void Start()
    {
        Instance = this;

        buttonRestart.onClick.AddListener(() =>
        {
            GameManager.Instance.PlaySound("Sounds/click");
            BattleEnd();
        });
        buttonInfo.onClick.AddListener(() =>
        {
            GameManager.Instance.PlaySound("Sounds/click");
            ShowBattleResult();
        });

        InitBattleInfoBar();
        CaptureDefaultCamera();
        StartCoroutine(DebugBattleBeginCheck());
    }

    // 初始化战场底部信息栏：停用旧版左上/右上阵容面板，实例化底部属性栏预制体
    private void InitBattleInfoBar()
    {
        if (heroInfoGroup != null)
        {
            if (heroInfoGroup.heroInfoRectSide2 != null)
                heroInfoGroup.heroInfoRectSide2.SetActive(false);
            heroInfoGroup.gameObject.SetActive(false);
        }

        var canvas = HudNode != null ? HudNode.GetComponentInParent<Canvas>() : null;
        if (canvas == null)
        {
            GameLog.Error("战场信息栏初始化失败：找不到 Canvas");
            return;
        }
        var prefab = Resources.Load<GameObject>(BattleInfoBarPrefabPath);
        if (prefab == null)
        {
            GameLog.Error("战场信息栏初始化失败：缺少预制体 " + BattleInfoBarPrefabPath);
            return;
        }
        var go = Instantiate(prefab, canvas.transform, false);
        go.name = "BattleInfoBar";
        battleInfoBar = go.GetComponent<HeroInfoGroup>();
        if (battleInfoBar == null)
        {
            GameLog.Error("战场信息栏初始化失败：预制体缺少 HeroInfoGroup 组件");
            Destroy(go);
            return;
        }
        // 层级：压在世界层(HUD)之上、结算面板/顶栏之下
        if (HudNode != null && HudNode.transform.parent == canvas.transform)
            go.transform.SetSiblingIndex(HudNode.transform.GetSiblingIndex() + 1);
        go.SetActive(false);
    }

    IEnumerator DebugBattleBeginCheck()
    {
        // 判定统一走 GameManager：配置了调试阵容才直接开战，否则走正常的选牌→商店→战斗流程
        if (GameManager.Instance == null || !GameManager.Instance.HasDebugLineup())
            yield break;

        // 延迟2秒等场景/配置就绪
        yield return new WaitForSeconds(2f);
        ConfigManager.Init();
        // 调试阵容跳过了选牌/商店流程，year 不会被商店阶段累加（GameManager.year 初始为0），
        // 这里兜底为第1回合，否则 BattleBegin 里 GameRoundConfig.GetConfig(0) 会取不到配置
        if (GameManager.Instance.year <= 0)
        {
            GameManager.Instance.year = 1;
            GameLog.Info("调试阵容：跳过选牌/商店流程，回合数兜底为第1回合");
        }
        BattleBegin();
    }

    public void BattleBegin()
    {
        // 战斗阶段 BGM：battle1~battle4 随机一首
        BGMPlayer.Instance.PlaySound("BGMs/battle" + (SysRandom.Range(0, 4) + 1));

        // 从回合配置表读取本回合可刷地图权重，按权重随机选一张
        gameFinish = false;
        ResetRemainingBattleSpeed(); // 上一场若因玩家战斗结束而加速过，开局先恢复时间流速
        isBattleActive = true;
        ResetCameraToDefault();
        hasWin = false; // 本场重置胜负标记（阵亡处理里不再重置，见 OnUnitDying）
        battleVersion++;
        currentMatch = null; // 重置号位分配，本场重新随机
        // 开战前重算展示组（前台真实战斗）/后台组（数值模拟）：商店阶段已按本回合规则算过，这里复用同一分组，仅未构建时兜底（如调试开局、读档直接进战斗）
        GameManager.Instance.RebuildPlayerGroups();
        var roundCfg = GameRoundConfig.GetConfig(Math.Min(100, GameManager.Instance.year));
        isPveRound = roundCfg.RoundType == 1;
        // 调试阵容是 1 号位 vs 2 号位的对抗测试，强制按 PVP 结算：
        // PVE 回合的敌我判定只认「同号位+8」的怪物，会让 1/2 号位互不算敌人，导致双方索敌为空、全程原地不动
        if (GameManager.Instance.HasDebugLineup())
            isPveRound = false;
        // GameRoundConfig 只维护 PVE 回合（RoundType=1）的怪物布阵；PVP 回合（含单数玩家补位野怪）
        // 往前找最近一个 PVE 回合的阵容复用，避免每一行都重复填同一套 SoldierList。
        var pveLineupCfg = roundCfg;
        if (!isPveRound)
        {
            for (int y = Math.Min(100, GameManager.Instance.year) - 1; y >= 1; y--)
            {
                var prevCfg = GameRoundConfig.GetConfig(y);
                if (prevCfg != null && prevCfg.RoundType == 1 && !string.IsNullOrEmpty(prevCfg.SoldierList))
                {
                    pveLineupCfg = prevCfg;
                    break;
                }
            }
        }
        pveMonsterSpawns = ParsePveMonsterSpawns(pveLineupCfg.SoldierList);
        if (!isPveRound && pveMonsterSpawns.Count > 0)
            GameLog.Debug($"[PVE] 补位阵容复用回合{pveLineupCfg.Id}：{pveLineupCfg.SoldierList}");
        if (isPveRound)
            GameLog.Debug($"[PVE] 回合{GameManager.Instance.year} {ConfigManager.GetYearName(GameManager.Instance.scenarioId, GameManager.Instance.year)} 怪物布阵: {(string.IsNullOrEmpty(pveLineupCfg.SoldierList) ? "(空!请在GameRoundConfig填SoldierList)" : pveLineupCfg.SoldierList)} 解析到{pveMonsterSpawns.Count}只");
        // 调试阵容（测试战斗）固定使用 MapConfig 中 IsTestDefault 标记的地图（多个 true 取第一个），未标记时按权重随机
        MapConfig testMapCfg = null;
        if (GameManager.Instance.HasDebugLineup())
        {
            foreach (var cfg in MapConfig.ConfigList)
            {
                if (cfg.IsTestDefault)
                {
                    testMapCfg = cfg;
                    break;
                }
            }
        }
        var newMapId = testMapCfg != null ? testMapCfg.Id : RollMapId(roundCfg.MapWeights);
        if (mapInfo == null || newMapId != mapInfo.Mapid)
        {
            // 打印加载耗时
            var startTime = Time.realtimeSinceStartup;
            var mapNode = Resources.Load<GameObject>("Maps/" + MapConfig.GetConfig(newMapId).Prefab);
            if (mapInfo != null)
                Destroy(mapInfo.gameObject);

            GameObject cell = Instantiate(mapNode, gameObject.transform.parent);
            mapInfo = cell.GetComponent<MapInfo>();
            var endTime = Time.realtimeSinceStartup;
            GameLog.Debug("加载地图耗时：" + (endTime - startTime) + "秒");
        }

        // 按地图配置调整战斗摄像头高度（只影响世界相机，与UI相机无关）
        ApplyMapCameraHeight(newMapId);

        killMark = new int[GameConst.PlayerCount];
        deathOrder = new int[8];
        deathCount = 0;
        sideBattleOver = new bool[8]; // 各阵营战斗结束状态本场重置
        sideDefeated = new bool[8];
        sideHadUnits = new bool[8];
        System.Array.Clear(aliveUnitCount, 0, aliveUnitCount.Length); // 本场各号位存活计数重置（生成时重新累计）
        ResetBattleMatches(); // 本场对局单位/飞弹集合重置
        // 同地图复用时不会重新加载地图，需恢复上一场被消融移除的城堡
        ResetCastles();
        // 清理上一场残留的掉落包
        foreach (var drop in bagDrops)
        {
            if (drop.Item1 != null)
                Destroy(drop.Item1);
        }
        bagDrops.Clear();
        BattleStatManager.Clear();
        FatigueManager.Reset(); // 疲劳计时本场重新开始

        // 通知所有玩家开始战斗
        foreach (var player in GameManager.Instance.players)
        {
            player.lastDamage = 0;
            player.OnBattleBegin();
        }

        BattleResultPanel.gameObject.SetActive(false);
        SpawnUnitsInRegions();
        // 记录本场参战阵营（后续战败判定只对参战过且单位全灭的阵营生效）；存活计数已在生成时累计
        for (int side = 1; side <= sideHadUnits.Length; side++)
            sideHadUnits[side - 1] = aliveUnitCount[side] > 0;
        GameLog.Debug("[BattleInit] spawn done");

        // 前台展示组存活≤1（其余已淘汰或不在前台）：没有可匹配的对手，直接判定该玩家获胜，避免无敌人导致战斗永不结束
        int frontAliveCount = GameManager.Instance.displayGroupPids
            .Count(pid => !GameManager.Instance.GetPlayer(pid).isEliminated);
        if (!isPveRound && (frontAliveCount <= 1 || (GameManager.Instance.teamMode && GameManager.Instance.IsVictoryAchieved())))
            ResolveBattleWithoutOpponent();

        // 兵种连锁：按同职业英雄数量施加职业被动属性加成（自身加成+全队加成，不走技能系统）
        // 调试阵容下可由「调试阵容配置窗口」的开关单独关闭，便于对比验证
        if (!GameManager.Instance.HasDebugLineup() || GameManager.Instance.debugJobLink)
            JobLinkManager.ApplyJobLinks();
        else
            GameLog.Info("[BattleInit] 调试阵容已关闭职业连锁，跳过 JobLinkManager");
        GameLog.Debug("[BattleInit] jobLink done");

        // 好友连锁·特殊：在场好友数量提升关联(助益)技能等级并创建连线特效（每多一个+1级）
        if (!GameManager.Instance.HasDebugLineup() || GameManager.Instance.debugFriendLine)
            FriendLineManager.ApplyFriendSpecialSkills();
        else
            GameLog.Info("[BattleInit] 调试阵容已关闭好友连锁，跳过 FriendLineManager");
        GameLog.Debug("[BattleInit] friendSpecial done");

        // 国家护盾：同阵营英雄数量达到档位后授予对应等级的国家护盾技能（效果由技能在 BattleBegin 施加）
        if (!GameManager.Instance.HasDebugLineup() || GameManager.Instance.debugFactionShield)
            FactionShieldManager.ApplyFactionShields();
        else
            GameLog.Info("[BattleInit] 调试阵容已关闭国家护盾，跳过 FactionShieldManager");
        GameLog.Debug("[BattleInit] factionShield done");

        // 占卜（强化符文）战斗类加成：开战属性/条件属性/成长加成/技能暴击（在技能 BattleBegin 之前施加）
        DivinationManager.ApplyBattleModifiers(chessList);
        GameLog.Debug("[BattleInit] divination done");

        // 战斗开始技能：必须等在好友特殊技能授予之后，否则 BattleBegin 型技能（如偷袭/智勇）取不到技能
        foreach (var chess in chessList.ToArray()) //防止召唤
            SkillManager.BattleBegin(chess);
        GameLog.Debug("[BattleInit] skills done");

        // 调试阵容·开局Buff：等技能结算完毕后统一挂载（时长从开战时刻起算）
        ApplyDebugBuffs();

        // 属性/羁绊/开局Buff全部结算后，注入评级基准并刷新小兵总血条
        ApplyBattleInfoBaselines();
        UpdateBattleInfoSoldierBars();

        // 双玩家模式（玩家接管了AI）：战斗改为左右分屏，左右各看一名人类玩家的战场
        SetupBattleCameras();

        StartCoroutine(GameUpdate());
    }

    // 调试阵容·开局Buff：给窗口里配了Buff的调试武将按条目挂载Buff（时长取条目配置，默认10秒）。
    // Buff 的效果数值统一读 SkillConfig，这里用零值调试配置行（DebugBuffSkillId），
    // 只用于验证Buff的挂载/表现/时长，不产生数值影响。
    private void ApplyDebugBuffs()
    {
        if (debugBuffTargets.Count == 0)
            return;

        // 零值调试技能配置行：数值槽走 key-value 串，留空即可（各 Buff 脚本按固定 key 读取，缺 key 得 0）
        SkillConfig.Assign(DebugBuffSkillId, new SkillConfig
        {
            Id = DebugBuffSkillId,
            Name = "调试Buff",
            Sname = "调试Buff",
            Strength2 = "",
            StrengthBuff1 = "",
        });

        foreach (var target in debugBuffTargets)
        {
            var chess = target.Item1;
            var hero = target.Item2;
            if (chess == null || hero == null || chess.hp <= 0)
                continue;
            if (!BuffConfig.HasConfig(hero.buffId))
            {
                GameLog.Error($"调试阵容：Buff配置不存在 id={hero.buffId}");
                continue;
            }
            float time = hero.buffTime > 0f ? hero.buffTime : DebugBuffDefaultTime;
            GameLog.Info($"调试阵容：给 {chess.chessName}(id{chess.id}) 挂载Buff {hero.buffId}，时长{time}秒");
            BuffManager.AddBuff(chess, chess, DebugBuffSkillId, hero.buffId, time);
        }
        debugBuffTargets.Clear();
    }

    public void BattleEnd()
    {
        // 销毁所有结果单元格
        foreach (GameObject cell in battleResultCells)
        {
            if (cell != null)
                Destroy(cell);
        }
        battleResultCells.Clear();
        isBattleActive = false;
        ResetRemainingBattleSpeed(); // 战斗结束恢复时间流速（剩余战斗加速可能已生效）
        DisableDualCameraView();
        if (battleInfoBar != null)
        {
            battleInfoBar.Reset();
            battleInfoBar.gameObject.SetActive(false);
        }
        
        foreach (Transform child in Units.transform)
        {
            Destroy(child.gameObject);
        }
        chessList.Clear();
        ResetBattleMatches();

        foreach (Transform cell in HudNode.transform)
        {
            Destroy(cell.gameObject);
        }

        PanelManager.Instance.ShowShop();

        // 人类玩家生命耗尽：游戏结束，回到商店界面并停住（不再开启新回合商店/新战斗），并弹出结算面板
        if (GameManager.Instance.AllHumansEliminated())
        {
            CardShopManager.Instance.EndGame();
            PanelManager.Instance.ShowGameResult();
            return;
        }

        // 人类玩家成为最后存活者（或团队模式存活玩家全部同队）：胜利结束（第1名），与失败共用同一套结算/阵容记录/删档流程
        if (GameManager.Instance.IsVictoryAchieved())
        {
            GameLog.Info("人类玩家成为最后存活者/唯一存活队伍，胜利结束");
            CardShopManager.Instance.EndGame();
            PanelManager.Instance.ShowGameResult();
            return;
        }

        CardShopManager.Instance.ShopBegin();
    }

    public void ShowBattleResult()
    {
        var top10 = BattleStatManager.GetTop10();
        buttonInfo.gameObject.SetActive(false);
        // 获取RectTransform组件并设置宽度
        RectTransform battleResultRect = BattleResultPanel.GetComponent<RectTransform>();
        battleResultRect.sizeDelta = new Vector2(battleResultRect.sizeDelta.x + 800, battleResultRect.sizeDelta.y);
        for (int i = 0; i < top10.Count; i++)
        {
            var battleStat = top10[i];
            var cell = Instantiate(BattleResultHeroCellPrefab, BattleResultPanel.transform);
            cell.GetComponent<BattleResultHeroCellControl>().SetData(battleStat, i + 1);

            // 设置位置，每个单元格垂直偏移50
            RectTransform rectTransform = cell.GetComponent<RectTransform>();
            rectTransform.anchoredPosition = new Vector2(302 + 700, -120 - i * 50); // 起始位置向下100，每个单元格间距50

            battleResultCells.Add(cell);
        }
    }

    /// <summary>战斗是否进行中（点击玩家头像切镜头用）</summary>
    public bool IsBattleActive { get { return isBattleActive && !gameFinish; } }

    /// <summary>双玩家模式：本局有两个及以上非AI玩家（玩家接管了AI）</summary>
    public bool IsDualPlayerMode
    {
        get
        {
            if (GameManager.Instance == null || GameManager.Instance.players == null)
                return false;
            int humans = 0;
            foreach (var p in GameManager.Instance.players)
            {
                if (p != null && p.isHumanSeat)
                {
                    humans++;
                    if (humans >= 2)
                        return true;
                }
            }
            return false;
        }
    }

    // 分屏仅在“双玩家模式 + 地图允许头像切镜头”时启用（目前为1v1独立配对地图）
    private bool IsSplitScreenEnabled()
    {
        if (!IsDualPlayerMode || mapInfo == null)
            return false;
        return MapConfig.HasConfig(mapInfo.Mapid) && MapConfig.GetConfig(mapInfo.Mapid).AllowAvatarCameraSwitch;
    }

    private void CaptureDefaultCamera()
    {
        if (defaultCameraCaptured)
            return;
        var cam = Camera.main;
        if (cam == null)
            return;
        defaultCameraPos = cam.transform.position;
        defaultCameraRot = cam.transform.rotation;
        defaultFieldOfView = cam.fieldOfView;
        defaultCameraCaptured = true;
    }

    // 按地图配置调整战斗摄像头高度：只改世界相机Y，UICamera/Canvas不受影响
    private void ApplyMapCameraHeight(int mapId)
    {
        if (!MapConfig.HasConfig(mapId))
            return;
        float height = MapConfig.GetConfig(mapId).CameraHeight;
        if (height <= 0f)
            return;
        var cam = Camera.main;
        if (cam == null)
            return;
        Vector3 pos = cam.transform.position;
        pos.y = height;
        cam.transform.position = pos;
    }

    // 每场战斗开始时把相机复位到初始总览位置，避免上一场点击头像后的镜头残留到下一场
    private void ResetCameraToDefault()    {
        if (cameraTween != null)
        {
            cameraTween.Kill();
            cameraTween = null;
        }
        DisableDualCameraView();
        CaptureDefaultCamera();
        var cam = Camera.main;
        if (cam != null && defaultCameraCaptured)
        {
            cam.transform.position = defaultCameraPos;
            cam.transform.rotation = defaultCameraRot;
        }
    }

    // 双玩家模式：左半屏=原玩家(pid0)，右半屏=被接管的AI玩家；非双人模式保持单镜头
    private void SetupBattleCameras()
    {
        DisableDualCameraView();
        if (!WillUseSplitScreen(out var p0, out var p1))
        {
            // 未启用分屏：单镜头聚焦仍存活的人类席位（双人合作中有玩家已出局也会走到这里）
            FocusSinglePlayerBattleCamera();
            return;
        }

        var main = Camera.main;
        if (main == null)
            return;

        // 两名人类玩家正好在同一场1v1里互相对战：左右布局不拆屏；上下布局仍分屏（玩家2上、玩家1下）
        bool vertical = MapConfig.GetConfig(mapInfo.Mapid).SplitDirection == 1;
        dualRightPid = p1.pid;

        if (vertical)
        {
            // 上下分屏：下半屏=玩家1(pid0)，上半屏=玩家2(被控AI)
            main.rect = new Rect(0f, 0f, 1f, 0.5f);
        }
        else
        {
            // 左右分屏：左半屏=玩家1(pid0)，右半屏=玩家2(被控AI)
            main.rect = new Rect(0f, 0f, 0.5f, 1f);
        }

        // 第二台相机：复制主相机参数与位姿，但不带 AudioListener/AudioSource 等附加组件
        var go = new GameObject("DualBattleCamera");
        go.tag = "Untagged";
        go.transform.position = main.transform.position;
        go.transform.rotation = main.transform.rotation;
        var right = go.AddComponent<Camera>();
        right.CopyFrom(main);
        right.rect = vertical ? new Rect(0f, 0.5f, 1f, 0.5f) : new Rect(0.5f, 0f, 0.5f, 1f);
        // 上下分屏时每台相机只占半屏高度：沿用全屏垂直FOV会让同距离棋子的像素尺寸缩小一半（看起来像镜头拉远）。
        // 按视口高度比例反算FOV，让分屏里的棋子与全屏时一样大；左右分屏高度不变，直接用原FOV。
        float splitFov = vertical
            ? GetSplitScreenFieldOfView(defaultFieldOfView, right.rect.height)
            : defaultFieldOfView;
        main.fieldOfView = splitFov;
        right.fieldOfView = splitFov;
        right.targetTexture = null;
        right.targetDisplay = 0;
        // 新建相机默认depth=0，与UI相机同值且创建更晚时会排到UI之后渲染，
        // 其Skybox清屏会擦掉该半屏的全部屏幕空间UI（血条/城堡HUD/阵容面板）。
        // 显式让两台世界相机同depth且低于UI相机，保证UI最后叠加渲染。
        right.depth = main.depth;
        if (uiCamera != null)
        {
            if (!uiCameraDepthOverridden)
            {
                uiCameraOriginalDepth = uiCamera.depth;
                uiCameraDepthOverridden = true;
            }
            uiCamera.depth = Mathf.Max(main.depth, right.depth) + 1f;
        }
        else
        {
            GameLog.Warn("分屏：uiCamera未赋值，无法保证UI相机最后渲染");
        }
        dualRightCamera = right;
        battleCameras = new Camera[] { main, right };

        // 顶栏玩家格按半屏拆分：左半屏放左场战斗玩家、右半屏放右场战斗玩家；上下分屏保持全屏槽位
        if (CardShopManager.Instance != null)
        {
            if (vertical)
                CardShopManager.Instance.RestoreSplitTopBarLayout();
            else
                CardShopManager.Instance.ApplySplitTopBarLayout(p0.pid, p1.pid);
        }
        else
        {
            GameLog.Warn("分屏：CardShopManager未就绪，顶栏保持原槽位布局");
        }

        FocusCameraOnSide(main, p0.battleSide, false);
        // 上下分屏时上方镜头取景整体上移一点，避免战场贴在中缝附近
        FocusCameraOnSide(right, p1.battleSide, false, vertical ? SplitTopCameraLookForwardOffset : 0f);

        ShowSplitDivider(vertical);
        RefreshPresentationVisibility();
    }

    // 单人1v1：开场也调整一次镜头，从己方阵型后方向两边城堡中点取景
    private void FocusSinglePlayerBattleCamera()
    {
        if (mapInfo == null || GameManager.Instance == null)
            return;
        if (!MapConfig.HasConfig(mapInfo.Mapid) || MapConfig.GetConfig(mapInfo.Mapid).Rule != 0)
            return;

        var player = GameManager.Instance.GetPlayer(0);
        // 双人合作时主玩家先出局：镜头聚焦仍存活的人类席位
        if (player == null || player.isEliminated || player.battleSide < 1)
        {
            player = null;
            foreach (var p in GameManager.Instance.players)
            {
                if (p != null && p.isHumanSeat && !p.isEliminated && p.battleSide >= 1)
                {
                    player = p;
                    break;
                }
            }
        }
        if (player == null || player.battleSide < 1)
            return;
        if (!TryGetSideCenter(player.battleSide, out _))
            return;

        FocusCameraOnSide(Camera.main, player.battleSide, false);
    }

    // 分屏中缝分隔线：左右分屏画竖线、上下分屏画横线，铺满Canvas对应中线
    private void ShowSplitDivider(bool vertical)
    {
        HideSplitDivider();
        var canvas = HudNode != null ? HudNode.GetComponentInParent<Canvas>() : null;
        if (canvas == null)
        {
            GameLog.Warn("分屏分隔线：找不到Canvas，跳过创建");
            return;
        }
        var go = new GameObject("SplitDivider", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(canvas.transform, false);
        var rect = go.GetComponent<RectTransform>();
        if (vertical)
        {
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(0f, SplitDividerThickness);
        }
        else
        {
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(SplitDividerThickness, 0f);
        }
        rect.anchoredPosition = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.color = SysColor.UI.BorderColor;
        img.raycastTarget = false;
        // 层级：只压在世界层（HUD）之上，排在所有面板/战斗文字之下，
        // 否则中间那条线会盖住战斗结束等全屏面板的中缝区域
        if (HudNode != null && HudNode.transform.parent == canvas.transform)
            rect.SetSiblingIndex(HudNode.transform.GetSiblingIndex() + 1);
        else
            rect.SetAsFirstSibling();
        splitDivider = rect;
    }

    private void HideSplitDivider()
    {
        if (splitDivider != null)
        {
            Destroy(splitDivider.gameObject);
            splitDivider = null;
        }
    }

    private void DisableDualCameraView()
    {
        if (dualRightCamera != null)
        {
            dualRightCamera.enabled = false;
            Destroy(dualRightCamera.gameObject);
            dualRightCamera = null;
        }
        battleCameras = null;
        dualRightPid = -1;
        var cam = Camera.main;
        if (cam != null)
        {
            cam.ResetProjectionMatrix();
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            cam.fieldOfView = defaultFieldOfView; // 恢复全屏FOV（分屏时曾按半屏高度调小）
        }
        if (uiCameraDepthOverridden)
        {
            if (uiCamera != null)
                uiCamera.depth = uiCameraOriginalDepth;
            uiCameraDepthOverridden = false;
        }
        HideSplitDivider();
        if (CardShopManager.Instance != null)
            CardShopManager.Instance.RestoreSplitTopBarLayout();

        RefreshPresentationVisibility();
    }

    private bool TryGetSideCenter(int side, out Transform center)
    {
        center = null;
        if (mapInfo == null || mapInfo.SideCenters == null || side < 1 || side - 1 >= mapInfo.SideCenters.Length)
            return false;
        center = mapInfo.SideCenters[side - 1];
        return center != null;
    }

    // 某阵营的镜头焦点：阵型中心略向阵前偏移，让己方前排与正前方怪物/敌人都在画面内
    private Vector3 GetFocusPoint(int side)
    {
        var center = mapInfo.SideCenters[side - 1];
        Vector3 forward = Vector3.ProjectOnPlane(center.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;
        forward.Normalize();
        return center.position - forward * CameraFocusForwardOffset;
    }

    // 相机始终不旋转：保持场景默认朝向，只按当前俯角/高度反算平移位置，让战场焦点落在画面中心
    // lookForwardOffset：对焦点沿镜头正前方（画面上方）额外偏移的距离，用于上下分屏微调上方镜头取景
    private void FocusCameraOnSide(Camera cam, int side, bool smooth, float lookForwardOffset = 0f)
    {
        if (cam == null || !TryGetSideCenter(side, out _))
            return;

        Vector3 lookTarget = GetBattleLookTarget(side);
        if (lookForwardOffset != 0f)
        {
            Vector3 flatForward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.0001f)
                flatForward = Vector3.forward;
            lookTarget += flatForward.normalized * lookForwardOffset;
        }
        Vector3 targetPos = GetCameraPositionForLookTarget(cam, lookTarget);

        if (cameraTween != null)
        {
            cameraTween.Kill();
            cameraTween = null;
        }
        if (!smooth)
        {
            cam.transform.position = targetPos;
            return;
        }
        cameraTween = cam.transform.DOMove(targetPos, CameraFocusDuration).SetEase(Ease.InOutQuad);
    }

    // 保持相机当前朝向，按当前俯角/高度反算平移位置：不改变 rotation，只让 lookTarget 落在画面中心
    private Vector3 GetCameraPositionForLookTarget(Camera cam, Vector3 lookTarget)
    {
        Vector3 flatForward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
        if (flatForward.sqrMagnitude < 0.0001f)
            flatForward = Vector3.forward;
        flatForward.Normalize();

        float elevation = Mathf.Asin(Mathf.Clamp(-cam.transform.forward.y, -1f, 1f));
        if (Mathf.Abs(Mathf.Sin(elevation)) < 0.0001f)
            elevation = Mathf.Deg2Rad * 70f;
        float height = Mathf.Max(1f, cam.transform.position.y - lookTarget.y);

        Vector3 forward3D = flatForward * Mathf.Cos(elevation) + Vector3.down * Mathf.Sin(elevation);
        return lookTarget - forward3D * (height / Mathf.Sin(elevation));
    }

    // 按“视口高度 / 全屏高度”的比例反算垂直FOV：保证半屏视口里棋子的像素大小与全屏一致
    private static float GetSplitScreenFieldOfView(float fullFov, float viewportHeightFraction)
    {
        float halfTan = Mathf.Tan(fullFov * 0.5f * Mathf.Deg2Rad) * Mathf.Clamp(viewportHeightFraction, 0.01f, 1f);
        return 2f * Mathf.Atan(halfTan) * Mathf.Rad2Deg;
    }

    // 两边城堡初始点的中间位置；非1v1地图回退到己方镜头焦点
    private Vector3 GetBattleLookTarget(int side)
    {
        int rule = 0;
        if (mapInfo != null && MapConfig.HasConfig(mapInfo.Mapid))
            rule = MapConfig.GetConfig(mapInfo.Mapid).Rule;

        if (rule == 0 && side >= 1 && side <= 8)
        {
            int opponentSide = side % 2 == 1 ? side + 1 : side - 1;
            var ownCastle = GetCastle(side);
            var enemyCastle = GetCastle(opponentSide);
            if (ownCastle != null && enemyCastle != null)
                return (ownCastle.transform.position + enemyCastle.transform.position) * 0.5f;
        }
        return GetFocusPoint(side);
    }

    // 点击玩家头像：把相机平滑平移到该玩家的战斗区域，并同步切换底部信息栏的对手栏
    public void FocusPlayer(int pid)
    {
        if (!IsBattleActive || mapInfo == null || GameManager.Instance == null)
            return;

        var player = GameManager.Instance.GetPlayer(pid);
        if (player == null || player.battleSide < 1)
        {
            GameLog.Warn($"切镜头跳过：玩家{pid}本场没有参战");
            return;
        }
        int side = player.battleSide;
        if (!TryGetSideCenter(side, out _))
        {
            GameLog.Warn($"切镜头跳过：{side}号位没有地图中心点");
            return;
        }

        if (infoTeamBattleMode)
        {
            // 团队战斗信息栏：两名玩家的栏位固定不切，点击头像只把镜头移到该玩家所在战场
            FocusCameraOnSide(Camera.main, side, true);
            return;
        }

        if (infoSplitMode && battleCameras != null && battleCameras.Length >= 2)
        {
            // 分屏：按点击玩家所属配对组决定切换左半屏还是右半屏；都不属于时优先切左半屏
            if (GetPairIndex(side) == GetPairIndex(rightFocusSide) && GetPairIndex(side) != GetPairIndex(leftFocusSide))
                FocusHalf(false, side);
            else
                FocusHalf(true, side);
            return;
        }

        FocusSingleSide(side);
    }

    // 单屏切换观看阵营：更新左栏(己方)/右栏(对手)并移动主相机
    private void FocusSingleSide(int side)
    {
        if (side < 1)
            return;
        singleFocusSide = side;
        infoColumnSides[0] = side;
        infoColumnSides[1] = GetOpponentSide(side);
        RebuildBattleInfoColumns();
        FocusCameraOnSide(Camera.main, side, true);
    }

    // 分屏切换某一半屏的观看阵营：更新该半屏两栏并移动对应相机
    private void FocusHalf(bool isLeft, int side)
    {
        if (side < 1)
            return;
        int baseCol = isLeft ? 0 : 2;
        if (isLeft)
            leftFocusSide = side;
        else
            rightFocusSide = side;
        infoColumnSides[baseCol] = side;
        infoColumnSides[baseCol + 1] = GetOpponentSide(side);
        RebuildBattleInfoColumns();
        var cam = isLeft ? Camera.main : dualRightCamera;
        if (cam != null)
            FocusCameraOnSide(cam, side, true);
    }

    // 配对组是否仍在交战：双方都还有存活单位
    private bool IsPairOngoing(int side)
    {
        if (side < 1 || side >= aliveUnitCount.Length)
            return false;
        int opp = GetOpponentSide(side);
        if (opp < 1 || opp >= aliveUnitCount.Length)
            return false;
        return aliveUnitCount[side] > 0 && aliveUnitCount[opp] > 0;
    }

    // 找下一场仍在交战的配对（排除当前配对与另一半屏已占用的配对）；以配对奇数侧代表该组
    private int FindNextOngoingPairSide(int excludeSide, int otherHalfSide)
    {
        int excludePair = GetPairIndex(excludeSide);
        int otherPair = GetPairIndex(otherHalfSide);
        for (int pass = 0; pass < 2; pass++)
        {
            int seenMask = 0;
            for (int side = 1; side <= 8; side++)
            {
                int pair = GetPairIndex(side);
                if (pair < 0 || pair == excludePair)
                    continue;
                if ((seenMask & (1 << pair)) != 0)
                    continue;
                seenMask |= 1 << pair;
                if (pass == 0 && pair == otherPair)
                    continue;
                if (IsPairOngoing(side))
                    return side;
            }
        }
        return 0;
    }

    // 仅分屏模式下，第二屏（右半屏）的战斗分出胜负（己方或对手全灭）时自动切到下一场仍在进行的战斗；第一屏（左半屏）保持不变
    // 团队战斗信息栏：只切对手栏，玩家两栏固定不切
    private void UpdateBattleInfoAutoSwitch()
    {
        if (!IsBattleActive || battleInfoBar == null)
            return;
        if (infoTeamBattleMode)
        {
            UpdateTeamBattleOpponentAutoSwitch();
            return;
        }
        if (!infoSplitMode)
            return;
        if (!IsPairOngoing(rightFocusSide))
        {
            int next = FindNextOngoingPairSide(rightFocusSide, leftFocusSide);
            if (next > 0)
                FocusHalf(false, next);
        }
    }

    // 团队战斗信息栏：某一半屏显示的对手团灭后，把该对手栏换成另一个仍在交战的对手；玩家栏保持不变
    private void UpdateTeamBattleOpponentAutoSwitch()
    {
        if (infoColumnSides[1] > 0 && aliveUnitCount[infoColumnSides[1]] <= 0)
        {
            int next = FindNextTeamOpponentSide(leftFocusSide, infoColumnSides[3]);
            if (next > 0 && next != infoColumnSides[1])
                SetTeamBattleOpponent(1, next);
        }
        if (infoColumnSides[3] > 0 && aliveUnitCount[infoColumnSides[3]] <= 0)
        {
            int next = FindNextTeamOpponentSide(rightFocusSide, infoColumnSides[1]);
            if (next > 0 && next != infoColumnSides[3])
                SetTeamBattleOpponent(3, next);
        }
    }

    // 两队混战中某号位是否与玩家号位互为敌人（与 IsEnemy 的 rule1 分支同一口径：奇偶号位互为敌人，7/8号位单挑野怪只认彼此）
    private bool IsTeamBattleOpponentSide(int playerSide, int candidateSide)
    {
        if (playerSide < 1 || candidateSide < 1 || playerSide == candidateSide)
            return false;
        if (oddMonsterSide > 0)
        {
            if (playerSide == oddPlayerSide || playerSide == oddMonsterSide)
                return (playerSide == oddPlayerSide && candidateSide == oddMonsterSide)
                    || (playerSide == oddMonsterSide && candidateSide == oddPlayerSide);
            if (candidateSide == oddPlayerSide || candidateSide == oddMonsterSide)
                return false;
        }
        return (playerSide % 2) != (candidateSide % 2);
    }

    // 团队战斗信息栏：为某玩家号位找另一个仍存活的对手（优先避开另一半屏已显示的对手）；PVE 每名玩家只对应自己的怪物号位，不切换
    private int FindNextTeamOpponentSide(int playerSide, int excludeSide)
    {
        if (isPveRound || playerSide < 1)
            return 0;
        for (int pass = 0; pass < 2; pass++)
        {
            for (int side = 1; side <= 8; side++)
            {
                if (pass == 0 && side == excludeSide)
                    continue;
                if (!IsTeamBattleOpponentSide(playerSide, side))
                    continue;
                if (aliveUnitCount[side] > 0)
                    return side;
            }
        }
        return 0;
    }

    // 只替换团队战斗信息栏的对手栏（玩家栏保持不变）并重建英雄行
    private void SetTeamBattleOpponent(int column, int opponentSide)
    {
        if (column < 0 || column >= infoColumnCount || opponentSide < 1)
            return;
        infoColumnSides[column] = opponentSide;
        RebuildBattleInfoColumns();
    }

    private int[] GetMatch()
    {
        // 每场战斗随机生成一次1-8号位分配，战斗期间（结算/结果显示）复用同一结果
        if (currentMatch != null)
            return currentMatch;

        currentMatch = new int[8];
        for (int i = 0; i < currentMatch.Length; i++)
            currentMatch[i] = -1; // -1=该号位无玩家（已淘汰/空位/野怪专用）
        oddPlayerSide = 0;
        oddMonsterSide = 0;

        // 前台真实战斗只匹配本回合展示组（最多8人；PVP 回合为全部存活玩家打散均分出的前台组，人类席位固定在内）；
        // 展示组之外的存活玩家走后台数值模拟
        var alive = GameManager.Instance.displayGroupPids
            .Where(pid => pid >= 0 && pid < GameManager.Instance.players.Length
                          && GameManager.Instance.GetPlayer(pid) != null
                          && !GameManager.Instance.GetPlayer(pid).isEliminated)
            .ToList();
        int n = alive.Count;
        if (n == 0)
        {
            GameLog.Error("战斗匹配失败：已无存活玩家");
            return currentMatch;
        }

        int rule = mapInfo != null ? MapConfig.GetConfig(mapInfo.Mapid).Rule : 0;
        bool teamMode = GameManager.Instance.teamMode;

        // 单数存活玩家（3人及以上）：随机挑一名排名第3及以后的玩家（生命值排名，生命高者为前列），
        // rule0让其对面刷野怪 1v1；rule1让一名 AI 玩家单独去打野怪 1v1，其余玩家凑对等队
        int oddPid = -1;
        // 团队模式 4v4：不设单独打野怪，整队分配两侧阵营（同队必然同阵营）
        if (!isPveRound && n >= 3 && n % 2 == 1 && !(teamMode && rule == 1))
        {
            var byLife = alive.OrderByDescending(pid => GameManager.Instance.GetPlayer(pid).mark).ToList();
            if (rule == 1)
            {
                // 4v4落单者只选AI（人类/被控座位不单独去打野怪），其余玩家才能凑成对等两队
                byLife = byLife.Where(pid => GameManager.Instance.GetPlayer(pid).isAI).ToList();
                if (byLife.Count == 0)
                    GameLog.Warn($"[匹配] rule1单数玩家({n}人)没有可单独打野怪的AI玩家，回退顺序占位");
            }
            var candidates = byLife.Skip(2).ToList();
            oddPid = candidates.Count > 0
                ? candidates[SysRandom.Range(0, candidates.Count)]
                : (byLife.Count > 0 ? byLife[byLife.Count - 1] : -1);
        }

        // 团队模式1v1单数：若选中的落单者会让剩余玩家只能同队互打（如3人=2人同队+1人），改选能让剩余玩家跨队配对的落单者
        if (!isPveRound && teamMode && rule == 0 && oddPid >= 0)
        {
            var restAfterOdd = alive.Where(pid => pid != oddPid).ToList();
            if (!CanTeamPairWithoutSameTeam(restAfterOdd))
            {
                foreach (int candidate in alive)
                {
                    if (candidate == oddPid)
                        continue;
                    var rest2 = alive.Where(pid => pid != candidate).ToList();
                    if (CanTeamPairWithoutSameTeam(rest2))
                    {
                        oddPid = candidate;
                        break;
                    }
                }
            }
        }

        if (!isPveRound && teamMode && rule == 0)
        {
            // 团队模式1v1：配对时避免把同队队友配成对手
            if (oddPid >= 0)
                AssignTeamPairSlotsWithMonster(alive, oddPid);
            else
                AssignTeamPairSlots(alive);
        }
        else if (!isPveRound && teamMode && rule == 1)
        {
            AssignTeamSideSlots(alive);
        }
        else if (oddPid >= 0 && rule == 1)
            AssignTeamSlotsWithDuelMonster(alive, oddPid);
        else if (oddPid >= 0)
            AssignPairSlotsWithMonster(alive, oddPid);
        else
            AssignSequentialSlots(alive);

        // 1v1地图双玩家模式：玩家2固定刷到3号出生点（团队模式已在配对阶段处理站位）
        if (!(teamMode && rule == 0))
            ApplyDualPlayerSpawnSide(rule);

        GameLog.Debug($"[匹配] 存活{n}人 rule={rule} 选中玩家={oddPid} 野怪号位={oddMonsterSide} 号位=[{string.Join(",", currentMatch)}]");
        return currentMatch;
    }

    // 1v1地图双玩家模式：把被控AI玩家固定刷到3号出生点（右屏玩家2），避免落到4号位导致镜头朝向相反
    private void ApplyDualPlayerSpawnSide(int rule)
    {
        if (rule != 0 || GameManager.Instance == null || currentMatch == null)
            return;

        var p1 = GameManager.Instance.GetFirstNoAiPlayer();
        if (p1 == null)
            return;

        const int targetSlot = 2; // 0-based：3号出生点
        if (targetSlot >= currentMatch.Length || currentMatch[targetSlot] < 0)
            return;

        int currentSlot = System.Array.IndexOf(currentMatch, p1.pid);
        if (currentSlot < 0 || currentSlot == targetSlot)
            return;

        int swappedPid = currentMatch[targetSlot];
        currentMatch[targetSlot] = p1.pid;
        currentMatch[currentSlot] = swappedPid;
        GameLog.Debug($"双玩家1v1特殊配对：被控玩家pid{p1.pid}从{currentSlot + 1}号位换到3号位，pid{swappedPid}换到{currentSlot + 1}号位");
    }

    // 判断两名玩家是否同队（团队模式）
    private bool IsSameTeamPid(int a, int b)
    {
        if (a == b)
            return true;
        var pa = GameManager.Instance.GetPlayer(a);
        var pb = GameManager.Instance.GetPlayer(b);
        return pa != null && pb != null && pa.teamId >= 0 && pa.teamId == pb.teamId;
    }

    // 判断该玩家池能否两两配成“队友不互为对手”的配对（同队人数不超过总人数一半即可）
    private bool CanTeamPairWithoutSameTeam(List<int> pool)
    {
        if (pool == null || pool.Count % 2 != 0)
            return false;
        if (pool.Count <= 1)
            return true;
        var counts = new Dictionary<int, int>();
        foreach (int pid in pool)
        {
            var p = GameManager.Instance.GetPlayer(pid);
            int key = p != null && p.teamId >= 0 ? p.teamId : -1000 - pid;
            counts[key] = counts.TryGetValue(key, out int c) ? c + 1 : 1;
        }
        int half = pool.Count / 2;
        foreach (var kv in counts)
        {
            if (kv.Value > half)
                return false;
        }
        return true;
    }

    // 构建避免同队队友互为对手的配对列表
    private List<int[]> BuildTeamAwarePairs(List<int> pool)
    {
        var remaining = new List<int>(pool);
        ShufflePids(remaining);
        var pairs = new List<int[]>();
        while (remaining.Count >= 2)
        {
            int a = remaining[0];
            remaining.RemoveAt(0);
            int idx = remaining.FindIndex(q => !IsSameTeamPid(a, q));
            if (idx < 0)
            {
                idx = 0;
                GameLog.Warn($"团队匹配：玩家{a}找不到非同队对手，回退与玩家{remaining[0]}配对");
            }
            int b = remaining[idx];
            remaining.RemoveAt(idx);
            pairs.Add(new[] { a, b });
        }
        return pairs;
    }

    // 配对顺序调整：人类0号位优先放第1组，第二名人类优先放第2组（3号出生点），并各自占组内前位
    private void ArrangePairsWithHumans(List<int[]> pairs)
    {
        if (pairs.Count == 0)
            return;
        int firstIdx = pairs.FindIndex(p => p[0] == 0 || p[1] == 0);
        if (firstIdx > 0)
        {
            var tmp = pairs[0];
            pairs[0] = pairs[firstIdx];
            pairs[firstIdx] = tmp;
        }
        if (firstIdx >= 0 && pairs[0][1] == 0)
        {
            int t = pairs[0][0];
            pairs[0][0] = pairs[0][1];
            pairs[0][1] = t;
        }

        int secondPid = GameManager.Instance.GetSecondHumanSeatPid();
        if (secondPid < 0 || pairs.Count < 2)
            return;
        int secondIdx = pairs.FindIndex(p => p[0] == secondPid || p[1] == secondPid);
        if (secondIdx < 0)
            return;
        if (secondIdx != 1)
        {
            var tmp = pairs[1];
            pairs[1] = pairs[secondIdx];
            pairs[secondIdx] = tmp;
        }
        if (pairs[1][1] == secondPid)
        {
            int t = pairs[1][0];
            pairs[1][0] = pairs[1][1];
            pairs[1][1] = t;
        }
    }

    // 团队模式1v1（偶数玩家）：避开同队配对，并保持人类固定站位
    private void AssignTeamPairSlots(List<int> alive)
    {
        var pairs = BuildTeamAwarePairs(alive);
        ArrangePairsWithHumans(pairs);
        for (int i = 0; i < pairs.Count; i++)
        {
            currentMatch[i * 2] = pairs[i][0];
            currentMatch[i * 2 + 1] = pairs[i][1];
        }
    }

    // 团队模式1v1（单数玩家）：被选中玩家单独对野怪，其余玩家避开同队配对
    private void AssignTeamPairSlotsWithMonster(List<int> alive, int oddPid)
    {
        int numSides = alive.Count + 1;
        int specialSlot = numSides - 2;
        currentMatch[specialSlot] = oddPid;
        oddPlayerSide = specialSlot + 1;
        oddMonsterSide = numSides;

        var others = alive.Where(pid => pid != oddPid).ToList();
        var pairs = BuildTeamAwarePairs(others);
        ArrangePairsWithHumans(pairs);
        for (int i = 0; i < pairs.Count; i++)
        {
            currentMatch[i * 2] = pairs[i][0];
            currentMatch[i * 2 + 1] = pairs[i][1];
        }
    }

    // 团队模式4v4：同队队友必须分在同一阵营（奇数号位/偶数号位），两侧按人数尽量均衡
    private void AssignTeamSideSlots(List<int> alive)
    {
        var groupMap = new Dictionary<int, List<int>>();
        foreach (int pid in alive)
        {
            var p = GameManager.Instance.GetPlayer(pid);
            int key = p != null && p.teamId >= 0 ? p.teamId : -1000 - pid;
            if (!groupMap.TryGetValue(key, out var list))
            {
                list = new List<int>();
                groupMap[key] = list;
            }
            list.Add(pid);
        }

        var groups = groupMap.Values.ToList();
        for (int i = groups.Count - 1; i > 0; i--)
        {
            int j = SysRandom.Range(0, i + 1);
            var tmp = groups[i];
            groups[i] = groups[j];
            groups[j] = tmp;
        }
        groups = groups.OrderByDescending(g => g.Count).ToList();

        var sideA = new List<int>(); // 奇数号位（1/3/5/7）阵营
        var sideB = new List<int>(); // 偶数号位（2/4/6/8）阵营
        foreach (var g in groups)
        {
            bool canA = sideA.Count + g.Count <= 4;
            bool canB = sideB.Count + g.Count <= 4;
            if (canA && canB)
            {
                if (sideA.Count <= sideB.Count)
                    sideA.AddRange(g);
                else
                    sideB.AddRange(g);
            }
            else if (canA)
            {
                sideA.AddRange(g);
            }
            else if (canB)
            {
                sideB.AddRange(g);
            }
            else
            {
                // 极端人数下无法整队容纳时退化为逐人补位（尽量保持同队同侧）
                GameLog.Warn($"团队4v4排位：阵营容量不足，队伍[{string.Join(",", g)}]退化逐人分配");
                foreach (int pid in g)
                {
                    if (sideA.Count <= sideB.Count && sideA.Count < 4)
                        sideA.Add(pid);
                    else if (sideB.Count < 4)
                        sideB.Add(pid);
                    else
                        GameLog.Error($"团队4v4排位：玩家{pid}无可用号位");
                }
            }
        }

        for (int i = 0; i < sideA.Count && i * 2 < currentMatch.Length; i++)
            currentMatch[i * 2] = sideA[i];
        for (int i = 0; i < sideB.Count && i * 2 + 1 < currentMatch.Length; i++)
            currentMatch[i * 2 + 1] = sideB[i];
    }

    // 普通匹配：存活玩家随机填号位（人类固定1号位）
    private void AssignSequentialSlots(List<int> alive)
    {
        var order = new List<int>(alive);
        ShufflePids(order);
        int zeroIndex = order.IndexOf(0);
        if (zeroIndex > 0)
        {
            int tmp = order[0];
            order[0] = order[zeroIndex];
            order[zeroIndex] = tmp;
        }
        for (int i = 0; i < order.Count; i++)
            currentMatch[i] = order[i];
    }

    // rule0独立配对 + 单数玩家：玩家从1号位起连续占位（存活玩家用前面的初始点），
    // 被选中玩家占最后一个玩家号位、野怪刷在其对面号位（两个号位同属最后一组配对）
    private void AssignPairSlotsWithMonster(List<int> alive, int oddPid)
    {
        int numSides = alive.Count + 1; // 玩家 + 野怪总数（偶数）
        int specialSlot = numSides - 2; // 被选中玩家的0-based号位（最后一个玩家位）
        currentMatch[specialSlot] = oddPid;
        oddPlayerSide = specialSlot + 1;
        oddMonsterSide = numSides;      // 野怪占最后一号位，与 specialSlot 相邻成对

        var others = alive.Where(pid => pid != oddPid).ToList();
        ShufflePids(others);

        // 人类(pid0)若不是被选中玩家，固定使用第1号位
        if (others.Contains(0))
        {
            others.Remove(0);
            currentMatch[0] = 0;
        }

        // 剩余玩家按1号位起顺序填未被占用的号位（号位连续，不留空洞）
        int idx = 0;
        foreach (var pid in others)
        {
            while (idx < numSides && currentMatch[idx] >= 0)
                idx++;
            if (idx >= numSides)
            {
                GameLog.Error($"配对匹配号位不足：玩家{pid}未能分配号位");
                break;
            }
            currentMatch[idx] = pid;
            idx++;
        }
    }

    // rule1团队 + 单数玩家：选中的 AI 在最后两个号位(7/8)与野怪单独 1v1（该对局与两队互不交战），
    // 其余玩家从1号位起连续占位并按号位奇偶均分两队（如 7 人 → 3v3 + 1 名 AI 打野怪）
    private void AssignTeamSlotsWithDuelMonster(List<int> alive, int oddPid)
    {
        const int duelPlayerSlot = 6;   // 0-based：7号位（与8号位同属一组配对，UnitTargeting 优先锁定配对对手）
        const int duelMonsterSlot = 7;  // 0-based：8号位
        currentMatch[duelPlayerSlot] = oddPid;
        currentMatch[duelMonsterSlot] = -1; // 野怪不占玩家槽位，生成时按 oddMonsterSide 单独刷
        oddPlayerSide = duelPlayerSlot + 1;
        oddMonsterSide = duelMonsterSlot + 1;

        var others = alive.Where(pid => pid != oddPid).ToList();
        ShufflePids(others);

        // 人类(pid0)若不是被选中玩家，固定使用第1号位
        if (others.Contains(0))
        {
            others.Remove(0);
            currentMatch[0] = 0;
        }

        // 剩余玩家按1号位起顺序填未被占用的号位（只填1~6号位，保证两队人数相等）
        int idx = 0;
        foreach (var pid in others)
        {
            while (idx < duelPlayerSlot && currentMatch[idx] >= 0)
                idx++;
            if (idx >= duelPlayerSlot)
            {
                GameLog.Error($"团队匹配号位不足：玩家{pid}未能分配号位");
                break;
            }
            currentMatch[idx] = pid;
            idx++;
        }
    }

    private void ShufflePids(List<int> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = SysRandom.Range(0, i + 1);
            int tmp = list[i];
            list[i] = list[j];
            list[j] = tmp;
        }
    }

    /// <summary>取号位所属对局索引：rule0 按(1,2)/(3,4)/(5,6)/(7,8)配对；PVE玩家1~8与怪物9~16同一局；团队/混战全场一局</summary>
    private int GetBattleMatchIndex(int side)
    {
        if (side < 1)
            return 0;
        if (isPveRound)
            return (side - 1) % 8;
        if (mapInfo != null && MapConfig.HasConfig(mapInfo.Mapid) && MapConfig.GetConfig(mapInfo.Mapid).Rule == 0)
            return (side - 1) / 2;
        return 0;
    }

    /// <summary>取号位所属对局集合（懒创建）</summary>
    private BattleMatch GetBattleMatch(int side)
    {
        int index = GetBattleMatchIndex(side);
        if (index < 0 || index >= battleMatches.Length)
            index = 0;
        if (battleMatches[index] == null)
            battleMatches[index] = new BattleMatch();
        return battleMatches[index];
    }

    /// <summary>清空各对局的单位/飞弹集合（开战与战斗结束时调用）</summary>
    private void ResetBattleMatches()
    {
        for (int i = 0; i < battleMatches.Length; i++)
        {
            if (battleMatches[i] == null)
                continue;
            battleMatches[i].chesses.Clear();
            battleMatches[i].missiles.Clear();
        }
    }

    /// <summary>注册棋子：同时进入全场列表与所属对局（按 side 归属）</summary>
    private void AddChess(Chess chess)
    {
        if (chess == null)
            return;
        chessList.Add(chess);
        GetBattleMatch(chess.side).chesses.Add(chess);
        // 生成即存活：计入该号位存活数（影子单位不参与存活统计）
        if (chess.hp > 0 && !chess.isShadow && chess.side >= 1 && chess.side < aliveUnitCount.Length)
            aliveUnitCount[chess.side]++;
    }

    /// <summary>移除棋子：同时从全场列表与所属对局移除</summary>
    private void RemoveChess(Chess chess)
    {
        if (chess == null)
            return;
        chessList.Remove(chess);
        GetBattleMatch(chess.side).chesses.Remove(chess);
        // 生成时已计入存活数（阵亡移除时 hp 已为0，不能再用 hp 判断），这里直接扣回
        if (!chess.isShadow && chess.side >= 1 && chess.side < aliveUnitCount.Length)
            aliveUnitCount[chess.side] = Mathf.Max(0, aliveUnitCount[chess.side] - 1);
    }

    /// <summary>注册飞弹到发射者所属对局</summary>
    private void RegisterMissile(Missile missile, int side)
    {
        if (missile == null)
            return;
        GetBattleMatch(side).missiles.Add(missile);
    }

    /// <summary>飞弹销毁时从所属对局移除（Missile.OnDestroy 调用）</summary>
    public void UnregisterMissile(Missile missile)
    {
        if (missile == null)
            return;
        for (int i = 0; i < battleMatches.Length; i++)
        {
            if (battleMatches[i] != null)
                battleMatches[i].missiles.Remove(missile);
        }
    }

    private void SpawnUnitsInRegions()
    {
        // 清空之前的单位
        foreach (Transform child in Units.transform)
        {
            Destroy(child.gameObject);
        }
        wallGrids.Clear();
        pathBlockedGrids.Clear();
        movePathFields.Clear(); // 墙已重建，旧的寻路流场失效

        // 生成墙
        for (int i = 0; i < mapInfo.WallNode.transform.childCount; i++)
        {
            var wallNodeCell = mapInfo.WallNode.transform.GetChild(i);
            // 使用GetOccupiedGrids方法获取需要锁定的格子列表
            List<Vector2Int> requiredGrids = GetOccupiedGrids(wallNodeCell.transform.position, wallNodeCell.GetComponent<Collider>());
            // 锁定新格子

            foreach (var gridPos in requiredGrids)
            {
                wallGrids.Add(gridPos);
                // 膨胀2格(约6米，超过单位半宽4.5米)作为寻路障碍，保证单位按路走不擦墙
                for (int dx = -gridCellSize * 2; dx <= gridCellSize * 2; dx += gridCellSize)
                {
                    for (int dz = -gridCellSize * 2; dz <= gridCellSize * 2; dz += gridCellSize)
                    {
                        pathBlockedGrids.Add(new Vector2Int(gridPos.x + dx, gridPos.y + dz));
                    }
                }
              //  GameLog.Debug("Lock " + gridPos + " for wall");
            }
        }

        // 本场调试开局Buff目标清空重收（仅调试阵容分支会重新填充，见 SpawnDebugHeroUnit）
        debugBuffTargets.Clear();
        if (!GameManager.Instance.HasDebugLineup())
        {
            // 非调试阵容：关闭调试用的满MP开关，避免上一次调试开局的静态值残留影响正常对局
            CombatConst.FullMpAtBattleBegin = false;
            int[] match = GetMatch();
            // 本场所有玩家先清空参战号位（淘汰/未参战玩家保持0，供胜负判定用）
            foreach (var player in GameManager.Instance.players)
                player.battleSide = 0;

            if (isPveRound)
            {
                // PVE：所有参战玩家各自在己方号位生成部队，并在各自正前方 PveMonsterSpawnDistance 米生成一组怪物
                // 怪物号位 = 玩家号位 + PveMonsterSideOffset（9~16），IsEnemy 按差值8配对，组与组互不干扰
                for (int i = 0; i < 8; i++)
                {
                    if (match[i] >= 0)
                        GameManager.Instance.GetPlayer(match[i]).battleSide = i + 1;
                }
                SetupBattleInfoBar();

                for (int side = 1; side <= 8; side++)
                {
                    int pid = match[side - 1];
                    if (pid < 0)
                        continue;
                    if (mapInfo.SideCenters == null || side - 1 >= mapInfo.SideCenters.Length || mapInfo.SideCenters[side - 1] == null)
                    {
                        GameLog.Error($"PVE战斗：{side}号位没有地图中心点，跳过该玩家生成");
                        continue;
                    }

                    var p = GameManager.Instance.GetPlayer(pid);
                    var center = mapInfo.SideCenters[side - 1];
                    var cards = p.GetBattleCardList(); // AI 侧会据此重算英雄/小兵布阵，需先于小兵生成
                    SpawnSoldiersForSide(p, center, side);
                    SpawnHerosForSide(p, center, cards, side);
                    SpawnGongSummonForSide(p, center, side);
                    SpawnXiaotianQuanForSide(p, center, side);
                    CreateCastleHUD(p, center, side);
                    SpawnPveMonstersInFront(center, side + PveMonsterSideOffset);
                }
                GameLog.Debug("[BattleInit] pve monsters done");
            }
            else
            {
                for (int i = 0; i < 8; i++)
                {
                    if (match[i] >= 0)
                        GameManager.Instance.GetPlayer(match[i]).battleSide = i + 1;
                }
                SetupBattleInfoBar();
                for (int side = 1; side <= 8; side++)
                {
                    int pid = match[side - 1];
                    if (pid < 0)
                        continue;
                    if (mapInfo.SideCenters == null || side - 1 >= mapInfo.SideCenters.Length || mapInfo.SideCenters[side - 1] == null)
                        continue;
                    var p = GameManager.Instance.GetPlayer(pid);
                    var center = mapInfo.SideCenters[side - 1];
                    var cards = p.GetBattleCardList(); // AI 侧会据此重算英雄/小兵布阵，需先于小兵生成
                    SpawnSoldiersForSide(p, center, side);
                    SpawnHerosForSide(p, center, cards, side);
                    SpawnGongSummonForSide(p, center, side);
                    SpawnXiaotianQuanForSide(p, center, side);
                    CreateCastleHUD(p, center, side);
                }

                // 单数存活玩家：在 oddMonsterSide 刷一组野怪（rule0为对手、rule1为独立1v1对手，由号位奇偶决定敌我）
                if (oddMonsterSide >= 1)
                {
                    if (pveMonsterSpawns == null || pveMonsterSpawns.Count == 0)
                    {
                        GameLog.Error($"单数玩家匹配：回合{GameManager.Instance.year} SoldierList 为空，无法刷野怪");
                    }
                    else if (mapInfo.SideCenters == null || oddMonsterSide - 1 >= mapInfo.SideCenters.Length || mapInfo.SideCenters[oddMonsterSide - 1] == null)
                    {
                        GameLog.Error($"单数玩家匹配：{oddMonsterSide}号位没有地图中心点，无法刷野怪");
                    }
                    else
                    {
                        SpawnMonstersForSide(mapInfo.SideCenters[oddMonsterSide - 1], oddMonsterSide);
                        GameLog.Debug($"[匹配] 单数玩家{oddPlayerSide}号位，野怪刷{oddMonsterSide}号位");
                    }
                }
            }
        }
        else
        {
            // 调试阵容：玩家0占1号位、玩家1占2号位，武将取自 GameManager 配置的调试列表
            // 开局满MP开关由调试阵容窗口的「开局技能MP拉满」控制（默认勾选）
            CombatConst.FullMpAtBattleBegin = GameManager.Instance.debugFullMp;
            // 调试阵容同步参战号位（胜负判定依赖 player.battleSide）
            foreach (var player in GameManager.Instance.players)
                player.battleSide = 0;
            GameManager.Instance.GetPlayer(0).battleSide = 1;
            GameManager.Instance.GetPlayer(1).battleSide = 2;
            GameManager.Instance.GetPlayer(0).likeCount = 2;
            GameManager.Instance.GetPlayer(1).likeCount = 2;
            SetupBattleInfoBar();
            var center1 = mapInfo.SideCenters != null && mapInfo.SideCenters.Length > 0 ? mapInfo.SideCenters[0] : null;
            var center2 = mapInfo.SideCenters != null && mapInfo.SideCenters.Length > 1 ? mapInfo.SideCenters[1] : null;

            var p1 = GameManager.Instance.GetPlayer(0);
            var p2 = GameManager.Instance.GetPlayer(1);
            // 士兵与英雄共用同一侧占位集合，避免自动布阵时叠到同一格
            var occupied1 = new HashSet<int>();
            var occupied2 = new HashSet<int>();
            SpawnDebugSoldiers(p1, center1, GameManager.Instance.debugSoldiersSide1, 1, occupied1);
            SpawnDebugHeroes(p1, center1, GameManager.Instance.debugHeroesSide1, 1, occupied1);
            SpawnDebugSoldiers(p2, center2, GameManager.Instance.debugSoldiersSide2, 2, occupied2);
            SpawnDebugHeroes(p2, center2, GameManager.Instance.debugHeroesSide2, 2, occupied2);
            // 调试阵容同样结算工·机巧召唤：按本侧上阵"工"职业英雄数刷召唤兽（与非调试分支一致）
            SpawnGongSummonForSide(p1, center1, 1);
            SpawnGongSummonForSide(p2, center2, 2);
            SpawnXiaotianQuanForSide(p1, center1, 1);
            SpawnXiaotianQuanForSide(p2, center2, 2);
        }

    }

    // 调试阵容：按近战/远程分前后排摆入中间英雄格(HeroCells)——近战从顶排往下填(前排)，远程从底排往上填(后排)；
    // 超出9格的武将再按布阵格顺序补空位。等级取配置值(1~MaxHeroCardLevel)
    private void SpawnDebugHeroes(PlayerInfo p, Transform center, List<GameManager.DebugHeroEntry> heroes, int side, HashSet<int> occupied)
    {
        if (center == null || heroes == null)
            return;

        var melee = new List<GameManager.DebugHeroEntry>();
        var ranged = new List<GameManager.DebugHeroEntry>();
        foreach (var hero in heroes)
        {
            if (hero == null)
                continue;
            int heroId = hero.heroId;
            if (heroId <= 0 || !ConfigManager.IsHeroCard(heroId) || !HeroConfig.HasConfig(heroId))
            {
                GameLog.Error($"调试阵容非法武将ID: {heroId}(side{side})");
                continue;
            }
            if (HeroSelectionTool.IsRangedHero(HeroConfig.GetConfig(heroId)))
                ranged.Add(hero);
            else
                melee.Add(hero);
        }

        var heroCells = GameConst.HeroCells;
        // 近战：HeroCells 顶排往下填(前排)，已被士兵占用的格跳过
        int mi = 0;
        for (int ci = 0; ci < heroCells.Length && mi < melee.Count; ci++)
        {
            if (occupied.Contains(heroCells[ci]))
                continue;
            SpawnDebugHeroUnit(p, center, heroCells[ci], melee[mi], side);
            occupied.Add(heroCells[ci]);
            mi++;
        }
        // 远程：HeroCells 底排往上填(后排)
        int ri = 0;
        for (int ci = heroCells.Length - 1; ci >= 0 && ri < ranged.Count; ci--)
        {
            if (occupied.Contains(heroCells[ci]))
                continue;
            SpawnDebugHeroUnit(p, center, heroCells[ci], ranged[ri], side);
            occupied.Add(heroCells[ci]);
            ri++;
        }
        // 溢出：剩余武将按布阵格顺序补空位
        for (int pos = 0; pos < GameConst.FormationCellCount && (mi < melee.Count || ri < ranged.Count); pos++)
        {
            if (occupied.Contains(pos))
                continue;
            SpawnDebugHeroUnit(p, center, pos, mi < melee.Count ? melee[mi++] : ranged[ri++], side);
            occupied.Add(pos);
        }
    }

    // 生成一个调试武将到指定布阵格(等级取配置值并夹在 1~MaxHeroCardLevel)
    private void SpawnDebugHeroUnit(PlayerInfo p, Transform center, int pos, GameManager.DebugHeroEntry hero, int side)
    {
        int level = Mathf.Clamp(hero.level, 1, HeroSelectionTool.MaxHeroCardLevel);
        var chess = SpawnHerosForRegion(p, pos, GetFormationCellPos(center, pos), new System.Tuple<int, int>(hero.heroId, level), side);
        // 调试开局Buff：先记录待挂载条目，等 BattleBegin 全部技能结算后再施加（见 ApplyDebugBuffs）
        if (chess != null && hero.buffId > 0)
            debugBuffTargets.Add(new Tuple<Chess, GameManager.DebugHeroEntry>(chess, hero));
    }

    // 调试阵容：士兵按射程自动摆入前后排空格（近战前排 row0、远程后排 row4，行内从左到右；
    // 该行排满后依次找非英雄格、任意空格），与英雄共用 occupied 避免叠格；
    // 木桩不占布阵格，统一在阵型中心按 DummySpawnSpacing 间距横向散布
    private void SpawnDebugSoldiers(PlayerInfo p, Transform center, List<GameManager.DebugSoldierEntry> soldiers, int side, HashSet<int> occupied)
    {
        if (center == null || soldiers == null)
            return;
        var dummies = new List<GameManager.DebugSoldierEntry>();
        foreach (var soldier in soldiers)
        {
            if (soldier == null)
                continue;
            var cfg = SoldierConfig.GetConfig(soldier.soldierId);
            if (cfg == null)
            {
                GameLog.Error($"调试阵容非法士兵ID: {soldier.soldierId}(side{side})");
                continue;
            }
            if (soldier.soldierId == CombatConst.DummySoldierId)
            {
                dummies.Add(soldier);
                continue;
            }
            bool ranged = cfg.Range >= CombatConst.MeleeRange;
            int row = ranged ? GameConst.SoldierRangedRow : GameConst.SoldierMeleeRow;
            int pos = PickDebugFormationPos(occupied, row);
            if (pos < 0)
            {
                GameLog.Warn($"调试阵容：side{side} 布阵格已满，士兵 {cfg.Name}({soldier.soldierId}) 未生成");
                continue;
            }
            occupied.Add(pos);
            SpawnDebugSoldierUnit(p, pos, GetFormationCellPos(center, pos), soldier, side);
        }
        SpawnDebugDummies(p, center, dummies, side);
    }

    // 调试木桩：以阵型中心为基准沿横向(right)按 DummySpawnSpacing 米居中散布
    private void SpawnDebugDummies(PlayerInfo p, Transform center, List<GameManager.DebugSoldierEntry> dummies, int side)
    {
        if (dummies.Count == 0)
            return;
        Vector3 right = Vector3.ProjectOnPlane(center.right, Vector3.up).normalized;
        float half = (dummies.Count - 1) * 0.5f;
        for (int i = 0; i < dummies.Count; i++)
        {
            Vector3 spawnPos = center.position + right * ((i - half) * DummySpawnSpacing);
            SpawnDebugSoldierUnit(p, -1, spawnPos, dummies[i], side);
        }
    }

    // 生成一个调试士兵到指定位置；木桩标记为固定靶（血量/攻防全部取自 SoldierConfig），初始生命为最大生命的90%
    private void SpawnDebugSoldierUnit(PlayerInfo p, int posId, Vector3 spawnPos, GameManager.DebugSoldierEntry soldier, int side)
    {
        var chess = SpawnUnitsForRegion(p, soldier.soldierId, posId, spawnPos, side, p != null ? p.imgPath : "");
        if (chess == null)
            return;
        if (soldier.soldierId == CombatConst.DummySoldierId)
        {
            chess.isDummy = true;
            chess.hp = Mathf.RoundToInt(chess.maxHp * DummyInitialHpRate);
        }
    }

    // 为调试士兵挑布阵空格：优先指定行，其次非英雄格，最后任意空格；全满返回 -1
    private int PickDebugFormationPos(HashSet<int> occupied, int preferredRow)
    {
        var size = GameConst.FormationGridSize;
        for (int col = 0; col < size; col++)
        {
            int pos = preferredRow * size + col;
            if (!occupied.Contains(pos))
                return pos;
        }
        for (int pos = 0; pos < GameConst.FormationCellCount; pos++)
        {
            if (!occupied.Contains(pos) && !IsHeroCell(pos))
                return pos;
        }
        for (int pos = 0; pos < GameConst.FormationCellCount; pos++)
        {
            if (!occupied.Contains(pos))
                return pos;
        }
        return -1;
    }

    private static bool IsHeroCell(int pos)
    {
        var cells = GameConst.HeroCells;
        for (int i = 0; i < cells.Length; i++)
            if (cells[i] == pos)
                return true;
        return false;
    }

    // 计算布阵图中第pos格(0~24)的世界坐标：row=pos/5 从上到下，col=pos%5 从左到右
    // 布阵图最上面一行(row0)朝向 center 的 forward 方向，即布阵图正上方在地图中的朝向(Y旋转决定)
    private Vector3 GetFormationCellPos(Transform center, int pos)
    {
        int row = pos / GameConst.FormationGridSize;
        int col = pos % GameConst.FormationGridSize;
        Vector3 forward = Vector3.ProjectOnPlane(center.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(center.right, Vector3.up).normalized;
        float half = (GameConst.FormationGridSize - 1) * 0.5f;
        return center.position + forward * (row - half) * mapInfo.FormationCellSize + right * (col - half) * mapInfo.FormationCellSize;
    }

    // 生成一个势力的5个小兵：按布阵面板中小兵摆放位置生成(近战500001/远程500002 及占卜精锐500003/500004)
    private void SpawnSoldiersForSide(PlayerInfo p, Transform center, int side)
    {
        for (int i = 0; i < p.battleCards.Length; i++)
        {
            if (ConfigManager.IsSoldierUnit(p.battleCards[i]))
                SpawnUnitsForRegion(p, p.battleCards[i], i, GetFormationCellPos(center, i), side, p.imgPath);
        }
    }

    // 判断本场是否真的启用双人分屏（与 SetupBattleCameras 保持同一判定，供信息栏分栏使用）
    private bool WillUseSplitScreen(out PlayerInfo p0, out PlayerInfo p1)
    {
        p0 = null;
        p1 = null;
        if (!IsSplitScreenEnabled())
            return false;
        p0 = GameManager.Instance.GetPlayer(0);
        p1 = GameManager.Instance.GetFirstNoAiPlayer();
        if (p0 == null || p1 == null)
            return false;
        if (!p0.isHumanSeat || !p1.isHumanSeat || p0.isEliminated || p1.isEliminated)
            return false;
        if (!TryGetSideCenter(p0.battleSide, out _) || !TryGetSideCenter(p1.battleSide, out _))
            return false;
        bool vertical = MapConfig.GetConfig(mapInfo.Mapid).SplitDirection == 1;
        bool samePair = GetPairIndex(p0.battleSide) == GetPairIndex(p1.battleSide);
        if (samePair && !vertical)
        {
            GameLog.Debug($"双玩家分屏跳过：pid{p0.pid} 与 pid{p1.pid} 在同一场1v1中互相对战");
            return false;
        }
        return true;
    }

    // 团队战斗信息栏：双玩家模式 + 两队混战地图（Rule=1）时启用四栏（玩家1|对手1 + 玩家2|对手2）
    private bool WillUseTeamBattleInfo(out PlayerInfo p0, out PlayerInfo p1)
    {
        p0 = null;
        p1 = null;
        if (!IsDualPlayerMode || mapInfo == null || GameManager.Instance == null)
            return false;
        if (!MapConfig.HasConfig(mapInfo.Mapid) || MapConfig.GetConfig(mapInfo.Mapid).Rule != 1)
            return false;
        p0 = GameManager.Instance.GetPlayer(0);
        p1 = GameManager.Instance.GetFirstNoAiPlayer();
        if (p0 == null || p1 == null)
            return false;
        if (!p0.isHumanSeat || !p1.isHumanSeat || p0.isEliminated || p1.isEliminated)
            return false;
        if (p0.battleSide < 1 || p1.battleSide < 1)
            return false;
        return true;
    }

    // 配对组编号：按号位除以2同组（1/2、3/4…；PVE怪物9~16与对应玩家1~8同组）
    private int GetPairIndex(int side)
    {
        if (side < 1)
            return -1;
        if (side > PveMonsterSideOffset)
            side -= PveMonsterSideOffset;
        return (side - 1) / 2;
    }

    // 取某阵营本场匹配到的对手阵营：PVE为玩家号位±8，PVP按号位/2同组配对（1↔2、3↔4…）
    private int GetOpponentSide(int side)
    {
        if (side < 1)
            return 0;
        if (isPveRound)
        {
            if (side <= PveMonsterSideOffset)
                return side + PveMonsterSideOffset;
            return side - PveMonsterSideOffset;
        }
        if (side > PveMonsterSideOffset)
            return side - PveMonsterSideOffset;
        return side % 2 == 1 ? side + 1 : side - 1;
    }

    // 单屏默认展示阵营：优先 pid0（人类主玩家），否则第一个存活人类席位
    private int GetSingleFocusSide()
    {
        if (GameManager.Instance != null)
        {
            var p = GameManager.Instance.GetPlayer(0);
            if (p != null && p.isHumanSeat && !p.isEliminated && p.battleSide >= 1)
                return p.battleSide;
            foreach (var seat in GameManager.Instance.players)
            {
                if (seat != null && seat.isHumanSeat && !seat.isEliminated && seat.battleSide >= 1)
                    return seat.battleSide;
            }
        }
        return 1;
    }

    // 按本场是否分屏配置底部信息栏：单屏左己方右对手；分屏四栏=左半屏(己方|对手)+右半屏(己方|对手)
    private void SetupBattleInfoBar()
    {
        if (battleInfoBar == null)
        {
            GameLog.Error("战场信息栏配置失败：信息栏实例为空");
            return;
        }
        battleInfoBar.gameObject.SetActive(true);
        battleInfoBar.Reset();
        System.Array.Clear(infoColumnSides, 0, infoColumnSides.Length);

        // 四栏：分屏双人（1v1地图）或团队战斗双玩家（两队混战地图）；团队战斗对手默认取号位/2同组的配对对手，团灭后自动换其他对手
        bool splitScreen = WillUseSplitScreen(out var p0, out var p1);
        bool teamBattle = !splitScreen && WillUseTeamBattleInfo(out p0, out p1);
        if (splitScreen || teamBattle)
        {
            infoSplitMode = true;
            infoTeamBattleMode = teamBattle;
            infoColumnCount = 4;
            leftFocusSide = p0.battleSide;
            rightFocusSide = p1.battleSide;
            singleFocusSide = leftFocusSide;
            infoColumnSides[0] = leftFocusSide;
            infoColumnSides[1] = GetOpponentSide(leftFocusSide);
            infoColumnSides[2] = rightFocusSide;
            infoColumnSides[3] = GetOpponentSide(rightFocusSide);
            battleInfoBar.Configure(4);
        }
        else
        {
            infoSplitMode = false;
            infoTeamBattleMode = false;
            infoColumnCount = 2;
            singleFocusSide = GetSingleFocusSide();
            leftFocusSide = singleFocusSide;
            rightFocusSide = 0;
            infoColumnSides[0] = singleFocusSide;
            infoColumnSides[1] = GetOpponentSide(singleFocusSide);
            battleInfoBar.Configure(2);
        }
        ApplyBattleInfoColumnColors();
    }

    // 按栏位所属玩家的颜色给信息栏各栏底色上色（压低饱和度，方便区分武将归属）
    private void ApplyBattleInfoColumnColors()
    {
        if (battleInfoBar == null)
            return;
        for (int col = 0; col < infoColumnCount; col++)
        {
            var player = FindPlayerBySide(infoColumnSides[col]);
            Color color = player != null
                ? SysColor.Player.GetColumnBg(player.lineColor)
                : SysColor.Player.ColumnBgNeutral;
            battleInfoBar.SetColumnBgColor(col, color);
        }
    }

    // 按当前栏位阵营重建全部英雄行（切镜头/切观战目标时调用）
    private void RebuildBattleInfoColumns()
    {
        if (battleInfoBar == null)
            return;
        ApplyBattleInfoColumnColors();
        battleInfoBar.ResetRows();
        foreach (var chess in chessList)
        {
            if (chess != null)
                chess.heroInfos.Clear();
        }
        PopulateBattleInfoRows();
        ApplyBattleInfoBaselines();
    }

    // 遍历英雄单位为信息栏各栏创建英雄行，并回填当前属性与血量
    private void PopulateBattleInfoRows()
    {
        if (battleInfoBar == null)
            return;
        foreach (var chess in chessList)
        {
            if (chess == null || !chess.isHero || chess.isShadow || chess.heroId <= 0)
                continue;
            for (int col = 0; col < infoColumnCount; col++)
            {
                if (infoColumnSides[col] != chess.side)
                    continue;
                var heroInfo = battleInfoBar.AddHero(col, chess.heroId, chess.level);
                chess.AddHeroInfo(heroInfo);
            }
        }
        foreach (var chess in chessList)
        {
            if (chess == null || !chess.isHero || chess.isShadow)
                continue;
            chess.RefreshHeroAttr();
            chess.RefreshHeroHpInfo();
        }
    }

    // 为每个配对组（己方+对手两栏）计算平均攻击/平均生命，作为英雄评级基准
    private void ApplyBattleInfoBaselines()
    {
        if (battleInfoBar == null)
            return;
        // 先回填最新属性/血量（职业连锁/羁绊/开局Buff可能已改动攻防与生命上限）
        foreach (var chess in chessList)
        {
            if (chess == null || !chess.isHero || chess.isShadow)
                continue;
            chess.RefreshHeroAttr();
            chess.RefreshHeroHpInfo();
        }
    }

    // 刷新各栏小兵汇总 cell：只统计非英雄、非影分身的单位
    private void UpdateBattleInfoSoldierBars()
    {
        if (battleInfoBar == null || !battleInfoBar.gameObject.activeSelf)
            return;
        for (int col = 0; col < infoColumnCount; col++)
        {
            int side = infoColumnSides[col];
            int curHp = 0;
            int maxHp = 0;
            int alive = 0;
            int total = 0;
            int soldierId = 0;
            if (side > 0)
            {
                foreach (var chess in chessList)
                {
                    if (chess == null || chess.isHero || chess.isShadow || chess.side != side)
                        continue;
                    total++;
                    if (chess.hp > 0)
                        alive++;
                    if (soldierId <= 0)
                        soldierId = chess.soldierId;
                    maxHp += chess.maxHp;
                    curHp += Mathf.Max(0, chess.hp);
                }
            }
            battleInfoBar.SetSoldierData(col, alive, total, curHp, maxHp, soldierId);
        }
    }

    private void SpawnHerosForSide(PlayerInfo p, Transform center, List<System.Tuple<int, int>> cards, int side)
    {
        for (int i = 0; i < cards.Count && i < GameConst.FormationCellCount; i++)
        {
            if (cards[i] == null || !ConfigManager.IsHeroCard(cards[i].Item1))
                continue;
            SpawnHerosForRegion(p, i, GetFormationCellPos(center, i), cards[i], side);
        }
    }

    // 工·机巧召唤：在创建小兵后按本侧上阵的"工"职业英雄数(1~5)定档，
    // 写死在该侧布阵空格上刷召唤单位（近战前排/远程后排，按单位射程划分随机空格）。
    private void SpawnGongSummonForSide(PlayerInfo p, Transform center, int side)
    {
        if (center == null)
            return;
        var units = GetUnitsMySide(side);
        int gongCount = 0;
        foreach (var u in units)
        {
            if (u == null || !u.isHero || u.hp <= 0) continue;
            var heroCfg = HeroConfig.GetConfig(u.heroId);
            var jobCfg = ConfigManager.GetJobConfig(heroCfg.Job);
            if (jobCfg != null && jobCfg.NameS == "工") gongCount++;
        }
        if (gongCount <= 0)
            return;
        var lv = Mathf.Min(gongCount, 5);

        // 已占用布阵格（士兵/英雄），召唤单位落在空格上
        var occupied = new HashSet<int>();
        foreach (var u in units)
            if (u != null && u.pos >= 0 && u.pos < GameConst.FormationCellCount)
                occupied.Add(u.pos);

        var spawnList = BuildGongSummonList(lv);
        var img = p != null ? p.imgPath : "";
        foreach (var item in spawnList)
        {
            var cfg = SoldierConfig.GetConfig(item.Item1);
            // row0=最贴敌方(前)，row4=最靠己方(后)：远程站后排(row3~4)，近战站前排(row0~1)，中间row2应急
            int rowMin, rowMax;
            if (cfg.Range >= 30) { rowMin = 3; rowMax = 4; }
            else { rowMin = 0; rowMax = 1; }

            for (var c = 0; c < item.Item2; c++)
            {
                int pos;
                if (!TryPickFreePos(occupied, rowMin, rowMax, out pos)
                    && !TryPickFreePos(occupied, 0, GameConst.FormationGridSize - 1, out pos))
                    continue;
                occupied.Add(pos);
                SpawnUnitsForRegion(p, item.Item1, pos, GetFormationCellPos(center, pos), side, img);
            }
        }
    }

    // ---- 专属道具·哮天犬（杨戬） ----
    /// <summary>杨戬专属道具·哮天犬（ItemConfig Id）：装备后开战召唤"哮天犬"兵种</summary>
    private const int XiaotianQuanItemId = 409009;
    /// <summary>哮天犬兵种Id（SoldierConfig）：基础属性走配表，攻击/生命按 PlayerLevelConfig.SummonCoef 随玩家等级成长</summary>
    private const int XiaotianQuanSoldierId = 502006;

    // 哮天犬召唤：装备了该道具的一侧，开战时在布阵空格上召唤对应数量的哮天犬（近战站前排），
    // 攻击/生命 = SoldierConfig 基础值 × 玩家当前等级的召唤物属性系数
    private void SpawnXiaotianQuanForSide(PlayerInfo p, Transform center, int side)
    {
        if (center == null || p == null || p.items == null)
            return;

        int count = 0;
        foreach (var slot in p.items)
        {
            if (slot != null && slot.HeroId != 0 && slot.ItemId == XiaotianQuanItemId)
                count++;
        }
        if (count <= 0)
            return;

        float coef = 1f;
        if (PlayerLevelConfig.HasConfig(p.level))
            coef = PlayerLevelConfig.GetConfig(p.level).SummonCoef;
        else
            GameLog.Error($"哮天犬召唤：PlayerLevelConfig 缺少等级{p.level}配置，属性系数按1处理");

        var occupied = new HashSet<int>();
        foreach (var u in GetUnitsMySide(side))
            if (u != null && u.pos >= 0 && u.pos < GameConst.FormationCellCount)
                occupied.Add(u.pos);

        for (int i = 0; i < count; i++)
        {
            int pos;
            if (!TryPickFreePos(occupied, 0, 1, out pos)
                && !TryPickFreePos(occupied, 0, GameConst.FormationGridSize - 1, out pos))
            {
                GameLog.Warn($"哮天犬召唤：玩家{p.pid} 布阵无空格，少召唤1只");
                return;
            }
            occupied.Add(pos);
            SpawnUnitsForRegion(p, XiaotianQuanSoldierId, pos, GetFormationCellPos(center, pos), side, "", coef);
            GameLog.Debug($"哮天犬召唤：玩家{p.pid} 等级{p.level} 属性系数{coef:F2}");
        }
    }

    // 在指定行范围内挑选一个未被占用的随机布阵格(pos=row*5+col)，范围无空位返回false
    private bool TryPickFreePos(HashSet<int> occupied, int rowMin, int rowMax, out int pos)
    {
        var size = GameConst.FormationGridSize;
        var candidates = new List<int>();
        for (var row = rowMin; row <= rowMax; row++)
            for (var col = 0; col < size; col++)
            {
                var gridPos = row * size + col;
                if (!occupied.Contains(gridPos))
                    candidates.Add(gridPos);
            }
        if (candidates.Count == 0)
        {
            pos = -1;
            return false;
        }
        pos = candidates[SysRandom.Range(0, candidates.Count)];
        return true;
    }

    // 工·机巧各档位(工英雄数1~5)召唤单位硬编码：木牛流马=肉盾(近战前排)，喷火兽=远程火DPS(后排)，辅助=加buff(近战)
    private List<System.Tuple<int, int>> BuildGongSummonList(int lv)
    {
        var list = new List<System.Tuple<int, int>>();
        switch (lv)
        {
            case 1:
                list.Add(System.Tuple.Create(502001, 1)); // 木牛流马lv1
                break;
            case 2:
                list.Add(System.Tuple.Create(502002, 1)); // 木牛流马lv2
                break;
            case 3:
                list.Add(System.Tuple.Create(502002, 1)); // 木牛流马lv2
                list.Add(System.Tuple.Create(502003, 1)); // 喷火兽lv1
                break;
            case 4:
                list.Add(System.Tuple.Create(502002, 1)); // 双木牛流马lv2
                list.Add(System.Tuple.Create(502005, 1)); // 喷火兽lv2
                break;
            case 5:
                list.Add(System.Tuple.Create(502002, 1)); // 双木牛流马lv2
                list.Add(System.Tuple.Create(502005, 1)); // 喷火兽lv2
                list.Add(System.Tuple.Create(502004, 1)); // 辅助
                break;
        }
        return list;
    }

    public Chess SpawnUnitsForRegion(PlayerInfo p, int soldierId, int posId, UnityEngine.Vector3 spawnPos, int side, string imgPath, float statCoef = 1f)
    {
        var soldierConfig = SoldierConfig.GetConfig(soldierId);
        GameObject unitPrefab = Resources.Load<GameObject>("Prefabs/Battles/" + soldierConfig.Model);

        // 实例化单位
        GameObject unitInstance = Instantiate(unitPrefab, spawnPos, Quaternion.identity, Units.transform);

        unitInstance.name = $"UnitBing_{side}_{idCounter}";
        unitInstance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        // 获取并初始化Chess组件
        Chess chessComponent = unitInstance.GetComponent<Chess>();
        if (chessComponent != null)
        {
            chessComponent.id = idCounter;
            chessComponent.isHero = false;
            chessComponent.side = side;
            // 兵种配置了 Img（如机巧召唤的木牛流马/喷火兽/机巧辅助）时优先用该贴图，否则沿用玩家头像
            chessComponent.chessName = string.IsNullOrEmpty(soldierConfig.Img) ? imgPath : soldierConfig.Img;
            chessComponent.maxHp = Mathf.RoundToInt(soldierConfig.Hp * statCoef);
            chessComponent.moveSpeed = soldierConfig.MoveSpeed;
            chessComponent.attackRange = soldierConfig.Range;
            chessComponent.atk = Mathf.RoundToInt(soldierConfig.Atk * statCoef);
            chessComponent.attackSpeed = soldierConfig.AtkSpeed / 30f; // 攻速值→每秒攻击次数（30=1次/秒；攻速20=1.5秒/次，15=2秒/次）
            chessComponent.missileSpeed = soldierConfig.MissileSpeed;
            chessComponent.missileHight = soldierConfig.MissileHight;
            chessComponent.armor = soldierConfig.Armor;
            chessComponent.magicRes = soldierConfig.MagicRes;
            chessComponent.isFakeHero = soldierConfig.Model == "UnitHero";

            chessComponent.hitEffect = soldierConfig.HitEffect;
            chessComponent.soldierId = soldierId;
            chessComponent.playerId = p.pid;
            // 场外科技树“士兵”天赋：只加真正的士兵，在 Init 记录生命基准前叠加
            StudentManager.ApplySoldierBonuses(p, chessComponent);
            chessComponent.Init(p.pid, posId, p.lineColor);
        }
        else
        {
            GameLog.Error("Chess component not found on UnitBing prefab");
        }
        AddChess(chessComponent);

        idCounter++;

        return chessComponent;
    }

    // 解析PVE怪物布阵配置"怪物id;布阵格|怪物id;布阵格"（布阵格0~24：0=左上，24=右下）
    private List<System.Tuple<int, int>> ParsePveMonsterSpawns(string cfg)
    {
        var result = new List<System.Tuple<int, int>>();
        if (string.IsNullOrEmpty(cfg))
            return result;
        foreach (var seg in cfg.Split('|'))
        {
            var parts = seg.Split(';');
            if (parts.Length != 2)
                continue;
            int id, pos;
            if (!int.TryParse(parts[0].Trim(), out id) || !int.TryParse(parts[1].Trim(), out pos))
                continue;
            if (pos < 0 || pos >= GameConst.FormationCellCount)
                continue;
            result.Add(System.Tuple.Create(id, pos));
        }
        return result;
    }

    // 解析回合可刷地图权重"地图英文名:权重,地图英文名:权重"（与 SkillConfig 数值槽 k:v、ItemConfig 掉落权重同一套解析口径：
    // 逗号分隔、键值冒号、相对权重、≤0 不参与），按权重随机返回一个地图Id；无有效条目时记录错误并回退地图1。
    private int RollMapId(string cfg)
    {
        var entries = new List<KeyValuePair<int, int>>();
        int totalWeight = 0;
        if (!string.IsNullOrEmpty(cfg))
        {
            foreach (var seg in cfg.Split(new[] { ',', '，' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var s = seg.Trim();
                int i = s.IndexOf(':');
                if (i <= 0)
                    continue;
                var nameE = s.Substring(0, i).Trim();
                int weight;
                if (!int.TryParse(s.Substring(i + 1).Trim(), out weight) || weight <= 0)
                    continue;
                var mapCfg = MapConfig.GetConfigByNameE(nameE);
                entries.Add(new KeyValuePair<int, int>(mapCfg.Id, weight));
                totalWeight += weight;
            }
        }
        if (totalWeight <= 0)
        {
            GameLog.Error($"GameRoundConfig.MapWeights 无有效地图权重（{cfg}），回退地图1");
            return 1;
        }
        int roll = SysRandom.Range(0, totalWeight);
        foreach (var entry in entries)
        {
            roll -= entry.Value;
            if (roll < 0)
                return ReplaceFfaMap(entry.Key);
        }
        return ReplaceFfaMap(entries[entries.Count - 1].Key);
    }

    // 不开乱战模式：抽到 rule2 乱战地图时用 4v4 地图代替
    private int ReplaceFfaMap(int mapId)
    {
        var cfg = MapConfig.GetConfig(mapId);
        if (cfg == null || cfg.Rule != 2)
            return mapId;
        MapConfig fallback = null;
        foreach (var m in MapConfig.ConfigList)
        {
            if (m == null || m.Rule != 1)
                continue;
            if (m.NameE == "forest4v4")
            {
                fallback = m;
                break;
            }
            if (fallback == null)
                fallback = m;
        }
        if (fallback == null)
        {
            GameLog.Error($"不开乱战模式：地图{cfg.NameE}({mapId})为乱战但缺少4v4替代地图配置，仍使用原地图");
            return mapId;
        }
        GameLog.Debug($"不开乱战模式：地图{cfg.NameE}({mapId})替换为4v4地图{fallback.NameE}({fallback.Id})");
        return fallback.Id;
    }

    // PVE：按回合配置的怪物布阵在怪物号位生成（每只在配置指定的5x5布阵格上）
    private void SpawnMonstersForSide(Transform center, int side)
    {
        if (pveMonsterSpawns == null)
            return;
        foreach (var spawn in pveMonsterSpawns)
            SpawnMonsterForRegion(spawn.Item1, spawn.Item2, GetFormationCellPos(center, spawn.Item2), side);
    }

    // PVE：在玩家阵型中心正前方 PveMonsterSpawnDistance 米处生成该玩家专属的一组怪物。
    // 玩家阵型的"前方"为 -center.forward（布阵图 row0 朝敌方），怪物阵型中心朝向玩家，便于双方接战。
    private void SpawnPveMonstersInFront(Transform playerCenter, int monsterSide)
    {
        if (playerCenter == null || pveMonsterSpawns == null || pveMonsterSpawns.Count == 0)
            return;

        Vector3 forward = Vector3.ProjectOnPlane(playerCenter.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;
        forward.Normalize();

        var monsterCenterObj = new GameObject("PveMonsterCenter_" + monsterSide);
        var monsterCenter = monsterCenterObj.transform;
        monsterCenter.SetParent(Units.transform, false);
        monsterCenter.position = playerCenter.position - forward * PveMonsterSpawnDistance;
        monsterCenter.rotation = Quaternion.LookRotation(-forward, Vector3.up);

        SpawnMonstersForSide(monsterCenter, monsterSide);
    }

    // 生成一只PVE怪物：归属虚拟玩家999(PlayerConfig"怪物"，无PlayerInfo实体，不参与PVP匹配)，贴图用SoldierConfig.Img，死亡时按IsDrop从道具掉落池随机掉落给配对玩家
    private Chess SpawnMonsterForRegion(int soldierId, int posId, UnityEngine.Vector3 spawnPos, int side)
    {
        var soldierConfig = SoldierConfig.GetConfig(soldierId);
        // 怪物随回合成长：配置表只提供基础值（AtkP/HpP 均为0），按当前回合叠加线性系数
        int round = Mathf.Max(1, GameManager.Instance.year);
        float roundScale = 1f + MonsterRoundGrowthPerRound * (round - 1);
        GameObject unitPrefab = Resources.Load<GameObject>("Prefabs/Battles/" + soldierConfig.Model);

        GameObject unitInstance = Instantiate(unitPrefab, spawnPos, Quaternion.identity, Units.transform);
        unitInstance.name = $"UnitMonster_{side}_{idCounter}";
        unitInstance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        Chess chessComponent = unitInstance.GetComponent<Chess>();
        if (chessComponent != null)
        {
            chessComponent.id = idCounter;
            chessComponent.isHero = false;
            chessComponent.side = side;
            // 怪物模型不显示玩家头像，显示SoldierConfig.Img配置的贴图
            chessComponent.chessName = soldierConfig.Img != null ? soldierConfig.Img : "";
            chessComponent.maxHp = (int)(soldierConfig.Hp * roundScale);
            chessComponent.moveSpeed = soldierConfig.MoveSpeed;
            chessComponent.attackRange = soldierConfig.Range;
            chessComponent.atk = (int)(soldierConfig.Atk * roundScale);
            chessComponent.attackSpeed = soldierConfig.AtkSpeed / 30f;
            chessComponent.missileSpeed = soldierConfig.MissileSpeed;
            chessComponent.missileHight = soldierConfig.MissileHight;
            chessComponent.armor = soldierConfig.Armor;
            chessComponent.magicRes = soldierConfig.MagicRes;
            chessComponent.isFakeHero = soldierConfig.Model == "UnitHero";
            chessComponent.hitEffect = soldierConfig.HitEffect;
            chessComponent.soldierId = soldierId;
            chessComponent.playerId = PlayerBook.MonsterPlayerId;
            chessComponent.Init(PlayerBook.MonsterPlayerId, posId, Color.red);
        }
        else
        {
            GameLog.Error("Chess component not found on monster prefab");
        }
        AddChess(chessComponent);

        idCounter++;

        return chessComponent;
    }

    private Chess SpawnHerosForRegion(PlayerInfo p, int posId, UnityEngine.Vector3 spawnPos, System.Tuple<int, int> heroData, int side)
    {
        var heroConfig = HeroConfig.GetConfig(heroData.Item1);
        GameObject heroPrefab = Resources.Load<GameObject>("Prefabs/Battles/UnitHero");

        // 实例化单位
        GameObject unitInstance = Instantiate(heroPrefab, spawnPos, Quaternion.identity, Units.transform);
        unitInstance.name = $"Hero_{side}_{idCounter}";
        unitInstance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        // 获取并初始化Chess组件
        Chess chessComponent = unitInstance.GetComponent<Chess>();
        if (chessComponent != null)
        {
            chessComponent.id = idCounter;
            chessComponent.isHero = true;
            chessComponent.heroId = (int)heroConfig.Id;
            chessComponent.side = side;
            chessComponent.chessName = heroConfig.Icon;
            // 导弹速度/高度、命中特效按职业基准从 JobConfig 取（HeroConfig 不再配置）
            var jobCfg = ConfigManager.GetJobConfig(heroConfig.Job);
            chessComponent.hitEffect = jobCfg != null ? jobCfg.HitEffect : "";
            chessComponent.missileSpeed = jobCfg != null ? jobCfg.MissileSpeed : 0;
            chessComponent.missileHight = jobCfg != null ? jobCfg.MissileHight : 0f;

            // 战场信息栏：同一英雄可能同时出现在多个栏（分屏同场互打时左右半屏镜像）
            if (battleInfoBar != null)
            {
                for (int col = 0; col < infoColumnCount; col++)
                {
                    if (infoColumnSides[col] != side)
                        continue;
                    var heroInfo = battleInfoBar.AddHero(col, (int)heroConfig.Id, heroData.Item2);
                    chessComponent.AddHeroInfo(heroInfo);
                }
            }
            chessComponent.playerId = p.pid;
            chessComponent.CheckInitAttr(p, heroData.Item2);
            chessComponent.Init(p.pid, posId, p.lineColor);
            // 可以在这里设置其他必要的初始化参数
        }
        else
        {
            GameLog.Error("Chess component not found on UnitBing prefab");
        }
        AddChess(chessComponent);
        idCounter++;

        return chessComponent;
    }


    // 创建城堡HUD（位置跟随阵营城堡）
    private void CreateCastleHUD(PlayerInfo p, Transform center, int side)
    {
        // 加载Hud预制体
        GameObject hudPrefab = Resources.Load<GameObject>("Prefabs/HudCastle");

        // 实例化HUD对象
        GameObject hudObj = Instantiate(hudPrefab, HudNode.transform);
        hudObj.name = "CastleHUD";

        // 获取CastleHUD组件
        var hud = hudObj.GetComponent<CastleHUD>();
        if (hud == null)
        {
            GameLog.Error("CastleHUD component not found on Hud.prefab");
            return;
        }

        // 初始化血条显示：HUD锚定该阵营的城堡
        GameObject castle = GetCastle(side);
        hud.Init(p, castle != null ? castle.transform : null, center, side);
        p.castleHUD = hud;
    }

    /// <summary>
    /// 玩家自己的战斗是否已全部分出胜负：所有本场参战的人类玩家（分屏双人时为两场）都结束才算。
    /// 已淘汰/本场未参战的玩家不参与判定；某方无存活敌方（赢了）或己方全灭（输了）都算该场结束。
    /// </summary>
    private bool AreHumanBattlesOver()
    {
        if (GameManager.Instance == null || GameManager.Instance.players == null)
            return false;

        bool anyHumanInBattle = false;
        foreach (var player in GameManager.Instance.players)
        {
            if (player == null || !player.isHumanSeat || player.isEliminated)
                continue;
            int side = player.battleSide;
            if (side < 1 || side > sideBattleOver.Length)
                continue;
            if (!sideHadUnits[side - 1])
                continue; // 本场没参战（无单位），不存在"战斗结束"

            anyHumanInBattle = true;
            if (!sideBattleOver[side - 1] && !sideDefeated[side - 1])
                return false; // 还有人类玩家的战斗在进行
        }
        return anyHumanInBattle;
    }

    /// <summary>玩家自己的战斗结束后，把剩余（其他玩家/AI）战斗整体加速进行，减少观战等待</summary>
    private void UpdateRemainingBattleSpeed()
    {
        if (remainingBattleSpeedApplied || !AreHumanBattlesOver())
            return;
        remainingBattleSpeedApplied = true;
        Time.timeScale = RemainingBattleSpeed;
        GameLog.Info($"玩家战斗已全部结束，剩余战斗加速{RemainingBattleSpeed}倍进行");
    }

    /// <summary>恢复时间流速：战斗结束/新一场开局时调用（剩余战斗加速可能已生效）</summary>
    private void ResetRemainingBattleSpeed()
    {
        if (!remainingBattleSpeedApplied)
            return;
        remainingBattleSpeedApplied = false;
        Time.timeScale = 1f;
        GameLog.Info("恢复时间流速");
    }

    private IEnumerator GameUpdate()
    {
        yield return new WaitForSeconds(0.5f);
        while (!gameFinish)
        {
            yield return new WaitForSeconds(0.05f);
            // 快照后遍历：避免单位在 LogicUpdate 中召唤新单位时改动 chessList，同时复用缓冲不产生每帧分配
            updateSnapshot.Clear();
            updateSnapshot.AddRange(chessList);
            foreach (var chess in updateSnapshot)
            {
                if (chess != null && chess.hp > 0)
                    chess.LogicUpdate(0.05f);
            }
            // 疲劳结算：超时后每间隔对全体英雄施加递增真实伤害
            FatigueManager.Tick(0.05f);

            // 按玩家战斗刷新表现层可见性：场外战斗不再创建飘字/特效/动画/音效等
            RefreshPresentationVisibility();

            // 底部信息栏：小兵总血条定时刷新；当前观看的战斗结束后自动切到下一场仍在进行的战斗
            soldierBarTimer += 0.05f;
            if (soldierBarTimer >= SoldierBarRefreshInterval)
            {
                soldierBarTimer = 0f;
                UpdateBattleInfoSoldierBars();
                UpdateBattleInfoAutoSwitch();
            }

            // 玩家自己的战斗（分屏双人时为两场）全部分出胜负后，剩余其他战斗加速进行
            UpdateRemainingBattleSpeed();
        }

        {
            // 前台战斗结束：后台组统一按「战力 + 羁绊修正」结算（胜负/扣血/战绩/经验与前台同口径）
            // 后台组为空时也会清空上一场的后台结算记录
            int rule = (mapInfo != null && MapConfig.HasConfig(mapInfo.Mapid)) ? MapConfig.GetConfig(mapInfo.Mapid).Rule : 0;
            var backgroundPids = GameManager.Instance.HasDebugLineup() ? null : GameManager.Instance.backgroundGroupPids;
            BackgroundBattleSimulator.Simulate(backgroundPids, isPveRound, rule);

            // 全场结束：恢复时间流速，后续掉落/结算表现按正常速度播放
            ResetRemainingBattleSpeed();

            // 怪物掉落包变成卡牌飞向玩家头像，全部到达后等2秒再出结算界面
            if (bagDrops.Count > 0)
            {
                yield return MoveBagDropsToPlayers();
                yield return new WaitForSeconds(2f);
            }

            // PVE：所有存活玩家都参与战斗，怪物掉落按配对发放给各自玩家（人类与 AI 一致）
            if (hasWin)
                textRestart.text = "你获胜了!!!";
            else
                textRestart.text = "你输了!!!";

            // 战斗结束按胜负播放音效
            GameManager.Instance.PlaySound(hasWin ? "Sounds/win" : "Sounds/loss");

            // 销毁之前的结果单元格
            foreach (GameObject cell in battleResultCells)
            {
                if (cell != null)
                {
                    Destroy(cell);
                }
            }
            battleResultCells.Clear();

            // 为每个玩家创建结果单元格；团队模式一个小队一行（两个头像合并显示）
            if (BattleResultCellPrefab != null)
            {
                int[] match = GetMatch();
                // 结算面板包含前台参赛玩家与后台组（后台只有胜负+扣血+战果分，没有战斗表现）
                var resultPids = match.Where(id => id >= 0).ToList();
                foreach (int backPid in BackgroundBattleSimulator.LastResultPids)
                {
                    if (!resultPids.Contains(backPid))
                        resultPids.Add(backPid);
                }
                // 前台8人 + 后台组可能超过8行：列表放进滚动区域，行高与单元格尺寸保持固定，人多时滚动查看
                bool useScroll = BattleResultScroll != null && BattleResultScroll.content != null;
                if (!useScroll)
                    GameLog.Warn("结算列表未引用 ResultScroll（BattleResultScroll 为空），退回面板内固定布局，人多时会超出面板");
                Transform listParent = useScroll ? BattleResultScroll.content : BattleResultPanel.transform;
                int rowCount = 0;

                if (GameManager.Instance.teamMode)
                {
                    var teamGroups = new List<List<int>>();
                    var teamIndexByKey = new Dictionary<int, int>();
                    foreach (int pid in resultPids)
                    {
                        var p = GameManager.Instance.GetPlayer(pid);
                        if (p == null)
                            continue;
                        int key = p.teamId >= 0 ? p.teamId : -1000 - p.pid;
                        if (!teamIndexByKey.TryGetValue(key, out int idx))
                        {
                            idx = teamGroups.Count;
                            teamIndexByKey[key] = idx;
                            teamGroups.Add(new List<int>());
                        }
                        if (!teamGroups[idx].Contains(pid))
                            teamGroups[idx].Add(pid);
                    }
                    // 确保存活队友同处一行（正常分组已整队入组）
                    foreach (var p in GameManager.Instance.players)
                    {
                        if (p == null || p.isEliminated)
                            continue;
                        int key = p.teamId >= 0 ? p.teamId : -1000 - p.pid;
                        if (teamIndexByKey.TryGetValue(key, out int idx) && !teamGroups[idx].Contains(p.pid))
                            teamGroups[idx].Add(p.pid);
                    }
                    teamGroups = teamGroups
                        .OrderByDescending(g => g.Sum(id => GameManager.Instance.GetPlayer(id)?.mark ?? 0))
                        .ThenBy(g => g.Min())
                        .ToList();
                    rowCount = teamGroups.Count;

                    for (int i = 0; i < teamGroups.Count; i++)
                    {
                        var members = teamGroups[i]
                            .Select(id => GameManager.Instance.GetPlayer(id))
                            .Where(p => p != null)
                            .ToList();
                        GameObject cell = Instantiate(BattleResultCellPrefab, listParent);
                        cell.transform.localScale = Vector3.one;

                        RectTransform rectTransform = cell.GetComponent<RectTransform>();
                        if (rectTransform != null)
                        {
                            rectTransform.anchoredPosition = useScroll
                                ? new Vector2(BattleResultContentWidth * 0.5f, -BattleResultRowHeight * 0.5f - i * BattleResultRowHeight)
                                : new Vector2(302, -120 - i * BattleResultRowHeight);
                        }

                        BattleResultCellControl cellControl = cell.GetComponent<BattleResultCellControl>();
                        if (cellControl != null)
                        {
                            int score = 0;
                            foreach (int pid in teamGroups[i])
                            {
                                int memberScore = BackgroundBattleSimulator.LastKillMarks.ContainsKey(pid)
                                    ? BackgroundBattleSimulator.GetKillMark(pid)
                                    : (pid < killMark.Length ? killMark[pid] : 0);
                                score += memberScore;
                            }
                            cellControl.SetTeamData(members, i + 1, score);
                        }
                        battleResultCells.Add(cell);
                    }
                }
                else
                {
                    // 根据玩家的 mark（生命值）排序（-1号位为空/已淘汰，不显示）
                    var sortedPlayers = resultPids
                        .Select(id => new { Id = id, Mark = GameManager.Instance.GetPlayer(id)?.mark ?? 0 })
                        .OrderByDescending(p => p.Mark)
                        .Select(p => p.Id)
                        .ToArray();
                    rowCount = sortedPlayers.Length;
                    for (int i = 0; i < sortedPlayers.Length; i++)
                    {
                        int playerId = sortedPlayers[i];
                        // 创建结果单元格
                        GameObject cell = Instantiate(BattleResultCellPrefab, listParent);
                        cell.transform.localScale = Vector3.one;

                        // 设置位置：滚动区域内以内容左上角为原点、水平居中；未配置滚动区域时沿用面板内绝对坐标
                        RectTransform rectTransform = cell.GetComponent<RectTransform>();
                        if (rectTransform != null)
                        {
                            rectTransform.anchoredPosition = useScroll
                                ? new Vector2(BattleResultContentWidth * 0.5f, -BattleResultRowHeight * 0.5f - i * BattleResultRowHeight)
                                : new Vector2(302, -120 - i * BattleResultRowHeight);
                        }

                        // 获取并设置单元格数据
                        BattleResultCellControl cellControl = cell.GetComponent<BattleResultCellControl>();
                        if (cellControl != null)
                        {
                            var player = GameManager.Instance.GetPlayer(playerId);
                            if (player != null)
                            {
                                int score = playerId < killMark.Length ? killMark[playerId] : 0;
                                if (BackgroundBattleSimulator.LastKillMarks.ContainsKey(playerId))
                                    score = BackgroundBattleSimulator.GetKillMark(playerId);
                                cellControl.SetData(player, i + 1, score);
                            }
                        }

                        // 添加到维护列表
                        battleResultCells.Add(cell);
                    }
                }

                // 内容区高度按行数撑开，超出可视区域时由 ScrollRect 提供滚动，并回到列表顶部
                if (useScroll)
                {
                    RectTransform contentRect = BattleResultScroll.content;
                    contentRect.sizeDelta = new Vector2(contentRect.sizeDelta.x, rowCount * BattleResultRowHeight);
                    contentRect.anchoredPosition = Vector2.zero;
                }
            }
            buttonInfo.gameObject.SetActive(true);
            // 获取RectTransform组件并设置宽度
            RectTransform battleResultRect = BattleResultPanel.GetComponent<RectTransform>();
            battleResultRect.sizeDelta = new Vector2(650, battleResultRect.sizeDelta.y);
            BattleResultPanel.gameObject.SetActive(true);
        }
    }

    // 战斗结束：怪物掉落包变成卡牌飞向获得玩家的头像
    private IEnumerator MoveBagDropsToPlayers()
    {
        Canvas canvas = FindObjectOfType<Canvas>();
        RectTransform canvasRect = canvas.transform as RectTransform;
        var movingCardPrefab = Resources.Load<GameObject>("Prefabs/MovingCard");

        var cards = new List<GameObject>();
        var targets = new List<Vector2>();

        foreach (var drop in bagDrops)
        {
            var bag = drop.Item1;
            var player = drop.Item2;
            if (bag == null || player == null)
                continue;

            // 起点：掉落包世界坐标 → Canvas局部坐标
            Vector2 startLocalPos = TransformWorldToScreen(bag.transform.position, canvasRect);

            // 终点：玩家头像屏幕坐标 → Canvas局部坐标
            Vector2 targetScreenPoint = RectTransformUtility.WorldToScreenPoint(uiCamera, player.playerImage.transform.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, targetScreenPoint, uiCamera, out Vector2 targetLocalPos);

            // 在掉落包位置生成飞行卡牌，贴图用首个掉落物图标
            var card = Instantiate(movingCardPrefab, canvas.transform, false);
            var img = card.GetComponent<Image>();
            if (ItemConfig.HasConfig(drop.Item3))
                img.sprite = ItemIconLoader.Load(ItemConfig.GetConfig(drop.Item3).Icon);
            card.GetComponent<RectTransform>().anchoredPosition = startLocalPos;

            cards.Add(card);
            targets.Add(targetLocalPos);

            // 销毁3D掉落包模型
            Destroy(bag);
        }
        bagDrops.Clear();

        // 卡牌飞向玩家头像（DoTween 加速曲线：起步慢、越飞越快，同时逐渐缩小到50%）
        const float duration = 0.8f;
        const float shrinkScale = 0.5f;

        for (int i = 0; i < cards.Count; i++)
        {
            if (cards[i] == null)
                continue;

            RectTransform cardRect = cards[i].GetComponent<RectTransform>();
            cardRect.DOAnchorPos(targets[i], duration).SetEase(Ease.InQuad);
            cardRect.DOSizeDelta(cardRect.sizeDelta * shrinkScale, duration).SetEase(Ease.InQuad);
        }

        yield return new WaitForSeconds(duration);

        foreach (var card in cards)
        {
            if (card != null)
                Destroy(card);
        }
    }


    public void CreateAttackMissile(Chess sourceChess, Chess targetChess, string effectName)
    {
        // 首先加载导弹预制体
        Missile missilePrefab = Resources.Load<Missile>("Prefabs/MissileCom");
        
        // 实例化导弹
        var missile = Instantiate<Missile>(missilePrefab, sourceChess.transform.position, Quaternion.identity, Units.transform);
        missile.Init(sourceChess, 1, effectName);
        RegisterMissile(missile, sourceChess.side);
        missile.MoveToTarget(targetChess, sourceChess.missileSpeed, sourceChess.missileHight);
    }

    public void CreateSpellMissile(Chess sourceChess, Chess targetChess, Vector3 startPos, int skillId, int damage, string effectName, float speed = 0f, System.Action<Chess> perTargetOnHit = null, Color heroTint = default(Color), string hurtTag = "")
    {
        // 首先加载导弹预制体
        Missile missilePrefab = Resources.Load<Missile>("Prefabs/MissileCom");
        
        // 实例化导弹
        var missile = Instantiate<Missile>(missilePrefab, startPos, Quaternion.identity, Units.transform);
        missile.Init(sourceChess, 1, effectName, heroTint);
        missile.SetSkillInfo(skillId, damage);
        missile.hurtTag = hurtTag;
        RegisterMissile(missile, sourceChess.side);
        // 命中回调（如导弹型技能的推离/Buff 延后结算），未配置时命中只结算伤害与特效
        missile.perTargetOnHit = perTargetOnHit;
        // 技能配置了飞弹速度则优先使用，否则沿用单位导弹速度（不低于14）
        missile.MoveToTarget(targetChess, speed > 0f ? speed : Mathf.Max(sourceChess.missileSpeed, 14), sourceChess.missileHight);
    }    

    public void CreateSpellMissile(Chess sourceChess, Vector3 targetPos, float time, float speed, float size, int skillId, int damage, string effectName, System.Func<Chess, float> perTargetDamageMulti = null, System.Action<Chess> perTargetOnHit = null, Color heroTint = default(Color), System.Collections.Generic.HashSet<Chess> sharedHitTargets = null)
    {
        // 首先加载导弹预制体
        Missile missilePrefab = Resources.Load<Missile>("Prefabs/MissileCom");
        
        // 实例化导弹
        var missile = Instantiate<Missile>(missilePrefab, sourceChess.transform.position, Quaternion.identity, Units.transform);
        missile.Init(sourceChess, size, effectName, heroTint);
        missile.SetSkillInfo(skillId, damage);
        missile.perTargetDamageMulti = perTargetDamageMulti;
        missile.perTargetOnHit = perTargetOnHit;
        missile.sharedHitTargets = sharedHitTargets;
        RegisterMissile(missile, sourceChess.side);
        missile.MoveToDirection(targetPos, time, speed);
    }

    /// <summary>治疗飞弹：从 startPos 飞向友方 targetChess，命中时为该友军回复 heal 点生命（不结算伤害）</summary>
    public void CreateHealMissile(Chess sourceChess, Chess targetChess, Vector3 startPos, int skillId, int heal, string effectName, float speed = 0f, Color heroTint = default(Color), System.Action<Chess> onHealHit = null)
    {
        Missile missilePrefab = Resources.Load<Missile>("Prefabs/MissileCom");
        var missile = Instantiate<Missile>(missilePrefab, startPos, Quaternion.identity, Units.transform);
        missile.Init(sourceChess, 1, effectName, heroTint);
        missile.SetSkillInfo(skillId, 0);
        missile.healAmount = heal;
        missile.onHealHit = onHealHit;
        RegisterMissile(missile, sourceChess.side);
        missile.MoveToTarget(targetChess, speed > 0f ? speed : Mathf.Max(sourceChess.missileSpeed, 14), sourceChess.missileHight);
    }


    // 世界坐标转格子坐标
    public Vector2Int WorldToGridPosition(Vector3 worldPosition, bool FloorToInt)
    {
        int x = 0;
        int z = 0;
        if (FloorToInt)
        {
            x = Mathf.FloorToInt(worldPosition.x / gridCellSize) * gridCellSize;
            z = Mathf.FloorToInt(worldPosition.z / gridCellSize) * gridCellSize;
        }
        else
        {
            x = Mathf.CeilToInt(worldPosition.x / gridCellSize) * gridCellSize;
            z = Mathf.CeilToInt(worldPosition.z / gridCellSize) * gridCellSize;
        }
        return new Vector2Int(x, z);
    }

    // 检查目标位置是否可用(不会被墙阻挡)：单位间不再锁格子，由互斥力控制间距；冲刺/镜像类技能落点校验用
    public bool TryLockGridPositions(Chess unit, Vector3 targetPosition, out List<Vector2Int> requiredGrids)
    {
        // 获取单位包围盒
        var collider = unit.GetComponent<Collider>();

        // 使用GetOccupiedGrids方法获取需要锁定的格子列表
        requiredGrids = GetOccupiedGrids(targetPosition, collider, true);

        // 只要落点不踩进墙就算可用
        foreach (var gridPos in requiredGrids)
        {
            if (wallGrids.Contains(gridPos))
                return false;
        }
        return true;
    }

    public bool MoveTo(Chess unit, Vector3 targetPosition, bool isForce = false)
    {
        // 木桩固定不动：忽略技能的强制位移/拖拽
        if (unit != null && unit.isDummy)
            return false;
        // 单位移动已改为转向制(短程寻路+互斥力)，不再锁格子；技能强制位移直接落位
        // 落点高度统一贴回单位自身地面：落点若取自空中单位(跳跃/俯冲/引导起手)的位置，
        // 会把飞行高度一并复制过来，而移动/间距逻辑只改 x/z，单位会永久悬空在地面上方
        targetPosition.y = unit.baseY + unit.heightOffset;
        unit.transform.position = targetPosition;
        return true;
    }

    // 获取指定位置和碰撞体占据的所有格子
    // clampUnit=true 用于单位移动/技能落点：阻挡半径上限2格(6m)再除3，即最多占3x3格(9m)，
    // 避免英雄(碰撞体10m)占5x5格(15m)比布阵格间距(13m)还大，导致两单位稍近就互卡无法移动；墙等静态障碍不收缩
    public List<Vector2Int> GetOccupiedGrids(Vector3 position, Collider collider, bool clampUnit = false)
    {
        List<Vector2Int> occupiedGrids = new List<Vector2Int>();

        // 获取碰撞体边界
        Vector3 boundsSize = collider.bounds.size;
        Vector3 halfBounds = boundsSize / 3f;
        if (clampUnit)
        {
            halfBounds = new Vector3(
                Mathf.Min(halfBounds.x, gridCellSize * 2f / 3f),
                Mathf.Min(halfBounds.y, gridCellSize * 2f / 3f),
                Mathf.Min(halfBounds.z, gridCellSize * 2f / 3f));
        }

        // 计算边界的最小和最大世界坐标
        Vector3 minWorldPos = position - halfBounds;
        Vector3 maxWorldPos = position + halfBounds;

        // 将世界坐标转换为格子坐标
        Vector2Int minGridPos = WorldToGridPosition(minWorldPos, true);
        Vector2Int maxGridPos = WorldToGridPosition(maxWorldPos, false);

        // 遍历从最小到最大格子坐标的所有格子
        for (int x = minGridPos.x; x <= maxGridPos.x; x+= gridCellSize)
        {
            for (int z = minGridPos.y; z <= maxGridPos.y; z+= gridCellSize)
            {
                Vector2Int currentGrid = new Vector2Int(x, z);
                occupiedGrids.Add(currentGrid);
            }
        }
        
        return occupiedGrids;
    }

    // ---- 短程寻路(单位转向制移动用：墙为唯一障碍，单位间用互斥力控制间距) ----

    /// <summary>格子是否为寻路障碍(墙膨胀2格)</summary>
    public bool IsPathBlockedGrid(Vector2Int grid)
    {
        return pathBlockedGrids.Contains(grid);
    }

    /// <summary>校验某位置的单位阻挡范围是否会踩进墙(静态障碍)，寻路失效时的兜底</summary>
    public bool CheckPositionBlocked(Chess unit, Vector3 position)
    {
        var collider = unit.GetComponent<Collider>();
        if (collider == null)
            return false;
        foreach (var gridPos in GetOccupiedGrids(position, collider, true))
        {
            if (wallGrids.Contains(gridPos))
                return true;
        }
        return false;
    }

    /// <summary>短程寻路：从 from 到 to 绕过墙取下一个途经点(格子中心)；直线通畅返回null(直接朝目标走)</summary>
    /// <remarks>同目标格的单位共用一次反向 BFS 流场；流场未覆盖的起点(被墙隔断/超出预算)回退逐单位 BFS，
    /// 目标太远时在搜索预算内取"最接近目标的一步"返回；被墙围死返回null</remarks>
    public Vector3? FindMoveWaypoint(Vector3 from, Vector3 to)
    {
        int cell = gridCellSize;
        Vector2Int start = WorldToGridPosition(from, true);
        Vector2Int goal = WorldToGridPosition(to, true);
        if (start == goal)
            return null;
        // 直线通畅直接直行
        if (IsLineClear(start, goal))
            return null;

        // 共享流场：同目标格(同目标/同区域)的单位复用同一次寻路计算
        if (TryGetSharedWaypoint(start, goal, out var shared))
            return shared;

        // 兜底逐单位 BFS(4邻域)：预算内优先到达目标；到不了则记录最接近目标的可达格子作为推进方向
        // 复用容器避免每 tick 分配（findMoveWaypoint 由移动单位每帧调用）
        pathQueue.Clear();
        pathParent.Clear();
        pathParent[start] = start;
        pathQueue.Enqueue((start, 0));

        Vector2Int bestNode = start;
        int bestDist = ManhattanDist(start, goal);

        while (pathQueue.Count > 0)
        {
            var (node, depth) = pathQueue.Dequeue();
            if (node == goal)
            {
                bestNode = node;
                break;
            }
            if (depth >= CombatConst.MovePathMaxDepth)
                continue; // 超出搜索深度不再扩展
            TryNeighbor(pathQueue, pathParent, node, node.x + cell, node.y, depth, goal, ref bestNode, ref bestDist);
            TryNeighbor(pathQueue, pathParent, node, node.x - cell, node.y, depth, goal, ref bestNode, ref bestDist);
            TryNeighbor(pathQueue, pathParent, node, node.x, node.y + cell, depth, goal, ref bestNode, ref bestDist);
            TryNeighbor(pathQueue, pathParent, node, node.x, node.y - cell, depth, goal, ref bestNode, ref bestDist);
        }

        if (bestNode == start)
            return null; // 一步都走不了(被墙围死)

        // 回溯到起点，返回起点后的第一个格子中心
        Vector2Int cur = bestNode;
        while (pathParent[cur] != start)
        {
            cur = pathParent[cur];
            if (cur == start)
                return null;
        }
        return new Vector3(cur.x, 0f, cur.y);
    }

    // 共享寻路：按目标格取反向 BFS 流场，返回起点格朝目标格的下一步格子中心；流场未覆盖起点时返回 false
    private bool TryGetSharedWaypoint(Vector2Int start, Vector2Int goal, out Vector3 waypoint)
    {
        waypoint = Vector3.zero;
        if (!movePathFields.TryGetValue(goal, out var field))
        {
            if (movePathFields.Count >= MovePathShareMaxGoals)
                movePathFields.Clear();
            field = BuildMovePathField(goal);
            movePathFields[goal] = field;
        }
        if (!field.TryGetValue(start, out var next))
            return false;
        waypoint = new Vector3(next.x, 0f, next.y);
        return true;
    }

    // 反向 BFS：从目标格出发扩展可通行格，记录每个可达格朝目标格的下一步
    // 目标格即使落在墙膨胀区内也作为起点(单位可站在墙旁)：从它向可通行邻格扩展，
    // 落在流场外的起点(被墙隔断/超出 MovePathShareMaxCells 预算)由逐单位寻路兜底
    private Dictionary<Vector2Int, Vector2Int> BuildMovePathField(Vector2Int goal)
    {
        var field = new Dictionary<Vector2Int, Vector2Int>();
        pathFieldQueue.Clear();
        field[goal] = goal;
        pathFieldQueue.Enqueue(goal);
        int cell = gridCellSize;
        while (pathFieldQueue.Count > 0 && field.Count < MovePathShareMaxCells)
        {
            var node = pathFieldQueue.Dequeue();
            TryAddFieldNeighbor(field, node, node.x + cell, node.y);
            TryAddFieldNeighbor(field, node, node.x - cell, node.y);
            TryAddFieldNeighbor(field, node, node.x, node.y + cell);
            TryAddFieldNeighbor(field, node, node.x, node.y - cell);
        }
        field.Remove(goal); // 目标格自身不需要下一步(start==goal 在调用方已直接返回)
        return field;
    }

    // 流场扩展一个邻格：未访问且不在寻路障碍内才加入，下一步指向来源格(node 更靠近目标)
    private void TryAddFieldNeighbor(Dictionary<Vector2Int, Vector2Int> field, Vector2Int node, int nx, int nz)
    {
        if (field.Count >= MovePathShareMaxCells)
            return;
        var nb = new Vector2Int(nx, nz);
        if (field.ContainsKey(nb) || IsPathBlockedGrid(nb))
            return;
        field[nb] = node;
        pathFieldQueue.Enqueue(nb);
    }

    // BFS 尝试扩展一个邻格
    private void TryNeighbor(Queue<(Vector2Int, int)> queue, Dictionary<Vector2Int, Vector2Int> parent, Vector2Int node,
        int nx, int nz, int depth, Vector2Int goal, ref Vector2Int bestNode, ref int bestDist)
    {
        Vector2Int nb = new Vector2Int(nx, nz);
        if (parent.ContainsKey(nb) || IsPathBlockedGrid(nb))
            return;
        parent[nb] = node;
        int d = ManhattanDist(nb, goal);
        if (d < bestDist)
        {
            bestDist = d;
            bestNode = nb;
        }
        queue.Enqueue((nb, depth + 1));
    }

    // 起点到终点连线经过的格子是否都通畅(无寻路障碍)
    private bool IsLineClear(Vector2Int from, Vector2Int to)
    {
        int x0 = from.x, y0 = from.y;
        int dx = Mathf.Abs(to.x - x0), dy = Mathf.Abs(to.y - y0);
        int sx = x0 < to.x ? gridCellSize : -gridCellSize;
        int sy = y0 < to.y ? gridCellSize : -gridCellSize;
        int err = dx - dy;
        while (true)
        {
            if (IsPathBlockedGrid(new Vector2Int(x0, y0)))
                return false;
            if (x0 == to.x && y0 == to.y)
                return true;
            int e2 = 2 * err;
            if (e2 > -dy) { err -= dy; x0 += sx; }
            if (e2 < dx) { err += dx; y0 += sy; }
        }
    }

    // 格子间曼哈顿距离(米)
    private int ManhattanDist(Vector2Int a, Vector2Int b)
    {
        return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
    }

    /// <summary>当前战斗地图规则（MapConfig.Rule）：0=1v1配对 1=两大阵营 2=混战；无地图时为 -1</summary>
    public int MapRule
    {
        get
        {
            if (mapInfo == null)
                return -1;
            var cfg = MapConfig.GetConfig(mapInfo.Mapid);
            return cfg != null ? cfg.Rule : -1;
        }
    }

    public bool IsEnemy(int a, int b)
    {
        if (isPveRound)
        {
            // PVE：玩家号位1~8 与各自怪物号位(玩家+8)互为敌人，组与组之间互不干扰
            return a != b && Mathf.Abs(a - b) == PveMonsterSideOffset;
        }
        if (MapConfig.GetConfig(mapInfo.Mapid).Rule == 1)
        {
            // 单数玩家的野怪 1v1 对局：7号位(AI)与8号位(野怪)只互为敌人，不参与两队阵营交战
            if (oddMonsterSide > 0 && (a == oddPlayerSide || a == oddMonsterSide || b == oddPlayerSide || b == oddMonsterSide))
                return (a == oddPlayerSide && b == oddMonsterSide) || (a == oddMonsterSide && b == oddPlayerSide);

            // 阵营1、3、4为一个阵营，阵营2、5、6为另一个阵营
            bool isTeam1 = a == 1 || a == 3 || a == 5 || a == 7;
            bool isTeam2 = a == 2 || a == 4 || a == 6 || a == 8;
            bool targetIsTeam1 = b == 1 || b == 3 || b == 5 || b == 7;
            bool targetIsTeam2 = b == 2 || b == 4 || b == 6 || b == 8;

            // 不同阵营之间是敌人
            return (isTeam1 && targetIsTeam2) || (isTeam2 && targetIsTeam1);
        }
        else if (MapConfig.GetConfig(mapInfo.Mapid).Rule == 0)
        {
            return a != b && (a + 1) / 2 == (b + 1) / 2;
        }
        else
        {
            return a != b;
        }
    }

    // PVE战斗结算：怪物死亡按配置掉落给配对玩家；所有(玩家,怪物)配对分出胜负后结束战斗
    private void HandlePveUnitDying(Chess dieUnit, int killerPlayerId)
    {
        int[] match = GetMatch();

        // 怪物死亡：掉落给该怪物配对的玩家（每组玩家只吃自己那组怪物的掉落，所有玩家含 AI 一致结算道具）。
        // 怪物号位 = 玩家号位 + PveMonsterSideOffset；掉落飘字与掉落包飞卡表现只对人控玩家生效。
        if (dieUnit.playerId == PlayerBook.MonsterPlayerId && dieUnit.side > PveMonsterSideOffset)
        {
            int pairIdx = dieUnit.side - PveMonsterSideOffset - 1;
            int pid = (pairIdx >= 0 && pairIdx < match.Length) ? match[pairIdx] : -1;
            if (pid < 0)
            {
                GameLog.Warn($"[PVE] 怪物{dieUnit.soldierId} 号位{dieUnit.side} 对应的{pairIdx + 1}号配对没有玩家，跳过掉落");
            }
            else
            {
                var p = GameManager.Instance.GetPlayer(pid);
                var drops = new List<int>();
                if (SoldierConfig.GetConfig(dieUnit.soldierId).IsDrop)
                {
                    int dropItemId = RollDropItem(GameManager.Instance.year);
                    if (dropItemId > 0)
                        drops.Add(dropItemId);
                }
                foreach (var itemId in drops)
                {
                    p.AddItemCard(itemId);
                    var itemName = ItemConfig.HasConfig(itemId) ? ItemConfig.GetConfig(itemId).Name : itemId.ToString();
                    // 飘字表现只对人控玩家显示，AI 玩家只结算道具
                    if (p.isHumanSeat)
                        AddBattleText("获取:" + itemName, dieUnit.transform.position, new UnityEngine.Vector2(0, 40), Color.yellow, 3);
                    GameLog.Debug($"[PVE] 玩家{p.pid} 击杀怪物{dieUnit.soldierId} 掉落 {itemName}({itemId})");
                }

                // 掉落包飞卡表现只对人控玩家显示，AI 玩家只结算道具、不播飘字与飞卡动画
                if (drops.Count > 0 && p.isHumanSeat)
                {
                    var bagPrefab = Resources.Load<GameObject>("Prefabs/Battles/BagDrop");
                    var bag = Instantiate(bagPrefab, dieUnit.transform.position, Quaternion.identity, Units.transform);
                    bagDrops.Add(Tuple.Create(bag, p, drops[0]));
                }
            }
        }

        // 统计各组存活：玩家号位1~8，怪物号位9~16（直接读存活计数，O(8) 不再遍历全场）
        bool[] playerAlive = new bool[8];
        bool[] monsterAlive = new bool[8];
        for (int i = 0; i < 8; i++)
        {
            playerAlive[i] = aliveUnitCount[i + 1] > 0;
            monsterAlive[i] = aliveUnitCount[i + 1 + PveMonsterSideOffset] > 0;
        }

        // 任一组玩家与自己的怪物都还有存活单位，战斗继续
        for (int i = 0; i < playerAlive.Length; i++)
        {
            if (match[i] < 0)
                continue;
            if (playerAlive[i] && monsterAlive[i])
                return;
        }

        // 全部组已分出胜负：玩家清光怪物为胜；PVE不计PvP战绩、不加排位分（团队模式统一走均值扣血）
        var pveResults = new List<GameManager.BattleResultInfo>();
        for (int i = 0; i < match.Length; i++)
        {
            int pid = match[i];
            if (pid < 0)
                continue;
            bool isWin = playerAlive[i] && !monsterAlive[i];
            pveResults.Add(new GameManager.BattleResultInfo { pid = pid, isWin = isWin, killMark = 0, isPvp = false });
        }
        GameManager.Instance.ApplyBattleResults(pveResults);

        gameFinish = true;
        // 人类玩家胜负按其实际参战号位判定（淘汰玩家 battleSide=0 记为失败）
        int p0Side = GameManager.Instance.GetPlayer(0).battleSide;
        hasWin = p0Side >= 1 && p0Side <= 8 && playerAlive[p0Side - 1] && !monsterAlive[p0Side - 1];
    }

    // PVE：从 ItemConfig 掉落池加权随机一个道具，返回 0 表示无可用掉落。
    // 掉落池 = DropWeight > 0 且 DropStartRound <= 当前回合 的道具；权重为相对权重（30 的概率是 10 的 3 倍）。
    // 掉落解析属战斗/掉落业务逻辑，不放配置类（配置类仅保留数据定义与基础方法）
    public static int RollDropItem(int round)
    {
        var entries = new List<KeyValuePair<int, int>>();
        int totalWeight = 0;
        foreach (var itemCfg in ItemConfig.ConfigList)
        {
            if (itemCfg.DropWeight <= 0 || itemCfg.DropStartRound > round)
                continue;
            entries.Add(new KeyValuePair<int, int>(itemCfg.Id, itemCfg.DropWeight));
            totalWeight += itemCfg.DropWeight;
        }
        if (entries.Count == 0)
            return 0;
        int roll = SysRandom.Range(0, totalWeight);
        int acc = 0;
        foreach (var entry in entries)
        {
            acc += entry.Value;
            if (roll < acc)
                return entry.Key;
        }
        return 0;
    }

    // 存活玩家≤1：无对手可匹配，直接给存活玩家判定胜利（不产生战斗过程，但仍然走正常结算/扣血流程）
    private void ResolveBattleWithoutOpponent()
    {
        int[] match = GetMatch();
        int p0Side = GameManager.Instance.GetPlayer(0).battleSide;
        for (int i = 0; i < match.Length; i++)
        {
            int pid = match[i];
            if (pid < 0)
                continue;
            killMark[pid] = 10;
            GameManager.Instance.GetPlayer(pid).onBattleResult(true, 10);
        }
        hasWin = p0Side >= 1;
        gameFinish = true;
        GameLog.Info($"匹配无对手（存活玩家≤1），直接判定存活玩家获胜，共{GameManager.Instance.GetAlivePlayerIds().Count}人");
    }

    public void OnUnitDying(Chess dieUnit, int killerPlayerId)
    {
        if(killerPlayerId >= 0 && killerPlayerId < killMark.Length && dieUnit.isHero)
            killMark[killerPlayerId]++;
        // 占卜阵亡钩子：无装备英雄阵亡掉金（有用之材）、敌人倒下治疗最近己方（治疗法球）
        DivinationManager.OnUnitDying(dieUnit, killerPlayerId);
        // 从chessList中移除死亡单位
        RemoveChess(dieUnit);

        // 本场已判定结束：同一 tick 内其余单位阵亡不再重复结算（避免重复扣血/重复计分）
        if (gameFinish)
            return;

        // 注意：这里绝不能重置 gameFinish/hasWin。同一 tick 内先后有多个单位阵亡时，
        // 后一次死亡会把前一次已判定的结束标记抹掉；而该次死亡后的存活情况可能不再满足结束条件，
        // 导致战斗永不结束、主循环 while(!gameFinish) 空转卡死（全灭后无任何日志，界面看起来永远不动）。
        // gameFinish/hasWin 仅在本场 BattleBegin 时重置。
        RecomputeSideBattleOver(killerPlayerId); // 单位阵亡后重算各阵营"战斗是否已结束"（无存活敌方即结束）
        if (isPveRound)
        {
            HandlePveUnitDying(dieUnit, killerPlayerId);
            return;
        }
        if (MapConfig.GetConfig(mapInfo.Mapid).Rule == 0)
        {
            // 各号位存活状态：直接读生成/阵亡时维护的存活计数，O(8) 不再遍历全场
            bool[] sideHasUnits = new bool[8];
            int aliveSideCount = 0;
            for (int side = 1; side <= sideHasUnits.Length; side++)
            {
                if (aliveUnitCount[side] > 0)
                {
                    sideHasUnits[side - 1] = true;
                    aliveSideCount++;
                }
            }
            GameLog.Debug($"id:{dieUnit.id} dieUnit.side:{dieUnit.side} 存活阵营数:{aliveSideCount}");
            // 地图规则0：独立配对（1-2/3-4/5-6/7-8），每个配对分出胜负即该配对结束。
            // "所有配对都已分出胜负" ⇔ 存活阵营之间不存在任何互为敌人的组合。
            // 不能写死 aliveSideCount==4：参战阵营数不足 8（如模拟/调试战斗只有 2 方）、或某配对双方同刻同灭时
            // 该条件永远不满足，战斗永不结束 → 主循环空转卡死。
            bool anyFightLeft = false;
            for (int a = 1; a <= sideHasUnits.Length && !anyFightLeft; a++)
            {
                if (!sideHasUnits[a - 1])
                    continue;
                for (int b = a + 1; b <= sideHasUnits.Length; b++)
                {
                    if (sideHasUnits[b - 1] && IsEnemy(a, b))
                    {
                        anyFightLeft = true;
                        break;
                    }
                }
            }
            if (!anyFightLeft)
            {
                int[] match = GetMatch();
                var results = new List<GameManager.BattleResultInfo>();
                for (int i = 0; i < match.Length; i++)
                {
                    int pid = match[i];
                    if (pid < 0)
                        continue;
                    if (sideHasUnits[i])
                        killMark[pid] = 10;
                    else
                        killMark[pid] = Math.Min(5, killMark[pid]);

                    results.Add(new GameManager.BattleResultInfo { pid = pid, isWin = sideHasUnits[i], killMark = killMark[pid] });
                }
                GameManager.Instance.ApplyBattleResults(results);
                gameFinish = true;
                // 人类玩家的胜负按其实际参战号位判定（人类可能已淘汰，battleSide=0 时记为失败）
                int p0Side = GameManager.Instance.GetPlayer(0).battleSide;
                hasWin = p0Side >= 1 && sideHasUnits[p0Side - 1];
            }
        }
        else if (MapConfig.GetConfig(mapInfo.Mapid).Rule == 1)
        {
            // 单数玩家时 7号位(AI)与8号位(野怪)为独立 1v1 对局，主战场为 1~6 号位的两队
            bool hasDuel = oddMonsterSide > 0;
            bool team1HasUnits;
            bool team2HasUnits;
            if (hasDuel)
            {
                team1HasUnits = aliveUnitCount[1] > 0 || aliveUnitCount[3] > 0 || aliveUnitCount[5] > 0;
                team2HasUnits = aliveUnitCount[2] > 0 || aliveUnitCount[4] > 0 || aliveUnitCount[6] > 0;
            }
            else
            {
                team1HasUnits = aliveUnitCount[1] > 0 || aliveUnitCount[3] > 0 || aliveUnitCount[5] > 0 || aliveUnitCount[7] > 0;
                team2HasUnits = aliveUnitCount[2] > 0 || aliveUnitCount[4] > 0 || aliveUnitCount[6] > 0 || aliveUnitCount[8] > 0;
            }
            bool teamResolved = !team1HasUnits || !team2HasUnits;
            bool duelResolved = !hasDuel
                || aliveUnitCount[oddPlayerSide] <= 0
                || aliveUnitCount[oddMonsterSide] <= 0;

            GameLog.Debug($"id:{dieUnit.id} dieUnit.side:{dieUnit.side} 团队1存活:{team1HasUnits} 团队2存活:{team2HasUnits} 1v1已结束:{duelResolved}");
            // 主战场分出胜负且 1v1 对局结束才结算整场战斗
            if (teamResolved && duelResolved)
            {
                // 通知玩家战斗结果（团队模式统一走均值扣血）
                int[] match = GetMatch();
                var results = new List<GameManager.BattleResultInfo>();
                for (int i = 0; i < match.Length; i++)
                {
                    int pid = match[i];
                    if (pid < 0)
                        continue;
                    int playerSide = i + 1;
                    bool isWinner;
                    if (hasDuel && playerSide == oddPlayerSide)
                        isWinner = aliveUnitCount[oddPlayerSide] > 0; // 打野怪 1v1：自身存活即胜（同刻同灭判负）
                    else
                    {
                        bool isTeam1 = playerSide == 1 || playerSide == 3 || playerSide == 5 || playerSide == 7;
                        isWinner = (isTeam1 && team1HasUnits) || (!isTeam1 && team2HasUnits);
                    }

                    if (isWinner)
                        killMark[pid] = 10;
                    else
                        killMark[pid] = Math.Min(5, killMark[pid]);

                    results.Add(new GameManager.BattleResultInfo { pid = pid, isWin = isWinner, killMark = killMark[pid] });
                }
                GameManager.Instance.ApplyBattleResults(results);
                gameFinish = true;
                // 人类玩家胜负按其实际参战号位判定（1v1 对局看自身存活，两队看所在队存活；淘汰玩家 battleSide=0 记为失败）
                int p0Side = GameManager.Instance.GetPlayer(0).battleSide;
                if (hasDuel && p0Side == oddPlayerSide)
                    hasWin = aliveUnitCount[oddPlayerSide] > 0;
                else
                {
                    bool p0Team1 = p0Side == 1 || p0Side == 3 || p0Side == 5 || p0Side == 7;
                    hasWin = p0Side >= 1 && (p0Team1 ? team1HasUnits : team2HasUnits);
                }
            }
        }
       else if (MapConfig.GetConfig(mapInfo.Mapid).Rule == 2)
        {
            // 各号位存活状态：直接读生成/阵亡时维护的存活计数，O(8) 不再遍历全场
            bool[] sideHasUnits = new bool[8];
            int aliveSideCount = 0;
            for (int side = 1; side <= sideHasUnits.Length; side++)
            {
                if (aliveUnitCount[side] > 0)
                {
                    sideHasUnits[side - 1] = true;
                    aliveSideCount++;
                }
            }
            // 记录死亡顺序
            int dieSideIndex = dieUnit.side - 1;
            if (dieSideIndex >= 0 && dieSideIndex < 8)
            {
                // 检查该阵营是否刚刚被消灭
                if (sideHasUnits[dieSideIndex] == false && deathOrder[dieSideIndex] == 0)
                {
                    deathCount++;

                    deathOrder[dieSideIndex] = deathCount;
                    GameLog.Debug($"阵营 {dieUnit.side} 被消灭，死亡顺序: {deathCount}");
                }
            }

            GameLog.Debug($"id:{dieUnit.id} dieUnit.side:{dieUnit.side} 存活阵营数:{aliveSideCount}");

            // 只剩一个阵营有存活单位（或同刻双方全灭，aliveSideCount==0）即结束，计算分数
            if (aliveSideCount <= 1)
            {
                int winnerSide = -1;
                for (int i = 0; i < sideHasUnits.Length; i++)
                {
                    if (sideHasUnits[i])
                    {
                        winnerSide = i + 1; // 阵营编号从1开始
                        break;
                    }
                }

                // 计算分数：存活的阵营得1分，死亡顺序越晚分数越高
                int[] scores = new int[8];
                for (int i = 0; i < scores.Length; i++)
                {
                    if (i + 1 == winnerSide)
                        scores[i] = 10; // 胜利者得10分
                    else if (deathOrder[i] == 7)
                        scores[i] = 7;
                    else if (deathOrder[i] == 6)
                        scores[i] = 5;
                    else if (deathOrder[i] == 5)
                        scores[i] = 5;
                    else if (deathOrder[i] == 4)
                        scores[i] = 3;
                    else if (deathOrder[i] == 3)
                        scores[i] = 2;
                    else if (deathOrder[i] == 2)
                        scores[i] = 1;
                }

                // 通知玩家战斗结果
                int[] match = GetMatch();
                for (int i = 0; i < match.Length; i++)
                {
                    int playerId = match[i];
                    if (playerId < 0)
                        continue;
                    int playerSide = i + 1; // 假设match索引对应阵营1-6
                    bool isWinner = (playerSide == winnerSide);

                    killMark[playerId] = scores[i];

                    // 混战地图（Rule=2）按被淘汰顺序扣血：前4被淘汰扣全额，第5~6扣一半，第7扣三分之一（向上取整）
                    int damage = -1;
                    if (!isWinner)
                    {
                        int baseDamage = 0;
                        int round = Mathf.Clamp(GameManager.Instance.year, 1, 100);
                        if (GameRoundConfig.HasConfig(round))
                            baseDamage = GameRoundConfig.GetConfig(round).DamageCount;
                        else
                            GameLog.Error($"混战扣血：GameRoundConfig 缺少回合{round}配置，扣血为0");

                        int order = deathOrder[i];
                        if (order <= 4)
                            damage = baseDamage;
                        else if (order <= 6)
                            damage = Mathf.CeilToInt(baseDamage / 2f);
                        else
                            damage = Mathf.CeilToInt(baseDamage / 3f);
                    }

                    GameManager.Instance.GetPlayer(playerId).onBattleResult(isWinner, killMark[playerId], damage);
                }

                gameFinish = true;
                // 人类玩家胜负按其实际参战号位判定（淘汰玩家 battleSide=0 记为失败）
                int p0Side = GameManager.Instance.GetPlayer(0).battleSide;
                hasWin = p0Side >= 1 && sideHasUnits[p0Side - 1];
            }
        }
    }

    /// <summary>
    /// 单位射程判定：格点中心距离 ≤ 射程 + 攻击方半径 + 目标半径（size/2）。
    /// 普攻与技能判距统一口径；任一方为空时返回 false。
    /// </summary>
    public bool CheckInRange(Chess from, Chess to, float range)
    {
        if (from == null || to == null)
            return false;
        Vector2Int pos1a = WorldManager.Instance.WorldToGridPosition(from.transform.position, true);
        Vector2Int pos2a = WorldManager.Instance.WorldToGridPosition(to.transform.position, true);
        return Vector2Int.Distance(pos1a, pos2a) <= range + from.UnitRadius + to.UnitRadius;
    }

    /// <summary>点到点射程判定（不做单位尺寸补偿）：用于导弹等非单位位置的距离判断</summary>
    public bool CheckInRange(Vector3 pos1, Vector3 pos2, float range)
    {
        Vector2Int pos1a = WorldManager.Instance.WorldToGridPosition(pos1, true);
        Vector2Int pos2a = WorldManager.Instance.WorldToGridPosition(pos2, true);
        return Vector2Int.Distance(pos1a, pos2a) <= range;
    }

    public float GetRange(Vector3 pos1, Vector3 pos2)
    {
        Vector2Int pos1a = WorldManager.Instance.WorldToGridPosition(pos1, true);
        Vector2Int pos2a = WorldManager.Instance.WorldToGridPosition(pos2, true);

        return Vector2Int.Distance(pos1a, pos2a);
    }


    /// <summary>
    /// 获取指定范围内的敌方存活单位(排除影子)
    /// </summary>
    public List<Chess> GetEnemyInRange(Vector3 wPos, float range, int mySide)
    {
        var result = new List<Chess>();
        GetEnemyInRange(wPos, range, mySide, result);
        return result;
    }

    /// <summary>获取指定范围内的敌方存活单位(排除影子)，结果写入调用方列表（会先 Clear）。索敌/飞弹命中检测等热路径复用缓冲</summary>
    public void GetEnemyInRange(Vector3 wPos, float range, int mySide, List<Chess> result)
    {
        result.Clear();
        Vector2Int center = WorldManager.Instance.WorldToGridPosition(wPos, true);
        foreach (var chessComponent in GetBattleMatch(mySide).chesses)
        {
            if (chessComponent != null && chessComponent.hp > 0 && !chessComponent.isShadow)
            {
                Vector2Int chessPos = WorldToGridPosition(chessComponent.transform.position, true);
                if (Vector2Int.Distance(center, chessPos) <= range || range == 0)
                {
                    if (IsEnemy(chessComponent.side, mySide))
                        result.Add(chessComponent);
                }
            }
        }
    }

    /// <summary>
    /// 获取所有敌方存活英雄：优先返回与自身配对((a+1)/2 == (b+1)/2)的敌方英雄，
    /// 若不存在配对敌人则返回全部敌方英雄
    /// </summary>
    public List<Chess> GetAllEnemys(int mySide)
    {
        var result = new List<Chess>();
        var paired = new List<Chess>();
        foreach (var chessComponent in GetBattleMatch(mySide).chesses)
        {
            if (chessComponent != null && chessComponent.hp > 0 && !chessComponent.isShadow && chessComponent.isHero)
            {
                if (!IsEnemy(chessComponent.side, mySide))
                    continue;
                result.Add(chessComponent);
                if ((mySide + 1) / 2 == (chessComponent.side + 1) / 2)
                    paired.Add(chessComponent);
            }
        }
        return paired.Count > 0 ? paired : result;
    }

    /// <summary>
    /// 获取指定范围内所有带指定 SummonTag 的召唤物（不分敌我，按召唤物标签识别，如"火"/"雷"）
    /// </summary>
    public List<Chess> GetUnitsInRangeByTag(Vector3 wPos, float range, string summonTag, int mySide)
    {
        var result = new List<Chess>();
        if (string.IsNullOrEmpty(summonTag))
            return result;

        Vector2Int center = WorldManager.Instance.WorldToGridPosition(wPos, true);
        foreach (var chessComponent in GetBattleMatch(mySide).chesses)
        {
            if (chessComponent == null || chessComponent.hp <= 0 || chessComponent.isShadow || chessComponent.SummonTag != summonTag)
                continue;

            Vector2Int chessPos = WorldToGridPosition(chessComponent.transform.position, true);
            if (Vector2Int.Distance(center, chessPos) <= range || range == 0)
                result.Add(chessComponent);
        }

        return result;
    }

    /// <summary>
    /// 获取指定范围内的所有存活单位(不分敌我，排除影子)，供单位间距松弛等需要全邻居的场景
    /// </summary>
    public List<Chess> GetUnitsInRangeAll(Vector3 wPos, float range, int mySide)
    {
        var result = new List<Chess>();
        GetUnitsInRangeAll(wPos, range, mySide, result);
        return result;
    }

    /// <summary>
    /// 获取指定范围内的所有存活单位(不分敌我，排除影子)，结果写入调用方列表（会先 Clear）。
    /// 单位间距/互斥力等每 tick 热路径复用缓冲，避免重复分配 List。
    /// </summary>
    public void GetUnitsInRangeAll(Vector3 wPos, float range, int mySide, List<Chess> result)
    {
        result.Clear();
        Vector2Int center = WorldToGridPosition(wPos, true);
        foreach (var chessComponent in GetBattleMatch(mySide).chesses)
        {
            if (chessComponent == null || chessComponent.hp <= 0 || chessComponent.isShadow)
                continue;

            Vector2Int chessPos = WorldToGridPosition(chessComponent.transform.position, true);
            if (range == 0 || Vector2Int.Distance(center, chessPos) <= range)
                result.Add(chessComponent);
        }
    }

    public void RandomSelect(List<Chess> unitsInRange, int limit)
    {
        if(limit < 0)
            return;
        if(unitsInRange.Count > limit)
        {
            while (unitsInRange.Count > limit)
            {
                int indexToRemove = SysRandom.Range(0, unitsInRange.Count);
                unitsInRange.RemoveAt(indexToRemove);
            }
        }
    }

    /// <summary>
    /// 获取指定范围内的同侧(同 battleSide)存活单位(排除影子)
    /// </summary>
    public List<Chess> GetMySideInRange(Vector3 wPos, float range, int mySide)
    {
        var result = new List<Chess>();
        GetMySideInRange(wPos, range, mySide, result);
        return result;
    }

    /// <summary>获取指定范围内的同侧(同 battleSide)存活单位(排除影子)，结果写入调用方列表（会先 Clear）</summary>
    public void GetMySideInRange(Vector3 wPos, float range, int mySide, List<Chess> result)
    {
        result.Clear();
        Vector2Int center = WorldManager.Instance.WorldToGridPosition(wPos, true);
        foreach (var chessComponent in GetBattleMatch(mySide).chesses)
        {
            if (chessComponent != null && chessComponent.hp > 0 && !chessComponent.isShadow)
            {
                Vector2Int chessPos = WorldToGridPosition(chessComponent.transform.position, true);
                if (range == 0 || Vector2Int.Distance(center, chessPos) <= range)
                {
                    if (chessComponent.side == mySide)
                        result.Add(chessComponent);
                }
            }
        }
    }

    public List<Chess> GetUnitsMySide(int mySide)
    {
        List<Chess> unitsInRange = new List<Chess>();
        foreach (var chessComponent in GetBattleMatch(mySide).chesses)
        {
            if (chessComponent != null && chessComponent.hp > 0 && !chessComponent.isShadow)
            {
                if (chessComponent.side == mySide)
                    unitsInRange.Add(chessComponent);
            }
        }
        return unitsInRange;
    }

    /// <summary>
    /// 该阵营的战斗是否已结束：整体战斗已结束，或该方已无存活敌方
    /// （如 地图规则0 的四个独立配对中对手先被全灭、其他配对仍在打）。
    /// 战斗结束的一方不再回血/回蓝，也不再承受疲劳伤害（冻结该方）。
    /// </summary>
    public bool IsSideBattleOver(int side)
    {
        if (gameFinish)
            return true;
        if (side < 1 || side > sideBattleOver.Length)
            return false;
        return sideBattleOver[side - 1];
    }

    // 重算各阵营战斗结束状态（单位阵亡移除后调用）：某阵营已无存活敌方即视为战斗结束；
    // 本场参战过且已无存活单位的阵营视为战败，触发城堡燃烧/消融与HUD置灰（每方只处理一次）
    private void RecomputeSideBattleOver(int killerPlayerId)
    {
        for (int side = 1; side <= sideBattleOver.Length; side++)
        {
            bool hasEnemy = false;
            bool hasSelf = false;
            foreach (var chessComponent in GetBattleMatch(side).chesses)
            {
                if (chessComponent == null || chessComponent.hp <= 0 || chessComponent.isShadow)
                    continue;
                if (chessComponent.side == side)
                    hasSelf = true;
                if (IsEnemy(side, chessComponent.side))
                    hasEnemy = true;
                if (hasSelf && hasEnemy)
                    break;
            }
            sideBattleOver[side - 1] = !hasEnemy;

            if (sideHadUnits[side - 1] && !hasSelf && !sideDefeated[side - 1])
            {
                sideDefeated[side - 1] = true;
                HandleSideDefeated(side, killerPlayerId);
            }
        }
    }

    // 某阵营的全部（存活）单位血量合计与血量上限合计：城堡HUD血条用
    public void GetSideHpSum(int side, out int curHp, out int maxHp)
    {
        curHp = 0;
        maxHp = 0;
        foreach (var chessComponent in GetBattleMatch(side).chesses)
        {
            if (chessComponent == null || chessComponent.isShadow || chessComponent.side != side)
                continue;
            maxHp += chessComponent.maxHp;
            curHp += Mathf.Max(0, chessComponent.hp);
        }
    }

    // 某阵营战败：城堡处播放火焰特效，延迟后城堡消融移除；该阵营玩家的HUD显示失败并置灰
    private void HandleSideDefeated(int side, int killerPlayerId)
    {
        GameLog.Debug($"阵营 {side} 战败，城堡开始燃烧");
        GameObject castle = GetCastle(side);
        if (castle != null)
        {
            EffectManager.PlayPosSkillEffect(castle.transform.position, 0f, CastleHUD.CastleBurnEffect, CastleHUD.CastleBurnEffectTime);
            StartCoroutine(DissolveCastleCoroutine(castle));
        }

        PlayerInfo player = FindPlayerBySide(side);
        if (player != null && player.castleHUD != null)
            player.castleHUD.SetDefeated();

        ShowDefeatTip(side, killerPlayerId);
    }

    // 一方全灭时增加一组击败提示：胜者=最后一击击杀者（无击杀归属时取该方任一存活敌方），败者=被消灭的阵营
    private void ShowDefeatTip(int defeatedSide, int killerPlayerId)
    {
        if (battleDefeatTip == null)
            return;

        // 败者：被消灭阵营对应的玩家；怪物阵营（PVE/单数匹配野怪）没有 PlayerInfo，用虚拟玩家999
        PlayerInfo loser = FindPlayerBySide(defeatedSide);
        int loserPid;
        if (loser != null)
            loserPid = loser.pid;
        else if (IsMonsterSide(defeatedSide))
            loserPid = PlayerBook.MonsterPlayerId;
        else
            loserPid = -1;

        // 胜者：优先取击杀者；无归属（如疲劳/持续伤害致死）时取任一存活敌方
        int winnerPid = killerPlayerId;
        if (winnerPid < 0)
            winnerPid = FindAliveEnemyPid(defeatedSide);

        Sprite winIcon = LoadPlayerIcon(winnerPid);
        Sprite loseIcon = LoadPlayerIcon(loserPid);
        if (winIcon == null && loseIcon == null)
        {
            GameLog.Warn($"击败提示跳过：阵营{defeatedSide}取不到胜/败者头像（胜者pid={winnerPid}，败者pid={loserPid}）");
            return;
        }

        battleDefeatTip.AddDefeatTip(winIcon, loseIcon);
    }

    // 取某阵营的存活敌方玩家pid（PVE怪物阵营用虚拟玩家999）
    private int FindAliveEnemyPid(int side)
    {
        foreach (var chessComponent in GetBattleMatch(side).chesses)
        {
            if (chessComponent == null || chessComponent.hp <= 0 || chessComponent.isShadow)
                continue;
            if (!IsEnemy(side, chessComponent.side))
                continue;

            PlayerInfo player = FindPlayerBySide(chessComponent.side);
            if (player != null)
                return player.pid;
            if (IsMonsterSide(chessComponent.side))
                return PlayerBook.MonsterPlayerId;
        }
        return -1;
    }

    // 判断某号位是否为怪物阵营（PVE怪物号位 / 单数匹配刷出的野怪号位）
    private bool IsMonsterSide(int side)
    {
        if (oddMonsterSide > 0 && side == oddMonsterSide)
            return true;
        // PVE怪物号位为玩家号位+8（9~16）
        return isPveRound && side > PveMonsterSideOffset;
    }

    // 按玩家pid取头像：普通玩家走 PlayerInfo.imgPath，虚拟玩家（PVE怪物）走 PlayerConfig
    private Sprite LoadPlayerIcon(int pid)
    {
        if (pid < 0 || GameManager.Instance == null)
            return null;

        if (pid < GameManager.Instance.players.Length)
        {
            PlayerInfo player = GameManager.Instance.GetPlayer(pid);
            return player != null ? Resources.Load<Sprite>(player.imgPath) : null;
        }

        if (!PlayerConfig.HasConfig(pid))
            return null;

        string imgpath = PlayerConfig.GetConfig(pid).Imgpath;
        return string.IsNullOrEmpty(imgpath) ? null : Resources.Load<Sprite>("Textures/" + imgpath);
    }

    // 城堡战败表现：延迟 CastleBurnDelay 后把渲染器切到消融材质，按时间推进消融量，结束后隐藏城堡
    private IEnumerator DissolveCastleCoroutine(GameObject castle)
    {
        int version = battleVersion;
        yield return new WaitForSeconds(CastleHUD.CastleBurnDelay);
        if (castle == null || version != battleVersion)
            yield break;

        var shader = Resources.Load<Shader>("Shaders/CastleDissolve");
        if (shader == null)
        {
            GameLog.Error("城堡消融失败：未找到 Resources/Shaders/CastleDissolve 着色器，直接移除城堡");
            castle.SetActive(false);
            yield break;
        }

        var renderers = castle.GetComponentsInChildren<Renderer>();
        var dissolveMats = new List<Material>();
        foreach (var rend in renderers)
        {
            if (rend == null)
                continue;

            var srcMats = rend.sharedMaterials;
            if (!castleOriginalMats.ContainsKey(rend))
                castleOriginalMats[rend] = srcMats;

            var mats = new Material[srcMats.Length];
            for (int i = 0; i < srcMats.Length; i++)
            {
                var src = srcMats[i];
                var mat = new Material(shader);
                if (src != null)
                {
                    if (src.HasProperty("_MainTex") && mat.HasProperty("_MainTex"))
                        mat.SetTexture("_MainTex", src.GetTexture("_MainTex"));
                    if (src.HasProperty("_BumpMap") && mat.HasProperty("_BumpMap"))
                        mat.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
                    if (src.HasProperty("_Color") && mat.HasProperty("_Color"))
                        mat.SetColor("_Color", src.GetColor("_Color"));
                }
                mats[i] = mat;
                dissolveMats.Add(mat);
            }
            rend.sharedMaterials = mats;
        }

        float time = 0f;
        while (time < CastleHUD.CastleDissolveTime && castle != null && version == battleVersion)
        {
            time += Time.deltaTime;
            float amount = Mathf.Clamp01(time / CastleHUD.CastleDissolveTime);
            foreach (var mat in dissolveMats)
            {
                if (mat != null)
                    mat.SetFloat("_DissolveAmount", amount);
            }
            yield return null;
        }

        if (castle != null && version == battleVersion)
        {
            castle.SetActive(false);
            hiddenCastles.Add(castle);
        }
        foreach (var mat in dissolveMats)
        {
            if (mat != null)
                Destroy(mat);
        }
    }

    // 新一场开始前恢复上一场被消融移除的城堡（同地图复用不重新加载地图）
    private void ResetCastles()
    {
        foreach (var kv in castleOriginalMats)
        {
            if (kv.Key != null)
                kv.Key.sharedMaterials = kv.Value;
        }
        castleOriginalMats.Clear();

        foreach (var castle in hiddenCastles)
        {
            if (castle != null)
                castle.SetActive(true);
        }
        hiddenCastles.Clear();
    }

    // 取阵营对应城堡（Castles 顺序与 SideCenters/阵营编号一致）
    private GameObject GetCastle(int side)
    {
        if (mapInfo == null || mapInfo.Castles == null)
            return null;
        int index = side - 1;
        if (index < 0 || index >= mapInfo.Castles.Length)
            return null;
        return mapInfo.Castles[index];
    }

    /// <summary>取指定阵营城堡的世界坐标（无地图/未配该阵营城堡时返回 false）</summary>
    public bool TryGetCastlePosition(int side, out Vector3 position)
    {
        position = Vector3.zero;
        var castle = GetCastle(side);
        if (castle == null)
            return false;
        position = castle.transform.position;
        return true;
    }

    // 按阵营号取玩家（battleSide 与阵营编号一致）
    private PlayerInfo FindPlayerBySide(int side)
    {
        var players = GameManager.Instance != null ? GameManager.Instance.players : null;
        if (players == null)
            return null;
        foreach (var player in players)
        {
            if (player != null && player.battleSide == side)
                return player;
        }
        return null;
    }

    public Chess FindByHeroIdAndSide(int heroId, int side)
    {
        foreach (var chessComponent in GetBattleMatch(side).chesses)
        {
            if (chessComponent != null && chessComponent.hp > 0 && !chessComponent.isShadow)
            {
                if(chessComponent.isHero && chessComponent.heroId == heroId && chessComponent.side == side)
                    return chessComponent;
            }
        }   
        return null;
    }

    public void AddBattleText(string text, UnityEngine.Vector3 worldPos, UnityEngine.Vector2 speed, Color color, int duration)
    {
        // 场外战斗不创建飘字
        if (!IsPresentationVisibleForWorld(worldPos))
            return;

        var prefab = Resources.Load<GameObject>("Prefabs/BattleTxt");
        var battleText = Instantiate(prefab, BattleTextNode.transform);

        // 将世界坐标转换为屏幕坐标
        RectTransform rectTransform = battleText.GetComponent<RectTransform>();
        RectTransform parentCanvas = rectTransform.parent as RectTransform;
        var screenPos = TransformWorldToScreen(worldPos + new UnityEngine.Vector3(5, 0, 5), parentCanvas);

        rectTransform.anchoredPosition = screenPos;

        var textCtr = battleText.transform.GetChild(0).GetComponent<TMP_Text>();
        textCtr.color = color;
        textCtr.text = text;
        Destroy(battleText, duration);

        //如果speed不为0，开一个协程移动文本
        if(speed != UnityEngine.Vector2.zero)
        {
            StartCoroutine(MoveText(battleText, speed, duration));
        }
    }

    // 战斗文本移动协程
    private IEnumerator MoveText(GameObject battleText, UnityEngine.Vector2 speed, int duration)
    {
        //获得屏幕分辨率
        int screenWidth = Screen.width;
        int screenHeight = Screen.height;

        // 假设设计分辨率为 1920x1080，可根据实际项目修改
        const float designWidth = 2048f;
        const float designHeight = 1536f;
        // 根据当前屏幕分辨率计算缩放比例
        float scaleX = (float)screenWidth / designWidth;
        float scaleY = (float)screenHeight / designHeight;

        float startTime = Time.time;
        float endTime = startTime + duration;
        RectTransform rectTransform = battleText.GetComponent<RectTransform>();
        var lastTime = Time.time;

        while (Time.time < endTime)
        {
            // 考虑分辨率和缩放因素计算移动距离
            var timeDiff = Time.time - lastTime;
            lastTime = Time.time;

            float moveX = speed.x * timeDiff * scaleX;
            float moveY = speed.y * timeDiff * scaleY / 80;

            if (rectTransform == null)
            {
                Destroy(battleText);
                yield break;
            }

            // 更新位置
            rectTransform.Translate(new Vector3(moveX, moveY, 0));

            yield return new WaitForSeconds(0.05f); // 使用 yield return null 在下一帧继续执行，保证流畅移动

        }
    }

    /// <summary>
    /// 该阵营的战斗当前是否有表现层可见（由WorldManager按玩家战斗刷新）。
    /// 场外战斗返回 false，调用方应跳过飘字/特效/动画/音效等纯表现逻辑。
    /// </summary>
    public bool IsPresentationVisible(int side)
    {
        if (gameFinish || side <= 0)
            return true;
        if (side >= sidePresentationVisible.Length)
            return true;
        return sidePresentationVisible[side];
    }

    /// <summary>本场是否为 PVE 回合（各号位独立打怪，不按同场混战限制音效）</summary>
    public bool IsPveRound { get { return isPveRound; } }

    /// <summary>
    /// 技能施法音效是否播放：所属战斗需在镜头可视区域内（presentationVisible）；
    /// 8人同场战场（MapRule 1=两队混战 / 2=全场混战）只播人类玩家自己单位的技能音效，避免 AI 技能音效同时刷屏；
    /// PVE 为各号位独立打怪，仍按可见性正常播放。
    /// </summary>
    public bool ShouldPlaySkillSound(Chess unit)
    {
        if (unit == null || !unit.presentationVisible)
            return false;
        if (!isPveRound && MapRule > 0)
        {
            var player = unit.GetPlayerInfo();
            return player != null && player.isHumanSeat;
        }
        return true;
    }

    /// <summary>
    /// 按世界坐标判断其所属玩家战斗是否可见：取最近的布阵中心映射到对应阵营。
    /// 供没有直接携带 side 的表现入口（飘字、对地特效）使用。
    /// </summary>
    public bool IsPresentationVisibleForWorld(Vector3 worldPosition)
    {
        if (gameFinish || mapInfo == null || mapInfo.SideCenters == null)
            return true;

        int nearestSide = -1;
        float nearestSqr = float.MaxValue;
        for (int i = 0; i < mapInfo.SideCenters.Length; i++)
        {
            var center = mapInfo.SideCenters[i];
            if (center == null)
                continue;
            float sqr = (center.position - worldPosition).sqrMagnitude;
            if (sqr < nearestSqr)
            {
                nearestSqr = sqr;
                nearestSide = i + 1;
            }
        }
        return nearestSide < 0 || IsPresentationVisible(nearestSide);
    }

    // 每 tick 重算各玩家战斗的可见性，并下发给单位；镜头切换/分屏变化后最多延迟一个 tick 生效
    private void RefreshPresentationVisibility()
    {
        if (gameFinish || chessList == null || chessList.Count == 0)
        {
            SetAllPresentationVisible(true);
            return;
        }

        Camera[] cams = (battleCameras != null && battleCameras.Length > 0)
            ? battleCameras
            : new Camera[] { Camera.main };

        bool hasCamera = false;
        foreach (var cam in cams)
        {
            if (cam != null)
            {
                hasCamera = true;
                break;
            }
        }
        if (!hasCamera)
        {
            SetAllPresentationVisible(true);
            return;
        }

        // 1~8号位：用镜头焦点/阵型中心判断是否在任一战场相机内
        for (int side = 1; side <= 8; side++)
        {
            bool visible = false;
            if (TryGetSideCenter(side, out var center))
            {
                visible = IsWorldVisibleInCameras(GetFocusPoint(side), cams)
                    || IsWorldVisibleInCameras(center.position, cams);
            }
            sidePresentationVisible[side] = visible;
        }

        // PVE怪物号位(9~16)跟随对应玩家号位
        for (int side = PveMonsterSideOffset + 1; side < sidePresentationVisible.Length; side++)
            sidePresentationVisible[side] = sidePresentationVisible[side - PveMonsterSideOffset];

        // rule0独立配对：同一场1v1的双方共享可见性，镜头看到任意一方即整场可见
        int rule = 0;
        if (mapInfo != null && MapConfig.HasConfig(mapInfo.Mapid))
            rule = MapConfig.GetConfig(mapInfo.Mapid).Rule;
        if (rule == 0)
        {
            for (int side = 1; side <= 7; side += 2)
            {
                bool visible = sidePresentationVisible[side] || sidePresentationVisible[side + 1];
                sidePresentationVisible[side] = visible;
                sidePresentationVisible[side + 1] = visible;
            }
        }

        // 下发给单位：动画/音效/单位挂点特效等表现入口统一读 presentationVisible
        foreach (var chess in chessList)
        {
            if (chess == null)
                continue;
            chess.SetPresentationVisible(IsPresentationVisible(chess.side));
        }
    }

    private void SetAllPresentationVisible(bool visible)
    {
        for (int i = 0; i < sidePresentationVisible.Length; i++)
            sidePresentationVisible[i] = visible;

        if (chessList == null)
            return;
        foreach (var chess in chessList)
        {
            if (chess != null)
                chess.SetPresentationVisible(visible);
        }
    }

    private bool IsWorldVisibleInCameras(Vector3 worldPosition, Camera[] cams)
    {
        foreach (var cam in cams)
        {
            if (cam == null)
                continue;

            Vector3 screenPoint = GetScreenPoint(cam, worldPosition);
            if (float.IsNaN(screenPoint.x))
                continue;

            Rect rect = cam.pixelRect;
            // 留10%边缘余量，避免战斗刚进画面时表现短暂缺失
            float marginX = rect.width * 0.1f;
            float marginY = rect.height * 0.1f;
            if (screenPoint.x >= rect.xMin - marginX && screenPoint.x <= rect.xMax + marginX &&
                screenPoint.y >= rect.yMin - marginY && screenPoint.y <= rect.yMax + marginY)
                return true;
        }
        return false;
    }

    public Vector2 TransformWorldToScreen(Vector3 worldPosition, RectTransform canvas)
    {
        return WorldToCanvas(worldPosition, canvas, GetCameraForWorldPosition(worldPosition));
    }

    // 分屏时按阵营选择所属半屏的相机：人类自己/同组优先对应侧，其他单位按视口中心就近
    public Vector2 TransformWorldToScreen(Vector3 worldPosition, RectTransform canvas, int side)
    {
        return WorldToCanvas(worldPosition, canvas, GetCameraForSide(side, worldPosition));
    }

    /// <summary>取该阵营/世界位置对应的战斗相机（分屏时返回所属半屏相机；无分屏/无相机时回退主相机），供棋子立牌等朝向使用</summary>
    public Camera GetBattleCameraForSide(int side, Vector3 worldPosition)
    {
        return GetCameraForSide(side, worldPosition);
    }

    private Vector2 WorldToCanvas(Vector3 worldPosition, RectTransform canvas, Camera cam)
    {
        Vector3 screenPosition = GetScreenPoint(cam, worldPosition);

        Vector2 localPosition;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvas,
            screenPosition,
            uiCamera,
            out localPosition
        );

        return localPosition;
    }

    private Camera GetCameraForWorldPosition(Vector3 worldPosition)
    {
        if (battleCameras == null || battleCameras.Length == 0)
            return Camera.main;
        var best = SelectCameraByWorld(worldPosition);
        return best != null ? best : Camera.main;
    }

    private Camera GetCameraForSide(int side, Vector3 worldPosition)
    {
        if (battleCameras == null || battleCameras.Length < 2)
            return Camera.main;

        int pid = ResolveSideOwnerPid(side);
        if (pid == 0)
            return battleCameras[0];
        if (dualRightPid > 0 && pid == dualRightPid)
            return battleCameras[1];

        // 敌方AI/怪物：按视口中心就近选择，避免用错那台看不到它的相机
        var best = SelectCameraByWorld(worldPosition);
        return best != null ? best : battleCameras[0];
    }

    // 号位所属玩家pid；PVE怪物号位(9~16)映射回对应玩家号位；找不到返回-1
    private int ResolveSideOwnerPid(int side)
    {
        if (isPveRound && side > PveMonsterSideOffset)
            side -= PveMonsterSideOffset;
        var p = FindPlayerBySide(side);
        return p != null ? p.pid : -1;
    }

    // 选择视口中心离该世界点最近、且该点确实落在其视口矩形内的相机
    private Camera SelectCameraByWorld(Vector3 worldPosition)
    {
        Camera best = null;
        float bestDist = float.MaxValue;
        foreach (var cam in battleCameras)
        {
            if (cam == null)
                continue;
            Vector3 screenPoint = GetScreenPoint(cam, worldPosition);
            if (float.IsNaN(screenPoint.x))
                continue;
            Rect rect = cam.pixelRect;
            if (screenPoint.x < rect.xMin || screenPoint.x > rect.xMax || screenPoint.y < rect.yMin || screenPoint.y > rect.yMax)
                continue;

            float dx = (screenPoint.x - rect.center.x) / Mathf.Max(1f, rect.width);
            float dy = (screenPoint.y - rect.center.y) / Mathf.Max(1f, rect.height);
            float dist = dx * dx + dy * dy;
            if (dist < bestDist)
            {
                bestDist = dist;
                best = cam;
            }
        }
        return best;
    }

    // 不依赖 WorldToScreenPoint 对 viewport rect 的处理差异：用投影矩阵 + pixelRect 手动换算，
    // 保证分屏右半屏的屏幕坐标带上了 0.5 屏偏移。
    private Vector3 GetScreenPoint(Camera cam, Vector3 worldPosition)
    {
        if (cam == null)
            return new Vector3(float.NaN, float.NaN, 0f);

        Vector3 cameraSpace = cam.worldToCameraMatrix.MultiplyPoint3x4(worldPosition);
        Vector4 clip = cam.projectionMatrix * new Vector4(cameraSpace.x, cameraSpace.y, cameraSpace.z, 1f);
        if (clip.w <= 0f)
            return new Vector3(float.NaN, float.NaN, 0f);

        float ndcX = clip.x / clip.w;
        float ndcY = clip.y / clip.w;
        Rect rect = cam.pixelRect;
        float screenX = rect.x + (ndcX * 0.5f + 0.5f) * rect.width;
        float screenY = rect.y + (ndcY * 0.5f + 0.5f) * rect.height;
        return new Vector3(screenX, screenY, -cameraSpace.z);
    }

}
