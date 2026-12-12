/// <summary>
/// 灵活流：只按自己的 Like（职业/势力/好友组）随机取人，配额段内 Like 不足时用同段任意英雄补齐。
/// </summary>
public class PresetStrategyFlex : PresetStrategyBase
{
    protected override void FillPreset()
    {
        FillTiersByQuota(IsLikeHero);
    }
}
