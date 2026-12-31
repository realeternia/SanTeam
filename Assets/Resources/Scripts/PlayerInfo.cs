using System;
using System.Text;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Linq;
using System.Numerics;
using CommonConfig;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;


// 自定义序列化属性类
[AttributeUsage(AttributeTargets.Field)]
public class CustomSerializeFieldAttribute : Attribute
{
}

public class PlayerInfo : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    /// <summary>场外装备天赋每局最多带入数量（3个槽位，按科技等级开放）</summary>
    public const int StudentEquipClaimSlots = 3;

    private Image targetImage;
    public float blinkDuration = 1f;
    public Color startColor = Color.white;
    public Color endColor = SysColor.Player.DeadBg;
    private float timer = 0f;

    [CustomSerializeField]
    public int pid; 
    [CustomSerializeField]
    public int gold;
    public string playerName{ get { return playerConfig.Name; } }
    [CustomSerializeField]
    public int winCount;
    [CustomSerializeField]
    public int loseCount;
    // PvP 战绩：仅统计玩家对玩家的战斗（PVE 怪物回合不计入），用于玩家排行
    [CustomSerializeField]
    public int pvpWinCount;
    [CustomSerializeField]
    public int pvpLoseCount;
    // 最近 PvP 战绩：下标0为最近一场，1=胜 0=负 -1=无记录
    [CustomSerializeField]
    public int[] recentBattleResults = new int[GameConst.PvpRecentCount];
    // 上一局是否失败（战斗开始类技能判定用，如「文」的获得道具概率加成；首局默认false=无加成）
    [CustomSerializeField]
    public bool lastBattleLose;
    // 生命值（沿用字段名 mark）：初始 GameConst.PlayerInitLife，每轮战斗失败按 GameRoundConfig.DamageCount 扣除
    [CustomSerializeField]
    public int mark;
    // 是否已淘汰（生命值≤0 后移出游戏：头像隐藏、不再参与商店轮转与战斗匹配）
    [CustomSerializeField]
    public bool isEliminated;
    [CustomSerializeField]
    public Dictionary<int, int> cards = new Dictionary<int, int>(); // cardid - > exp（仅英雄卡）
    public List<int> fixCards = new List<int>();   // 预设阵容卡牌（开局按 Like 生成，随存档保存）
    // 英雄技能选择：heroId -> 所选技能缩写 Sname；无记录=使用 HeroConfig.Skill1；AI 不写入
    [CustomSerializeField]
    public Dictionary<int, string> heroSkillChoices = new Dictionary<int, string>();
    [CustomSerializeField]
    public List<SerializableItemSlot> items = new List<SerializableItemSlot>(); // 物品实例列表：每件物品一条记录(ItemId + HeroId)，HeroId=0表示在背包未装备，非0表示装备在该英雄上；多个同 id 物品各自一条
    [CustomSerializeField]
    public int[] battleCards = new int[GameConst.PlayerMaxSlot];
    [CustomSerializeField]
    public bool isAI = false;
    /// <summary>是否人类席位（0号位或开局选择的第二名人类玩家；托管时仍为 true）</summary>
    [CustomSerializeField]
    public bool isHumanSeat = false;
    /// <summary>人类席位是否已开启 AI 托管（托管中 isAI=true，AI 自动买卡/布阵；取消托管恢复手动）</summary>
    [CustomSerializeField]
    public bool isTrustee = false;
    /// <summary>团队模式队伍Id（-1=未组队/默认模式；同队2人同Id）</summary>
    [CustomSerializeField]
    public int teamId = -1;
    // 玩家等级体系：等级(1~10)与经验（参考金铲铲，节奏放慢一倍；10级后9个格子全解锁）
    [CustomSerializeField]
    public int level = 1;
    [CustomSerializeField]
    public int exp = 0;

    public bool isOnTurn;
    public TMP_Text playerNameText;
    public TMP_Text playerLevelText;
    public Image playerImage;
    public TMP_Text goldText;
    public TMP_Text resultText;
    public Image playerBgImg;
    public Image roundOverImg;

    [CustomSerializeField]
    public int playerId;  //配置表id
    // 原 AI 角色配置Id：AI 席位被玩家接管时记录，切回 AI 托管后仍按该角色的算法参数运行（0=未记录，沿用 playerId）
    [CustomSerializeField]
    public int aiPlayerId;
    // 在 PlayerInfo 类中添加 AICardConfig 实例
    public PlayerConfig playerConfig;
    // AI 托管使用的配置：被玩家接管过的席位用原 AI 角色配置，避免读到存档玩家配置里全 0 的算法参数；
    // 人类席位托管时存档玩家配置算法参数全 0，回退到默认 AI 角色配置
    public PlayerConfig AiConfig
    {
        get
        {
            if (aiPlayerId > 0 && PlayerConfig.HasConfig(aiPlayerId))
                return PlayerConfig.GetConfig(aiPlayerId);
            if (isHumanSeat)
            {
                var defaultAi = PlayerBook.GetDefaultAiConfig();
                if (defaultAi != null)
                    return defaultAi;
            }
            return playerConfig;
        }
    }

    public string imgPath{ get { return "Textures/" + playerConfig.Imgpath; } }
    public Color lineColor;
    public int likeCount = 2; //最多两张
    // 许愿英雄：3个槽位分别在4/6/8级解锁，0=未选；选定后不可修改，商店出卡权重×3
    [CustomSerializeField]
    public int[] wishHeroes = new int[GameConst.WishSlotCount];
    // 占卜（强化符文）状态：已选配置Id、延迟/周期奖励、次数计数器等，随存档保存
    [CustomSerializeField]
    public DivinationManager.DivinationState divination = new DivinationManager.DivinationState();
    // 免费商店刷新次数（占卜/奖励获得，刷新时优先消耗）
    public int freeRefreshCount = 0;
    // 场外装备天赋：本局已领取的方形装备天赋Id（0=空槽），随单局存档持久化，重开清空
    [CustomSerializeField]
    public int[] studentEquipClaims = new int[StudentEquipClaimSlots];
    public int battleSide;

    public bool nextSkip = false; //下一轮skip
    // 本商店阶段（一回合）内已买入的英雄卡id：当回合买入的新卡当回合不卖（每回合商店阶段开始时清空）
    public HashSet<int> boughtThisShopCards = new HashSet<int>();
    [CustomSerializeField]
    public int soldierLevel = 1; //士兵等级(1~30)，决定士兵攻防加成（数量由玩家等级决定）
    [CustomSerializeField]
    public int goldCostHero = 0;
    [CustomSerializeField]
    public int goldCostItem = 0;
    [CustomSerializeField]
    public Dictionary<int, AttrInfo> attrAddons = new Dictionary<int, AttrInfo>();

    [CustomSerializeField]
    public int lastFightMark;

    // 本回合战斗失败实际扣除的生命值（战斗结算界面显示用，非存档字段）
    public int lastDamage;

    public CastleHUD castleHUD;

    // Start is called before the first frame update
    void Start()
    {
  		targetImage = GetComponent<Image>();
    }

    public void Init(int id, int pid1)
    {
        pid = id;
        playerId = pid1;
        aiPlayerId = 0;
        isAI = id > 0;
        isHumanSeat = id == 0;
        isTrustee = false;
        teamId = -1;

        gold = 0;
        mark = GameConst.PlayerInitLife;
        isEliminated = false;
        ResetPvpHistory();
        divination = new DivinationManager.DivinationState();
        freeRefreshCount = 0;
        ApplyEliminatedState();

        SetPlayerData();
        EnsureSoldierCells();
        UpdateView();
    }

    // 新开一局时重置为初始状态（回到开始界面后再开新游戏，不能残留上一局的卡片/等级/生命等数据）
    public void ResetForNewGame(int id, int pid1)
    {
        pid = id;
        playerId = pid1;
        aiPlayerId = 0;
        isAI = id > 0;
        isHumanSeat = id == 0;
        isTrustee = false;
        teamId = -1;

        gold = 0;
        mark = GameConst.PlayerInitLife;
        isEliminated = false;
        winCount = 0;
        loseCount = 0;
        ResetPvpHistory();
        lastBattleLose = false;

        cards.Clear();
        heroSkillChoices.Clear();
        items.Clear();
        battleCards = new int[GameConst.PlayerMaxSlot];
        level = 1;
        exp = 0;
        soldierLevel = 1;
        goldCostHero = 0;
        goldCostItem = 0;
        attrAddons.Clear();
        likeCount = 2;
        wishHeroes = new int[GameConst.WishSlotCount];
        divination = new DivinationManager.DivinationState();
        freeRefreshCount = 0;
        studentEquipClaims = new int[StudentEquipClaimSlots];
        lastFightMark = 0;
        lastDamage = 0;
        nextSkip = false;
        boughtThisShopCards.Clear();
        isOnTurn = false;
        battleSide = 0;
        castleHUD = null;

        ApplyEliminatedState();
        SetPlayerData();
        EnsureSoldierCells();
        UpdateView();
    }

    /// <summary>人类席位切换 AI 托管（仅人类席位可用；托管中 isAI=true 由 AI 自动买卡/布阵/结算）</summary>
    public void SetTrustee(bool trustee)
    {
        if (!isHumanSeat)
        {
            GameLog.Warn($"玩家{pid}不是人类席位，忽略托管切换");
            return;
        }
        isTrustee = trustee;
        isAI = trustee;
    }

    // 取英雄当前选择的专属技能缩写：无记录返回默认（HeroConfig.Skill1）
    public string GetHeroSkillSname(int heroId, string defaultSname)
    {
        if (heroSkillChoices != null && heroSkillChoices.TryGetValue(heroId, out var sname) && !string.IsNullOrEmpty(sname))
            return sname;
        return defaultSname;
    }

    // 记录英雄选择的专属技能：AI 拒绝；切回默认技能（sname 为空或等于 Skill1）时移除记录
    public bool SetHeroSkillChoice(int heroId, string sname)
    {
        if (isAI)
        {
            GameLog.Warn($"AI玩家{pid}不允许切换英雄技能");
            return false;
        }
        var heroCfg = HeroConfig.GetConfig(heroId);
        if (heroCfg == null)
        {
            GameLog.Error($"SetHeroSkillChoice: HeroConfig 不存在 heroId={heroId}");
            return false;
        }
        if (string.IsNullOrEmpty(sname) || sname == heroCfg.Skill1)
        {
            heroSkillChoices.Remove(heroId);
            return true;
        }
        if (sname.Contains(",") || sname.Contains(":") || sname.Contains(";"))
        {
            GameLog.Error($"SetHeroSkillChoice: 技能缩写[{sname}]包含存档分隔符，拒绝写入");
            return false;
        }
        heroSkillChoices[heroId] = sname;
        return true;
    }

    public void FirstRound()
    {
        if (playerConfig.InitItems != null)
        {
            foreach (var itemId in playerConfig.InitItems)
            {
                if (!ItemConfig.HasConfig(itemId))
                {
                    GameLog.Error(string.Format("玩家{0} 初始道具配置无效，ItemConfig 不存在 itemId={1}", pid, itemId));
                    continue;
                }
                AddItemCard(itemId);
            }
        }

        // 每局开局：随机发一张品质1且攻+法总面板240以下魏蜀吴(阵营1/2/3)的卡片
        var starterCandidates = HeroConfig.ConfigList
            .Where(x => HeroScenario.IsAvailable(x.Id) && HeroScenario.GetSide(x) >= 1 && HeroScenario.GetSide(x) <= 3 && HeroScenario.GetQuality(x) == 1)
            .ToList();
        // 校验：列出被排除的240及以上强卡(仅魏蜀吴阵营)（无双强度已在 PostModify 并入 Atk，Might=0）
        var excludedStrongCards = HeroConfig.ConfigList
            .Where(x => HeroScenario.IsAvailable(x.Id) && HeroScenario.GetSide(x) >= 1 && HeroScenario.GetSide(x) <= 3 && x.Atk + x.Ap >= 240)
            .OrderBy(x => x.Atk + x.Ap)
            .Select(x => string.Format("{0}({1})总={2}", x.Name, x.Id, x.Atk + x.Ap))
            .ToList();
        GameLog.Debug(string.Format(
            "[开局发卡] pid={0} 候选弱卡数量={1}，被排除的240及以上强卡({2}张): {3}",
            pid, starterCandidates.Count, excludedStrongCards.Count, string.Join("、", excludedStrongCards)));
        if (starterCandidates.Count > 0)
        {
            var starterHero = starterCandidates[SysRandom.Range(0, starterCandidates.Count)];
            if (cards.ContainsKey(starterHero.Id))
                cards[starterHero.Id]++;
            else
                cards[starterHero.Id] = 1;
            GameLog.Debug(string.Format(
                "[开局发卡] pid={0} 随机到：{1}(id={2}, 阵营={3}, 总属性={4})",
                pid, starterHero.Name, starterHero.Id, HeroScenario.GetSide(starterHero), starterHero.Atk + starterHero.Ap));
            // 开局发的随机卡直接上阵（场上英雄少于上限时）
            AutoEquipBoughtHero(starterHero.Id);
        }
        else
        {
            GameLog.Warn("[开局发卡] pid=" + pid + " 没有符合条件的弱卡可发");
        }
    }

    // init 和 load时候都会调用
    public void SetPlayerData()
    {
        playerConfig = PlayerConfig.GetConfig(playerId);
        lineColor = ColorUtility.TryParseHtmlString(playerConfig.Colorstr, out lineColor) ? lineColor : Color.white;
    }

    public void UpdateView()
    {
        playerNameText.text = playerName;        
        playerLevelText.text = level.ToString();
        playerImage.sprite = Resources.Load<Sprite>(imgPath);
        goldText.text = gold.ToString();
        resultText.text = mark.ToString();
        playerBgImg.color = lineColor;
        // mark≤0 的玩家不显示（生命耗尽即淘汰）
        ApplyEliminatedState();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        // 战斗中点头像只用于切镜头，不走商店的选中清除逻辑
        if (WorldManager.Instance != null && WorldManager.Instance.IsBattleActive)
            return;
        if(CardShopManager.Instance != null)
            CardShopManager.Instance.QuickView(-1);
    }    

    public void OnPointerDown(PointerEventData eventData)
    {
        // 战斗中点玩家头像：平滑切到该玩家的战斗区域
        if (WorldManager.Instance != null && WorldManager.Instance.IsBattleActive)
        {
            WorldManager.Instance.FocusPlayer(pid);
            return;
        }

        if(CardShopManager.Instance != null)
            CardShopManager.Instance.QuickView(pid);

        if(PanelManager.Instance != null)
            PanelManager.Instance.SendSignal("SelectPlayer", "", pid);
    }

    public void AddGold(int g)
    {
        if(g <= 0)
         throw new ArgumentException("Gold must be greater than 0");

        gold += g;
        goldText.text = gold.ToString();
    }

    public void SubGold(int g, bool isHero)
    {
        gold -= g;
        goldText.text = gold.ToString();

        if(isHero)
            goldCostHero += g;
        else
            goldCostItem += g;
    }
    
    public void RoundGold(int g)
    {
        g += GetItemPAttr("roundgold");
        g += GetFriendGold();
        g += DivinationManager.GetRoundGoldBonus(this);
        AddGold(g);
    }

    // 好友羁绊·每回合金币（「济」组，技能为Dumb，金币在回合发钱时按上阵阵容结算）：
    // 遍历上阵阵容统计属于该好友组的英雄数，每名+1金；至少 FriendGoldMinCount(2) 人才生效，1人不成团
    private int GetFriendGold()
    {
        if (battleCards == null)
            return 0;

        int count = 0;
        foreach (int cardId in battleCards)
        {
            if (cardId <= 0 || !ConfigManager.IsHeroCard(cardId))
                continue;
            var relIds = ConfigManager.GetHeroFriendInfo(cardId);
            if (relIds == null)
                continue;
            foreach (int relId in relIds)
            {
                var relCfg = HeroFriendConfig.GetConfig(relId);
                if (relCfg == null || relCfg.SkillId != GameConst.FriendGoldSkillSname)
                    continue;
                // 同一英雄可能属于多个关系组，只计一次
                count++;
                break;
            }
        }
        if (count < GameConst.FriendGoldMinCount)
            return 0;

        int bonus = GetFriendGoldBonus(count);
        GameLog.Debug($"每回合金币：玩家{pid}上阵{count}人，获得{bonus}金");
        return bonus;
    }

    // 每回合金币 = 济世技能(济)对应等级(济组在场人数)的 Strength2 key "gold"（配置驱动，不再硬编码 FriendGoldPerMember）
    private int GetFriendGoldBonus(int count)
    {
        int lv = count - 1; // 济组在场人数→技能等级（2人Lv1…6人Lv5）
        if (lv < 1) lv = 1;
        if (lv > 5) lv = 5;
        var goldCfg = ConfigManager.GetSkillConfig(GameConst.FriendGoldSkillSname, lv);
        if (goldCfg == null)
        {
            GameLog.Error($"济世技能配置缺失: Sname={GameConst.FriendGoldSkillSname} Lv={lv}，回退每名+1");
            return count * GameConst.FriendGoldPerMember;
        }
        return (int)ConfigManager.GetSlotValue(goldCfg.Strength2, "gold");
    }

    public void OnEra(int era)
    {
        nextSkip = false;
    }

    public void OnBattleBegin()
    {
    }

    public void SetRoundOver(bool isOver)
    {
        roundOverImg.gameObject.SetActive(isOver);
    }

    // 道具是否可对指定英雄卡使用：
    // 1) ItemConfig.LimitSkillSname 非空时，目标英雄需属于该技能的好友羁绊组（如万民书限定「仁」）
    // 2) 经验消耗品（tpexp）：英雄卡满级(Lv5)、未持有或品质超过上限(1~3)时不可使用
    public bool CanUseItemToHero(int heroId, int itemId)
    {
        var itemCfg = ItemConfig.GetConfig(itemId);
        if (itemCfg == null)
            return false;

        if (!ConfigManager.HeroHasFriendSkill(heroId, itemCfg.LimitSkillSname))
            return false;

        // 礼盒道具不能装备/直接作用到英雄，点击在背包中打开选择面板
        if (GiftBoxManager.IsGiftBoxEffect(itemCfg.Effect))
            return false;

        if (itemCfg.Effect == "tpexp" || itemCfg.Effect == "tpexp2")
        {
            int exp;
            if (!cards.TryGetValue(heroId, out exp) || HeroSelectionTool.IsHeroCardMaxLevel(exp))
                return false;
            int quality = HeroScenario.GetQuality(heroId);
            if (itemCfg.Effect == "tpexp2")
            {
                // 高级版：仅限品质3~5（蓝/紫/紫金）
                if (quality < GameConst.ExpItemHighMinHeroQuality || quality > GameConst.ExpItemHighMaxHeroQuality)
                    return false;
            }
            else if (quality < 1 || quality > GameConst.ExpItemMaxHeroQuality)
                return false;
        }
        return true;
    }

    public bool UseItemToHero(int heroId, int itemId)
    {
        GameLog.Debug($"UseItemToHero {heroId} {itemId}");

        if (!CanUseItemToHero(heroId, itemId))
        {
            var failCfg = ItemConfig.GetConfig(itemId);
            if (failCfg == null)
                GameLog.Error($"道具使用失败：道具配置不存在 itemId={itemId}");
            else if (failCfg.Effect == "tpexp" || failCfg.Effect == "tpexp2")
            {
                int quality = HeroScenario.GetQuality(heroId);
                if (failCfg.Effect == "tpexp2")
                {
                    if (quality < GameConst.ExpItemHighMinHeroQuality || quality > GameConst.ExpItemHighMaxHeroQuality)
                        GameLog.Warn($"道具{itemId}使用失败：英雄{heroId}品质{quality}超出允许范围{GameConst.ExpItemHighMinHeroQuality}~{GameConst.ExpItemHighMaxHeroQuality}，已取消");
                    else
                        GameLog.Warn($"道具{itemId}使用失败：英雄{heroId}未持有或已满级，无法增加经验，已取消");
                }
                else if (quality < 1 || quality > GameConst.ExpItemMaxHeroQuality)
                    GameLog.Warn($"道具{itemId}使用失败：英雄{heroId}品质{quality}超出允许范围1~{GameConst.ExpItemMaxHeroQuality}，已取消");
                else
                    GameLog.Warn($"道具{itemId}使用失败：英雄{heroId}未持有或已满级，无法增加经验，已取消");
            }
            else
                GameLog.Warn($"道具{itemId}限定了使用对象：仅可对拥有技能「{failCfg.LimitSkillSname}」的英雄使用，heroId={heroId} 不满足，已取消");
            return false;
        }

        var itemCfg = ItemConfig.GetConfig(itemId);
        if (itemCfg.Effect == "tpexp")
            cards[heroId] += 1; // 原版经验消耗品：+1 经验（满级已在上方拦截）
        else if (itemCfg.Effect == "tpexp2")
            cards[heroId] += GameConst.ExpItemHighGain; // 高级版经验消耗品：+1 经验（品质3~5）
        else
            AddAttrAddon(heroId, HeroSelectionTool.GetCardAttr(this, itemId, 1));
        RemoveCard(itemId, 1);
        return true;
    }

    // 代友道具装备限制：
    // 1) 英雄本身已属于该羁绊组时不可装备（否则自己会重复计算为2人）
    // 2) 同一英雄每种代友道具只能装备1件
    public bool IsFriendProxyEquipBlocked(int heroId, ItemConfig itemCfg)
    {
        if (itemCfg == null || itemCfg.Effect != CombatConst.FriendProxyItemEffect)
            return false;
        if (ConfigManager.HeroHasFriendSkill(heroId, itemCfg.RefSkillSname))
            return true;
        return GetItemIdsOnHero(heroId).Contains(itemCfg.Id);
    }

    // 装备到英雄的空槽：没有空槽或没有多余副本时返回false（不替换已有装备）
    public bool Equip(int heroId, int itemId)
    {
        if (ItemConfig.HasConfig(itemId) && IsFriendProxyEquipBlocked(heroId, ItemConfig.GetConfig(itemId)))
            return false;

        // 已装备数量不能超过持有数量（同id装备多件可分别装备）
        int owned = GetItemCount(itemId);
        if (GetEquippedCount(itemId) >= owned)
            return false;
        if (GetHeroEquippedCount(heroId) >= MaxEquipSlots)
            return false; // 没有空槽

        // 找一件背包中的该道具实例（HeroId==0）装到英雄上
        foreach (var slot in items)
        {
            if (slot.ItemId == itemId && slot.HeroId == 0)
            {
                slot.HeroId = heroId;
                return true;
            }
        }
        return false; // 没有空闲副本可装备
    }

    // 脱下英雄身上所有装备：返回脱下的装备数量，0表示没有装备
    // 卸下的装备记录移到 items 列表末尾（背包物品区按 items 顺序显示，保证解除的装备出现在道具列表最后）
    public int UnwearAllEquips(int heroId)
    {
        var equips = items.Where(s => s.HeroId == heroId).ToList();
        int count = equips.Count;
        if (count > 0)
        {
            items.RemoveAll(s => s.HeroId == heroId);
            foreach (var slot in equips)
                slot.HeroId = 0; // 回背包
            items.AddRange(equips); // 保持原相对顺序追加到末尾
        }
        return count;
    }

    // 统计某道具的持有总数（含已装备与背包中的全部实例）
    public int GetItemCount(int itemId)
    {
        int count = 0;
        foreach (var slot in items)
        {
            if (slot.ItemId == itemId)
                count++;
        }
        return count;
    }

    // 某道具有多少在背包中的空闲副本（未装备，可支配）
    public int GetItemFreeCount(int itemId)
    {
        int count = 0;
        foreach (var slot in items)
        {
            if (slot.ItemId == itemId && slot.HeroId == 0)
                count++;
        }
        return count;
    }

    // 消耗指定数量的背包空闲道具（未装备副本），数量不足返回 false
    public bool ConsumeFreeItems(int itemId, int count)
    {
        if (count <= 0)
            return true;
        if (GetItemFreeCount(itemId) < count)
            return false;
        for (int i = 0; i < count; i++)
        {
            for (int k = items.Count - 1; k >= 0; k--)
            {
                if (items[k].ItemId == itemId && items[k].HeroId == 0)
                {
                    items.RemoveAt(k);
                    break;
                }
            }
        }
        return true;
    }

    // 该装备已被装备的数量（跨所有英雄统计）
    public int GetEquippedCount(int itemId)
    {
        int count = 0;
        foreach (var slot in items)
        {
            if (slot.ItemId == itemId && slot.HeroId != 0)
                count++;
        }
        return count;
    }

    // 某英雄当前已装备的物品数量
    public int GetHeroEquippedCount(int heroId)
    {
        int count = 0;
        foreach (var slot in items)
        {
            if (slot.HeroId == heroId)
                count++;
        }
        return count;
    }

    // 某英雄当前装备的所有物品 id（按装备顺序）
    public List<int> GetItemIdsOnHero(int heroId)
    {
        List<int> ids = new List<int>();
        foreach (var slot in items)
        {
            if (slot.HeroId == heroId)
                ids.Add(slot.ItemId);
        }
        return ids;
    }

    // 移除指定数量的某道具实例（优先移除背包副本，不足再移除已装备的）；用于合成/消耗
    private void RemoveItemInstances(int itemId, int count)
    {
        // pass 0 只删背包副本，pass 1 删已装备副本
        for (int pass = 0; pass < 2 && count > 0; pass++)
        {
            for (int i = items.Count - 1; i >= 0 && count > 0; i--)
            {
                var slot = items[i];
                if (slot.ItemId != itemId)
                    continue;
                if (pass == 0 && slot.HeroId != 0)
                    continue;
                items.RemoveAt(i);
                count--;
            }
        }
    }

    // 布阵：返回是否成功，失败原因写入 failReason（布阵格越界/该格被小兵占用/超出上阵上限）
    public bool SetBattlePos(int heroId, int pos, out string failReason)
    {
        failReason = null;

        // 可在5x5布阵图的任意格子自由摆放
        if(pos < 0 || pos >= GameConst.FormationCellCount)
        {
            GameLog.Warn($"SetBattlePos: 布阵格越界 pos={pos}");
            failReason = "超出布阵范围";
            return false;
        }
        // 目标格已被小兵占用则不可布阵英雄
        if(ConfigManager.IsSoldierUnit(battleCards[pos]))
        {
            failReason = "该格已被小兵占用";
            return false;
        }

        // 目标格已有英雄 = 替换操作（旧英雄回背包），不受上限限制
        bool isReplace = battleCards[pos] > 0 && ConfigManager.IsHeroCard(battleCards[pos]);
        bool isMoving = false;
        for(int i = 0; i < battleCards.Length; i++)
        {
            if(battleCards[i] == heroId)
            {
                isMoving = true;
                break;
            }
        }
        // 替换或移动已上阵英雄不受上限限制；新英雄上空格才检查上限
        if(!isReplace && !isMoving)
        {
            int heroCount = 0;
            for(int i = 0; i < battleCards.Length; i++)
            {
                if(battleCards[i] > 0 && ConfigManager.IsHeroCard(battleCards[i]))
                    heroCount++;
            }
            if(heroCount >= GetSlotCount())
            {
                failReason = $"上阵已满({GetSlotCount()}个)，升级玩家等级可解锁更多格子";
                return false;
            }
        }
        for(int i = 0; i < battleCards.Length; i++)
        {
            if(battleCards[i] == heroId)
            {
                battleCards[i] = 0;
                break;
            }
        }
        battleCards[pos] = heroId;
        return true;
    }

    // 布阵格之间交换单位（英雄/小兵自由交换，数量守恒）
    public void SwapBattleUnits(int fromPos, int toPos)
    {
        if(fromPos < 0 || fromPos >= GameConst.FormationCellCount || toPos < 0 || toPos >= GameConst.FormationCellCount)
            return;
        if(fromPos == toPos)
            return;
        var tmp = battleCards[fromPos];
        battleCards[fromPos] = battleCards[toPos];
        battleCards[toPos] = tmp;
    }

    // sellCount<=0 表示全部卖出（英雄整组）；物品每格一件，传入1只卖一件
    public void SellCard(int cardId, int sellCount = 0)
    {
        var isHeroCard = ConfigManager.IsHeroCard(cardId);
        if (!isHeroCard)
        {
            GameLog.Warn($"物品不可出售 cardId={cardId}，仅掉落获得");
            return;
        }
        var price = HeroSelectionTool.GetPrice(HeroConfig.GetConfig(cardId));

        var count = cards.TryGetValue(cardId, out var owned) ? owned : 0;
        if (sellCount > 0)
            count = Math.Min(sellCount, count);
        // 卖卡公式：按原价×数量计总，总价<=5 全额返还，否则扣除税金(totalValue-1)/5；
        // 持有玉如意（Effect=sellhigh，放在仓库即生效，无需装备）且税金>2时返还一半税金（向下取整）
        var gold = GetSellGold(price, count, HasItemByEffect("sellhigh"));
        AddGold(gold);
        RemoveCard(cardId, count);

        // 英雄卡整组卖完后，把它身上的装备脱回背包：
        // AI 卖卡没有背包界面帮你先卸装备，不处理会挂在不存在的英雄上（看起来装备变少、也无法再装备给其他英雄）
        if (!cards.ContainsKey(cardId))
            UnwearAllEquips(cardId);
    }

    /// <summary>
    /// 回收"装备所属英雄已不在收藏中"的装备回背包（HeroId 归零）。
    /// 用于卖英雄/旧存档等场景兜底，避免装备挂在已不存在的英雄上而永久失效。返回回收件数。
    /// </summary>
    public int ReclaimOrphanEquips()
    {
        if (items == null || items.Count == 0)
            return 0;

        int reclaimed = 0;
        foreach (var slot in items)
        {
            if (slot.HeroId != 0 && !cards.ContainsKey(slot.HeroId))
            {
                slot.HeroId = 0;
                reclaimed++;
            }
        }
        if (reclaimed > 0)
            GameLog.Info($"玩家{pid} 回收{reclaimed}件装备回背包（原装备英雄已不存在）");
        return reclaimed;
    }

    // 卖卡返还金币（SellCard 与 AI 卖卡凑钱判定共用同一公式，避免两处口径分叉）
    // refundHalfTax：持有玉如意(sellhigh)时传 true —— 税金额>2时返还一半税金（向下取整）
    public static int GetSellGold(int price, int count, bool refundHalfTax = false)
    {
        if (price <= 0 || count <= 0)
            return 0;
        int totalValue = price * count;
        if (totalValue <= 5)
            return totalValue;
        int tax = (totalValue - 1) / 5;
        if (refundHalfTax && tax > 2)
            tax -= tax / 2;
        return totalValue - tax;
    }

    private void RemoveCard(int cardId, int count)
    {
        var isHeroCard = ConfigManager.IsHeroCard(cardId);
        if (isHeroCard)
        {
            if(cards.ContainsKey(cardId))
            {
                cards[cardId] -= count;
                if(cards[cardId] <= 0)
                    cards.Remove(cardId);
                else
                    return;
            }
        }
        else
        {
            // 物品：逐实例移除（优先背包副本，不足再移除已装备的），移除已装备即同时取消其装备关系
            RemoveItemInstances(cardId, count);
        }
        for (int i = 0; i < battleCards.Length; i++)
        {
            if (battleCards[i] == cardId)
            {
                battleCards[i] = 0;
                break;
            }
        }
    }

    public int GamePlayed()
    {
        return winCount + loseCount;

    }
    
    // Update is called once per frame
    void Update()
    {
        // 现有的闪烁逻辑
        if (isOnTurn)
        {
            if (targetImage != null)
            {
                timer += Time.deltaTime;
                // 使用正弦函数计算插值因子，范围在 0 到 1 之间
                float t = (Mathf.Sin((timer / blinkDuration) * Mathf.PI * 2f) + 1f) / 2f;
                // 根据插值因子在 startColor 和 endColor 之间做差值
                targetImage.color = Color.Lerp(startColor, endColor, t);
                // 重置计时器，让其循环
                timer %= blinkDuration;
            }
        }
        else
        {
            if(targetImage != null)
            {
                if(targetImage.color != SysColor.Player.DeadBg)
                {
                    targetImage.color = SysColor.Player.DeadBg;
                }
            }
        }
    }

    public bool BuyCard(CardViewControl ctr, int cardId, bool isHero, int price)
    {
        if (gold < price)
            return false;

        // 满级(5级)英雄卡不再提供经验：禁止继续购买（人类与 AI 同一入口，AI 据此跳过本回合）
        if (isHero && cards.TryGetValue(cardId, out int curExp) && HeroSelectionTool.IsHeroCardMaxLevel(curExp))
        {
            GameLog.Warn($"英雄 cardId={cardId} 已满级(Lv{HeroSelectionTool.MaxHeroCardLevel})，买卡不再获得经验，无法购买");
            return false;
        }

        // 背包英雄卡上限：新英雄（尚未拥有）会占用一个卡位，达到上限不能再买
        if (isHero && !cards.ContainsKey(cardId) && GetHeroCardList().Count >= GameConst.PlayerMaxHeroCards)
        {
            GameLog.Warn($"英雄背包已满({GameConst.PlayerMaxHeroCards}张)，无法购买新英雄 cardId={cardId}");
            return false;
        }

        SubGold(price, isHero);
        int oldExp = 0;
        if (isHero && cards.TryGetValue(cardId, out int exp))
        {
            oldExp = exp;
            cards[cardId] = exp + 1;
        }
        else if (isHero)
        {
            cards[cardId] = 1;
        }
        else
        {
            // 物品不参与商店购买（仅掉落获得），此处不会执行
            GameLog.Warn($"物品不参与商店购买 cardId={cardId}");
        }
        if (isHero)
        {
            // 占卜：下个英雄直接升星（锻造挚友/挑个好伙计）、升至3星发金（数星星）
            DivinationManager.OnBuyCard(this, cardId, oldExp, cards[cardId]);
            boughtThisShopCards.Add(cardId); // 当回合买入的新卡当回合不卖
        }
        // AI 买卡默认后台结算不播音效；需要给人类展示 AI 选牌过程时正常播放
        if (!isAI || CardShopManager.AiPresentationVisible)
            GameManager.Instance.PlaySound("Sounds/gold");
        // 可见卡位才需要置灰/飞卡动画；AI 独立商店（隐藏商店，无卡位）跳过 UI 表现
        if (ctr != null)
            ctr.OnSold(this);

        // 购买英雄卡后自动上阵：场上英雄数少于当前上限时，把新英雄放到空闲英雄格
        if (isHero)
        {
            AutoEquipBoughtHero(cardId);
            // AI买完英雄后：背包里还有空余装备就立刻给最强英雄补满（方法内部只对 AI 生效）
            AutoEquipItems();
            // 阵容变化后重算商店特效层，亮起现在仍满足自动上阵的英雄卡
            if (CardShopManager.Instance != null)
                CardShopManager.Instance.OnShow();
        }

        return true;
    }

    // 购买英雄卡自动上阵：已在场上或场上英雄达到上限则不处理，否则放到第一个空闲英雄格
    private void AutoEquipBoughtHero(int heroId)
    {
        if (!CanAutoEquipHero(heroId))
            return;
        foreach (int pos in GetActiveHeroCells())
        {
            if (battleCards[pos] == 0)
            {
                battleCards[pos] = heroId;
                GameLog.Debug($"购买英雄 {heroId} 自动上阵到格子 {pos}");
                return;
            }
        }
    }

    // 该英雄是否满足自动上阵条件：已在场上（购买重复卡升星）或场上英雄达到上限则不满足
    public bool CanAutoEquipHero(int heroId)
    {
        if (battleCards == null)
            return false;
        for (int i = 0; i < battleCards.Length; i++)
        {
            if (battleCards[i] == heroId)
                return false; // 已上阵
        }
        int heroCount = 0;
        for (int i = 0; i < battleCards.Length; i++)
        {
            if (battleCards[i] > 0 && ConfigManager.IsHeroCard(battleCards[i]))
                heroCount++;
        }
        return heroCount < GetSlotCount();
    }

    public List<int> GetHeroCardList()
    {
        List<int> heroCardList = new List<int>();
        foreach (int cardId in cards.Keys)
        {
            if(ConfigManager.IsHeroCard(cardId))
                heroCardList.Add(cardId);
        }
        return heroCardList;
    }

    public List<int> GetItemList(string effectName)
    {
        List<int> itemCardList = new List<int>();
        foreach (var slot in items)
        {
            var itemCfg = ItemConfig.GetConfig(slot.ItemId);
            if (itemCfg == null || itemCfg.Effect != effectName)
                continue;
            if (!itemCardList.Contains(slot.ItemId))
                itemCardList.Add(slot.ItemId);
        }
        return itemCardList;
    }

    // 玩家级道具属性合计（pattr）：遍历全部道具实例（含背包/仓库与已装备），放仓库即生效，无需装备
    public int GetItemPAttr(string attrName)
    {
        int attrVal = 0;
        foreach (int itemId in GetItemList("pattr"))
        {
            var itemCfg = ItemConfig.GetConfig(itemId);
            if (itemCfg == null)
                continue;
            foreach (var bonus in JobLinkManager.ParseBonuses(itemCfg.Attrs))
            {
                if (bonus.Attr == attrName)
                    attrVal += (int)bonus.Value;
            }
        }
        return attrVal;
    }

    // 已装备道具的士兵生命加成（soldierHp，如虎王重甲）：只统计穿在英雄身上的 attr 装备，同id多件各自生效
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

    // 是否持有指定效果的道具：遍历全部道具实例，放仓库（背包）即生效，不要求装备
    public bool HasItemByEffect(string effectName)
    {
        foreach (var slot in items)
        {
            var itemCfg = ItemConfig.GetConfig(slot.ItemId);
            if (itemCfg != null && itemCfg.Effect == effectName)
                return true;
        }
        return false;
    }

    public void AutoSetBattleCard()
    {
        // 复用 GetBattleCardList(true) 的 RearrangePos 逻辑：英雄填到中间9格(HeroCells)
        var strongCardIds = GetBattleCardList(true);
        battleCards = new int[GameConst.FormationCellCount];
        for(int i = 0; i < strongCardIds.Count && i < GameConst.FormationCellCount; i++)
        {
            battleCards[i] = strongCardIds[i] == null ? 0 : strongCardIds[i].Item1;
        }
        EnsureSoldierCells();
    }

    public List<Tuple<int, int>> GetBattleCardList(bool isTest = false)
    {
        if(!isTest && !isAI && battleCards.Any(c => c > 0 && ConfigManager.IsHeroCard(c)))
        {
            // 返回长度25的列表，索引=布阵格位置(null=空位)，供战斗按格子坐标生成
            var cardList = new List<Tuple<int, int>>(new Tuple<int, int>[GameConst.FormationCellCount]);
            for(int i = 0; i < battleCards.Length; i++)
            {
                if (battleCards[i] > 0 && ConfigManager.IsHeroCard(battleCards[i]))
                {
                    var heroConfig = HeroConfig.GetConfig(battleCards[i]);
                    cardList[i] = new Tuple<int, int>(battleCards[i], HeroSelectionTool.GetCardLevel(cards[heroConfig.Id], true));
                }
            }

            UpdateFightMark(cardList.Where(x => x != null).ToList());
            return cardList;
        }
        var strongCardIds = GetStrongCardList(GetSlotCount());        
        if(isAI)
            AutoCheckItem(strongCardIds);
        if(!isTest)
            UpdateFightMark(strongCardIds);
        var results = RearrangePos(strongCardIds, GameConst.FormationCellCount);

        if (isAI)
        {
            //把results保存到battleCards（随后补默认小兵）
            battleCards = new int[GameConst.FormationCellCount];
            for (int i = 0; i < results.Count; i++)
                battleCards[i] = results[i] == null ? 0 : results[i].Item1;
            EnsureSoldierCells();
        }

        return results;
    }


    // 按总战力(价格×卡等级)降序取前count张英雄卡；
    // AI 玩家先把预设名单内的卡全部放上去（按战力降序占位），剩余名额再按战力补，保证名单卡不被高价杂卡挤出
    public List<Tuple<int, int>> GetStrongCardList(int count)
    {
        List<Tuple<int, int>> sortDataList = new List<Tuple<int, int>>();
        var presetCards = isAI ? fixCards : null;

        foreach (int cardId in cards.Keys)
        {
            if (!ConfigManager.IsHeroCard(cardId))
                continue;         

            var heroConfig = HeroConfig.GetConfig(cardId);
            var heroPrice = HeroSelectionTool.GetPrice(heroConfig);

            float weight = heroPrice * HeroSelectionTool.GetCardLevel(cards[cardId], true);
            // 预设阵容：名单内的卡强制优先上阵（拿了就上，不卖）
            // 预设卡由下方"先占位"逻辑保证上阵，不再做加权
            sortDataList.Add(new Tuple<int, int>(cardId, Mathf.RoundToInt(weight)));
        }

        sortDataList.Sort((a, b) => b.Item2.CompareTo(a.Item2));

        List<Tuple<int, int>> results = new List<Tuple<int, int>>();
        if (presetCards != null)
        {
            // 预设卡先占位（拿了就上），队内仍按战力降序
            foreach (var item in sortDataList)
            {
                if (results.Count >= count)
                    break;
                if (presetCards.Contains(item.Item1))
                    results.Add(new Tuple<int, int>(item.Item1, HeroSelectionTool.GetCardLevel(cards[item.Item1], true)));
            }
        }

        // 剩余名额按战力降序补
        foreach (var item in sortDataList)
        {
            if (results.Count >= count)
                break;
            if (results.Exists(r => r.Item1 == item.Item1))
                continue;
            results.Add(new Tuple<int, int>(item.Item1, HeroSelectionTool.GetCardLevel(cards[item.Item1], true)));
        }

        return results;
    }

    private void AutoCheckItem(List<Tuple<int, int>> results)
    {
        var attrItemList = GetItemList("attr");

        if(attrItemList.Count == 0)
            return;

        for(int i = 0; i < results.Count; i++)
        {
            // 主属性只看 Atk（ap 已改为百分比加成语义，不参与面板短板评估）
            // 每个英雄最多装备3件，逐槽选择最优装备
            for(int slot = 0; slot < 3 && attrItemList.Count > 0; slot++)
            {
                // 初始化最高得分和对应装备ID
                int maxScore = int.MinValue;
                int bestItemId = -1;

                foreach(var itemId in attrItemList)
                {
                    var itemCfg = ItemConfig.GetConfig(itemId);
                    // 属性加成走 Attrs：取第一条加成做主属性（attr 装备均为 atk/ap 单条配置）
                    var itemBonuses = JobLinkManager.ParseBonuses(itemCfg.Attrs);
                    if (itemBonuses.Count == 0)
                        continue;
                    var firstAttr = itemBonuses[0];
                    float score = firstAttr.Value * HeroSelectionTool.GetCardLevel(GetItemCount(itemId), false); //乘上数量

                    // atk 装备按最大属性加权；ap 装备保持基础分（不再按短板高估）
                    if (firstAttr.Attr == "atk")
                        score *= 1.2f;

                    // 更新最高得分和对应装备ID
                    if (score > maxScore)
                    {
                        maxScore = (int)score;
                        bestItemId = itemId;
                    }
                }

                if (bestItemId < 0)
                    break;

                Equip(results[i].Item1, bestItemId);

                attrItemList.Remove(bestItemId);
            }

            if(attrItemList.Count == 0)
                break;
        }
    }

    // AI每回合进商店时：背包里未装备的合成材料装备，随机两两合成高级装备（配方来自 ItemCombineConfig），只对 AI 生效
    // 反复合成直到没有可成立的配方为止（剩余材料留给装备环节）
    public void AutoCombineItems()
    {
        if (!isAI)
            return;

        int combineCount = 0;
        while (true)
        {
            // 当前背包里未装备的道具实例（同 id 多件各算一份）
            var freeIds = items.Where(slot => slot.HeroId == 0).Select(slot => slot.ItemId).ToList();

            // 筛出材料齐备的配方（同 id 作两侧时需同时满足两份数量）
            var feasibleRecipes = new List<ItemCombineConfig>();
            foreach (var rcp in ItemCombineConfig.ConfigList)
            {
                if (rcp.ItemA == rcp.ItemB)
                {
                    if (freeIds.Count(id => id == rcp.ItemA) >= rcp.ItemAcount + rcp.ItemBcount)
                        feasibleRecipes.Add(rcp);
                }
                else if (freeIds.Count(id => id == rcp.ItemA) >= rcp.ItemAcount &&
                         freeIds.Count(id => id == rcp.ItemB) >= rcp.ItemBcount)
                {
                    feasibleRecipes.Add(rcp);
                }
            }

            if (feasibleRecipes.Count == 0)
                break;

            var pick = feasibleRecipes[SysRandom.Range(0, feasibleRecipes.Count)];
            if (!CombineTwoItems(pick.ItemA, pick.ItemB))
                break; // 防御性退出，避免合成失败时死循环
            combineCount++;
        }

        if (combineCount > 0)
            GameLog.Info($"AI自动合成：{playerConfig.Name} 合成{combineCount}件高级装备");
    }

    // AI进商店/买英雄时自动穿戴
    // 仅 Effect=="attr"（属性装备）与 "friendrep"（代友道具）可穿戴（pattr/sellhigh 为玩家级道具，不占用英雄装备槽）；只对 AI 生效
    // 分配规则：待装备道具按品质从高到低逐件分配，先看培养度（等级+exp）最高的3个英雄、按职业偏好属性第1位→第3位找匹配的空槽，
    // 都不匹配再把候选扩到第4个英雄往后继续比；全部英雄都没有匹配属性时，兜底发给有空槽的最强英雄
    public void AutoEquipItems()
    {
        if (!isAI)
            return;

        // 兜底：先把挂在已不存在英雄上的装备收回背包，避免历史卖卡留下的装备永久失效
        ReclaimOrphanEquips();

        var freeItemIds = items
            .Where(slot => slot.HeroId == 0)
            .Select(slot => slot.ItemId)
            .Where(itemId => ItemConfig.HasConfig(itemId)
                             && (ItemConfig.GetConfig(itemId).Effect == "attr"
                                 || ItemConfig.GetConfig(itemId).Effect == CombatConst.FriendProxyItemEffect))
            .OrderByDescending(itemId => ItemConfig.GetConfig(itemId).Quality)
            .ToList();

        if (freeItemIds.Count == 0)
            return;

        // 候选英雄：全部英雄卡按培养度降序（GetCardLevel 单调于 exp，"等级+exp"等价于按 exp 降序）
        var heroOrder = GetHeroCardList().OrderByDescending(cardId => cards[cardId]).ToList();
        if (heroOrder.Count == 0)
            return;

        int equippedCount = 0;
        foreach (int itemId in freeItemIds)
        {
            int heroId = FindEquipHero(heroOrder, itemId);
            if (heroId == 0)
                continue; // 所有英雄装备槽都满了
            if (!Equip(heroId, itemId))
                continue;
            equippedCount++;
        }

        if (equippedCount > 0)
            GameLog.Info($"AI自动装备：{playerConfig.Name} 装备{equippedCount}件");
    }

    // AI进商店时自动使用消耗品：背包中未使用的属性/经验消耗品（tpattr/tpexp）按培养度优先挑英雄使用；只对 AI 生效
    public void AutoUseItems()
    {
        if (!isAI)
            return;

        // 礼盒道具：AI 自动按候选随机选一个打开，避免长期滞留在背包
        GiftBoxManager.AutoOpenForAI(this);

        var freeItemIds = items
            .Where(slot => slot.HeroId == 0)
            .Select(slot => slot.ItemId)
            .Where(itemId => ItemConfig.HasConfig(itemId)
                             && (ItemConfig.GetConfig(itemId).Effect == "tpattr"
                                 || ItemConfig.GetConfig(itemId).Effect == "tpexp"
                                 || ItemConfig.GetConfig(itemId).Effect == "tpexp2"))
            .ToList();

        if (freeItemIds.Count == 0)
            return;

        // 候选英雄：全部英雄卡按培养度降序（GetCardLevel 单调于 exp，"等级+exp"等价于按 exp 降序）
        var heroOrder = GetHeroCardList().OrderByDescending(cardId => cards[cardId]).ToList();
        if (heroOrder.Count == 0)
            return;

        int usedCount = 0;
        foreach (int itemId in freeItemIds)
        {
            var itemCfg = ItemConfig.GetConfig(itemId);
            string mainAttr = itemCfg == null ? "" : itemCfg.MainAttr;

            // 经验消耗品：优先给品质最高的可用英雄，同品质取培养度(exp)最高的
            int heroId;
            if (itemCfg != null && (itemCfg.Effect == "tpexp" || itemCfg.Effect == "tpexp2"))
            {
                heroId = 0;
                int bestQuality = 0;
                foreach (int h in heroOrder)
                {
                    if (!CanUseItemToHero(h, itemId))
                        continue;
                    var heroCfg = HeroConfig.GetConfig(h);
                    int quality = HeroScenario.GetQuality(heroCfg);
                    // heroOrder 已按 exp 降序，同品质只保留第一个即为该品质下经验最高的
                    if (quality > bestQuality)
                    {
                        bestQuality = quality;
                        heroId = h;
                    }
                }
            }
            else
            {
                // 优先挑职业偏好属性匹配且满足使用限制的英雄，其次培养度最高的可用英雄
                heroId = heroOrder.Find(h => CanUseItemToHero(h, itemId)
                                             && (string.IsNullOrEmpty(mainAttr) || IsAttrPreferred(h, mainAttr)));
                if (heroId == 0)
                    heroId = heroOrder.Find(h => CanUseItemToHero(h, itemId));
            }
            if (heroId == 0)
                continue; // 无可用英雄（如万民书限定「仁」且场上没有仁英雄）
            if (!UseItemToHero(heroId, itemId))
                continue;
            usedCount++;
        }

        if (usedCount > 0)
            GameLog.Info($"AI自动使用道具：{playerConfig.Name} 使用{usedCount}件");
    }

    // 英雄职业偏好属性顺序表（EquipAttr）中是否包含该属性，用于消耗品挑选目标英雄
    private bool IsAttrPreferred(int heroId, string attr)
    {
        var heroCfg = HeroConfig.GetConfig(heroId);
        if (heroCfg == null)
            return false;
        var jobCfg = ConfigManager.GetJobConfig(heroCfg.Job);
        return jobCfg != null && jobCfg.EquipAttr != null && Array.IndexOf(jobCfg.EquipAttr, attr) >= 0;
    }

    // 为一件装备挑英雄：第一梯队=培养度最高的3个英雄，第二梯队=第4个往后，两梯队内都按职业偏好属性第1位→第3位比对；
    // 都没有匹配时兜底取第一个有空槽的英雄（培养度高的优先），返回0表示无空槽可用
    private int FindEquipHero(List<int> heroOrder, int itemId)
    {
        var itemCfg = ItemConfig.GetConfig(itemId);
        string mainAttr = itemCfg == null ? "" : itemCfg.MainAttr;

        // 代友道具：跳过已属于该羁绊组、已装同款道具的英雄，按培养度优先找有空槽的
        if (itemCfg != null && itemCfg.Effect == CombatConst.FriendProxyItemEffect)
        {
            foreach (int heroId in heroOrder)
            {
                if (GetHeroEquippedCount(heroId) < MaxEquipSlots && !IsFriendProxyEquipBlocked(heroId, itemCfg))
                    return heroId;
            }
            return 0;
        }

        for (int attrIdx = 0; attrIdx < EquipAttrSlotCount; attrIdx++)
        {
            for (int i = 0; i < Math.Min(EquipTopHeroCount, heroOrder.Count); i++)
            {
                if (IsEquipAttrMatch(heroOrder[i], mainAttr, attrIdx))
                    return heroOrder[i];
            }
        }

        for (int attrIdx = 0; attrIdx < EquipAttrSlotCount; attrIdx++)
        {
            for (int i = EquipTopHeroCount; i < heroOrder.Count; i++)
            {
                if (IsEquipAttrMatch(heroOrder[i], mainAttr, attrIdx))
                    return heroOrder[i];
            }
        }

        foreach (int heroId in heroOrder)
        {
            if (GetHeroEquippedCount(heroId) < MaxEquipSlots)
                return heroId;
        }
        return 0;
    }

    // 英雄有装备空槽，且其职业偏好属性第 attrIdx 位与装备主属性一致
    private bool IsEquipAttrMatch(int heroId, string mainAttr, int attrIdx)
    {
        if (string.IsNullOrEmpty(mainAttr))
            return false;
        if (GetHeroEquippedCount(heroId) >= MaxEquipSlots)
            return false;

        var heroCfg = HeroConfig.GetConfig(heroId);
        if (heroCfg == null)
            return false;
        var jobCfg = ConfigManager.GetJobConfig(heroCfg.Job);
        if (jobCfg == null || jobCfg.EquipAttr == null || attrIdx >= jobCfg.EquipAttr.Length)
            return false;
        return jobCfg.EquipAttr[attrIdx] == mainAttr;
    }

    private void UpdateFightMark(List<Tuple<int, int>> results)
    {
        int mark = 0;
        foreach(var item in results)
            mark += HeroSelectionTool.GetPrice(HeroConfig.GetConfig(item.Item1)) * cards[item.Item1];
        // 每件已装备在登场英雄身上的物品按价格计入（价格×装备件数）
        foreach (var slot in items)
        {
            if (slot.HeroId == 0)
                continue;
            // 检查该英雄是否存在于results中
            bool heroExists = false;
            foreach(var hero in results)
            {
                if(hero.Item1 == slot.HeroId)
                {
                    heroExists = true;
                    break;
                }
            }
            if(!heroExists)
                continue;
            var itemCfg = ItemConfig.GetConfig(slot.ItemId);
            if (itemCfg == null)
                continue;
            // 物品无价格字段（仅掉落获得），按品质折算战力分（1白/2绿/3蓝/4紫 → 1/2/3/4 基础，品质5紫金按5）
            mark += itemCfg.Quality;
        }
        lastFightMark = mark / 10;
        
    }

    private List<Tuple<int, int>> RearrangePos(List<Tuple<int, int>> results, int count)
    {
        // 根据 Pos 属性把英雄填到中间9格(HeroCells)，其他位置留 null
        // 前排近战(pos123)从 HeroCells 顶部往下填；后排远程(pos456)从 HeroCells 底部往上填
        List<Tuple<int, int>> newResult = new List<Tuple<int, int>>(count);
        for (int i = 0; i < count; i++)
            newResult.Add(null);
        int[] heroCells = GetActiveHeroCells().ToArray();
        List<Tuple<int, int>> pos123 = new List<Tuple<int, int>>();
        List<Tuple<int, int>> pos456 = new List<Tuple<int, int>>();

        // 根据近战/远程分类卡牌（射程<=20为近战，>20为远程）
        foreach (var item in results)
        {
            var heroCfg = HeroConfig.GetConfig(item.Item1);
            if (HeroSelectionTool.IsRangedHero(heroCfg))
                pos456.Add(item);
            else
                pos123.Add(item);
        }

        // 前排近战英雄从 HeroCells 顶部往下填
        int idx = 0;
        while (idx < heroCells.Length && pos123.Count > 0)
        {
            newResult[heroCells[idx]] = pos123[0];
            pos123.RemoveAt(0);
            idx++;
        }

        // 后排远程英雄从 HeroCells 底部往上填
        idx = heroCells.Length - 1;
        while (idx >= 0 && pos456.Count > 0)
        {
            if (newResult[heroCells[idx]] == null)
            {
                newResult[heroCells[idx]] = pos456[0];
                pos456.RemoveAt(0);
            }
            idx--;
        }

        // 处理剩余卡牌，填到 HeroCells 空位
        List<Tuple<int, int>> remainingCards = new List<Tuple<int, int>>();
        remainingCards.AddRange(pos123);
        remainingCards.AddRange(pos456);

        for(int i = 0; i < heroCells.Length; i++)
        {
            if(newResult[heroCells[i]] == null && remainingCards.Count > 0)
            {
                newResult[heroCells[i]] = remainingCards[0];
                remainingCards.RemoveAt(0);
            }
        }

        return newResult;
    }

    public void onBattleResult(bool isWin, int add, int damageOverride = -1, bool isPvp = true)
    {
        if (isEliminated)
            return;

        lastDamage = 0;

        if (isWin)
            winCount++;
        else
            loseCount++;

        // 玩家排行只统计 PvP 战绩，PVE 怪物回合不计入最近战绩
        if (isPvp)
        {
            if (isWin)
                pvpWinCount++;
            else
                pvpLoseCount++;
            PushPvpResult(isWin);
        }
        lastBattleLose = !isWin;

        // 每轮战斗失败扣除本回合配置的生命值（混战地图按名次传 damageOverride；团队均值扣血时胜者也可能传非负值分担伤害）
        // 生命≤0 淘汰并移出游戏
        if (!isWin || damageOverride >= 0)
        {
            int round = Mathf.Clamp(GameManager.Instance.year, 1, 100);
            int damage = 0;
            if (damageOverride >= 0)
                damage = damageOverride;
            else if (GameRoundConfig.HasConfig(round))
                damage = GameRoundConfig.GetConfig(round).DamageCount;
            else
                GameLog.Error($"战斗失败扣血：GameRoundConfig 缺少回合{round}配置，扣血为0");

            if (damage > 0)
            {
                lastDamage = damage;
                mark -= damage;
                GameLog.Debug($"玩家{pid} {(isWin ? "获胜但分担" : "战斗失败")}，扣除生命{damage}，剩余{mark}");
            }
            if (mark <= 0)
            {
                mark = 0;
                Eliminate();
            }
        }

        resultText.text = mark.ToString();
        // 玩家等级体系：战斗获胜/失败获得经验（参考金铲铲，节奏放慢一倍：胜利+2，失败+1）
        AddExp(isWin ? GameConst.BattleWinExp : GameConst.BattleLoseExp);
        // 占卜：玩家对战胜负类奖励（存心失利/跟上节奏/耐心学习/武者之心等）
        DivinationManager.OnBattleResult(this, isWin, isPvp);

        // 场外账号战绩：PvP 战绩/科技点/分数归属绑定的存档玩家（普通 AI 的 SavePlayerId=0 不记录）
        if (isPvp)
        {
            int accountId = playerConfig != null ? playerConfig.SavePlayerId : 0;
            if (accountId > 0)
            {
                if (isWin)
                    StudentManager.AwardWinPoint(accountId);
                else
                    StudentManager.AwardPvpLose(accountId);
                StudentManager.RecordPvpScore(accountId, lastFightMark, mark, gold);
            }
        }
    }

    /// <summary>PvP 胜率（0~100 整数百分比），无战绩时为 0</summary>
    public int GetPvpWinRatePercent()
    {
        int total = pvpWinCount + pvpLoseCount;
        return total > 0 ? Mathf.RoundToInt(pvpWinCount * 100f / total) : 0;
    }

    // 最近 PvP 战绩左移一位，最新一场放下标0
    private void PushPvpResult(bool isWin)
    {
        if (recentBattleResults == null || recentBattleResults.Length != GameConst.PvpRecentCount)
            recentBattleResults = new int[GameConst.PvpRecentCount];

        for (int i = recentBattleResults.Length - 1; i > 0; i--)
            recentBattleResults[i] = recentBattleResults[i - 1];
        recentBattleResults[0] = isWin ? 1 : 0;
    }

    // 清空 PvP 战绩（-1 表示该场次还没有记录）
    private void ResetPvpHistory()
    {
        pvpWinCount = 0;
        pvpLoseCount = 0;
        recentBattleResults = new int[GameConst.PvpRecentCount];
        for (int i = 0; i < recentBattleResults.Length; i++)
            recentBattleResults[i] = -1;
    }

    // 生命值耗尽：标记淘汰并隐藏头像；团队模式下同队队友一起淘汰
    private void Eliminate()
    {
        if (isEliminated)
            return;

        EliminateSelf();
        if (GameManager.Instance != null && GameManager.Instance.teamMode && teamId >= 0)
        {
            foreach (var teammate in GameManager.Instance.players)
            {
                if (teammate == null || teammate == this || teammate.isEliminated || teammate.teamId != teamId)
                    continue;
                teammate.EliminateByTeam();
            }
        }
    }

    // 团队模式：同队队友出局时，另一名队员一并淘汰（生命值清零并隐藏头像）
    private void EliminateByTeam()
    {
        if (isEliminated)
            return;

        mark = 0;
        lastDamage = 0;
        if (resultText != null)
            resultText.text = mark.ToString();
        EliminateSelf();
        GameLog.Info($"玩家{pid}({playerName}) 因队友淘汰，同队一起移出游戏");
    }

    private void EliminateSelf()
    {
        isEliminated = true;
        isOnTurn = false;
        SetRoundOver(false);
        ApplyEliminatedState();
        // 记录出局顺序，供游戏结束后的最终名次计算使用（越晚出局名次越高）
        if (GameManager.Instance != null)
            GameManager.Instance.RecordElimination(pid);
        GameLog.Info($"玩家{pid}({playerName}) 生命值耗尽，已移出游戏");
    }

    // 按淘汰状态与展示组同步头像显隐（读档/刷新后也需要调用，保证隐藏的玩家不复活）
    public void ApplyEliminatedState()
    {
        // 生命值≤0 一律视为淘汰（兼容手动改值/旧数据未打标记的情况）
        if (!isEliminated && mark <= 0)
            isEliminated = true;
        // 顶栏最多显示 8 格：已淘汰或不在本回合展示组的玩家隐藏头像格（数据仍参与后台模拟/排行榜）
        bool visible = !isEliminated && (GameManager.Instance == null || GameManager.Instance.IsDisplayPlayer(pid));
        gameObject.SetActive(visible);
    }

    // ---- 玩家等级体系 ----

    // 当前等级可用的上阵格子数（10级后9个格子全解锁；占卜 slotPlus 效果可额外加格）
    public int GetSlotCount()
    {
        var lv = Mathf.Clamp(level, 1, GameConst.PlayerMaxLevel);
        int baseSlots = PlayerLevelConfig.HasConfig(lv) ? PlayerLevelConfig.GetConfig(lv).SlotCount : lv;
        int bonus = DivinationManager.GetSlotBonus(this);
        int maxCells = Mathf.Min(GameConst.PlayerMaxSlot, GameConst.HeroCells.Length + GameConst.HeroExtraCells.Length);
        return Mathf.Min(baseSlots + bonus, maxCells);
    }

    // 当前可用的英雄格：基础9格 + 上阵格加成解锁的额外格（自动布阵/自动上阵按此顺序取用）
    public List<int> GetActiveHeroCells()
    {
        var cells = new List<int>(GameConst.HeroCells);
        int extra = Mathf.Max(0, GetSlotCount() - GameConst.HeroCells.Length);
        for (int i = 0; i < extra && i < GameConst.HeroExtraCells.Length; i++)
            cells.Add(GameConst.HeroExtraCells[i]);
        return cells;
    }

    // 升到下一级所需经验（满级返回0）
    public int GetExpToNext()
    {
        if (level >= GameConst.PlayerMaxLevel)
            return 0;
        if (PlayerLevelConfig.HasConfig(level))
            return PlayerLevelConfig.GetConfig(level).ExpToNext;
        return 0;
    }

    // 当前获得的总经验值 = 升到当前等级累计消耗的等级需求经验之和 + 当前 exp
    public int GetTotalExp()
    {
        int total = exp;
        for (int lv = 1; lv < level; lv++)
        {
            if (!PlayerLevelConfig.HasConfig(lv))
                break;
            total += PlayerLevelConfig.GetConfig(lv).ExpToNext;
        }
        return total;
    }

    // 增加经验并处理升级（经验溢出顺延到下一级）
    public void AddExp(int add)
    {
        if (add <= 0 || level >= GameConst.PlayerMaxLevel)
            return;
        exp += add;
        var lv = level;
        while (lv < GameConst.PlayerMaxLevel)
        {
            if (!PlayerLevelConfig.HasConfig(lv))
                break;
            var need = PlayerLevelConfig.GetConfig(lv).ExpToNext;
            if (exp < need)
                break;
            exp -= need;
            lv++;
        }
        if (lv != level)
        {
            int gained = lv - level;
            int oldLevel = level;
            level = lv;
            // 士兵随玩家升级自然升级（上限 SoldierMaxLevel）；额外花金币升级由 SodLvup 追加
            soldierLevel = Mathf.Min(soldierLevel + gained, GameConst.SoldierMaxLevel);
            if (playerLevelText != null)
                playerLevelText.text = level.ToString();
            EnsureSoldierCells(); // 玩家等级提升可能解锁更多士兵，补齐布阵格
            // 人类玩家升级后刷新商店稀有度概率文本（独立买卡模式按等级刷牌）
            if (isHumanSeat && CardShopManager.Instance != null)
                CardShopManager.Instance.RefreshRateText();
            DivinationManager.OnLevelUp(this, oldLevel, level);
            GameLog.Debug($"玩家{pid} 升级到 {level} 级，上阵格子 {GetSlotCount()}，士兵等级 {soldierLevel}，士兵 {GetSoldierMeleeCount()}步+{GetSoldierRangedCount()}弓，剩余经验 {exp}");
        }
    }

    // 用金币购买经验（参考金铲铲：4金币=4经验；占卜「上进心」可降低费用、「升级咯！」可增加经验）
    public bool BuyExp()
    {
        var cost = Mathf.Max(0, GameConst.ExpBuyGoldCost + DivinationManager.GetExpBuyCostDelta(this));
        var amount = Mathf.Max(0, GameConst.ExpBuyAmount + DivinationManager.GetExpBuyBonus(this));
        if (gold < cost)
            return false;
        if (cost > 0)
            SubGold(cost, false);
        AddExp(amount);
        return true;
    }

    // ---- 士兵加成体系 ----
    // 士兵攻防加成读 SoldierLevelConfig 表：按 1~当前等级累加各兵种的每级增量；
    // 只有真实士兵(步兵/弓兵)享受，召唤物与怪物不加成。士兵等级 = 玩家等级自然升级 + 花金币额外升级
    public int GetSoldierAtkAdd(SoldierConfig cfg)
    {
        return cfg == null ? 0 : (int)SumSoldierLevelAdd(cfg.Id, true);
    }
    public int GetSoldierHpAdd(SoldierConfig cfg)
    {
        return cfg == null ? 0 : (int)SumSoldierLevelAdd(cfg.Id, false);
    }

    // 累加士兵等级表：atk=true 取攻击增量，否则取生命增量；非步兵/弓兵返回0
    private float SumSoldierLevelAdd(int soldierId, bool atk)
    {
        bool melee = ConfigManager.IsMeleeSoldier(soldierId);
        bool ranged = ConfigManager.IsRangedSoldier(soldierId);
        if (!melee && !ranged)
            return 0f;

        float total = 0f;
        int maxLv = Mathf.Min(soldierLevel, GameConst.SoldierMaxLevel);
        for (int lv = 1; lv <= maxLv; lv++)
        {
            if (!SoldierLevelConfig.HasConfig(lv))
            {
                GameLog.Warn($"PlayerInfo.SumSoldierLevelAdd: SoldierLevelConfig 缺少等级{lv}");
                break;
            }
            var row = SoldierLevelConfig.GetConfig(lv);
            if (melee)
                total += atk ? row.MeleeAtkAdd : row.MeleeHpAdd;
            else
                total += atk ? row.RangedAtkAdd : row.RangedHpAdd;
        }
        return total;
    }

    // 升级到下一级所需金币（读 SoldierLevelConfig；满级返回0）
    public int GetSodLvupCost()
    {
        if (soldierLevel >= GameConst.SoldierMaxLevel)
            return 0;
        if (!SoldierLevelConfig.HasConfig(soldierLevel))
        {
            GameLog.Warn($"PlayerInfo.GetSodLvupCost: SoldierLevelConfig 缺少等级{soldierLevel}");
            return 0;
        }
        return SoldierLevelConfig.GetConfig(soldierLevel).Cost;
    }
    public int GetSoldierMeleeCount()
    {
        var lv = Mathf.Clamp(level, 1, GameConst.PlayerMaxLevel);
        return PlayerLevelConfig.HasConfig(lv) ? PlayerLevelConfig.GetConfig(lv).MeleeCount : 0;
    }
    public int GetSoldierRangedCount()
    {
        var lv = Mathf.Clamp(level, 1, GameConst.PlayerMaxLevel);
        return PlayerLevelConfig.HasConfig(lv) ? PlayerLevelConfig.GetConfig(lv).RangedCount : 0;
    }

    // 花金币额外提升1级士兵等级（最高30级；每级成长读 SoldierLevelConfig，数量由玩家等级决定）
    public bool SodLvup()
    {
        if (soldierLevel >= GameConst.SoldierMaxLevel)
            return false;
        var cost = GetSodLvupCost();
        if (gold < cost)
            return false;
        SubGold(cost, false);
        soldierLevel++;
        return true;
    }

    public bool HasCard(int cardId)
    {
        // 英雄查 cards（exp），物品查 items（实例列表）
        return ConfigManager.IsHeroCard(cardId)
            ? cards.ContainsKey(cardId)
            : GetItemCount(cardId) > 0;
    }

    // 直接获得一张道具卡（PVE怪物掉落等来源，不走商店购买流程）
    public void AddItemCard(int itemId)
    {
        items.Add(new SerializableItemSlot(itemId, 0));
        // 进背包自动合成：按 ItemConfig 配置检查该道具是否达到合成需求
        CheckAutoCombine(itemId);
    }

    // 背包自动合成：仅检查指定道具是否达到配置的合成需求，达到则消耗并合成目标道具
    private void CheckAutoCombine(int itemId)
    {
        var cfg = ItemConfig.GetConfig(itemId);
        if (cfg == null || cfg.CombineId <= 0 || cfg.CombineNeed <= 0)
            return;
        int srcCount = GetItemCount(itemId);
        if (srcCount < cfg.CombineNeed)
            return;
        int combineCount = srcCount / cfg.CombineNeed;
        int leftCount = srcCount - combineCount * cfg.CombineNeed;
        // 消耗合成所需数量（优先背包副本），产出目标道具进背包
        RemoveItemInstances(itemId, srcCount - leftCount);
        for (int i = 0; i < combineCount; i++)
            items.Add(new SerializableItemSlot(cfg.CombineId, 0));
        GameLog.Debug(string.Format("背包自动合成：玩家{0} 消耗{1}个道具{2}合成{3}个道具{4}",
            pid, combineCount * cfg.CombineNeed, itemId, combineCount, cfg.CombineId));
    }

    // 两件物品合成一件（ItemCombineConfig 合成表）：消耗 ItemA/ItemB 各配置数量，产出 ResultId 配置数量进背包
    // 返回是否成功（材料不足或未找到配方则失败）
    public bool CombineTwoItems(int itemA, int itemB)
    {
        // 找到匹配配方（A+B 或 B+A 均可）
        ItemCombineConfig rcp = null;
        foreach (var cfg in ItemCombineConfig.ConfigList)
        {
            if ((cfg.ItemA == itemA && cfg.ItemB == itemB) || (cfg.ItemA == itemB && cfg.ItemB == itemA))
            {
                rcp = cfg;
                break;
            }
        }
        if (rcp == null)
        {
            GameLog.Warn(string.Format("合成失败：未找到配方 {0}+{1}，玩家{2}", itemA, itemB, pid));
            return false;
        }
        // 材料数量校验：同物合成（ItemA==ItemB）时需叠加两边的数量，否则只判一份会只扣一份即可合成
        bool enough;
        if (rcp.ItemA == rcp.ItemB)
            enough = GetItemCount(rcp.ItemA) >= rcp.ItemAcount + rcp.ItemBcount;
        else
            enough = GetItemCount(rcp.ItemA) >= rcp.ItemAcount &&
                     GetItemCount(rcp.ItemB) >= rcp.ItemBcount;
        if (!enough)
        {
            GameLog.Warn(string.Format("合成失败：材料不足 需要{0}x{1} + {2}x{3}，玩家{4}",
                rcp.ItemA, rcp.ItemAcount, rcp.ItemB, rcp.ItemBcount, pid));
            return false;
        }
        // 消耗材料
        ConsumeItemCount(rcp.ItemA, rcp.ItemAcount);
        ConsumeItemCount(rcp.ItemB, rcp.ItemBcount);
        // 产出结果
        AddItemCountDirect(rcp.ResultId, rcp.ResultCount);
        DivinationManager.OnCombine(this);
        GameLog.Debug(string.Format("背包合成：玩家{0} 消耗{1}x{2}+{3}x{4} 合成{5}x{6}",
            pid, rcp.ItemA, rcp.ItemAcount, rcp.ItemB, rcp.ItemBcount, rcp.ResultId, rcp.ResultCount));
        return true;
    }

    // 分解合成装备：按 ItemCombineConfig 反查配方，消耗1件该装备与1个分解符，返还合成前的两件材料（不触发自动合成）
    public bool DecomposeItem(int itemCardId, int splitItemId)
    {
        ItemCombineConfig rcp = null;
        foreach (var cfg in ItemCombineConfig.ConfigList)
        {
            if (cfg.ResultId == itemCardId)
            {
                rcp = cfg;
                break;
            }
        }
        if (rcp == null)
        {
            GameLog.Warn(string.Format("分解失败：道具{0}不是合成装备，玩家{1}", itemCardId, pid));
            return false;
        }
        if (GetItemFreeCount(itemCardId) <= 0 || GetItemCount(splitItemId) <= 0)
        {
            GameLog.Warn(string.Format("分解失败：背包缺少装备{0}或分解符{1}，玩家{2}", itemCardId, splitItemId, pid));
            return false;
        }
        ConsumeItemCount(itemCardId, 1);
        ConsumeItemCount(splitItemId, 1);
        AddItemCountDirect(rcp.ItemA, rcp.ItemAcount);
        AddItemCountDirect(rcp.ItemB, rcp.ItemBcount);
        GameLog.Debug(string.Format("背包分解：玩家{0} 分解{1} 返还 {2}x{3} + {4}x{5}",
            pid, itemCardId, rcp.ItemA, rcp.ItemAcount, rcp.ItemB, rcp.ItemBcount));
        return true;
    }

    // 重铸装备的候选池：同一 Id 段(如 400/402/403)内的其它道具
    public List<int> GetRerollCandidates(int itemCardId)
    {
        var list = new List<int>();
        if (itemCardId <= 0)
            return list;
        int seg = itemCardId / 1000;
        foreach (var cfg in ItemConfig.ConfigList)
        {
            if (cfg.Id / 1000 != seg || cfg.Id == itemCardId)
                continue;
            list.Add(cfg.Id);
        }
        return list;
    }

    // 重铸英雄装备：消耗1个重铸符，按 newIds 顺序替换该英雄已装备的装备（顺序与 GetItemIdsOnHero 一致，与旧值相同的项视为未改铸）
    public bool RerollHeroEquips(int heroId, int rerollItemId, List<int> newIds)
    {
        if (GetItemCount(rerollItemId) <= 0)
        {
            GameLog.Warn(string.Format("改铸失败：背包缺少重铸符{0}，玩家{1}", rerollItemId, pid));
            return false;
        }

        var oldIds = GetItemIdsOnHero(heroId);
        if (oldIds.Count == 0)
        {
            GameLog.Warn(string.Format("改铸失败：英雄{0}没有装备，玩家{1}", heroId, pid));
            return false;
        }
        if (newIds == null || newIds.Count != oldIds.Count)
        {
            GameLog.Warn(string.Format("改铸失败：改铸结果数量({0})与英雄{1}的装备数量({2})不一致，玩家{3}",
                newIds == null ? 0 : newIds.Count, heroId, oldIds.Count, pid));
            return false;
        }
        for (int i = 0; i < newIds.Count; i++)
        {
            int newId = newIds[i];
            if (!ItemConfig.HasConfig(newId) || (newId != oldIds[i] && newId / 1000 != oldIds[i] / 1000))
            {
                GameLog.Warn(string.Format("改铸失败：产物{0}与原料{1}不在同一 Id 段，玩家{2}", newId, oldIds[i], pid));
                return false;
            }
        }

        ConsumeItemCount(rerollItemId, 1);

        // 按 items 遍历顺序改写该英雄的装备实例（与 GetItemIdsOnHero 的遍历顺序一致）
        int index = 0;
        foreach (var slot in items)
        {
            if (slot.HeroId != heroId)
                continue;
            slot.ItemId = newIds[index];
            index++;
        }
        GameLog.Debug(string.Format("改铸英雄装备：玩家{0} 英雄{1} 装备{2} → {3}",
            pid, heroId, string.Join(",", oldIds), string.Join(",", newIds)));
        return true;
    }

    // 消耗指定数量的物品实例（优先背包副本，不足再移除已装备的），不触发自动合成
    private void ConsumeItemCount(int itemId, int count)
    {
        if (count <= 0)
            return;
        RemoveItemInstances(itemId, count);
    }

    // 直接增加指定数量物品到背包（不触发自动合成检查）
    private void AddItemCountDirect(int itemId, int count)
    {
        for (int i = 0; i < count; i++)
            items.Add(new SerializableItemSlot(itemId, 0));
    }

    public bool HasFriend(int cardId)
    {
        foreach(var card in cards)
        {
            if(ConfigManager.GetFriendLevel(card.Key, cardId) > 0)
                return true;
        }
        return false;
    }

    public void AddAttrAddon(int cardId, AttrInfo attr)
    {
        if(!attrAddons.ContainsKey(cardId))
            attrAddons.Add(cardId, attr);
        else
            attrAddons[cardId].AddAttr(attr);
    }

    // 序列化方法：将PlayerInfo对象转换为JSON字符串
    public string Serialize()
    {
        try
        {
            // 创建一个临时类来存储需要序列化的数据
            SerializableData serializableData = new SerializableData();
            
            // 获取所有带有[CustomSerializeField]属性的字段
            var fields = GetType().GetFields();
            foreach (var field in fields)
            {
                var attribute = Attribute.GetCustomAttribute(field, typeof(CustomSerializeFieldAttribute));
                if (attribute != null)
                {
                    object fieldValue = field.GetValue(this);
                    if (fieldValue != null)
                    {
                        string stringValue = "";
                        string typeName = field.FieldType.Name;
                        
                        // 对于Unity的Color类型，特殊处理为可序列化的格式
                        if (field.FieldType == typeof(Color))
                        {
                            Color color = (Color)fieldValue;
                            stringValue = string.Format("{0},{1},{2},{3}", color.r, color.g, color.b, color.a);
                        }
                        // 对于字典类型，将其转换为JSON字符串
                        else if (fieldValue is Dictionary<int, int[]>)
                        {
                            Dictionary<int, int[]> dict = (Dictionary<int, int[]>)fieldValue;
                            List<string> dictEntries = new List<string>();
                            foreach (var kvp in dict)
                            {
                                // 槽位用|分隔：heroId:v0|v1|v2
                                dictEntries.Add(kvp.Key + ":" + string.Join("|", kvp.Value ?? new int[0]));
                            }
                            stringValue = string.Join(",", dictEntries);
                        }
                        else if (fieldValue is Dictionary<int, int>)
                        {
                            Dictionary<int, int> dict = (Dictionary<int, int>)fieldValue;
                            List<string> dictEntries = new List<string>();
                            foreach (var kvp in dict)
                            {
                                dictEntries.Add(kvp.Key + ":" + kvp.Value);
                            }
                            stringValue = string.Join(",", dictEntries);
                        }
                        else if (fieldValue is Dictionary<int, string>)
                        {
                            Dictionary<int, string> dict = (Dictionary<int, string>)fieldValue;
                            List<string> dictEntries = new List<string>();
                            foreach (var kvp in dict)
                            {
                                dictEntries.Add(kvp.Key + ":" + kvp.Value);
                            }
                            stringValue = string.Join(",", dictEntries);
                        }
                        else if (fieldValue is Dictionary<int, AttrInfo>)
                        {
                            Dictionary<int, AttrInfo> dict = (Dictionary<int, AttrInfo>)fieldValue;
                            List<string> dictEntries = new List<string>();
                            foreach (var kvp in dict)
                            {
                                AttrInfo attr = kvp.Value;
                                dictEntries.Add(kvp.Key + ":" + JsonUtility.ToJson(attr));
                            }
                            stringValue = string.Join("; ", dictEntries);
                        }
                        // 对于数组类型，转换为逗号分隔的字符串
                        else if (fieldValue is int[])
                        {
                            int[] array = (int[])fieldValue;
                            stringValue = string.Join(",", array);
                        }
                        // 物品实例列表：用 wrapper 包一层便于 JsonUtility 顶层序列化
                        else if (fieldValue is List<SerializableItemSlot>)
                        {
                            var wrapper = new ItemSlotListWrapper();
                            wrapper.list = (List<SerializableItemSlot>)fieldValue;
                            stringValue = JsonUtility.ToJson(wrapper);
                        }
                        // 对于其他基本类型，直接存储
                        else if (field.FieldType.IsPrimitive || field.FieldType == typeof(string) || field.FieldType == typeof(decimal))
                        {
                            stringValue = fieldValue.ToString();
                        }
                        // 对于可序列化的类，使用JsonUtility
                        else if (field.FieldType.GetCustomAttributes(typeof(System.SerializableAttribute), true).Length > 0)
                        {
                            stringValue = JsonUtility.ToJson(fieldValue);
                        }
                        
                        if (!string.IsNullOrEmpty(stringValue))
                        {
                            serializableData.playerData.Add(new SaveDataPair(field.Name, stringValue));
                        }
                    }
                }
            }
            
            // 使用JsonUtility序列化
            string json = JsonUtility.ToJson(serializableData);
            return json;
        }
        catch (Exception e)
        {
            GameLog.Error("序列化PlayerInfo失败: " + e.Message);
            return null;
        }
    }
    
    // 反序列化方法：从JSON字符串恢复PlayerInfo对象
    public void Deserialize(string json)
    {
        try
        {
            if (string.IsNullOrEmpty(json))
                return;

            // 预设名单不随存档持久化：读档后清空，进入商店买牌时按当前配置重新生成一次
            fixCards.Clear();
            PlayerAI.ClearFixCardCache();   // 清掉上一局残留的预设缓存，避免复用旧名单
            
            // 使用JsonUtility反序列化
            SerializableData serializableData = JsonUtility.FromJson<SerializableData>(json);

            // 未随存档持久化的运行时状态先清空，避免切换存档时残留上一局数据
            aiPlayerId = 0;
            isHumanSeat = false;
            isTrustee = false;
            teamId = -1;
            likeCount = 2;
            wishHeroes = new int[GameConst.WishSlotCount];
            divination = new DivinationManager.DivinationState();
            freeRefreshCount = 0;
            nextSkip = false;
            lastDamage = 0;
            boughtThisShopCards.Clear();
            isOnTurn = false;
            battleSide = 0;
            castleHUD = null;
            heroSkillChoices = new Dictionary<int, string>();
            // 旧存档没有 PvP 战绩字段时使用空记录
            ResetPvpHistory();
            
            // 获取所有带有[CustomSerializeField]属性的字段
            var fields = GetType().GetFields();
            
            // 遍历所有序列化的数据项
            foreach (var kvp in serializableData.playerData)
            {
                string fieldName = kvp.key;
                string stringValue = kvp.value;
                
                if (string.IsNullOrEmpty(stringValue))
                    continue;
                
                // 查找对应的字段
                var field = fields.FirstOrDefault(f => f.Name == fieldName);
                if (field == null)
                    continue;
                    
                    // 根据存储的类型信息进行反序列化
                    if (field.FieldType == typeof(Color))
                    {
                        string[] colorComponents = stringValue.Split(',');
                        if (colorComponents.Length == 4)
                        {
                            float r = float.Parse(colorComponents[0]);
                            float g = float.Parse(colorComponents[1]);
                            float b = float.Parse(colorComponents[2]);
                            float a = float.Parse(colorComponents[3]);
                            field.SetValue(this, new Color(r, g, b, a));
                        }
                    }
                    else if (field.FieldType == typeof(Dictionary<int,int[]>))
                    {
                        var dict = new Dictionary<int, int[]>();
                        string[] entries = stringValue.Split(',');
                        foreach (string entry in entries)
                        {
                            if (string.IsNullOrEmpty(entry))
                                continue;
                            int colonIndex = entry.IndexOf(':');
                            if (colonIndex <= 0 || !int.TryParse(entry.Substring(0, colonIndex), out int key))
                                continue;

                            string valStr = entry.Substring(colonIndex + 1);
                            int[] slots = new int[3];
                            if (valStr.Contains("|"))
                            {
                                // 新格式：v0|v1|v2
                                string[] parts = valStr.Split('|');
                                for (int i = 0; i < parts.Length && i < slots.Length; i++)
                                    int.TryParse(parts[i], out slots[i]);
                            }
                            else
                            {
                                // 兼容旧存档：单装备放在第1个槽位
                                if (int.TryParse(valStr, out int oldItemId))
                                    slots[0] = oldItemId;
                            }
                            dict[key] = slots;
                        }
                        field.SetValue(this, dict);
                    }
                    else if (field.FieldType == typeof(Dictionary<int,int>))
                    {
                        var dict = new Dictionary<int, int>();
                        string[] entries = stringValue.Split(',');
                        foreach (string entry in entries)
                        {
                            if (!string.IsNullOrEmpty(entry))
                            {
                                string[] parts = entry.Split(':');
                                if (parts.Length == 2 && int.TryParse(parts[0], out int key) && int.TryParse(parts[1], out int value))
                                {
                                    dict[key] = value;
                                }
                            }
                        }
                        field.SetValue(this, dict);
                    }
                    else if (field.FieldType == typeof(Dictionary<int,string>))
                    {
                        var dict = new Dictionary<int, string>();
                        string[] entries = stringValue.Split(',');
                        foreach (string entry in entries)
                        {
                            if (string.IsNullOrEmpty(entry))
                                continue;
                            int colonIndex = entry.IndexOf(':');
                            if (colonIndex <= 0 || !int.TryParse(entry.Substring(0, colonIndex), out int key))
                                continue;
                            string value = entry.Substring(colonIndex + 1).Trim();
                            if (!string.IsNullOrEmpty(value))
                                dict[key] = value;
                        }
                        field.SetValue(this, dict);
                    }
                    else if (field.FieldType == typeof(Dictionary<int,AttrInfo>))
                    {
                        var dict = new Dictionary<int, AttrInfo>();
                        string[] entries = stringValue.Split(';');
                        foreach (string entry in entries)
                        {
                            if (!string.IsNullOrEmpty(entry))
                            {
                                int colonIndex = entry.IndexOf(':');
                                if (colonIndex > 0 && int.TryParse(entry.Substring(0, colonIndex), out int key))
                                {
                                    string jsonValue = entry.Substring(colonIndex + 1);
                                    AttrInfo attrInfo = JsonUtility.FromJson<AttrInfo>(jsonValue);
                                    dict[key] = attrInfo;
                                }
                            }
                        }
                        field.SetValue(this, dict);
                    }
                    else if (field.FieldType == typeof(int[]))
                    {
                        string[] parts = stringValue.Split(',');
                        int[] array = new int[parts.Length];
                        for (int j = 0; j < parts.Length; j++)
                        {
                            if (!int.TryParse(parts[j], out array[j]))
                            {
                                array[j] = 0;
                            }
                        }
                        field.SetValue(this, array);
                    }
                    // 物品实例列表：新格式 wrapper JSON；兼容旧存档 dict 格式 "id:count,id:count"
                    else if (field.FieldType == typeof(List<SerializableItemSlot>))
                    {
                        var list = new List<SerializableItemSlot>();
                        if (stringValue.StartsWith("{\"list\""))
                        {
                            var wrapper = JsonUtility.FromJson<ItemSlotListWrapper>(stringValue);
                            if (wrapper != null && wrapper.list != null)
                                list = wrapper.list;
                        }
                        else
                        {
                            string[] entries = stringValue.Split(',');
                            foreach (string entry in entries)
                            {
                                if (string.IsNullOrEmpty(entry))
                                    continue;
                                string[] parts = entry.Split(':');
                                if (parts.Length == 2 && int.TryParse(parts[0], out int id) && int.TryParse(parts[1], out int cnt))
                                    for (int i = 0; i < cnt; i++)
                                        list.Add(new SerializableItemSlot(id, 0));
                            }
                        }
                        field.SetValue(this, list);
                    }
                    // 对于其他基本类型
                    else if (field.FieldType == typeof(int))
                    {
                        field.SetValue(this, int.Parse(stringValue));
                    }
                    else if (field.FieldType == typeof(float))
                    {
                        field.SetValue(this, float.Parse(stringValue));
                    }
                    else if (field.FieldType == typeof(bool))
                    {
                        field.SetValue(this, bool.Parse(stringValue));
                    }
                    else if (field.FieldType == typeof(string))
                    {
                        field.SetValue(this, stringValue);
                    }
                    // 对于可序列化的类，使用JsonUtility
                    else if (field.FieldType.GetCustomAttributes(typeof(System.SerializableAttribute), true).Length > 0)
                    {
                        object obj = System.Activator.CreateInstance(field.FieldType);
                        JsonUtility.FromJsonOverwrite(stringValue, obj);
                        field.SetValue(this, obj);
                    }
                
            }
        }
        catch (Exception e)
        {
            GameLog.Error("反序列化PlayerInfo失败: " + e.Message);
        }
        // 兼容旧存档：battleCards 统一为9格长度
        EnsureBattleCardsSize();
        // 兼容旧存档：旧存档中物品混在 cards，这里把非英雄条目迁移到 items
        MigrateLegacyItemsToItems();
        // 兼容旧存档：剔除 items 中配置表里已不存在的道具（401002士兵剑/401003士兵甲已移除），避免UI空引用
        RemoveObsoleteItemCards();
        // 按存档中的淘汰标记同步头像显隐（旧存档没有该字段时默认未淘汰）
        // 旧存档的 mark 是积分制（可能为0或负数），载入时视为满生命，避免读档后立刻被淘汰
        if (!isEliminated && mark <= 0)
            mark = GameConst.PlayerInitLife;
        ApplyEliminatedState();
    }

    // 兼容旧存档：把 cards 中混入的物品条目迁移到独立的 items 容器（物品无 exp，纯数量）
    private void MigrateLegacyItemsToItems()
    {
        List<int> itemCardIds = null;
        foreach (var kv in cards)
        {
            if (ConfigManager.IsHeroCard(kv.Key))
                continue;
            if (itemCardIds == null)
                itemCardIds = new List<int>();
            itemCardIds.Add(kv.Key);
        }
        if (itemCardIds == null)
            return;
        foreach (var id in itemCardIds)
        {
            int count = cards[id];
            cards.Remove(id);
            for (int i = 0; i < count; i++)
                items.Add(new SerializableItemSlot(id, 0));
            GameLog.Debug($"旧存档迁移：道具 {id} 从 cards 迁移到 items，数量 {count}");
        }
    }

    // 剔除 items 中配置表里已不存在的道具（保留有效道具；英雄卡只位于 cards）
    private void RemoveObsoleteItemCards()
    {
        List<SerializableItemSlot> invalid = null;
        foreach (var slot in items)
        {
            if (ItemConfig.HasConfig(slot.ItemId))
                continue;
            if (invalid == null)
                invalid = new List<SerializableItemSlot>();
            invalid.Add(slot);
        }
        if (invalid != null)
        {
            foreach (var slot in invalid)
            {
                items.Remove(slot);
                GameLog.Debug($"旧存档清理：移除已下架道具 {slot.ItemId}");
            }
        }
    }

    // 兼容旧存档：battleCards 固定为9格长度
    private void EnsureBattleCardsSize()
    {
        if (battleCards == null)
        {
            battleCards = new int[GameConst.PlayerMaxSlot];
            return;
        }
        if (battleCards.Length != GameConst.PlayerMaxSlot)
        {
            var cards = new int[GameConst.PlayerMaxSlot];
            for (int i = 0; i < Math.Min(battleCards.Length, GameConst.PlayerMaxSlot); i++)
                cards[i] = battleCards[i];
            battleCards = cards;
        }
        // 补齐默认小兵（近战前3格、远程后2格）
        EnsureSoldierCells();
    }

    // 确保布阵格包含足够的小兵：battleCards 记录格子上的单位id（英雄 或 小兵500001/500002/精锐500003/500004）
    // 小兵数量由玩家等级(PlayerLevelConfig)决定，不足时补到默认小兵格（旧存档/新玩家），英雄占据默认格时先移到空位
    public void EnsureSoldierCells()
    {
        if (battleCards == null)
        {
            battleCards = new int[GameConst.PlayerMaxSlot];
        }
        else if (battleCards.Length != GameConst.PlayerMaxSlot)
        {
            // 兼容旧长度(场景序列化的旧存档可能为9格)
            var cards = new int[GameConst.PlayerMaxSlot];
            for (int i = 0; i < Math.Min(battleCards.Length, GameConst.PlayerMaxSlot); i++)
                cards[i] = battleCards[i];
            battleCards = cards;
        }

        var cfg = PlayerLevelConfig.GetConfig(Mathf.Clamp(level, 1, GameConst.PlayerMaxLevel));
        int meleeCount = 0;
        int rangedCount = 0;
        for (int i = 0; i < battleCards.Length; i++)
        {
            if (ConfigManager.IsMeleeSoldier(battleCards[i]))
                meleeCount++;
            else if (ConfigManager.IsRangedSoldier(battleCards[i]))
                rangedCount++;
        }
        if (meleeCount < cfg.MeleeCount)
            FillSoldierRow(GameConst.SoldierMeleeRow, GameConst.SoldierMeleeId, cfg.MeleeCount, meleeCount);
        if (rangedCount < cfg.RangedCount)
            FillSoldierRow(GameConst.SoldierRangedRow, GameConst.SoldierRangedId, cfg.RangedCount, rangedCount);

        // 占卜「精锐步兵/精锐弓兵」：各把1名对应类型小兵替换为精锐兵种（旧存档/自动布阵/升级补兵后也保持生效）
        ApplyDivinationSoldierUpgrade(GameConst.SoldierMeleeId, GameConst.SoldierMeleeEliteId, "melee");
        ApplyDivinationSoldierUpgrade(GameConst.SoldierRangedId, GameConst.SoldierRangedEliteId, "ranged");
    }

    // 占卜士兵强化：若已选对应占卜且布阵中还没有精锐兵，把1名基础小兵替换为精锐兵
    private void ApplyDivinationSoldierUpgrade(int baseId, int eliteId, string kind)
    {
        if (!DivinationManager.HasSoldierUpgrade(this, kind))
            return;
        int basePos = -1;
        for (int i = 0; i < battleCards.Length; i++)
        {
            if (battleCards[i] == eliteId)
                return;
            if (battleCards[i] == baseId && basePos < 0)
                basePos = i;
        }
        if (basePos < 0)
        {
            GameLog.Warn($"PlayerInfo.ApplyDivinationSoldierUpgrade: 玩家{pid} 已选{kind}强化但布阵中没有可替换的小兵");
            return;
        }
        battleCards[basePos] = eliteId;
        GameLog.Debug($"占卜士兵强化：玩家{pid} 小兵{baseId}→{eliteId} 格{basePos}");
    }

    // 判断两个单位Id是否属于同一小兵类型（步兵/精锐步兵 或 弓兵/精锐弓兵）
    private static bool IsSameSoldierType(int unitId, int soldierId)
    {
        return ConfigManager.IsMeleeSoldier(soldierId)
            ? ConfigManager.IsMeleeSoldier(unitId)
            : ConfigManager.IsRangedSoldier(unitId);
    }

    // 把某一列行的小兵摆到理想列位：1人居中、奇数占1/3/5列、偶数占2/4列、4人占1~4列
    // 本行已有小兵会挪到理想列；被玩家挪到其他行的不动，只按缺口补新兵
    private void FillSoldierRow(int row, int soldierId, int target, int existing)
    {
        if (existing >= target)
            return;
        int basePos = row * GameConst.FormationGridSize;
        int columnsIndex = Mathf.Clamp(target, 1, GameConst.SoldierColumnsByCount.Length) - 1;
        int[] columns = GameConst.SoldierColumnsByCount[columnsIndex];

        var idealPos = new HashSet<int>();
        for (int i = 0; i < columns.Length; i++)
            idealPos.Add(basePos + columns[i]);
        var stray = new List<int>();
        int placed = 0;
        for (int col = 0; col < GameConst.FormationGridSize; col++)
        {
            int pos = basePos + col;
            if (!IsSameSoldierType(battleCards[pos], soldierId))
                continue;
            if (idealPos.Contains(pos))
                placed++;
            else
                stray.Add(pos);
        }

        // 本行理想列上需要的数量：目标总数减去已被放到其他行的同类型小兵
        int needInRow = target - (existing - placed - stray.Count);
        if (needInRow <= 0)
            return;

        int strayIdx = 0;
        int filled = placed;
        for (int i = 0; i < columns.Length && filled < needInRow; i++)
        {
            int pos = basePos + columns[i];
            if (IsSameSoldierType(battleCards[pos], soldierId))
                continue; // 已在理想列上
            if (ConfigManager.IsSoldierUnit(battleCards[pos]))
                continue; // 被另一类小兵占用，跳过
            if (battleCards[pos] > 0)
                MoveHeroToEmpty(pos);
            // 优先把本行跑偏的小兵挪过来，不足再补新兵
            if (strayIdx < stray.Count)
                battleCards[stray[strayIdx++]] = 0;
            battleCards[pos] = soldierId;
            filled++;
        }
    }

    // 将格子上英雄移到第一个空位（用于小兵占用默认格时）
    private void MoveHeroToEmpty(int fromPos)
    {
        int heroId = battleCards[fromPos];
        if (heroId == 0)
            return;
        battleCards[fromPos] = 0;
        for (int i = 0; i < battleCards.Length; i++)
        {
            if (battleCards[i] == 0)
            {
                battleCards[i] = heroId;
                break;
            }
        }
    }
    
    // 每个英雄最多可装备的物品数（原 3 槽位）
    private const int MaxEquipSlots = 3;

    // AI 装备分配：第一梯队取培养度最高的英雄数（超出后从第4个开始继续比对）
    private const int EquipTopHeroCount = 3;

    // AI 装备分配：参与比对的职业偏好属性位数（JobConfig.EquipAttr 前 N 位）
    private const int EquipAttrSlotCount = 3;

    // 物品实例数据结构：每件物品一条，ItemId + HeroId(HeroId=0 表示在背包未装备)
    [System.Serializable]
    public class SerializableItemSlot
    {
        public int ItemId;
        public int HeroId;

        public SerializableItemSlot() { }

        public SerializableItemSlot(int itemId, int heroId)
        {
            ItemId = itemId;
            HeroId = heroId;
        }
    }

    // 物品实例列表的序列化包装（JsonUtility 不支持 List<T> 顶层序列化）
    [System.Serializable]
    private class ItemSlotListWrapper
    {
        public List<SerializableItemSlot> list = new List<SerializableItemSlot>();
    }

    // 用于JsonUtility序列化的辅助类
    [System.Serializable]
    private class SerializableData
    {
        public List<SaveDataPair> playerData = new List<SaveDataPair>();
    }

    [System.Serializable]
    private class SaveDataPair
    {
        public string key;
        public string value;

        public SaveDataPair(string key, string value)
        {
            this.key = key;
            this.value = value;
        }
    }
}

