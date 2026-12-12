using System;
using System.Collections.Generic;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 预设阵容生成策略基类：一种打法一个子类（flex/highquality/friendfirst/kingdomfirst/jobfirst），
/// 由 PresetStrategyFactory 按 PlayerConfig.Strategy 分发；只决定开局预设名单的取向，
/// 运行时的买卡/刷新/上阵仍走 PlayerAI 的统一默认口径。
/// 名单张数按 FixCardQuota 四位配额解析：千位=Q1、百位=Q2、十位=Q3、个位=Q4/Q5。
/// </summary>
public abstract class PresetStrategyBase
{
    /// <summary>品质分段：Q1</summary>
    protected const int TierQ1 = 1;
    /// <summary>品质分段：Q2</summary>
    protected const int TierQ2 = 2;
    /// <summary>品质分段：Q3</summary>
    protected const int TierQ3 = 3;
    /// <summary>品质分段：Q4/Q5 合并</summary>
    protected const int TierQ45 = 4;

    protected PlayerConfig cfg;
    /// <summary>预设名单目标总张数（四位配额相加）</summary>
    protected int targetCount;
    protected int quota1;
    protected int quota2;
    protected int quota3;
    protected int quota45;

    /// <summary>已生成的预设名单</summary>
    protected readonly List<int> preset = new List<int>();

    /// <summary>候选英雄：当前剧本可用 + 本局商店真实会出，且不含主公（主公由 kingdomfirst/jobfirst 按本国单独取）</summary>
    protected readonly List<int> pool = new List<int>();

    /// <summary>按配置生成预设名单（每次调用独立实例，互不共享状态）</summary>
    public List<int> Build(PlayerConfig playerConfig)
    {
        cfg = playerConfig;
        preset.Clear();
        pool.Clear();
        targetCount = quota1 = quota2 = quota3 = quota45 = 0;

        var result = new List<int>();
        if (cfg == null || cfg.FixCardQuota <= 0)
            return result;

        quota1 = (cfg.FixCardQuota / 1000) % 10;
        quota2 = (cfg.FixCardQuota / 100) % 10;
        quota3 = (cfg.FixCardQuota / 10) % 10;
        quota45 = cfg.FixCardQuota % 10;
        targetCount = quota1 + quota2 + quota3 + quota45;
        if (targetCount <= 0)
        {
            GameLog.Warn($"预设策略{GetType().Name}: 玩家{cfg.Id} 配额码{cfg.FixCardQuota}解析为0张，跳过生成");
            return result;
        }

        BuildPool();
        FillPreset();
        result.AddRange(preset);
        return result;
    }

    /// <summary>各策略的名单填充流程（子类实现）</summary>
    protected abstract void FillPreset();

    // 候选池：只取当前剧本可用、且商店真实会出的英雄；商店池为空（如 Editor 未初始化）时退回剧本可用英雄
    private void BuildPool()
    {
        var shopPool = new HashSet<int>(HeroSelectionTool.GetHeroPoolCache());
        if (shopPool.Count == 0)
        {
            foreach (int heroId in HeroScenario.GetHeroIds())
                shopPool.Add(heroId);
        }

        foreach (int heroId in shopPool)
        {
            if (!HeroScenario.IsAvailable(heroId) || ConfigManager.IsKingHero(heroId))
                continue;
            if (!HeroConfig.HasConfig(heroId))
                continue;
            pool.Add(heroId);
        }
        // 排序保证同随机序列下结果稳定（随机取人统一走 SysRandom）
        pool.Sort();
        if (pool.Count == 0)
            GameLog.Warn($"预设策略{GetType().Name}: 玩家{cfg.Id} 候选池为空（商店池{shopPool.Count}张），预设名单将为0张");
    }

    // ---- 候选筛选 ----

    protected bool IsTier(int heroId, int tier)
    {
        int quality = HeroScenario.GetQuality(heroId);
        switch (tier)
        {
            case TierQ1:
                return quality <= 1;
            case TierQ2:
                return quality == 2;
            case TierQ3:
                return quality == 3;
            default:
                return quality >= 4;
        }
    }

    protected List<int> GetTierCandidates(int tier)
    {
        var list = new List<int>();
        foreach (int heroId in pool)
        {
            if (!preset.Contains(heroId) && IsTier(heroId, tier))
                list.Add(heroId);
        }
        return list;
    }

    protected List<int> GetQualityCandidates(int quality)
    {
        var list = new List<int>();
        foreach (int heroId in pool)
        {
            if (!preset.Contains(heroId) && HeroScenario.GetQuality(heroId) == quality)
                list.Add(heroId);
        }
        return list;
    }

    protected List<int> GetAllCandidates()
    {
        var list = new List<int>();
        foreach (int heroId in pool)
        {
            if (!preset.Contains(heroId))
                list.Add(heroId);
        }
        return list;
    }

    // ---- 填充工具 ----

    /// <summary>从候选中随机取 count 张加入名单（filter 非空时只取满足条件的），返回实际加入张数</summary>
    protected int AddRandom(List<int> candidates, int count, Func<int, bool> filter = null)
    {
        if (count <= 0 || candidates == null || candidates.Count == 0)
            return 0;

        var remain = new List<int>();
        foreach (int heroId in candidates)
        {
            if (preset.Contains(heroId))
                continue;
            if (filter != null && !filter(heroId))
                continue;
            remain.Add(heroId);
        }

        int added = 0;
        while (count > 0 && remain.Count > 0)
        {
            int index = SysRandom.Range(0, remain.Count);
            preset.Add(remain[index]);
            remain[index] = remain[remain.Count - 1];
            remain.RemoveAt(remain.Count - 1);
            count--;
            added++;
        }
        return added;
    }

    /// <summary>按四段配额依次填充（段内先按 likeFilter 随机，空位再同段任意随机）</summary>
    protected void FillTiersByQuota(Func<int, bool> likeFilter)
    {
        FillTierByQuota(quota1, TierQ1, likeFilter);
        FillTierByQuota(quota2, TierQ2, likeFilter);
        FillTierByQuota(quota3, TierQ3, likeFilter);
        FillTierByQuota(quota45, TierQ45, likeFilter);
    }

    /// <summary>
    /// 单段配额填充：先用 likeFilter 随机取，空位再用 extraFilter 补，仍不足则同段任意补齐。
    /// 不跨品质段补足（与配额语义一致，池子不足时该段少取）。
    /// </summary>
    protected void FillTierByQuota(int quota, int tier, Func<int, bool> likeFilter, Func<int, bool> extraFilter = null)
    {
        if (quota <= 0)
            return;

        var candidates = GetTierCandidates(tier);
        int added = 0;
        if (likeFilter != null)
            added = AddRandom(candidates, quota, likeFilter);
        if (added < quota && extraFilter != null)
            added += AddRandom(candidates, quota - added, extraFilter);
        if (added < quota)
            AddRandom(candidates, quota - added);
    }

    /// <summary>英雄所属品质段（Q1/Q2/Q3/Q4Q5）</summary>
    protected int GetTierOf(int heroId)
    {
        int quality = HeroScenario.GetQuality(heroId);
        if (quality <= 1)
            return TierQ1;
        if (quality == 2)
            return TierQ2;
        if (quality == 3)
            return TierQ3;
        return TierQ45;
    }

    /// <summary>指定品质段的配额张数</summary>
    protected int GetTierQuota(int tier)
    {
        switch (tier)
        {
            case TierQ1:
                return quota1;
            case TierQ2:
                return quota2;
            case TierQ3:
                return quota3;
            default:
                return quota45;
        }
    }

    /// <summary>
    /// 随机取一张，并兼顾近战/远程搭配：人数差≥2 时按 AIConst.BalancePreferRate 概率优先补少的一类
    /// </summary>
    protected int PickByBalance(List<int> candidates)
    {
        int melee = CountMelee();
        int ranged = preset.Count - melee;
        if (Mathf.Abs(melee - ranged) >= 2 && SysRandom.Value < AIConst.BalancePreferRate)
        {
            bool wantMelee = melee < ranged;
            var preferred = new List<int>();
            foreach (int heroId in candidates)
            {
                var heroCfg = HeroConfig.GetConfig(heroId);
                if (heroCfg != null && HeroSelectionTool.IsMeleeHero(heroCfg) == wantMelee)
                    preferred.Add(heroId);
            }
            if (preferred.Count > 0)
                return preferred[SysRandom.Range(0, preferred.Count)];
        }
        return candidates[SysRandom.Range(0, candidates.Count)];
    }

    /// <summary>随机补到 target 张（filter 非空时只在满足条件的英雄里取），返回实际补入张数</summary>
    protected int FillTo(int target, Func<int, bool> filter)
    {
        int need = target - preset.Count;
        if (need <= 0)
            return 0;
        return AddRandom(GetAllCandidates(), need, filter);
    }

    /// <summary>候选不够时用剩余候选随机补齐到目标总张数</summary>
    protected void FillRemainingRandom()
    {
        int need = targetCount - preset.Count;
        if (need > 0)
            AddRandom(GetAllCandidates(), need);
    }

    /// <summary>本国势力Id（LikeForce 第一条），未配置返回0</summary>
    protected int OwnSide
    {
        get { return cfg != null && cfg.LikeForce != null && cfg.LikeForce.Length > 0 ? cfg.LikeForce[0] : 0; }
    }

    /// <summary>把本国主公直接放进名单（主公不在候选池内，由 kingdomfirst/jobfirst 单独取；名单已满则不加）</summary>
    protected void AddOwnKing()
    {
        if (preset.Count >= targetCount)
            return;

        int side = OwnSide;
        if (side <= 0)
            return;

        int kingId = ConfigManager.GetKingHeroId(side);
        if (kingId <= 0)
        {
            GameLog.Warn($"预设策略{GetType().Name}: 玩家{cfg.Id} 本国势力{side}没有可用主公，跳过主公入名单");
            return;
        }
        if (!preset.Contains(kingId))
            preset.Add(kingId);
    }

    /// <summary>
    /// 尾部补位：每个空位分别算"职业优先"和"好友优先"的最优人选与收益，取当前收益更高的一路加入名单
    /// </summary>
    protected void FillBenefitTail(int count)
    {
        for (int i = 0; i < count && preset.Count < targetCount; i++)
        {
            var candidates = GetAllCandidates();
            if (candidates.Count == 0)
                return;

            float jobGain;
            float friendGain;
            int jobPick = PickBestByBenefit(candidates, true, false, false, false, out jobGain);
            int friendPick = PickBestByBenefit(candidates, false, true, false, false, out friendGain);
            int pick = friendGain > jobGain ? friendPick : jobPick;
            if (pick == 0)
                return;
            preset.Add(pick);
        }
    }

    /// <summary>按指定收益项给候选打分，取当前收益最高的一张（同分微抖随机）；无候选返回0</summary>
    protected int PickBestByBenefit(List<int> candidates, bool useJob, bool useFriend, bool useSide, bool useBalance, out float bestGain)
    {
        bestGain = 0f;
        int bestHero = 0;
        foreach (int heroId in candidates)
        {
            if (preset.Contains(heroId))
                continue;

            float gain = 0f;
            if (useJob)
                gain += GetJobGain(heroId);
            if (useFriend)
                gain += GetFriendGain(heroId);
            if (useSide)
                gain += 0.5f * GetSideGain(heroId);
            if (useBalance)
                gain += 0.3f * GetBalanceGain(heroId);
            gain += SysRandom.Range(0f, 0.01f); // 同分微抖，避免固定顺序

            if (bestHero == 0 || gain > bestGain)
            {
                bestHero = heroId;
                bestGain = gain;
            }
        }
        return bestHero;
    }

    // ---- Like 判定 ----

    /// <summary>候选是否命中任一 Like（职业/势力/好友组）</summary>
    protected bool IsLikeHero(int heroId)
    {
        return LikeJobHit(heroId) || LikeForceHit(heroId) || LikeFriendHit(heroId);
    }

    /// <summary>候选是否命中 LikeJob（英雄职业缩写映射回 JobConfig.Id 后比对）</summary>
    protected bool LikeJobHit(int heroId)
    {
        if (cfg.LikeJob == null || cfg.LikeJob.Length == 0)
            return false;
        var heroCfg = HeroConfig.GetConfig(heroId);
        if (heroCfg == null)
            return false;
        foreach (var jobCfg in JobConfig.ConfigList)
        {
            if (jobCfg.NameS == heroCfg.Job)
                return Array.IndexOf(cfg.LikeJob, jobCfg.Id) >= 0;
        }
        return false;
    }

    /// <summary>候选是否命中 LikeForce</summary>
    protected bool LikeForceHit(int heroId)
    {
        if (cfg.LikeForce == null || cfg.LikeForce.Length == 0)
            return false;
        return Array.IndexOf(cfg.LikeForce, HeroScenario.GetSide(heroId)) >= 0;
    }

    /// <summary>候选是否命中 LikeFriend</summary>
    protected bool LikeFriendHit(int heroId)
    {
        if (cfg.LikeFriend == null || cfg.LikeFriend.Length == 0)
            return false;
        var relIds = ConfigManager.GetHeroFriendInfo(heroId);
        if (relIds == null)
            return false;
        foreach (int relId in relIds)
        {
            if (Array.IndexOf(cfg.LikeFriend, relId) >= 0)
                return true;
        }
        return false;
    }

    /// <summary>同时命中 LikeJob 或 LikeForce（friendfirst 的空位补充口径）</summary>
    protected bool IsLikeJobOrForce(int heroId)
    {
        return LikeJobHit(heroId) || LikeForceHit(heroId);
    }

    /// <summary>候选是否属于指定好友组</summary>
    protected bool IsFriendGroupMember(int heroId, int groupId)
    {
        var relIds = ConfigManager.GetHeroFriendInfo(heroId);
        return relIds != null && relIds.Contains(groupId);
    }

    // ---- 收益评估（口径与 PlayerAI 选卡评分一致） ----

    protected int CountSide(int side)
    {
        int count = 0;
        foreach (int heroId in preset)
        {
            if (HeroScenario.GetSide(heroId) == side)
                count++;
        }
        return count;
    }

    protected int CountJob(string job)
    {
        int count = 0;
        foreach (int heroId in preset)
        {
            var heroCfg = HeroConfig.GetConfig(heroId);
            if (heroCfg != null && heroCfg.Job == job)
                count++;
        }
        return count;
    }

    protected int CountMelee()
    {
        int count = 0;
        foreach (int heroId in preset)
        {
            var heroCfg = HeroConfig.GetConfig(heroId);
            if (heroCfg != null && HeroSelectionTool.IsMeleeHero(heroCfg))
                count++;
        }
        return count;
    }

    /// <summary>国家收益：按同阵营护盾档位(2/3/4/5/6人→Lv1~5)推进程度计，主公同阵营额外加成</summary>
    protected float GetSideGain(int heroId)
    {
        int side = HeroScenario.GetSide(heroId);
        var forceCfg = ConfigManager.GetForceConfig(side);
        if (forceCfg == null || !forceCfg.JoinFactionShield)
            return 0f;

        int count = CountSide(side);
        int curLv = GetTierLevel(count, CombatConst.FactionShieldCounts);
        int newLv = GetTierLevel(count + 1, CombatConst.FactionShieldCounts);

        float gain;
        if (newLv > curLv)
        {
            gain = 1f + 0.25f * (newLv - 1);
        }
        else
        {
            int nextNeed = 0;
            foreach (int threshold in CombatConst.FactionShieldCounts)
            {
                if (threshold > count)
                {
                    nextNeed = threshold;
                    break;
                }
            }
            gain = nextNeed > 0 ? (float)count / nextNeed * 0.4f : 0f;
        }

        if (ConfigManager.IsKingHero(heroId) && count >= 1)
            gain += 0.6f;
        return gain;
    }

    /// <summary>职业连锁收益：同职业 1/2/3/4/5 人对应 Lv1~5（等级即人数，封顶5）</summary>
    protected float GetJobGain(int heroId)
    {
        var heroCfg = HeroConfig.GetConfig(heroId);
        if (heroCfg == null || string.IsNullOrEmpty(heroCfg.Job))
            return 0f;
        int count = CountJob(heroCfg.Job);
        if (count >= 5)
            return 0f;
        return 0.3f * (count + 1);
    }

    /// <summary>好友收益：连线档位(2~6人→Lv1~5) + 特殊连锁组进度 + 每回合金币组</summary>
    protected float GetFriendGain(int heroId)
    {
        float gain = 0f;

        int friendCount = 0;
        foreach (int otherId in preset)
        {
            if (otherId != heroId && ConfigManager.GetFriendLevel(heroId, otherId) > 0)
                friendCount++;
        }
        if (friendCount >= AIConst.FriendLineCounts[0])
        {
            int lv = GetTierLevel(friendCount, AIConst.FriendLineCounts);
            gain += 0.8f + 0.25f * (lv - 1);
        }
        else if (friendCount == 1)
        {
            gain += AIConst.FriendGainOneShort;
        }

        var relIds = ConfigManager.GetHeroFriendInfo(heroId);
        if (relIds != null)
        {
            foreach (int relId in relIds)
            {
                var relCfg = HeroFriendConfig.GetConfig(relId);
                if (relCfg == null || relCfg.Heros == null)
                    continue;

                int present = 0;
                foreach (int memberId in relCfg.Heros)
                {
                    if (memberId != heroId && preset.Contains(memberId))
                        present++;
                }
                if (present <= 0)
                    continue;

                if (relCfg.SkillId == GameConst.FriendGoldSkillSname)
                    gain += 0.25f;
                else if (!string.IsNullOrEmpty(relCfg.SkillId))
                    gain += 0.5f + 0.2f * Mathf.Min(present, 3);
                else
                    gain += 0.3f;
            }
        }
        return gain;
    }

    /// <summary>远近搭配收益：缺哪类补哪类（-1~1）</summary>
    protected float GetBalanceGain(int heroId)
    {
        if (preset.Count < 3)
            return 0f;
        var heroCfg = HeroConfig.GetConfig(heroId);
        if (heroCfg == null)
            return 0f;
        int melee = CountMelee();
        int ranged = preset.Count - melee;
        float advantage = HeroSelectionTool.IsMeleeHero(heroCfg) ? (ranged - melee) : (melee - ranged);
        return Mathf.Clamp(advantage, -3f, 3f) / 3f;
    }

    /// <summary>通用档位：count 达到 thresholds 第 i 档 → 返回 i+1，未达标返回0（thresholds 需递增）</summary>
    protected static int GetTierLevel(int count, int[] thresholds)
    {
        int lv = 0;
        for (int i = 0; i < thresholds.Length; i++)
        {
            if (count >= thresholds[i])
                lv = i + 1;
        }
        return lv;
    }
}
