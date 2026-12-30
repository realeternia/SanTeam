using System.Collections.Generic;
using CommonConfig;

// 礼盒模式
public enum GiftBoxMode
{
    Choice = 0,       // 候选选择：点击面板中的候选格选择 1 件
    RevealHero = 1,   // 英雄开箱：展示随机开出的英雄卡，点「领取」全部获得
    RevealReward = 2, // 奖励开箱：展示开出的英雄/道具/文本奖励，点「领取」全部获得
}

// 礼盒配置解析结果（来自 ItemConfig.Effect 串：giftbox:<lv>:<kind>:<params...>）
public class GiftBoxSpec
{
    public int BoxItemId;
    public int MinLevel;    // 开启所需玩家等级（0=无限制）
    public GiftBoxMode Mode;
    public string Kind;     // equipall / equipsmith / bond / hero / reward
    public int MaterialId;  // equipsmith：指定材料Id
    public int Quality;     // hero：英雄品质
    public int Count;       // hero：开出数量
    public string RewardRaw; // reward：奖励串（type:args+type:args）
}

// 礼盒展示/发放条目
public class GiftBoxEntry
{
    public bool IsHero;      // true=英雄卡；false=道具（Id>0）或纯文本奖励（Id==0）
    public int Id;           // 英雄Id 或 道具Id
    public int Count;        // 英雄发卡张数
    public int Star;         // 英雄星级（1 基）
    public string Text;      // 纯文本奖励显示（如「金币 +5」）
    public string GrantType; // gold / exp / refresh
    public int GrantValue;
}

// 礼盒道具（giftbox）机制：
// - Effect 格式：giftbox:<lv>:<kind>:<params...>，lv 为开启所需玩家等级（0=无限制）
//   equipall                → 从全部合成装备中任选1件
//   equipsmith:<材料Id>      → 从由该材料合成的成装中任选1件
//   bond:<候选数>            → 从固定种子随机N个羁绊道具（代友道具）中任选1个
//   hero:<品质>:<数量>       → 开箱展示并领取 N 个随机该品质英雄（固定种子，重开不变）
//   reward:<奖励串>          → 开箱展示并领取奖励串（hero:q:c:star / item:id / material:n / gold:n / exp:n / refresh:n）
// 礼盒可关闭后保留在背包，再次点击打开；选择/领取后才消耗。
public static class GiftBoxManager
{
    private static readonly Dictionary<int, GiftBoxSpec> specCache = new Dictionary<int, GiftBoxSpec>();
    private static readonly Dictionary<int, List<int>> choiceCache = new Dictionary<int, List<int>>();
    private static readonly Dictionary<int, List<GiftBoxEntry>> entryCache = new Dictionary<int, List<GiftBoxEntry>>();

    /// <summary>该效果名是否为礼盒道具</summary>
    public static bool IsGiftBoxEffect(string effect)
    {
        if (string.IsNullOrEmpty(effect))
            return false;
        return effect == GameConst.GiftBoxEffectPrefix || effect.StartsWith(GameConst.GiftBoxEffectPrefix + ":");
    }

    /// <summary>该道具是否为礼盒道具</summary>
    public static bool IsGiftBoxItem(int itemId)
    {
        return ItemConfig.HasConfig(itemId) && IsGiftBoxEffect(ItemConfig.GetConfig(itemId).Effect);
    }

    /// <summary>解析礼盒配置（带缓存；非礼盒/格式错误返回 null 并记录日志）</summary>
    public static GiftBoxSpec GetSpec(int boxItemId)
    {
        if (!ItemConfig.HasConfig(boxItemId))
        {
            GameLog.Error($"GiftBoxManager.GetSpec: 道具配置不存在 itemId={boxItemId}");
            return null;
        }
        GiftBoxSpec cached;
        if (specCache.TryGetValue(boxItemId, out cached))
            return cached;

        var cfg = ItemConfig.GetConfig(boxItemId);
        if (!IsGiftBoxEffect(cfg.Effect))
        {
            GameLog.Error($"GiftBoxManager.GetSpec: 道具{boxItemId}不是礼盒 effect={cfg.Effect}");
            return null;
        }
        var parts = cfg.Effect.Split(':');
        if (parts.Length < 3)
        {
            GameLog.Error($"GiftBoxManager.GetSpec: 礼盒效果串格式错误 effect={cfg.Effect}");
            return null;
        }
        var spec = new GiftBoxSpec { BoxItemId = boxItemId, Kind = parts[2] };
        int.TryParse(parts[1], out spec.MinLevel);
        if (spec.MinLevel < 0)
            spec.MinLevel = 0;

        switch (spec.Kind)
        {
            case "equipall":
                spec.Mode = GiftBoxMode.Choice;
                break;
            case "equipsmith":
                spec.Mode = GiftBoxMode.Choice;
                if (parts.Length >= 4)
                    int.TryParse(parts[3], out spec.MaterialId);
                break;
            case "bond":
                spec.Mode = GiftBoxMode.Choice;
                break;
            case "hero":
                spec.Mode = GiftBoxMode.RevealHero;
                if (parts.Length >= 5)
                {
                    int.TryParse(parts[3], out spec.Quality);
                    int.TryParse(parts[4], out spec.Count);
                }
                break;
            case "reward":
                spec.Mode = GiftBoxMode.RevealReward;
                int rIdx = cfg.Effect.IndexOf("reward:", System.StringComparison.Ordinal);
                spec.RewardRaw = rIdx >= 0 ? cfg.Effect.Substring(rIdx + "reward:".Length) : "";
                break;
            default:
                GameLog.Error($"GiftBoxManager.GetSpec: 未知礼盒类型 kind={spec.Kind} effect={cfg.Effect}");
                return null;
        }
        specCache[boxItemId] = spec;
        return spec;
    }

    /// <summary>礼盒开启所需玩家等级（0=无限制）</summary>
    public static int GetRequiredLevel(int boxItemId)
    {
        var spec = GetSpec(boxItemId);
        return spec != null ? spec.MinLevel : 0;
    }

    /// <summary>玩家当前等级是否满足礼盒开启条件</summary>
    public static bool CanOpenByLevel(PlayerInfo p, int boxItemId)
    {
        if (p == null)
            return false;
        return p.level >= GetRequiredLevel(boxItemId);
    }

    /// <summary>候选选择型礼盒的可选道具列表（装备礼盒=全部合成装备；工匠礼盒=指定材料系成装；羁绊礼盒=固定种子随机5个代友道具）</summary>
    public static List<int> GetChoices(int boxItemId)
    {
        var spec = GetSpec(boxItemId);
        if (spec == null || spec.Mode != GiftBoxMode.Choice)
            return new List<int>();

        List<int> cached;
        if (choiceCache.TryGetValue(boxItemId, out cached))
            return cached;

        var choices = new List<int>();
        if (spec.Kind == "equipall")
        {
            // 全部合成装备：ItemCombineConfig 的全部产出，去重保序
            foreach (var rcp in ItemCombineConfig.ConfigList)
            {
                if (rcp == null || rcp.ResultId <= 0 || choices.Contains(rcp.ResultId))
                    continue;
                if (!ItemConfig.HasConfig(rcp.ResultId))
                {
                    GameLog.Error($"GiftBoxManager.GetChoices: 合成产出道具配置不存在 itemId={rcp.ResultId}");
                    continue;
                }
                choices.Add(rcp.ResultId);
            }
        }
        else if (spec.Kind == "equipsmith")
        {
            // 指定材料系成装：配方中包含该材料的产出，去重保序
            foreach (var rcp in ItemCombineConfig.ConfigList)
            {
                if (rcp == null || rcp.ResultId <= 0 || choices.Contains(rcp.ResultId))
                    continue;
                if (rcp.ItemA != spec.MaterialId && rcp.ItemB != spec.MaterialId)
                    continue;
                if (!ItemConfig.HasConfig(rcp.ResultId))
                {
                    GameLog.Error($"GiftBoxManager.GetChoices: 合成产出道具配置不存在 itemId={rcp.ResultId}");
                    continue;
                }
                choices.Add(rcp.ResultId);
            }
        }
        else if (spec.Kind == "bond")
        {
            // 羁绊道具池：全部代友道具（按 Id 升序，保证固定种子抽取结果稳定）
            var pool = new List<int>();
            foreach (var itemCfg in ItemConfig.ConfigList)
            {
                if (itemCfg != null && itemCfg.Effect == CombatConst.FriendProxyItemEffect)
                    pool.Add(itemCfg.Id);
            }
            pool.Sort();
            choices = SysRandom.SampleDistinct(pool, GameConst.GiftBoxBondChoiceCount, GameConst.GiftBoxBondSeed);
        }

        if (choices.Count == 0)
            GameLog.Error($"GiftBoxManager.GetChoices: 礼盒{boxItemId}候选列表为空");
        choiceCache[boxItemId] = choices;
        return choices;
    }

    /// <summary>开箱展示型礼盒的条目列表（英雄卡 / 道具 / 文本奖励，固定种子缓存，关闭重开一致）</summary>
    public static List<GiftBoxEntry> GetEntries(int boxItemId)
    {
        var spec = GetSpec(boxItemId);
        if (spec == null || spec.Mode == GiftBoxMode.Choice)
            return new List<GiftBoxEntry>();

        List<GiftBoxEntry> cached;
        if (entryCache.TryGetValue(boxItemId, out cached))
            return cached;

        var entries = new List<GiftBoxEntry>();
        if (spec.Mode == GiftBoxMode.RevealHero)
        {
            int seed = GameConst.GiftBoxBondSeed + boxItemId;
            foreach (int heroId in RollHeroIds(spec.Quality, spec.Count, seed))
                entries.Add(new GiftBoxEntry { IsHero = true, Id = heroId, Count = 1, Star = 1 });
        }
        else
        {
            int seedBase = GameConst.GiftBoxBondSeed + boxItemId;
            int tokenIdx = 0;
            foreach (var seg in spec.RewardRaw.Split('+'))
            {
                tokenIdx++;
                var parts = seg.Trim().Split(':');
                if (parts.Length < 2)
                    continue;
                string type = parts[0].Trim();
                switch (type)
                {
                    case "hero":
                        if (parts.Length >= 4 && int.TryParse(parts[1], out int q) && int.TryParse(parts[2], out int c) && int.TryParse(parts[3], out int star))
                        {
                            var ids = RollHeroIds(q, 1, seedBase + tokenIdx);
                            if (ids.Count > 0)
                                entries.Add(new GiftBoxEntry { IsHero = true, Id = ids[0], Count = c, Star = star });
                        }
                        break;
                    case "item":
                        if (int.TryParse(parts[1], out int itemId) && ItemConfig.HasConfig(itemId))
                            entries.Add(new GiftBoxEntry { Id = itemId });
                        break;
                    case "material":
                        if (int.TryParse(parts[1], out int matCount))
                        {
                            var mats = SysRandom.SampleDistinct(GameConst.DivinationBaseMaterials, matCount, seedBase + tokenIdx);
                            foreach (int m in mats)
                                entries.Add(new GiftBoxEntry { Id = m });
                        }
                        break;
                    case "gold":
                        if (int.TryParse(parts[1], out int g))
                            entries.Add(new GiftBoxEntry { Text = $"金币 +{g}", GrantType = "gold", GrantValue = g });
                        break;
                    case "exp":
                        if (int.TryParse(parts[1], out int e))
                            entries.Add(new GiftBoxEntry { Text = $"经验 +{e}", GrantType = "exp", GrantValue = e });
                        break;
                    case "refresh":
                        if (int.TryParse(parts[1], out int r))
                            entries.Add(new GiftBoxEntry { Text = $"免费刷新 +{r}", GrantType = "refresh", GrantValue = r });
                        break;
                    default:
                        GameLog.Warn($"GiftBoxManager.GetEntries: 礼盒{boxItemId}奖励类型暂不支持 type={type}");
                        break;
                }
            }
        }
        entryCache[boxItemId] = entries;
        return entries;
    }

    // 按品质从英雄池里用固定种子无放回抽取 count 个英雄Id
    private static List<int> RollHeroIds(int quality, int count, int seed)
    {
        var pool = new List<int>();
        foreach (int heroId in HeroSelectionTool.GetHeroPoolCache())
        {
            if (HeroConfig.HasConfig(heroId) && HeroScenario.GetQuality(heroId) == quality)
                pool.Add(heroId);
        }
        pool.Sort();
        if (pool.Count == 0)
            GameLog.Warn($"GiftBoxManager.RollHeroIds: 品质{quality}英雄池为空");
        return SysRandom.SampleDistinct(pool, count, seed);
    }

    /// <summary>候选选择型礼盒：消耗 1 个礼盒并发放所选道具</summary>
    public static bool TryOpenGiftBox(PlayerInfo player, int boxItemId, int choiceItemId)
    {
        if (player == null)
        {
            GameLog.Warn("GiftBoxManager.TryOpenGiftBox: 玩家为空");
            return false;
        }
        var spec = GetSpec(boxItemId);
        if (spec == null || spec.Mode != GiftBoxMode.Choice)
        {
            GameLog.Warn($"GiftBoxManager.TryOpenGiftBox: 道具{boxItemId}不是候选选择型礼盒");
            return false;
        }
        if (!CanOpenByLevel(player, boxItemId))
        {
            GameLog.Warn($"GiftBoxManager.TryOpenGiftBox: 玩家{player.pid}等级{player.level}不足，需要{spec.MinLevel}级");
            return false;
        }
        if (player.GetItemFreeCount(boxItemId) <= 0)
        {
            GameLog.Warn($"GiftBoxManager.TryOpenGiftBox: 玩家{player.pid}背包中没有礼盒{boxItemId}");
            return false;
        }
        var choices = GetChoices(boxItemId);
        if (!choices.Contains(choiceItemId))
        {
            GameLog.Warn($"GiftBoxManager.TryOpenGiftBox: 玩家{player.pid}所选道具{choiceItemId}不在礼盒{boxItemId}候选范围内");
            return false;
        }
        if (!player.ConsumeFreeItems(boxItemId, 1))
            return false;
        player.AddItemCard(choiceItemId);
        GameLog.Debug($"礼盒开启：玩家{player.pid} 消耗礼盒{boxItemId} 获得道具{choiceItemId}");
        return true;
    }

    /// <summary>开箱展示型礼盒：消耗 1 个礼盒并按展示条目发放全部奖励</summary>
    public static bool TryConfirmRevealBox(PlayerInfo player, int boxItemId)
    {
        if (player == null)
        {
            GameLog.Warn("GiftBoxManager.TryConfirmRevealBox: 玩家为空");
            return false;
        }
        var spec = GetSpec(boxItemId);
        if (spec == null || spec.Mode == GiftBoxMode.Choice)
        {
            GameLog.Warn($"GiftBoxManager.TryConfirmRevealBox: 道具{boxItemId}不是开箱展示型礼盒");
            return false;
        }
        if (!CanOpenByLevel(player, boxItemId))
        {
            GameLog.Warn($"GiftBoxManager.TryConfirmRevealBox: 玩家{player.pid}等级{player.level}不足，需要{spec.MinLevel}级");
            return false;
        }
        if (player.GetItemFreeCount(boxItemId) <= 0)
        {
            GameLog.Warn($"GiftBoxManager.TryConfirmRevealBox: 玩家{player.pid}背包中没有礼盒{boxItemId}");
            return false;
        }
        if (!player.ConsumeFreeItems(boxItemId, 1))
            return false;

        var entries = GetEntries(boxItemId);
        foreach (var entry in entries)
        {
            if (entry.IsHero)
                DivinationManager.GrantHeroCardById(player, entry.Id, entry.Count, entry.Star);
            else if (entry.Id > 0)
                player.AddItemCard(entry.Id);
            else if (entry.GrantType == "gold")
                player.AddGold(entry.GrantValue);
            else if (entry.GrantType == "exp")
                player.AddExp(entry.GrantValue);
            else if (entry.GrantType == "refresh")
                player.freeRefreshCount += entry.GrantValue;
        }
        GameLog.Debug($"礼盒开启：玩家{player.pid} 消耗礼盒{boxItemId} 发放{entries.Count}项奖励");
        return true;
    }

    /// <summary>AI/托管自动开礼盒：满足等级条件的礼盒按候选/展示随机选择并打开</summary>
    public static void AutoOpenForAI(PlayerInfo player)
    {
        if (player == null)
            return;
        int opened = 0;
        foreach (var itemCfg in ItemConfig.ConfigList)
        {
            if (itemCfg == null || !IsGiftBoxEffect(itemCfg.Effect))
                continue;
            int boxId = itemCfg.Id;
            // 防御性上限，避免异常数据导致死循环
            int guard = 0;
            while (player.GetItemFreeCount(boxId) > 0 && guard < 50)
            {
                guard++;
                if (!CanOpenByLevel(player, boxId))
                    break;
                var spec = GetSpec(boxId);
                if (spec == null)
                    break;
                bool ok;
                if (spec.Mode == GiftBoxMode.Choice)
                {
                    var choices = GetChoices(boxId);
                    if (choices == null || choices.Count == 0)
                        break;
                    ok = TryOpenGiftBox(player, boxId, choices[SysRandom.Range(0, choices.Count)]);
                }
                else
                {
                    ok = TryConfirmRevealBox(player, boxId);
                }
                if (!ok)
                    break;
                opened++;
            }
        }
        if (opened > 0)
            GameLog.Info($"AI自动开启礼盒：{player.playerConfig?.Name} 开启{opened}个");
    }
}
