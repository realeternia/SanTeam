using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CommonConfig;
using UnityEngine;

public class PlayerBook
{
    // PVE怪物专用虚拟玩家id（PlayerConfig 999）：不参与PVP匹配，无PlayerInfo实体
    public const int MonsterPlayerId = 999;

    public static int GetWang()
    {
        // 默认人类玩家（旺仔 id=200）
        return 200;
    }

    /// <summary>存档玩家 Id 列表（SavePlayerId>0 的配置，按 Id 升序）</summary>
    public static List<int> GetSavePlayerIds()
    {
        // 这些 Id 同时作为 PlayerConfig 配置 Id 与存档玩家身份使用
        return PlayerConfig.ConfigList
            .Where(cfg => cfg != null && cfg.SavePlayerId > 0)
            .Select(cfg => cfg.Id)
            .OrderBy(id => id)
            .ToList();
    }

    /// <summary>人类席位 AI 托管使用的默认 AI 角色配置（取第一个可参战且非存档玩家的配置）</summary>
    public static PlayerConfig GetDefaultAiConfig()
    {
        PlayerConfig fallback = null;
        foreach (var cfg in PlayerConfig.ConfigList)
        {
            if (cfg == null || cfg.SavePlayerId > 0 || cfg.Id < 2 || cfg.Id > 900)
                continue;
            if (fallback == null)
                fallback = cfg;
            if (cfg.CanPlay)
                return cfg;
        }
        return fallback;
    }

    public static int[] GetRandomN(int n)
    {
        // 收集CanPlayer=true和CanPlayer=false的配置ID
        List<int> trueIds = new List<int>();
        List<int> falseIds = new List<int>();

        foreach (PlayerConfig cfg in PlayerConfig.ConfigList)
        {
            // 参与随机匹配的玩家 id 范围 2~900，且排除已绑定存档的玩家（SavePlayerId > 0），也自然排除 999 号怪物
            if (cfg.Id >= 2 && cfg.Id <= 900 && cfg.SavePlayerId <= 0)
            {
                if (cfg.CanPlay)
                    trueIds.Add(cfg.Id);
                else
                    falseIds.Add(cfg.Id);
            }
        }
        
        if (n <= 0) return new int[0];
        int requestCount = n;

        // 高级角色配额：约每 3 名 AI 出 1 名高级角色（15 人 → 10 普通 + 5 高级）
        int falseTarget = Mathf.Clamp(Mathf.RoundToInt(n / 3f), 0, Mathf.Min(n, falseIds.Count));

        // 福禄寿三星只允许整组登场：先从高级角色池剔除，按概率命中时三人占满全部高级位（不再出其他高级角色）
        bool trioReady = falseTarget >= GameConst.TrioBossPlayerIds.Length;
        foreach (int trioId in GameConst.TrioBossPlayerIds)
        {
            if (!falseIds.Contains(trioId))
                trioReady = false;
            falseIds.Remove(trioId);
        }
        bool trioOn = trioReady && SysRandom.Value < GameConst.TrioBossAppearChance;

        int trueCount;
        int falseCount;
        if (trioOn)
        {
            // 三星占满高级角色位，其余名额全部给普通角色
            falseCount = 0;
            trueCount = Mathf.Min(n - GameConst.TrioBossPlayerIds.Length, trueIds.Count);
        }
        else
        {
            falseCount = Mathf.Min(falseTarget, falseIds.Count);
            trueCount = Mathf.Min(n - falseCount, trueIds.Count);
            // 普通角色不足时把差额补回高级角色
            falseCount = Mathf.Min(n - trueCount, falseIds.Count);
        }

        // 调整n，确保总数合理
        n = trueCount + falseCount + (trioOn ? GameConst.TrioBossPlayerIds.Length : 0);
        if (n <= 0)
        {
            GameLog.Warn("PlayerBook.GetRandomN: 可用玩家池为空，无法生成 AI");
            return new int[0];
        }
        if (n < requestCount)
            GameLog.Warn("PlayerBook.GetRandomN: 玩家池不足，目标 " + requestCount + " 人，实际 " + n + " 人");
        
        List<int> resultIds = new List<int>();
        
        // 从true列表中随机选择trueCount个
        for (int i = 0; i < trueCount; i++)
        {
            int index = SysRandom.Range(0, trueIds.Count);
            resultIds.Add(trueIds[index]);
            trueIds.RemoveAt(index);
        }
        
        // 从false列表中随机选择falseCount个
        for (int i = 0; i < falseCount; i++)
        {
            int index = SysRandom.Range(0, falseIds.Count);
            resultIds.Add(falseIds[index]);
            falseIds.RemoveAt(index);
        }

        // 三星整组放入（占满全部高级角色位）
        if (trioOn)
            resultIds.AddRange(GameConst.TrioBossPlayerIds);
        
        // 对结果进行shuffle
        for (int i = 0; i < resultIds.Count; i++)
        {
            int j = SysRandom.Range(i, resultIds.Count);
            int temp = resultIds[i];
            resultIds[i] = resultIds[j];
            resultIds[j] = temp;
        }
        
        return resultIds.ToArray();
    }

}
