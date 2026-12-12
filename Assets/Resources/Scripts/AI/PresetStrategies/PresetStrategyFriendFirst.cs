using System;
using System.Collections.Generic;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 好友连线流：先从 LikeFriend 里挑一个"按当前配额各品质段能进名单成员最多"的好友组作为目标，
/// 再按 FixCardQuota 逐品质段优先取该组成员；段内名额没填满时用当前剧本的 LikeJob / LikeForce 补，
/// 仍不足则同段任意补齐。这样好友档位尽量高，名单品质分布也与配额保持一致。
/// </summary>
public class PresetStrategyFriendFirst : PresetStrategyBase
{
    protected override void FillPreset()
    {
        int groupId = PickTargetFriendGroup();
        Func<int, bool> groupFilter = null;
        if (groupId > 0)
        {
            groupFilter = heroId => IsFriendGroupMember(heroId, groupId);
        }
        else
        {
            GameLog.Warn($"预设策略{GetType().Name}: 玩家{cfg.Id} 没有可用 LikeFriend，退化为 Like + 同段随机");
        }

        FillTierByQuota(quota1, TierQ1, groupFilter, IsLikeJobOrForce);
        FillTierByQuota(quota2, TierQ2, groupFilter, IsLikeJobOrForce);
        FillTierByQuota(quota3, TierQ3, groupFilter, IsLikeJobOrForce);
        FillTierByQuota(quota45, TierQ45, groupFilter, IsLikeJobOrForce);
    }

    // 在 LikeFriend 中挑目标组：按"各品质段可入选成员数 vs 配额"算出能进名单的成员数，取最大者（同分随机），
    // 避免随机到当前剧本/配额下凑不出羁绊的组，同时不破坏配额的品质分布
    private int PickTargetFriendGroup()
    {
        if (cfg.LikeFriend == null)
            return 0;

        int bestScore = -1;
        var bestGroups = new List<int>();
        var allGroups = new List<int>();
        foreach (int groupId in cfg.LikeFriend)
        {
            if (!HeroFriendConfig.HasConfig(groupId))
                continue;
            allGroups.Add(groupId);

            int score = GetFillableMemberCount(groupId);
            if (score > bestScore)
            {
                bestScore = score;
                bestGroups.Clear();
                bestGroups.Add(groupId);
            }
            else if (score == bestScore)
            {
                bestGroups.Add(groupId);
            }
        }

        // 至少能进 2 人（好友 Lv1）才优先；否则退回全部候选随机
        var source = bestScore >= 2 ? bestGroups : allGroups;
        return source.Count > 0 ? source[SysRandom.Range(0, source.Count)] : 0;
    }

    // 该组在本局商店池里、按配额各品质段最多能进名单的成员数
    private int GetFillableMemberCount(int groupId)
    {
        int q1 = 0;
        int q2 = 0;
        int q3 = 0;
        int q45 = 0;
        foreach (int heroId in pool)
        {
            if (!IsFriendGroupMember(heroId, groupId))
                continue;
            switch (GetTierOf(heroId))
            {
                case TierQ1:
                    q1++;
                    break;
                case TierQ2:
                    q2++;
                    break;
                case TierQ3:
                    q3++;
                    break;
                default:
                    q45++;
                    break;
            }
        }
        return Mathf.Min(q1, quota1) + Mathf.Min(q2, quota2) + Mathf.Min(q3, quota3) + Mathf.Min(q45, quota45);
    }
}
