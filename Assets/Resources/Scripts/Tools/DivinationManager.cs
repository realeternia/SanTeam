using System;
using System.Collections.Generic;
using System.Linq;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 占卜（强化符文）系统：与许愿并排的 3 个占卜槽位，按玩家等级 3/5/7 级解锁（与许愿 4/6/8 级交替）；
/// 点击槽位打开 3 选 1 面板（可花金币刷新），品质按玩家幸运值加权（幸运越高越易出高品质）。
/// 占卜效果为数据驱动：DivinationConfig.Effect 用逗号分隔多个 key=value 串，
/// 持久修正类直接从已选配置推导，计数/延迟类状态存在 PlayerInfo.divination（随存档保存）。
/// </summary>
public static class DivinationManager
{
    /// <summary>占卜状态（随存档持久化）：已选配置、每回合发卡英雄、延迟/周期奖励、次数计数器</summary>
    [Serializable]
    public class DivinationState
    {
        public int[] chosenIds = new int[GameConst.DivinationSlotCount];
        public int roundHeroId;
        public int roundHeroQuality;
        public int nextCardStarQuality;
        public int nextCardStarLevel;
        public int loseCounterRemain;
        public string loseCounterReward = "";
        public int winCounterRemain;
        public string winCounterReward = "";
        public int periodicRemain;
        public int periodicInterval;
        public int periodicTick;
        public string periodicReward = "";
        public List<DivinationDelayed> delayed = new List<DivinationDelayed>();
    }

    [Serializable]
    public class DivinationDelayed
    {
        public int round;
        public string reward;
    }

    // 技能暴击 Buff 所属技能配置Id（SkillConfig 2090043「技能暴击」，Buff 基类构造时需读取技能配置）
    private const int SkillCritSkillId = 2090043;
    // 投资+/投资++：利息门槛与步长（金币超过 50 的部分每 10 金 +1 免费刷新）
    private const int InterestGoldThreshold = 50;
    private const int InterestGoldStep = 10;

    // 当前玩家的占卜选项缓存：key = pid * 10 + slot
    private static readonly Dictionary<int, List<int>> offerCache = new Dictionary<int, List<int>>();

    private static int OfferKey(int pid, int slot) { return pid * 10 + slot; }

    // ---------------------------------------------------------------- 槽位与状态

    public static int GetLuck(PlayerInfo p)
    {
        if (p == null || p.playerConfig == null)
            return GameConst.DivinationDefaultLuck;
        return Mathf.Clamp(p.playerConfig.Luck, 0, 100);
    }

    public static bool IsSlotUnlocked(PlayerInfo p, int slot)
    {
        if (p == null || slot < 0 || slot >= GameConst.DivinationSlotCount)
            return false;
        return p.level >= GameConst.DivinationUnlockLevels[slot];
    }

    // 兜底修正状态（旧存档/JsonUtility 缺失字段时为 null，补齐为默认状态）
    private static void EnsureState(PlayerInfo p)
    {
        if (p == null)
            return;
        if (p.divination == null)
            p.divination = new DivinationState();
        if (p.divination.chosenIds == null || p.divination.chosenIds.Length != GameConst.DivinationSlotCount)
        {
            int[] arr = new int[GameConst.DivinationSlotCount];
            if (p.divination.chosenIds != null)
            {
                for (int i = 0; i < arr.Length && i < p.divination.chosenIds.Length; i++)
                    arr[i] = p.divination.chosenIds[i];
            }
            p.divination.chosenIds = arr;
        }
        if (p.divination.delayed == null)
            p.divination.delayed = new List<DivinationDelayed>();
    }

    public static int GetChosenId(PlayerInfo p, int slot)
    {
        EnsureState(p);
        if (p == null || p.divination == null || p.divination.chosenIds == null)
            return 0;
        if (slot < 0 || slot >= p.divination.chosenIds.Length)
            return 0;
        return p.divination.chosenIds[slot];
    }

    public static void ClearOfferCache()
    {
        offerCache.Clear();
    }

    /// <summary>重置玩家全部占卜状态与候选缓存（调试用）</summary>
    public static void ResetDivinations(PlayerInfo p)
    {
        if (p == null)
            return;
        p.divination = new DivinationState();
        for (int i = 0; i < GameConst.DivinationSlotCount; i++)
            offerCache.Remove(OfferKey(p.pid, i));
    }

    // ---------------------------------------------------------------- 抽取

    /// <summary>按幸运值掷品质：返回 1=白银 2=黄金 3=棱彩</summary>
    public static int RollQuality(int luck)
    {
        float wSilver = Mathf.Max(0.1f, GameConst.DivinationBaseQualityWeights[0] + GameConst.DivinationLuckQualityShift[0] * luck);
        float wGold = Mathf.Max(0.1f, GameConst.DivinationBaseQualityWeights[1] + GameConst.DivinationLuckQualityShift[1] * luck);
        float wPrism = Mathf.Max(0.1f, GameConst.DivinationBaseQualityWeights[2] + GameConst.DivinationLuckQualityShift[2] * luck);
        float total = wSilver + wGold + wPrism;
        float r = SysRandom.Range(0f, total);
        if (r < wSilver) return 1;
        if (r < wSilver + wGold) return 2;
        return 3;
    }

    // 该组内取指定品质行；没有该品质时取最接近的品质
    // 配置的 Slots 字段（如 "1,2,3"）是否包含指定占卜次数（slotNo 为 1 基：1/2/3）
    public static bool IsSlotAllowed(string slots, int slotNo)
    {
        if (string.IsNullOrEmpty(slots))
            return true;
        foreach (var seg in slots.Split(','))
        {
            if (int.TryParse(seg.Trim(), out int n) && n == slotNo)
                return true;
        }
        return false;
    }

    // 在指定效果组内挑品质最接近的一行（只考虑允许出现在该次占卜的行）
    private static DivinationConfig PickRowOfGroup(int groupId, int quality, int slotNo)
    {
        DivinationConfig best = null;
        int bestDiff = int.MaxValue;
        foreach (var cfg in DivinationConfig.ConfigList)
        {
            if (cfg.GroupId != groupId || !IsSlotAllowed(cfg.Slots, slotNo))
                continue;
            int diff = Mathf.Abs(cfg.Quality - quality);
            if (diff < bestDiff)
            {
                bestDiff = diff;
                best = cfg;
            }
        }
        return best;
    }

    // 玩家已拥有的效果组（同组不同品质视为同一效果，不再重复出现）
    private static HashSet<int> GetOwnedGroups(PlayerInfo p)
    {
        var owned = new HashSet<int>();
        for (int i = 0; i < GameConst.DivinationSlotCount; i++)
        {
            int id = GetChosenId(p, i);
            if (id > 0 && DivinationConfig.HasConfig(id))
                owned.Add(DivinationConfig.GetConfig(id).GroupId);
        }
        return owned;
    }

    // 从排除指定效果组后的池子里按权重掷出 1 个候选配置Id（无可用返回 0）
    private static int RollSingleChoice(PlayerInfo p, int slot, HashSet<int> excludeGroups)
    {
        int slotNo = slot + 1;
        var groupWeights = new Dictionary<int, int>();
        foreach (var cfg in DivinationConfig.ConfigList)
        {
            // 排除组不出现；不允许出现在该次占卜的条目不参与抽取
            if (excludeGroups.Contains(cfg.GroupId) || !IsSlotAllowed(cfg.Slots, slotNo))
                continue;
            int w;
            if (!groupWeights.TryGetValue(cfg.GroupId, out w) || cfg.Weight > w)
                groupWeights[cfg.GroupId] = Mathf.Max(1, cfg.Weight);
        }

        var groups = groupWeights.Keys.ToList();
        int luck = GetLuck(p);
        while (groups.Count > 0)
        {
            int totalWeight = 0;
            foreach (var g in groups) totalWeight += groupWeights[g];
            int roll = SysRandom.Range(0, totalWeight);
            int pickedGroup = groups[0];
            foreach (var g in groups)
            {
                roll -= groupWeights[g];
                if (roll < 0)
                {
                    pickedGroup = g;
                    break;
                }
            }
            groups.Remove(pickedGroup);
            int quality = RollQuality(luck);
            var row = PickRowOfGroup(pickedGroup, quality, slotNo);
            if (row != null)
                return row.Id;
        }
        return 0;
    }

    /// <summary>掷出第 slot 次占卜的 3 个候选配置Id（slot 0 基；不重复组、不与已拥有组重复、按 Slots 过滤）</summary>
    public static List<int> RollChoices(PlayerInfo p, int slot)
    {
        var result = new List<int>();
        if (p == null)
            return result;

        var owned = GetOwnedGroups(p);
        while (result.Count < GameConst.DivinationChoiceCount)
        {
            int id = RollSingleChoice(p, slot, owned);
            if (id <= 0)
                break;
            result.Add(id);
            owned.Add(DivinationConfig.GetConfig(id).GroupId);
        }
        return result;
    }

    /// <summary>取（或首次掷出）某槽位当前 3 个候选</summary>
    public static List<int> GetOrRollChoices(PlayerInfo p, int slot)
    {
        int key = OfferKey(p.pid, slot);
        List<int> list;
        if (offerCache.TryGetValue(key, out list) && list != null && list.Count > 0)
        {
            // 校验缓存：槽位已选 / 候选组已拥有 / 配置失效时重新掷
            bool valid = GetChosenId(p, slot) == 0;
            var owned = valid ? GetOwnedGroups(p) : null;
            if (valid)
            {
                foreach (var id in list)
                {
                    if (!DivinationConfig.HasConfig(id))
                    {
                        valid = false;
                        break;
                    }
                    var cfg = DivinationConfig.GetConfig(id);
                    if (owned.Contains(cfg.GroupId) || !IsSlotAllowed(cfg.Slots, slot + 1))
                    {
                        valid = false;
                        break;
                    }
                }
            }
            if (valid)
                return list;
        }
        list = RollChoices(p, slot);
        offerCache[key] = list;
        return list;
    }

    // ---------------------------------------------------------------- 刷新与选择

    public static int GetRefreshCost(PlayerInfo p)
    {
        return Mathf.Max(0, CardShopManager.RefreshGoldCost + SumModifier(p, "refreshCostDelta"));
    }

    /// <summary>上阵格加成（占卜效果 slotPlus=N，叠加后返回额外上阵格数）</summary>
    public static int GetSlotBonus(PlayerInfo p)
    {
        if (p == null)
            return 0;
        return SumModifier(p, "slotPlus");
    }

    /// <summary>占卜面板用金币刷新一次（刷新 3 个候选）</summary>
    public static bool TryRefreshOffer(PlayerInfo p, int slot)
    {
        if (p == null)
            return false;
        int cost = GetRefreshCost(p);
        if (p.gold < cost)
            return false;
        if (cost > 0)
            p.SubGold(cost, false);
        offerCache.Remove(OfferKey(p.pid, slot));
        GetOrRollChoices(p, slot);
        GameLog.Debug($"占卜刷新：玩家{p.pid} 槽位{slot} 花费{cost}金");
        return true;
    }

    /// <summary>占卜面板用金币刷新单个候选（只重掷 index 这一项，其余两项保留）</summary>
    public static bool TryRefreshChoice(PlayerInfo p, int slot, int index)
    {
        if (p == null)
            return false;
        var choices = GetOrRollChoices(p, slot);
        if (choices == null || index < 0 || index >= choices.Count)
            return false;
        int cost = GetRefreshCost(p);
        if (p.gold < cost)
            return false;

        // 排除已拥有组 + 本次保留的其余候选组；先额外排除被刷新项的旧组，尽量刷出不同占卜
        var exclude = GetOwnedGroups(p);
        for (int i = 0; i < choices.Count; i++)
        {
            if (i == index || !DivinationConfig.HasConfig(choices[i]))
                continue;
            exclude.Add(DivinationConfig.GetConfig(choices[i]).GroupId);
        }
        var excludeWithOld = new HashSet<int>(exclude);
        if (DivinationConfig.HasConfig(choices[index]))
            excludeWithOld.Add(DivinationConfig.GetConfig(choices[index]).GroupId);
        int newId = RollSingleChoice(p, slot, excludeWithOld);
        if (newId <= 0)
            newId = RollSingleChoice(p, slot, exclude);
        if (newId <= 0)
        {
            GameLog.Warn($"占卜单格刷新失败：玩家{p.pid} 槽位{slot} 第{index + 1}项 无可替换候选");
            return false;
        }

        if (cost > 0)
            p.SubGold(cost, false);
        choices[index] = newId;
        GameLog.Debug($"占卜单格刷新：玩家{p.pid} 槽位{slot} 第{index + 1}项 花费{cost}金 → {newId}");
        return true;
    }

    /// <summary>选择某个占卜候选并立即生效（写入存档）</summary>
    public static bool TryPick(PlayerInfo p, int slot, int configId)
    {
        EnsureState(p);
        if (p == null || p.divination == null)
            return false;
        if (!IsSlotUnlocked(p, slot))
            return false;
        if (GetChosenId(p, slot) != 0)
            return false;
        if (!DivinationConfig.HasConfig(configId))
        {
            GameLog.Error($"占卜选择失败：配置不存在 id={configId}");
            return false;
        }
        var cfg = DivinationConfig.GetConfig(configId);
        var owned = GetOwnedGroups(p);
        if (owned.Contains(cfg.GroupId))
            return false;

        p.divination.chosenIds[slot] = configId;
        ApplyPickEffects(p, cfg);
        offerCache.Remove(OfferKey(p.pid, slot));
        GameLog.Debug($"占卜选择：玩家{p.pid} 槽位{slot} 选择 {cfg.Id}({cfg.Name}) 品质{cfg.Quality}");
        return true;
    }

    /// <summary>AI / 托管：达到解锁等级后自动占卜（优先高品质）</summary>
    public static void TryAutoPick(PlayerInfo p)
    {
        if (p == null || p.divination == null || p.isEliminated)
            return;
        for (int slot = 0; slot < GameConst.DivinationSlotCount; slot++)
        {
            if (!IsSlotUnlocked(p, slot) || GetChosenId(p, slot) != 0)
                continue;
            var choices = RollChoices(p, slot);
            if (choices.Count == 0)
                continue;
            int best = choices[0];
            int bestScore = -1;
            foreach (var id in choices)
            {
                if (!DivinationConfig.HasConfig(id))
                    continue;
                var cfg = DivinationConfig.GetConfig(id);
                int score = cfg.Quality * 10 + cfg.Weight;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = id;
                }
            }
            if (!TryPick(p, slot, best))
                GameLog.Warn($"占卜自动选择失败：玩家{p.pid} 槽位{slot} id={best}");
        }
    }

    // ---------------------------------------------------------------- 效果串解析

    // 遍历已选占卜的效果串：cb(key, value)
    private static void ForEachEffect(PlayerInfo p, Action<string, string> cb)
    {
        if (p == null || p.divination == null || p.divination.chosenIds == null)
            return;
        for (int i = 0; i < p.divination.chosenIds.Length; i++)
        {
            int id = p.divination.chosenIds[i];
            if (id <= 0 || !DivinationConfig.HasConfig(id))
                continue;
            ForEachEffectToken(DivinationConfig.GetConfig(id).Effect, cb);
        }
    }

    private static void ForEachEffectToken(string effect, Action<string, string> cb)
    {
        if (string.IsNullOrEmpty(effect))
            return;
        foreach (var seg in effect.Split(','))
        {
            var s = seg.Trim();
            if (s.Length == 0)
                continue;
            int idx = s.IndexOf('=');
            if (idx <= 0)
                continue;
            cb(s.Substring(0, idx).Trim(), s.Substring(idx + 1).Trim());
        }
    }

    private static int SumModifier(PlayerInfo p, string key)
    {
        int sum = 0;
        ForEachEffect(p, (k, v) =>
        {
            if (k == key && int.TryParse(v, out int n))
                sum += n;
        });
        return sum;
    }

    // ---------------------------------------------------------------- 选择时立即生效

    private static void ApplyPickEffects(PlayerInfo p, DivinationConfig cfg)
    {
        // 先扫描每回合发卡（roundHero），保证同串里的 hero 令牌拿到同一个英雄
        string roundHeroVal = null;
        ForEachEffectToken(cfg.Effect, (k, v) =>
        {
            if (k == "roundHero")
                roundHeroVal = v;
        });
        if (roundHeroVal != null && int.TryParse(roundHeroVal, out int rhQuality))
        {
            int heroId = PickRandomHero(rhQuality);
            if (heroId > 0)
            {
                p.divination.roundHeroId = heroId;
                p.divination.roundHeroQuality = rhQuality;
            }
        }

        ForEachEffectToken(cfg.Effect, (k, v) =>
        {
            switch (k)
            {
                case "gold":
                    if (int.TryParse(v, out int g)) p.AddGold(g);
                    break;
                case "goldChance":
                {
                    // amount:ratePct
                    var parts = v.Split(':');
                    if (parts.Length == 2 && int.TryParse(parts[0], out int amount) && float.TryParse(parts[1], out float rate))
                    {
                        if (SysRandom.Range(0f, 100f) < rate)
                        {
                            p.AddGold(amount);
                            GameLog.Debug($"占卜抛硬币：玩家{p.pid} 命中，额外+{amount}金");
                        }
                    }
                    break;
                }
                case "exp":
                    if (int.TryParse(v, out int e)) p.AddExp(e);
                    break;
                case "refresh":
                    if (int.TryParse(v, out int r)) p.freeRefreshCount += r;
                    break;
                case "life":
                    if (int.TryParse(v, out int life)) ChangeLife(p, life);
                    break;
                case "material":
                    GrantMaterial(p, v);
                    break;
                case "materialSame":
                    if (int.TryParse(v, out int sameCount)) GrantSameMaterial(p, sameCount);
                    break;
                case "equip":
                    GrantEquip(p, v);
                    break;
                case "item":
                    if (int.TryParse(v, out int itemId)) p.AddItemCard(itemId);
                    break;
                case "hero":
                    GrantHeroByToken(p, v);
                    break;
                case "nextCardStar":
                {
                    var parts = v.Split(':');
                    if (parts.Length == 2 && int.TryParse(parts[0], out int q) && int.TryParse(parts[1], out int star))
                    {
                        p.divination.nextCardStarQuality = q;
                        p.divination.nextCardStarLevel = star;
                    }
                    break;
                }
                case "delayed":
                    ScheduleDelayed(p, v);
                    break;
                case "periodic":
                    SetPeriodic(p, v);
                    break;
                case "winCounterReward":
                {
                    int sep = v.IndexOf('|');
                    if (sep > 0 && int.TryParse(v.Substring(0, sep), out int cnt))
                    {
                        p.divination.winCounterRemain = cnt;
                        p.divination.winCounterReward = v.Substring(sep + 1);
                    }
                    break;
                }
                case "loseCounterReward":
                {
                    int sep = v.IndexOf('|');
                    if (sep > 0 && int.TryParse(v.Substring(0, sep), out int cnt))
                    {
                        p.divination.loseCounterRemain = cnt;
                        p.divination.loseCounterReward = v.Substring(sep + 1);
                    }
                    break;
                }
                default:
                    // 其余 token 为持久修正/战斗加成，运行时从已选配置推导，选择时无需处理
                    break;
            }
        });
    }

    private static void ChangeLife(PlayerInfo p, int delta)
    {
        if (delta == 0)
            return;
        p.mark = Mathf.Max(1, p.mark + delta);
        if (p.resultText != null)
            p.resultText.text = p.mark.ToString();
        GameLog.Debug($"占卜生命变化：玩家{p.pid} {delta:+#;-#} → {p.mark}");
    }

    private static void GrantMaterial(PlayerInfo p, string value)
    {
        if (int.TryParse(value, out int n))
        {
            if (n >= 402001 && n <= 402008)
            {
                p.AddItemCard(n);
                return;
            }
            for (int i = 0; i < n; i++)
                p.AddItemCard(GameConst.DivinationBaseMaterials[SysRandom.Range(0, GameConst.DivinationBaseMaterials.Length)]);
            return;
        }
        GameLog.Warn($"占卜 material 参数无效：{value}");
    }

    private static void GrantSameMaterial(PlayerInfo p, int count)
    {
        if (count <= 0)
            return;
        int mat = GameConst.DivinationBaseMaterials[SysRandom.Range(0, GameConst.DivinationBaseMaterials.Length)];
        for (int i = 0; i < count; i++)
            p.AddItemCard(mat);
    }

    private static void GrantEquip(PlayerInfo p, string value)
    {
        if (!int.TryParse(value, out int n))
        {
            GameLog.Warn($"占卜 equip 参数无效：{value}");
            return;
        }
        if (n >= 402001 && n <= 402008)
        {
            int result = PickEquipByMaterial(n);
            if (result > 0)
                p.AddItemCard(result);
            return;
        }
        for (int i = 0; i < n; i++)
        {
            int result = PickRandomEquip();
            if (result > 0)
                p.AddItemCard(result);
        }
    }

    private static int PickEquipByMaterial(int materialId)
    {
        var list = new List<int>();
        foreach (var rcp in ItemCombineConfig.ConfigList)
        {
            if (rcp.ItemA == materialId || rcp.ItemB == materialId)
                list.Add(rcp.ResultId);
        }
        if (list.Count == 0)
        {
            GameLog.Warn($"占卜装备：材料{materialId}没有对应合成配方，改发随机成装");
            return PickRandomEquip();
        }
        return list[SysRandom.Range(0, list.Count)];
    }

    private static int PickRandomEquip()
    {
        var list = new List<int>();
        foreach (var rcp in ItemCombineConfig.ConfigList)
            list.Add(rcp.ResultId);
        if (list.Count == 0)
        {
            GameLog.Error("占卜装备：ItemCombineConfig 无任何合成配方");
            return 0;
        }
        return list[SysRandom.Range(0, list.Count)];
    }

    private static int PickRandomHero(int quality)
    {
        var pool = HeroSelectionTool.GetHeroPoolCache()
            .Where(id => HeroConfig.HasConfig(id) && HeroScenario.IsAvailable(id))
            .Where(id => !ConfigManager.IsKingHero(id))
            .Where(id => HeroScenario.GetQuality(id) == quality)
            .ToList();
        if (pool.Count == 0)
        {
            GameLog.Warn($"占卜英雄：品质{quality}没有可用英雄");
            return 0;
        }
        return pool[SysRandom.Range(0, pool.Count)];
    }

    // hero=quality:count:star
    private static void GrantHeroByToken(PlayerInfo p, string value)
    {
        var parts = value.Split(':');
        if (parts.Length < 3 || !int.TryParse(parts[0], out int quality) || !int.TryParse(parts[1], out int count) || !int.TryParse(parts[2], out int star))
        {
            GameLog.Warn($"占卜 hero 参数无效：{value}");
            return;
        }
        int heroId = 0;
        // 同串里若已用 roundHero 指定了同品质英雄，则发同一个英雄（如「值得等待 II」）
        if (p.divination.roundHeroId > 0 && p.divination.roundHeroQuality == quality)
            heroId = p.divination.roundHeroId;
        else
            heroId = PickRandomHero(quality);
        if (heroId > 0)
            GrantHeroCardById(p, heroId, count, star);
    }

    // 发放英雄卡（礼盒等外部奖励也复用）
    public static void GrantHeroCardById(PlayerInfo p, int heroId, int count, int star)
    {
        if (heroId <= 0 || !HeroConfig.HasConfig(heroId))
        {
            GameLog.Warn($"占卜发卡：英雄配置不存在 heroId={heroId}");
            return;
        }
        int cur = 0;
        bool owned = p.cards.TryGetValue(heroId, out cur);
        if (!owned && p.GetHeroCardList().Count >= GameConst.PlayerMaxHeroCards)
        {
            GameLog.Warn($"占卜发卡：玩家{p.pid}英雄卡已满({GameConst.PlayerMaxHeroCards})，跳过发放 {heroId}");
            return;
        }
        int maxExp = HeroSelectionTool.GetCardExpByLevel(HeroSelectionTool.MaxHeroCardLevel);
        int target = Mathf.Max(cur + Mathf.Max(0, count), star > 1 ? HeroSelectionTool.GetCardExpByLevel(star) : 0);
        p.cards[heroId] = Mathf.Min(maxExp, target);
        GameLog.Debug($"占卜发卡：玩家{p.pid} 英雄{heroId}({HeroConfig.GetConfig(heroId).Name}) 卡数 {cur}→{p.cards[heroId]}");
    }

    private static void ScheduleDelayed(PlayerInfo p, string value)
    {
        // rounds|rewardType:args+rewardType:args
        int sep = value.IndexOf('|');
        if (sep <= 0 || !int.TryParse(value.Substring(0, sep), out int rounds))
        {
            GameLog.Warn($"占卜 delayed 参数无效：{value}");
            return;
        }
        int round = GameManager.Instance.year + rounds;
        p.divination.delayed.Add(new DivinationDelayed { round = round, reward = value.Substring(sep + 1) });
        GameLog.Debug($"占卜延迟奖励：玩家{p.pid} 第{round}回合 发放 {value.Substring(sep + 1)}");
    }

    private static void SetPeriodic(PlayerInfo p, string value)
    {
        // interval:count|reward
        int sep = value.IndexOf('|');
        if (sep <= 0)
        {
            GameLog.Warn($"占卜 periodic 参数无效：{value}");
            return;
        }
        var parts = value.Substring(0, sep).Split(':');
        if (parts.Length < 2 || !int.TryParse(parts[0], out int interval) || !int.TryParse(parts[1], out int count))
        {
            GameLog.Warn($"占卜 periodic 参数无效：{value}");
            return;
        }
        p.divination.periodicInterval = Mathf.Max(1, interval);
        p.divination.periodicRemain = count;
        p.divination.periodicTick = 0;
        p.divination.periodicReward = value.Substring(sep + 1);
    }

    // ---------------------------------------------------------------- 奖励串发放

    // 奖励串：type:args+type:args（gold:5 / exp:3 / refresh:2 / life:2 / material:2 / equip:402001 / item:401009 / hero:q:c:star）
    public static void ApplyRewardList(PlayerInfo p, string reward)
    {
        if (p == null || string.IsNullOrEmpty(reward))
            return;
        foreach (var seg in reward.Split('+'))
        {
            var parts = seg.Trim().Split(':');
            if (parts.Length < 2)
                continue;
            string type = parts[0].Trim();
            switch (type)
            {
                case "gold":
                    if (int.TryParse(parts[1], out int g)) p.AddGold(g);
                    break;
                case "exp":
                    if (int.TryParse(parts[1], out int e)) p.AddExp(e);
                    break;
                case "refresh":
                    if (int.TryParse(parts[1], out int r)) p.freeRefreshCount += r;
                    break;
                case "life":
                    if (int.TryParse(parts[1], out int l)) ChangeLife(p, l);
                    break;
                case "material":
                    if (int.TryParse(parts[1], out int m))
                    {
                        if (m >= 402001 && m <= 402008)
                            p.AddItemCard(m);
                        else
                            for (int i = 0; i < m; i++)
                                p.AddItemCard(GameConst.DivinationBaseMaterials[SysRandom.Range(0, GameConst.DivinationBaseMaterials.Length)]);
                    }
                    break;
                case "equip":
                    if (int.TryParse(parts[1], out int eq))
                    {
                        if (eq >= 402001 && eq <= 402008)
                        {
                            int result = PickEquipByMaterial(eq);
                            if (result > 0) p.AddItemCard(result);
                        }
                        else
                        {
                            for (int i = 0; i < eq; i++)
                            {
                                int result = PickRandomEquip();
                                if (result > 0) p.AddItemCard(result);
                            }
                        }
                    }
                    break;
                case "item":
                    if (int.TryParse(parts[1], out int itemId)) p.AddItemCard(itemId);
                    break;
                case "hero":
                    if (parts.Length >= 4 && int.TryParse(parts[1], out int q) && int.TryParse(parts[2], out int c) && int.TryParse(parts[3], out int star))
                    {
                        int heroId = PickRandomHero(q);
                        if (heroId > 0) GrantHeroCardById(p, heroId, c, star);
                    }
                    break;
                case "heroCopy":
                    // 英雄复制器：随机复制1张已拥有的英雄卡
                    if (int.TryParse(parts[1], out int copyCount))
                        GrantHeroCopy(p, copyCount);
                    break;
            }
        }
        GameLog.Debug($"占卜奖励发放：玩家{p.pid} {reward}");
    }

    // 英雄复制器：随机复制1张已拥有的英雄卡（优先未满级）
    private static void GrantHeroCopy(PlayerInfo p, int count)
    {
        if (p == null || count <= 0)
            return;
        var candidates = new List<int>();
        var fallback = new List<int>();
        foreach (var kv in p.cards)
        {
            if (!HeroConfig.HasConfig(kv.Key) || kv.Value <= 0)
                continue;
            fallback.Add(kv.Key);
            if (!HeroSelectionTool.IsHeroCardMaxLevel(kv.Value))
                candidates.Add(kv.Key);
        }
        var pool = candidates.Count > 0 ? candidates : fallback;
        if (pool.Count == 0)
        {
            GameLog.Warn($"占卜英雄复制器：玩家{p.pid} 没有可复制的英雄卡");
            return;
        }
        int heroId = pool[SysRandom.Range(0, pool.Count)];
        GrantHeroCardById(p, heroId, count, 1);
        GameLog.Debug($"占卜英雄复制器：玩家{p.pid} 复制英雄{heroId} ×{count}");
    }

    // ---------------------------------------------------------------- 各时机钩子

    /// <summary>回合号（1 基，与商店阶段对应的即将开打回合一致）是否为阶段起始（每 8 回合一个阶段）</summary>
    public static bool IsStageStart(int round)
    {
        return round >= 1 && (round - 1) % GameConst.DivinationStageLength == 0;
    }

    /// <summary>商店阶段开始（回合发钱之后、清空 boughtThisShopCards 之前调用）</summary>
    public static void OnShopBegin(PlayerInfo p, bool boughtLastRound)
    {
        EnsureState(p);
        if (p == null || p.divination == null || p.isEliminated)
            return;

        int round = GameManager.Instance.year + 1;

        int roundExp = SumModifier(p, "roundExp");
        if (roundExp > 0)
            p.AddExp(roundExp);

        int freeRefresh = SumModifier(p, "freeRefreshRound");
        if (freeRefresh > 0)
            p.freeRefreshCount += freeRefresh;

        int noBuyRefresh = SumModifier(p, "noBuyRefresh");
        if (noBuyRefresh > 0 && !boughtLastRound)
            p.freeRefreshCount += noBuyRefresh;

        // 投资+/投资++：每回合开始时，金币超过 50 的部分每 10 金 +1 免费刷新（token 值为每回合最多获得次数）
        int interestCap = SumModifier(p, "interestRefresh");
        if (interestCap > 0)
        {
            int above = Mathf.Max(0, p.gold - InterestGoldThreshold);
            int extra = Mathf.Min(interestCap, above / InterestGoldStep);
            if (extra > 0)
            {
                p.freeRefreshCount += extra;
                GameLog.Debug($"占卜投资：玩家{p.pid} 金币{p.gold}，+{extra}次免费刷新");
            }
        }

        // 每阶段开始：贪财/新纪元/刷新.exe 等阶段奖励（现在部分由立即 token 结算）
        if (IsStageStart(round))
        {
            int stageGold = SumModifier(p, "stageGold");
            if (stageGold > 0)
                p.AddGold(stageGold);
            int stageExp = SumModifier(p, "stageExp");
            if (stageExp > 0)
                p.AddExp(stageExp);
            int stageRefresh = SumModifier(p, "stageRefresh");
            if (stageRefresh > 0)
                p.freeRefreshCount += stageRefresh;
            GameLog.Debug($"占卜阶段开始：玩家{p.pid} 第{round}回合（阶段{(round - 1) / GameConst.DivinationStageLength + 1}）");
        }

        // 延迟奖励到期结算
        if (p.divination.delayed != null && p.divination.delayed.Count > 0)
        {
            for (int i = p.divination.delayed.Count - 1; i >= 0; i--)
            {
                var d = p.divination.delayed[i];
                if (d != null && d.round <= round)
                {
                    ApplyRewardList(p, d.reward);
                    p.divination.delayed.RemoveAt(i);
                }
            }
        }

        // 周期奖励（如珍藏财宝III：接下来 6 个回合每回合 1 件随机材料）
        if (p.divination.periodicRemain > 0)
        {
            p.divination.periodicTick++;
            if (p.divination.periodicTick >= Mathf.Max(1, p.divination.periodicInterval))
            {
                p.divination.periodicTick = 0;
                ApplyRewardList(p, p.divination.periodicReward);
                p.divination.periodicRemain--;
            }
        }

        // 每回合获得指定英雄 1 星版本（值得等待）
        if (p.divination.roundHeroId > 0)
            GrantHeroCardById(p, p.divination.roundHeroId, 1, 1);
    }

    /// <summary>升级（可能连升多级）：等级奖励、升级回血/刷新</summary>
    public static void OnLevelUp(PlayerInfo p, int oldLevel, int newLevel)
    {
        EnsureState(p);
        if (p == null || p.divination == null || newLevel <= oldLevel)
            return;
        int gained = newLevel - oldLevel;

        int lifePer = SumModifier(p, "onLevelLife");
        if (lifePer > 0)
            ChangeLife(p, lifePer * gained);

        int refreshPer = SumModifier(p, "onLevelRefresh");
        if (refreshPer > 0)
            p.freeRefreshCount += refreshPer * gained;

        int refreshPlusLevel = SumModifier(p, "onLevelRefreshPlusLevel");
        if (refreshPlusLevel > 0)
            p.freeRefreshCount += (newLevel + 1) * gained;

        // 到达等级奖励：levelReward=level:rewardType:args...
        var chosen = new List<int>();
        for (int i = 0; i < p.divination.chosenIds.Length; i++)
        {
            int id = p.divination.chosenIds[i];
            if (id > 0 && DivinationConfig.HasConfig(id))
                chosen.Add(id);
        }
        foreach (var id in chosen)
        {
            ForEachEffectToken(DivinationConfig.GetConfig(id).Effect, (k, v) =>
            {
                if (k != "levelReward")
                    return;
                var parts = v.Split(':');
                if (parts.Length < 3 || !int.TryParse(parts[0], out int needLevel))
                    return;
                if (oldLevel < needLevel && newLevel >= needLevel)
                    ApplyRewardList(p, string.Join(":", parts.Skip(1)));
            });
        }
    }

    /// <summary>买卡后：下个英雄直接升星、升 3 星奖励</summary>
    public static void OnBuyCard(PlayerInfo p, int heroId, int oldExp, int newExp)
    {
        EnsureState(p);
        if (p == null || p.divination == null)
            return;

        // 下个指定品质英雄直接变为目标星级（锻造挚友 / 挑个好伙计）
        if (p.divination.nextCardStarQuality > 0 && HeroConfig.HasConfig(heroId))
        {
            int quality = HeroScenario.GetQuality(heroId);
            if (quality == p.divination.nextCardStarQuality)
            {
                int targetExp = HeroSelectionTool.GetCardExpByLevel(p.divination.nextCardStarLevel);
                int maxExp = HeroSelectionTool.GetCardExpByLevel(HeroSelectionTool.MaxHeroCardLevel);
                p.cards[heroId] = Mathf.Min(maxExp, Mathf.Max(p.cards[heroId], targetExp));
                p.divination.nextCardStarQuality = 0;
                p.divination.nextCardStarLevel = 0;
                GameLog.Debug($"占卜升星：玩家{p.pid} 英雄{heroId} 购买后直接变为 {p.divination.nextCardStarLevel} 星");
                newExp = p.cards[heroId];
            }
        }

        // 升至 3 星时按当前 3 星英雄数量发金币（数星星）
        int star3Gold = SumModifier(p, "onStar3Gold");
        if (star3Gold > 0 && HeroSelectionTool.GetCardLevel(oldExp, true) < 3 && HeroSelectionTool.GetCardLevel(newExp, true) >= 3)
        {
            int star3Count = 0;
            foreach (var kv in p.cards)
            {
                if (HeroSelectionTool.GetCardLevel(kv.Value, true) >= 3)
                    star3Count++;
            }
            p.AddGold(star3Gold * Mathf.Max(1, star3Count));
            GameLog.Debug($"占卜数星星：玩家{p.pid} 升至3星，当前3星英雄{star3Count}个，+{star3Gold * Mathf.Max(1, star3Count)}金");
        }
    }

    /// <summary>合成装备后：额外免费刷新（精心打造）</summary>
    public static void OnCombine(PlayerInfo p)
    {
        if (p == null)
            return;
        int r = SumModifier(p, "combineRefresh");
        if (r > 0)
            p.freeRefreshCount += r;
    }

    /// <summary>战斗结算后（isPvp=true 的玩家对战才触发胜负类奖励）</summary>
    public static void OnBattleResult(PlayerInfo p, bool isWin, bool isPvp)
    {
        EnsureState(p);
        if (p == null || p.divination == null || p.isEliminated || !isPvp)
            return;

        if (isWin)
        {
            int g = SumModifier(p, "winGold");
            int e = SumModifier(p, "winExp");
            int r = SumModifier(p, "winRefresh");
            if (g > 0) p.AddGold(g);
            if (e > 0) p.AddExp(e);
            if (r > 0) p.freeRefreshCount += r;
            if (p.divination.winCounterRemain > 0)
            {
                p.divination.winCounterRemain--;
                ApplyRewardList(p, p.divination.winCounterReward);
            }
        }
        else
        {
            int g = SumModifier(p, "loseGold");
            int e = SumModifier(p, "loseExp");
            int r = SumModifier(p, "loseRefresh");
            if (g > 0) p.AddGold(g);
            if (e > 0) p.AddExp(e);
            if (r > 0) p.freeRefreshCount += r;
            if (p.divination.loseCounterRemain > 0)
            {
                p.divination.loseCounterRemain--;
                ApplyRewardList(p, p.divination.loseCounterReward);
            }
        }
    }

    /// <summary>商店刷新后：概率获得免费刷新（棱彩门票）</summary>
    public static void OnShopRefreshed(PlayerInfo p)
    {
        if (p == null)
            return;
        int chance = SumModifier(p, "refreshChanceFree");
        if (chance > 0 && SysRandom.Range(0, 100) < chance)
        {
            p.freeRefreshCount++;
            GameLog.Debug($"占卜棱彩门票：玩家{p.pid} 刷新后获得1次免费刷新");
        }
    }

    // ---------------------------------------------------------------- 商店刷新/买经验修正

    /// <summary>每回合额外金币（由 PlayerInfo.RoundGold 叠加）</summary>
    public static int GetRoundGoldBonus(PlayerInfo p)
    {
        return SumModifier(p, "roundGold");
    }

    public static int GetExpBuyCostDelta(PlayerInfo p)
    {
        return SumModifier(p, "expBuyCostDelta");
    }

    public static int GetExpBuyBonus(PlayerInfo p)
    {
        return SumModifier(p, "expBuyBonus");
    }

    /// <summary>当前是否可以刷新商店（有免费刷新次数或金币足够）</summary>
    public static bool CanRefresh(PlayerInfo p)
    {
        if (p == null)
            return false;
        return p.freeRefreshCount > 0 || p.gold >= GetRefreshCost(p);
    }

    /// <summary>支付一次商店刷新：优先消耗免费刷新次数，否则扣金币</summary>
    public static bool TryPayRefresh(PlayerInfo p)
    {
        if (p == null)
            return false;
        if (p.freeRefreshCount > 0)
        {
            p.freeRefreshCount--;
            return true;
        }
        int cost = GetRefreshCost(p);
        if (p.gold < cost)
            return false;
        if (cost > 0)
            p.SubGold(cost, false);
        return true;
    }

    // ---------------------------------------------------------------- 战斗内加成

    /// <summary>战斗开始：给所有参战英雄施加占卜的战斗类加成（WorldManager.BattleBegin 调用）</summary>
    public static void ApplyBattleModifiers(List<Chess> chessList)
    {
        if (chessList == null || GameManager.Instance == null)
            return;
        foreach (var unit in chessList)
        {
            if (unit == null || !unit.isHero || unit.isDummy || unit.hp <= 0)
                continue;
            var p = GameManager.Instance.GetPlayer(unit.playerId);
            EnsureState(p);
            if (p == null || p.isEliminated || p.divination == null)
                continue;
            ApplyBattleForUnit(p, unit);
        }
    }

    private static void ApplyBattleForUnit(PlayerInfo p, Chess unit)
    {
        bool hasAny = false;
        for (int i = 0; i < p.divination.chosenIds.Length; i++)
        {
            int id = p.divination.chosenIds[i];
            if (id <= 0 || !DivinationConfig.HasConfig(id))
                continue;
            ForEachEffectToken(DivinationConfig.GetConfig(id).Effect, (k, v) =>
            {
                switch (k)
                {
                    case "battleAttr":
                        ApplyAttrStr(unit, v, 1f);
                        hasAny = true;
                        break;
                    case "battleCond":
                        ApplyBattleCond(p, unit, v);
                        hasAny = true;
                        break;
                    case "perLevel":
                        ApplyAttrStr(unit, v, Mathf.Max(0, p.level - 1));
                        hasAny = true;
                        break;
                    case "perBattle":
                        ApplyAttrStr(unit, v, p.GamePlayed());
                        hasAny = true;
                        break;
                    case "perMissingLife":
                        ApplyAttrStr(unit, v, Mathf.Max(0, GameConst.PlayerInitLife - p.mark));
                        hasAny = true;
                        break;
                    case "battleSkillCrit":
                        // 珠光莲花：全队获得【技能暴击】（复用道具技能「技能暴击」2090043 的 Buff 配置）
                        BuffManager.AddBuff(unit, unit, SkillCritSkillId, CombatConst.SkillCritBuffId, 9999f);
                        hasAny = true;
                        break;
                }
            });
        }
        if (hasAny)
            GameLog.Debug($"[BattleInit] 占卜加成已施加：玩家{p.pid} 英雄{unit.heroId}");
    }

    // battleCond=cond|attr:val+attr:val
    private static void ApplyBattleCond(PlayerInfo p, Chess unit, string value)
    {
        int sep = value.IndexOf('|');
        if (sep <= 0)
            return;
        string cond = value.Substring(0, sep).Trim();
        string attrStr = value.Substring(sep + 1);
        float mult = GetCondMultiplier(p, unit, cond, out bool apply);
        if (apply)
            ApplyAttrStr(unit, attrStr, mult);
    }

    // 条件判定：apply=是否对该单位生效；返回值=倍数（默认1）
    private static float GetCondMultiplier(PlayerInfo p, Chess unit, string cond, out bool apply)
    {
        apply = false;
        float mult = 1f;
        switch (cond)
        {
            case "noEquip":
                apply = p.GetItemIdsOnHero(unit.heroId).Count == 0;
                break;
            case "equipped":
                apply = p.GetItemIdsOnHero(unit.heroId).Count > 0;
                break;
            case "quality":
            {
                // 需要在调用处解析 quality:N，这里通过 cond 前缀处理
                apply = false;
                break;
            }
            case "backRow":
                apply = unit.pos / GameConst.FormationGridSize == 3;
                break;
            case "frontRowCenter":
                apply = unit.pos == GameConst.DivinationFrontCenterCell;
                break;
            case "firstRow2":
            {
                int frontCount = 0;
                var allies = WorldManager.Instance != null ? WorldManager.Instance.GetUnitsMySide(unit.side) : null;
                if (allies != null)
                {
                    foreach (var a in allies)
                    {
                        if (a != null && a.isHero && !a.isDummy && a.hp > 0 && a.pos / GameConst.FormationGridSize == 1)
                            frontCount++;
                    }
                }
                apply = frontCount == 2 && unit.pos / GameConst.FormationGridSize == 1;
                break;
            }
            case "sameJobPer":
            {
                if (!HeroConfig.HasConfig(unit.heroId))
                    break;
                string job = HeroConfig.GetConfig(unit.heroId).Job;
                int count = 0;
                var allies = WorldManager.Instance != null ? WorldManager.Instance.GetUnitsMySide(unit.side) : null;
                if (allies != null)
                {
                    foreach (var a in allies)
                    {
                        if (a == null || !a.isHero || a.isDummy || a.hp <= 0)
                            continue;
                        if (HeroConfig.HasConfig(a.heroId) && HeroConfig.GetConfig(a.heroId).Job == job)
                            count++;
                    }
                }
                apply = count > 0;
                mult = Mathf.Max(1, count);
                break;
            }
        }
        // quality:N 条件（放在 switch 外解析）
        if (cond.StartsWith("quality:"))
        {
            if (int.TryParse(cond.Substring("quality:".Length), out int q))
                apply = HeroScenario.GetQuality(unit.heroId) == q;
        }
        return mult;
    }

    // attrStr: attr:val+attr:val（attr 可带 Pct 后缀表示按基础值的百分比加成）
    private static void ApplyAttrStr(Chess unit, string attrStr, float mult)
    {
        if (unit == null || string.IsNullOrEmpty(attrStr) || mult <= 0f)
            return;
        foreach (var seg in attrStr.Split('+'))
        {
            int idx = seg.IndexOf(':');
            if (idx <= 0)
                continue;
            string key = seg.Substring(0, idx).Trim();
            if (!float.TryParse(seg.Substring(idx + 1), out float val))
                continue;
            val *= mult;
            switch (key)
            {
                case "atkPct":
                    unit.atk += Mathf.RoundToInt(unit.atk * val / 100f);
                    break;
                case "apPct":
                    unit.ap += Mathf.RoundToInt(unit.ap * val / 100f);
                    break;
                case "hpPct":
                    JobLinkManager.ApplyAttr(unit, "hp", unit.maxHp * val / 100f);
                    break;
                case "atkspeedPct":
                    unit.attackSpeedRate += val / 100f;
                    break;
                case "crit":
                    unit.critRate += val / 100f;
                    break;
                case "critDamage":
                    unit.critDamageMulti += val;
                    break;
                default:
                    JobLinkManager.ApplyAttr(unit, key, val);
                    break;
            }
        }
    }

    // ---------------------------------------------------------------- 阵亡钩子

    /// <summary>单位阵亡时（WorldManager.OnUnitDying 调用）：无装备英雄阵亡掉金、敌人阵亡治疗最近己方</summary>
    public static void OnUnitDying(Chess dieUnit, int killerPlayerId)
    {
        if (dieUnit == null || GameManager.Instance == null)
            return;

        // 有用之材：己方未携带装备的英雄倒下时概率掉金币
        if (dieUnit.isHero)
        {
            var owner = GameManager.Instance.GetPlayer(dieUnit.playerId);
            if (owner != null && owner.divination != null && !owner.isEliminated)
            {
                bool noEquip = owner.GetItemIdsOnHero(dieUnit.heroId).Count == 0;
                if (noEquip)
                {
                    ForEachEffect(owner, (k, v) =>
                    {
                        if (k != "onAllyDeathGold")
                            return;
                        var parts = v.Split(':');
                        if (parts.Length == 2 && float.TryParse(parts[0], out float rate) && int.TryParse(parts[1], out int gold))
                        {
                            if (SysRandom.Range(0f, 100f) < rate)
                            {
                                owner.AddGold(gold);
                                GameLog.Debug($"占卜有用之材：玩家{owner.pid} 英雄阵亡掉落{gold}金");
                            }
                        }
                    });
                }
            }
        }

        // 治疗法球：敌人倒下时，相距最近的己方单位获得治疗
        if (killerPlayerId >= 0 && killerPlayerId < GameConst.PlayerCount)
        {
            var killer = GameManager.Instance.GetPlayer(killerPlayerId);
            if (killer != null && killer.divination != null && !killer.isEliminated)
            {
                int heal = SumModifier(killer, "onEnemyDeathHeal");
                if (heal > 0 && WorldManager.Instance != null)
                {
                    // 敌人倒下，最近的己方单位 = 击杀者所在号位（battleSide）的存活单位
                    var allies = WorldManager.Instance.GetUnitsMySide(killer.battleSide);
                    Chess nearest = null;
                    float best = float.MaxValue;
                    if (allies != null)
                    {
                        foreach (var a in allies)
                        {
                            if (a == null || a.isDummy || a.hp <= 0)
                                continue;
                            float d = Vector3.SqrMagnitude(a.transform.position - dieUnit.transform.position);
                            if (d < best)
                            {
                                best = d;
                                nearest = a;
                            }
                        }
                    }
                    if (nearest != null)
                    {
                        nearest.HealTarget(nearest, 0, heal, true);
                        GameLog.Debug($"占卜治疗法球：玩家{killer.pid} 最近单位治疗{heal}");
                    }
                }
            }
        }
    }
}
