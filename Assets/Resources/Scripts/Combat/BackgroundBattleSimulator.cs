using System.Collections.Generic;
using System.Linq;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 后台组（不在顶栏展示组内的玩家）的战斗数值模拟：不创建 Chess、不播技能/导弹/特效，
/// 只按「战力 + 羁绊修正」判定胜负并按回合配置扣血，结果统一走 <see cref="PlayerInfo.onBattleResult"/>，
/// 与前台真实战斗同一口径（胜负/扣血/战绩/经验/淘汰）。
/// 地图规则与前台一致：0=1v1 配对、1=团队、2=混战；PVE 回合按打怪胜率模拟。
/// </summary>
public static class BackgroundBattleSimulator
{
    /// <summary>战力下限，避免双方战力为 0 时权重为 0</summary>
    private const float MinCombatPower = 1f;
    /// <summary>后台落单玩家（rule0/rule1 单数玩家单独打野怪 1v1）按野怪模拟时的野怪战力 = 自身战力 × 该系数</summary>
    private const float OddMonsterPowerRatio = 0.7f;
    /// <summary>PVE 回合后台玩家击败怪物的基础胜率（后台不做真实战斗，取近似值）</summary>
    private const float PveWinChance = 0.85f;
    /// <summary>混战模拟的战力随机浮动范围（按战力排序时叠乘，制造以弱胜强的可能）</summary>
    private const float FfaRandomMin = 0.85f;
    private const float FfaRandomMax = 1.15f;

    // ---- 羁绊修正（战力加权用的近似系数，与前台真实羁绊的数值口径保持同一量级） ----
    /// <summary>职业连锁：同职业上阵每多 1 人提升的战力比例（2 人起生效）</summary>
    private const float JobLinkBonusPerExtra = 0.04f;
    /// <summary>好友连锁：同一好友关系组上阵每多 1 人提升的战力比例（2 人起生效）</summary>
    private const float FriendLineBonusPerExtra = 0.03f;
    /// <summary>国家护盾：同阵营上阵每多 1 人提升的战力比例（3 人起生效）</summary>
    private const float FactionShieldBonusPerExtra = 0.02f;
    /// <summary>羁绊修正总加成上限，避免战力被无限放大</summary>
    private const float MaxBondBonus = 0.5f;

    /// <summary>本回合后台组参战的 pid（结算面板展示用，按结算顺序）</summary>
    public static readonly List<int> LastResultPids = new List<int>();
    /// <summary>本回合后台组各 pid 的战果分（与前台 killMark 同口径，结算面板展示用）</summary>
    public static readonly Dictionary<int, int> LastKillMarks = new Dictionary<int, int>();
    // 本回合所有后台战斗结果先记录、最后统一结算（团队模式下按队伍均值扣血）
    private static List<GameManager.BattleResultInfo> pendingResults = new List<GameManager.BattleResultInfo>();

    /// <summary>
    /// 结算后台组本回合战斗（在前台战斗结束时统一调用）。
    /// </summary>
    /// <param name="pids">后台组 pid</param>
    /// <param name="isPveRound">本回合是否为 PVE（打怪物拿掉落）</param>
    /// <param name="rule">本回合地图规则（0=1v1配对 1=团队 2=混战）</param>
    public static void Simulate(List<int> pids, bool isPveRound, int rule)
    {
        LastResultPids.Clear();
        LastKillMarks.Clear();
        pendingResults = new List<GameManager.BattleResultInfo>();
        if (pids == null || pids.Count == 0)
            return;

        var players = pids
            .Select(pid => GameManager.Instance.GetPlayer(pid))
            .Where(p => p != null && !p.isEliminated)
            .ToList();
        if (players.Count == 0)
            return;

        if (isPveRound)
            SimulatePve(players);
        else if (rule == 1)
            SimulateTeams(players);
        else if (rule == 2)
            SimulateFreeForAll(players);
        else
            SimulatePairs(players);

        GameManager.Instance.ApplyBattleResults(pendingResults);
        GameLog.Debug("后台战斗结算完成：参战[" + string.Join(",", LastResultPids) + "]");
    }

    // 取某 pid 本回合后台战果分（未参战返回 0）
    public static int GetKillMark(int pid)
    {
        return LastKillMarks.TryGetValue(pid, out int mark) ? mark : 0;
    }

    // PVE 回合：后台玩家各自打自己那组怪，按近似胜率判定（失败同样按回合配置扣血）
    private static void SimulatePve(List<PlayerInfo> players)
    {
        foreach (var p in players)
        {
            bool win = SysRandom.Value < PveWinChance;
            ApplyResult(p, win, 0, -1, false);
            // 掉落与前台同口径：胜利按当前回合掉落池随机一件（无掉落表现）
            if (win)
            {
                int itemId = WorldManager.RollDropItem(GameManager.Instance.year);
                if (itemId > 0)
                {
                    p.AddItemCard(itemId);
                    GameLog.Debug("后台战斗：玩家" + p.pid + " PVE获胜掉落道具 " + itemId);
                }
            }
        }
    }

    // rule0：随机两两配对，按战力加权判胜负；奇数落单者按野怪模拟（PVP 回合仍计 PvP 战绩）
    private static void SimulatePairs(List<PlayerInfo> players)
    {
        var pool = Shuffle(players);
        if (GameManager.Instance.teamMode)
        {
            // 团队模式：奇数落单者对野怪，其余玩家配对时避免同队队友互为对手
            if (pool.Count % 2 == 1)
            {
                int soloIdx = pool.Count - 1;
                for (int i = 0; i < pool.Count; i++)
                {
                    if (CanPairWithoutTeammates(pool, i))
                    {
                        soloIdx = i;
                        break;
                    }
                }
                var soloTeam = pool[soloIdx];
                pool.RemoveAt(soloIdx);
                float soloPower = GetCombatPower(soloTeam);
                bool soloWin = RollWin(soloPower, soloPower * OddMonsterPowerRatio);
                ApplyResult(soloTeam, soloWin, soloWin ? 10 : 2, -1, true);
            }
            while (pool.Count >= 2)
            {
                var a = pool[0];
                pool.RemoveAt(0);
                int idx = pool.FindIndex(q => !IsSameTeam(a, q));
                if (idx < 0)
                {
                    idx = 0;
                    GameLog.Warn($"后台团队匹配：玩家{a.pid}找不到非同队对手，回退与玩家{pool[0].pid}配对");
                }
                var b = pool[idx];
                pool.RemoveAt(idx);
                ResolveDuel(a, b);
            }
            return;
        }

        for (int i = 0; i + 1 < pool.Count; i += 2)
            ResolveDuel(pool[i], pool[i + 1]);

        if (pool.Count % 2 == 1)
        {
            var solo = pool[pool.Count - 1];
            float soloPower = GetCombatPower(solo);
            bool win = RollWin(soloPower, soloPower * OddMonsterPowerRatio);
            ApplyResult(solo, win, win ? 10 : 2, -1, true);
        }
    }

    // rule1：其余玩家按战力均分两队比较总战力，图内判胜负；
    // 奇数时随机挑一名落单者单独打野怪 1v1（与前台一致，按近似胜率判定，不再直接判胜）
    private static void SimulateTeams(List<PlayerInfo> players)
    {
        if (GameManager.Instance.teamMode)
        {
            // 团队模式：整队分到同一阵营，不设单独打野怪（与前台匹配口径一致）
            var shuffled = Shuffle(players);
            var groupMap = new Dictionary<int, List<PlayerInfo>>();
            foreach (var p in shuffled)
            {
                int key = p.teamId >= 0 ? p.teamId : -1000 - p.pid;
                if (!groupMap.TryGetValue(key, out var list))
                {
                    list = new List<PlayerInfo>();
                    groupMap[key] = list;
                }
                list.Add(p);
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

            var sideA = new List<PlayerInfo>();
            var sideB = new List<PlayerInfo>();
            foreach (var g in groups)
            {
                if (sideA.Count <= sideB.Count)
                    sideA.AddRange(g);
                else
                    sideB.AddRange(g);
            }
            float powerA = 0f;
            float powerB = 0f;
            foreach (var p in sideA)
                powerA += GetCombatPower(p);
            foreach (var p in sideB)
                powerB += GetCombatPower(p);
            bool aWin = RollWin(powerA, powerB);
            foreach (var p in sideA)
                ApplyResult(p, aWin, aWin ? 10 : 2, -1, true);
            foreach (var p in sideB)
                ApplyResult(p, !aWin, aWin ? 2 : 10, -1, true);
            return;
        }

        var pool = Shuffle(players);
        PlayerInfo solo = null;
        if (pool.Count % 2 == 1)
        {
            solo = pool[pool.Count - 1];
            pool.RemoveAt(pool.Count - 1);
        }

        int half = pool.Count / 2;
        float team1Power = 0f;
        float team2Power = 0f;
        for (int i = 0; i < half; i++)
            team1Power += GetCombatPower(pool[i]);
        for (int i = half; i < pool.Count; i++)
            team2Power += GetCombatPower(pool[i]);

        bool team1Win = RollWin(team1Power, team2Power);
        for (int i = 0; i < half; i++)
            ApplyResult(pool[i], team1Win, team1Win ? 10 : 2, -1, true);
        for (int i = half; i < pool.Count; i++)
            ApplyResult(pool[i], !team1Win, team1Win ? 2 : 10, -1, true);

        if (solo != null)
        {
            float soloPower = GetCombatPower(solo);
            bool win = RollWin(soloPower, soloPower * OddMonsterPowerRatio);
            ApplyResult(solo, win, win ? 10 : 2, -1, true);
        }
    }

    private static bool IsSameTeam(PlayerInfo a, PlayerInfo b)
    {
        if (a == null || b == null)
            return false;
        if (a.pid == b.pid)
            return true;
        return a.teamId >= 0 && a.teamId == b.teamId;
    }

    // 从 pool 中移除下标 soloIdx 的落单者后，剩余玩家能否两两跨队配对
    private static bool CanPairWithoutTeammates(List<PlayerInfo> pool, int soloIdx)
    {
        if (pool.Count % 2 == 0)
            return true;
        int remain = pool.Count - 1;
        if (remain <= 0)
            return true;
        var counts = new Dictionary<int, int>();
        for (int i = 0; i < pool.Count; i++)
        {
            if (i == soloIdx)
                continue;
            var p = pool[i];
            int key = p != null && p.teamId >= 0 ? p.teamId : -1000 - (p != null ? p.pid : 0);
            counts[key] = counts.TryGetValue(key, out int c) ? c + 1 : 1;
        }
        int half = remain / 2;
        foreach (var kv in counts)
        {
            if (kv.Value > half)
                return false;
        }
        return true;
    }

    // rule2：全员按「战力 × 随机浮动」排名，只有第 1 名获胜；
    // 其余按排名折算死亡顺序扣血与战果分（与前台混战的分档口径一致）
    private static void SimulateFreeForAll(List<PlayerInfo> players)
    {
        var ranked = players
            .Select(p => new KeyValuePair<PlayerInfo, float>(p, GetCombatPower(p) * SysRandom.Range(FfaRandomMin, FfaRandomMax)))
            .OrderByDescending(kv => kv.Value)
            .Select(kv => kv.Key)
            .ToList();

        int count = ranked.Count;
        for (int i = 0; i < count; i++)
        {
            bool win = i == 0;
            // 死亡顺序：第 1 个被淘汰=1，越晚淘汰越大（第 2 名对应 count-1）
            int deathOrder = count - i;
            int score = win ? 10 : GetFfaScore(deathOrder);
            int damage = win ? -1 : GetFfaDamage(deathOrder);
            ApplyResult(ranked[i], win, score, damage, true);
        }
    }

    // 混战战果分（与前台 Rule=2 的分档一致）
    private static int GetFfaScore(int deathOrder)
    {
        if (deathOrder >= 7) return 7;
        if (deathOrder >= 5) return 5;
        if (deathOrder == 4) return 3;
        if (deathOrder == 3) return 2;
        if (deathOrder == 2) return 1;
        return 0;
    }

    // 混战扣血（与前台 Rule=2 一致）：前 4 被淘汰扣全额，第 5~6 扣一半，其余扣三分之一（向上取整）
    private static int GetFfaDamage(int deathOrder)
    {
        int round = Mathf.Clamp(GameManager.Instance.year, 1, 100);
        int baseDamage = 0;
        if (GameRoundConfig.HasConfig(round))
            baseDamage = GameRoundConfig.GetConfig(round).DamageCount;
        else
            GameLog.Error("后台战斗模拟：GameRoundConfig 缺少回合" + round + "配置，扣血为0");

        if (deathOrder <= 4)
            return baseDamage;
        if (deathOrder <= 6)
            return Mathf.CeilToInt(baseDamage / 2f);
        return Mathf.CeilToInt(baseDamage / 3f);
    }

    // 1v1：按战力加权判胜负（战力高的一方胜率高，但存在爆冷）
    private static void ResolveDuel(PlayerInfo a, PlayerInfo b)
    {
        float powerA = GetCombatPower(a);
        float powerB = GetCombatPower(b);
        bool aWin = RollWin(powerA, powerB);
        ApplyResult(a, aWin, aWin ? 10 : 2, -1, true);
        ApplyResult(b, !aWin, aWin ? 2 : 10, -1, true);
    }

    // 战力加权随机：胜率 = 己方战力 /（己方战力 + 对方战力）
    private static bool RollWin(float myPower, float enemyPower)
    {
        float total = Mathf.Max(MinCombatPower, myPower) + Mathf.Max(MinCombatPower, enemyPower);
        return SysRandom.Value * total < Mathf.Max(MinCombatPower, myPower);
    }

    private static void ApplyResult(PlayerInfo player, bool isWin, int killMark, int damageOverride, bool isPvp)
    {
        if (player == null)
            return;
        LastKillMarks[player.pid] = killMark;
        if (!LastResultPids.Contains(player.pid))
            LastResultPids.Add(player.pid);
        pendingResults.Add(new GameManager.BattleResultInfo
        {
            pid = player.pid,
            isWin = isWin,
            killMark = killMark,
            isPvp = isPvp,
            damageOverride = damageOverride,
        });
    }

    /// <summary>后台模拟用的总战力 = 布阵战力分 × 羁绊修正系数</summary>
    private static float GetCombatPower(PlayerInfo player)
    {
        if (player == null)
            return MinCombatPower;
        // 复用真实布阵结算（AI 会按最强卡重排并结算装备），取 lastFightMark（战力分）
        player.GetBattleCardList();
        float power = Mathf.Max(MinCombatPower, player.lastFightMark);
        return power * GetBondMultiplier(player);
    }

    /// <summary>
    /// 羁绊修正系数：职业连锁（同职业人数）+ 好友连锁（同一好友关系组人数）+ 国家护盾（同阵营人数），
    /// 各档位按「每多 1 人」累加比例，总加成封顶 <see cref="MaxBondBonus"/>。
    /// </summary>
    private static float GetBondMultiplier(PlayerInfo player)
    {
        if (player.battleCards == null)
            return 1f;

        var heroIds = player.battleCards
            .Where(id => id > 0 && ConfigManager.IsHeroCard(id))
            .Distinct()
            .ToList();
        if (heroIds.Count == 0)
            return 1f;

        float bonus = 0f;

        // 职业连锁：同一职业上阵人数 ≥2 时，每多 1 人加成分
        foreach (var jobGroup in heroIds.GroupBy(id => GetHeroJob(id)))
        {
            int count = jobGroup.Count();
            if (count >= 2)
                bonus += (count - 1) * JobLinkBonusPerExtra;
        }

        // 好友连锁：同一好友关系组上阵人数 ≥2 时，每多 1 人加成分
        foreach (var friendCfg in HeroFriendConfig.ConfigList)
        {
            if (friendCfg == null || friendCfg.Heros == null)
                continue;
            int count = friendCfg.Heros.Count(heroIds.Contains);
            if (count >= 2)
                bonus += (count - 1) * FriendLineBonusPerExtra;
        }

        // 国家护盾：同阵营上阵人数 ≥3 时，每多 1 人加成分
        var sideCount = heroIds
            .GroupBy(id => HeroScenario.GetSide(id))
            .Select(g => g.Count())
            .DefaultIfEmpty(0)
            .Max();
        if (sideCount >= 3)
            bonus += (sideCount - 1) * FactionShieldBonusPerExtra;

        return 1f + Mathf.Min(bonus, MaxBondBonus);
    }

    private static string GetHeroJob(int heroId)
    {
        var cfg = HeroConfig.GetConfig(heroId);
        return cfg != null && !string.IsNullOrEmpty(cfg.Job) ? cfg.Job : string.Empty;
    }

    private static List<PlayerInfo> Shuffle(List<PlayerInfo> source)
    {
        var list = new List<PlayerInfo>(source);
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = SysRandom.Range(0, i + 1);
            var tmp = list[i];
            list[i] = list[j];
            list[j] = tmp;
        }
        return list;
    }
}
