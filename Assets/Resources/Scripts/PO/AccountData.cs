using System;
using System.Collections.Generic;

/// <summary>场外系统·单局结算记录（名次 + 时间），用于场外首页的“最近战绩”</summary>
[System.Serializable]
public class StudentRunRecord
{
    /// <summary>本局名次</summary>
    public int Rank;
    /// <summary>结算时间（MM-dd HH:mm）</summary>
    public string Date;
}

/// <summary>
/// 账号维度存档数据：每个存档玩家（PlayerConfig.SavePlayerId）一份，独立于单局存档、跨战局永久保留。
/// 科技点由对局结算、每日答题与小游戏产出；科技树节点点亮后永久生效。
/// </summary>
[System.Serializable]
public class AccountData
{
    /// <summary>归属存档玩家 Id（PlayerConfig.SavePlayerId）</summary>
    public int PlayerId;
    /// <summary>当前可用科技点</summary>
    public int TechPoints;
    /// <summary>累计获得的科技点（用于统计/科技等级）</summary>
    public int TotalTechPointsEarned;
    /// <summary>已学会的天赋节点 Id（出现即视为已学会）</summary>
    public List<int> Talents = new List<int>();
    /// <summary>每日答题最近一次作答日期（yyyyMMdd；空=未作答）</summary>
    public string LastQuizDate = "";
    /// <summary>每日答题进行中：当日抽到的题目 Id（按作答顺序；空=无进行中的答题）</summary>
    public List<int> QuizQuestionIds = new List<int>();
    /// <summary>每日答题进行中：已作答题数（再次进入从该索引对应的下一题继续）</summary>
    public int QuizAnsweredCount;
    /// <summary>每日答题进行中：已答对题数</summary>
    public int QuizCorrectCount;
    /// <summary>每日答题进行中的日期（yyyyMMdd；与今天不一致时进度作废）</summary>
    public string QuizProgressDate = "";
    /// <summary>最近战绩（最新在前，最多保留 RecentRunLimit 条）</summary>
    public List<StudentRunRecord> RecentRuns = new List<StudentRunRecord>();
    /// <summary>已首次完成的七巧板题目 Id（首通发科技点，重复完成不再发）</summary>
    public List<int> TangramCleared = new List<int>();
    /// <summary>已首次通关的华容道关卡 Id（首通发科技点，重复通关不再发）</summary>
    public List<int> HuarongCleared = new List<int>();
    /// <summary>PvP 累计胜利场次</summary>
    public int PvpWinCount;
    /// <summary>PvP 累计失败场次</summary>
    public int PvpLoseCount;
    /// <summary>最近一局的对战战力分数</summary>
    public int LastFightMark;
    /// <summary>最近一局的综合分数</summary>
    public int LastMark;
    /// <summary>最近一局结束时的金币</summary>
    public int LastGold;

    /// <summary>指定天赋节点是否已学会</summary>
    public bool HasTalent(int id)
    {
        return Talents != null && Talents.Contains(id);
    }
}
