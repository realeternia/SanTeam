using System.Collections.Generic;

/// <summary>
/// 高品质流：按 FixCardQuota 从高品质段往低品质段填充——Q4/Q5、Q3 段纯随机（兼顾近战/远程搭配），
/// Q2/Q1 段结合 LikeForce / LikeFriend 与当前积累的职业/国家/好友进度择优补充。
/// 与 flex 的区别：先填满高品质段且高段不看 Like（随机+远近搭配），Like 只在低品质段起作用。
/// </summary>
public class PresetStrategyHighQuality : PresetStrategyBase
{
    protected override void FillPreset()
    {
        // 高品质段先填：Q4/Q5 → Q3，纯随机但兼顾远近搭配
        FillTierByBalance(quota45, TierQ45);
        FillTierByBalance(quota3, TierQ3);

        // 低品质段：Q2 → Q1 结合 Like 与当前阵容积累状态补充
        FillLowTierByLike(quota2, TierQ2);
        FillLowTierByLike(quota1, TierQ1);

        FillRemainingRandom();
    }

    private void FillTierByBalance(int quota, int tier)
    {
        if (quota <= 0)
            return;

        var candidates = GetTierCandidates(tier);
        for (int i = 0; i < quota && candidates.Count > 0; i++)
        {
            int heroId = PickByBalance(candidates);
            preset.Add(heroId);
            candidates.Remove(heroId);
        }
    }

    // 低品质段：先找命中 Like 国家/好友的候选，再在其中按职业/好友/国家/远近的当前收益择优；无命中则该段内择优
    private void FillLowTierByLike(int quota, int tier)
    {
        if (quota <= 0)
            return;

        var candidates = GetTierCandidates(tier);
        for (int i = 0; i < quota && candidates.Count > 0; i++)
        {
            var likeMatches = new List<int>();
            foreach (int candidateId in candidates)
            {
                if (LikeForceHit(candidateId) || LikeFriendHit(candidateId))
                    likeMatches.Add(candidateId);
            }

            var source = likeMatches.Count > 0 ? likeMatches : candidates;
            float gain;
            int pickId = PickBestByBenefit(source, true, true, true, true, out gain);
            if (pickId == 0)
                return;

            preset.Add(pickId);
            candidates.Remove(pickId);
        }
    }
}
