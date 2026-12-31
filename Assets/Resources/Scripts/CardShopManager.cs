using System.Collections;
using System.Collections.Generic;
using CommonConfig;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Linq;

/// <summary>
/// 卡片商店“宿主”：只保留各商店模式共用的能力（预制体/容器/布局/购买入口/开场收尾），
/// 具体商店流程（共享轮换 / 独立买卡）由 <see cref="ShopMode"/> 派生类实现，按 GameRoundConfig.ShopType 选择。
/// </summary>
public class CardShopManager : MonoBehaviour
{
    public static CardShopManager Instance;
    public List<CardViewControl> cardViews = new List<CardViewControl>();

    public GameObject cardViewPrefab; // 拖拽CardView预制体到此处
    public GameObject cardItemViewPrefab; // 拖拽CardView预制体到此处

    /// <summary>刷新商店的金币消耗（共享=刷新6张未售卡；独立=重掷自己5格）</summary>
    public const int RefreshGoldCost = 2;
    /// <summary>共享商店：卡售出后维持的round数</summary>
    public const int SOLD_REMAIN_ROUNDS = 5;

    public Button passBtn;
    public Button refreshBtn;
    /// <summary>刷新按钮文案（有免费刷新次数时显示「免费刷新×N」，否则显示「刷新{费用}」）</summary>
    public TMP_Text refreshText;
    public Button bagBtn;
    public Button rankBtn;
    public Button rankPlayerBtn;

    public TMP_Text eraText;
    public MySelectControl mySelect;
    public TMP_Text rateText;

    private int era = 0;
    public bool hasEnterBattle = false;

    public int[] playerStartGold = new int[GameConst.PlayerCount]; // 记录每个玩家开局金币（用于AI跳过判定）

    /// <summary>本轮商店配置（ShopBegin 内确定）</summary>
    public GameRoundConfig ShopCfg { get; private set; }
    /// <summary>共享商店回合顺序：按积分低→高排序（仅共享模式使用，成员为本回合展示组）；非序列化属性</summary>
    public int[] TurnOrder { get; private set; } = new int[0];
    /// <summary>本商店阶段是否已结束</summary>
    public bool IsShopEnd { get; set; }
    /// <summary>游戏是否已结束（人类玩家生命耗尽后置true：回到商店界面并停住，不再开新回合/新战斗）</summary>
    public bool GameOver { get; private set; }
    /// <summary>当前商店阶段计数（供 AI 评分）</summary>
    public int Era => era;

    /// <summary>当前激活的商店模式</summary>
    public ShopMode Mode { get; private set; }

    /// <summary>当前商店是否启用卡牌锁定（仅独立买卡模式的人类私有卡位）</summary>
    public bool LockEnabled { get; private set; }

    /// <summary>卡面提示（已拥有/好友/同职业）参照的玩家：只跟随玩家控制的玩家，AI 回合保持上一个玩家控制的玩家</summary>
    private PlayerInfo effectPlayer;

    /// <summary>
    /// 卡面提示参照的玩家：取最近一次切到的玩家控制玩家；
    /// 还没切到过时按商店当前操作玩家（非AI），仍没有则回退到人类玩家(pid0)
    /// </summary>
    public PlayerInfo GetEffectPlayer()
    {
        if (effectPlayer != null)
            return effectPlayer;

        var acting = GetCurrentPlayer();
        if (acting != null && !acting.isAI)
            return acting;

        return GameManager.Instance.GetPlayer(0);
    }

    /// <summary>
    /// 以指定玩家为准重算全部商店卡面的提示（绿=已拥有 / 黄=好友关联 / 灰=同职业）。
    /// 切到玩家控制的玩家（共享商店轮换到人类、独立买卡切换到下一个人、点头像看人类）时传该玩家；
    /// 传 null 表示沿用上一次的参照玩家只做重算（AI 回合/买卡后/关闭面板回到商店）。
    /// AI 回合不切换参照，避免提示跟着 AI 的收藏跳动。
    /// </summary>
    public void RefreshCardEffects(PlayerInfo player)
    {
        if (player != null)
            effectPlayer = player;
        for (int i = 0; i < cardViews.Count; i++)
        {
            if (cardViews[i] != null)
                cardViews[i].RefreshEffects();
        }

        // 背包/排行等覆盖面板打开时重算提示会把特效层重新点亮，而特效粒子排序高于覆盖面板，
        // 会直接盖在覆盖面板上（点头像切玩家就会触发），因此重算后需按覆盖状态再次隐藏；
        // 关闭面板回到商店由 OnShow 统一恢复显示
        if (IsCoveredByOtherPanel())
            HideCardEffects();
    }

    // 商店面板之外还有面板打开（即商店被背包/排行等覆盖）
    private static bool IsCoveredByOtherPanel()
    {
        var panelManager = PanelManager.Instance;
        if (panelManager == null || panelManager.openPanelList == null)
            return false;
        return panelManager.openPanelList.Any(p => p != null && p != panelManager.cardShopPanel);
    }

    /// <summary>
    /// AI 购买是否播放界面表现（选卡面板刷新/金币音效/飞卡动画）。
    /// 仅当共享商店里还有人类玩家没结束选牌、需要旁观 AI 选牌过程时为 true；
    /// 人类都结束后 AI 后台结算，不播任何表现，避免多名 AI 连买时表现堆叠。
    /// </summary>
    public static bool AiPresentationVisible { get; set; }

    private Coroutine shopCoroutine;


    // 游戏结束（人类出局或成为最后存活者）：回到商店界面并停住（不再开启新回合、不再进入战斗）
    public void EndGame()
    {
        if (GameOver)
            return;

        GameOver = true;
        IsShopEnd = true;
        if (shopCoroutine != null)
            StopCoroutine(shopCoroutine);
        shopCoroutine = null;
        passBtn.gameObject.SetActive(false);
        refreshBtn.gameObject.SetActive(false);

        // 游戏结束时把剩余存活玩家摆到居中槽位（去掉刚死亡玩家留下的空位，只保留展示组）
        SortPlayersByScore();

        // 收尾结算：后台快速模拟剩余对局定出完整名次 → 写设备维度前三阵容记录 → 删除本局存档（结束后不能继续玩）
        GameManager.Instance.SettleGameOver();

        GameLog.Info("游戏结束：已回到商店界面并停止（本局存档已删除）");
    }

    // 商店面板是运行时动态创建的（选牌阶段还不存在），这里用静态标记让创建时执行一次重置
    private static bool pendingResetGameState;

    public static void RequestResetGameState()
    {
        pendingResetGameState = true;
        if (Instance != null)
            Instance.ResetGameState();
    }

    // 新开一局（新游戏/读档）时重置结束状态，避免上一局 GameOver 卡住商店与战斗
    public void ResetGameState()
    {
        pendingResetGameState = false;
        GameOver = false;
        IsShopEnd = false;
        effectPlayer = null;
        passBtn.gameObject.SetActive(true);
        refreshBtn.gameObject.SetActive(true);
        GameLog.Debug("商店状态已重置（新游戏/读档）");
    }

    // 刷新按钮文案缓存：只在玩家/免费次数/费用变化时更新
    private int refreshLabelPid = -1;
    private int refreshLabelFree = -1;
    private int refreshLabelCost = -1;

    // 刷新按钮文案：有免费刷新次数时显示「免费刷新×N」，否则显示「刷新{费用}」
    private void Update()
    {
        if (refreshText == null || GameManager.Instance == null)
            return;
        var player = GetEffectPlayer();
        if (player == null)
            return;
        int free = DivinationManager.GetFreeRefreshCount(player);
        int cost = DivinationManager.GetRefreshCost(player);
        if (player.pid == refreshLabelPid && free == refreshLabelFree && cost == refreshLabelCost)
            return;
        refreshLabelPid = player.pid;
        refreshLabelFree = free;
        refreshLabelCost = cost;
        refreshText.text = free > 0 ? $"免费×{free}" : $"刷新{cost}";
    }

    // Start is called before the first frame update
    void Start()
    {
        Instance = this;
        if (pendingResetGameState)
            ResetGameState();

        passBtn.onClick.AddListener(() =>
        {
            GameManager.Instance.PlaySound("Sounds/click");
            Mode?.OnHumanPass();
        });

        refreshBtn.onClick.AddListener(() =>
        {
            Mode?.OnHumanRefresh();
        });

        bagBtn.onClick.AddListener(() =>
        {
            PanelManager.Instance.ShowBag();
        });
        rankBtn.onClick.AddListener(() =>
        {
            PanelManager.Instance.ShowRank();
        });
        rankPlayerBtn.onClick.AddListener(() =>
        {
            PanelManager.Instance.ShowRankPlayer();
        });

        ShopBegin();
    }

    /// <summary>
    /// 隐藏商店卡片的关联特效层（打开背包/英雄排行/玩家排行等覆盖面板时调用），
    /// 关闭面板回到商店时由 OnShow() 统一按关联状态恢复。
    /// </summary>
    public void HideCardEffects()
    {
        for (int i = 0; i < cardViews.Count; i++)
            cardViews[i].ShowEffectLayer(false);
    }

    // 每次进入商店时重算顶部玩家列表：同步淘汰显隐 + 按存活人数重新排序/居中摆放
    // （读档复用已创建的商店面板时不会走 ShopBegin，这里保证列表与存档数据一致）
    public void RefreshPlayerList()
    {
        for (int i = 0; i < GameManager.Instance.players.Length; i++)
            GameManager.Instance.GetPlayer(i).ApplyEliminatedState();
        SortPlayersByScore();
    }

    public void OnShow()
    {
        // 回到商店（背包/排行关闭等）：沿用当前参照玩家重算卡面提示（已拥有/好友/同职业），并同步特效层容器
        RefreshCardEffects(null);
    }

    // ---- 宿主工具方法（供各商店模式复用） ----

    /// <summary>创建一张可见的商店英雄卡（位置由 LayoutCards/ReplaceCardAt 指定）</summary>
    public CardViewControl CreateCardView(int heroId)
    {
        GameObject card = Instantiate(cardViewPrefab, transform);
        CardViewControl cardView = card.GetComponent<CardViewControl>();
        cardView.Init(heroId, true, GameManager.Instance.year);
        cardView.SetLockButtonVisible(LockEnabled);
        return cardView;
    }

    /// <summary>
    /// 设置当前商店是否启用卡牌锁定：只控制锁定按钮的显示与可操作性。
    /// 锁定记录跨回合保留，共享商店回合只隐藏按钮、绝不清空 GameManager.shopLocks，
    /// 否则人类在独立买卡回合锁定的卡会在共享商店回合后丢失。
    /// </summary>
    public void SetLockMode(bool enabled)
    {
        LockEnabled = enabled;

        foreach (var v in cardViews)
        {
            if (v != null)
                v.SetLockButtonVisible(enabled && !v.isSold);
        }
    }

    /// <summary>切换卡位锁定状态（仅独立买卡商店人类私有卡位可操作）</summary>
    public void ToggleLock(CardViewControl view)
    {
        if (!LockEnabled || view == null || view.isSold)
            return;

        SetCardLocked(view, !view.isLocked);
        GameManager.Instance.PlaySound("Sounds/click");
        // 锁定状态需要存档：切换后立即写档
        GameManager.Instance.SaveToFile();
    }

    /// <summary>设置卡位锁定状态并同步存档记录</summary>
    public void SetCardLocked(CardViewControl view, bool locked)
    {
        if (view == null)
            return;

        view.SetLocked(locked);

        if (view.shopSlotIndex < 0)
        {
            GameLog.Warn($"卡位(卡牌Id={view.cardId})未登记槽位索引，锁定状态不会存档");
            return;
        }

        var locks = GameManager.Instance.shopLocks;
        // 双玩家模式下每个玩家各自拥有一套锁定记录：按当前操作玩家pid区分
        var acting = GetCurrentPlayer();
        int pid = acting != null ? acting.pid : 0;
        locks.RemoveAll(l => l.pid == pid && l.slotIndex == view.shopSlotIndex);
        if (locked)
            locks.Add(new GameManager.ShopLockData { pid = pid, slotIndex = view.shopSlotIndex, cardId = view.cardId });
    }

    /// <summary>读取某玩家某卡位锁定的卡牌Id（未锁定返回0）</summary>
    public int GetLockedCardId(int pid, int slotIndex)
    {
        var lockData = GameManager.Instance.shopLocks.Find(l => l.pid == pid && l.slotIndex == slotIndex);
        return lockData != null ? lockData.cardId : 0;
    }

    /// <summary>清除某玩家某卡位的锁定记录</summary>
    public void RemoveShopLock(int pid, int slotIndex)
    {
        GameManager.Instance.shopLocks.RemoveAll(l => l.pid == pid && l.slotIndex == slotIndex);
    }

    /// <summary>按网格排布卡位：perRow 为每行张数，centerRows 用于垂直居中（沿用原共享商店布局公式）</summary>
    public void LayoutCards(List<CardViewControl> views, int perRow, int centerRows)
    {
        if (perRow <= 0) perRow = 1;
        float cardWidth = 250f;
        float cardHeight = 318f;
        float spacing = 5f;

        float startX = -((perRow * cardWidth) + (perRow - 1) * spacing) / 2f + cardWidth / 2f - 0;
        float startY = (centerRows - 1) / 2f * (cardHeight + spacing) - 320;

        for (int i = 0; i < views.Count; i++)
        {
            int row = i / perRow;
            int col = i % perRow;
            RectTransform rectTransform = views[i].GetComponent<RectTransform>();
            if (rectTransform != null)
                rectTransform.anchoredPosition = new Vector2(startX + col * (cardWidth + spacing), startY - row * (cardHeight + spacing));
        }
    }

    /// <summary>用随机新卡替换指定卡位（保持原位置），并销毁旧卡</summary>
    public void ReplaceCardAt(int index, int heroId)
    {
        if (index < 0 || index >= cardViews.Count)
            return;

        var old = cardViews[index];
        Vector2 pos = old.GetComponent<RectTransform>().anchoredPosition;

        var newCtr = CreateCardView(heroId);
        newCtr.GetComponent<RectTransform>().anchoredPosition = pos;
        cardViews[index] = newCtr;

        Destroy(old.gameObject);
    }

    /// <summary>清空当前所有卡位（含飞卡动画对象）</summary>
    public void ClearCards()
    {
        var movingCardImages = GameObject.FindGameObjectsWithTag("MovingCard");
        foreach (var img in movingCardImages)
            Destroy(img);

        foreach (Transform child in transform)
            Destroy(child.gameObject);
        cardViews.Clear();
    }

    /// <summary>设置“跳过/结束”按钮文案</summary>
    public void SetPassButtonLabel(string label)
    {
        if (passBtn == null)
            return;
        var text = passBtn.GetComponentInChildren<TMP_Text>();
        if (text != null)
            text.text = label;
    }

    // 品质名称（品质1~5，与 SysColor.GetQualityColor 的档位一致）
    private static readonly string[] QualityNames = { "普通", "优秀", "精良", "史诗", "传说" };

    /// <summary>
    /// 刷新稀有度概率文本：独立模式读玩家等级配置(PlayerLevelConfig)，共享模式按存活最高玩家等级推算，
    /// 每段文本按对应品质颜色着色。触发时机：新回合开始 / 玩家(pid0)等级提升。
    /// </summary>
    public void RefreshRateText()
    {
        if (rateText == null)
            return;

        int q2, q3, q4, q5;
        if (Mode != null && Mode.Type == ShopModeType.Independent)
        {
            // 独立商店：按当前行动的人类席位等级显示概率（双人合作时玩家2也有自己的等级）
            var acting = GetCurrentPlayer();
            var levelPlayer = acting != null && acting.isHumanSeat ? acting : GameManager.Instance.GetPlayer(0);
            int level = levelPlayer.level;
            var cfg = PlayerLevelConfig.GetConfig(Mathf.Clamp(level, 1, GameConst.PlayerMaxLevel));
            q2 = cfg.Quality2Rate;
            q3 = cfg.Quality3Rate;
            q4 = cfg.Quality4Rate;
            q5 = cfg.Quality5Rate;
        }
        else
        {
            // 共享商店：按存活最高玩家等级出卡并加成高品质，显示与实际出卡一致的概率
            HeroSelectionTool.GetSharedShopQualityRates(out q2, out q3, out q4, out q5);
        }

        int[] rates = { Mathf.Max(0, 100 - q2 - q3 - q4 - q5), q2, q3, q4, q5 };

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int i = 0; i < rates.Length; i++)
        {
            if (i > 0)
                sb.Append("\n");
            sb.Append(SysColor.ColorText($"{QualityNames[i]} {rates[i]}%", SysColor.GetQualityColor(i + 1)));
        }
        rateText.text = sb.ToString();
    }

    // 刷新卡位出卡：按共享商店品质概率随机出一张，该玩家的许愿英雄在同品质内权重×3
    public int GetRandomShopHeroId(int pid)
    {
        return HeroSelectionTool.GetRandomHeroIdForSharedShop(pid);
    }

    // 独立买卡模式刷牌：按玩家等级(PlayerLevelConfig)品质概率出一张，该玩家的许愿英雄在同品质内权重×3
    public int GetRandomShopHeroIdByLevel(int level, int pid)
    {
        return HeroSelectionTool.GetRandomHeroIdByLevel(level, pid);
    }

    // ---- 购买入口 ----

    // 人类购买入口：买卡成功后通知模式推进（共享=进入下一回合；独立=无）
    public bool RequestBuy(CardViewControl view, PlayerInfo player, int price)
    {
        if (!OnPlayerBuyCard(view, player, view.cardId, view.isHeroCard, price))
            return false;
        Mode?.OnHumanBought(player, view.ToOffer());
        return true;
    }

    // AI 购买入口：可见卡位买卡走 OnSold；隐藏商店（view==null）由此处把报价标记为已售出
    public bool BuyOffer(PlayerInfo player, ShopOffer offer)
    {
        if (offer == null)
            return false;

        if (!OnPlayerBuyCard(offer.view, player, offer.cardId, offer.isHero, offer.price))
            return false;

        if (offer.view == null)
            offer.sold = true;
        return true;
    }

    public bool OnPlayerBuyCard(CardViewControl ctr, PlayerInfo player, int cardId, bool isHero, int price)
    {
        // AI 买卡失败不弹提示，避免刷屏
        bool showTip = player != null && !player.isAI;

        if (player.gold < price)
        {
            if (showTip)
                SystemTip.Show("金币不足，无法购买");
            return false;
        }

        // 买走锁定卡后解除该卡位锁定（BuyCard 内部 OnSold 会清空 isLocked，故先记录）
        bool wasLocked = ctr != null && ctr.isLocked;

        if (player.BuyCard(ctr, cardId, isHero, price))
        {
            if (wasLocked)
                SetCardLocked(ctr, false);
            // AI 买卡默认后台结算，不刷新人类选卡面板；需要给玩家展示 AI 过程时正常刷新
            if (!player.isAI || AiPresentationVisible)
            {
                mySelect.UpdateCards(player);
                // 买卡后该玩家收藏变化，剩余卡片的“已拥有/同职业”提示需要重算（参照玩家不变）
                RefreshCardEffects(null);
            }
            // 通知模式：共享=触发售出倒计时/相邻刷新；独立=无
            Mode?.OnBought(new ShopOffer
            {
                cardId = cardId,
                isHero = isHero,
                price = price,
                view = ctr,
            }, player);
            return true;
        }

        // 金币足够时唯一的失败原因是新英雄卡超出背包上限
        if (showTip)
            SystemTip.Show($"英雄卡已满({GameConst.PlayerMaxHeroCards}张)，无法购买新英雄");
        return false;
    }

    public PlayerInfo GetCurrentPlayer()
    {
        return Mode?.GetActingPlayer();
    }

    public void QuickView(int pid)
    {
        if (pid >= 0)
        {
            var viewPlayer = GameManager.Instance.GetPlayer(pid);
            mySelect.QuickView(viewPlayer);
            // 只有切到玩家控制的玩家才切换卡面提示；切到 AI 时维持上一个玩家控制的玩家的判定
            if (!viewPlayer.isAI)
                RefreshCardEffects(viewPlayer);
        }
        else
        {
            mySelect.QuickViewFin();
            // 结束观战：回到上一个玩家控制的玩家的判定
            RefreshCardEffects(null);
        }
    }

    // 商店开始时：先按展示组规则重算分组，再对展示组按生命值(mark)从低到高排序，生命相同金币少的排前，再相同按pid排
    // 同时把展示组摆到8个原始槽位中居中的那一段（第1名在最左），回合顺序也按该排序；
    // 已淘汰玩家与展示组之外的玩家不占顶栏槽位、不参与共享商店轮转（后台组走单人商店）
    private void SortPlayersByScore()
    {
        GameManager.Instance.RefreshPlayerGroupsAndVisibility();

        TurnOrder = GameManager.Instance.displayGroupPids
            .Select(pid => GameManager.Instance.GetPlayer(pid))
            .Where(p => p != null && !p.isEliminated)
            .OrderBy(p => p.mark)
            .ThenBy(p => p.gold)
            .ThenBy(p => p.pid)
            .Select(p => p.pid)
            .ToArray();

        LayoutPlayersInCenterSlots(TurnOrder);
    }

    // 8个头像槽位的原始位置（按X升序），只取一次；场景只配置了前8个头像格，运行时补齐的实例不参与取位
    private Vector2[] playerSlotPos;
    private void CapturePlayerSlotPositions()
    {
        playerSlotPos = GameManager.Instance.players
            .Take(GameConst.DisplaySlotCount)
            .Select(p => p.GetComponent<RectTransform>().anchoredPosition)
            .OrderBy(pos => pos.x)
            .ToArray();
    }

    // 位置不变：按存活人数取8个固定槽位中居中的连续一段，缺人时从两端隐藏格子。
    // 例：6人用第2~7格（隐藏1、8）；5人用第2~6格（隐藏1、7、8）；7人用第1~7格（隐藏8）
    private void LayoutPlayersInCenterSlots(int[] orderedPids)
    {
        if (orderedPids == null || orderedPids.Length == 0)
            return;
        if (playerSlotPos == null || playerSlotPos.Length == 0)
            CapturePlayerSlotPositions();
        if (playerSlotPos.Length == 0)
            return;

        int count = orderedPids.Length;
        int leftGap = Mathf.Max(0, (playerSlotPos.Length - count) / 2);

        for (int i = 0; i < count; i++)
        {
            int slotIndex = Mathf.Min(leftGap + i, playerSlotPos.Length - 1);
            GameManager.Instance.players[orderedPids[i]].GetComponent<RectTransform>().anchoredPosition
                = playerSlotPos[slotIndex];
        }
    }

    // ---- 分屏顶栏布局 ----
    // 分屏前各玩家头像格的anchoredPosition（下标=pid），退出分屏时原样恢复
    private Vector2[] preSplitPlayerPos;

    /// <summary>
    /// 左右分屏顶栏：左半屏槽位放左场战斗(左玩家配对组)的存活玩家、右半屏槽位放右场战斗玩家，
    /// 各自在半屏内居中；不在两场战斗里的其余存活玩家先填左半剩余槽、再填右半剩余槽。
    /// </summary>
    public void ApplySplitTopBarLayout(int leftPid, int rightPid)
    {
        if (playerSlotPos == null || playerSlotPos.Length == 0)
            CapturePlayerSlotPositions();
        if (playerSlotPos.Length == 0)
            return;

        var players = GameManager.Instance.players;
        if (leftPid < 0 || leftPid >= players.Length || rightPid < 0 || rightPid >= players.Length)
        {
            GameLog.Warn($"分屏顶栏布局：玩家pid无效 left={leftPid} right={rightPid}");
            return;
        }
        if (preSplitPlayerPos == null)
        {
            preSplitPlayerPos = new Vector2[players.Length];
            for (int i = 0; i < players.Length; i++)
                preSplitPlayerPos[i] = players[i].GetComponent<RectTransform>().anchoredPosition;
        }

        int leftGroup = (players[leftPid].battleSide + 1) / 2;
        int rightGroup = (players[rightPid].battleSide + 1) / 2;
        var left = new List<int>();
        var right = new List<int>();
        var others = new List<int>();
        // 顶栏只摆本回合展示组成员（后台组不占槽位、不提供切镜头入口）
        foreach (int pid in GameManager.Instance.displayGroupPids)
        {
            var p = players[pid];
            if (p.isEliminated)
                continue;
            int group = (p.battleSide + 1) / 2;
            if (group == leftGroup)
                left.Add(p.pid);
            else if (group == rightGroup)
                right.Add(p.pid);
            else
                others.Add(p.pid);
        }
        // 被控人类玩家排在本半屏最前，其余按pid
        left.Sort((a, b) => { int ra = a == leftPid ? 0 : 1, rb = b == leftPid ? 0 : 1; return ra != rb ? ra - rb : a - b; });
        right.Sort((a, b) => { int ra = a == rightPid ? 0 : 1, rb = b == rightPid ? 0 : 1; return ra != rb ? ra - rb : a - b; });

        int half = playerSlotPos.Length / 2;
        foreach (var pid in others)
        {
            if (left.Count < half)
                left.Add(pid);
            else
                right.Add(pid);
        }
        PlacePlayersInSlots(left, 0, half);
        PlacePlayersInSlots(right, half, playerSlotPos.Length - half);
        GameLog.Debug($"分屏顶栏布局：左半屏{left.Count}人 右半屏{right.Count}人");
    }

    /// <summary>把一组玩家摆到指定槽位段内居中（段内缺人时两端留空）</summary>
    private void PlacePlayersInSlots(List<int> pids, int slotStart, int slotCount)
    {
        if (slotCount <= 0)
            return;
        int gap = Mathf.Max(0, (slotCount - pids.Count) / 2);
        for (int i = 0; i < pids.Count; i++)
        {
            int slot = Mathf.Min(slotStart + gap + i, slotStart + slotCount - 1);
            GameManager.Instance.players[pids[i]].GetComponent<RectTransform>().anchoredPosition = playerSlotPos[slot];
        }
    }

    /// <summary>退出分屏：恢复分屏前各玩家头像格位置（未进入过分屏则无操作）</summary>
    public void RestoreSplitTopBarLayout()
    {
        if (preSplitPlayerPos == null)
            return;
        var players = GameManager.Instance.players;
        for (int i = 0; i < players.Length && i < preSplitPlayerPos.Length; i++)
            players[i].GetComponent<RectTransform>().anchoredPosition = preSplitPlayerPos[i];
        preSplitPlayerPos = null;
    }

    private void CheckEraBonusGold()
    {
        if(GameManager.Instance.year <= 2)
            return;

        // 获取所有存活玩家（已淘汰玩家不参与落后补金）
        var players = new List<(int id, int gold)>();
        foreach (var player in GameManager.Instance.players)
        {
            if (!player.isEliminated)
                players.Add((player.pid, player.gold));
        }
        if (players.Count < 3)
            return;

        // 按金币数量升序排序
        players.Sort((a, b) => a.gold.CompareTo(b.gold));

        if(players[0].gold == players[1].gold && players[1].gold == players[2].gold)
        {
            
        }
        else
        {
            if (players[0].gold < players[1].gold)
            {
                GameManager.Instance.GetPlayer(players[0].id).AddGold(2);
                if (players[1].gold < players[2].gold)
                {
                    GameManager.Instance.GetPlayer(players[1].id).AddGold(2);
                    GameManager.Instance.GetPlayer(players[2].id).AddGold(1);
                }
                else
                {
                    GameManager.Instance.GetPlayer(players[1].id).AddGold(1);
                    GameManager.Instance.GetPlayer(players[2].id).AddGold(1);
                }
            }
            else
            {
                GameManager.Instance.GetPlayer(players[0].id).AddGold(2);
                GameManager.Instance.GetPlayer(players[1].id).AddGold(2);
                // 第三名(players[2])不加金币，原来AddGold(0)会触发异常
            }
        }
    }

    // 调试用：给人类玩家按掉落池（ItemConfig 的回合门槛 + 权重）随机发放 10 个道具，仅 Debug.isDebugBuild 生效
    public static void DebugGiveRandomItems()
    {
        if (!Debug.isDebugBuild)
            return;

        var p1 = GameManager.Instance.GetPlayer(0);
        // 调试：先清空背包中未装备的道具（保留已装备的），避免每轮累积把装备区塞满
        int cleared = p1.items.RemoveAll(slot => slot.HeroId == 0);
        if (cleared > 0)
            GameLog.Debug($"调试清理：玩家0 清除背包中 {cleared} 件未装备道具");
        int round = Math.Max(1, GameManager.Instance.year + 1); // 商店阶段对应的是即将开打的回合
        int given = 0;
        for (int i = 0; i < 6; i++)
        {
            int itemId = WorldManager.RollDropItem(round);
            if (itemId <= 0)
                continue;
            p1.AddItemCard(itemId);
            given++;
        }

        if (given > 0)
            GameLog.Debug($"调试随机道具：玩家0 按掉落规则获得 {given} 个（回合{round}）");

        // 调试：额外固定发放新增消耗品（西洋镜 / 无字天书 / 分解锤），不受回合门槛限制，方便测试
        int[] extraItemIds = { 401009, 401010, 401011 };
        foreach (int extraItemId in extraItemIds)
            p1.AddItemCard(extraItemId);
        GameLog.Debug("调试固定道具：玩家0 获得 西洋镜(401009) + 无字天书(401010) + 分解锤(401011)");
    }

    private void BeginEraCommon()
    {
        // 新商店阶段的公共开场：重置回合/era 状态、记录开局金币、落后补金（已淘汰玩家不参与）
        foreach (var player in GameManager.Instance.players)
        {
            if (!player.isEliminated)
                player.OnEra(era);
        }

        eraText.text = ConfigManager.GetYearName(GameManager.Instance.scenarioId, ShopCfg.Id);

        for (int i = 0; i < playerStartGold.Length && i < GameManager.Instance.players.Length; i++)
        {
            if (!GameManager.Instance.GetPlayer(i).isEliminated)
            {
                GameManager.Instance.GetPlayer(i).SetRoundOver(false);
                playerStartGold[i] = GameManager.Instance.GetPlayer(i).gold; // 记录开局金币
            }
        }

        CheckEraBonusGold();

        era++;

        GameManager.Instance.PlaySound("Sounds/page");
    }

    private ShopMode CreateMode(ShopModeType type)
    {
        switch (type)
        {
            case ShopModeType.Independent:
                return new IndependentShopMode();
            case ShopModeType.Shared:
            default:
                return new SharedShopMode();
        }
    }

    public void ShopBegin()
    {
        // 玩家已生命耗尽、游戏结束：不再开启新回合商店
        if (GameOver)
        {
            GameLog.Warn("游戏已结束，忽略 ShopBegin");
            return;
        }

        GameLog.Debug("ShopBegin");

        // 新商店阶段开始，先清掉上一回合 ShopEnd 留下的结束标记：
        // 否则本阶段若走提前 RequestEnd 的分支（如"已无存活玩家"），IsShopEnd 仍为 true 会让 RequestEnd 直接返回，
        // 既不执行 ShopEnd 也不进入战斗，本回合就永远结束不了
        IsShopEnd = false;

        // 新商店阶段：AI 购买默认后台结算（是否需要展示过程由商店模式按是否有待选牌的人类决定）
        AiPresentationVisible = false;

        var shopOpenIndex = GameManager.Instance.year; //第几场比赛
        ShopCfg = GameRoundConfig.GetConfig(Math.Min(100, shopOpenIndex + 1));

        // 进入商店前按本回合类型强制重算展示组/后台组并同步头像显隐：
        // PVP 回合全部存活玩家打散均分前后台（人类席位固定前台），PVE 回合按排名取前台组；已淘汰或不在展示组的玩家一律隐藏
        GameManager.Instance.RefreshRoundPlayerGroups(ShopCfg != null && ShopCfg.RoundType == 1);

        // 新商店阶段：把刷牌权重表重置为全 1（每张卡首次全随机），权重不参与存档，读档后同样回到全 1
        HeroSelectionTool.ResetShopWeights();

        // 调试：每次商店阶段开始（含开局与战后回商店）给人类玩家按掉落规则随机发 10 个道具
        DebugGiveRandomItems();

        if(hasEnterBattle || GameManager.Instance.pendingNewGameSave) //存档拉起进入游戏不重复存储；新开局首次进商店补存一次
        {
            GameManager.Instance.SaveToFile();
            GameManager.Instance.pendingNewGameSave = false;
        }

        // 商店阶段 BGM：shop1~shop4 随机一首
        BGMPlayer.Instance.PlaySound("BGMs/shop" + (SysRandom.Range(0, 4) + 1));

        if (GameManager.Instance.year == 0)
        {
            GameLog.Debug("FirstRound ck");
            DivinationManager.ClearOfferCache(); // 新开局清空占卜候选缓存
            foreach (var player in GameManager.Instance.players)
            {
                if (!player.isEliminated)
                    player.FirstRound();
            }
        }

        var roundGold = ShopCfg.RoundGold;
        foreach (var player in GameManager.Instance.players)
        {
            if (!player.isEliminated)
            {
                player.RoundGold(roundGold);
                // 占卜回合开始结算（每回合经验/免费刷新/延迟与周期奖励/每回合发卡）；在清空 boughtThisShopCards 前判断上回合是否买过卡
                DivinationManager.OnShopBegin(player, player.boughtThisShopCards.Count > 0);
            }
        }

        // 每回合商店阶段重置"当回合已买入卡"记录：当回合买入的新卡当回合不卖
        foreach (var player in GameManager.Instance.players)
            player.boughtThisShopCards.Clear();

        SortPlayersByScore();

        // 全部玩家都已淘汰：没有可开启商店的对象，直接进入结算流程
        if (TurnOrder == null || TurnOrder.Length == 0)
        {
            GameLog.Error("商店开始失败：已无存活玩家");
            RequestEnd();
            return;
        }

        // AI进商店：先把背包里的材料装备随机两两合成高级装备，再给英雄穿装备、自动使用消耗品（三方法内部只对 AI 生效）
        foreach (var aiPlayer in GameManager.Instance.players)
        {
            if (aiPlayer.isEliminated)
                continue;
            aiPlayer.AutoCombineItems();
            aiPlayer.AutoEquipItems();
            aiPlayer.AutoUseItems();
        }

        GameManager.Instance.year++;
        era = 0;

        BeginEraCommon();

        // 依据本回合配置选择商店模式（0=共享轮换，1=独立买卡）
        Mode = CreateMode((ShopModeType)ShopCfg.ShopType);
        Mode.Bind(this);

        // 回合结束后、买卡前：AI 经验检查（总经验低于期望时按概率花金币买经验；先于商店生成，升级可影响本回合商店品质）
        foreach (var aiP in GameManager.Instance.players)
        {
            if (aiP.isAI && !aiP.isEliminated)
                PlayerAI.ShopBegin(aiP);
        }

        // 占卜：AI / 托管玩家达到解锁等级后自动占卜（优先高品质），避免 AI 不参与占卜
        foreach (var aiP in GameManager.Instance.players)
        {
            if ((aiP.isAI || aiP.isTrustee) && !aiP.isEliminated)
                DivinationManager.TryAutoPick(aiP);
        }

        // 4/6/8级：AI / 托管玩家每回合自动检查许愿（先于商店生成，许愿英雄在本回合同样×3权重；已许愿/未解锁自动跳过）
        foreach (var aiP in GameManager.Instance.players)
        {
            if ((!aiP.isAI && !aiP.isTrustee) || aiP.isEliminated)
                continue;
            for (int slot = 0; slot < GameConst.WishSlotCount; slot++)
                PlayerAI.CheckWish(aiP, slot);
        }

        Mode.Begin();
        RefreshRateText(); // 新回合开始刷新稀有度概率文本
        shopCoroutine = StartCoroutine(Mode.Drive());
    }

    /// <summary>由商店模式在本阶段结束时调用：进入战斗</summary>
    public void RequestEnd()
    {
        if (GameOver)
            return;
        if (IsShopEnd)
            return;
        IsShopEnd = true;
        StartCoroutine(ShopEnd());
    }

    private IEnumerator ShopEnd()
    {
        IsShopEnd = true;
        // 商店阶段结束：恢复 AI 购买的默认后台表现
        AiPresentationVisible = false;

        yield return new WaitForSeconds(0.5f);
        if(shopCoroutine != null)
            StopCoroutine(shopCoroutine);
        shopCoroutine = null;

        Mode?.End();

        // 共享商店阶段：后台组不参与共享店轮转，在这里（商店结束、进战斗前）按单人商店口径同步结算买卡。
        // 放在阶段结束时结算，商店期间排行榜/顶栏看到的是本回合发钱后的金币，不会出现"后台组开局就是0元"的错觉
        if (Mode != null && Mode.Type == ShopModeType.Shared)
            BackgroundShopRunner.RunAll(GameManager.Instance.backgroundGroupPids);

        GameManager.Instance.ClearTurn();

        var movingCardImages = GameObject.FindGameObjectsWithTag("MovingCard");
        foreach(var img in movingCardImages)
            Destroy(img);

        PanelManager.Instance.GetTooltip<BaseTooltip>()?.HideTooltip();
        // 进入战斗前隐藏商店卡片层的特效
        for (int i = 0; i < cardViews.Count; i++)
            cardViews[i].ShowEffectLayer(false);
        PanelManager.Instance.HideShop();
        // 商店结束进入战斗
        GameManager.Instance.PlaySound("Sounds/biang");
        WorldManager.Instance.BattleBegin(); 
        hasEnterBattle = true;

        for (int i = 0; i < GameManager.Instance.players.Length; i++)
            GameManager.Instance.GetPlayer(i).SetRoundOver(false);
    }
}
