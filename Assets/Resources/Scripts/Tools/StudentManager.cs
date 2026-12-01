using System;
using System.Collections.Generic;
using System.IO;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 场外系统管理器：全局账号存档（科技点 / 天赋点亮 / 每日答题 / 装备带入）。
/// 存档独立于单局存档，文件为 persistentDataPath/student_save.json，跨战局永久保留。
/// </summary>
public static class StudentManager
{
    /// <summary>全局账号存档文件名（与单局存档 game_save_N.json 分开）</summary>
    private const string SaveFileName = "student_save.json";
    /// <summary>旧存档名（Meta 时期），首次读取时自动迁移到新文件名</summary>
    private const string LegacySaveFileName = "meta_save.json";
    /// <summary>圆形属性天赋</summary>
    private const int ShapeCircle = 1;
    /// <summary>方形装备天赋</summary>
    private const int ShapeSquare = 2;
    /// <summary>作用对象：全体</summary>
    private const int TargetAll = 0;
    /// <summary>作用对象：指定职业</summary>
    private const int TargetJob = 1;
    /// <summary>每点累计投入科技点对应的科技等级（影响装备带入槽位开放）</summary>
    private const int PointsPerTechLevel = 15;
    /// <summary>每次考试抽取的题目数量</summary>
    public const int ExamQuestionCount = 10;
    /// <summary>对局结算名次奖励：第1名给 RunRewardTopPoints，逐名递减，最低1点</summary>
    private const int RunRewardTopPoints = 8;
    /// <summary>结算参与人数（1~8名）</summary>
    private const int RunPlayerCount = 8;
    /// <summary>最近战绩最多保留条数</summary>
    private const int RecentRunLimit = 5;

    private static StudentSaveData data;
    private static bool loaded;

    private static string SavePath
    {
        get { return Application.persistentDataPath + "/" + SaveFileName; }
    }

    private static string LegacySavePath
    {
        get { return Application.persistentDataPath + "/" + LegacySaveFileName; }
    }

    /// <summary>当前可用科技点</summary>
    public static int TechPoints
    {
        get
        {
            EnsureLoaded();
            return data.TechPoints;
        }
    }

    /// <summary>累计获得的科技点</summary>
    public static int GetTotalTechPointsEarned()
    {
        EnsureLoaded();
        return data.TotalTechPointsEarned;
    }

    /// <summary>累计投入（已点亮节点等级×消耗之和），用于计算科技等级/装备槽位</summary>
    public static int GetTotalInvested()
    {
        EnsureLoaded();
        int total = 0;
        if (data.Talents == null)
            return 0;
        for (int i = 0; i < data.Talents.Count; i++)
        {
            var state = data.Talents[i];
            if (state == null || !StudentTalentConfig.HasConfig(state.Id))
                continue;
            total += state.Level * StudentTalentConfig.GetConfig(state.Id).Cost;
        }
        return total;
    }

    /// <summary>科技等级（1 起，按累计投入提升）</summary>
    public static int GetTechLevel()
    {
        return 1 + GetTotalInvested() / PointsPerTechLevel;
    }

    /// <summary>本局可带入的装备数量（随科技等级开放，最多3个）</summary>
    public static int GetEquipSlotCount()
    {
        return Mathf.Clamp(GetTechLevel(), 1, PlayerInfo.StudentEquipClaimSlots);
    }

    /// <summary>指定天赋当前等级（0=未点亮）</summary>
    public static int GetLevel(int talentId)
    {
        EnsureLoaded();
        var state = data.Find(talentId);
        return state != null ? state.Level : 0;
    }

    /// <summary>是否已点亮（等级>0）</summary>
    public static bool IsUnlocked(int talentId)
    {
        return GetLevel(talentId) > 0;
    }

    /// <summary>前置天赋是否全部点亮</summary>
    public static bool IsPrerequisiteMet(StudentTalentConfig cfg)
    {
        if (cfg == null || string.IsNullOrEmpty(cfg.Prerequisites))
            return true;
        string[] parts = cfg.Prerequisites.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            int id;
            if (!int.TryParse(parts[i].Trim(), out id))
                continue;
            if (!IsUnlocked(id))
                return false;
        }
        return true;
    }

    /// <summary>能否点亮/升级该天赋（不扣费，仅校验）</summary>
    public static bool CanUnlock(StudentTalentConfig cfg, out string reason)
    {
        EnsureLoaded();
        if (cfg == null)
        {
            reason = "天赋配置为空";
            return false;
        }
        if (GetLevel(cfg.Id) >= cfg.MaxLevel)
        {
            reason = "该天赋已满级";
            return false;
        }
        if (!IsPrerequisiteMet(cfg))
        {
            reason = "前置天赋尚未点亮";
            return false;
        }
        if (data.TechPoints < cfg.Cost)
        {
            reason = string.Format("科技点不足（需要{0}，当前{1}）", cfg.Cost, data.TechPoints);
            return false;
        }
        reason = null;
        return true;
    }

    /// <summary>点亮/升级天赋：扣科技点、等级+1 并写档</summary>
    public static bool Unlock(StudentTalentConfig cfg, out string reason)
    {
        if (!CanUnlock(cfg, out reason))
            return false;

        data.TechPoints -= cfg.Cost;
        var state = data.Find(cfg.Id);
        if (state == null)
        {
            state = new StudentTalentState(cfg.Id, 0);
            data.Talents.Add(state);
        }
        state.Level += 1;
        Save();
        GameLog.Debug(string.Format("场外天赋点亮：{0}(id={1}) 等级={2}", cfg.Name, cfg.Id, state.Level));
        return true;
    }

    /// <summary>
    /// 把已点亮的圆形属性天赋叠加到指定英雄的最终属性上（仅人类玩家生效）。
    /// 由 HeroSelectionTool.GetCardAttr 统一调用，战斗与 Tooltip 自动一致。
    /// </summary>
    public static void ApplyHeroBonuses(PlayerInfo player, int heroId, AttrInfo attr)
    {
        if (player == null || attr == null)
            return;
        // 场外只作用于人类玩家，AI 不享受
        if (player.pid != 0 || player.isAI)
            return;
        if (!HeroConfig.HasConfig(heroId))
            return;

        var heroCfg = HeroConfig.GetConfig(heroId);
        EnsureLoaded();

        foreach (var cfg in StudentTalentConfig.ConfigList)
        {
            if (cfg == null || cfg.Shape != ShapeCircle)
                continue;
            int lv = GetLevel(cfg.Id);
            if (lv <= 0)
                continue;
            if (cfg.TargetType == TargetJob && cfg.TargetValue != heroCfg.Job)
                continue;
            int value = cfg.ValuePerLevel * lv;
            ApplyAttr(attr, cfg.EffectAttr, value);
        }
    }

    // 属性键 → AttrInfo 字段（攻速/暴击/回蓝按百分比语义换算）
    private static void ApplyAttr(AttrInfo attr, string key, int value)
    {
        if (string.IsNullOrEmpty(key) || value == 0)
            return;
        switch (key)
        {
            case "atk": attr.Atk += value; break;
            case "ap": attr.Ap += value; break;
            case "hp": attr.Hp += value; break;
            case "armor": attr.Armor += value; break;
            case "magicres": attr.MagicRes += value; break;
            case "movespeed": attr.MoveSpeed += value; break;
            case "hpRegen": attr.HpRegen += value; break;
            case "atkspeed": attr.AttackSpeedRate += value / 100f; break;
            case "crit": attr.CritRate += value / 100f; break;
            case "mpRegen": attr.MpRegen += value; break;
            default:
                GameLog.Warn("StudentManager.ApplyAttr: 未知属性键 " + key);
                break;
        }
    }

    /// <summary>本局已领取的装备天赋数量</summary>
    public static int GetClaimedCount(PlayerInfo player)
    {
        if (player == null || player.studentEquipClaims == null)
            return 0;
        int count = 0;
        for (int i = 0; i < player.studentEquipClaims.Length; i++)
        {
            if (player.studentEquipClaims[i] > 0)
                count++;
        }
        return count;
    }

    /// <summary>该装备天赋本局是否已领取</summary>
    public static bool IsEquipClaimed(PlayerInfo player, int talentId)
    {
        if (player == null || player.studentEquipClaims == null)
            return false;
        for (int i = 0; i < player.studentEquipClaims.Length; i++)
        {
            if (player.studentEquipClaims[i] == talentId)
                return true;
        }
        return false;
    }

    /// <summary>
    /// 领取方形装备天赋：把对应道具放进玩家背包（未装备），并把天赋Id记入本局领取槽位。
    /// 每局每个装备天赋只能领一次，且总领取数受科技等级开放的槽位限制。
    /// </summary>
    public static bool ClaimEquip(PlayerInfo player, StudentTalentConfig cfg, out string reason)
    {
        if (player == null)
        {
            reason = "未绑定玩家";
            return false;
        }
        if (player.pid != 0 || player.isAI)
        {
            reason = "仅人类玩家可领取";
            return false;
        }
        if (cfg == null || cfg.Shape != ShapeSquare)
        {
            reason = "该节点不是装备天赋";
            return false;
        }
        if (!IsUnlocked(cfg.Id))
        {
            reason = "请先点亮该装备天赋";
            return false;
        }
        if (cfg.ItemId <= 0 || !ItemConfig.HasConfig(cfg.ItemId))
        {
            reason = "装备道具配置不存在";
            return false;
        }
        if (IsEquipClaimed(player, cfg.Id))
        {
            reason = "该装备本局已领取";
            return false;
        }

        int slots = GetEquipSlotCount();
        if (GetClaimedCount(player) >= slots)
        {
            reason = string.Format("本局装备带入槽位已满（{0}/{1}），提升科技等级可解锁更多", slots, PlayerInfo.StudentEquipClaimSlots);
            return false;
        }

        if (player.studentEquipClaims == null || player.studentEquipClaims.Length < PlayerInfo.StudentEquipClaimSlots)
            player.studentEquipClaims = new int[PlayerInfo.StudentEquipClaimSlots];

        int slotIndex = -1;
        for (int i = 0; i < player.studentEquipClaims.Length; i++)
        {
            if (player.studentEquipClaims[i] <= 0)
            {
                slotIndex = i;
                break;
            }
        }
        if (slotIndex < 0)
        {
            reason = "没有可用的装备带入槽位";
            return false;
        }

        player.studentEquipClaims[slotIndex] = cfg.Id;
        player.items.Add(new PlayerInfo.SerializableItemSlot(cfg.ItemId, 0));

        if (GameManager.Instance != null)
            GameManager.Instance.SaveToFile();

        GameLog.Debug(string.Format("场外装备领取：玩家{0} 天赋{1}({2}) → 道具{3} 放入背包", player.pid, cfg.Id, cfg.Name, cfg.ItemId));
        reason = null;
        return true;
    }

    /// <summary>对局结算按名次发放科技点（第1名最多，逐名递减，最低1点）</summary>
    public static int AwardRunPoints(int rank)
    {
        EnsureLoaded();
        int clampedRank = Mathf.Clamp(rank, 1, RunPlayerCount);
        int points = Mathf.Max(1, RunRewardTopPoints - (clampedRank - 1));
        data.TechPoints += points;
        data.TotalTechPointsEarned += points;
        Save();
        GameLog.Debug(string.Format("场外结算：第{0}名，发放科技点{1}，当前{2}", clampedRank, points, data.TechPoints));
        return points;
    }

    /// <summary>记录一局结算战绩（供场外首页展示）</summary>
    public static void RecordRunResult(int rank)
    {
        EnsureLoaded();
        if (data.RecentRuns == null)
            data.RecentRuns = new List<StudentRunRecord>();
        data.RecentRuns.Insert(0, new StudentRunRecord
        {
            Rank = rank,
            Date = DateTime.Now.ToString("MM-dd HH:mm")
        });
        while (data.RecentRuns.Count > RecentRunLimit)
            data.RecentRuns.RemoveAt(data.RecentRuns.Count - 1);
        Save();
    }

    /// <summary>最近战绩（最新在前）</summary>
    public static List<StudentRunRecord> GetRecentRuns()
    {
        EnsureLoaded();
        return data.RecentRuns;
    }

    /// <summary>今日是否已答过题</summary>
    public static bool HasAnsweredQuizToday()
    {
        EnsureLoaded();
        return data.LastQuizDate == TodayKey();
    }

    /// <summary>
    /// 提交每日考试结果：每天只能考一次，每题答对发 1 科技点。返回本次获得的科技点。
    /// </summary>
    public static int SubmitExam(int correctCount)
    {
        EnsureLoaded();
        if (HasAnsweredQuizToday())
            return 0;

        data.LastQuizDate = TodayKey();
        int points = Mathf.Clamp(correctCount, 0, ExamQuestionCount);
        if (points > 0)
        {
            data.TechPoints += points;
            data.TotalTechPointsEarned += points;
        }
        Save();
        GameLog.Debug(string.Format("场外答题：答对{0}/{1}，获得科技点{2}", correctCount, ExamQuestionCount, points));
        return points;
    }

    private static string TodayKey()
    {
        return DateTime.Now.ToString("yyyyMMdd");
    }

    // 首次访问时懒加载全局存档；文件不存在/损坏时回退为空存档
    private static void EnsureLoaded()
    {
        if (loaded)
            return;
        loaded = true;
        data = null;
        bool migrated = false;

        try
        {
            string readPath = SavePath;
            if (!File.Exists(readPath) && File.Exists(LegacySavePath))
            {
                readPath = LegacySavePath;
                migrated = true;
            }
            if (File.Exists(readPath))
            {
                string json = File.ReadAllText(readPath);
                if (!string.IsNullOrEmpty(json))
                    data = JsonUtility.FromJson<StudentSaveData>(json);
            }

            // 新档存在但损坏/为空时，回退旧档，避免丢数据
            if (data == null && readPath != LegacySavePath && File.Exists(LegacySavePath))
            {
                string legacyJson = File.ReadAllText(LegacySavePath);
                if (!string.IsNullOrEmpty(legacyJson))
                {
                    data = JsonUtility.FromJson<StudentSaveData>(legacyJson);
                    migrated = data != null;
                }
            }
        }
        catch (Exception e)
        {
            GameLog.Error("场外存档读取失败: " + e.Message);
        }

        if (data == null)
            data = new StudentSaveData();
        if (data.Talents == null)
            data.Talents = new List<StudentTalentState>();
        if (data.RecentRuns == null)
            data.RecentRuns = new List<StudentRunRecord>();
        if (data.LastQuizDate == null)
            data.LastQuizDate = "";

        if (migrated)
        {
            GameLog.Info("场外存档已从 meta_save.json 迁移到 student_save.json");
            Save();
        }
    }

    /// <summary>写入全局存档</summary>
    public static void Save()
    {
        EnsureLoaded();
        try
        {
            string json = JsonUtility.ToJson(data, true);
            File.WriteAllText(SavePath, json);
        }
        catch (Exception e)
        {
            GameLog.Error("场外存档写入失败: " + e.Message);
        }
    }
}
