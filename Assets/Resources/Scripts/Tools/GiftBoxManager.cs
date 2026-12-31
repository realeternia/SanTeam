using System.Collections.Generic;
using CommonConfig;

// 礼盒模式
public enum GiftBoxMode
{
    Choice = 0, // 候选选择：点击面板中的候选格选择 1 件
    Reveal = 1, // 结果展示：展示掷出的英雄/道具条目（占卜奖励复用），点「确认领取」全部获得
    DirectChoice = 2, // 直接选择：占卜工匠奖励直接弹候选窗口，确认后发放所选道具（不消耗礼盒道具）
}

// 礼盒配置解析结果（来自 ItemConfig.Effect 串：giftbox:<lv>:<kind>:<params...>）
public class GiftBoxSpec
{
    public int BoxItemId;
    public int MinLevel;    // 开启所需玩家等级（0=无限制）
    public GiftBoxMode Mode;
    public string Kind;     // equipall / equipsmith / bond
    public int MaterialId;  // equipsmith：指定材料Id
}

// 展示/发放条目（礼盒开箱与占卜奖励弹窗共用）
public class GiftBoxEntry
{
    public bool IsHero;      // true=英雄卡；false=道具（Id>0）
    public int Id;           // 英雄Id 或 道具Id
    public int Count;        // 英雄发卡张数
    public int Star;         // 英雄星级（1 基）
    public string Text;      // 纯文本奖励显示（保留字段）
    public string GrantType; // gold / exp / refresh（保留字段）
    public int GrantValue;
}

// 礼盒道具（giftbox）机制：
// - Effect 格式：giftbox:<lv>:<kind>:<params...>，lv 为开启所需玩家等级（0=无限制）
//   equipall                → 从全部合成装备中任选1件
//   equipsmith:<材料Id>      → 从由该材料合成的成装中任选1件
//   bond:<候选数>            → 从固定种子随机N个羁绊道具（代友道具）中任选1个
// 礼盒可关闭后保留在背包，再次点击打开；选择后才消耗。
public static class GiftBoxManager
{
    private static readonly Dictionary<int, GiftBoxSpec> specCache = new Dictionary<int, GiftBoxSpec>();
    private static readonly Dictionary<int, List<int>> choiceCache = new Dictionary<int, List<int>>();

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
            choices = GetAllEquipChoices();
        }
        else if (spec.Kind == "equipsmith")
        {
            choices = GetSmithChoices(spec.MaterialId);
        }
        else if (spec.Kind == "bond")
        {
            choices = GetBondChoices(GameConst.GiftBoxBondChoiceCount);
        }

        if (choices.Count == 0)
            GameLog.Error($"GiftBoxManager.GetChoices: 礼盒{boxItemId}候选列表为空");
        choiceCache[boxItemId] = choices;
        return choices;
    }

    // 全部合成装备候选：ItemCombineConfig 的全部产出，去重保序
    private static List<int> GetAllEquipChoices()
    {
        var choices = new List<int>();
        foreach (var rcp in ItemCombineConfig.ConfigList)
        {
            if (rcp == null || rcp.ResultId <= 0 || choices.Contains(rcp.ResultId))
                continue;
            if (!ItemConfig.HasConfig(rcp.ResultId))
            {
                GameLog.Error($"GiftBoxManager.GetAllEquipChoices: 合成产出道具配置不存在 itemId={rcp.ResultId}");
                continue;
            }
            choices.Add(rcp.ResultId);
        }
        return choices;
    }

    // 羁绊道具候选：全部代友道具按 Id 升序，保证固定种子抽取结果稳定
    private static List<int> GetBondChoices(int count)
    {
        var pool = new List<int>();
        foreach (var itemCfg in ItemConfig.ConfigList)
        {
            if (itemCfg != null && itemCfg.Effect == CombatConst.FriendProxyItemEffect)
                pool.Add(itemCfg.Id);
        }
        pool.Sort();
        return SysRandom.SampleDistinct(pool, count, GameConst.GiftBoxBondSeed);
    }

    /// <summary>占卜直接选择窗口的候选列表：equipall 全部成装 / equipsmith:材料Id 指定材料系成装 / bond[:数量] 固定种子随机羁绊道具</summary>
    public static List<int> GetChoicesByKind(string kindSpec)
    {
        if (string.IsNullOrEmpty(kindSpec))
            return new List<int>();
        var parts = kindSpec.Split(':');
        string kind = parts[0].Trim();
        List<int> choices;
        switch (kind)
        {
            case "equipall":
                choices = GetAllEquipChoices();
                break;
            case "equipsmith":
            {
                int materialId = 0;
                if (parts.Length >= 2)
                    int.TryParse(parts[1], out materialId);
                choices = GetSmithChoices(materialId);
                break;
            }
            case "bond":
            {
                int count = GameConst.GiftBoxBondChoiceCount;
                if (parts.Length >= 2 && int.TryParse(parts[1], out int c) && c > 0)
                    count = c;
                choices = GetBondChoices(count);
                break;
            }
            default:
                GameLog.Error($"GiftBoxManager.GetChoicesByKind: 未知候选类型 kindSpec={kindSpec}");
                return new List<int>();
        }
        if (choices.Count == 0)
            GameLog.Error($"GiftBoxManager.GetChoicesByKind: 候选列表为空 kindSpec={kindSpec}");
        return choices;
    }

    /// <summary>指定材料系成装候选（工匠占卜直接选择窗口用，不依赖礼盒道具）：配方中包含该材料的产出，去重保序</summary>
    public static List<int> GetSmithChoices(int materialId)
    {
        var choices = new List<int>();
        foreach (var rcp in ItemCombineConfig.ConfigList)
        {
            if (rcp == null || rcp.ResultId <= 0 || choices.Contains(rcp.ResultId))
                continue;
            if (rcp.ItemA != materialId && rcp.ItemB != materialId)
                continue;
            if (!ItemConfig.HasConfig(rcp.ResultId))
            {
                GameLog.Error($"GiftBoxManager.GetSmithChoices: 合成产出道具配置不存在 itemId={rcp.ResultId}");
                continue;
            }
            choices.Add(rcp.ResultId);
        }
        if (choices.Count == 0)
            GameLog.Error($"GiftBoxManager.GetSmithChoices: 材料{materialId}没有对应合成成装");
        return choices;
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

    /// <summary>AI/托管自动开礼盒：满足等级条件的礼盒按候选随机选择并打开</summary>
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
                if (spec == null || spec.Mode != GiftBoxMode.Choice)
                    break;
                var choices = GetChoices(boxId);
                if (choices == null || choices.Count == 0)
                    break;
                if (!TryOpenGiftBox(player, boxId, choices[SysRandom.Range(0, choices.Count)]))
                    break;
                opened++;
            }
        }
        if (opened > 0)
            GameLog.Info($"AI自动开启礼盒：{player.playerConfig?.Name} 开启{opened}个");
    }
}
