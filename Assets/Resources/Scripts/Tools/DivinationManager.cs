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
    /// <summary>占卜状态（随存档持久化）：已选配置、下张卡升星、待领取条件奖励、周期奖励、次数计数器</summary>
    [Serializable]
    public class DivinationState
    {
        public int[] chosenIds = new int[GameConst.DivinationSlotCount];
        public int nextCardStarQuality;
        public int nextCardStarLevel;
        public int loseCounterRemain;
        public string loseCounterReward = "";
        public int winCounterRemain;
        public string winCounterReward = "";
        // 本回合剩余的每回合免费刷新次数（每回合开始时重置为配置值，未用完不累加到下回合）
        public int roundRefreshCount;
        // 条件奖励（等级到达/回合延迟）：条件满足后需点击占卜图标领取，不自动发放
        public List<DivinationPendingClaim> pendingClaims = new List<DivinationPendingClaim>();
        // 旧存档延迟奖励字段（EnsureState 迁移到 pendingClaims 后清空，保留仅为兼容旧存档反序列化）
        public List<DivinationDelayed> delayed = new List<DivinationDelayed>();
        // 各占卜槽位当前 3 个候选配置Id（下标 = slot*DivinationChoiceCount + 候选序号，0=未掷出/已选清空）：
        // 随存档保存，保证关闭重开面板、读档后候选不变，只有手动刷新（TryRefreshChoice/TryRefreshOffer）或选定后才变化
        public int[] offerChoices = new int[GameConst.DivinationSlotCount * GameConst.DivinationChoiceCount];
    }

    /// <summary>条件奖励的达成条件类型</summary>
    public enum DivinationClaimCondition
    {
        Level = 1, // 等级到达
        Round = 2, // 回合延迟
    }

    /// <summary>占卜待领取的条件奖励（levelReward / delayed）</summary>
    [Serializable]
    public class DivinationPendingClaim
    {
        public int slot;          // 所属占卜槽位（0 基；-1=旧存档迁移未定位）
        public int configId;      // 占卜配置Id
        public int conditionType; // DivinationClaimCondition
        public int needLevel;     // 条件=等级到达：所需玩家等级
        public int round;         // 条件=回合延迟：到期回合号
        public string reward = "";
    }

    /// <summary>占卜槽位待领取状态（供背包占卜图标展示与点击领取）</summary>
    public struct DivinationSlotClaimInfo
    {
        public bool hasPending; // 该槽位是否有待领取的条件奖励
        public bool ready;      // 条件是否已满足（可点击领取）
        public string hint;     // 图标提示文案（未满足如「4回合后」「9级后」；满足为「可领取」）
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

    // 槽位候选在 offerChoices 中的起始下标
    private static int OfferIndex(int slot, int choiceIndex)
    {
        return slot * GameConst.DivinationChoiceCount + choiceIndex;
    }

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
        if (p.divination.offerChoices == null || p.divination.offerChoices.Length != GameConst.DivinationSlotCount * GameConst.DivinationChoiceCount)
        {
            int[] offers = new int[GameConst.DivinationSlotCount * GameConst.DivinationChoiceCount];
            if (p.divination.offerChoices != null)
            {
                for (int i = 0; i < offers.Length && i < p.divination.offerChoices.Length; i++)
                    offers[i] = p.divination.offerChoices[i];
            }
            p.divination.offerChoices = offers;
        }
        if (p.divination.delayed == null)
            p.divination.delayed = new List<DivinationDelayed>();
        if (p.divination.pendingClaims == null)
            p.divination.pendingClaims = new List<DivinationPendingClaim>();
        MigrateLegacyDelayed(p);
    }

    // 旧存档的 delayed 延迟奖励迁移为待领取（回合延迟）；直接读 chosenIds 避免递归 EnsureState
    private static void MigrateLegacyDelayed(PlayerInfo p)
    {
        if (p.divination.delayed == null || p.divination.delayed.Count == 0)
            return;
        foreach (var d in p.divination.delayed)
        {
            if (d == null || string.IsNullOrEmpty(d.reward))
                continue;
            int slot = -1;
            int configId = 0;
            if (p.divination.chosenIds != null)
            {
                for (int i = 0; i < p.divination.chosenIds.Length; i++)
                {
                    int id = p.divination.chosenIds[i];
                    if (id <= 0 || !DivinationConfig.HasConfig(id))
                        continue;
                    if (!EffectContainsDelayedReward(DivinationConfig.GetConfig(id).Effect, d.reward))
                        continue;
                    slot = i;
                    configId = id;
                    break;
                }
            }
            p.divination.pendingClaims.Add(new DivinationPendingClaim
            {
                slot = slot,
                configId = configId,
                conditionType = (int)DivinationClaimCondition.Round,
                round = d.round,
                reward = d.reward
            });
        }
        p.divination.delayed.Clear();
    }

    private static bool EffectContainsDelayedReward(string effect, string reward)
    {
        bool found = false;
        ForEachEffectToken(effect, (k, v) =>
        {
            if (k != "delayed")
                return;
            int sep = v.IndexOf('|');
            if (sep > 0 && v.Substring(sep + 1) == reward)
                found = true;
        });
        return found;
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

    /// <summary>清空全部玩家已持久化的占卜候选（新开局用，清空后首次打开面板重新掷）</summary>
    public static void ClearOfferCache()
    {
        if (GameManager.Instance == null || GameManager.Instance.players == null)
            return;
        foreach (var p in GameManager.Instance.players)
        {
            if (p == null || p.divination == null || p.divination.offerChoices == null)
                continue;
            for (int i = 0; i < p.divination.offerChoices.Length; i++)
                p.divination.offerChoices[i] = 0;
        }
    }

    /// <summary>重置玩家全部占卜状态与候选（调试用）</summary>
    public static void ResetDivinations(PlayerInfo p)
    {
        if (p == null)
            return;
        p.divination = new DivinationState();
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

    /// <summary>取（或首次掷出）某槽位当前 3 个候选：候选持久化在 PlayerInfo.divination.offerChoices 中，
    /// 关闭重开面板/读档都保持同一组候选，只有手动刷新或选定后才变化；个别候选失效（配置缺失/已拥有该组）时只重掷该项，保留其余候选</summary>
    public static List<int> GetOrRollChoices(PlayerInfo p, int slot)
    {
        var result = new List<int>();
        if (p == null || slot < 0 || slot >= GameConst.DivinationSlotCount)
            return result;
        EnsureState(p);
        var offers = p.divination.offerChoices;
        int slotNo = slot + 1;

        // 先收集仍有效的已存候选（配置存在、允许出现在该槽位、组未拥有且互不重复）
        var usedGroups = GetOwnedGroups(p);
        var kept = new int[GameConst.DivinationChoiceCount];
        for (int i = 0; i < kept.Length; i++)
        {
            int id = offers[OfferIndex(slot, i)];
            if (id <= 0 || !DivinationConfig.HasConfig(id))
                continue;
            var cfg = DivinationConfig.GetConfig(id);
            if (!IsSlotAllowed(cfg.Slots, slotNo) || usedGroups.Contains(cfg.GroupId))
                continue;
            kept[i] = id;
            usedGroups.Add(cfg.GroupId);
        }
        // 缺失/失效的候选单独补掷（不牵动已保留的候选）
        for (int i = 0; i < kept.Length; i++)
        {
            if (kept[i] != 0)
                continue;
            int newId = RollSingleChoice(p, slot, usedGroups);
            if (newId <= 0)
                continue;
            kept[i] = newId;
            usedGroups.Add(DivinationConfig.GetConfig(newId).GroupId);
        }
        for (int i = 0; i < kept.Length; i++)
        {
            offers[OfferIndex(slot, i)] = kept[i];
            if (kept[i] > 0)
                result.Add(kept[i]);
        }
        return result;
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
        EnsureState(p);
        for (int i = 0; i < GameConst.DivinationChoiceCount; i++)
            p.divination.offerChoices[OfferIndex(slot, i)] = 0;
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
        EnsureState(p);
        p.divination.offerChoices[OfferIndex(slot, index)] = newId; // 写回持久化候选，重开面板/读档保持刷新后的结果
        GameLog.Debug($"占卜单格刷新：玩家{p.pid} 槽位{slot} 第{index + 1}项 花费{cost}金 → {newId}");
        return true;
    }

    /// <summary>选择某个占卜候选并立即生效（写入存档）；英雄/道具类奖励掷出到 revealEntries，由调用方立即 GrantRevealEntries 发放并随占卜一起存档（展示弹窗仅做展示）；
    /// 自选类（choice=equipall/equipsmith:材料Id/bond）把候选类型写入 choiceSpecs，由调用方直接弹出候选选择窗口发放（AI/托管自动选）</summary>
    public static bool TryPick(PlayerInfo p, int slot, int configId, List<GiftBoxEntry> revealEntries, List<string> choiceSpecs = null)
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
        ApplyPickEffects(p, slot, cfg, revealEntries, choiceSpecs);
        for (int i = 0; i < GameConst.DivinationChoiceCount; i++)
            p.divination.offerChoices[OfferIndex(slot, i)] = 0; // 已选槽位清空候选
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
            var revealEntries = new List<GiftBoxEntry>();
            if (!TryPick(p, slot, best, revealEntries))
                GameLog.Warn($"占卜自动选择失败：玩家{p.pid} 槽位{slot} id={best}");
            else
                GrantRevealEntries(p, revealEntries); // AI/托管不弹展示面板，掷出结果直接发放
        }
        // AI/托管：新选占卜中条件已满足的待领取奖励（如已达等级）自动领取
        if (p.isAI || p.isTrustee)
            ClaimReadyClaims(p, -1);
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

    /// <summary>是否已选士兵强化占卜（kind=melee 近战 / ranged 远程）</summary>
    public static bool HasSoldierUpgrade(PlayerInfo p, string kind)
    {
        bool has = false;
        ForEachEffect(p, (k, v) =>
        {
            if (k == "soldierUpgrade" && v == kind)
                has = true;
        });
        return has;
    }

    // ---------------------------------------------------------------- 选择时立即生效

    // 选择占卜时结算效果：即时类（金币/经验/刷新/生命/条件待领取/周期等）直接生效；
    // 英雄/道具/装备类掷出为展示条目加入 revealEntries，由调用方弹出确认面板后 GrantRevealEntries 发放
    private static void ApplyPickEffects(PlayerInfo p, int slot, DivinationConfig cfg, List<GiftBoxEntry> revealEntries, List<string> choiceSpecs)
    {
        var revealTokens = new List<string>();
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
                case "materialSame":
                case "equip":
                case "item":
                case "hero":
                    // 英雄/道具/装备类：统一走展示确认面板发放
                    revealTokens.Add(k + ":" + v);
                    break;
                case "greedyCard":
                    if (int.TryParse(v, out int budget))
                        RollGreedyCards(p, budget, revealEntries);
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
                    AddRoundClaim(p, slot, cfg.Id, v);
                    break;
                case "levelReward":
                    AddLevelClaim(p, slot, cfg.Id, v);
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
                case "soldierUpgrade":
                    // 单个士兵强化：立即把布阵中对应类型的小兵替换为精锐兵种（布阵图标与战斗兵种同步变化）
                    p.EnsureSoldierCells();
                    break;
                case "choice":
                    // 自选类占卜（工匠/装备礼盒/羁绊礼盒）：直接弹候选选择窗口（不再发礼盒道具）；AI/托管或调用方不接收窗口时自动随机选1件
                {
                    var choices = GiftBoxManager.GetChoicesByKind(v);
                    if (choices == null || choices.Count == 0)
                    {
                        GameLog.Error($"占卜自选：候选类型{v}没有可选道具");
                        break;
                    }
                    if (p.isAI || p.isTrustee || choiceSpecs == null)
                    {
                        int pick = choices[SysRandom.Range(0, choices.Count)];
                        p.AddItemCard(pick);
                        GameLog.Debug($"占卜自选（自动）：玩家{p.pid} 候选类型{v} 选择{pick}");
                    }
                    else
                    {
                        choiceSpecs.Add(v);
                    }
                    break;
                }
                default:
                    // 其余 token 为持久修正/战斗加成，运行时从已选配置推导，选择时无需处理
                    break;
            }
        });
        if (revealTokens.Count > 0 && revealEntries != null)
            revealEntries.AddRange(ApplyRewardWithReveal(p, string.Join("+", revealTokens)));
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

    // 指定品质的可用英雄池（排除主公/不可用英雄）
    private static List<int> GetHeroPoolByQuality(int quality)
    {
        return HeroSelectionTool.GetHeroPoolCache()
            .Where(id => HeroConfig.HasConfig(id) && HeroScenario.IsAvailable(id))
            .Where(id => !ConfigManager.IsKingHero(id))
            .Where(id => HeroScenario.GetQuality(id) == quality)
            .ToList();
    }

    // 随机无放回抽 count 个指定品质英雄（池不足时按池数量抽）
    private static List<int> RollRandomHeroIds(int quality, int count)
    {
        var pool = GetHeroPoolByQuality(quality);
        var result = new List<int>();
        if (pool.Count == 0)
        {
            GameLog.Warn($"占卜英雄：品质{quality}没有可用英雄");
            return result;
        }
        int take = Mathf.Min(count, pool.Count);
        for (int i = 0; i < take; i++)
        {
            int idx = SysRandom.Range(0, pool.Count);
            result.Add(pool[idx]);
            pool.RemoveAt(idx);
        }
        return result;
    }

    // greedyCard=budget：随机贪心补己方英雄卡——每步从「已拥有且未满级」的卡中均匀随机抽1张，
    // 卡价格=品质×2，价格≤剩余预算则+1张并扣预算，重复到没有可抽的卡为止（预算可不花完）
    private static void RollGreedyCards(PlayerInfo p, int budget, List<GiftBoxEntry> entries)
    {
        if (p == null || budget <= 0 || entries == null)
            return;
        int before = entries.Count;
        int remain = budget;
        var pool = new List<int>();
        while (remain > 0)
        {
            pool.Clear();
            foreach (var kv in p.cards)
            {
                int heroId = kv.Key;
                if (!HeroConfig.HasConfig(heroId) || kv.Value <= 0)
                    continue;
                if (HeroSelectionTool.IsHeroCardMaxLevel(kv.Value))
                    continue;
                int price = HeroSelectionTool.GetPrice(HeroConfig.GetConfig(heroId));
                if (price <= 0 || price > remain)
                    continue;
                pool.Add(heroId);
            }
            if (pool.Count == 0)
                break;
            int pick = pool[SysRandom.Range(0, pool.Count)];
            remain -= HeroSelectionTool.GetPrice(HeroConfig.GetConfig(pick));
            entries.Add(new GiftBoxEntry { IsHero = true, Id = pick, Count = 1, Star = 1 });
        }
        GameLog.Debug($"占卜自我补给：玩家{p.pid} 预算{budget} 掷出{entries.Count - before}张 剩余{remain}");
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

    // levelReward=level:rewardType:args... → 登记为待领取（到达等级后点击占卜图标领取）
    private static void AddLevelClaim(PlayerInfo p, int slot, int configId, string value)
    {
        var parts = value.Split(':');
        if (parts.Length < 3 || !int.TryParse(parts[0], out int needLevel))
        {
            GameLog.Warn($"占卜 levelReward 参数无效：{value}");
            return;
        }
        EnsureState(p);
        string reward = string.Join(":", parts.Skip(1));
        p.divination.pendingClaims.Add(new DivinationPendingClaim
        {
            slot = slot,
            configId = configId,
            conditionType = (int)DivinationClaimCondition.Level,
            needLevel = needLevel,
            reward = reward
        });
        GameLog.Debug($"占卜等级待领取：玩家{p.pid} 槽位{slot} 到达{needLevel}级后领取 {reward}");
    }

    // delayed=rounds|rewardType:args+rewardType:args → 登记为待领取（到达目标回合后点击占卜图标领取）
    private static void AddRoundClaim(PlayerInfo p, int slot, int configId, string value)
    {
        int sep = value.IndexOf('|');
        if (sep <= 0 || !int.TryParse(value.Substring(0, sep), out int rounds))
        {
            GameLog.Warn($"占卜 delayed 参数无效：{value}");
            return;
        }
        EnsureState(p);
        int round = GameManager.Instance.year + rounds;
        string reward = value.Substring(sep + 1);
        p.divination.pendingClaims.Add(new DivinationPendingClaim
        {
            slot = slot,
            configId = configId,
            conditionType = (int)DivinationClaimCondition.Round,
            round = round,
            reward = reward
        });
        GameLog.Debug($"占卜回合待领取：玩家{p.pid} 槽位{slot} 第{round}回合后可领取 {reward}");
    }

    // ---------------------------------------------------------------- 条件奖励（等级到达 / 回合延迟，点击领取）

    /// <summary>当前回合号（1 基；商店阶段内 GameManager.year 已自增为当前回合）</summary>
    public static int GetCurrentRound()
    {
        if (GameManager.Instance == null)
            return 0;
        return Mathf.Max(1, GameManager.Instance.year);
    }

    /// <summary>玩家当前待领取的条件奖励条数</summary>
    public static int GetPendingClaimCount(PlayerInfo p)
    {
        if (p == null)
            return 0;
        EnsureState(p);
        return p.divination.pendingClaims.Count;
    }

    // 条件判定：等级到达按当前等级，回合延迟按当前回合号
    private static bool IsClaimReady(PlayerInfo p, DivinationPendingClaim claim, int currentRound)
    {
        if (p == null || claim == null)
            return false;
        if (claim.conditionType == (int)DivinationClaimCondition.Level)
            return p.level >= claim.needLevel;
        if (claim.conditionType == (int)DivinationClaimCondition.Round)
            return currentRound >= claim.round;
        return false;
    }

    // 待领取项归属：优先按槽位匹配；旧存档迁移的（slot<0）按占卜配置Id匹配
    private static bool IsClaimForSlot(DivinationPendingClaim claim, int slot, int chosenId)
    {
        if (claim.slot >= 0)
            return claim.slot == slot;
        return chosenId != 0 && claim.configId == chosenId;
    }

    /// <summary>占卜槽位待领取状态：未满足时返回提示（xx回合后 / xx级后），满足时可点击领取</summary>
    public static DivinationSlotClaimInfo GetSlotClaimInfo(PlayerInfo p, int slot)
    {
        var info = new DivinationSlotClaimInfo();
        if (p == null || slot < 0 || slot >= GameConst.DivinationSlotCount)
            return info;
        EnsureState(p);
        int chosenId = GetChosenId(p, slot);
        int currentRound = GetCurrentRound();
        int bestRemain = int.MaxValue;
        string bestHint = "";
        foreach (var claim in p.divination.pendingClaims)
        {
            if (claim == null || !IsClaimForSlot(claim, slot, chosenId))
                continue;
            info.hasPending = true;
            if (IsClaimReady(p, claim, currentRound))
            {
                info.ready = true;
                info.hint = "可领取";
                return info;
            }
            int remain;
            string hint;
            if (claim.conditionType == (int)DivinationClaimCondition.Level)
            {
                remain = Mathf.Max(1, claim.needLevel - p.level);
                hint = claim.needLevel + "级后";
            }
            else
            {
                remain = Mathf.Max(1, claim.round - currentRound);
                hint = remain + "回合后";
            }
            if (remain < bestRemain)
            {
                bestRemain = remain;
                bestHint = hint;
            }
        }
        info.hint = bestHint;
        return info;
    }

    /// <summary>领取指定槽位（slot&lt;0 表示全部槽位）中条件已满足的待领取奖励并立即发放全部奖励，返回领取条数（AI/托管用）</summary>
    public static int ClaimReadyClaims(PlayerInfo p, int slot, int currentRound = -1)
    {
        return ClaimReadyClaimsInternal(p, slot, currentRound, true, null);
    }

    /// <summary>人类玩家点击领取：即时奖励直接发放，英雄/道具类掷出条目加入 revealEntries 待确认面板领取，返回领取条数</summary>
    public static int ClaimReadyClaimsForReveal(PlayerInfo p, int slot, List<GiftBoxEntry> revealEntries)
    {
        return ClaimReadyClaimsInternal(p, slot, -1, false, revealEntries);
    }

    private static int ClaimReadyClaimsInternal(PlayerInfo p, int slot, int currentRound, bool grantRevealNow, List<GiftBoxEntry> revealEntries)
    {
        if (p == null || p.isEliminated)
            return 0;
        EnsureState(p);
        if (currentRound <= 0)
            currentRound = GetCurrentRound();
        var ready = new List<DivinationPendingClaim>();
        int chosenId = slot >= 0 ? GetChosenId(p, slot) : 0;
        for (int i = p.divination.pendingClaims.Count - 1; i >= 0; i--)
        {
            var claim = p.divination.pendingClaims[i];
            if (claim == null)
            {
                p.divination.pendingClaims.RemoveAt(i);
                continue;
            }
            if (slot >= 0 && !IsClaimForSlot(claim, slot, chosenId))
                continue;
            if (!IsClaimReady(p, claim, currentRound))
                continue;
            ready.Add(claim);
            p.divination.pendingClaims.RemoveAt(i);
        }
        // 先移除再发奖，避免奖励里的经验触发升级回调时重复领取
        for (int i = ready.Count - 1; i >= 0; i--)
        {
            GameLog.Debug($"占卜领取奖励：玩家{p.pid} 槽位{ready[i].slot} {ready[i].reward}");
            var entries = ApplyRewardWithReveal(p, ready[i].reward);
            if (grantRevealNow)
                GrantRevealEntries(p, entries);
            else if (revealEntries != null)
                revealEntries.AddRange(entries);
        }
        return ready.Count;
    }

    // ---------------------------------------------------------------- 奖励串掷出与发放

    /// <summary>掷出奖励串：即时类（金币/经验/刷新/生命/英雄复制器）直接发放；
    /// 英雄/道具/装备类掷出为展示条目返回，由调用方弹确认面板后 GrantRevealEntries 发放</summary>
    public static List<GiftBoxEntry> ApplyRewardWithReveal(PlayerInfo p, string reward)
    {
        var entries = new List<GiftBoxEntry>();
        if (p == null || string.IsNullOrEmpty(reward))
            return entries;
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
                case "hero":
                    if (parts.Length >= 4 && int.TryParse(parts[1], out int q) && int.TryParse(parts[2], out int c) && int.TryParse(parts[3], out int star))
                    {
                        foreach (int heroId in RollRandomHeroIds(q, c))
                            entries.Add(new GiftBoxEntry { IsHero = true, Id = heroId, Count = 1, Star = star });
                    }
                    break;
                case "material":
                    if (int.TryParse(parts[1], out int m))
                    {
                        if (m >= 402001 && m <= 402008)
                            entries.Add(new GiftBoxEntry { Id = m });
                        else
                            for (int i = 0; i < m; i++)
                                entries.Add(new GiftBoxEntry { Id = GameConst.DivinationBaseMaterials[SysRandom.Range(0, GameConst.DivinationBaseMaterials.Length)] });
                    }
                    break;
                case "materialSame":
                    if (int.TryParse(parts[1], out int sameCount) && sameCount > 0)
                    {
                        int mat = GameConst.DivinationBaseMaterials[SysRandom.Range(0, GameConst.DivinationBaseMaterials.Length)];
                        for (int i = 0; i < sameCount; i++)
                            entries.Add(new GiftBoxEntry { Id = mat });
                    }
                    break;
                case "equip":
                    if (int.TryParse(parts[1], out int eq))
                    {
                        if (eq >= 402001 && eq <= 402008)
                        {
                            int result = PickEquipByMaterial(eq);
                            if (result > 0) entries.Add(new GiftBoxEntry { Id = result });
                        }
                        else
                        {
                            for (int i = 0; i < eq; i++)
                            {
                                int result = PickRandomEquip();
                                if (result > 0) entries.Add(new GiftBoxEntry { Id = result });
                            }
                        }
                    }
                    break;
                case "item":
                    if (int.TryParse(parts[1], out int itemId)) entries.Add(new GiftBoxEntry { Id = itemId });
                    break;
                default:
                    GameLog.Warn($"占卜奖励：未知奖励类型 type={type} reward={reward}");
                    break;
            }
        }
        return entries;
    }

    /// <summary>发放掷出的展示条目（英雄卡/道具）</summary>
    public static void GrantRevealEntries(PlayerInfo p, List<GiftBoxEntry> entries)
    {
        if (p == null || entries == null || entries.Count == 0)
            return;
        foreach (var entry in entries)
        {
            if (entry == null)
                continue;
            if (entry.IsHero)
                GrantHeroCardById(p, entry.Id, Mathf.Max(1, entry.Count), Mathf.Max(1, entry.Star));
            else if (entry.Id > 0)
                p.AddItemCard(entry.Id);
        }
        GameLog.Debug($"占卜奖励发放：玩家{p.pid} 发放{entries.Count}项");
    }

    // 奖励串：type:args+type:args（gold:5 / exp:3 / refresh:2 / life:2 / material:2 / equip:402001 / item:401009 / hero:q:c:star）
    // 用于无需展示确认的场景（周期奖励、次数奖励、AI 自动领取）：掷出后立即发放
    public static void ApplyRewardList(PlayerInfo p, string reward)
    {
        if (p == null || string.IsNullOrEmpty(reward))
            return;
        GrantRevealEntries(p, ApplyRewardWithReveal(p, reward));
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

        // 每回合免费刷新（嘀嘀街区/贸易中心等）：每回合开始时重置为本回合额度，当回合未用完不累加到下回合
        p.divination.roundRefreshCount = Mathf.Max(0, SumModifier(p, "roundRefresh"));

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

        // 条件奖励（等级到达/回合延迟）不自动发放：人类玩家需在背包点击占卜图标领取，AI/托管自动领取
        if (p.isAI || p.isTrustee)
            ClaimReadyClaims(p, -1, round);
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

        // 等级到达奖励（levelReward）不自动发放：人类玩家在背包点击占卜图标领取，AI/托管自动领取
        if (p.isAI || p.isTrustee)
            ClaimReadyClaims(p, -1);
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

    /// <summary>占卜：国家护盾提供的护盾量提升百分比（factionShieldPct）</summary>
    public static int GetFactionShieldPct(PlayerInfo p)
    {
        return SumModifier(p, "factionShieldPct");
    }

    /// <summary>占卜：国家羁绊生效时额外攻击百分比（factionShieldAtk）</summary>
    public static int GetFactionShieldAtkPct(PlayerInfo p)
    {
        return SumModifier(p, "factionShieldAtk");
    }

    /// <summary>玩家当前可用的免费刷新总次数（每回合免费刷新 + 累积免费刷新）</summary>
    public static int GetFreeRefreshCount(PlayerInfo p)
    {
        if (p == null)
            return 0;
        int roundRefresh = p.divination != null ? Mathf.Max(0, p.divination.roundRefreshCount) : 0;
        return p.freeRefreshCount + roundRefresh;
    }

    /// <summary>当前是否可以刷新商店（有免费刷新次数或金币足够）</summary>
    public static bool CanRefresh(PlayerInfo p)
    {
        if (p == null)
            return false;
        return GetFreeRefreshCount(p) > 0 || p.gold >= GetRefreshCost(p);
    }

    /// <summary>支付一次商店刷新：优先消耗本回合免费刷新（过期不累加），再消耗累积免费刷新，否则扣金币</summary>
    public static bool TryPayRefresh(PlayerInfo p)
    {
        if (p == null)
            return false;
        if (p.divination != null && p.divination.roundRefreshCount > 0)
        {
            p.divination.roundRefreshCount--;
            return true;
        }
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

    /// <summary>战斗开始：给所有参战英雄/己方士兵施加占卜的战斗类加成（WorldManager.BattleBegin 调用）</summary>
    public static void ApplyBattleModifiers(List<Chess> chessList)
    {
        if (chessList == null || GameManager.Instance == null)
            return;
        foreach (var unit in chessList)
        {
            if (unit == null || unit.isDummy || unit.hp <= 0)
                continue;
            bool isHero = unit.isHero;
            bool isSoldier = !isHero && ConfigManager.IsSoldierUnit(unit.soldierId);
            if (!isHero && !isSoldier)
                continue;
            var p = unit.GetPlayerInfo();
            EnsureState(p);
            if (p == null || p.isEliminated || p.divination == null)
                continue;
            if (isHero)
                ApplyBattleForUnit(p, unit);
            else
                ApplyBattleForSoldier(p, unit);
        }
    }

    // 士兵战斗类加成：soldierAttr 复用 ApplyAttrStr 的 atkPct/hpPct 等属性语法，只作用于己方真实士兵（步兵/弓兵及精锐）
    private static void ApplyBattleForSoldier(PlayerInfo p, Chess unit)
    {
        bool hasAny = false;
        for (int i = 0; i < p.divination.chosenIds.Length; i++)
        {
            int id = p.divination.chosenIds[i];
            if (id <= 0 || !DivinationConfig.HasConfig(id))
                continue;
            ForEachEffectToken(DivinationConfig.GetConfig(id).Effect, (k, v) =>
            {
                if (k == "soldierAttr")
                {
                    ApplyAttrStr(unit, v, 1f);
                    hasAny = true;
                }
            });
        }
        if (hasAny)
            GameLog.Debug($"[BattleInit] 占卜士兵加成已施加：玩家{p.pid} 兵种{unit.soldierId}");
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
