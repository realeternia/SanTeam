using System.Collections.Generic;
using System.Linq;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 人类玩家出局后的后台快速模拟：不再打真实战斗，抽卡阶段复用 AI 买卡逻辑快速结算，
/// 战斗按双方总战力加权随机判胜负，直到只剩一名玩家，产出完整最终名次。
/// 只改内存数据（本局已结束、存档随后删除），不写盘、不播表现。
/// </summary>
public static class PostGameSimulator
{
    /// <summary>模拟回合上限（与 GameRoundConfig 的回合上限一致）</summary>
    private const int MaxSimulateRounds = 100;
    /// <summary>后台模拟商店的格数（与独立买卡商店一致）</summary>
    private const int HeadlessShopSlotCount = 5;
    /// <summary>战力下限，避免双方战力为0时权重为0</summary>
    private const float MinCombatPower = 1f;

    /// <summary>
    /// 把剩余存活玩家后台模拟到只剩一人，返回按名次排列的 pid 列表（第1名在最前）。
    /// 人类（pid0）已在模拟前出局，排在模拟出局者之后；更早出局的玩家排在人类之后。
    /// </summary>
    public static List<int> SimulateFinalRanking()
    {
        var ranking = new List<int>();
        var gm = GameManager.Instance;
        if (gm == null || gm.players == null)
        {
            GameLog.Error("后台模拟失败：玩家数据为空");
            return ranking;
        }

        var alive = new List<int>();
        foreach (var p in gm.players)
        {
            if (p != null && !p.isEliminated)
                alive.Add(p.pid);
        }

        var eliminatedOrder = new List<int>();
        int rounds = 0;
        int guard = MaxSimulateRounds;
        // 团队模式：若剩余存活玩家全部同队（例如双人队友最后存活），不再模拟互打
        bool allSameTeam = false;
        if (gm.teamMode && alive.Count > 1)
        {
            var first = gm.GetPlayer(alive[0]);
            allSameTeam = first != null && first.teamId >= 0;
            if (allSameTeam)
            {
                foreach (int pid in alive)
                {
                    var p = gm.GetPlayer(pid);
                    if (p == null || p.teamId != first.teamId)
                    {
                        allSameTeam = false;
                        break;
                    }
                }
            }
        }
        while (alive.Count > 1 && !allSameTeam && guard-- > 0)
        {
            rounds++;
            SimulateShopPhase(alive);
            SimulateBattlePhase(alive, eliminatedOrder);
        }

        if (alive.Count > 1)
            GameLog.Warn(string.Format("后台模拟达到回合上限{0}，仍有{1}名玩家未分出名次", MaxSimulateRounds, alive.Count));

        // 名次：最后存活者第一，之后按出局顺序倒序（越晚出局名次越高）
        ranking.AddRange(alive);
        for (int i = eliminatedOrder.Count - 1; i >= 0; i--)
            ranking.Add(eliminatedOrder[i]);

        // 人类（pid0）：还活着说明本局是“最后存活”的胜利结束，直接就是第1名；
        // 已出局则按出局瞬间的名次排；其余更早出局的玩家按出局顺序倒序排在后面（越晚出局名次越高）
        if (!ranking.Contains(0))
            ranking.Add(0);

        var rest = new List<int>();
        foreach (var p in gm.players)
        {
            if (p != null && !ranking.Contains(p.pid))
                rest.Add(p.pid);
        }
        ranking.AddRange(rest.OrderByDescending(pid => gm.eliminateOrder.IndexOf(pid)).ThenBy(pid => pid));

        GameLog.Info(string.Format("后台模拟完成：模拟{0}回合，最终名次(pid) {1}", rounds, string.Join("→", ranking)));
        return ranking;
    }

    // 后台模拟一个商店阶段：与真实商店开场口径一致（发钱 → 占卜回合结算 → year++ → era → AI 经验检查/占卜/许愿 → 买卡）
    private static void SimulateShopPhase(List<int> alive)
    {
        var gm = GameManager.Instance;
        int cfgId = Mathf.Min(100, gm.year + 1);
        GameRoundConfig shopCfg = GameRoundConfig.HasConfig(cfgId) ? GameRoundConfig.GetConfig(cfgId) : null;
        if (shopCfg == null)
            GameLog.Warn("后台模拟：缺少回合配置 " + cfgId);
        int roundGold = shopCfg != null ? shopCfg.RoundGold : 0;

        foreach (int pid in alive)
        {
            var p = gm.GetPlayer(pid);
            if (roundGold > 0) // AddGold 不接受 0，配置缺失时跳过发钱
                p.RoundGold(roundGold);
            // 占卜回合开始结算（每回合经验/免费刷新/延迟与周期奖励/每回合发卡），需在清空 boughtThisShopCards 前判断上回合是否买过卡
            DivinationManager.OnShopBegin(p, p.boughtThisShopCards.Count > 0);
            p.boughtThisShopCards.Clear();
        }
        gm.year++;

        const int era = 0;
        foreach (int pid in alive)
            gm.GetPlayer(pid).OnEra(era);

        // AI 经验检查（先于商店生成，与原流程一致）
        foreach (int pid in alive)
        {
            var p = gm.GetPlayer(pid);
            if (p.isAI)
                PlayerAI.ShopBegin(p);
        }

        // 占卜：每个商店阶段都检查一次，达到解锁等级且未占卜的槽位自动补做（优先高品质）
        foreach (int pid in alive)
        {
            var p = gm.GetPlayer(pid);
            if (!p.isAI)
                continue;
            DivinationManager.TryAutoPick(p);
        }

        // 许愿：每个商店阶段都检查一次，未解锁/已许愿会自动跳过
        foreach (int pid in alive)
        {
            var p = gm.GetPlayer(pid);
            if (!p.isAI)
                continue;
            for (int slot = 0; slot < GameConst.WishSlotCount; slot++)
                PlayerAI.CheckWish(p, slot);
        }

        foreach (int pid in alive)
        {
            var p = gm.GetPlayer(pid);
            p.AutoCombineItems();
            p.AutoEquipItems();
            p.AutoUseItems();
            SimulateBuyPhase(p);
        }
    }

    // 后台模拟买卡：复用 AI 评分/购买，买不动时按同一口径决定是否刷新商店
    private static void SimulateBuyPhase(PlayerInfo player)
    {
        if (player == null)
            return;
        if (CardShopManager.Instance == null)
        {
            GameLog.Warn("后台模拟：商店管理器为空，跳过买卡");
            return;
        }

        var offers = BuildHeadlessOffers(player);
        int guard = player.gold / CardShopManager.RefreshGoldCost + DivinationManager.GetFreeRefreshCount(player) + 10;
        while (guard-- > 0)
        {
            // AI 买卡会把报价标记为已售出，这里按未售出的卡重新参与评分
            var unsold = offers.Where(o => !o.sold).ToList();
            // 后台模拟的是每个玩家各自的私有商店，品质概率口径强制走独立商店（按玩家等级）
            if (PlayerAI.AiCheckBuyCard(player, unsold, true))
                continue;

            if (!PlayerAI.ShouldAiRefresh(player, unsold))
                break;

            if (!DivinationManager.TryPayRefresh(player))
                break;
            DivinationManager.OnShopRefreshed(player);
            offers = BuildHeadlessOffers(player);
        }
    }

    // 生成一份无 UI 的私有商店报价（按玩家等级刷牌，与独立买卡商店同一出卡口径）
    private static List<ShopOffer> BuildHeadlessOffers(PlayerInfo player)
    {
        var offers = new List<ShopOffer>(HeadlessShopSlotCount);
        for (int i = 0; i < HeadlessShopSlotCount; i++)
        {
            int heroId = HeroSelectionTool.GetRandomHeroIdByLevel(player.level, player.pid);
            if (heroId <= 0)
                continue;

            var heroCfg = HeroConfig.HasConfig(heroId) ? HeroConfig.GetConfig(heroId) : null;
            if (heroCfg == null)
            {
                GameLog.Warn("后台模拟：英雄配置不存在 id=" + heroId);
                continue;
            }

            offers.Add(new ShopOffer
            {
                cardId = heroId,
                isHero = true,
                price = HeroSelectionTool.GetPrice(heroCfg),
            });
        }
        return offers;
    }

    // 后台模拟一场战斗：存活玩家随机两两配对，按总战力加权随机判胜负，败者按回合配置扣血
    private static void SimulateBattlePhase(List<int> alive, List<int> eliminatedOrder)
    {
        if (alive.Count < 2)
            return;

        var gm = GameManager.Instance;
        var pool = new List<int>(alive);
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = SysRandom.Range(0, i + 1);
            int tmp = pool[i];
            pool[i] = pool[j];
            pool[j] = tmp;
        }

        int pairCount = pool.Count / 2;
        for (int i = 0; i < pairCount; i++)
        {
            var pa = gm.GetPlayer(pool[i * 2]);
            var pb = gm.GetPlayer(pool[i * 2 + 1]);
            if (pa == null || pb == null || pa.isEliminated || pb.isEliminated)
                continue;

            float powerA = GetCombatPower(pa);
            float powerB = GetCombatPower(pb);
            bool aWin = SysRandom.Value * (powerA + powerB) < powerA;
            ApplyBattleLose(aWin ? pb : pa, eliminatedOrder);
        }

        if (pool.Count % 2 == 1)
            GameLog.Debug("后台模拟：玩家" + pool[pool.Count - 1] + " 本回合轮空");

        alive.RemoveAll(pid => gm.GetPlayer(pid).isEliminated);
    }

    // 总战力：复用真实布阵结算（AI 会按最强卡重排并结算装备），取 lastFightMark（战力分）
    private static float GetCombatPower(PlayerInfo player)
    {
        if (player == null)
            return MinCombatPower;

        player.GetBattleCardList();
        return Mathf.Max(MinCombatPower, player.lastFightMark);
    }

    // 后台模拟的战斗失败：只扣血、淘汰标记，不结算场外账号战绩/科技点
    private static void ApplyBattleLose(PlayerInfo loser, List<int> eliminatedOrder)
    {
        int round = Mathf.Clamp(GameManager.Instance.year, 1, 100);
        int damage = 0;
        if (GameRoundConfig.HasConfig(round))
            damage = GameRoundConfig.GetConfig(round).DamageCount;
        else
            GameLog.Warn("后台模拟：缺少回合" + round + "配置，扣血为0");

        loser.mark = Mathf.Max(0, loser.mark - damage);
        if (loser.resultText != null)
            loser.resultText.text = loser.mark.ToString();

        if (loser.mark > 0)
            return;

        // 团队模式：同队队友一起淘汰，并同时记入出局顺序
        var gm = GameManager.Instance;
        if (gm != null && gm.teamMode && loser.teamId >= 0)
        {
            foreach (var teammate in gm.players)
            {
                if (teammate == null || teammate == loser || teammate.isEliminated || teammate.teamId != loser.teamId)
                    continue;
                teammate.mark = 0;
                if (teammate.resultText != null)
                    teammate.resultText.text = teammate.mark.ToString();
                teammate.ApplyEliminatedState();
                if (teammate.isEliminated && !eliminatedOrder.Contains(teammate.pid))
                {
                    eliminatedOrder.Add(teammate.pid);
                    string mateName = teammate.playerConfig != null ? teammate.playerName : "?";
                    GameLog.Info(string.Format("后台模拟：玩家{0}({1}) 因队友淘汰出局", teammate.pid, mateName));
                }
            }
        }

        loser.ApplyEliminatedState(); // mark≤0 → 标记淘汰并隐藏头像
        if (loser.isEliminated && !eliminatedOrder.Contains(loser.pid))
        {
            eliminatedOrder.Add(loser.pid);
            string name = loser.playerConfig != null ? loser.playerName : "?";
            GameLog.Info(string.Format("后台模拟：玩家{0}({1}) 生命耗尽出局", loser.pid, name));
        }
    }
}
