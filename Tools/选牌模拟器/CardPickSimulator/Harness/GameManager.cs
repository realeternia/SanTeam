// ============================================================
// 选牌模拟器 · Harness —— GameManager 无头替身
// 替代场景单例：8 名玩家、年份、英雄池、好友数据、回合推进与音效（空实现）。
// 方法签名与游戏源码保持一致，供零修改链接的商店/AI 代码调用。
// ============================================================
using System.Collections.Generic;
using System.Linq;
using CommonConfig;
using UnityEngine;

public class GameManager
{
    [System.Serializable]
    public class FriendRandomData
    {
        public int id;
        public string name;
        public int[] friendIds;
    }

    public static GameManager Instance;

    /// <summary>商店卡位锁定记录（独立买卡商店：槽位索引 + 锁定的英雄卡Id）</summary>
    [System.Serializable]
    public class ShopLockData
    {
        public int pid;
        public int slotIndex;
        public int cardId;
    }

    public PlayerInfo[] players;
    public List<FriendRandomData> friendRdData = new List<FriendRandomData>();
    public List<int> heroIds = new List<int>();
    public List<ShopLockData> shopLocks = new List<ShopLockData>();
    public int year = 0;
    /// <summary>当前剧本Id（与真机一致：模拟器在构建英雄池前按 GameConst.DefaultScenarioId 或 --scenario 设置）</summary>
    public int scenarioId = GameConst.DefaultScenarioId;
    /// <summary>新开局首次进商店补存档标记（模拟器无存档，恒 false）</summary>
    public bool pendingNewGameSave = false;

    /// <summary>记录淘汰玩家（模拟器不做结算，仅保持签名）</summary>
    public void RecordElimination(int pid)
    {
    }

    /// <summary>结算整局（模拟器不做排名结算）</summary>
    public void SettleGameOver()
    {
    }

    // 存活玩家pid列表（已淘汰玩家不参与商店轮转/战斗匹配）
    public List<int> GetAlivePlayerIds()
    {
        var list = new List<int>();
        if (players == null)
            return list;
        foreach (var p in players)
        {
            if (p != null && !p.isEliminated)
                list.Add(p.pid);
        }
        return list;
    }

    public PlayerInfo GetPlayer(int pid)
    {
        if (players == null || pid < 0 || pid >= players.Length)
            return null;
        return players[pid];
    }

    public PlayerInfo GetFirstNoAiPlayer()
    {
        if (players == null)
            return null;
        foreach (var p in players)
            if (p != null && p.pid > 0 && !p.isAI)
                return p;
        return null;
    }

    public void ClearTurn()
    {
        if (players == null)
            return;
        foreach (var p in players)
            if (p != null)
                p.isOnTurn = false;
    }

    public void OnPlayerTurn(int pid)
    {
        if (players == null)
            return;
        foreach (var p in players)
            if (p != null)
                p.isOnTurn = false;
        if (pid >= 0 && pid < players.Length && players[pid] != null)
            players[pid].isOnTurn = true;
    }

    public void PlaySound(string path, int prioty = 3)
    {
        // 无音效
    }

    // 无存档系统：模拟器不需要落盘
    public void SaveToFile() { }

    public void InitFriend(bool loadSave)
    {
        if (!loadSave)
            friendRdData = new List<FriendRandomData>();
        ConfigManager.InitFriend();
    }

    public void InitHeros(bool loadSave)
    {
        if (!loadSave)
            BuildHeros();
        HeroSelectionTool.UpdateHeroPoolCache(heroIds);
    }

    // 与游戏 GameManager.BuildHeros 保持一致：只取当前剧本出场的英雄（剧本1/2/3 各自池子；0=剧本1+2并集）
    private void BuildHeros()
    {
        heroIds = HeroScenario.GetHeroIds();
        GameLog.Debug("英雄池已按剧本生成: " + HeroScenario.GetScenarioName(HeroScenario.CurrentId) + " 共" + heroIds.Count + "名");
    }
}
