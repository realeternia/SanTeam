// ============================================================
// 选牌模拟器 · Harness —— StudentManager 无头替身
// 学生账号积分（胜点/PvP 战绩）依赖平台存档，模拟器不需要，全部空实现。
// 方法签名与游戏源码保持一致，供零修改链接的 PlayerInfo 代码调用。
// ============================================================
public static class StudentManager
{
    /// <summary>胜利加分：模拟器不落盘，返回 0</summary>
    public static int AwardWinPoint(int playerId)
    {
        return 0;
    }

    /// <summary>PvP 失败记录：空实现</summary>
    public static void AwardPvpLose(int playerId)
    {
    }

    /// <summary>PvP 战绩记录：空实现</summary>
    public static void RecordPvpScore(int playerId, int fightMark, int mark, int gold)
    {
    }

    /// <summary>学生英雄养成加成：模拟器不接账号养成，空实现</summary>
    public static void ApplyHeroBonuses(PlayerInfo player, int heroId, AttrInfo attr)
    {
    }
}
