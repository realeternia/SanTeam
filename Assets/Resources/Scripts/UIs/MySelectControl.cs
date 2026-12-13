using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CommonConfig;

public class MySelectControl : MonoBehaviour
{
    public enum ViewMode
    {
        Hero,
        Bond,
    }

    public GameObject nodePrefab; // 拖拽CardView预制体到此处
    private List<int> playerCards;
    private PlayerInfo playerInfo;

    public TMP_Text playerNameText;
    public Button changeButton;

    private TMP_Text changeButtonText;
    private ViewMode mode = ViewMode.Hero;
    private PlayerInfo currentPlayer;

    void Start()
    {
        // 容错：背包等场景的 MySelectControl 未配置 changeButton 时不做切换绑定
        if (changeButton != null)
        {
            changeButton.onClick.AddListener(() =>
            {
                GameManager.Instance.PlaySound("Sounds/click");
                OnChangeMode();
            });
            changeButtonText = changeButton.GetComponentInChildren<TMP_Text>();
            UpdateChangeButtonText();
        }
    }

    // 外部设置显示模式（背包默认停在羁绊模式，且无 changeButton 不可手动切换）
    public void SetMode(ViewMode newMode)
    {
        mode = newMode;
        UpdateChangeButtonText();
    }

    private void OnChangeMode()
    {
        mode = mode == ViewMode.Hero ? ViewMode.Bond : ViewMode.Hero;
        UpdateChangeButtonText();
        if (currentPlayer != null)
            ShowCards(currentPlayer, new List<int>(currentPlayer.cards.Keys));
    }

    // 按钮文字显示当前可切换到的目标模式
    private void UpdateChangeButtonText()
    {
        if (changeButtonText == null)
            return;
        changeButtonText.text = mode == ViewMode.Hero ? "英雄" : "羁绊";
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void QuickView(PlayerInfo checkPlayer)
    {
        currentPlayer = checkPlayer;
        var tmpCards = new List<int>(checkPlayer.cards.Keys);
        ShowCards(checkPlayer, tmpCards);
        playerNameText.text = checkPlayer.playerConfig.Name;
    }

    public void QuickViewFin()
    {
        ShowCards(playerInfo, playerCards);
        playerNameText.text = playerInfo.playerConfig.Name;
    }

    public void UpdateCards(PlayerInfo playerInfo)
    {
        // 假设 playerInfo 中有 cards 列表
        playerCards = new List<int>(playerInfo.cards.Keys);
        this.playerInfo = playerInfo;
        currentPlayer = playerInfo;
        ShowCards(playerInfo, playerCards);
        playerNameText.text = playerInfo.playerConfig.Name;
        GameLog.Debug($"UpdateCards {playerInfo.name} {playerCards.Count}");
    }

    private void ShowCards(PlayerInfo checkPlayer, List<int> cards)
    {
        if (mode == ViewMode.Bond)
        {
            ShowBondCards(checkPlayer);
            return;
        }
        ShowHeroCards(checkPlayer, cards);
    }

    private void ShowHeroCards(PlayerInfo checkPlayer, List<int> cards)
    {
        // 英雄模式：经验从高到低排序
        cards.Sort((a, b) =>
        {
            var ea = checkPlayer.cards.TryGetValue(a, out int x) ? x : 0;
            var eb = checkPlayer.cards.TryGetValue(b, out int y) ? y : 0;
            return eb.CompareTo(ea);
        });

        // 获取当前已有的 TMP_Text 组件
        List<SelectCardNodeControl> existingTexts = new List<SelectCardNodeControl>(GetComponentsInChildren<SelectCardNodeControl>());

        // 遍历 cards 列表
        int i = 0;
        foreach (var cardId in cards)
        {
            if(!ConfigManager.IsHeroCard(cardId))
                continue;

            SelectCardNodeControl selectNode = GetOrCreateNode(existingTexts, i);

            // 更新文本内容，这里假设 CardInfo 有一个 GetDisplayText 方法
            var cardCfg = HeroConfig.GetConfig(cardId);
            var skillIcon = "";
            var skillCfgs = ConfigManager.GetHeroSkillConfigs(cardCfg);
            if (skillCfgs.Count > 0)
            {
                skillIcon = skillCfgs[0].Icon;
            }
            selectNode.cardId = cardId;
            // 许愿卡（含 AI 玩家）名字前标 ♥，便于在阵容面板查看谁许愿了哪张卡
            bool isWished = HeroSelectionTool.IsWishedHero(checkPlayer, cardId);
            selectNode.UpdateExp(checkPlayer.pid, cardCfg.Name, checkPlayer.cards[cardId], skillIcon, HeroScenario.GetQuality(cardCfg), isWished);

            i++;
        }

        // 移除多余的 TMP_Text
        for (int j = i; j < existingTexts.Count; j++)
        {
            Destroy(existingTexts[j].gameObject);
        }
    }

    // 羁绊模式：显示职业羁绊、好友羁绊与国家羁绊，按羁绊人数（等级）倒序，格式"等级+名字"
    // 职业：等级=上阵人数（1人=Lv1）；好友/国家：等级=人数-1（1人=0级，2人=Lv1起，最多5级）
    private void ShowBondCards(PlayerInfo checkPlayer)
    {
        var entries = new List<BondTipData>();

        // 统计上阵英雄卡（羁绊按上阵阵容 battleCards 统计）
        var battleHeroes = new List<int>();
        foreach (var id in checkPlayer.battleCards)
        {
            if (id > 0 && ConfigManager.IsHeroCard(id))
                battleHeroes.Add(id);
        }

        // 职业羁绊：同职业人数即等级，名字取 JobConfig.NameS；同时记录该职业当前上阵的英雄（点击提示用）
        var jobHeroes = new Dictionary<string, List<int>>();
        foreach (var id in battleHeroes)
        {
            var job = HeroConfig.GetConfig(id).Job;
            if (!jobHeroes.TryGetValue(job, out var list))
            {
                list = new List<int>();
                jobHeroes[job] = list;
            }
            list.Add(id);
        }
        // 该职业全部英雄（提示列表参考 TooltipHero 职业列表：显示所有同职业英雄，上阵的按品质上色）
        var jobAllHeroes = new Dictionary<string, List<int>>();
        foreach (var cfg in HeroConfig.ConfigList)
        {
            if (!HeroScenario.IsAvailable(cfg.Id))
                continue;
            if (!jobAllHeroes.TryGetValue(cfg.Job, out var list))
            {
                list = new List<int>();
                jobAllHeroes[cfg.Job] = list;
            }
            list.Add(cfg.Id);
        }
        foreach (var kv in jobHeroes)
        {
            var jobCfg = ConfigManager.GetJobConfig(kv.Key);
            if (jobCfg == null)
                continue;
            entries.Add(new BondTipData
            {
                Kind = BondKind.Job,
                Name = jobCfg.Name,
                Level = kv.Value.Count,
                Icon = GetSkillIcon(jobCfg.NameS),
                SkillId = jobCfg.NameS,
                HeroIds = jobAllHeroes.TryGetValue(kv.Key, out var all) ? all : kv.Value,
                Player = checkPlayer,
            });
        }

        // 好友羁绊：HeroFriendConfig.Heros 中拥有英雄数即人数，等级=人数-1（1人=0级）；
        // 关联技能等级=在场成员数-1；配置了 LineColor 的组用该颜色作为文字前景色
        foreach (var friendCfg in HeroFriendConfig.ConfigList)
        {
            var present = new List<int>();
            foreach (var memberId in friendCfg.Heros)
            {
                if (battleHeroes.Contains(memberId))
                    present.Add(memberId);
            }
            // 代友道具：装备者视为该组额外在场1人（同样计入技能等级）
            int proxyCount = FriendLineManager.CountProxyItems(checkPlayer, battleHeroes, friendCfg.SkillId);
            if (present.Count + proxyCount <= 0)
                continue;

            Color? lineColor = null;
            if (!string.IsNullOrEmpty(friendCfg.LineColor))
            {
                if (ColorUtility.TryParseHtmlString(friendCfg.LineColor, out var parsed))
                    lineColor = parsed;
            }
            string skillSname = friendCfg.SkillId;
            int bondLevel = present.Count + proxyCount - 1;
            entries.Add(new BondTipData
            {
                Kind = BondKind.Friend,
                Name = friendCfg.Name,
                Level = bondLevel,
                Icon = GetSkillIcon(skillSname),
                Color = lineColor,
                SkillId = skillSname,
                HeroIds = new List<int>(friendCfg.Heros), // 提示列表显示该好友组全部成员，上阵的按品质上色
                Player = checkPlayer,
            });
        }

        // 国家势力：按上阵英雄阵营计数；不参与同阵营护盾(野=10)或图标为空的国家跳过；
        // 等级=同阵营人数-1（1人=0级）；技能为护盾展示技能（图标用国家图标，点击提示不显示人员列表）
        var forceCounts = new Dictionary<int, int>();
        foreach (var id in battleHeroes)
        {
            var side = HeroScenario.GetSide(id);
            forceCounts.TryGetValue(side, out var c);
            forceCounts[side] = c + 1;
        }
        foreach (var kv in forceCounts)
        {
            var forceCfg = ConfigManager.GetForceConfig(kv.Key);
            if (forceCfg == null || !forceCfg.JoinFactionShield)
                continue;

            var sideHeroes = new List<int>();
            foreach (var id in battleHeroes)
            {
                if (HeroScenario.GetSide(id) == kv.Key)
                    sideHeroes.Add(id);
            }
            entries.Add(new BondTipData
            {
                Kind = BondKind.Force,
                Name = forceCfg.Name,
                Level = kv.Value - 1,
                Icon = "Textures/Icons/" + forceCfg.Icon,
                SkillId = CombatConst.FactionShieldSkillSname,
                HeroIds = sideHeroes,
                Player = checkPlayer,
            });
        }

        // 羁绊人数倒序排序
        entries.Sort((a, b) => b.Level.CompareTo(a.Level));

        var existingTexts = new List<SelectCardNodeControl>(GetComponentsInChildren<SelectCardNodeControl>());
        int i = 0;
        foreach (var entry in entries)
        {
            var selectNode = GetOrCreateNode(existingTexts, i);
            selectNode.cardId = 0;
            selectNode.UpdateBond(entry);
            i++;
        }
        for (int j = i; j < existingTexts.Count; j++)
        {
            Destroy(existingTexts[j].gameObject);
        }
    }

    // 复用已有节点或实例化新节点
    private SelectCardNodeControl GetOrCreateNode(List<SelectCardNodeControl> existingTexts, int index)
    {
        if (index < existingTexts.Count)
            return existingTexts[index];

        GameObject textObject = Instantiate(nodePrefab, transform);
        textObject.name = $"CardText_{index}";
        var selectNode = textObject.GetComponent<SelectCardNodeControl>();
        if (selectNode == null)
        {
            GameLog.Error("Failed to get SelectCardNodeControl component from the instantiated prefab.");
        }

        RectTransform rectTransform = textObject.GetComponent<RectTransform>();
        if (rectTransform != null)
        {
            rectTransform.anchorMin = new Vector2(0, 1);
            rectTransform.anchorMax = new Vector2(1, 1);
            rectTransform.pivot = new Vector2(0.5f, 1);
            rectTransform.anchoredPosition = new Vector2(0, - index * 63); // 假设每个文本高度 30 单位
            rectTransform.sizeDelta = new Vector2(0, 60);
        }
        return selectNode;
    }

    // 按技能缩写取图标路径，未配置或不存在返回空串
    private string GetSkillIcon(string sname)
    {
        if (string.IsNullOrEmpty(sname))
            return "";
        var cfg = ConfigManager.GetSkillConfig(sname);
        return cfg != null ? cfg.Icon : "";
    }
}