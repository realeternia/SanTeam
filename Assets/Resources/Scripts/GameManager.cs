using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.IO;
using System.Text;
using System.Linq;
using CommonConfig;

public class GameManager : MonoBehaviour
{
    [System.Serializable]
    public class FriendRandomData
    {
        public int id;
        public string name;
        public int[] friendIds;
    }

    /// <summary>商店卡位锁定记录（独立买卡商店：所属玩家 + 槽位索引 + 锁定的英雄卡Id）</summary>
    [System.Serializable]
    public class ShopLockData
    {
        public int pid; // 锁定所属玩家（双玩家模式下每个玩家各自锁卡；老存档缺省为0）
        public int slotIndex;
        public int cardId;
    }
    
    // 用于Unity JsonUtility序列化的辅助类
    [System.Serializable]
    private class SaveData
    {
        public List<string> players = new List<string>();
        public List<FriendRandomData> friendRdData = new List<FriendRandomData>();
        public List<int> heroIds = new List<int>();
        public List<ShopLockData> shopLocks = new List<ShopLockData>();
        public int year;
        /// <summary>剧本Id（1黄巾180/2群雄194/3三国220/4晋263；0 = 老存档，英雄池取剧本1+2+3并集）</summary>
        public int scenarioId;
        /// <summary>存档版本（0/缺省 = 剧本重新编号前的旧存档，读档时需把 scenarioId 1/2/3/4 映射为 2/3/4/1）</summary>
        public int saveVersion;
        /// <summary>存档归属玩家；0=旧存档（按旺仔处理，需做玩家Id兼容映射）</summary>
        public int ownerPlayerId;
        /// <summary>是否团队模式（两人一队；旧存档缺省 false=默认模式）</summary>
        public bool teamMode;
        /// <summary>本局人类玩家数（1 或 2；旧存档缺省 1）</summary>
        public int humanPlayerCount = 1;
    }

    // 存档摘要解析用：镜像 PlayerInfo 序列化结构 { playerData:[{key,value}] }
    [System.Serializable]
    private class RawPlayerSave
    {
        public List<RawSavePair> playerData = new List<RawSavePair>();
    }

    [System.Serializable]
    private class RawSavePair
    {
        public string key;
        public string value;
    }

    // 存档摘要：存档列表展示用（年份/积分/金钱/上阵英雄/存档时间）
    [System.Serializable]
    public struct SaveSummary
    {
        public int year;
        /// <summary>剧本Id（决定开始年份与英雄池）</summary>
        public int scenarioId;
        public int gold;
        public int mark;
        public List<int> lineHeroes;
        public System.DateTime saveTime;
        /// <summary>存档归属玩家Id（旧存档回退为旺仔 200）</summary>
        public int ownerPlayerId;
        /// <summary>存档归属玩家名（配置缺失时为“未知玩家”）</summary>
        public string ownerName;
        /// <summary>存档归属玩家头像资源路径（配置缺失时为空）</summary>
        public string ownerImgPath;
    }

    /// <summary>最大存档槽位数</summary>
    public const int SaveSlotCount = 5;

    /// <summary>当前存档结构版本（1 = 剧本按年份重新编号：1黄巾180 / 2群雄194 / 3三国220 / 4晋263）</summary>
    public const int CurrentSaveVersion = 1;

    /// <summary>
    /// 旧存档剧本Id映射（saveVersion &lt; 1 时使用）：
    /// 旧1 群雄割据(194) → 新2；旧2 三国鼎立(220) → 新3；旧3 三家归晋(263) → 新4；旧4 黄巾起义(180) → 新1；0 老存档保持0。
    /// </summary>
    public static int MapLegacyScenarioId(int legacyScenarioId)
    {
        switch (legacyScenarioId)
        {
            case 1: return 2;
            case 2: return 3;
            case 3: return 4;
            case 4: return 1;
            default: return 0;
        }
    }

    public static GameManager Instance;
    public PlayerInfo[] players; //不能new，都是配置好的
    public List<FriendRandomData> friendRdData;
    public List<int> heroIds;
    /// <summary>商店卡位锁定状态（随存档持久化，独立买卡商店的人类私有卡位）</summary>
    public List<ShopLockData> shopLocks = new List<ShopLockData>();
    public int year;
    /// <summary>当前存档槽位（-1 表示尚未选择/新建）</summary>
    public int currentSaveSlot = -1;
    /// <summary>当前剧本Id（1黄巾180/2群雄194/3三国220/4晋263；0 = 老存档，英雄池取剧本1+2+3并集）</summary>
    public int scenarioId = GameConst.DefaultScenarioId;
    /// <summary>新开局进入首个商店时补一次存档标记（ShopBegin 消费后清零）</summary>
    public bool pendingNewGameSave;
    /// <summary>本局场外科技点是否已发放（结算面板只发一次，避免重复）</summary>
    public bool studentRunRewardGranted;
    /// <summary>当前选择的存档玩家（PlayerConfig.SavePlayerId），默认旺仔 200</summary>
    [System.NonSerialized] public int currentPlayerId = PlayerBook.GetWang();
    /// <summary>本局开始人数（1=单人，2=双人合作；新开局时由剧本面板选择）</summary>
    public int humanPlayerCount = 1;
    /// <summary>双人开局时第二名人类玩家的存档玩家Id（0=未设置，按默认存档玩家补位）</summary>
    public int secondHumanPlayerId = 0;
    /// <summary>是否团队模式（团队模式下两人一队、不配对为对手、均值扣血、不开乱战）</summary>
    public bool teamMode = false;
    /// <summary>本局最终名次（pid → 名次，1起）：人类出局后由后台模拟填充，结算面板/场外奖励按此取名次</summary>
    [System.NonSerialized] public Dictionary<int, int> finalRanks = new Dictionary<int, int>();
    /// <summary>人类玩家本局名次（出局瞬间确定：场上存活的其他玩家数 + 1）</summary>
    [System.NonSerialized] public int humanFinalRank;
    /// <summary>本局玩家出局顺序（pid，先出局的在前），用于计算最终名次</summary>
    [System.NonSerialized] public List<int> eliminateOrder = new List<int>();

    /// <summary>
    /// 本回合展示组（顶栏 / 前台真实战斗 / 共享商店共用）：玩家 1、2 固定占位；
    /// PVP 回合由全部存活玩家打散后尽量平均分出（前台取多的一半，上限 8 人），PVE 回合其余按生命值降序→PvP胜场→金币→pid 补齐到 8 人
    /// </summary>
    [System.NonSerialized] public List<int> displayGroupPids = new List<int>();
    /// <summary>本回合后台组（展示组之外的存活玩家）：商店走单人模拟，战斗走战力+羁绊数值模拟</summary>
    [System.NonSerialized] public List<int> backgroundGroupPids = new List<int>();
    /// <summary>分组是否已构建（未构建时所有存活玩家都视为展示组，避免开局头像被全部隐藏）</summary>
    [System.NonSerialized] private bool playerGroupsBuilt;

    // 调试阵容条目：武将ID + 等级（星级，1~HeroSelectionTool.MaxHeroCardLevel）+ 开局自动挂载的Buff（最多一个）
    [System.Serializable]
    public class DebugHeroEntry
    {
        public int heroId;
        public int level = 1;
        public int buffId;            // 开局挂载的Buff Id（BuffConfig.Id，0=不挂）
        public float buffTime = 10f;  // Buff持续时长（秒，默认10）
    }

    // 调试阵容士兵条目：兵种ID（SoldierConfig.Id；木桩=CombatConst.DummySoldierId，血量等数值走配表）
    [System.Serializable]
    public class DebugSoldierEntry
    {
        public int soldierId;
    }

    // 调试阵容：配置任一方武将后，进入游戏直接开战（跳过选牌/商店流程），列表留空则走正常对局流程。
    // 仅用于开发调试，通过菜单 Tools/调试阵容配置窗口 配置（见 Assets/Editor/DebugLineupWindow.cs），配置后可一键进入战斗。
    [HideInInspector] public List<DebugHeroEntry> debugHeroesSide1 = new List<DebugHeroEntry>(); // 左侧(1号位)武将，按近战/远程分前后排摆入中间英雄格
    [HideInInspector] public List<DebugHeroEntry> debugHeroesSide2 = new List<DebugHeroEntry>(); // 右侧(2号位)武将，按近战/远程分前后排摆入中间英雄格
    [HideInInspector] public List<DebugSoldierEntry> debugSoldiersSide1 = new List<DebugSoldierEntry>(); // 左侧(1号位)士兵，按射程自动摆入前后排空格
    [HideInInspector] public List<DebugSoldierEntry> debugSoldiersSide2 = new List<DebugSoldierEntry>(); // 右侧(2号位)士兵，按射程自动摆入前后排空格
    [HideInInspector] public bool debugFullMp = true; // 调试阵容：开战时所有技能MP直接拉满（默认勾选）
    [HideInInspector] public bool debugJobLink = true; // 调试阵容：开战时是否结算职业连锁（兵种羁绊）
    [HideInInspector] public bool debugFactionShield = true; // 调试阵容：开战时是否结算国家护盾（同阵营羁绊）
    [HideInInspector] public bool debugFriendLine = true; // 调试阵容：开战时是否结算好友连锁（好友羁绊）

    /// <summary>是否配置了调试阵容（任一方填入武将或士兵即视为调试开局）；正式发布包（非开发版）恒为 false，不会进入调试开战</summary>
    public bool HasDebugLineup()
    {
        // 正式 Release 包忽略场景中残留的调试阵容配置，强制走正常选牌/商店/战斗流程
        if (!Debug.isDebugBuild)
            return false;
        return (debugHeroesSide1 != null && debugHeroesSide1.Count > 0)
            || (debugHeroesSide2 != null && debugHeroesSide2.Count > 0)
            || (debugSoldiersSide1 != null && debugSoldiersSide1.Count > 0)
            || (debugSoldiersSide2 != null && debugSoldiersSide2.Count > 0);
    }

    private void Awake()
    {
        Instance = this;
        EnsurePlayerSlots();
    }

    /// <summary>
    /// 把场景里手工挂的 PlayerInfo 头像格补齐到 <see cref="GameConst.PlayerCount"/> 个（运行时克隆模板格）。
    /// 场景只配置 8 个，顶栏最多显示 8 个，其余实例由展示组逻辑隐藏。
    /// </summary>
    private void EnsurePlayerSlots()
    {
        if (players != null && players.Length >= GameConst.PlayerCount)
            return;

        var list = players != null ? new List<PlayerInfo>(players) : new List<PlayerInfo>();
        PlayerInfo template = null;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (list[i] != null)
            {
                template = list[i];
                break;
            }
        }
        if (template == null || template.transform.parent == null)
        {
            GameLog.Error("PlayerInfo 头像格补齐失败：场景中没有可用模板");
            return;
        }

        Transform parent = template.transform.parent;
        while (list.Count < GameConst.PlayerCount)
        {
            GameObject clone = Instantiate(template.gameObject, parent);
            clone.name = "PlayerInfoCell (" + list.Count + ")";
            PlayerInfo info = clone.GetComponent<PlayerInfo>();
            if (info == null)
            {
                GameLog.Error("PlayerInfo 头像格补齐失败：模板上缺少 PlayerInfo 组件");
                Destroy(clone);
                break;
            }
            info.pid = list.Count;
            clone.SetActive(false);
            list.Add(info);
        }
        players = list.ToArray();
        GameLog.Debug("PlayerInfo 头像格补齐完成，共 " + players.Length + " 个（顶栏最多显示 " + GameConst.DisplaySlotCount + " 个）");
    }
    // Start is called before the first frame update
    void Start()
    {
        ConfigManager.Init();

        MigrateLegacySave();

        // 启动检查：清理旧版本/异常退出留下的"已结束对局"存档（人类玩家已淘汰，不能继续玩）
        CleanupFinishedSaves();

        // 防御：场景里可能残留旧序列化的玩家Id（如已废弃的100），回退到默认存档玩家
        if (!PlayerConfig.HasConfig(currentPlayerId) || PlayerConfig.GetConfig(currentPlayerId).SavePlayerId <= 0)
        {
            GameLog.Warn("当前存档玩家Id无效，回退默认玩家: " + currentPlayerId);
            currentPlayerId = PlayerBook.GetWang();
        }

        PreparePlayers(false);
        RefreshRoundPlayerGroups(IsUpcomingRoundPve());

        GameLog.Debug("GameManager Start");
    }

    private void OnDestroy()
    {
        // 关闭统一日志系统
        GameLog.Shutdown();
    }

    // 新开一局：重置回合数与全部玩家（回到开始界面后再开新游戏时，不能残留上一局数据）
    public void ResetPlayersForNewGame()
    {
        year = 0;
        shopLocks.Clear();
        studentRunRewardGranted = false;
        finalRanks.Clear();
        humanFinalRank = 0;
        eliminateOrder.Clear();
        IndependentShopMode.ClearAiLocks(); // 新开一局时清空 AI 私有商店的锁卡记录
        HeroScenario.SetCurrent(scenarioId); // 按当前剧本重算英雄面板/技能强度

        PreparePlayers(true);
        RefreshRoundPlayerGroups(IsUpcomingRoundPve());

        GameLog.Debug("已重置全部玩家为新游戏初始状态");
    }

    // 初始化/重置全部席位：0号位=主人类，双人时1号位=第二人类，其余为随机AI；团队模式再分配队伍
    private void PreparePlayers(bool reset)
    {
        int humanCount = Mathf.Clamp(humanPlayerCount, 1, 2);
        if (humanCount >= 2 && players.Length < 2)
            humanCount = 1;
        int aiSeatCount = players.Length - humanCount;
        // 双人开局多随机1个AI角色配置，作为第二人类席位托管时的AI算法参数
        var pls = PlayerBook.GetRandomN(aiSeatCount + (humanCount >= 2 ? 1 : 0));
        int aiIndex = 0;

        InitOrResetSeat(players[0], 0, currentPlayerId, reset);
        players[0].isHumanSeat = true;
        players[0].isTrustee = false;
        players[0].isAI = false;
        players[0].aiPlayerId = 0;
        players[0].teamId = -1;

        int startPid = 1;
        if (humanCount >= 2)
        {
            int secondId = secondHumanPlayerId > 0 && secondHumanPlayerId != currentPlayerId
                ? secondHumanPlayerId
                : GetDefaultSecondHumanId();
            int trusteeRoleId = aiIndex < pls.Length ? pls[aiIndex++] : 0;
            InitOrResetSeat(players[1], 1, secondId, reset);
            players[1].isHumanSeat = true;
            players[1].isTrustee = false;
            players[1].isAI = false;
            players[1].aiPlayerId = trusteeRoleId;
            players[1].teamId = -1;
            startPid = 2;
        }

        for (int pid = startPid; pid < players.Length; pid++)
        {
            bool hasAi = aiIndex < pls.Length;
            int aiCfgId = hasAi ? pls[aiIndex++] : PlayerBook.GetWang();
            InitOrResetSeat(players[pid], pid, aiCfgId, reset);
            players[pid].isHumanSeat = false;
            players[pid].isTrustee = false;
            players[pid].isAI = true;
            players[pid].aiPlayerId = 0;
            players[pid].teamId = -1;
            if (!hasAi)
                players[pid].isEliminated = true;
        }

        humanPlayerCount = humanCount;
        AssignTeamsIfNeeded();
    }

    private void InitOrResetSeat(PlayerInfo player, int pid, int playerId, bool reset)
    {
        if (player == null)
        {
            GameLog.Error($"PreparePlayers: 玩家席位{pid}为空，跳过初始化");
            return;
        }
        if (reset)
            player.ResetForNewGame(pid, playerId);
        else
            player.Init(pid, playerId);
    }

    // 双人开局第二名玩家默认取除主玩家外的第一个存档玩家
    private int GetDefaultSecondHumanId()
    {
        foreach (int id in PlayerBook.GetSavePlayerIds())
        {
            if (id != currentPlayerId)
                return id;
        }
        return currentPlayerId;
    }

    // 团队模式检查存活玩家是否都已两两组队；存在未组队或队伍人数不为2时需要重新分配
    private bool NeedTeamReassign()
    {
        var counts = new Dictionary<int, int>();
        foreach (var p in players)
        {
            if (p == null || p.isEliminated)
                continue;
            if (p.teamId < 0)
                return true;
            if (!counts.ContainsKey(p.teamId))
                counts[p.teamId] = 1;
            else
                counts[p.teamId]++;
        }
        foreach (var kv in counts)
        {
            if (kv.Value != 2)
                return true;
        }
        return false;
    }

    /// <summary>团队模式分配队伍：两人一队，两名人类玩家必然同队；队友同队Id（-1 表示未组队）</summary>
    public void AssignTeamsIfNeeded()
    {
        foreach (var p in players)
        {
            if (p != null)
                p.teamId = -1;
        }
        if (!teamMode)
            return;

        var alive = players.Where(p => p != null && !p.isEliminated).ToList();
        int nextTeam = 0;
        var humans = alive.Where(p => p.isHumanSeat).ToList();
        if (humans.Count >= 2)
        {
            humans[0].teamId = nextTeam;
            humans[1].teamId = nextTeam;
            nextTeam++;
        }
        else if (humans.Count == 1)
        {
            humans[0].teamId = nextTeam;
            var aiCandidates = alive.Where(p => !p.isHumanSeat).ToList();
            if (aiCandidates.Count > 0)
                aiCandidates[SysRandom.Range(0, aiCandidates.Count)].teamId = nextTeam;
            nextTeam++;
        }

        var rest = alive.Where(p => p.teamId < 0).ToList();
        for (int i = rest.Count - 1; i > 0; i--)
        {
            int j = SysRandom.Range(0, i + 1);
            var tmp = rest[i];
            rest[i] = rest[j];
            rest[j] = tmp;
        }
        for (int i = 0; i < rest.Count; i += 2)
        {
            rest[i].teamId = nextTeam;
            if (i + 1 < rest.Count)
                rest[i + 1].teamId = nextTeam;
            nextTeam++;
        }
        GameLog.Debug($"团队模式分队伍完成，共{nextTeam}队：" + string.Join("；",
            alive.GroupBy(p => p.teamId).Select(g => $"队{g.Key}[{string.Join(",", g.Select(p => p.pid))}]")));
    }
  

    // Update is called once per frame
    void Update()
    {
        
    }

    public void ClearTurn()
    {
        foreach(var p in players)
            p.isOnTurn = false;    
    }

    public void OnPlayerTurn(int pid)
    {
        foreach(var p in players)
            p.isOnTurn = false;
        players[pid].isOnTurn = true;
    }

    public PlayerInfo GetPlayer(int pid)
    {
        return players[pid];
    }

    /// <summary>本局第二名人类席位 pid（pid>0 且 isHumanSeat，且未淘汰）；无第二名人类返回 -1。</summary>
    public int GetSecondHumanSeatPid()
    {
        foreach (var p in players)
        {
            if (p != null && p.pid > 0 && p.isHumanSeat && !p.isEliminated)
                return p.pid;
        }
        return -1;
    }

    /// <summary>是否人类席位（含托管中的人类席位）</summary>
    public bool IsHumanSeat(int pid)
    {
        if (pid < 0 || pid >= players.Length || players[pid] == null)
            return false;
        return players[pid].isHumanSeat;
    }

    /// <summary>所有人类席位（含已淘汰与托管中）</summary>
    public List<PlayerInfo> GetHumanSeats()
    {
        return players.Where(p => p != null && p.isHumanSeat).ToList();
    }

    /// <summary>所有人类席位是否已全部淘汰（双人合作需两人都出局才结束）</summary>
    public bool AllHumansEliminated()
    {
        bool any = false;
        foreach (var p in players)
        {
            if (p == null || !p.isHumanSeat)
                continue;
            any = true;
            if (!p.isEliminated)
                return false;
        }
        return any;
    }

    /// <summary>是否达成胜利结束：存活仅1人，或团队模式下存活玩家全部同队（含两名人类队友存活）</summary>
    public bool IsVictoryAchieved()
    {
        var alive = GetAlivePlayerIds();
        if (alive.Count <= 1)
            return true;
        if (!teamMode)
            return false;
        var first = GetPlayer(alive[0]);
        if (first == null || first.teamId < 0)
            return false;
        for (int i = 1; i < alive.Count; i++)
        {
            var p = GetPlayer(alive[i]);
            if (p == null || p.teamId != first.teamId)
                return false;
        }
        return true;
    }

    // 存活玩家pid列表（已淘汰玩家不参与商店轮转/战斗匹配，也不再显示在顶部玩家列表）
    public List<int> GetAlivePlayerIds()
    {
        var list = new List<int>();
        foreach (var p in players)
        {
            if (!p.isEliminated)
                list.Add(p.pid);
        }
        return list;
    }

    /// <summary>单场战斗结算条目（用于团队均值扣血统一汇总后应用）</summary>
    public class BattleResultInfo
    {
        public int pid;
        public bool isWin;
        public int killMark;
        public bool isPvp = true;
        /// <summary>≥0 时作为本次扣血值（覆盖默认扣血，胜者也可分担）</summary>
        public int damageOverride = -1;
    }

    /// <summary>
    /// 应用一场战斗的全部玩家结算：默认模式逐个直接按原口径结算；
    /// 团队模式把同队队友的扣血值求和均分（向上取整），胜者若队友失败也需分担扣血。
    /// </summary>
    public void ApplyBattleResults(List<BattleResultInfo> results)
    {
        if (results == null || results.Count == 0)
            return;

        if (!teamMode)
        {
            foreach (var r in results)
            {
                var p = GetPlayer(r.pid);
                if (p != null)
                    p.onBattleResult(r.isWin, r.killMark, r.damageOverride, r.isPvp);
            }
            return;
        }

        int round = Mathf.Clamp(year, 1, 100);
        int baseDamage = 0;
        if (GameRoundConfig.HasConfig(round))
            baseDamage = GameRoundConfig.GetConfig(round).DamageCount;
        else
            GameLog.Error($"团队均值扣血：GameRoundConfig 缺少回合{round}配置，扣血为0");

        var groups = new Dictionary<int, List<BattleResultInfo>>();
        foreach (var r in results)
        {
            var p = GetPlayer(r.pid);
            if (p == null || p.isEliminated)
                continue;
            int key = p.teamId >= 0 ? p.teamId : -1000 - p.pid;
            if (!groups.TryGetValue(key, out var list))
            {
                list = new List<BattleResultInfo>();
                groups[key] = list;
            }
            list.Add(r);
        }

        foreach (var kv in groups)
        {
            var list = kv.Value;
            if (list.Count == 0)
                continue;
            int totalDamage = 0;
            foreach (var r in list)
            {
                if (r.damageOverride >= 0)
                    totalDamage += r.damageOverride;
                else if (!r.isWin)
                    totalDamage += baseDamage;
            }
            int averaged = Mathf.CeilToInt(totalDamage / (float)list.Count);
            foreach (var r in list)
            {
                var p = GetPlayer(r.pid);
                if (p != null)
                    p.onBattleResult(r.isWin, r.killMark, averaged, r.isPvp);
            }
            if (totalDamage > 0 && list.Count > 1)
                GameLog.Debug($"团队均值扣血：队{kv.Key} 总扣血{totalDamage} 均分{list.Count}人→每人{averaged}");
        }
    }

    /// <summary>
    /// 重算本回合的展示组 / 后台组（本回合已构建过时直接复用，避免同一回合内随机分组反复变化）；
    /// 未按回合构建时（调试开局/读档直接刷新）按当前回合配置推断是否为 PVE 回合。
    /// </summary>
    public void RebuildPlayerGroups()
    {
        if (playerGroupsBuilt)
            return;
        int round = Mathf.Clamp(year <= 0 ? 1 : year, 1, 100);
        var roundCfg = GameRoundConfig.HasConfig(round) ? GameRoundConfig.GetConfig(round) : null;
        RebuildPlayerGroups(roundCfg != null && roundCfg.RoundType == 1);
    }

    /// <summary>
    /// 回合开始时强制重算展示组 / 后台组：
    /// · PVE 回合：展示组 = 人类(pid0) + 绑定的第二个玩家座位（存活时固定占位）+ 其余按生命值降序→PvP胜场→金币→pid 补齐到
    ///   <see cref="GameConst.DisplaySlotCount"/> 人，其余存活玩家进后台组（存活≤8 时后台组为空，只开前台）；
    /// · PVP 回合：全部存活玩家打散后尽量平均地分到展示组/后台组（如 16 人 8+8、14 人 7+7、9 人 5+4，展示组不超过
    ///   <see cref="GameConst.DisplaySlotCount"/> 人），人类席位固定展示组；团队模式按整队打散分配。
    /// </summary>
    public void RebuildPlayerGroupsForRound(bool isPveRound)
    {
        playerGroupsBuilt = false;
        RebuildPlayerGroups(isPveRound);
    }

    private void RebuildPlayerGroups(bool isPveRound)
    {
        var alive = players
            .Where(p => p != null && !p.isEliminated)
            .Select(p => p.pid)
            .ToList();
        var picked = new List<int>();
        int secondHumanPid = GetSecondHumanSeatPid();

        if (isPveRound || alive.Count <= GameConst.DisplaySlotCount)
        {
            // 人类 0 号位与第二名人类固定占位（只在存活时占位）
            AddAliveToGroup(picked, 0);
            AddAliveToGroup(picked, secondHumanPid);

            if (teamMode)
            {
                // 团队模式整队入组，保证队友始终同组（前台真实战斗/后台模拟的口径一致，便于均值扣血）
                var teams = players
                    .Where(p => p != null && !p.isEliminated)
                    .GroupBy(p => p.teamId >= 0 ? p.teamId : -1000 - p.pid)
                    .Select(g => new
                    {
                        Members = g.ToList(),
                        Score = g.Max(p => p.mark),
                        Wins = g.Max(p => p.pvpWinCount),
                        Gold = g.Max(p => p.gold),
                        MinPid = g.Min(p => p.pid),
                    })
                    .OrderByDescending(t => t.Score)
                    .ThenByDescending(t => t.Wins)
                    .ThenByDescending(t => t.Gold)
                    .ThenBy(t => t.MinPid)
                    .ToList();
                foreach (var team in teams)
                {
                    bool alreadyAll = team.Members.All(p => picked.Contains(p.pid));
                    if (alreadyAll)
                        continue;
                    int addCount = team.Members.Count(p => !picked.Contains(p.pid));
                    if (picked.Count + addCount > GameConst.DisplaySlotCount)
                        continue;
                    foreach (var p in team.Members.OrderBy(p => p.pid))
                    {
                        if (!picked.Contains(p.pid))
                            picked.Add(p.pid);
                    }
                }
            }
            else
            {
                foreach (var p in players
                    .Where(p => p != null && !p.isEliminated)
                    .OrderByDescending(p => p.mark)
                    .ThenByDescending(p => p.pvpWinCount)
                    .ThenByDescending(p => p.gold)
                    .ThenBy(p => p.pid))
                {
                    if (picked.Count >= GameConst.DisplaySlotCount)
                        break;
                    if (!picked.Contains(p.pid))
                        picked.Add(p.pid);
                }
            }
        }
        else if (teamMode)
        {
            // 团队模式 PVP：整队打散后尽量平均分到前台/后台（前台最多 4 队/8 人），人类所在队伍固定前台
            var teamGroups = alive
                .GroupBy(pid => players[pid].teamId >= 0 ? players[pid].teamId : -1000 - pid)
                .Select(g => g.ToList())
                .ToList();
            var humanPids = new List<int>();
            AddAliveToGroup(humanPids, 0);
            AddAliveToGroup(humanPids, secondHumanPid);

            var humanTeams = teamGroups.Where(g => g.Any(pid => humanPids.Contains(pid))).ToList();
            var otherTeams = teamGroups.Where(g => !g.Any(pid => humanPids.Contains(pid))).ToList();
            for (int i = otherTeams.Count - 1; i > 0; i--)
            {
                int j = SysRandom.Range(0, i + 1);
                var tmp = otherTeams[i];
                otherTeams[i] = otherTeams[j];
                otherTeams[j] = tmp;
            }

            int frontTeamTarget = Mathf.Min(GameConst.DisplaySlotCount / 2, (teamGroups.Count + 1) / 2);
            int frontTeams = 0;
            foreach (var g in humanTeams)
            {
                if (picked.Count + g.Count > GameConst.DisplaySlotCount)
                    continue;
                picked.AddRange(g);
                frontTeams++;
            }
            foreach (var g in otherTeams)
            {
                if (frontTeams >= frontTeamTarget || picked.Count + g.Count > GameConst.DisplaySlotCount)
                    break;
                picked.AddRange(g);
                frontTeams++;
            }
        }
        else
        {
            // PVP 回合：全部存活玩家打散后尽量平均分到前台/后台（前台取多的一半，上限 DisplaySlotCount），人类席位固定前台
            int frontCount = Mathf.Min(GameConst.DisplaySlotCount, (alive.Count + 1) / 2);
            AddAliveToGroup(picked, 0);
            AddAliveToGroup(picked, secondHumanPid);
            var rest = alive.Where(pid => !picked.Contains(pid)).ToList();
            ShufflePids(rest);
            for (int i = 0; i < rest.Count && picked.Count < frontCount; i++)
                picked.Add(rest[i]);
        }

        displayGroupPids = picked;
        backgroundGroupPids = alive.Where(pid => !picked.Contains(pid)).ToList();
        playerGroupsBuilt = true;

        GameLog.Debug("玩家分组：展示组[" + string.Join(",", displayGroupPids) + "] 后台组[" + string.Join(",", backgroundGroupPids) + "]");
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

    // 即将开始的战斗回合是否为 PVE 回合（商店阶段 year 尚未自增，下一场战斗对应 year+1 回合）
    private bool IsUpcomingRoundPve()
    {
        int round = Mathf.Clamp(year + 1, 1, 100);
        var cfg = GameRoundConfig.HasConfig(round) ? GameRoundConfig.GetConfig(round) : null;
        return cfg != null && cfg.RoundType == 1;
    }

    private void AddAliveToGroup(List<int> group, int pid)
    {
        if (pid < 0 || pid >= players.Length || players[pid] == null)
            return;
        if (players[pid].isEliminated || group.Contains(pid))
            return;
        group.Add(pid);
    }

    /// <summary>是否属于本回合展示组（未构建分组时一律视为展示组）</summary>
    public bool IsDisplayPlayer(int pid)
    {
        if (!playerGroupsBuilt)
            return true;
        return displayGroupPids.Contains(pid);
    }

    /// <summary>是否属于本回合后台组（商店单人模拟 / 战斗数值模拟）</summary>
    public bool IsBackgroundPlayer(int pid)
    {
        return playerGroupsBuilt && backgroundGroupPids.Contains(pid);
    }

    /// <summary>重算展示组/后台组（本回合已构建时复用），并按分组与淘汰状态刷新头像显隐</summary>
    public void RefreshPlayerGroupsAndVisibility()
    {
        RebuildPlayerGroups();
        ApplyPlayerGroupVisibility();
    }

    /// <summary>回合开始时强制按本回合类型重算展示组/后台组，并按分组与淘汰状态刷新头像显隐</summary>
    public void RefreshRoundPlayerGroups(bool isPveRound)
    {
        RebuildPlayerGroupsForRound(isPveRound);
        ApplyPlayerGroupVisibility();
    }

    private void ApplyPlayerGroupVisibility()
    {
        foreach (var p in players)
        {
            if (p != null)
                p.ApplyEliminatedState();
        }
    }

    public PlayerInfo GetFirstNoAiPlayer()
    {
        foreach(var p in players)
            if(p.pid > 0 && p.isHumanSeat && !p.isEliminated)
                return p;
        return null;
    }

    // 静态变量记录上次播放路径和 clip
    string lastPath = "";
    AudioClip lastClip = null;

    private int lastSoundPriority = -1;
    private float lastSoundTime = 0f;

    public void PlaySound(string path, int prioty = 3)
    {
        float currentTime = Time.time;
        // 如果当前优先级低于上一次且时间间隔小于1秒，则跳过播放
        if (prioty < lastSoundPriority && currentTime - lastSoundTime < 1.5f)
        {
            return;
        }

        // 更新上次播放信息
        lastSoundPriority = prioty;
        lastSoundTime = currentTime;
    
        AudioSource audioSource = gameObject.GetComponent<AudioSource>();
        if (lastPath != path)
        {
            lastPath = path;
            lastClip = Resources.Load<AudioClip>(path);
            if (lastClip == null)
                GameLog.Warn($"音效加载失败：{path}");
            // 加载失败时置空，避免复用上一个音效（lastPath 已更新，后续调用不会重试加载）
            audioSource.clip = lastClip;
        }

        if (audioSource.clip != null)
        {
            audioSource.Stop();
            audioSource.Play();
        }
    }

    // 存档文件路径（槽位 0 ~ SaveSlotCount-1）
    private string GetSavePath(int slot)
    {
        return Application.persistentDataPath + "/game_save_" + slot + ".json";
    }

    // 旧版单存档迁移：game_save.json → 槽位0（仅当槽位0不存在时）
    private void MigrateLegacySave()
    {
        string legacyPath = Application.persistentDataPath + "/game_save.json";
        if (File.Exists(legacyPath) && !File.Exists(GetSavePath(0)))
        {
            try
            {
                File.Move(legacyPath, GetSavePath(0));
                GameLog.Debug("旧版单存档已迁移到槽位0");
            }
            catch (System.Exception e)
            {
                GameLog.Error("旧版存档迁移失败: " + e.Message);
            }
        }
    }

    // 已使用的存档槽位（升序）
    public List<int> GetUsedSaveSlots()
    {
        var slots = new List<int>();
        for (int i = 0; i < SaveSlotCount; i++)
        {
            if (File.Exists(GetSavePath(i)))
                slots.Add(i);
        }
        return slots;
    }

    public bool IsGameSaveExist()
    {
        return GetUsedSaveSlots().Count > 0;
    }

    // 分配一个新的空存档槽位（取第一个未占用槽位），成功返回槽位号，槽位已满返回-1
    public int CreateNewSaveSlot()
    {
        for (int i = 0; i < SaveSlotCount; i++)
        {
            if (!File.Exists(GetSavePath(i)))
            {
                currentSaveSlot = i;
                GameLog.Debug("分配新存档槽位: " + i);
                return i;
            }
        }
        GameLog.Warn("存档槽位已满，无法创建新存档");
        return -1;
    }

    // 读取存档摘要（年份/积分/金钱/上阵英雄），供存档列表展示。
    // 从 0 号位(人类玩家)的序列化数据解析，兼容无独立摘要字段的旧存档。
    public SaveSummary GetSaveSummary(int slot)
    {
        var summary = new SaveSummary { lineHeroes = new List<int>() };
        string savePath = GetSavePath(slot);
        if (!File.Exists(savePath))
        {
            GameLog.Warn("读取存档摘要失败，文件不存在: " + savePath);
            return summary;
        }
        try
        {
            summary.saveTime = File.GetLastWriteTime(savePath);
            string json = File.ReadAllText(savePath);
            SaveData saveData = JsonUtility.FromJson<SaveData>(json);
            summary.year = saveData.year;
            summary.scenarioId = saveData.saveVersion >= CurrentSaveVersion
                ? saveData.scenarioId
                : MapLegacyScenarioId(saveData.scenarioId);

            // 存档归属玩家：旧存档（ownerPlayerId=0）回退为旺仔
            summary.ownerPlayerId = saveData.ownerPlayerId > 0 ? saveData.ownerPlayerId : PlayerBook.GetWang();
            if (PlayerConfig.HasConfig(summary.ownerPlayerId))
            {
                var ownerCfg = PlayerConfig.GetConfig(summary.ownerPlayerId);
                summary.ownerName = ownerCfg.Name;
                summary.ownerImgPath = ownerCfg.Imgpath;
            }
            else
            {
                summary.ownerName = "未知玩家";
                summary.ownerImgPath = "";
                GameLog.Warn("读取存档摘要：存档归属玩家配置缺失 playerId=" + summary.ownerPlayerId);
            }

            if (saveData.players != null && saveData.players.Count > 0)
            {
                RawPlayerSave raw = JsonUtility.FromJson<RawPlayerSave>(saveData.players[0]);
                if (raw != null && raw.playerData != null)
                {
                    string legacyCards = null;
                    foreach (var pair in raw.playerData)
                    {
                        if (pair.key == "gold")
                            int.TryParse(pair.value, out summary.gold);
                        else if (pair.key == "mark")
                            int.TryParse(pair.value, out summary.mark);
                        else if (pair.key == "battleCards" && !string.IsNullOrEmpty(pair.value))
                        {
                            foreach (string s in pair.value.Split(','))
                            {
                                if (int.TryParse(s, out int cardId) && cardId > 0 && ConfigManager.IsHeroCard(cardId))
                                    summary.lineHeroes.Add(cardId);
                            }
                        }
                        else if (pair.key == "cards")
                            legacyCards = pair.value;
                    }
                    // 旧存档兼容：老版本布阵字段缺失时，退回展示持有英雄（cards 为 "英雄Id:数量,..."）
                    if (summary.lineHeroes.Count == 0 && !string.IsNullOrEmpty(legacyCards))
                    {
                        foreach (string entry in legacyCards.Split(','))
                        {
                            int colon = entry.IndexOf(':');
                            string idStr = colon > 0 ? entry.Substring(0, colon) : entry;
                            if (int.TryParse(idStr, out int cardId) && cardId > 0 && ConfigManager.IsHeroCard(cardId))
                                summary.lineHeroes.Add(cardId);
                        }
                    }
                }
            }

            // 旧存档英雄Id兼容：改号/已删除的英雄换成现行Id，存档列表可正常显示上阵头像
            for (int i = 0; i < summary.lineHeroes.Count; i++)
                summary.lineHeroes[i] = HeroIdCompat.Resolve(summary.lineHeroes[i]);
        }
        catch (System.Exception e)
        {
            GameLog.Error("读取存档摘要失败: " + e.Message);
        }
        return summary;
    }

    public bool LoadFromSave(int slot)
    {
        string savePath = GetSavePath(slot);
        if (!File.Exists(savePath))
        {
            GameLog.Warn("加载存档失败，文件不存在: " + savePath);
            return false;
        }
        try
        {
            string json = File.ReadAllText(savePath);
            SaveData saveData = JsonUtility.FromJson<SaveData>(json);
            year = saveData.year;
            teamMode = saveData.teamMode;
            humanPlayerCount = Mathf.Clamp(saveData.humanPlayerCount, 1, 2);
            // 剧本Id：saveVersion<1 是剧本重新编号前的旧存档，按映射把旧 1/2/3/4 转成新 2/3/4/1；更老的存档读出 0，按“剧本1+2+3并集”兼容
            scenarioId = saveData.saveVersion >= CurrentSaveVersion
                ? saveData.scenarioId
                : MapLegacyScenarioId(saveData.scenarioId);
            if (saveData.saveVersion < CurrentSaveVersion)
                GameLog.Debug("旧存档剧本Id兼容映射: " + saveData.scenarioId + " → " + scenarioId);
            HeroScenario.SetCurrent(scenarioId);

            // 存档归属玩家：旧存档（ownerPlayerId=0）回退为旺仔，并做玩家Id兼容映射
            int owner = saveData.ownerPlayerId;
            bool legacy = owner <= 0;
            if (legacy)
                owner = PlayerBook.GetWang();
            // 过渡兼容：本次Id调整前生成的存档可能仍是旧存档玩家Id（100/101）
            if (!PlayerConfig.HasConfig(owner))
            {
                int mappedOwner = owner == 100 ? 200 : (owner == 101 ? 201 : PlayerBook.GetWang());
                GameLog.Warn("存档归属玩家Id无效，已映射: " + owner + " → " + mappedOwner);
                owner = mappedOwner;
            }
            currentPlayerId = owner;
            StudentManager.SwitchPlayer(owner);
            GameLog.Debug("读档切换存档玩家: " + owner + (legacy ? "（旧存档兼容）" : ""));

            // 确保players数组不为null且长度足够
            if (saveData.players != null)
            {
                int loadCount = Mathf.Min(saveData.players.Count, players.Length);
                if (saveData.players.Count != players.Length)
                {
                    // 老 8 人存档读进 16 人局：缺失席位按"已淘汰空位"处理，本局按存档内的实际存活人数继续
                    GameLog.Info("读档人数与当前对局人数不一致：存档 " + saveData.players.Count + " 人，当前 " + players.Length + " 人，缺失席位按空位处理");
                }
                for (int i = 0; i < loadCount; i++)
                {
                    players[i].Deserialize(saveData.players[i]);
                    // 旧存档兼容：存档内的玩家Id按新配置映射（1→200、100→105、101→106，其他不变）
                    if (legacy)
                    {
                        int mappedId = MapLegacyPlayerId(players[i].playerId);
                        if (mappedId != players[i].playerId)
                        {
                            GameLog.Debug("旧存档玩家Id映射: " + players[i].playerId + " → " + mappedId + " (pid=" + players[i].pid + ")");
                            players[i].playerId = mappedId;
                        }
                    }
                    else if (!PlayerConfig.HasConfig(players[i].playerId))
                    {
                        // 过渡兼容：Id调整前生成的存档仍可能记录 100/101
                        int mappedId = players[i].playerId == 100 ? 200
                            : (players[i].playerId == 101 ? 201 : PlayerBook.GetWang());
                        GameLog.Warn("存档玩家Id无效，已映射: " + players[i].playerId + " → " + mappedId + " (pid=" + players[i].pid + ")");
                        players[i].playerId = mappedId;
                    }
                    HeroIdCompat.FixPlayerData(players[i]);
                    players[i].SetPlayerData();
                    // 人类席位兼容：0号位或绑定存档玩家配置（旧存档AI席位被玩家接管/交还AI托管的也视为人类席位）
                    bool humanSeat = i == 0 || (players[i].playerConfig != null && players[i].playerConfig.SavePlayerId > 0);
                    players[i].isHumanSeat = humanSeat;
                    if (humanSeat)
                    {
                        // 旧存档交还AI托管时 isAI=true：按托管状态恢复
                        players[i].isTrustee = players[i].isAI;
                        players[i].isAI = players[i].isTrustee;
                    }
                    else
                    {
                        players[i].isTrustee = false;
                        players[i].isAI = true;
                    }
                    if (!teamMode)
                        players[i].teamId = -1;
                    players[i].EnsureSoldierCells();
                    players[i].UpdateView();
                    // 按存档中的生命值/淘汰标记重新同步头像显隐
                    players[i].ApplyEliminatedState();
                }

                // 存档里不存在的席位（如老 8 人存档）：重置为空位并标记淘汰，不参与商店与战斗
                for (int i = loadCount; i < players.Length; i++)
                {
                    players[i].ResetForNewGame(i, PlayerBook.GetWang());
                    players[i].isEliminated = true;
                    players[i].ApplyEliminatedState();
                }

                RefreshRoundPlayerGroups(IsUpcomingRoundPve());
            }
            humanPlayerCount = Mathf.Clamp(players.Count(p => p != null && p.isHumanSeat), 1, 2);
            // 团队模式读档：旧存档缺少队伍Id或队伍不完整（AI未两两组队）时重新分配
            if (teamMode && NeedTeamReassign())
                AssignTeamsIfNeeded();

            // 加载friendRdData
            if (saveData.friendRdData != null)
            {
                friendRdData = new List<FriendRandomData>();
                friendRdData.AddRange(saveData.friendRdData);
            }

            // 加载heroIds（旧存档兼容：改号英雄换新Id，已删除英雄按同品质随机补一张，无法识别的丢弃）
            if (saveData.heroIds != null)
            {
                heroIds = HeroIdCompat.ResolveHeroIds(saveData.heroIds);
            }

            // 加载商店卡位锁定状态（AI 锁卡不存档，读档时清空，避免沿用上一局的锁定记录）
            shopLocks = saveData.shopLocks != null
                ? new List<ShopLockData>(saveData.shopLocks)
                : new List<ShopLockData>();
            // 旧存档兼容：锁定的英雄卡Id若已改号/删除，同步换新Id，无法识别的锁直接丢弃
            for (int i = shopLocks.Count - 1; i >= 0; i--)
            {
                int fixedCardId = HeroIdCompat.Resolve(shopLocks[i].cardId);
                if (fixedCardId <= 0)
                {
                    shopLocks.RemoveAt(i);
                    continue;
                }
                shopLocks[i].cardId = fixedCardId;
            }
            IndependentShopMode.ClearAiLocks();

            currentSaveSlot = slot;
            studentRunRewardGranted = false;
            finalRanks.Clear();
            humanFinalRank = 0;
            GameLog.Debug("游戏数据加载成功 slot=" + slot + " year=" + year);
        }
        catch (System.Exception e)
        {
            GameLog.Error("加载游戏数据失败: " + e.Message);
            return false;
        }
        return true;
    }

    // 旧存档玩家Id兼容映射：1→200、100→105、101→106，其他不变
    private static int MapLegacyPlayerId(int playerId)
    {
        switch (playerId)
        {
            case 1: return 200;
            case 100: return 105;
            case 101: return 106;
            default: return playerId;
        }
    }

    // 删除指定槽位存档
    public void DeleteSave(int slot)
    {
        string savePath = GetSavePath(slot);
        if (!File.Exists(savePath))
        {
            GameLog.Warn("删除存档失败，文件不存在: " + savePath);
            return;
        }
        try
        {
            File.Delete(savePath);
            if (currentSaveSlot == slot)
                currentSaveSlot = -1;
            GameLog.Debug("删除存档成功 slot=" + slot);
        }
        catch (System.Exception e)
        {
            GameLog.Error("删除存档失败: " + e.Message);
        }
    }

    /// <summary>删除本局存档（游戏结束时调用；未分配槽位时按 SaveToFile 的兜底规则处理槽位0）</summary>
    public void DeleteCurrentSave()
    {
        int slot = currentSaveSlot >= 0 ? currentSaveSlot : 0;
        if (!File.Exists(GetSavePath(slot)))
        {
            GameLog.Debug("删除本局存档：文件不存在，跳过 slot=" + slot);
            return;
        }
        DeleteSave(slot);
    }

    /// <summary>记录玩家出局顺序（先出局的在前），用于游戏结束后的最终名次</summary>
    public void RecordElimination(int pid)
    {
        if (!eliminateOrder.Contains(pid))
            eliminateOrder.Add(pid);
    }

    /// <summary>
    /// 游戏结束收尾（人类出局 或 人类成为最后存活者）：确定人类名次 → 后台快速模拟剩余对局得出完整名次 →
    /// 写设备维度阵容记录（前三阵容）→ 删除本局存档（结束后不能继续玩）。
    /// </summary>
    public void SettleGameOver()
    {
        finalRanks.Clear();

        List<int> ranking;
        try
        {
            ranking = PostGameSimulator.SimulateFinalRanking();
        }
        catch (System.Exception e)
        {
            GameLog.Error("游戏结束后台模拟失败: " + e.Message);
            ranking = new List<int> { 0 };
        }

        for (int i = 0; i < ranking.Count; i++)
            finalRanks[ranking[i]] = i + 1;

        // 人类名次：仍存活=第1名；已出局=出局瞬间存活人数+1（按出局顺序计算）
        int aliveNow = GetAlivePlayerIds().Count;
        var humans = GetHumanSeats();
        int bestHumanRank = int.MaxValue;
        foreach (var p in humans)
        {
            int rank;
            if (!p.isEliminated)
            {
                rank = 1;
            }
            else
            {
                int idx = eliminateOrder.IndexOf(p.pid);
                rank = idx >= 0
                    ? 1 + (eliminateOrder.Count - 1 - idx) + aliveNow
                    : aliveNow + 1;
            }
            finalRanks[p.pid] = rank;
            if (rank < bestHumanRank)
                bestHumanRank = rank;
        }
        // 团队模式两名人类队友同队：同队共享同一名次（取较好名次）
        if (teamMode && humans.Count >= 2 && humans[0].teamId >= 0 && humans[0].teamId == humans[1].teamId)
        {
            foreach (var p in humans)
                finalRanks[p.pid] = bestHumanRank;
        }
        humanFinalRank = finalRanks.TryGetValue(0, out int rank0) ? rank0 : 1;

        // 调试阵容对局（开发用）不写入设备维度记录，避免污染正式数据
        if (HasDebugLineup())
            GameLog.Warn("调试阵容对局：跳过设备维度阵容记录");
        else
            RunLineupArchiveManager.RecordRunFinished(ranking, humanFinalRank);

        // 结束后立即删档：本局不能继续玩（正常流程走不到启动检查，异常退出时由 CleanupFinishedSaves 兜底）
        DeleteCurrentSave();
    }

    /// <summary>
    /// 启动检查：清理"已结束对局"的残留存档（0号玩家已淘汰，本局无法继续）。
    /// 正常结束时存档会被立即删除，这里只处理旧版本/异常退出留下的文件。
    /// </summary>
    private void CleanupFinishedSaves()
    {
        foreach (int slot in GetUsedSaveSlots())
        {
            if (!IsSaveFinished(slot))
                continue;

            GameLog.Info("启动检查：存档槽位" + slot + "为已结束对局（人类玩家已淘汰），自动删除，不能继续");
            DeleteSave(slot);
        }
    }

    // 存档是否属于已结束对局：0号玩家（人类）已淘汰，或人类存活但已是最后一人（胜利）；
    // 老存档缺少淘汰字段时无法判断，视为未结束、保持不动
    private bool IsSaveFinished(int slot)
    {
        try
        {
            string json = File.ReadAllText(GetSavePath(slot));
            SaveData saveData = JsonUtility.FromJson<SaveData>(json);
            if (saveData == null || saveData.players == null || saveData.players.Count == 0)
                return false;

            bool anyHumanAlive = false;
            int aliveCount = 0;
            for (int i = 0; i < saveData.players.Count; i++)
            {
                bool eliminated;
                bool humanSeat;
                if (!TryReadPlayerState(saveData.players[i], i, out eliminated, out humanSeat))
                    return false;
                if (!eliminated)
                {
                    aliveCount++;
                    if (humanSeat)
                        anyHumanAlive = true;
                }
            }

            return !anyHumanAlive || aliveCount <= 1;
        }
        catch (System.Exception e)
        {
            GameLog.Error("启动检查：解析存档失败 slot=" + slot + " " + e.Message);
            return false;
        }
    }

    // 从玩家存档串里读 isEliminated 与是否人类席位；没有 isEliminated 字段（更老的存档）返回 false
    private bool TryReadPlayerState(string playerJson, int index, out bool eliminated, out bool humanSeat)
    {
        eliminated = false;
        humanSeat = index == 0;
        try
        {
            RawPlayerSave raw = JsonUtility.FromJson<RawPlayerSave>(playerJson);
            if (raw == null || raw.playerData == null)
                return false;

            bool hasEliminated = false;
            bool hasHumanSeat = false;
            int playerId = 0;
            foreach (var pair in raw.playerData)
            {
                if (pair.key == "isEliminated")
                {
                    if (!bool.TryParse(pair.value, out eliminated))
                        return false;
                    hasEliminated = true;
                }
                else if (pair.key == "isHumanSeat")
                {
                    bool.TryParse(pair.value, out humanSeat);
                    hasHumanSeat = true;
                }
                else if (pair.key == "playerId")
                {
                    int.TryParse(pair.value, out playerId);
                }
            }
            if (!hasEliminated)
                return false;
            if (!hasHumanSeat)
            {
                int mapped = MapLegacyPlayerId(playerId);
                humanSeat = index == 0 || (PlayerConfig.HasConfig(mapped) && PlayerConfig.GetConfig(mapped).SavePlayerId > 0)
                    || (PlayerConfig.HasConfig(playerId) && PlayerConfig.GetConfig(playerId).SavePlayerId > 0);
            }
            return true;
        }
        catch (System.Exception e)
        {
            GameLog.Error("启动检查：解析玩家存档失败 " + e.Message);
        }
        return false;
    }

    public void SaveToFile()
    {
        // 未指定槽位（如调试阵容跳过选牌流程）时兜底写入槽位0
        int slot = currentSaveSlot >= 0 ? currentSaveSlot : 0;
        if (currentSaveSlot < 0)
            GameLog.Warn("当前未选择存档槽位，默认写入槽位0");

        string savePath = GetSavePath(slot);
        try
        {
            SaveData saveData = new SaveData();

            saveData.year = year;
            saveData.scenarioId = scenarioId;
            saveData.saveVersion = CurrentSaveVersion;
            saveData.ownerPlayerId = currentPlayerId;
            saveData.teamMode = teamMode;
            saveData.humanPlayerCount = humanPlayerCount;

            // 序列化每个PlayerInfo对象
            foreach (PlayerInfo player in players)
            {
                if (player != null)
                {
                    string playerJson = player.Serialize();
                    if (!string.IsNullOrEmpty(playerJson))
                    {
                        saveData.players.Add(playerJson);
                    }
                }
            }
            
            // 保存friendRdData
            if (friendRdData != null)
            {
                saveData.friendRdData.AddRange(friendRdData);
            }
            
            // 保存heroIds
            if (heroIds != null)
            {
                saveData.heroIds.AddRange(heroIds);
            }

            // 保存商店卡位锁定状态
            if (shopLocks != null)
            {
                saveData.shopLocks.AddRange(shopLocks);
            }
            
            // 使用JsonUtility序列化数据
            string json = JsonUtility.ToJson(saveData);
            File.WriteAllText(savePath, json);
            
            GameLog.Debug("游戏数据保存成功: " + savePath);
        }
        catch (System.Exception e)
        {
            GameLog.Error("保存游戏数据失败: " + e.Message);
        }
    }

    public void InitFriend(bool loadSave)
    {
        if (!loadSave)
        {
            // 随机好友功能已移除，新游戏清空历史随机配对数据
            friendRdData = new List<FriendRandomData>();
        }

        ConfigManager.InitFriend();
    }

    public void InitHeros(bool loadSave)
    {
        // 英雄池按当前剧本生成：剧本1~4 只取该剧本出场英雄；老存档(0) 取剧本1+2+3并集
        BuildHeros();

        HeroSelectionTool.UpdateHeroPoolCache(heroIds);
    }

    private void BuildHeros()
    {
        heroIds = HeroScenario.GetHeroIds();
        GameLog.Debug("英雄池已按剧本生成: " + HeroScenario.GetScenarioName(HeroScenario.CurrentId) + " 共" + heroIds.Count + "名");
    }
}
