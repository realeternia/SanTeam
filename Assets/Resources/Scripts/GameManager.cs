using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.IO;
using System.Text;
using System.Linq;
using CommonConfig;

public class GameManager : MonoBehaviour
{
    [System.Serializable]
    public class FriendRandomData
    {
        public int id;
        public string name;
        public int[] friendIds;
    }

    /// <summary>商店卡位锁定记录（独立买卡商店：所属玩家 + 槽位索引 + 锁定的英雄卡Id）</summary>
    [System.Serializable]
    public class ShopLockData
    {
        public int pid; // 锁定所属玩家（双玩家模式下每个玩家各自锁卡；老存档缺省为0）
        public int slotIndex;
        public int cardId;
    }
    
    // 用于Unity JsonUtility序列化的辅助类
    [System.Serializable]
    private class SaveData
    {
        public List<string> players = new List<string>();
        public List<FriendRandomData> friendRdData = new List<FriendRandomData>();
        public List<int> heroIds = new List<int>();
        public List<ShopLockData> shopLocks = new List<ShopLockData>();
        public int year;
        /// <summary>剧本Id（1/2/3；0 = 老存档，英雄池取剧本1+2并集）</summary>
        public int scenarioId;
    }

    // 存档摘要解析用：镜像 PlayerInfo 序列化结构 { playerData:[{key,value}] }
    [System.Serializable]
    private class RawPlayerSave
    {
        public List<RawSavePair> playerData = new List<RawSavePair>();
    }

    [System.Serializable]
    private class RawSavePair
    {
        public string key;
        public string value;
    }

    // 存档摘要：存档列表展示用（年份/积分/金钱/上阵英雄/存档时间）
    [System.Serializable]
    public struct SaveSummary
    {
        public int year;
        /// <summary>剧本Id（决定开始年份与英雄池）</summary>
        public int scenarioId;
        public int gold;
        public int mark;
        public List<int> lineHeroes;
        public System.DateTime saveTime;
    }

    /// <summary>最大存档槽位数</summary>
    public const int SaveSlotCount = 5;

    public static GameManager Instance;
    public PlayerInfo[] players; //不能new，都是配置好的
    public List<FriendRandomData> friendRdData;
    public List<int> heroIds;
    /// <summary>商店卡位锁定状态（随存档持久化，独立买卡商店的人类私有卡位）</summary>
    public List<ShopLockData> shopLocks = new List<ShopLockData>();
    public int year;
    /// <summary>当前存档槽位（-1 表示尚未选择/新建）</summary>
    public int currentSaveSlot = -1;
    /// <summary>当前剧本Id（1/2/3；0 = 老存档，英雄池取剧本1+2并集）</summary>
    public int scenarioId = GameConst.DefaultScenarioId;
    /// <summary>新开局进入首个商店时补一次存档标记（ShopBegin 消费后清零）</summary>
    public bool pendingNewGameSave;
    /// <summary>本局场外科技点是否已发放（结算面板只发一次，避免重复）</summary>
    public bool studentRunRewardGranted;

    // 调试阵容条目：武将ID + 等级（星级，1~HeroSelectionTool.MaxHeroCardLevel）+ 开局自动挂载的Buff（最多一个）
    [System.Serializable]
    public class DebugHeroEntry
    {
        public int heroId;
        public int level = 1;
        public int buffId;            // 开局挂载的Buff Id（BuffConfig.Id，0=不挂）
        public float buffTime = 10f;  // Buff持续时长（秒，默认10）
    }

    // 调试阵容士兵条目：兵种ID（SoldierConfig.Id；木桩=CombatConst.DummySoldierId，血量等数值走配表）
    [System.Serializable]
    public class DebugSoldierEntry
    {
        public int soldierId;
    }

    // 调试阵容：配置任一方武将后，进入游戏直接开战（跳过选牌/商店流程），列表留空则走正常对局流程。
    // 仅用于开发调试，通过菜单 Tools/调试阵容配置窗口 配置（见 Assets/Editor/DebugLineupWindow.cs），配置后可一键进入战斗。
    [HideInInspector] public List<DebugHeroEntry> debugHeroesSide1 = new List<DebugHeroEntry>(); // 左侧(1号位)武将，按近战/远程分前后排摆入中间英雄格
    [HideInInspector] public List<DebugHeroEntry> debugHeroesSide2 = new List<DebugHeroEntry>(); // 右侧(2号位)武将，按近战/远程分前后排摆入中间英雄格
    [HideInInspector] public List<DebugSoldierEntry> debugSoldiersSide1 = new List<DebugSoldierEntry>(); // 左侧(1号位)士兵，按射程自动摆入前后排空格
    [HideInInspector] public List<DebugSoldierEntry> debugSoldiersSide2 = new List<DebugSoldierEntry>(); // 右侧(2号位)士兵，按射程自动摆入前后排空格
    [HideInInspector] public bool debugFullMp = true; // 调试阵容：开战时所有技能MP直接拉满（默认勾选）
    [HideInInspector] public bool debugJobLink = true; // 调试阵容：开战时是否结算职业连锁（兵种羁绊）
    [HideInInspector] public bool debugFactionShield = true; // 调试阵容：开战时是否结算国家护盾（同阵营羁绊）
    [HideInInspector] public bool debugFriendLine = true; // 调试阵容：开战时是否结算好友连锁（好友羁绊）

    /// <summary>是否配置了调试阵容（任一方填入武将或士兵即视为调试开局）</summary>
    public bool HasDebugLineup()
    {
        return (debugHeroesSide1 != null && debugHeroesSide1.Count > 0)
            || (debugHeroesSide2 != null && debugHeroesSide2.Count > 0)
            || (debugSoldiersSide1 != null && debugSoldiersSide1.Count > 0)
            || (debugSoldiersSide2 != null && debugSoldiersSide2.Count > 0);
    }

    private void Awake()
    {
        Instance = this;
    }
    // Start is called before the first frame update
    void Start()
    {
        ConfigManager.Init();

        MigrateLegacySave();

        players[0].Init(0, PlayerBook.GetWang());
        var pls = PlayerBook.GetRandomN(7);
        for (int i = 0; i < 7; i++)
            players[i + 1].Init(i + 1, pls[i]);

        GameLog.Debug("GameManager Start");
    }

    private void OnDestroy()
    {
        // 关闭统一日志系统
        GameLog.Shutdown();
    }

    // 新开一局：重置回合数与全部玩家（回到开始界面后再开新游戏时，不能残留上一局数据）
    public void ResetPlayersForNewGame()
    {
        year = 0;
        shopLocks.Clear();
        studentRunRewardGranted = false;
        IndependentShopMode.ClearAiLocks(); // 新开一局时清空 AI 私有商店的锁卡记录
        HeroScenario.SetCurrent(scenarioId); // 按当前剧本重算英雄面板/技能强度

        players[0].ResetForNewGame(0, PlayerBook.GetWang());
        var pls = PlayerBook.GetRandomN(7);
        for (int i = 0; i < 7; i++)
            players[i + 1].ResetForNewGame(i + 1, pls[i]);

        GameLog.Debug("已重置全部玩家为新游戏初始状态");
    }
  

    // Update is called once per frame
    void Update()
    {
        
    }

    public void ClearTurn()
    {
        foreach(var p in players)
            p.isOnTurn = false;    
    }

    public void OnPlayerTurn(int pid)
    {
        foreach(var p in players)
            p.isOnTurn = false;
        players[pid].isOnTurn = true;
    }

    public PlayerInfo GetPlayer(int pid)
    {
        return players[pid];
    }

    // 存活玩家pid列表（已淘汰玩家不参与商店轮转/战斗匹配，也不再显示在顶部玩家列表）
    public List<int> GetAlivePlayerIds()
    {
        var list = new List<int>();
        foreach (var p in players)
        {
            if (!p.isEliminated)
                list.Add(p.pid);
        }
        return list;
    }

    public PlayerInfo GetFirstNoAiPlayer()
    {
        foreach(var p in players)
            if(p.pid > 0 && !p.isAI)
                return p;
        return null;
    }

    // 静态变量记录上次播放路径和 clip
    string lastPath = "";
    AudioClip lastClip = null;

    private int lastSoundPriority = -1;
    private float lastSoundTime = 0f;

    public void PlaySound(string path, int prioty = 3)
    {
        float currentTime = Time.time;
        // 如果当前优先级低于上一次且时间间隔小于1秒，则跳过播放
        if (prioty < lastSoundPriority && currentTime - lastSoundTime < 1.5f)
        {
            return;
        }

        // 更新上次播放信息
        lastSoundPriority = prioty;
        lastSoundTime = currentTime;
    
        AudioSource audioSource = gameObject.GetComponent<AudioSource>();
        if (lastPath != path)
        {
            lastPath = path;
            lastClip = Resources.Load<AudioClip>(path);
            if (lastClip == null)
                GameLog.Warn($"音效加载失败：{path}");
            // 加载失败时置空，避免复用上一个音效（lastPath 已更新，后续调用不会重试加载）
            audioSource.clip = lastClip;
        }

        if (audioSource.clip != null)
        {
            audioSource.Stop();
            audioSource.Play();
        }
    }

    // 存档文件路径（槽位 0 ~ SaveSlotCount-1）
    private string GetSavePath(int slot)
    {
        return Application.persistentDataPath + "/game_save_" + slot + ".json";
    }

    // 旧版单存档迁移：game_save.json → 槽位0（仅当槽位0不存在时）
    private void MigrateLegacySave()
    {
        string legacyPath = Application.persistentDataPath + "/game_save.json";
        if (File.Exists(legacyPath) && !File.Exists(GetSavePath(0)))
        {
            try
            {
                File.Move(legacyPath, GetSavePath(0));
                GameLog.Debug("旧版单存档已迁移到槽位0");
            }
            catch (System.Exception e)
            {
                GameLog.Error("旧版存档迁移失败: " + e.Message);
            }
        }
    }

    // 已使用的存档槽位（升序）
    public List<int> GetUsedSaveSlots()
    {
        var slots = new List<int>();
        for (int i = 0; i < SaveSlotCount; i++)
        {
            if (File.Exists(GetSavePath(i)))
                slots.Add(i);
        }
        return slots;
    }

    public bool IsGameSaveExist()
    {
        return GetUsedSaveSlots().Count > 0;
    }

    // 分配一个新的空存档槽位（取第一个未占用槽位），成功返回槽位号，槽位已满返回-1
    public int CreateNewSaveSlot()
    {
        for (int i = 0; i < SaveSlotCount; i++)
        {
            if (!File.Exists(GetSavePath(i)))
            {
                currentSaveSlot = i;
                GameLog.Debug("分配新存档槽位: " + i);
                return i;
            }
        }
        GameLog.Warn("存档槽位已满，无法创建新存档");
        return -1;
    }

    // 读取存档摘要（年份/积分/金钱/上阵英雄），供存档列表展示。
    // 从 0 号位(人类玩家)的序列化数据解析，兼容无独立摘要字段的旧存档。
    public SaveSummary GetSaveSummary(int slot)
    {
        var summary = new SaveSummary { lineHeroes = new List<int>() };
        string savePath = GetSavePath(slot);
        if (!File.Exists(savePath))
        {
            GameLog.Warn("读取存档摘要失败，文件不存在: " + savePath);
            return summary;
        }
        try
        {
            summary.saveTime = File.GetLastWriteTime(savePath);
            string json = File.ReadAllText(savePath);
            SaveData saveData = JsonUtility.FromJson<SaveData>(json);
            summary.year = saveData.year;
            summary.scenarioId = saveData.scenarioId;

            if (saveData.players != null && saveData.players.Count > 0)
            {
                RawPlayerSave raw = JsonUtility.FromJson<RawPlayerSave>(saveData.players[0]);
                if (raw != null && raw.playerData != null)
                {
                    string legacyCards = null;
                    foreach (var pair in raw.playerData)
                    {
                        if (pair.key == "gold")
                            int.TryParse(pair.value, out summary.gold);
                        else if (pair.key == "mark")
                            int.TryParse(pair.value, out summary.mark);
                        else if (pair.key == "battleCards" && !string.IsNullOrEmpty(pair.value))
                        {
                            foreach (string s in pair.value.Split(','))
                            {
                                if (int.TryParse(s, out int cardId) && cardId > 0 && ConfigManager.IsHeroCard(cardId))
                                    summary.lineHeroes.Add(cardId);
                            }
                        }
                        else if (pair.key == "cards")
                            legacyCards = pair.value;
                    }
                    // 旧存档兼容：老版本布阵字段缺失时，退回展示持有英雄（cards 为 "英雄Id:数量,..."）
                    if (summary.lineHeroes.Count == 0 && !string.IsNullOrEmpty(legacyCards))
                    {
                        foreach (string entry in legacyCards.Split(','))
                        {
                            int colon = entry.IndexOf(':');
                            string idStr = colon > 0 ? entry.Substring(0, colon) : entry;
                            if (int.TryParse(idStr, out int cardId) && cardId > 0 && ConfigManager.IsHeroCard(cardId))
                                summary.lineHeroes.Add(cardId);
                        }
                    }
                }
            }
        }
        catch (System.Exception e)
        {
            GameLog.Error("读取存档摘要失败: " + e.Message);
        }
        return summary;
    }

    public bool LoadFromSave(int slot)
    {
        string savePath = GetSavePath(slot);
        if (!File.Exists(savePath))
        {
            GameLog.Warn("加载存档失败，文件不存在: " + savePath);
            return false;
        }
        try
        {
            string json = File.ReadAllText(savePath);
            SaveData saveData = JsonUtility.FromJson<SaveData>(json);
            year = saveData.year;
            // 剧本Id：老存档没有该字段，JsonUtility 读出 0，按“剧本1+2并集”兼容
            scenarioId = saveData.scenarioId;
            HeroScenario.SetCurrent(scenarioId);

            // 确保players数组不为null且长度足够
            if (saveData.players != null)
            {
                for (int i = 0; i < saveData.players.Count; i++)
                {
                    players[i].Deserialize(saveData.players[i]);
                    players[i].SetPlayerData();
                    players[i].EnsureSoldierCells();
                    players[i].UpdateView();
                    // 按存档中的生命值/淘汰标记重新同步头像显隐
                    players[i].ApplyEliminatedState();
                }
            }

            // 加载friendRdData
            if (saveData.friendRdData != null)
            {
                friendRdData = new List<FriendRandomData>();
                friendRdData.AddRange(saveData.friendRdData);
            }

            // 加载heroIds
            if (saveData.heroIds != null)
            {
                heroIds = new List<int>();
                heroIds.AddRange(saveData.heroIds);
            }

            // 加载商店卡位锁定状态（AI 锁卡不存档，读档时清空，避免沿用上一局的锁定记录）
            shopLocks = saveData.shopLocks != null
                ? new List<ShopLockData>(saveData.shopLocks)
                : new List<ShopLockData>();
            IndependentShopMode.ClearAiLocks();

            currentSaveSlot = slot;
            studentRunRewardGranted = false;
            GameLog.Debug("游戏数据加载成功 slot=" + slot + " year=" + year);
        }
        catch (System.Exception e)
        {
            GameLog.Error("加载游戏数据失败: " + e.Message);
            return false;
        }
        return true;
    }

    // 删除指定槽位存档
    public void DeleteSave(int slot)
    {
        string savePath = GetSavePath(slot);
        if (!File.Exists(savePath))
        {
            GameLog.Warn("删除存档失败，文件不存在: " + savePath);
            return;
        }
        try
        {
            File.Delete(savePath);
            if (currentSaveSlot == slot)
                currentSaveSlot = -1;
            GameLog.Debug("删除存档成功 slot=" + slot);
        }
        catch (System.Exception e)
        {
            GameLog.Error("删除存档失败: " + e.Message);
        }
    }

    public void SaveToFile()
    {
        // 未指定槽位（如调试阵容跳过选牌流程）时兜底写入槽位0
        int slot = currentSaveSlot >= 0 ? currentSaveSlot : 0;
        if (currentSaveSlot < 0)
            GameLog.Warn("当前未选择存档槽位，默认写入槽位0");

        string savePath = GetSavePath(slot);
        try
        {
            SaveData saveData = new SaveData();

            saveData.year = year;
            saveData.scenarioId = scenarioId;

            // 序列化每个PlayerInfo对象
            foreach (PlayerInfo player in players)
            {
                if (player != null)
                {
                    string playerJson = player.Serialize();
                    if (!string.IsNullOrEmpty(playerJson))
                    {
                        saveData.players.Add(playerJson);
                    }
                }
            }
            
            // 保存friendRdData
            if (friendRdData != null)
            {
                saveData.friendRdData.AddRange(friendRdData);
            }
            
            // 保存heroIds
            if (heroIds != null)
            {
                saveData.heroIds.AddRange(heroIds);
            }

            // 保存商店卡位锁定状态
            if (shopLocks != null)
            {
                saveData.shopLocks.AddRange(shopLocks);
            }
            
            // 使用JsonUtility序列化数据
            string json = JsonUtility.ToJson(saveData);
            File.WriteAllText(savePath, json);
            
            GameLog.Debug("游戏数据保存成功: " + savePath);
        }
        catch (System.Exception e)
        {
            GameLog.Error("保存游戏数据失败: " + e.Message);
        }
    }

    public void InitFriend(bool loadSave)
    {
        if (!loadSave)
        {
            // 随机好友功能已移除，新游戏清空历史随机配对数据
            friendRdData = new List<FriendRandomData>();
        }

        ConfigManager.InitFriend();
    }

    public void InitHeros(bool loadSave)
    {
        // 英雄池按当前剧本生成：剧本1/2/3 只取该剧本出场英雄；老存档(0) 取剧本1+2并集
        BuildHeros();

        HeroSelectionTool.UpdateHeroPoolCache(heroIds);
    }

    private void BuildHeros()
    {
        heroIds = HeroScenario.GetHeroIds();
        GameLog.Debug("英雄池已按剧本生成: " + HeroScenario.GetScenarioName(HeroScenario.CurrentId) + " 共" + heroIds.Count + "名");
    }
}
