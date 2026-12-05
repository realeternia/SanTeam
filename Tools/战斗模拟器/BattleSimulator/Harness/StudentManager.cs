// ============================================================
// 战斗模拟器 · Harness —— StudentManager 无头替身
// 场外科技天赋只影响玩家属性，战斗模拟器不需要其数值，仅保留编译所需的接口。
// ============================================================
using CommonConfig;

public static class StudentManager
{
    public static void ApplyHeroBonuses(PlayerInfo player, int heroId, AttrInfo attr) { }

    public static void ApplySoldierBonuses(PlayerInfo player, Chess unit) { }
}
