using System;
using System.Collections.Generic;
using System.Linq;
using CommonConfig;
using UnityEngine;
using System.Text;

public static class PlayerAI
{
    /// <summary>预设腾位时"受保护卡"（高品质/多张）的虚拟总价惩罚：只在没有更好的卡可卖时才作为最后手段卖出</summary>
    private const int FixRoomProtectedPenalty = 1000;
    /// <summary>预设腾位每回合最多卖出的张数（还受"预设缺口数"和"软上限"约束）</summary>
    private const int FixRoomMaxSellPerRound = 3;
    /// <summary>第2/3次许愿只允许品质 ≥ 本值的预设卡（即 Q4/Q5）</summary>
    private const int PresetWishMinQuality = 4;

    // 许愿阶段（第10/25/40回合）：AI 自动选择1个许愿英雄，选中的英雄在商店出卡权重×3，且同一英雄不会重复许愿。
    //   第1次（10回合）：优先许愿预设名单里当前等级最高的蓝卡(品质3)，名单里没有蓝卡时随机一张蓝卡
    //   第2/3次（25/40回合）：只许愿上阵且属于预设名单的 Q4/Q5 卡（同品质比卡等级，再随机）
    public static void CheckWish(PlayerInfo playerInfo, int wishSlot)
    {
        if (playerInfo == null || playerInfo.isEliminated)
            return;
        if (HeroSelectionTool.GetWishHeroId(playerInfo, wishSlot) != 0)
            return; // 该槽位已许愿，选定后不可修改
        if (!HeroSelectionTool.IsWishSlotUnlocked(wishSlot))
            return;

        int heroId = wishSlot == 0 ? PickFirstWishHero(playerInfo) : PickPresetWishHero(playerInfo);
        if (heroId == 0)
        {
            GameLog.Debug($"AI玩家{playerInfo.pid} 第{GameManager.Instance.year}回合许愿槽位{wishSlot}没有可许愿的英雄，跳过");
            return;
        }

        HeroSelectionTool.SetWishHero(playerInfo, wishSlot, heroId);
        var heroCfg = HeroConfig.GetConfig(heroId);
        GameLog.Debug($"AI玩家{playerInfo.pid} 第{GameManager.Instance.year}回合许愿槽位{wishSlot}选择：{heroCfg.Name}(品质{HeroScenario.GetQuality(heroCfg)} 卡等级{GetOwnedCardLevel(playerInfo, heroId)})");
    }

    // 第1次许愿：预设名单里当前卡等级最高的蓝卡(品质3)；名单里没有蓝卡时从商店池随机一张蓝卡
    private static int PickFirstWishHero(PlayerInfo playerInfo)
    {
        var presetCards = GetPresetCards(playerInfo);
        var candidates = new List<int>();
        int bestLevel = -1;
        if (presetCards != null)
        {
            foreach (int heroId in presetCards)
            {
                if (HeroScenario.GetQuality(heroId) != 3 || !IsWishableHero(playerInfo, heroId))
                    continue;
                int level = GetOwnedCardLevel(playerInfo, heroId);
                if (level > bestLevel)
                {
                    bestLevel = level;
                    candidates.Clear();
                    candidates.Add(heroId);
                }
                else if (level == bestLevel)
                {
                    candidates.Add(heroId);
                }
            }
        }
        if (candidates.Count > 0)
            return candidates[SysRandom.Range(0, candidates.Count)];

        // 预设名单里没有蓝卡：从商店池随机一张蓝卡
        var blueCards = new List<int>();
        foreach (int heroId in HeroSelectionTool.GetHeroPoolCache())
        {
            if (HeroScenario.GetQuality(heroId) == 3 && IsWishableHero(playerInfo, heroId))
                blueCards.Add(heroId);
        }
        return blueCards.Count > 0 ? blueCards[SysRandom.Range(0, blueCards.Count)] : 0;
    }

    // 第2/3次许愿：只许愿品质4/5（Q4/Q5）的预设卡，优先上阵，其次手牌；同类里取品质最高、同品质比卡等级
    private static int PickPresetWishHero(PlayerInfo playerInfo)
    {
        var presetCards = GetPresetCards(playerInfo);
        if (presetCards == null || presetCards.Count == 0)
            return 0;

        var presetSet = new HashSet<int>(presetCards);
        var candidates = new List<int>();
        if (playerInfo.battleCards != null)
        {
            foreach (int heroId in playerInfo.battleCards)
            {
                if (heroId > 0 && presetSet.Contains(heroId) && IsWishableHero(playerInfo, heroId) && HeroScenario.GetQuality(heroId) >= PresetWishMinQuality)
                    candidates.Add(heroId);
            }
        }
        int bestHeroId = PickBestWishCandidate(playerInfo, candidates);
        if (bestHeroId != 0)
            return bestHeroId;

        // 兜底：上阵没有可许愿的预设卡时，从手牌里的预设卡按同一规则选，避免浪费许愿名额
        candidates.Clear();
        foreach (int cardId in presetCards)
        {
            if (playerInfo.cards.ContainsKey(cardId) && IsWishableHero(playerInfo, cardId) && HeroScenario.GetQuality(cardId) >= PresetWishMinQuality)
                candidates.Add(cardId);
        }
        return PickBestWishCandidate(playerInfo, candidates);
    }

    // 候选里取品质最高：同品质比卡等级，仍相同则随机（避免多玩家/多局固定同一张）
    private static int PickBestWishCandidate(PlayerInfo playerInfo, List<int> candidates)
    {
        var best = new List<int>();
        int bestQuality = 0;
        int bestLevel = 0;
        foreach (int heroId in candidates)
        {
            int quality = HeroScenario.GetQuality(heroId);
            int level = GetOwnedCardLevel(playerInfo, heroId);
            if (best.Count == 0 || quality > bestQuality || (quality == bestQuality && level > bestLevel))
            {
                best.Clear();
                best.Add(heroId);
                bestQuality = quality;
                bestLevel = level;
            }
            else if (quality == bestQuality && level == bestLevel)
            {
                best.Add(heroId);
            }
        }
        return best.Count > 0 ? best[SysRandom.Range(0, best.Count)] : 0;
    }

    // 当前是否已拥有该卡及其卡等级（未拥有返回0）
    private static int GetOwnedCardLevel(PlayerInfo playerInfo, int heroId)
    {
        int count;
        if (!playerInfo.cards.TryGetValue(heroId, out count) || count <= 0)
            return 0;
        return HeroSelectionTool.GetCardLevel(count, true);
    }

    // 是否出现在许愿可选列表里：品质>1、非主公、本局未许愿过、且未满级（满级后买卡无效）
    private static bool IsWishableHero(PlayerInfo playerInfo, int heroId)
    {
        if (!HeroConfig.HasConfig(heroId) || !HeroScenario.IsAvailable(heroId))
            return false;
        if (HeroScenario.GetQuality(heroId) <= 1)
            return false;
        if (ConfigManager.IsKingHero(heroId))
            return false;
        if (HeroSelectionTool.IsWishedHero(playerInfo, heroId))
            return false;
        int count;
        return !playerInfo.cards.TryGetValue(heroId, out count) || !HeroSelectionTool.IsHeroCardMaxLevel(count);
    }

    // 预设名单：优先取本局 PlayerInfo.fixCards，读档/模拟器场景兜底到按配置缓存的名单
    private static List<int> GetPresetCards(PlayerInfo playerInfo)
    {
        if (playerInfo != null && playerInfo.fixCards != null && playerInfo.fixCards.Count > 0)
            return playerInfo.fixCards;
        return GetFixCards(playerInfo != null && playerInfo.playerConfig != null ? playerInfo.playerConfig.Id : -1);
    }


    // 商店开始时的 AI 检查（回合结束后、买卡前调用一次，只对 AI 调用）：
    //   1) 预设阵容：开局按 Like 生成名单，名单卡没拿齐时腾出卡种类位
    //   2) 士兵强化：随机 0-1，小于 UpgradeSoldierRate 时花金币强化 1 级士兵
    //   3) 淘汰清仓：到达配置的淘汰回合后，把"非主力上阵"且等级在淘汰线及以下的卡立刻卖出
    //   4) 买经验：总经验低于期望（round×(2.5+ExpCheckOff)）时按缺口概率随机买经验，缺口越大触发概率越高（线性、封顶70%）
    public static void ShopBegin(PlayerInfo playerInfo)
    {
        if (playerInfo == null)
            return;

        // 开局生成预设阵容（按 Like，生成结果存 PlayerInfo.fixCards 并随存档保存）
        EnsureFixCards(playerInfo);

        // 预设卡还没拿齐时，腾出一个卡种类位给名单卡
        MakeRoomForFixCards(playerInfo);

        // 士兵强化：每局商店开始随机 0-1，小于 UpgradeSoldierRate 时花金币强化 1 级士兵
        // （士兵向卡组（相的运筹、鼓手光环等）收益更高，故巴爸/巴妈配置为 0.3，其余 0.1）
        float upgradeSoldierRate = playerInfo.playerConfig.UpgradeSoldierRate;
        if (upgradeSoldierRate > 0f && SysRandom.Value < upgradeSoldierRate)
        {
            if (playerInfo.SodLvup())
                GameLog.Debug($"AI玩家{playerInfo.pid} 士兵强化+1，当前士兵等级{playerInfo.soldierLevel}(概率{upgradeSoldierRate:F2})");
            else
                GameLog.Debug($"AI玩家{playerInfo.pid} 士兵强化未执行(金币{playerInfo.gold}<{playerInfo.GetSodLvupCost()}或已满级{GameConst.SoldierMaxLevel})");
        }

        // 淘汰清仓与 nextSkip 无关：到回合就必须清掉过期的低星卡
        EliminateOutdatedCards(playerInfo);
        // 回合开始时回收超出软上限的英雄卡，保证下回合回到软上限
        TrimHeroCardsToSoftCap(playerInfo);

        if (playerInfo.nextSkip)
            return;

        var round = GameManager.Instance.year;
        float expected = round * ((GameConst.BattleWinExp + GameConst.BattleLoseExp) / 2f +playerInfo.playerConfig.ExpCheckOff);
        int actual = playerInfo.GetTotalExp();
        if (actual >= expected)
            return;

        // 触发概率：缺口/期望，线性，封顶 70%
        float prob = expected > 0f ? Mathf.Min(0.7f, (expected - actual) / expected) : 0f;
        if (SysRandom.Value >= prob)
            return;

        // 用当前金币的一定比例买经验（4金=4经验）：默认 20%，金币充裕("钱多"、"多给一点钱买经验")时提高到 35%；
        // 金币足够时保底至少买 1 次，避免余钱不足导致命中却空手
        float expRate = IsRichGold(playerInfo) ? AIConst.RichExpBuyGoldRate : AIConst.NormalExpBuyGoldRate;
        int budget = Mathf.FloorToInt(playerInfo.gold * expRate);
        int times = budget / GameConst.ExpBuyGoldCost;
        if (playerInfo.gold >= GameConst.ExpBuyGoldCost)
            times = Mathf.Max(1, times);
        int bought = 0;
        for (int i = 0; i < times; i++)
        {
            if (!playerInfo.BuyExp())
                break;
            bought++;
        }
        GameLog.Debug($"AI玩家{playerInfo.pid} 经验检查 实际{actual}<期望{expected:F1}(系数{playerInfo.playerConfig.ExpCheckOff:F2}) 概率{prob:F2} 买经验{bought}次(花{bought * GameConst.ExpBuyGoldCost}金)");
    }

    // 淘汰清仓：到达该玩家的淘汰回合后，把"非主力上阵"且品质在淘汰线及以下的英雄卡逐回合卖出。
    // 逐回合渐进：按品质升序优先淘汰最低品质，每回合最多卖 EliminateMaxSellPerRound 张，避免单回合清空导致阵容断档。
    // 与喜好无关——即使它属于 LikeJob/LikeForce 也一视同仁（到回合就该换更强的卡）。
    // 不卖：主力上阵卡、主公、初始卡、当回合买入的新卡。
    public static void EliminateOutdatedCards(PlayerInfo playerInfo)
    {
        int maxQuality = GetEliminateMaxQuality(playerInfo);
        if (maxQuality <= 0)
            return;

        var strongList = playerInfo.GetStrongCardList(playerInfo.GetSlotCount()).Select(x => x.Item1).ToList();
        var strongSet = new HashSet<int>(strongList);
        var cfg = playerInfo.playerConfig;

        List<int> candidates = new List<int>();
        foreach (var cardId in playerInfo.cards.Keys)
        {
            if (!ConfigManager.IsHeroCard(cardId))
                continue;
            if (strongSet.Contains(cardId))
                continue; // 主力上阵不卖
            if (cfg.InitCards != null && cfg.InitCards.Contains(cardId))
                continue; // 初始卡不卖
            if (playerInfo.boughtThisShopCards.Contains(cardId))
                continue; // 当回合买入的新卡当回合不卖
            if (GetCardQuality(cardId) > maxQuality)
                continue; // 品质高于淘汰线（品质3/4）保留
            candidates.Add(cardId);
        }

        // 品质升序：优先淘汰最低品质，让淘汰在多回合内摊开
        candidates.Sort((a, b) => GetCardQuality(a).CompareTo(GetCardQuality(b)));

        int sellCount = Mathf.Min(candidates.Count, Mathf.Max(1, AIConst.EliminateMaxSellPerRound));
        for (int i = 0; i < sellCount; i++)
        {
            int cardId = candidates[i];
            int quality = GetCardQuality(cardId);
            playerInfo.SellCard(cardId);
            GameLog.Debug($"AI玩家{playerInfo.pid} 淘汰清仓 卖出{HeroConfig.GetConfig(cardId).Name} 品质{quality} 淘汰线{maxQuality} 回合{GameManager.Instance.year}");
        }
    }

    // 是否为预设阵容卡：预设优先级高于淘汰线（名单卡即使低品质也照买，否则名单会被规则悄悄砍掉）
    private static bool IsPresetCard(PlayerInfo playerInfo, int cardId)
    {
        var presetCards = GetPresetCards(playerInfo);
        return presetCards != null && presetCards.Contains(cardId);
    }

    // 预设名单里是否还有没拿到的卡（用于把空出来的卡种类位优先留给预设卡）
    private static bool HasMissingPresetCards(PlayerInfo playerInfo)
    {
        var presetCards = GetPresetCards(playerInfo);
        if (presetCards == null || presetCards.Count == 0)
            return false;
        foreach (int heroId in presetCards)
        {
            if (!playerInfo.cards.ContainsKey(heroId))
                return true;
        }
        return false;
    }

    // 当前淘汰线：0=未到回合不淘汰；1=淘汰品质1卡；2=淘汰品质2及以下卡（取两者中较大的已生效档位）
    public static int GetEliminateMaxQuality(PlayerInfo playerInfo)
    {
        var cfg = playerInfo == null ? null : playerInfo.playerConfig;
        if (cfg == null)
            return 0;

        int year = GameManager.Instance.year;
        int maxQuality = 0;
        if (cfg.EliminateQuality1 > 0 && year >= GetEliminateRound(playerInfo, cfg.EliminateQuality1))
            maxQuality = Mathf.Max(maxQuality, 1);
        if (cfg.EliminateQuality2 > 0 && year >= GetEliminateRound(playerInfo, cfg.EliminateQuality2))
            maxQuality = Mathf.Max(maxQuality, 2);
        return maxQuality;
    }

    // 实际淘汰回合 = 配置基准 ± round((1-smart)×EliminateRoundMaxOffset)：
    // smart(=聪明度/99) 越高偏移越小（±1 以内），越低越大（最多 ±5）；偏移方向按 pid 固定，一局内稳定不抖动
    private static int GetEliminateRound(PlayerInfo playerInfo, int baseRound)
    {
        float smart = Mathf.Clamp(playerInfo.playerConfig.Intelligence, 1, 99) / 99f;
        int offset = Mathf.RoundToInt((1f - smart) * AIConst.EliminateRoundMaxOffset);
        if (playerInfo.pid % 2 != 0)
            offset = -offset;
        return Mathf.Max(1, baseRound + offset);
    }

    // 该卡的品质（1~4）：品质是卡自身固定属性，与是否拥有/张数无关。
    // 因此未拥有的品质1/2卡在淘汰期同样不再买入；而品质3/4卡天然高于淘汰线，后期仍可买入补阵。
    private static int GetCardQuality(int cardId)
    {
        var cfg = HeroConfig.GetConfig(cardId);
        return cfg == null ? 0 : HeroScenario.GetQuality(cfg);
    }

    // 过滤出"当前真正可考虑购买"的卡：买得起 + 英雄卡 + 非满级同卡 + 通过淘汰过滤。
    // 供买卡评分与 AI 刷新收益判定共用，保证两处口径完全一致（避免分叉）。
    // ignoreGold=true 时保留"买不起"的卡（锁卡判定需要评估当前买不起的卡）
    public static List<ShopOffer> FilterOffers(PlayerInfo playerInfo, List<ShopOffer> offers, bool ignoreGold = false)
    {
        var result = new List<ShopOffer>();
        if (playerInfo == null || offers == null)
            return result;

        var cards = playerInfo.cards;
        // 买不起的直接剔除（锁卡判定时不过滤金币）
        result = ignoreGold ? offers.ToList() : offers.Where(card => playerInfo.gold >= card.price).ToList();
        // 商店不卖道具：只考虑英雄卡
        result = result.Where(card => card.isHero).ToList();
        // 满级(Lv5)英雄卡不再提供经验，买入纯亏金币：直接从候选剔除（同卡加经验、换卡两种情形都不买）
        result = result
            .Where(card => !(cards.ContainsKey(card.cardId) && HeroSelectionTool.IsHeroCardMaxLevel(cards[card.cardId])))
            .ToList();
        if (result.Count == 0)
            return result;

        // 淘汰期：品质已在淘汰线及以下的卡不再购买（仅非主力上阵的卡）
        // 品质是卡自身固定属性：未拥有的品质1/2卡同样被剔除；品质3/4卡天然高于淘汰线，不受影响
        // 例外：预设阵容卡豁免本过滤——名单卡即使低品质也要继续买，否则名单会被淘汰线悄悄砍掉
        int eliminateMaxQuality = GetEliminateMaxQuality(playerInfo);
        if (eliminateMaxQuality > 0)
        {
            var strongList = playerInfo.GetStrongCardList(playerInfo.GetSlotCount()).Select(x => x.Item1).ToList();
            var strongSet = new HashSet<int>(strongList);
            result = result
                .Where(card => strongSet.Contains(card.cardId)
                    || GetCardQuality(card.cardId) > eliminateMaxQuality
                    || IsPresetCard(playerInfo, card.cardId))
                .ToList();
        }
        return result;
    }

    // 金币是否充裕（"钱多"）：金币 >= RichGoldThreshold 即视为可多花——多刷新、多买经验
    public static bool IsRichGold(PlayerInfo playerInfo)
    {
        return playerInfo != null && playerInfo.gold >= AIConst.RichGoldThreshold;
    }

    // AI 是否继续花 2 金刷新当前商店（共享/独立模式共用）：
    //   1) 收益评估：当前"可用卡"为 0（一张能买/该买的卡都没有：全被满级/淘汰/买不起滤掉）才值得刷——
    //      刷新出的新卡与旧卡同源、品质期望不变，收益只来自把这批无效卡换掉；
    //      若已有可用卡，说明买不动是卡包容量/金币不足导致的，刷新解决不了，继续刷只是烧金币，
    //      余额留到下回合买更强的卡（金币跨回合累积，不是丢失）。
    //   2) "钱多"时仍允许刷新求更好的卡；买得起刷新费即可，不设保留金门槛（想留的卡交给锁卡）。
    //   nextSkip 玩家本轮主动跳过，刷新没有意义。
    public static bool ShouldAiRefresh(PlayerInfo playerInfo, List<ShopOffer> offers)
    {
        if (playerInfo == null || playerInfo.nextSkip)
            return false;
        // 货架上有买不起的预设卡：不刷新——刷掉就再也拿不回来，留给买卡阶段卖卡凑钱或回合末锁卡
        if (offers != null && offers.Any(o => !o.sold && o.isHero && playerInfo.gold < o.price && IsPresetCard(playerInfo, o.cardId)))
            return false;
        if (FilterOffers(playerInfo, offers).Count > 0 && !IsRichGold(playerInfo))
            return false;
        return playerInfo.gold >= CardShopManager.RefreshGoldCost;
    }

    public static bool AiCheckBuyCard(PlayerInfo playerInfo, List<ShopOffer> offers, bool forceIndependentRates = false)
    {
        if(playerInfo.nextSkip)
            return false;

        // 超过软上限时先卖掉多余的弱卡，回到软上限再继续买卡
        TrimHeroCardsToSoftCap(playerInfo);

        var year = GameManager.Instance.year;
        
        var playerConfig = playerInfo.playerConfig;
        var cards = playerInfo.cards;

        // 过滤出真正可考虑的候选：买得起 + 英雄卡 + 非满级同卡 + 通过淘汰过滤（与 AI 刷新判定共用同一口径）
        var affordableCards = FilterOffers(playerInfo, offers);
        // 买不起的预设卡：若手里有"可卖的非预设卡"（未上阵优先、上阵仅限战力后三），也允许进入评分，
        // 购买前先卖卡凑钱再买（凑不够则整张跳过，绝不半途卖卡）
        AddUnaffordablePresetOffers(playerInfo, offers, affordableCards);
        if (affordableCards.Count == 0)
            return false;

        Tuple<int, int> weakHeroCard = null;
        var heroCardCount = playerInfo.GetHeroCardList().Count;
        if (heroCardCount >= GetHeroCardSoftCap(playerInfo))
            weakHeroCard = FindWeakCard(playerInfo);

        // 直接复用 PlayerInfo 自动上阵的最强卡选择：按总战力取当前上限张
        var strongList = playerInfo.GetStrongCardList(playerInfo.GetSlotCount()).Select(x => x.Item1).ToList();
        // 阵容羁绊快照：阵营/职业人数与近战远程构成，供国家、职业、远近评分子项复用
        var ctx = BuildContext(playerInfo, strongList);
        // 聪明度归一化(1~99 → 0.01~1)：越高越能正确评估羁绊价值、越少手滑选错
        float smart = Mathf.Clamp(playerConfig.Intelligence, 1, 99) / 99f;

        // 计算每张卡片的加权分（评分逻辑统一抽到 ScoreOffer，锁卡判定复用同一口径）
        List<(ShopOffer card, float score)> scoredCards = new List<(ShopOffer card, float score)>();
        foreach (var pickCard in affordableCards)
        {
            // 买不起的预设卡允许越过"英雄卡硬上限"：购买前会先卖卡，卖掉后自然腾出卡位
            bool allowHeroCapBySell = playerInfo.gold < pickCard.price && IsPresetCard(playerInfo, pickCard.cardId);
            float? score = ScoreOffer(playerInfo, playerConfig, cards, year, ctx, strongList, pickCard, heroCardCount, weakHeroCard, true, allowHeroCapBySell, forceIndependentRates);
            if (score == null) // 不参与本次选择（满级/超上限无法换位等）
                continue;
            // 加入分数列表
            scoredCards.Add((pickCard, score.Value));
        }

        // 没有可买的候选（如满包且无可卖弱卡、或只剩满级同卡）：不再为"看未来存钱"而跳过，
        // 因为现在有刷新与锁卡，想留的卡可以锁、想要的卡可以刷新找，攒钱没有收益
        if (scoredCards.Count == 0)
        {
            GameLog.Debug($"AI玩家{playerInfo.pid} 本回合没有可买候选（金币{playerInfo.gold}），结束购买");
            return false;
        }

        // 预设优先：候选里只要有预设卡，就只在预设卡内部比较分数（分最高者先买，只剩 1 张就直接买）；
        // 预设卡全部买不进时，才进入下面"其他卡"的评分对比流程
        var presetScored = scoredCards.Where(x => IsPresetCard(playerInfo, x.card.cardId)).ToList();
        if (presetScored.Count > 0)
        {
            presetScored.Sort((a, b) => b.score.CompareTo(a.score));
            var presetSb = new StringBuilder();
            presetSb.AppendLine($"{playerInfo.playerNameText.text} 预设优先选卡 候选数量: {presetScored.Count}");
            foreach (var item in presetScored)
            {
                var presetCfg = HeroConfig.GetConfig(item.card.cardId);
                presetSb.AppendLine($"  预设卡 {presetCfg.Name}({item.card.cardId}) 分数: {item.score} 价格: {item.card.price} 金币: {playerInfo.gold}");
                if (TryBuyCandidate(playerInfo, item.card, presetSb))
                {
                    GameLog.Debug(presetSb.ToString());
                    return true;
                }
            }
            GameLog.Debug(presetSb.ToString());
        }

        // 其他卡：排除预设卡后按原有评分口径比较（预设卡已在上面优先处理）
        scoredCards = scoredCards.Where(x => !IsPresetCard(playerInfo, x.card.cardId)).ToList();
        if (scoredCards.Count == 0)
        {
            GameLog.Debug($"AI玩家{playerInfo.pid} 没有其他可买候选（预设卡均已尝试），结束购买");
            return false;
        }

        //scoredCards的key的priceI前三3的卡分别（1.5，1.3，1.1）
        if (scoredCards.Count >= 5 && scoredCards.Max(x => x.score) < 1.6f)
        {
            var top3Cards = scoredCards.OrderByDescending(x => x.card.price).Take(3).ToList();
            for (int i = 0; i < top3Cards.Count; i++)
            {
                var card = top3Cards[i];
                var index = scoredCards.FindIndex(x => x.card == card.card);
                scoredCards[index] = (card.card, card.score * (1.6f - i * 0.2f));
            }
        }

        scoredCards = scoredCards.OrderByDescending(x => x.score).ToList();
        //日志打印scoredCards和selectedCard

        var sb = new StringBuilder();
        sb.AppendLine($"{playerInfo.playerNameText.text} 选卡 scoredCards数量: {scoredCards.Count}");
        for (int i = 0; i < scoredCards.Count; i++)
        {
            var card = scoredCards[i];
            var logCfg = HeroConfig.GetConfig(card.card.cardId);
            sb.AppendLine($"  [{i+1}] 卡片ID: {card.card.cardId}, 名称: {logCfg.Name}, 分数: {card.score}, 价格: {card.card.price}, 品质: {HeroScenario.GetQuality(logCfg)}, 品质系数: {GetQualityBias(HeroScenario.GetQuality(logCfg), playerInfo):F2}");
        }

        // 聪明度越高候选池越窄（只在最优的几张里挑）；越低越宽（更容易随机到次优卡）
        int pickPool = smart >= 0.7f ? 3 : (smart >= 0.4f ? 4 : 6);
        if (scoredCards.Count > pickPool)
            scoredCards = scoredCards.Take(pickPool).ToList();

        // 尝试购买：按分数加权随机挑一张；若买不进（如满包且无可卖弱卡），跳过该卡继续挑下一张。
        // 全部失败才返回 false，由调用方把该玩家标记跳过（防死循环）。
        var tryPool = new List<(ShopOffer card, float score)>(scoredCards);
        while (tryPool.Count > 0)
        {
            // 根据分数计算总权重
            float totalWeight = tryPool.Sum(item => item.score);
            float randomValue = totalWeight > 0f ? SysRandom.Range(0f, totalWeight) : 0f;

            // 根据随机值和权重选择卡片
            float cumulativeWeight = 0f;
            int pickIndex = tryPool.Count - 1;
            for (int i = 0; i < tryPool.Count; i++)
            {
                cumulativeWeight += tryPool[i].score;
                if (randomValue <= cumulativeWeight)
                {
                    pickIndex = i;
                    break;
                }
            }

            ShopOffer selectedCard = tryPool[pickIndex].card;
            tryPool.RemoveAt(pickIndex);

            sb.AppendLine($"选中卡片: ID={selectedCard.cardId}, 名称={HeroConfig.GetConfig(selectedCard.cardId).Name}, roll={randomValue}, 英雄卡={selectedCard.isHero}");
            if (TryBuyCandidate(playerInfo, selectedCard, sb))
            {
                GameLog.Debug(sb.ToString());
                return true;
            }
        }

        GameLog.Debug(sb.ToString());
        return false;
    }

    // 尝试买入一张候选：先按需卖卡凑钱，再处理英雄卡上限与腾位，最后走真实购买入口；买不进返回 false
    private static bool TryBuyCandidate(PlayerInfo playerInfo, ShopOffer selectedCard, StringBuilder sb)
    {
        // 买不起的预设卡：按"卖非预设卡凑钱"规则先卖再买（凑不够则不卖、换下一张候选）
        if (playerInfo.gold < selectedCard.price && !TrySellCardsToAfford(playerInfo, selectedCard))
        {
            sb.AppendLine($"  跳过 {HeroConfig.GetConfig(selectedCard.cardId).Name}：卖卡凑钱不足(金币{playerInfo.gold} 价格{selectedCard.price})");
            return false;
        }

        bool sameCard = playerInfo.cards.ContainsKey(selectedCard.cardId);
        int heroCardCountNow = playerInfo.GetHeroCardList().Count;
        // 新英雄种类上限：达到硬上限直接跳过；超过软上限时先卖弱卡腾位，保证买入后回到软上限
        if (selectedCard.isHero && !sameCard)
        {
            if (heroCardCountNow >= GetHeroCardHardCap(playerInfo))
            {
                GameLog.Debug($"AI玩家{playerInfo.pid} 英雄卡已达硬上限{GetHeroCardHardCap(playerInfo)}，跳过新英雄 {HeroConfig.GetConfig(selectedCard.cardId).Name}");
                return false;
            }

            int softCap = GetHeroCardSoftCap(playerInfo);
            if (heroCardCountNow >= softCap)
                SellWeakCards(playerInfo, heroCardCountNow + 1 - softCap); // 卖出多余的弱卡腾位
        }

        if (CardShopManager.Instance.BuyOffer(playerInfo, selectedCard))
            return true;

        GameLog.Debug($"AI玩家{playerInfo.pid} 买卡失败跳过 {HeroConfig.GetConfig(selectedCard.cardId).Name}，继续尝试下一张");
        return false;
    }

    // 把"买不起但值得卖卡凑钱"的预设卡补进候选：与 FilterOffers 其余口径一致（英雄卡、非满级同卡），
    // 金币不足在这里刻意放行；是否真能凑够在购买前由 TrySellCardsToAfford 统一结算
    private static void AddUnaffordablePresetOffers(PlayerInfo playerInfo, List<ShopOffer> offers, List<ShopOffer> result)
    {
        if (playerInfo == null || offers == null || result == null)
            return;

        foreach (var offer in offers)
        {
            if (offer == null || !offer.isHero)
                continue;
            if (playerInfo.gold >= offer.price)
                continue; // 买得起：FilterOffers 已处理
            if (!IsPresetCard(playerInfo, offer.cardId))
                continue;
            int exp;
            if (playerInfo.cards.TryGetValue(offer.cardId, out exp) && HeroSelectionTool.IsHeroCardMaxLevel(exp))
                continue; // 满级同卡买入无收益
            if (result.Exists(c => c.cardId == offer.cardId))
                continue;
            result.Add(offer);
        }
    }

    // 买不起的预设卡：卖非预设卡凑钱，凑够才卖（凑不够一张都不卖，避免白卖）
    // 可卖：非预设、非主公、非初始卡、非当回合买入、卡级<3；未上阵优先，
    // 上阵卡仅当战力在上阵阵容中排后三（人数<=3 时都算后三）才允许卖
    private static bool TrySellCardsToAfford(PlayerInfo playerInfo, ShopOffer offer)
    {
        if (playerInfo == null || offer == null || playerInfo.playerConfig == null)
            return false;

        int need = offer.price - playerInfo.gold;
        if (need <= 0)
            return true; // 已经买得起
        if (!IsPresetCard(playerInfo, offer.cardId))
            return false; // 只对预设卡破例卖卡凑钱

        var cfg = playerInfo.playerConfig;
        var lineup = playerInfo.GetStrongCardList(playerInfo.GetSlotCount()).Select(x => x.Item1).ToList();
        var lineupSet = new HashSet<int>(lineup);
        // 上阵卡按战力升序取后三，只有战力最低的这三张允许卖
        var weakLineup = new HashSet<int>(lineup.OrderBy(heroId => GetCardPower(playerInfo, heroId)).Take(3));

        var candidates = new List<Tuple<int, bool, int>>(); // heroId、是否上阵、可返还金币
        int sellableTotal = 0;
        foreach (var kv in playerInfo.cards)
        {
            int cardId = kv.Key;
            if (!ConfigManager.IsHeroCard(cardId))
                continue;
            if (IsPresetCard(playerInfo, cardId))
                continue; // 预设卡不卖
            if (playerInfo.boughtThisShopCards.Contains(cardId))
                continue; // 当回合买入不卖
            if (cfg.InitCards != null && cfg.InitCards.Contains(cardId))
                continue; // 初始卡不卖
            if (HeroSelectionTool.GetCardLevel(kv.Value, true) >= 3)
                continue; // 3星及以上成型主力不卖

            bool inLineup = lineupSet.Contains(cardId);
            if (inLineup && !weakLineup.Contains(cardId))
                continue; // 上阵卡只有战力排后三时才允许卖

            int refund = PlayerInfo.GetSellGold(HeroSelectionTool.GetPrice(HeroConfig.GetConfig(cardId)), kv.Value);
            candidates.Add(new Tuple<int, bool, int>(cardId, inLineup, refund));
            sellableTotal += refund;
        }
        if (sellableTotal < need)
            return false; // 凑不够：一张都不卖

        // 未上阵优先卖，其次战力低的优先
        candidates.Sort((a, b) =>
        {
            if (a.Item2 != b.Item2)
                return a.Item2 ? 1 : -1;
            return GetCardPower(playerInfo, a.Item1).CompareTo(GetCardPower(playerInfo, b.Item1));
        });

        int goldBefore = playerInfo.gold;
        int collected = 0;
        var soldNames = new List<string>();
        foreach (var candidate in candidates)
        {
            if (collected >= need)
                break;
            collected += candidate.Item3;
            soldNames.Add($"{HeroConfig.GetConfig(candidate.Item1).Name}(+{candidate.Item3}金)");
            playerInfo.SellCard(candidate.Item1);
        }
        GameLog.Debug($"AI玩家{playerInfo.pid} 买预设卡{HeroConfig.GetConfig(offer.cardId).Name}(价格{offer.price} 原金币{goldBefore}) 卖卡凑钱：{string.Join("、", soldNames)}");
        return true;
    }

    // 卡牌战力（与 GetStrongCardList 同口径）：价格 × 卡等级
    private static int GetCardPower(PlayerInfo playerInfo, int cardId)
    {
        if (playerInfo == null)
            return 0;
        var heroCfg = HeroConfig.GetConfig(cardId);
        if (heroCfg == null)
            return 0;
        int exp;
        if (!playerInfo.cards.TryGetValue(cardId, out exp))
            return 0;
        return HeroSelectionTool.GetPrice(heroCfg) * HeroSelectionTool.GetCardLevel(exp, true);
    }

    // 品质偏好系数：按当前商店实际出卡概率线性插值——概率最高的品质取 QualityBiasMax(2.0)、最低取 QualityBiasMin(0.5)
    // 概率来源与真实刷牌一致：独立买卡(ShopType=1)按该玩家等级读 PlayerLevelConfig；共享轮换按存活最高玩家等级推算
    // 品质1概率 = 100 - 品质2 - 品质3 - 品质4 - 品质5
    private static float GetQualityBias(int quality, PlayerInfo playerInfo, bool forceIndependentRates = false)
    {
        int q2, q3, q4, q5;
        var shopMgr = CardShopManager.Instance;
        if (forceIndependentRates || (shopMgr != null && shopMgr.Mode != null && shopMgr.Mode.Type == ShopModeType.Independent))
        {
            var lvCfg = PlayerLevelConfig.GetConfig(Mathf.Clamp(playerInfo.level, 1, GameConst.PlayerMaxLevel));
            if (lvCfg == null)
                return 1f; // UI 数据未就绪：不加不减
            q2 = lvCfg.Quality2Rate;
            q3 = lvCfg.Quality3Rate;
            q4 = lvCfg.Quality4Rate;
            q5 = lvCfg.Quality5Rate;
        }
        else
        {
            // 共享商店：与真实出卡同一口径
            HeroSelectionTool.GetSharedShopQualityRates(out q2, out q3, out q4, out q5);
        }

        float[] rates =
        {
            Mathf.Max(0f, 100f - q2 - q3 - q4 - q5),
            Mathf.Max(0f, q2),
            Mathf.Max(0f, q3),
            Mathf.Max(0f, q4),
            Mathf.Max(0f, q5),
        };
        float min = rates[0];
        float max = rates[0];
        foreach (var r in rates)
        {
            if (r < min) min = r;
            if (r > max) max = r;
        }
        if (max <= min)
            return 1f; // 各品质概率相同，无偏好

        int idx = Mathf.Clamp(quality - 1, 0, rates.Length - 1);
        float bias = AIConst.QualityBiasMin
            + (AIConst.QualityBiasMax - AIConst.QualityBiasMin) * (rates[idx] - min) / (max - min);
        // 强卡设下限：低等级阶段高品质概率最低会被压到 QualityBiasMin，抬高获取意愿
        if (quality >= 5)
            bias = Mathf.Max(bias, AIConst.QualityBias5Floor);
        else if (quality == 4)
            bias = Mathf.Max(bias, AIConst.QualityBias4Floor);
        return bias;
    }

    // 升星导向收益：重复卡的"距下一星卡数"越近收益越高（1张=1.0、2张=0.6、3张=0.35、更远=0.15）；
    // 上阵主力额外×1，预备席×StarUpBenchFactor（上阵卡的星级才直接计入阵容价值）。已满级返回 0。
    private static float GetStarUpGain(PlayerInfo playerInfo, List<int> strongList, int cardId)
    {
        if (playerInfo == null || !playerInfo.cards.TryGetValue(cardId, out int exp) || exp <= 0)
            return 0f;
        if (HeroSelectionTool.IsHeroCardMaxLevel(exp))
            return 0f;

        int level = HeroSelectionTool.GetCardLevel(exp, true);
        int nextNeed = HeroSelectionTool.GetCardExpByLevel(level + 1);
        int remaining = nextNeed - exp;
        float prox = remaining <= 1 ? 1f : (remaining == 2 ? 0.6f : (remaining == 3 ? 0.35f : 0.15f));
        bool inLineup = strongList != null && strongList.Contains(cardId);
        return prox * (inLineup ? 1f : AIConst.StarUpBenchFactor);
    }

    private static float GetSellCostBias(int cardPrice, int year, PlayerConfig cfg)
    {
        if (cardPrice <= 0 || cfg == null || year <= 0)
            return 0f;

        float accumulated = Mathf.Max(0f, cfg.AccumulatedCostBias) * Mathf.Sqrt(year);
        int targetCost = Mathf.Max(1, Mathf.RoundToInt(accumulated));

        // Prefer selling cards that are low relative to targetCost
        if (cardPrice <= targetCost)
            return -0.6f - Mathf.Max(0, targetCost - cardPrice) * 0.25f;
        if (cardPrice <= targetCost + 1)
            return -0.25f;
        return 0.2f; // high-cost cards are less likely to be sold
    }

    // 找最该卖的英雄卡：按"阵容价值"升序（价格×羁绊贡献），保护正在组的国家/职业/好友拼图
    public static Tuple<int, int> FindWeakCard(PlayerInfo playerInfo)
    {
        var cards = playerInfo.cards;
        var strongList = playerInfo.GetStrongCardList(playerInfo.GetSlotCount()).Select(x => x.Item1).ToList();
        var ctx = BuildContext(playerInfo, strongList);

        List<Tuple<int, float, int>> sortDataList = new List<Tuple<int, float, int>>(); // heroId, 阵容价值, 价格

        // 卖卡意向基准：以本家"同卡堆总价(单价×张数)"最高的卡堆为基数，其他卡堆按占比得倍率（总价越高越不舍得卖）
        float maxStackValue = 0f;
        foreach (var kv in cards)
        {
            if (!ConfigManager.IsHeroCard(kv.Key))
                continue;
            var stackCfg = HeroConfig.GetConfig(kv.Key);
            if (stackCfg == null)
                continue;
            maxStackValue = Mathf.Max(maxStackValue, HeroSelectionTool.GetPrice(stackCfg) * kv.Value);
        }

        foreach (int cardId in cards.Keys)
        {
            if (!ConfigManager.IsHeroCard(cardId))
                continue;

            // 当回合买入的新卡，当回合不卖
            if (playerInfo.boughtThisShopCards.Contains(cardId))
                continue;

            // 预设卡不卖：名单卡是长期目标，腾位/回收超上限时都不参与
            if (IsPresetCard(playerInfo, cardId))
                continue;

            var heroCfg = HeroConfig.GetConfig(cardId);
            var price = HeroSelectionTool.GetPrice(heroCfg);

            // 尽量不卖高星卡（保护3星及以上）
            int cardLevel = HeroSelectionTool.GetCardLevel(cards[cardId], true);
            if (cardLevel >= 3) // 3级及以上视为未来潜力，跳过
                continue;

            // 如果已有多张并且已经接近升星（如2级且有2张及以上），也尽量保护
            if (cards[cardId] >= 2 && cardLevel >= 2)
                continue;

            if (playerInfo.playerConfig.InitCards != null && playerInfo.playerConfig.InitCards.Contains(cardId))
                continue; //初始卡不删

            float value = GetLineupValue(ctx, heroCfg);
            // 总价倍率：卡堆总价占本家最高卡堆的比例，线性映射到 [1, 3] 倍——低总价的卡堆卖得更靠前
            float stackRatio = maxStackValue > 0f ? price * cards[cardId] / maxStackValue : 1f;
            float stackMultiplier = AIConst.SellValueMultiplierMin
                + (AIConst.SellValueMultiplierMax - AIConst.SellValueMultiplierMin) * Mathf.Clamp01(stackRatio);
            value *= stackMultiplier;
            float sellBias = GetSellCostBias(price, GameManager.Instance.year, playerInfo.playerConfig);
            value *= 1f + sellBias;
            sortDataList.Add(new Tuple<int, float, int>(cardId, value, price));
        }

        if (sortDataList.Count == 0)
            return null;

        // 记录 debug：列出候选的卖卡及其计算值
        var sb = new StringBuilder();
        sb.AppendLine($"{playerInfo.playerNameText.text} 卖卡候选数: {sortDataList.Count}");
        foreach (var t in sortDataList)
        {
            int id = t.Item1;
            var cfg = HeroConfig.GetConfig(id);
            int lvl = HeroSelectionTool.GetCardLevel(cards[id], true);
            int cnt = cards[id];
            float price = t.Item3;
            float sellBias = GetSellCostBias((int)price, GameManager.Instance.year, playerInfo.playerConfig);
            sb.AppendLine($"  卡ID:{id}, 名称:{cfg.Name}, 等级:{lvl}, 数量:{cnt}, 价格:{price}, 价值:{t.Item2:F2}, sellBias:{sellBias:F2}");
        }
        GameLog.Debug(sb.ToString());

        sortDataList.Sort((a, b) => a.Item2.CompareTo(b.Item2)); // 价值升序，最弱在前
        var weakest = sortDataList[0];
        return new Tuple<int, int>(weakest.Item1, weakest.Item3);
    }

    // 单张候选卡的评分（买卡与锁卡共用同一口径）；返回 null 表示该卡本次不参与选择（满级/超上限无法换位等）
    // includeNoise=false 时不叠加"聪明度抖动"，用于锁卡时比较真实的分数差距
    private static float? ScoreOffer(PlayerInfo playerInfo, PlayerConfig playerConfig, Dictionary<int, int> cards,
        int year, AiContext ctx, List<int> strongList, ShopOffer pickCard, int heroCardCount,
        Tuple<int, int> weakHeroCard, bool includeNoise, bool allowHeroCapBySell = false, bool forceIndependentRates = false)
    {
        float smart = Mathf.Clamp(playerConfig.Intelligence, 1, 99) / 99f;
        float score = 1f;

        // 如果已经拥有该卡片，增加分数（只保留同卡倍率；低等级优先/非主力惩罚/价格偏好已移除）
        bool hasSameCard = cards.ContainsKey(pickCard.cardId);
        if (hasSameCard)
        {
            // 同卡重复买（升星）按配置的同卡倍率计
            score *= playerConfig.SameCardRate;
        }

        if (pickCard.isHero)
        {
            var heroCfg = HeroConfig.GetConfig(pickCard.cardId);
            bool isPreset = IsPresetCard(playerInfo, pickCard.cardId);
            // 新英雄种类受上限约束：软上限=上阵格+Cardherolimit，硬上限=min(软上限+1, 背包绝对上限)。
            // 达到硬上限后不再买新种类；位于软上限与硬上限之间时，只能卖弱卡换入（买入后回到软上限）。
            // 预设阵容卡豁免"换卡性价比"两道门槛（预设是长期目标，不按当期价格差淘汰），
            // 否则中后期新英雄种类会被 year-8 价格差规则整段锁死，预设卡永远换不进来
            if (!hasSameCard)
            {
                if (heroCardCount >= GetHeroCardHardCap(playerInfo) && !allowHeroCapBySell)
                    return null;
                if (!isPreset && heroCardCount >= GetHeroCardSoftCap(playerInfo))
                {
                    if (weakHeroCard == null) //没有可以换的卡
                        return null;
                    if (pickCard.price < weakHeroCard.Item2)
                        return null; //没必要换更弱的卡
                    if (year > 8 && pickCard.price < weakHeroCard.Item2 + year - 8)
                        return null; //新卡价格还不如旧卡，没必要换
                }
            }
            int quality = HeroScenario.GetQuality(heroCfg);
            // 品质偏好：按本回合商店实际出卡概率提升——概率最高的品质系数 2.0、最低 0.5，中间线性插值
            score *= GetQualityBias(quality, playerInfo, forceIndependentRates);
            // 品质价值偏好（温和版）：阵容价值按"每 1 金强度"= 品质系数² ÷ 价格 衡量，开平方压平档位差距。
            // 系数取自 CombatConst.QualityAttrFactors（与战斗面板同源，不硬编码）；Q1 归一后约为 1.00/0.93/0.87/0.83/0.79
            float qf = CombatConst.QualityAttrFactors[Mathf.Clamp(quality - 1, 0, CombatConst.QualityAttrFactors.Length - 1)];
            score *= Mathf.Sqrt(2f * qf * qf / Mathf.Max(1f, pickCard.price)); // 2 = 品质1价格，仅作归一化基准

            // 许愿：候选卡是"当前玩家自己许愿的英雄"时，拿取意愿 ×2
            if (HeroSelectionTool.IsWishedHero(playerInfo, pickCard.cardId))
                score *= AIConst.WishCardBias;

            // 预设阵容：不再用倍率加权，改由 AiCheckBuyCard 的"预设优先"两段式处理
            // （候选里有预设卡就只在预设卡内比较分数，没有预设候选才比较其他卡）

            // 保位：预设还没拿齐且当前有空卡种类位时，非预设的新英雄降权，把空位留给预设卡
            if (!isPreset && !hasSameCard && heroCardCount < GetHeroCardSoftCap(playerInfo) && HasMissingPresetCards(playerInfo))
                score *= AIConst.PresetSlotReserveDiscount;

            // 升星导向：重复卡按"距下一星的卡数"加权（越近越高），上阵主力额外加成。
            // 阵容价值=价格×星级，升星是乘法收益：把资源集中到核心卡升星，而非到处买新卡换血
            if (hasSameCard)
            {
                float starGain = GetStarUpGain(playerInfo, strongList, pickCard.cardId);
                if (starGain > 0f)
                    score *= 1f + AIConst.StarUpBias * starGain;
            }

            // 近战/远程与羁绊统计均按"新增英雄"计算：重复卡（升星）只吃同卡分
            bool isNewHero = !strongList.Contains(pickCard.cardId);

            // 羁绊自发倾向：让 AI 顺着已有阵容的魏国卡/同职业/同好友组继续补，
            // 不依赖 Like 是否覆盖到（各流派的取向已在预设名单生成阶段决定）
            // force：按已有同阵营人数推进同阵营护盾档位(2/3/4/5/6人→Lv1~5)
            score *= 1f + AIConst.SelfForceBias * GetSideGain(ctx, heroCfg, isNewHero);
            // job：按推进或达成职业连锁档位(1/2/3/4/5人→Lv1~5)计
            score *= 1f + AIConst.SelfJobBias * GetJobGain(ctx, heroCfg, isNewHero);
            // friend：按连线档位(2~6人)/特殊连锁组进度/每回合金币组计
            score *= 1f + AIConst.SelfFriendBias * GetFriendGain(ctx, pickCard.cardId);
            // 远近搭配：缺哪类补哪类，同类堆多则扣分（保留聪明度折扣）
            score *= 1f + playerConfig.BalanceFactor * GetBalanceGain(ctx, heroCfg, isNewHero) * smart;
        }

        // 如果不是已拥有的同卡，根据拥有人数惩罚热门卡
        if (!hasSameCard)
        {
            //获取现在拥有这张卡牌的存活玩家人数（已淘汰玩家不再抢卡，不计入）
            int playersWithThisCard = 0;
            foreach (var ckPlayer in GameManager.Instance.players)
            {
                if (ckPlayer.isEliminated)
                    continue;
                if (ckPlayer.cards.ContainsKey(pickCard.cardId))
                    playersWithThisCard++;
            }

            // 线性惩罚：每多一名对手持有该卡按玩家"风险把控"强度折损，并设下限，避免热门核心卡被挤出候选池
            if (playersWithThisCard > 0)
                score *= Mathf.Max(AIConst.HotCardPenaltyFloor,
                    1f - AIConst.HotCardPenaltyPerPlayer * playerConfig.OwnTooMuchCardRate * playersWithThisCard);
        }

        // 聪明度越低，评分抖动越大（看走眼/手滑选到差卡）
        if (includeNoise)
            score *= 1f + SysRandom.Range(-1f, 1f) * (1f - smart) * 0.5f;

        return score;
    }

    // AI 回合末锁卡判定：只锁预设名单内的卡——商店里出现预设卡、本回合买不起（卖卡也凑不够）时，
    // 按评分取最高的一张锁到下回合（保持原卡位，下回合结束自动解锁）；非预设卡一律不锁
    public static bool TryAiLockCard(PlayerInfo playerInfo, List<ShopOffer> offers, out int lockedHeroId)
    {
        lockedHeroId = 0;
        if (playerInfo == null || offers == null)
            return false;

        int year = GameManager.Instance.year;
        var playerConfig = playerInfo.playerConfig;
        var cards = playerInfo.cards;

        // 锁卡评估必须包含"当前买不起"的卡，且只看预设名单内的卡
        var candidates = FilterOffers(playerInfo, offers, true)
            .Where(offer => IsPresetCard(playerInfo, offer.cardId))
            .ToList();
        if (candidates.Count == 0)
            return false;

        var heroCardCount = playerInfo.GetHeroCardList().Count;
        Tuple<int, int> weakHeroCard = heroCardCount >= GetHeroCardSoftCap(playerInfo) ? FindWeakCard(playerInfo) : null;
        var strongList = playerInfo.GetStrongCardList(playerInfo.GetSlotCount()).Select(x => x.Item1).ToList();
        var ctx = BuildContext(playerInfo, strongList);

        var scored = new List<(ShopOffer card, float score)>();
        foreach (var offer in candidates)
        {
            float? score = ScoreOffer(playerInfo, playerConfig, cards, year, ctx, strongList, offer, heroCardCount, weakHeroCard, false);
            if (score == null)
                continue;
            scored.Add((offer, score.Value));
        }
        if (scored.Count == 0)
            return false;

        scored = scored.OrderByDescending(x => x.score).ToList();
        var top = scored[0];
        // 买得起就不需要锁（买卡阶段已处理）；卖卡能凑够的也已在买卡阶段处理，能走到这里说明本回合确实买不进
        if (playerInfo.gold >= top.card.price)
            return false;

        lockedHeroId = top.card.cardId;
        var topCfg = HeroConfig.GetConfig(top.card.cardId);
        GameLog.Debug($"AI玩家{playerInfo.pid} 锁预设卡 {topCfg?.Name}({lockedHeroId}) 分数{top.score:F2} 金币{playerInfo.gold} 价格{top.card.price} 预设候选{scored.Count}张");
        return true;
    }

    // ---- 英雄卡数量上限 ----
    // 软上限=当前上阵格数+Cardherolimit（正常持有量），超过后要立刻卖卡回到软上限；
    // 硬上限=min(软上限+1, 背包绝对上限)（瞬时溢出上限），达到后不再买新英雄种类

    // 预设阵容缓存（PlayerConfig.Id → 名单），与 PlayerInfo.fixCards 同步（后者负责存档）
    private static readonly Dictionary<int, List<int>> fixCardCache = new Dictionary<int, List<int>>();

    public static List<int> GetFixCards(int configId)
    {
        List<int> list;
        return fixCardCache.TryGetValue(configId, out list) ? list : null;
    }

    // 读档时清空预设缓存（缓存按 PlayerConfig.Id 静态存放，切换/重开存档不会自动失效）
    public static void ClearFixCardCache()
    {
        fixCardCache.Clear();
    }

    // 开局按自身 Strategy 生成预设阵容（生成逻辑见 AI/PresetStrategy*.cs），只生成一次；
    // 读档后 fixCards 为空时，会在进入商店买牌时按当前配置重新生成，之后走正常流程
    private static void EnsureFixCards(PlayerInfo playerInfo)
    {
        var playerConfig = playerInfo.playerConfig;
        if (playerConfig == null || playerConfig.FixCardQuota <= 0)
            return;
        if (playerInfo.fixCards.Count > 0)
        {
            fixCardCache[playerConfig.Id] = playerInfo.fixCards;   // 本局已生成过，直接同步到缓存
            return;
        }
        playerInfo.fixCards.AddRange(BuildPresetCards(playerConfig));
        fixCardCache[playerConfig.Id] = playerInfo.fixCards;
        GameLog.Debug($"AI玩家{playerInfo.pid} 预设阵容(配额码{playerConfig.FixCardQuota} → 实际{playerInfo.fixCards.Count}张)：{string.Join(",", playerInfo.fixCards)}");
    }

    // 按配置生成预设名单（不依赖 PlayerInfo：开局生成与 Editor 预设模拟器共用）
    // 各打法（flex/highquality/friendfirst/kingdomfirst/jobfirst）的取向由 AI/PresetStrategies/PresetStrategy*.cs 分别实现，
    // 这里只按 PlayerConfig.Strategy 分发；张数仍按 FixCardQuota 四位配额解析
    public static List<int> BuildPresetCards(PlayerConfig playerConfig)
    {
        return PresetStrategyFactory.Build(playerConfig);
    }
    // 预设阵容腾位：名单卡还没拿齐时，卖掉"总价最低的非预设卡"（低价低星优先），
    // 否则卡种类位会被早期杂卡占死，预设卡永远买不进来（实测达成率只有 22%）。
    // 腾位可打破常规卖卡保护：主公 / 初始卡 / 3星主力都可卖；但预设卡本身不卖，
    // 上阵卡先"锁定"（可锁多张），只有战力排后三的才允许卖。
    // 只按总价（品质×张数）从低到高优先，高品质/多张卡加惩罚尽量后卖；每回合最多腾 3 个。
    private static void MakeRoomForFixCards(PlayerInfo playerInfo)
    {
        var playerConfig = playerInfo.playerConfig;
        var presetCards = GetPresetCards(playerInfo);
        if (playerConfig == null || presetCards == null || presetCards.Count == 0)
            return;

        // 只腾"缺口数"：已有空位先抵扣（空位交给保位规则留给预设卡），缺口最多按 3 个/回合处理；
        // 卖完最多到"软上限 - 缺口"，不会把阵容卖空
        int missing = 0;
        foreach (int heroId in presetCards)
        {
            if (!playerInfo.cards.ContainsKey(heroId))
                missing++;
        }
        if (missing <= 0)
            return;

        int softCap = GetHeroCardSoftCap(playerInfo);
        int freeSlots = Mathf.Max(0, softCap - playerInfo.GetHeroCardList().Count);
        int sellCount = Mathf.Min(missing - freeSlots, FixRoomMaxSellPerRound);
        if (sellCount <= 0)
            return;

        for (int sellRound = 0; sellRound < sellCount; sellRound++)
        {
            // 上阵主力先"锁定"（可锁多张）：只有战力排后三的上阵卡允许卖，其余上阵卡不参与腾位
            var lineup = playerInfo.GetStrongCardList(playerInfo.GetSlotCount()).Select(x => x.Item1).ToList();
            var lineupSet = new HashSet<int>(lineup);
            var weakLineup = new HashSet<int>(lineup.OrderBy(heroId => GetCardPower(playerInfo, heroId)).Take(3));

            int sellCardId = 0;
            int sellTotalValue = int.MaxValue;
            foreach (int cardId in playerInfo.GetHeroCardList())
            {
                // 腾位可打破常规卖卡保护：主公 / 初始卡 / 3星主力都可卖；
                // 但预设卡本身不卖，上阵卡只有战力后三才允许卖
                if (presetCards.Contains(cardId))
                    continue;
                if (lineupSet.Contains(cardId) && !weakLineup.Contains(cardId))
                    continue;
                int cardCount;
                if (!playerInfo.cards.TryGetValue(cardId, out cardCount) || cardCount <= 0)
                    continue;
                var heroCfg = HeroConfig.GetConfig(cardId);
                if (heroCfg == null)
                    continue;
                // 总价 ∝ 品质 × 张数（单卡价格 = 品质 × 2）；高品质/多张卡加惩罚，尽量后卖、少伤主力
                bool protectedCard = HeroScenario.GetQuality(heroCfg) >= AIConst.SellKeepQuality || cardCount >= AIConst.SellKeepLevel;
                int totalValue = HeroScenario.GetQuality(heroCfg) * cardCount + (protectedCard ? FixRoomProtectedPenalty : 0);
                if (totalValue < sellTotalValue)
                {
                    sellTotalValue = totalValue;
                    sellCardId = cardId;
                }
            }
            if (sellCardId <= 0)
                return;
            playerInfo.SellCard(sellCardId);
        }
    }

    public static int GetHeroCardSoftCap(PlayerInfo playerInfo)
    {
        if (playerInfo == null || playerInfo.playerConfig == null)
        {
            GameLog.Warn("GetHeroCardSoftCap 参数为空，上限按0处理");
            return 0;
        }
        return playerInfo.GetSlotCount() + playerInfo.playerConfig.Cardherolimit;
    }

    public static int GetHeroCardHardCap(PlayerInfo playerInfo)
    {
        return Mathf.Min(GetHeroCardSoftCap(playerInfo) + 1, GameConst.PlayerMaxHeroCards);
    }

    // 超出软上限时逐张卖出最弱的卡，直到回到软上限
    private static void TrimHeroCardsToSoftCap(PlayerInfo playerInfo)
    {
        int softCap = GetHeroCardSoftCap(playerInfo);
        int guard = 0;
        while (playerInfo.GetHeroCardList().Count > softCap && guard++ < GameConst.PlayerMaxHeroCards)
        {
            var weak = FindWeakCard(playerInfo);
            if (weak == null)
            {
                GameLog.Debug($"AI玩家{playerInfo.pid} 英雄卡{playerInfo.GetHeroCardList().Count}张超出软上限{softCap}，但暂无可卖弱卡");
                return;
            }
            GameLog.Debug($"AI玩家{playerInfo.pid} 英雄卡超出软上限{softCap}，卖出最弱卡 {HeroConfig.GetConfig(weak.Item1).Name}");
            playerInfo.SellCard(weak.Item1);
        }
    }

    // 卖出最多 count 张最弱卡（买入新英雄前腾位）
    private static void SellWeakCards(PlayerInfo playerInfo, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var weak = FindWeakCard(playerInfo);
            if (weak == null)
            {
                GameLog.Debug($"AI玩家{playerInfo.pid} 腾位时已无可卖弱卡，保留现有多余英雄卡待后续回收");
                return;
            }
            playerInfo.SellCard(weak.Item1);
        }
    }

    // ---- AI 选卡评分辅助 ----

    // AI 选卡评分上下文：一次选卡内复用的阵容羁绊快照
    private class AiContext
    {
        public PlayerConfig cfg;
        public List<int> lineup;                                                 // 当前主力上阵英雄(heroId)
        public Dictionary<int, int> sideCount = new Dictionary<int, int>();      // 阵营→同阵营英雄数
        public Dictionary<string, int> jobCount = new Dictionary<string, int>(); // 职业→同职业英雄数
        public int meleeCount;
        public int rangedCount;

        public bool InLineup(int heroId)
        {
            return lineup.Contains(heroId);
        }

        public int GetSideCount(int side)
        {
            return sideCount.TryGetValue(side, out var c) ? c : 0;
        }

        public int GetJobCount(string job)
        {
            return jobCount.TryGetValue(job, out var c) ? c : 0;
        }
    }

    // 统计当前主力阵容的阵营/职业人数与近战远程构成
    private static AiContext BuildContext(PlayerInfo playerInfo, List<int> strongList)
    {
        var ctx = new AiContext();
        ctx.cfg = playerInfo.playerConfig;
        ctx.lineup = strongList;
        foreach (var heroId in strongList)
        {
            var heroCfg = HeroConfig.GetConfig(heroId);
            ctx.sideCount[HeroScenario.GetSide(heroCfg)] = ctx.GetSideCount(HeroScenario.GetSide(heroCfg)) + 1;
            ctx.jobCount[heroCfg.Job] = ctx.GetJobCount(heroCfg.Job) + 1;
            if (HeroSelectionTool.IsMeleeHero(heroCfg))
                ctx.meleeCount++;
            else
                ctx.rangedCount++;
        }
        return ctx;
    }

    // 通用档位：count 达到 thresholds 第 i 档 → 返回 i+1，未达标返回 0（thresholds 需递增）
    private static int GetTierLevel(int count, int[] thresholds)
    {
        var lv = 0;
        for (int i = 0; i < thresholds.Length; i++)
        {
            if (count >= thresholds[i])
                lv = i + 1;
        }
        return lv;
    }

    // 该阵营是否参与同阵营护盾（野=10 不参与，不参与则无国家收益）
    private static bool IsShieldSide(int side)
    {
        var forceCfg = ConfigManager.GetForceConfig(side);
        return forceCfg != null && forceCfg.JoinFactionShield;
    }

    // 国家档位收益：加这张新英雄后能否推进/达成同阵营护盾档位(2/3/4/5/6人→Lv1~5)；重复卡不改变上阵人数
    // force 命中度：品质>=4强卡直接命中(1)，否则按推进同阵营护盾档位计（SideFactor 已并入 force 信任）
    private static float GetForceGain(AiContext ctx, HeroConfig heroCfg, bool isNewHero)
    {
        if (HeroScenario.GetQuality(heroCfg) >= 4)
            return 1f;
        return GetSideGain(ctx, heroCfg, isNewHero);
    }

    private static float GetSideGain(AiContext ctx, HeroConfig heroCfg, bool isNewHero)
    {
        if (!isNewHero || !IsShieldSide(HeroScenario.GetSide(heroCfg)))
            return 0f;

        int count = ctx.GetSideCount(HeroScenario.GetSide(heroCfg));
        int curLv = GetTierLevel(count, CombatConst.FactionShieldCounts);
        int newLv = GetTierLevel(count + 1, CombatConst.FactionShieldCounts);

        float gain;
        if (newLv > curLv)
        {
            gain = 1f + 0.25f * (newLv - 1); // 达成/提升档位：档位越高收益越大
        }
        else
        {
            int nextNeed = 0;
            foreach (var threshold in CombatConst.FactionShieldCounts)
            {
                if (threshold > count)
                {
                    nextNeed = threshold;
                    break;
                }
            }
            gain = nextNeed > 0 ? (float)count / nextNeed * 0.4f : 0f; // 未达档：越接近下一档越高
        }

        // 主公：同阵营已有英雄时额外加权（国家护盾叠主公加成）
        if (ConfigManager.IsKingHero(heroCfg.Id) && count >= 1)
            gain += 0.6f;
        return gain;
    }

    // 职业连锁收益：同职业 1/2/3/4/5 人对应 Lv1~5（等级即人数，封顶5）；重复卡不改变上阵人数
    private static float GetJobGain(AiContext ctx, HeroConfig heroCfg, bool isNewHero)
    {
        if (!isNewHero)
            return 0f;
        int count = ctx.GetJobCount(heroCfg.Job);
        if (count >= 5)
            return 0f; // 已满档不再鼓励堆叠
        return 0.3f * (count + 1); // Lv1=0.3 … Lv5=1.5
    }

    // 好友收益：与阵容内英雄的连线档位(2~6人→Lv1~5) + 特殊连锁组进度 + 每回合金币组
    private static float GetFriendGain(AiContext ctx, int cardId)
    {
        if (ctx.InLineup(cardId))
            return 0f; // 重复卡不新增连线

        float gain = 0f;

        int friendCount = 0;
        foreach (var heroId in ctx.lineup)
        {
            if (ConfigManager.GetFriendLevel(cardId, heroId) > 0)
                friendCount++;
        }
        if (friendCount >= AIConst.FriendLineCounts[0])
        {
            int lv = GetTierLevel(friendCount, AIConst.FriendLineCounts);
            gain += 0.8f + 0.25f * (lv - 1); // 已成团：档位越高收益越大
        }
        else if (friendCount == 1)
        {
            gain += AIConst.FriendGainOneShort; // 差一人成团：拉平到接近成团档(0.8)，鼓励补齐第 2 人
        }

        var relIds = ConfigManager.GetHeroFriendInfo(cardId);
        if (relIds != null)
        {
            foreach (var relId in relIds)
            {
                var relCfg = HeroFriendConfig.GetConfig(relId);
                if (relCfg == null)
                    continue;

                // 该关系组内已上阵的其他成员数（每多一个，特殊技能+1级）
                int present = 0;
                foreach (var memberId in relCfg.Heros)
                {
                    if (memberId == cardId)
                        continue;
                    if (ctx.InLineup(memberId))
                        present++;
                }
                if (present <= 0)
                    continue;

                if (relCfg.SkillId == GameConst.FriendGoldSkillSname)
                    gain += 0.25f; // 每回合金币组
                else if (!string.IsNullOrEmpty(relCfg.SkillId))
                    gain += 0.5f + 0.2f * Math.Min(present, 3); // 特殊连锁：成员越多技能等级越高
                else
                    gain += 0.3f; // 普通好友组，仍走默认连线
            }
        }
        return gain;
    }

    // 远近搭配：缺哪类补哪类(加分)，已堆多的一类再加扣分；上阵不足3人时不参与
    private static float GetBalanceGain(AiContext ctx, HeroConfig heroCfg, bool isNewHero)
    {
        if (!isNewHero || ctx.meleeCount + ctx.rangedCount < 3)
            return 0f;
        int diff = ctx.meleeCount - ctx.rangedCount;
        float advantage = HeroSelectionTool.IsMeleeHero(heroCfg) ? -diff : diff;
        return Mathf.Clamp(advantage, -3f, 3f) / 3f; // -1~1
    }

    // LikeForce 命中判定：候选卡所属势力(side)是否在喜欢的势力Id列表内
    private static bool LikeHasForce(int[] likeForce, int side)
    {
        if (likeForce == null || likeForce.Length == 0)
            return false;
        return System.Array.IndexOf(likeForce, side) >= 0;
    }

    // LikeJob 命中判定：候选卡职业缩写(JobConfig.NameS) 映射回 JobConfig.Id 后是否在喜欢的职业Id列表内
    private static bool LikeHasJob(int[] likeJob, HeroConfig heroCfg)
    {
        if (likeJob == null || likeJob.Length == 0)
            return false;
        int jobId = 0;
        foreach (var jobCfg in JobConfig.ConfigList)
        {
            if (jobCfg.NameS == heroCfg.Job)
            {
                jobId = jobCfg.Id;
                break;
            }
        }
        return jobId != 0 && System.Array.IndexOf(likeJob, jobId) >= 0;
    }

    // LikeFriend 命中判定：候选卡的任一好友组(HeroFriendConfig.Id)是否在喜欢的好友组Id列表内
    private static bool LikeHasFriend(int[] likeFriend, int heroId)
    {
        if (likeFriend == null || likeFriend.Length == 0)
            return false;
        var relIds = ConfigManager.GetHeroFriendInfo(heroId);
        if (relIds == null)
            return false;
        foreach (var relId in relIds)
        {
            if (System.Array.IndexOf(likeFriend, relId) >= 0)
                return true;
        }
        return false;
    }

    // 英雄的阵容价值：价格 × (1 + 阵营/职业/好友羁绊贡献)，贡献越高越不该卖
    private static float GetLineupValue(AiContext ctx, HeroConfig heroCfg)
    {
        float price = HeroSelectionTool.GetPrice(heroCfg);

        int sideCount = ctx.GetSideCount(HeroScenario.GetSide(heroCfg));
        float sideContrib = IsShieldSide(HeroScenario.GetSide(heroCfg)) && sideCount >= 2 ? Mathf.Min(sideCount - 1, 5) / 5f : 0f;

        int jobCount = ctx.GetJobCount(heroCfg.Job);
        float jobContrib = jobCount >= 2 ? Mathf.Min(jobCount - 1, 5) / 5f : 0f;

        int friendCount = 0;
        foreach (var heroId in ctx.lineup)
        {
            if (heroId != heroCfg.Id && ConfigManager.GetFriendLevel(heroCfg.Id, heroId) > 0)
                friendCount++;
        }
        float friendContrib = Mathf.Min(friendCount, 5) / 5f;

        // 羁绊信任固定倍率与选卡评分一致：命中即按 Bias×贡献计价。force(强卡/护盾)最小、job 次之、friend 最大
        float forceContrib = HeroScenario.GetQuality(heroCfg) >= 4 ? 1f : sideContrib;
        float syn = 0f;
        if (LikeHasForce(ctx.cfg.LikeForce, HeroScenario.GetSide(heroCfg)))
            syn += AIConst.ForceBias * forceContrib;
        if (LikeHasJob(ctx.cfg.LikeJob, heroCfg))
            syn += AIConst.JobChainBias * jobContrib;
        if (LikeHasFriend(ctx.cfg.LikeFriend, heroCfg.Id))
            syn += AIConst.FriendBias * friendContrib;
        float value = price * (1f + syn);

        // 近战/远程搭配：已堆多的一类更容易被卖（与选卡评分里的平衡逻辑一致）
        if (ctx.meleeCount + ctx.rangedCount >= 3)
        {
            int diff = ctx.meleeCount - ctx.rangedCount;
            if (HeroSelectionTool.IsMeleeHero(heroCfg) && diff > 0)
                value *= 1f - Mathf.Min(diff, 3) * 0.1f;
            else if (HeroSelectionTool.IsRangedHero(heroCfg) && diff < 0)
                value *= 1f - Mathf.Min(-diff, 3) * 0.1f;
        }
        return value;
    }
}
