using System.Collections.Generic;

/// <summary>
/// 职业优先流：LikeJob 配两个职业（一近一远），先把这两个职业的英雄按配额逐品质段随机填充（兼顾远近搭配）；
/// 有空槽时先按好友收益补（往已有阵容上凑连线），最后用 kingdom 方式收尾：本国主公 + 本国英雄，仍不足则任意兜底。
/// </summary>
public class PresetStrategyJobFirst : PresetStrategyBase
{
    protected override void FillPreset()
    {
        // 1) 两个职业的英雄按配额品质段随机填充
        FillTierByJob(quota1, TierQ1);
        FillTierByJob(quota2, TierQ2);
        FillTierByJob(quota3, TierQ3);
        FillTierByJob(quota45, TierQ45);

        // 2) 职业池不够留下的空槽：按好友收益补
        FillByFriendGain();

        // 3) 最后 kingdom 收尾：本国主公 + 本国英雄，仍不足则任意兜底
        AddOwnKing();
        FillTo(targetCount, heroId => HeroScenario.GetSide(heroId) == OwnSide);
        FillRemainingRandom();
    }

    // 单段配额：只从 LikeJob 命中的英雄里随机取，并兼顾远近搭配
    private void FillTierByJob(int quota, int tier)
    {
        if (quota <= 0)
            return;

        var jobCandidates = new List<int>();
        foreach (int heroId in GetTierCandidates(tier))
        {
            if (LikeJobHit(heroId))
                jobCandidates.Add(heroId);
        }

        for (int i = 0; i < quota && jobCandidates.Count > 0; i++)
        {
            int heroId = PickByBalance(jobCandidates);
            preset.Add(heroId);
            jobCandidates.Remove(heroId);
        }
    }

    // 空槽按好友收益补：每次取当前最能凑出好友连线的候选，没有收益就停（交给 kingdom 收尾）
    private void FillByFriendGain()
    {
        while (preset.Count < targetCount)
        {
            var candidates = GetAllCandidates();
            if (candidates.Count == 0)
                return;

            float gain;
            int heroId = PickBestByBenefit(candidates, false, true, false, false, out gain);
            // PickBestByBenefit 含 0~0.01 的同分微抖，收益低于该阈值即视为没有好友收益
            if (heroId == 0 || gain <= 0.02f)
                return;
            preset.Add(heroId);
        }
    }
}
