using System;
using System.Collections.Generic;
using System.IO;
using CommonConfig;
using UnityEngine;

/// <summary>阵容里的单名武将：武将Id + 卡等级 + 携带装备</summary>
[Serializable]
public class RunLineupHero
{
    /// <summary>武将Id（HeroConfig.Id）</summary>
    public int heroId;
    /// <summary>卡等级（1~5，对应星级）</summary>
    public int level;
    /// <summary>该武将携带的装备道具Id（ItemConfig.Id，按装备顺序；无装备时为空列表）</summary>
    public List<int> itemIds = new List<int>();
}

/// <summary>前三名中的一名玩家及其阵容</summary>
[Serializable]
public class RunLineupEntry
{
    /// <summary>最终名次（1~3）</summary>
    public int rank;
    /// <summary>席位号（本局内的玩家槽位）</summary>
    public int pid;
    /// <summary>玩家配置Id（PlayerConfig.Id）</summary>
    public int playerId;
    /// <summary>玩家名</summary>
    public string playerName;
    /// <summary>记录时的生命值</summary>
    public int mark;
    /// <summary>上阵武将（按布阵格顺序）</summary>
    public List<RunLineupHero> heroes = new List<RunLineupHero>();
}

/// <summary>一局结束时的阵容记录（设备维度，与账号无关）</summary>
[Serializable]
public class RunLineupRecord
{
    /// <summary>记录时间（yyyy-MM-dd HH:mm:ss）</summary>
    public string recordTime;
    /// <summary>本局人类玩家的存档玩家Id（仅作来源标记，文件本身不按账号拆分）</summary>
    public int humanPlayerId;
    /// <summary>人类玩家本局名次</summary>
    public int humanRank;
    /// <summary>剧本Id</summary>
    public int scenarioId;
    /// <summary>结束时的回合数</summary>
    public int year;
    /// <summary>前三名阵容</summary>
    public List<RunLineupEntry> top3 = new List<RunLineupEntry>();
}

/// <summary>设备维度的对局阵容归档文件内容</summary>
[Serializable]
public class RunLineupArchive
{
    /// <summary>历史对局记录（按写入时间升序）</summary>
    public List<RunLineupRecord> records = new List<RunLineupRecord>();
}

/// <summary>
/// 设备维度阵容记录：与账号无关，同一台设备上的所有对局共用一份文件
/// （persistentDataPath/run_lineup_archive.json），每局结束时追加一条“时间 + 前三阵容”。
/// 全文件最多保留 100 条阵容数据；超出时先淘汰最久记录的第三名，再淘汰第二名，最终老记录只剩第一名。
/// </summary>
public static class RunLineupArchiveManager
{
    /// <summary>归档文件名</summary>
    public const string ArchiveFileName = "run_lineup_archive.json";
    /// <summary>最多保留的阵容条数（一条 = 某局某一名的阵容；前三名共最多 3 条/局）</summary>
    public const int MaxEntryCount = 100;
    /// <summary>每局记录的阵容名次数</summary>
    public const int TopRankCount = 3;

    /// <summary>归档文件完整路径</summary>
    public static string ArchivePath
    {
        get { return Application.persistentDataPath + "/" + ArchiveFileName; }
    }

    /// <summary>读取归档（文件不存在或损坏时返回空归档）</summary>
    public static RunLineupArchive Load()
    {
        var archive = new RunLineupArchive();
        try
        {
            if (!File.Exists(ArchivePath))
                return archive;

            string json = File.ReadAllText(ArchivePath);
            if (string.IsNullOrEmpty(json))
                return archive;

            var loaded = JsonUtility.FromJson<RunLineupArchive>(json);
            if (loaded != null && loaded.records != null)
                archive.records = loaded.records;
        }
        catch (Exception e)
        {
            GameLog.Error("阵容记录读取失败: " + e.Message);
        }
        return archive;
    }

    /// <summary>追加一条记录并立即落盘，成功返回 true</summary>
    public static bool Append(RunLineupRecord record)
    {
        if (record == null)
        {
            GameLog.Warn("阵容记录写入失败：记录为空");
            return false;
        }

        try
        {
            var archive = Load();
            archive.records.Add(record);
            TrimToLimit(archive);

            File.WriteAllText(ArchivePath, JsonUtility.ToJson(archive, true));
            GameLog.Info(string.Format("阵容记录已写入：{0} 人类第{1}名，共{2}条阵容 → {3}",
                record.recordTime, record.humanRank, CountEntries(archive), ArchivePath));
            return true;
        }
        catch (Exception e)
        {
            GameLog.Error("阵容记录写入失败: " + e.Message);
            return false;
        }
    }

    // 超出上限时的淘汰顺序：先淘汰最久记录的“第三名”，再淘汰“第二名”，
    // 最后连“第一名”也淘汰（整条记录移除），即老记录逐级降级为只剩第一名
    private static void TrimToLimit(RunLineupArchive archive)
    {
        while (CountEntries(archive) > MaxEntryCount)
        {
            if (RemoveOldestEntryWithRank(archive, 3))
                continue;
            if (RemoveOldestEntryWithRank(archive, 2))
                continue;
            if (RemoveOldestEntryWithRank(archive, 1))
                continue;
            break;
        }
    }

    // 当前归档里的阵容总条数
    private static int CountEntries(RunLineupArchive archive)
    {
        int count = 0;
        foreach (var record in archive.records)
        {
            if (record != null && record.top3 != null)
                count += record.top3.Count;
        }
        return count;
    }

    // 从最久的记录开始，删除第一条指定名次的阵容；记录被删空时整条移除
    private static bool RemoveOldestEntryWithRank(RunLineupArchive archive, int rank)
    {
        for (int i = 0; i < archive.records.Count; i++)
        {
            var record = archive.records[i];
            if (record == null || record.top3 == null || record.top3.Count == 0)
                continue;

            int index = record.top3.FindIndex(e => e != null && e.rank == rank);
            if (index < 0)
                continue;

            record.top3.RemoveAt(index);
            if (record.top3.Count == 0)
                archive.records.RemoveAt(i);

            GameLog.Info(string.Format("阵容归档已满{0}条：淘汰最久记录（{1}）的第{2}名阵容",
                MaxEntryCount, record.recordTime, rank));
            return true;
        }
        return false;
    }

    /// <summary>取某玩家当前上阵武将（武将Id + 卡等级 + 携带装备Id），按布阵格顺序</summary>
    public static List<RunLineupHero> CollectLineup(PlayerInfo player)
    {
        var heroes = new List<RunLineupHero>();
        if (player == null || player.battleCards == null)
        {
            GameLog.Warn("阵容记录：玩家或布阵数据为空，阵容记为空白");
            return heroes;
        }

        foreach (int cardId in player.battleCards)
        {
            if (cardId <= 0 || !ConfigManager.IsHeroCard(cardId) || !HeroConfig.HasConfig(cardId))
                continue;

            int exp;
            int level = player.cards != null && player.cards.TryGetValue(cardId, out exp)
                ? HeroSelectionTool.GetCardLevel(exp, true)
                : 1;
            heroes.Add(new RunLineupHero
            {
                heroId = cardId,
                level = level,
                itemIds = player.GetItemIdsOnHero(cardId),
            });
        }
        return heroes;
    }

    /// <summary>按最终名次记录本局前三阵容（ranking[0] 为第1名，humanRank 为人类本局名次）</summary>
    public static void RecordRunFinished(List<int> ranking, int humanRank)
    {
        if (ranking == null || ranking.Count == 0)
        {
            GameLog.Warn("阵容记录跳过：最终名次为空");
            return;
        }

        var gm = GameManager.Instance;
        if (gm == null || gm.players == null)
        {
            GameLog.Warn("阵容记录跳过：GameManager 未就绪");
            return;
        }

        var record = new RunLineupRecord
        {
            recordTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            humanPlayerId = gm.currentPlayerId,
            humanRank = humanRank,
            scenarioId = gm.scenarioId,
            year = gm.year,
            top3 = new List<RunLineupEntry>(),
        };

        for (int i = 0; i < TopRankCount && i < ranking.Count; i++)
        {
            int pid = ranking[i];
            if (pid < 0 || pid >= gm.players.Length)
            {
                GameLog.Warn("阵容记录：名次" + (i + 1) + "的pid越界 " + pid + "，跳过");
                continue;
            }

            var player = gm.GetPlayer(pid);
            if (player == null)
            {
                GameLog.Warn("阵容记录：名次" + (i + 1) + "的玩家为空 pid=" + pid);
                continue;
            }

            record.top3.Add(new RunLineupEntry
            {
                rank = i + 1,
                pid = player.pid,
                playerId = player.playerId,
                playerName = player.playerConfig != null ? player.playerName : "",
                mark = player.mark,
                heroes = CollectLineup(player),
            });
        }

        Append(record);
    }
}
