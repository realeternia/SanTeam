using UnityEngine;

/// <summary>
/// 主公流（kingdomfirst）：先把本国主公（LikeForce 第一条势力的"王"）放进名单，再随机本国英雄补到"预设数-2"，
/// 最后两个位分别按职业链/好友线收益择优（取当前收益更高的一路）。
/// </summary>
public class PresetStrategyKingdomFirst : PresetStrategyBase
{
    protected override void FillPreset()
    {
        AddOwnKing();

        // 本国英雄随机补到 预设数-2，最后两人留给职业/好友收益择优
        FillTo(targetCount - 2, heroId => HeroScenario.GetSide(heroId) == OwnSide);
        FillBenefitTail(Mathf.Clamp(targetCount - preset.Count, 0, 2));

        // 本国英雄池不足时兜底，避免名单明显偏少
        FillRemainingRandom();
    }
}
