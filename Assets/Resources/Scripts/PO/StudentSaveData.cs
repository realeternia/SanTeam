using System;
using System.Collections.Generic;

/// <summary>场外系统·单个天赋节点的已解锁状态（科技树节点Id + 当前等级）</summary>
[System.Serializable]
public class StudentTalentState
{
    public int Id;
    public int Level;

    public StudentTalentState() { }

    public StudentTalentState(int id, int level)
    {
        Id = id;
        Level = level;
    }
}

/// <summary>场外系统·单局结算记录（名次 + 时间），用于场外首页的“最近战绩”</summary>
[System.Serializable]
public class StudentRunRecord
{
    public int Rank;
    public string Date;
}

/// <summary>
/// 场外系统·全局账号存档（独立于单局存档，跨战局永久保留）。
/// 科技点由对局结算与每日答题产出；科技树节点点亮后永久生效。
/// </summary>
[System.Serializable]
public class StudentSaveData
{
    /// <summary>当前可用科技点</summary>
    public int TechPoints;
    /// <summary>累计获得的科技点（用于统计/科技等级）</summary>
    public int TotalTechPointsEarned;
    /// <summary>已点亮的天赋节点（Id + 等级）</summary>
    public List<StudentTalentState> Talents = new List<StudentTalentState>();
    /// <summary>每日答题最近一次作答日期（yyyyMMdd；空=未作答）</summary>
    public string LastQuizDate = "";
    /// <summary>最近战绩（最新在前，最多保留 RecentRunLimit 条）</summary>
    public List<StudentRunRecord> RecentRuns = new List<StudentRunRecord>();

    public StudentTalentState Find(int id)
    {
        if (Talents == null)
            return null;
        for (int i = 0; i < Talents.Count; i++)
        {
            if (Talents[i] != null && Talents[i].Id == id)
                return Talents[i];
        }
        return null;
    }
}
