using System.Collections.Generic;
using System.Linq;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 后台组（不在顶栏展示组内的玩家）的单人商店结算：
/// 共享商店回合里，展示组走共享轮转，后台组无法参与共享店，这里按独立买卡商店的口径
/// （各自按等级概率刷牌 + 各自收藏池 + 同一套 AI 评分/刷新）同步结算，不生成任何卡位、不播任何表现。
/// </summary>
public static class BackgroundShopRunner
{
    /// <summary>每人私有商店格数（与独立买卡商店一致）</summary>
    private const int ShopSlotCount = 5;

    /// <summary>结算一批后台组玩家的买卡（同步执行，无界面表现）</summary>
    public static void RunAll(IEnumerable<int> pids)
    {
        if (pids == null)
            return;
        foreach (int pid in pids)
            Run(pid);
    }

    /// <summary>结算单个后台玩家的买卡：能买就买，买不动按同一口径决定是否刷新，金币花光自然结束</summary>
    public static void Run(int pid)
    {
        var player = GameManager.Instance.GetPlayer(pid);
        if (player == null || player.isEliminated)
            return;

        var offers = BuildOffers(player);
        // 迭代上限按金币推算（每次买卡或刷新至少消耗 RefreshGoldCost），仅作防死循环保护
        int guard = player.gold / CardShopManager.RefreshGoldCost + DivinationManager.GetFreeRefreshCount(player) + 10;
        while (guard-- > 0)
        {
            var unsold = offers.Where(o => !o.sold).ToList();
            if (PlayerAI.AiCheckBuyCard(player, unsold, true))
                continue;

            if (!PlayerAI.ShouldAiRefresh(player, unsold))
                break;

            if (!DivinationManager.TryPayRefresh(player))
                break;
            DivinationManager.OnShopRefreshed(player);
            offers = BuildOffers(player);
        }
        GameLog.Debug("后台商店结算：玩家" + pid + " 剩余金币 " + player.gold);
    }

    // 生成一份无 UI 的私有商店报价（按玩家等级刷牌 + 该玩家自己的收藏池）
    private static List<ShopOffer> BuildOffers(PlayerInfo player)
    {
        var offers = new List<ShopOffer>(ShopSlotCount);
        for (int i = 0; i < ShopSlotCount; i++)
        {
            int heroId = HeroSelectionTool.GetRandomHeroIdByLevel(player.level, player.pid);
            if (heroId <= 0)
                continue;
            var heroCfg = HeroConfig.HasConfig(heroId) ? HeroConfig.GetConfig(heroId) : null;
            if (heroCfg == null)
            {
                GameLog.Warn("后台商店：英雄配置不存在 id=" + heroId);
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
}
