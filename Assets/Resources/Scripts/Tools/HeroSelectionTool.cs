using System;
using System.Collections.Generic;
using System.Linq;
using CommonConfig;
using UnityEngine;

// 定义一个单独的工具类
public static class HeroSelectionTool
{
    private static List<Tuple<int, int>> heroPoolCache = new List<Tuple<int, int>>();

    // 获取指定阵营的所有英雄ID
    public static List<int> GetAllHeroIdsBySide(int side)
    {
        List<int> heroIds = new List<int>();
        // 假设HeroConfig有一个方法GetAllConfigs()返回所有英雄配置
        foreach (var config in HeroConfig.ConfigList)
        {
            if (HeroScenario.IsAvailable(config.Id) && HeroScenario.GetSide(config) == side)
            {
                heroIds.Add((int)config.Id);
            }
        }
        return heroIds;
    }

    // 从源ID列表中随机选择指定数量的不重复ID
    public static List<int> GetRandomUniqueIds(List<int> sourceIds, int count)
    {
        List<int> result = new List<int>();
        if (sourceIds == null || sourceIds.Count == 0 || count <= 0)
        {
            return result;
        }

        // 创建源列表的副本以避免修改原列表
        List<int> tempIds = new List<int>(sourceIds);
        int actualCount = Mathf.Min(count, tempIds.Count);

        for (int i = 0; i < actualCount; i++)
        {
            int randomIndex = SysRandom.Range(0, tempIds.Count);
            result.Add(tempIds[randomIndex]);
            tempIds.RemoveAt(randomIndex);
        }

        return result;
    }


    public static void UpdateHeroPoolCache(List<int> heroIds)
    {
        heroPoolCache.Clear();
        foreach (var heroId in heroIds)
        {
            var config = HeroConfig.GetConfig(heroId);
            var rate = 1000 / Math.Max(5, GetPrice(config));
            heroPoolCache.Add(new Tuple<int, int>(heroId, rate));
        }

        heroPoolCache.Sort((a, b) =>
        {
            var configA = HeroConfig.GetConfig(a.Item1);
            var configB = HeroConfig.GetConfig(b.Item1);
            int sideCompare = HeroScenario.GetSide(configA).CompareTo(HeroScenario.GetSide(configB));
            if (sideCompare != 0)
            {
                return sideCompare;
            }

            // 主公（王）排在同阵营非主公之前
            bool isKingA = ConfigManager.IsKingHero(a.Item1);
            bool isKingB = ConfigManager.IsKingHero(b.Item1);
            if (isKingA != isKingB)
            {
                return isKingA ? -1 : 1;
            }

            // 按攻+法总面板排序（无双强度已在 PostModify 并入 Atk，Atk/Ap 为 1星带品质面板）
            return (configB.Atk + configB.Ap).CompareTo(configA.Atk + configA.Ap);
        });

    }

    public static List<int> GetHeroPoolCache()
    {
        // 返回只包含heroId的列表
        List<int> result = new List<int>();
        foreach (var hero in heroPoolCache)
        {
            result.Add(hero.Item1);
        }
        return result;
    }

    // ---- 许愿(wish)机制：每个玩家在4/6/8级各选1个英雄，选中后商店出卡权重×3 ----

    /// <summary>取玩家许愿槽位英雄Id（未选/槽位非法返回0）</summary>
    public static int GetWishHeroId(int pid, int slot)
    {
        var player = GameManager.Instance != null ? GameManager.Instance.GetPlayer(pid) : null;
        if (player == null)
            return 0;
        return GetWishHeroId(player, slot);
    }

    /// <summary>取玩家许愿槽位英雄Id（未选/槽位非法返回0）</summary>
    public static int GetWishHeroId(PlayerInfo player, int slot)
    {
        if (player == null || player.wishHeroes == null)
            return 0;
        if (slot < 0 || slot >= player.wishHeroes.Length)
            return 0;
        return player.wishHeroes[slot];
    }

    /// <summary>写入许愿英雄（选定后由调用方保证不再修改）</summary>
    public static void SetWishHero(PlayerInfo player, int slot, int heroId)
    {
        if (player == null || slot < 0)
            return;
        if (player.wishHeroes == null || player.wishHeroes.Length < GameConst.WishSlotCount)
            player.wishHeroes = new int[GameConst.WishSlotCount];
        if (slot >= player.wishHeroes.Length)
            return;
        player.wishHeroes[slot] = heroId;
    }

    /// <summary>清空玩家所有许愿槽位（调试用）</summary>
    public static void ResetWishes(PlayerInfo player)
    {
        if (player == null)
            return;
        if (player.wishHeroes == null || player.wishHeroes.Length < GameConst.WishSlotCount)
            player.wishHeroes = new int[GameConst.WishSlotCount];
        for (int i = 0; i < player.wishHeroes.Length; i++)
            player.wishHeroes[i] = 0;
    }

    /// <summary>许愿槽位是否已按玩家等级解锁</summary>
    public static bool IsWishSlotUnlocked(PlayerInfo player, int slot)
    {
        if (player == null || slot < 0 || slot >= GameConst.WishUnlockLevels.Length)
            return false;
        return player.level >= GameConst.WishUnlockLevels[slot];
    }

    /// <summary>玩家是否已经许愿过该英雄（用于避免重复选择）</summary>
    public static bool IsWishedHero(PlayerInfo player, int heroId)
    {
        if (player == null || player.wishHeroes == null || heroId == 0)
            return false;
        for (int i = 0; i < player.wishHeroes.Length; i++)
        {
            if (player.wishHeroes[i] == heroId)
                return true;
        }
        return false;
    }

    // 刷牌（共享模式）：先按共享商店品质概率（存活最高玩家等级+高品质加成）roll出品质，再从该品质的英雄池随机选一张（pid用于许愿加权）；
    // 同样排除刷牌者已满级(Lv5)的英雄（开局按首个玩家、刷新按付款玩家）；但板面共用，仍可能出现别人刷出而自己已满级的卡，该类卡买入会失败
    public static int GetRandomHeroIdForSharedShop(int pid)
    {
        return GetRandomHeroIdByQuality(RollQuality(), pid, true);
    }

    // 刷牌（独立买卡）：按玩家等级(PlayerLevelConfig)的品质概率roll出品质，再从该品质英雄池随机选一张（pid用于许愿加权）；
    // 独立商店是玩家私有板面，刷牌时直接排除该玩家已满级(Lv5)的英雄（满级再买不涨经验）
    public static int GetRandomHeroIdByLevel(int level, int pid)
    {
        return GetRandomHeroIdByQuality(RollQualityByLevel(level), pid, true);
    }

    // 商店刷牌权重表：每张卡初始权重 1（首次全随机），每次被刷出后 ×ShopWeightDecay（降低连续重复刷新概率）；
    // 权重只在同一品质内参与加权随机（品质仍由品质概率先 roll 出）。每次商店阶段重置为 1，不参与存档，读档后回到全 1。
    private static Dictionary<int, float> shopHeroWeights = new Dictionary<int, float>();
    private const float ShopWeightDecay = 0.5f;

    // 新商店阶段重置权重（所有卡恢复为 1）
    public static void ResetShopWeights()
    {
        shopHeroWeights.Clear();
    }

    // 某张卡当前权重（未记录则为初始值 1）
    private static float GetShopWeight(int heroId)
    {
        return shopHeroWeights.TryGetValue(heroId, out var w) ? w : 1f;
    }

    // 某张卡被刷出：权重 ×ShopWeightDecay
    public static void DecayShopWeight(int heroId)
    {
        if (heroId == 0)
            return;
        shopHeroWeights[heroId] = GetShopWeight(heroId) * ShopWeightDecay;
    }

    // 按已定品质从英雄池随机选一张（该品质池为空则回退整池随机）；刷出后该卡权重 ×0.5
    // pid>=0 时，该玩家的许愿英雄在此品质内权重 ×3
    // excludePlayerMaxLevel=true 时先剔除该玩家已满级(Lv5)的英雄（仅独立商店私有板面使用，共享板面多人共用不剔除）
    public static int GetRandomHeroIdByQuality(int quality, int pid = -1, bool excludePlayerMaxLevel = false)
    {
        List<int> candidates = new List<int>();
        foreach (var hero in heroPoolCache)
        {
            if (HeroScenario.GetQuality(hero.Item1) == quality)
                candidates.Add(hero.Item1);
        }

        // 该品质池为空（如早期品质4未解锁或全部被ban）时，回退到整个池随机
        if (candidates.Count == 0)
            candidates = GetHeroPoolCache();
        if (candidates.Count == 0)
            return 0;

        if (excludePlayerMaxLevel)
            candidates = FilterPlayerMaxLevelHeroes(candidates, pid);

        int heroId = WeightedPickHero(candidates, pid);
        DecayShopWeight(heroId);
        return heroId;
    }

    // 剔除该玩家已满级(Lv5)的英雄：满级后再买不涨经验，刷出来也无法购买。
    // 该品质池里全部满级时回退原候选，保证商店仍能刷满格子（刷出的满级卡由购买入口拦截）
    private static List<int> FilterPlayerMaxLevelHeroes(List<int> candidates, int pid)
    {
        if (pid < 0 || GameManager.Instance == null)
            return candidates;
        var player = GameManager.Instance.GetPlayer(pid);
        if (player == null || player.cards == null)
            return candidates;

        var result = new List<int>();
        foreach (int heroId in candidates)
        {
            int exp;
            if (player.cards.TryGetValue(heroId, out exp) && IsHeroCardMaxLevel(exp))
                continue;
            result.Add(heroId);
        }
        if (result.Count == 0)
        {
            GameLog.Debug($"商店刷牌：玩家{pid} 该品质英雄已全部满级，回退原候选");
            return candidates;
        }
        return result;
    }

    // 按权重随机取一张（权重全部非正时回退等概率）；许愿英雄额外乘 WishHeroWeightMultiplier
    private static int WeightedPickHero(List<int> candidates, int pid)
    {
        float total = 0f;
        for (int i = 0; i < candidates.Count; i++)
            total += GetPickWeight(candidates[i], pid);
        if (total <= 0f)
            return candidates[SysRandom.Range(0, candidates.Count)];

        float roll = SysRandom.Range(0f, total);
        for (int i = 0; i < candidates.Count; i++)
        {
            roll -= GetPickWeight(candidates[i], pid);
            if (roll < 0f)
                return candidates[i];
        }
        return candidates[candidates.Count - 1];
    }

    // 单张卡的综合抽取权重 = 商店衰减权重 ×（该玩家许愿英雄 ? WishHeroWeightMultiplier : 1）
    private static float GetPickWeight(int heroId, int pid)
    {
        float weight = GetShopWeight(heroId);
        if (pid < 0 || GameManager.Instance == null)
            return weight;

        var player = GameManager.Instance.GetPlayer(pid);
        if (player == null)
            return weight;

        for (int slot = 0; slot < GameConst.WishSlotCount; slot++)
        {
            if (GetWishHeroId(player, slot) == heroId)
            {
                weight *= GameConst.WishHeroWeightMultiplier;
                break;
            }
        }
        return weight;
    }

    // 品质1=100-品质2-品质3-品质4-品质5
    private static int RollQuality()
    {
        int q2, q3, q4, q5;
        GetSharedShopQualityRates(out q2, out q3, out q4, out q5);
        return RollQualityRate(q2, q3, q4, q5);
    }

    // 共享商店品质概率：按存活玩家中的最高等级取 PlayerLevelConfig 作为基准，高品质再小幅平移加成：
    // 品质3 = 基准 + SharedShopShiftQ3、品质4 = 基准 + SharedShopShiftQ4、品质5 = 基准 + SharedShopShiftQ5；基准为 0 的档位不加成。
    // 品质概率表已改为低品质主导（低费堆星线），共享商店不再做倍率放大，只做小幅平移，
    // 让共享商店的高品质节奏略快于玩家个人商店，但不会把品质1挤没。
    private const int SharedShopShiftQ3 = 2;
    private const int SharedShopShiftQ4 = 1;
    private const int SharedShopShiftQ5 = 1;
    public static void GetSharedShopQualityRates(out int q2, out int q3, out int q4, out int q5)
    {
        var lvCfg = PlayerLevelConfig.GetConfig(Mathf.Clamp(GetAliveMaxLevel(), 1, GameConst.PlayerMaxLevel));
        q2 = lvCfg.Quality2Rate;
        // 基准为 0 的档位不加成：避免低等级（如开局1级）凭空刷出高品质卡
        q3 = lvCfg.Quality3Rate > 0 ? lvCfg.Quality3Rate + SharedShopShiftQ3 : 0;
        q4 = lvCfg.Quality4Rate > 0 ? lvCfg.Quality4Rate + SharedShopShiftQ4 : 0;
        q5 = lvCfg.Quality5Rate > 0 ? lvCfg.Quality5Rate + SharedShopShiftQ5 : 0;

        // 防御：三档合计不超过100（否则品质1会归零、roll 全部偏向最高品质）；
        // 超出时按比例同时收缩品质3/品质4/品质5，保持各档的加成关系
        int remain = Math.Max(0, 100 - q2);
        if (q3 + q4 + q5 > remain)
        {
            float scale = remain / (float)(q3 + q4 + q5);
            q3 = Mathf.FloorToInt(q3 * scale);
            q4 = Mathf.FloorToInt(q4 * scale);
            q5 = remain - q3 - q4;
        }
    }

    // 存活玩家中的最高等级（无存活玩家或数据未就绪返回 1）
    private static int GetAliveMaxLevel()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.players == null)
            return 1;

        int max = 0;
        foreach (var p in gm.players)
        {
            if (p == null || p.isEliminated)
                continue;
            if (p.level > max)
                max = p.level;
        }
        return max > 0 ? max : 1;
    }

    // 独立买卡：按玩家等级配置的品质概率roll
    private static int RollQualityByLevel(int level)
    {
        var cfg = PlayerLevelConfig.GetConfig(Mathf.Clamp(level, 1, GameConst.PlayerMaxLevel));
        return RollQualityRate(cfg.Quality2Rate, cfg.Quality3Rate, cfg.Quality4Rate, cfg.Quality5Rate);
    }

    // 品质1=100-品质2-品质3-品质4-品质5
    private static int RollQualityRate(int q2, int q3, int q4, int q5)
    {
        q2 = Math.Max(0, q2);
        q3 = Math.Max(0, q3);
        q4 = Math.Max(0, q4);
        q5 = Math.Max(0, q5);
        int q1 = Math.Max(0, 100 - q2 - q3 - q4 - q5);

        int roll = SysRandom.Range(0, 100);
        if (roll < q1)
            return 1;
        if (roll < q1 + q2)
            return 2;
        if (roll < q1 + q2 + q3)
            return 3;
        if (roll < q1 + q2 + q3 + q4)
            return 4;
        return 5;
    }

    public static bool HasHeroInPool(int heroId)
    {
        return heroPoolCache.Exists(hero => hero.Item1 == heroId);
    }

    public static int CountFriendInPool(int heroId)
    {
        int count = 0;
        foreach (var hero in heroPoolCache)
        {
            if (ConfigManager.GetFriendLevel(heroId, hero.Item1) > 0)
                count++;
        }
        return count;
    }

    // 价格不配表，按当前剧本品质动态计算：品质1~5 → 2/4/6/8/10 金
    public static int GetPrice(HeroConfig heroCfg)
    {
        return heroCfg == null ? 0 : HeroScenario.GetQuality(heroCfg) * 2;
    }

    // 英雄近战/远程判定：HeroConfig.Range 经 ConfigManager.PostModify 写回为 职业基准×(1+修正%/100)
    // （近战职业 17，远程职业 35~70），按写回射程 > 20 判为远程，与战斗侧 JobLinkManager 的 attackRange>20 规则一致
    public static bool IsRangedHero(HeroConfig heroCfg)
    {
        return heroCfg != null && heroCfg.Range > 20;
    }

    public static bool IsMeleeHero(HeroConfig heroCfg)
    {
        return heroCfg != null && heroCfg.Range <= 20;
    }

    // 主属性面板（Atk/Ap/Hp 统一计算入口，无双强度已并入 Atk）：
    // HeroConfig 数值列经 ConfigManager.PostModify 写回为“1星带品质面板” = 职业基准×(1+修正%/100) × 品质系数CombatConst.QualityAttrFactors[Q-1]（Q1=×1、Q2=×1.31、Q3=×1.51、Q4=×1.65、Q5=×1.76），
    // 此处只按星级成长放大：取 CombatConst.StarStatFactors（2星=1.55倍、3星=2.4倍、4星=3.35倍、5星=4.5倍），对主属性统一
    public static AttrInfo GetHeroAttr(HeroConfig heroCfg, int lv)
    {
        var attrInfo = new AttrInfo();
        if (heroCfg == null)
        {
            GameLog.Error("HeroSelectionTool.GetHeroAttr: heroCfg 为 null，无法计算面板");
            return attrInfo;
        }
        int lvGrow = Mathf.Max(1, lv) - 1;
        attrInfo.Hp = GrowPanel(heroCfg.Hp, lvGrow);    // 生命独立成长字段
        attrInfo.Atk = GrowPanel(heroCfg.Atk, lvGrow);
        attrInfo.Ap = GrowPanel(heroCfg.Ap, lvGrow);
        return attrInfo;
    }

    private static int GrowPanel(int panelValue, int lvGrow)
    {
        // 1星带品质面板 × CombatConst.StarStatFactors[已升星数]（分级成长，Lv4/Lv5 增量递减）
        int idx = Mathf.Clamp(lvGrow, 0, CombatConst.StarStatFactors.Length - 1);
        return (int)Math.Round(panelValue * CombatConst.StarStatFactors[idx]);
    }

    // 1星带品质主属性面板：图鉴/排行/开局发卡/AI判断/卡池排序统一口径（= GetHeroAttr 的 lv=1，即 PostModify 写回值）
    public static AttrInfo GetRankAttr(HeroConfig heroCfg)
    {
        return GetHeroAttr(heroCfg, 1);
    }

    // 新卡牌升级曲线：累计卡数 1,4,8,13,20，后续继续递增以保持节奏
    private static int[] cardHeroExp = new int[] { 1, 4, 8, 13, 20, 28, 37, 48, 61, 76, 93, 112, 133, 156, 181, 208, 237, 268, 301, 336, 373, 412, 453, 496, 541, 588, 637, 688, 741, 796, 853, 912, 973, 1036, 1101, 1168, 1237, 1308, 1381, 1456, 1533, 1612, 1693, 1776, 1861, 1948, 2037, 2128, 2221, 2316, 2413, 2512, 2613, 2716, 2821, 2928, 3037, 3148, 3261, 3376, 3493, 3612, 3733, 3856, 3981, 4108, 4237, 4368, 4501, 4636, 4773, 4912, 5053, 5196, 5341, 5488, 5637, 5788, 5941, 6096, 6253, 6412, 6573, 6736, 6901, 7068, 7237, 7408, 7581, 7756, 7933, 8112, 8293, 8476, 8661, 8848, 9037, 9228, 9421, 9616, 9813, 10012, 10213, 10416, 10621, 10828, 11037, 11248, 11461, 11676, 11893, 12112, 12333, 12556, 12781, 13008, 13237, 13468, 13701, 13936, 14173, 14412, 14653, 14896, 15141, 15388, 15637, 15888, 16141, 16396, 16653, 16912, 17173, 17436, 17701, 17968, 18237, 18508, 18781, 19056, 19333, 19612, 19893, 20176, 20461, 20748, 21037, 21328, 21621, 21916, 22213, 22512, 22813, 23116, 23421, 23728, 24037, 24348, 24661, 24976, 25293, 25612, 25933, 26256, 26581, 26908, 27237, 27568, 27901, 28236, 28573, 28912, 29253, 29596, 29941, 30288, 30637, 30988, 31341, 31696, 32053, 32412, 32773, 33136, 33501, 33868, 34237, 34608, 34981, 35356, 35733, 36112, 36493, 36876, 37261, 37648, 38037, 38428, 38821, 39216, 39613, 40012, 40413, 40816, 41221, 41628, 42037, 42448, 42861, 43276, 43693, 44112, 44533, 44956, 45381, 45808, 46237, 46668, 47101, 47536, 47973, 48412, 48853, 49296, 49741, 50188, 50637, 51088, 51541, 51996, 52453, 52912, 53373, 53836, 54301, 54768, 55237, 55708, 56181, 56656, 57133, 57612, 58093, 58576, 59061, 59548, 60037, 60528, 61021, 61516, 62013, 62512, 63013, 63516, 64021, 64528, 65037, 65548, 66061, 66576, 67093, 67612, 68133, 68656, 69181, 69708, 70237, 70768, 71301, 71836, 72373, 72912, 73453, 73996, 74541, 75088, 75637, 76188, 76741, 77296, 77853, 78412, 78973, 79536, 80101, 80668, 81237, 81808, 82381, 82956, 83533, 84112, 84693, 85276, 85861, 86448, 87037, 87628, 88221, 88816, 89413, 90012, 90613, 91216, 91821, 92428, 93037, 93648, 94261, 94876, 95493, 96112, 96733, 97356, 97981, 98608, 99237, 99868, 100501, 101136, 101773, 102412, 103053, 103696, 104341, 104988, 105637, 106288, 106941, 107596, 108253, 108912, 109573, 110236, 110901, 111568, 112237, 112908, 113581, 114256, 114933, 115612, 116293, 116976, 117661, 118348, 119037, 119728, 120421, 121116, 121813, 122512, 123213, 123916, 124621, 125328, 126037, 126748, 127461, 128176, 128893, 129612, 130333, 131056, 131781, 132508, 133237, 133968, 134701, 135436, 136173, 136912, 137653, 138396, 139141, 139888, 140637, 141388, 142141, 142896, 143653, 144412, 145173, 145936, 146701, 147468, 148237, 149008, 149781, 150556, 151333, 152112, 152893, 153676, 154461, 155248, 156037, 156828, 157621, 158416, 159213, 160012, 160813, 161616, 162421, 163228, 164037, 164848, 165661, 166476, 167293, 168112, 168933, 169756, 170581, 171408, 172237, 173068, 173901, 174736, 175573, 176412, 177253, 178096, 178941, 179788, 180637, 181488, 182341, 183196, 184053, 184912, 185773, 186636, 187501, 188368, 189237, 190108, 190981, 191856, 192733, 193612, 194493, 195376, 196261, 197148, 198037, 198928, 199821, 200716, 201613, 202512, 203413, 204316, 205221, 206128, 207037, 207948, 208861, 209776, 210693, 211612, 212533, 213456, 214381, 215308, 216237, 217168, 218101, 219036, 219973, 220912, 221853, 222796, 223741, 224688, 225637, 226588, 227541, 228496, 229453, 230412, 231373, 232336, 233301, 234268, 235237, 236208, 237181, 238156, 239133, 240112, 241093, 242076, 243061, 244048, 245037, 246028, 247021, 248016, 249013, 250012, 251013, 252016, 253021, 254028, 255037, 256048, 257061, 258076, 259093, 260112, 261133, 262156, 263181, 264208, 265237, 266268, 267301, 268336, 269373, 270412, 271453, 272496, 273541, 274588, 275637, 276688, 277741, 278796, 279853, 280912, 281973, 283036, 284101, 285168, 286237, 287308, 288381, 289456, 290533, 291612, 292693, 293776, 294861, 295948, 297037, 298128, 299221, 300316, 301413, 302512, 303613, 304716, 305821, 306928, 308037, 309148, 310261, 311376, 312493, 313612, 314733, 315856, 316981, 318108, 319237, 320368, 321501, 322636, 323773, 324912, 326053, 327196, 328341, 329488, 330637, 331788, 332941, 334096, 335253, 336412, 337573, 338736, 339901, 341068, 342237, 343408, 344581, 345756, 346933, 348112, 349293, 350476, 351661, 352848, 354037, 355228, 356421, 357616, 358813, 360012, 361213, 362416, 363621, 364828, 366037, 367248, 368461, 369676, 370893, 372112, 373333, 374556, 375781, 377008, 378237, 379468, 380701, 381936, 383173, 384412, 385653, 386896, 388141, 389388, 390637, 391888, 393141, 394396, 395653, 396912, 398173, 399436, 400701, 401968, 403237, 404508, 405781, 407056, 408333, 409612, 410893, 412176, 413461, 414748, 416037, 417328, 418621, 419916, 421213, 422512, 423813, 425116, 426421, 427728, 429037, 430348, 431661, 432976, 434293, 435612, 436933, 438256, 439581, 440908, 442237, 443568, 444901, 446236, 447573, 448912, 450253, 451596, 452941, 454288, 455637, 456988, 458341, 459696, 461053, 462412, 463773, 465136, 466501, 467868, 469237, 470608, 471981, 473356, 474733, 476112, 477493, 478876, 480261, 481648, 483037, 484428, 485821, 487216, 488613, 490012, 491413, 492816, 494221, 495628, 497037, 498448, 499861, 501276, 502693, 504112, 505533, 506956, 508381, 509808, 511237, 512668, 514101, 515536, 516973, 518412, 519853, 521296, 522741, 524188, 525637, 527088, 528541, 529996, 531453, 532912, 534373, 535836, 537301, 538768, 540237, 541708, 543181, 544656, 546133, 547612, 549093, 550576, 552061, 553548, 555037, 556528, 558021, 559516, 561013, 562512, 564013, 565516, 567021, 568528, 570037, 571548, 573061, 574576, 576093, 577612, 579133, 580656, 582181, 583708, 585237, 586768, 588301, 589836, 591373, 592912, 594453, 596 - 1 };
    // 装备升级机制已移除：背包可存同id装备多件，每件独立生效，等级恒为1
    public const int MaxHeroCardLevel = 5; // 英雄卡最高等级（封顶5级）
    public static int GetCardLevel(int exp, bool isHero)
    {
        if(!isHero)
            return 1; // 装备不升级，多件同id装备各自生效
        for(int i = 0; i < cardHeroExp.Length; i++)
        {
            if(exp < cardHeroExp[i])
                return Mathf.Min(i, MaxHeroCardLevel);
        }
        return MaxHeroCardLevel;
    }

    // 卡片等级(Lv1~5)对应的最小累计卡数(经验值)，即 GetCardLevel 的逆映射：1→1 / 2→4 / 3→8 / 4→13 / 5→20。
    // 供布阵/模拟器把"等级"正确写回 PlayerInfo.cards（cards 存的是卡数经验，不是等级本身）。
    public static int GetCardExpByLevel(int level)
    {
        int lv = Mathf.Clamp(level, 1, MaxHeroCardLevel);
        return cardHeroExp[lv - 1];
    }

    /// <summary>英雄卡是否已满级(Lv5)：满级后买卡不再获得经验，禁止继续购买</summary>
    public static bool IsHeroCardMaxLevel(int exp)
    {
        return GetCardLevel(exp, true) >= MaxHeroCardLevel;
    }

    public static float GetExpRate(int exp, bool isHero)
    {
        if(!isHero)
            return 0; // 装备无升级进度条
        int level = GetCardLevel(exp, isHero);
        if(level >= MaxHeroCardLevel)
            return 1f;
        if(level == 0)
            return 0;
        return (float)(exp - cardHeroExp[level - 1]) / (cardHeroExp[level] - cardHeroExp[level - 1]);
    }

    public static AttrInfo GetCardAttr(PlayerInfo player, int cardId, int lv)
    {
        var attrInfo = new AttrInfo();
        if (ConfigManager.IsHeroCard(cardId))
        {
            // 四主属性统一入口：职业基准×(1+修正%/100) × 品质系数 × 星级成长
            attrInfo = GetHeroAttr(HeroConfig.GetConfig(cardId), lv);
            // 场外科技树·圆形属性天赋：叠加到英雄最终属性（仅人类玩家生效）
            StudentManager.ApplyHeroBonuses(player, cardId, attrInfo);
        }
        else
        {
            var itemConfig = ItemConfig.GetConfig(cardId);
            // 属性加成走 Attrs 配置（"attr+value,attr+value"，与 JobLink 同格式同比例约定）
            foreach (var bonus in JobLinkManager.ParseBonuses(itemConfig.Attrs))
                ApplyItemAttr(attrInfo, bonus.Attr, bonus.Value);
            // 装备升级机制已移除：属性不再乘等级，每件装备固定属性
        }
        if(player.attrAddons.ContainsKey(cardId))
            attrInfo.AddAttr(player.attrAddons[cardId]);

        return attrInfo;

    }

    // 道具属性键解析：四主属性(四维)外，支持护甲/魔抗/回蓝及金铲铲式基础组件的攻速/暴击
    // 比例属性（atkspeed/crit）按 Attrs 约定直接配比例（0.1=+10%），不再 ÷100；其余直接按数值
    private static void ApplyItemAttr(AttrInfo attrInfo, string key, float value)
    {
        if (string.IsNullOrEmpty(key) || value == 0)
            return;
        switch (key)
        {
            case "might": // 无双已并入攻击：老数据(未同步源表的 might 键)兼容为加攻击
            case "atk":
                attrInfo.Atk = (int)value;
                break;
            case "ap":
                attrInfo.Ap = (int)value;
                break;
            case "hp":
                attrInfo.Hp = (int)value;
                break;
            case "armor":
                attrInfo.Armor = (int)value;
                break;
            case "magicres":
                attrInfo.MagicRes = (int)value;
                break;
            case "mpRegen":
                attrInfo.MpRegen = value;
                break;
            case "hpRegen":
                attrInfo.HpRegen = value;
                break;
            case "atkspeed":
                attrInfo.AttackSpeedRate = value;
                break;
            case "crit":
                attrInfo.CritRate = value;
                break;
            case "critDamageMulti":
                attrInfo.CritDamageMulti = value;
                break;
            case "movespeed":
                attrInfo.MoveSpeed = (int)value;
                break;
        }
    }

    // 品质色/阵营色定义已迁至 SysColor.GetQualityColor / SysColor.GetSideColor
}
