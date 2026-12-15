using System.Collections.Generic;
using CommonConfig;

/// <summary>
/// 旧存档 heroId 兼容：曾改号（迁段）的英雄直接换成现行 Id；
/// 已删除的英雄按"旧品质"随机补一张当前剧本可用的同品质英雄；无法识别则丢弃。
/// 只在读档时使用，配表正常运行时不会有缺失 Id。
/// </summary>
public static class HeroIdCompat
{
    /// <summary>改号映射：旧Id → 现行Id（这些英雄仍在配表里，只是换了Id段）</summary>
    private static readonly Dictionary<int, int> RenamedIds = new Dictionary<int, int>()
    {
        { 110007, 100026 }, // 张角：野势力旧Id → 王段
        { 108001, 100026 }, // 张角：黄巾段 → 王段
        { 110008, 108002 }, // 张宝：野势力旧Id → 黄巾段
        { 110009, 108003 }, // 张梁：野势力旧Id → 黄巾段
        { 103001, 100025 }, // 孙策：吴段 → 王段
    };

    /// <summary>
    /// 已删除英雄的旧品质，按剧本下标（0 未用，1 黄巾180、2 群雄194、3 三国220、4 归晋263）；
    /// 0 = 该剧本不出场。
    /// </summary>
    private static readonly Dictionary<int, int[]> RemovedQualities = new Dictionary<int, int[]>()
    {
        { 106009, new int[] { 0, 3, 4, 0, 0 } }, // 袁术
        { 110013, new int[] { 0, 2, 0, 0, 0 } }, // 蔡瑁
        { 110014, new int[] { 0, 0, 4, 0, 0 } }, // 公孙瓒
        { 110016, new int[] { 0, 0, 3, 0, 0 } }, // 张鲁
    };

    /// <summary>同品质候选缓存（剧本Id×10+品质 → 现行英雄Id列表），首次使用时构建</summary>
    private static readonly Dictionary<int, List<int>> qualityPools = new Dictionary<int, List<int>>();

    /// <summary>
    /// 解析旧 heroId：可用英雄原样返回；改号英雄返回新Id；已删除英雄返回同品质随机补位；
    /// 彻底无法识别返回 0（调用方应丢弃该条目）。
    /// </summary>
    public static int Resolve(int oldId)
    {
        if (oldId <= 0)
            return oldId;
        if (HeroConfig.HasConfig(oldId))
            return oldId;

        int renamedId;
        if (RenamedIds.TryGetValue(oldId, out renamedId) && HeroConfig.HasConfig(renamedId))
        {
            GameLog.Debug(string.Format("旧存档英雄Id改号: {0} → {1}", oldId, renamedId));
            return renamedId;
        }

        int quality = GetRemovedQuality(oldId);
        if (quality > 0)
        {
            int replacedId = PickRandomHeroByQuality(quality);
            GameLog.Warn(string.Format("旧存档英雄Id[{0}]已删除（旧品质{1}），随机补一张同品质英雄: {2}", oldId, quality, replacedId));
            return replacedId;
        }

        GameLog.Warn(string.Format("旧存档英雄Id[{0}]在配表中不存在且无兼容记录，已丢弃", oldId));
        return 0;
    }

    /// <summary>卡池 Id 列表兼容：逐个解析、去重，丢弃无法识别的项</summary>
    public static List<int> ResolveHeroIds(List<int> heroIds)
    {
        var result = new List<int>();
        if (heroIds == null)
            return result;

        foreach (int oldId in heroIds)
        {
            int newId = Resolve(oldId);
            if (newId <= 0 || result.Contains(newId))
                continue;
            result.Add(newId);
        }
        return result;
    }

    /// <summary>玩家数据兼容：收藏卡牌、上阵阵容、许愿英雄、预设阵容、装备归属、技能选择</summary>
    public static void FixPlayerData(PlayerInfo player)
    {
        if (player == null)
            return;

        // 收藏卡牌：合并重复Id，经验取较高值（换卡后不会凭空升级）；非英雄卡沿用原Id
        if (player.cards != null && player.cards.Count > 0)
        {
            var fixedCards = new Dictionary<int, int>();
            foreach (var pair in player.cards)
            {
                int newId = ConfigManager.IsHeroCard(pair.Key) ? Resolve(pair.Key) : pair.Key;
                if (newId <= 0)
                    continue;
                int oldExp;
                fixedCards.TryGetValue(newId, out oldExp);
                fixedCards[newId] = oldExp > pair.Value ? oldExp : pair.Value;
            }
            player.cards = fixedCards;
        }

        // 上阵阵容：逐格解析，同一英雄重复出现时只保留第一个；士兵/道具卡沿用原Id
        if (player.battleCards != null)
        {
            var placed = new HashSet<int>();
            for (int i = 0; i < player.battleCards.Length; i++)
            {
                int oldId = player.battleCards[i];
                if (oldId <= 0 || !ConfigManager.IsHeroCard(oldId))
                    continue;
                int newId = Resolve(oldId);
                if (newId <= 0 || placed.Contains(newId))
                {
                    player.battleCards[i] = 0;
                    continue;
                }
                placed.Add(newId);
                player.battleCards[i] = newId;
            }
        }

        // 许愿英雄：失效槽位清 0
        if (player.wishHeroes != null)
        {
            for (int i = 0; i < player.wishHeroes.Length; i++)
            {
                if (player.wishHeroes[i] <= 0 || !ConfigManager.IsHeroCard(player.wishHeroes[i]))
                    continue;
                player.wishHeroes[i] = Resolve(player.wishHeroes[i]);
            }
        }

        // 预设阵容
        if (player.fixCards != null && player.fixCards.Count > 0)
        {
            var fixedPreset = new List<int>();
            foreach (int oldId in player.fixCards)
            {
                int newId = ConfigManager.IsHeroCard(oldId) ? Resolve(oldId) : oldId;
                if (newId > 0 && !fixedPreset.Contains(newId))
                    fixedPreset.Add(newId);
            }
            player.fixCards = fixedPreset;
        }

        // 装备归属：原英雄已不存在时退回背包（HeroId=0），避免装备挂在不存在的英雄上
        if (player.items != null)
        {
            foreach (var slot in player.items)
            {
                if (slot == null || slot.HeroId <= 0 || !ConfigManager.IsHeroCard(slot.HeroId))
                    continue;
                int newId = Resolve(slot.HeroId);
                if (newId == slot.HeroId)
                    continue;
                GameLog.Debug(string.Format("旧存档装备归属英雄[{0}]失效，道具{itemId}已退回背包", slot.HeroId, slot.ItemId));
                slot.HeroId = 0;
            }
        }

        // 英雄技能选择：按新Id重建，重复时保留先出现的
        if (player.heroSkillChoices != null && player.heroSkillChoices.Count > 0)
        {
            var fixedChoices = new Dictionary<int, string>();
            foreach (var pair in player.heroSkillChoices)
            {
                int newId = Resolve(pair.Key);
                if (newId <= 0 || fixedChoices.ContainsKey(newId))
                    continue;
                fixedChoices[newId] = pair.Value;
            }
            player.heroSkillChoices = fixedChoices;
        }
    }

    // 已删除英雄在当前剧本下的旧品质；当前剧本没有记录时取任意非0品质
    private static int GetRemovedQuality(int oldId)
    {
        int[] qualities;
        if (!RemovedQualities.TryGetValue(oldId, out qualities))
            return 0;

        int scenarioId = HeroScenario.CurrentId;
        if (scenarioId >= 0 && scenarioId < qualities.Length && qualities[scenarioId] > 0)
            return qualities[scenarioId];

        foreach (int quality in qualities)
        {
            if (quality > 0)
                return quality;
        }
        return 0;
    }

    // 从当前剧本可用英雄里随机取一张指定品质的；没有可用时退化为全表同品质
    private static int PickRandomHeroByQuality(int quality)
    {
        int key = HeroScenario.CurrentId * 10 + quality;
        List<int> pool;
        if (!qualityPools.TryGetValue(key, out pool))
        {
            pool = BuildQualityPool(quality);
            qualityPools[key] = pool;
        }
        if (pool.Count == 0)
            return 0;
        return pool[SysRandom.Range(0, pool.Count)];
    }

    // 构建某品质的候选Id列表（优先当前剧本可用英雄）
    private static List<int> BuildQualityPool(int quality)
    {
        var available = new List<int>();
        var any = new List<int>();
        foreach (var heroCfg in HeroConfig.ConfigList)
        {
            if (heroCfg == null || heroCfg.Id <= 0)
                continue;
            if (HeroScenario.GetQuality(heroCfg.Id) != quality)
                continue;
            any.Add(heroCfg.Id);
            if (HeroScenario.IsAvailable(heroCfg.Id))
                available.Add(heroCfg.Id);
        }
        if (available.Count > 0)
            return available;
        if (any.Count == 0)
            GameLog.Warn("旧存档英雄兼容：" + quality + " 品质没有可用英雄可补位");
        return any;
    }
}
