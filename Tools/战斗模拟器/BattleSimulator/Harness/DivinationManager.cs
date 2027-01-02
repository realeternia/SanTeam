// ============================================================
// 战斗模拟器 · Harness —— DivinationManager 无头替身
// 模拟器不结算占卜（强化符文），战斗侧仅国家护盾技能读取两个加成百分比，固定返回 0。
// ============================================================
public static class DivinationManager
{
    /// <summary>占卜「龙脉」：国家护盾提供的护盾量提升百分比（模拟器不结算，返回 0）</summary>
    public static int GetFactionShieldPct(PlayerInfo player)
    {
        return 0;
    }

    /// <summary>占卜「龙威」：国家羁绊生效英雄的额外攻击百分比（模拟器不结算，返回 0）</summary>
    public static int GetFactionShieldAtkPct(PlayerInfo player)
    {
        return 0;
    }
}
