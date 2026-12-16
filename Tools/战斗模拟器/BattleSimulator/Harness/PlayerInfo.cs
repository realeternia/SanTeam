// ============================================================
// 战斗模拟器 · Harness —— PlayerInfo 无头替身
// 精简版玩家数据：卡片/道具/布阵/战斗侧，战斗代码所需的接口全部保留。
// ============================================================
using System;
using System.Collections.Generic;
using CommonConfig;
using UnityEngine;

public class PlayerInfo
{
    public int pid;
    public int playerId;      // PlayerConfig.Id
    public PlayerConfig playerConfig;
    public bool isAI;
    public bool isEliminated;

    public Dictionary<int, int> cards = new Dictionary<int, int>();   // 英雄卡 id → exp
    public Dictionary<int, string> heroSkillChoices = new Dictionary<int, string>(); // 英雄技能选择（模拟器不切换）
    public List<SerializableItemSlot> items = new List<SerializableItemSlot>();
    public int[] battleCards = new int[GameConst.PlayerMaxSlot];    // 25 格布阵
    public Dictionary<int, AttrInfo> attrAddons = new Dictionary<int, AttrInfo>();
    public int[] wishHeroes = new int[GameConst.WishSlotCount];   // 许愿英雄（每回合按 WishUnlockRounds 解锁）

    public int battleSide;
    public Color lineColor = Color.blue;
    public int banCount = 1;

    public int soldierLevel = 1;
    public int level = 1;
    public int exp = 0;
    public int mark = 0;
    public int gold = 0;
    public bool lastBattleLose;
    public int lastFightMark;
    public CastleHUD castleHUD;

    public string imgPath
    {
        get { return "Textures/" + (playerConfig != null ? playerConfig.Imgpath : "Hero"); }
    }

    public string playerName
    {
        get { return playerConfig != null ? playerConfig.Name : "P" + pid; }
    }

    public void Init(int id, int pid1)
    {
        pid = id;
        playerId = pid1;
        isAI = id > 0;
        if (playerConfig == null)
            playerConfig = PlayerConfig.GetConfig(pid1);
    }

    // 取英雄当前选择的专属技能缩写：有选择则用选择，否则回退 Skill1（与游戏内 PlayerInfo 一致）
    public string GetHeroSkillSname(int heroId, string defaultSname)
    {
        if (heroSkillChoices != null && heroSkillChoices.TryGetValue(heroId, out string sname) && !string.IsNullOrEmpty(sname))
            return sname;
        return defaultSname;
    }

    // 布阵英雄列表：按 battleCards 返回长度 25 的列表（索引=格子，null=空位）
    public List<Tuple<int, int>> GetBattleCardList(bool isTest = false)
    {
        var cardList = new List<Tuple<int, int>>(new Tuple<int, int>[GameConst.FormationCellCount]);
        for (int i = 0; i < battleCards.Length && i < GameConst.FormationCellCount; i++)
        {
            int heroId = battleCards[i];
            if (heroId <= 0 || !ConfigManager.IsHeroCard(heroId))
                continue;
            int exp = cards.ContainsKey(heroId) ? cards[heroId] : 1;
            cardList[i] = new Tuple<int, int>(heroId, HeroSelectionTool.GetCardLevel(exp, true));
        }
        return cardList;
    }

    public List<int> GetItemIdsOnHero(int heroId)
    {
        var ids = new List<int>();
        foreach (var slot in items)
        {
            if (slot.HeroId == heroId)
                ids.Add(slot.ItemId);
        }
        return ids;
    }

    // 装备/道具的属性总值（effect="pattr" 的道具）
    public int GetItemPAttr(string attrName)
    {
        int attrVal = 0;
        foreach (var slot in items)
        {
            var itemCfg = ItemConfig.GetConfig(slot.ItemId);
            if (itemCfg == null || itemCfg.Effect != "pattr")
                continue;
            foreach (var bonus in JobLinkManager.ParseBonuses(itemCfg.Attrs))
            {
                if (bonus.Attr == attrName)
                    attrVal += (int)bonus.Value;
            }
        }
        return attrVal;
    }

    // 已装备道具的士兵生命加成（soldierHp）：只统计穿在英雄身上的 attr 装备
    public int GetEquippedSoldierHpAdd()
    {
        int attrVal = 0;
        foreach (var slot in items)
        {
            if (slot.HeroId == 0)
                continue;
            var itemCfg = ItemConfig.GetConfig(slot.ItemId);
            if (itemCfg == null || itemCfg.Effect != "attr")
                continue;
            foreach (var bonus in JobLinkManager.ParseBonuses(itemCfg.Attrs))
            {
                if (bonus.Attr == "soldierHp")
                    attrVal += (int)bonus.Value;
            }
        }
        return attrVal;
    }

    // 士兵攻防加成（与游戏内 PlayerInfo 一致：士兵等级 × 兵种每级成长 SoldierConfig.AtkP/HpP）
    public int GetSoldierAtkAdd(SoldierConfig cfg)
    {
        return (int)(soldierLevel * cfg.AtkP);
    }

    public int GetSoldierHpAdd(SoldierConfig cfg)
    {
        return (int)(soldierLevel * cfg.HpP);
    }

    // 战斗结算：记录胜负即可
    public void onBattleResult(bool isWin, int add, int damageOverride = -1, bool isPvp = true)
    {
        lastBattleLose = !isWin;
        if (isWin) winCount++;
        else loseCount++;
    }

    public int winCount;
    public int loseCount;

    public void OnBattleBegin() { }

    public void AddItemCard(int itemId)
    {
        items.Add(new SerializableItemSlot { ItemId = itemId, HeroId = 0 });
    }

    public int GetSlotCount() { return 5; }

    public bool HasCard(int cardId) { return cards.ContainsKey(cardId); }

    public void AddAttrAddon(int cardId, AttrInfo attr)
    {
        if (attrAddons.ContainsKey(cardId))
            attrAddons[cardId].AddAttr(attr);
        else
            attrAddons[cardId] = attr;
    }
}

[System.Serializable]
public class SerializableItemSlot
{
    public int ItemId;
    public int HeroId; // 0 = 在背包未装备，非 0 = 装备在该英雄上
}

// 装备注入测试结构（容器层）：给指定玩家(pid)的英雄(heroId)绑定一件道具(itemId，含其武器技能)
public struct EquipSpec
{
    public int pid;
    public int heroId;
    public int itemId;
    public EquipSpec(int pid, int heroId, int itemId)
    {
        this.pid = pid;
        this.heroId = heroId;
        this.itemId = itemId;
    }
}
