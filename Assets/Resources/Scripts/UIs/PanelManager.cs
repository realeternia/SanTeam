using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PanelManager : MonoBehaviour
{
    public static PanelManager Instance;
    private void Awake()
    {
        Instance = this;
    }

    // 面板改为运行时动态加载创建：首次 Show 时从 Resources/Prefabs 实例化并缓存，
    // Hide 只隐藏不销毁，避免商店等面板的运行时状态（回合/购买记录/单例引用）丢失
    public GameObject cardShopPanel;
    private GameObject rankPanel;
    private GameObject rankPlayerPanel;
    private GameObject saveLoadPanel;
    private GameObject likeHeroPanel;
    private GameObject divinationPanel;
    private GameObject giftBoxPanel;
    private GameObject bagPanel;
    private GameObject sideBar;
    private GameObject gameResultPanel;
    private GameObject studentTalentPanel;
    private GameObject playerSelectPanel;

    public GameObject tipNode;

    // Tooltip 运行时动态创建并挂到 tipNode 下（首次访问时加载，之后缓存复用）
    // 英雄/羁绊提示共用同一缓存：两者不会同时显示，新的创建前会隐藏旧的
    private BaseTooltip tooltip;

    public List<GameObject> openPanelList;

    // Start is called before the first frame update
    void Start()
    {
        // 面板已改为动态加载，开局先创建登录/存档面板（其 Start 会继续走游戏初始化流程）
        // Tooltip 按需创建：首次经 GetTooltip() 实例化并挂到 tipNode 下，调用入口统一走 PanelManager
        // 配置了调试阵容时跳过登录面板，由 WorldManager 直接开战
        if (GameManager.Instance != null && GameManager.Instance.HasDebugLineup())
        {
            // 根节点本身是满屏遮罩图，正常流程由面板开关（ChangePanelCount）在无面板时关掉；
            // 调试流程不经过任何面板，这里直接关掉，否则整块遮罩会盖住战斗画面
            gameObject.SetActive(false);
            return;
        }
        ShowSaveLoad();
    }

    // 从 Resources/Prefabs 动态加载并实例化 Tooltip（挂到 tipNode 下，每种只创建一次）
    // 泛型返回具体类型：填充内容用 GetTooltip<TooltipHero>() / GetTooltip<TooltipFriend>() / GetTooltip<TooltipItem>()（能拿到 ShowTooltip），
    // 仅隐藏用 GetTooltip<BaseTooltip>()（返回当前缓存的提示，不关心具体类型）
    public T GetTooltip<T>() where T : BaseTooltip
    {
        // 仅隐藏用：直接返回当前缓存的提示
        if (typeof(T) == typeof(BaseTooltip))
            return tooltip as T;
        // 填充用：缓存类型不匹配时重建并隐藏旧的（英雄/羁绊复用同一缓存，两者不会同时显示）
        if (tooltip == null || !(tooltip is T))
        {
            if (tooltip != null)
                tooltip.HideTooltip();
            tooltip = CreateTooltip(typeof(T));
        }
        return tooltip as T;
    }

    // 加载指定 Tooltip 预制体并实例化到 tipNode 下；预制体缺少对应 Tooltip 组件时运行时挂载
    private BaseTooltip CreateTooltip(System.Type tooltipType)
    {
        string prefabName = tooltipType == typeof(TooltipFriend) ? "ToolTipFriend"
            : tooltipType == typeof(TooltipItem) ? "ToolTipItem"
            : tooltipType == typeof(TooltipDivination) ? "ToolTipDivination"
            : tooltipType == typeof(TooltipSideHeroSkill) ? "ToolTipHeroSkill"
            : "ToolTipHero";
        if (tipNode == null)
        {
            GameLog.Error("PanelManager tipNode 未在场景中配置");
            return null;
        }
        var prefab = Resources.Load<GameObject>("Prefabs/" + prefabName);
        if (prefab == null)
        {
            GameLog.Error($"PanelManager {prefabName} 预制体加载失败: Prefabs/{prefabName}");
            return null;
        }
        var go = Instantiate(prefab, tipNode.transform);
        var comp = go.GetComponent<BaseTooltip>();
        if (comp == null)
        {
            if (!typeof(BaseTooltip).IsAssignableFrom(tooltipType))
            {
                GameLog.Error($"PanelManager {prefabName} 无法创建 Tooltip 类型 {tooltipType.Name}");
                Destroy(go);
                return null;
            }
            comp = (BaseTooltip)go.AddComponent(tooltipType);
        }
        else if (!tooltipType.IsInstanceOfType(comp))
        {
            GameLog.Error($"PanelManager {prefabName} 已存在其他 Tooltip 组件，无法创建 {tooltipType.Name}");
            Destroy(go);
            return null;
        }
        return comp;
    }

    // 从 Resources/Prefabs/UIs 动态加载并实例化面板（挂在当前节点下，根节点为拉伸锚点铺满全屏）
    private GameObject LoadPanel(string prefabName)
    {
        var prefab = Resources.Load<GameObject>("Prefabs/UIs/" + prefabName);
        if (prefab == null)
        {
            GameLog.Error($"PanelManager 面板预制体加载失败: Prefabs/UIs/{prefabName}");
            return null;
        }
        return Instantiate(prefab, transform);
    }

    public void ShowShop()
    {
        if (cardShopPanel == null)
            cardShopPanel = LoadPanel("ShopPanelBg");
        if (cardShopPanel == null)
            return;
        cardShopPanel.SetActive(true);
      //  cardShopTxt.SetActive(true);

        // 每次进入商店都重算顶部玩家列表（读档复用面板时不会走 ShopBegin）
        var shopManager = cardShopPanel.GetComponent<CardShopManager>();
        if (shopManager != null)
            shopManager.RefreshPlayerList();

        ChangePanelCount(cardShopPanel, true);
    }

    public void HideShop()
    {
        if (cardShopPanel == null)
            return;
        cardShopPanel.SetActive(false);
     //   cardShopTxt.SetActive(false);

        ChangePanelCount(cardShopPanel, false);
    }
    
    public void ShowBag()
    {
        GameManager.Instance.PlaySound("Sounds/deck");
        // 覆盖面板打开前先隐藏商店卡片特效，关闭回到商店时由 CardShopManager.OnShow 恢复
        CardShopManager.Instance?.HideCardEffects();
        if (bagPanel == null)
            bagPanel = LoadPanel("BagPanel");
        if (bagPanel == null)
            return;
        bagPanel.SetActive(true);
        bagPanel.GetComponent<BagControl>().OnShow();

        ChangePanelCount(bagPanel, true);
    }

    public void HideBag()
    {
        if (bagPanel == null)
            return;
        GameManager.Instance.PlaySound("Sounds/deck");
        bagPanel.SetActive(false);
        bagPanel.GetComponent<BagControl>().OnHide();

        ChangePanelCount(bagPanel, false);
    }

    // ---------------- 场外星图 ----------------

    // 打开星图（科技树）页
    public void ShowStudentTalent()
    {
        GameManager.Instance.PlaySound("Sounds/deck");
        if (studentTalentPanel == null)
            studentTalentPanel = LoadPanel("StudentTalentPanel");
        if (studentTalentPanel == null)
            return;
        studentTalentPanel.SetActive(true);
        studentTalentPanel.transform.SetAsLastSibling();
        var ctrl = studentTalentPanel.GetComponent<StudentTalentPanelControl>();
        if (ctrl != null)
            ctrl.OnShow();

        ChangePanelCount(studentTalentPanel, true);
    }

    public void HideStudentTalent()
    {
        if (studentTalentPanel == null)
            return;
        GameManager.Instance.PlaySound("Sounds/deck");
        var ctrl = studentTalentPanel.GetComponent<StudentTalentPanelControl>();
        if (ctrl != null)
            ctrl.OnHide();
        studentTalentPanel.SetActive(false);

        ChangePanelCount(studentTalentPanel, false);
        RefreshBagIfOpen();
    }

    // 场外领取装备后，如果背包正开着则刷新道具列表
    public void RefreshBagIfOpen()
    {
        if (bagPanel != null && bagPanel.activeSelf)
        {
            var bag = bagPanel.GetComponent<BagControl>();
            if (bag != null)
            {
                bag.UpdateView();
                bag.UpdateEquips();
                bag.RefreshWorldTab();
            }
        }
    }

    // 获得道具表现：图标从屏幕中心飞向背包道具栏，飞完后刷新背包显示新道具（占卜/礼盒等来源共用）
    public void PlayItemsFlyToBag(List<int> itemIds)
    {
        var bag = bagPanel != null ? bagPanel.GetComponent<BagControl>() : null;
        if (bag == null || !bag.gameObject.activeInHierarchy || itemIds == null || itemIds.Count == 0)
        {
            RefreshBagIfOpen();
            return;
        }
        bag.PlayItemsFlyToBag(itemIds, RefreshBagIfOpen);
    }

    /// <summary>统一在 PanelManager 下打开全屏答题面板，避免被页签裁切或复用旧实例。</summary>
    public void ShowStudentQuiz(Action onClosed)
    {
        StudentQuizView.Close();
        StudentQuizView.Show(transform, onClosed);
    }

    /// <summary>统一在 PanelManager 下打开小游戏选择面板（与答题平级）。</summary>
    public void ShowMiniGame(Action onClosed)
    {
        GameMiniGamePanel.Close();
        GameMiniGamePanel.Show(transform, onClosed);
    }

    // 玩家选择面板：从候选玩家中单选一位，确定/取消通过回调通知调用方
    public void ShowPlayerSelect(List<int> candidatePlayerIds, int defaultSelectedId, System.Action<int> onConfirm, System.Action onCancel)
    {
        GameManager.Instance.PlaySound("Sounds/click");
        if (playerSelectPanel == null)
            playerSelectPanel = LoadPanel("GamePlayerSelectPanel");
        if (playerSelectPanel == null)
        {
            GameLog.Error("PanelManager 玩家选择面板加载失败: Prefabs/UIs/GamePlayerSelectPanel");
            return;
        }

        playerSelectPanel.SetActive(true);
        playerSelectPanel.transform.SetAsLastSibling();

        var control = playerSelectPanel.GetComponent<PlayerSelectPanelControl>();
        if (control == null)
        {
            GameLog.Error("PanelManager 玩家选择面板上缺少 PlayerSelectPanelControl 组件");
            return;
        }
        control.Initialize(candidatePlayerIds, defaultSelectedId, onConfirm, onCancel);

        ChangePanelCount(playerSelectPanel, true);
    }

    public void HidePlayerSelect()
    {
        if (playerSelectPanel == null)
            return;
        playerSelectPanel.SetActive(false);

        ChangePanelCount(playerSelectPanel, false);
    }

    public void ShowRank()
    {
        GameManager.Instance.PlaySound("Sounds/deck");
        CardShopManager.Instance?.HideCardEffects();
        if (rankPanel == null)
            rankPanel = LoadPanel("RankInfoPanel");
        if (rankPanel == null)
            return;
        rankPanel.SetActive(true);
        rankPanel.GetComponent<RankPanelManager>().OnShow();

        ChangePanelCount(rankPanel, true);        
    }

    public void HideRank()
    {
        if (rankPanel == null)
            return;
        GameManager.Instance.PlaySound("Sounds/deck");
        rankPanel.SetActive(false);
        rankPanel.GetComponent<RankPanelManager>().OnHide();

        ChangePanelCount(rankPanel, false);        
    }
    
    public void ShowRankPlayer()
    {
        GameManager.Instance.PlaySound("Sounds/deck");
        CardShopManager.Instance?.HideCardEffects();
        if (rankPlayerPanel == null)
            rankPlayerPanel = LoadPanel("PlayerInfoPanel");
        if (rankPlayerPanel == null)
            return;
        rankPlayerPanel.SetActive(true);
        rankPlayerPanel.GetComponent<RankPlayerPanelManager>().OnShow();

        ChangePanelCount(rankPlayerPanel, true);        
    }

    public void HideRankPlayer()
    {
        if (rankPlayerPanel == null)
            return;
        GameManager.Instance.PlaySound("Sounds/deck");
        rankPlayerPanel.SetActive(false);
        rankPlayerPanel.GetComponent<RankPlayerPanelManager>().OnHide();

        ChangePanelCount(rankPlayerPanel, false);        
    }

    // 登录/存档面板：开始画面 + 读档/新游戏。预制体未绑定脚本，首次加载时动态补挂 SaveLoadPanelControl
    public void ShowSaveLoad()
    {
        if (saveLoadPanel == null)
            saveLoadPanel = LoadPanel("SaveLoadPanel");
        if (saveLoadPanel == null)
            return;

        if (saveLoadPanel.GetComponent<SaveLoadPanelControl>() == null)
            saveLoadPanel.AddComponent<SaveLoadPanelControl>();

        saveLoadPanel.SetActive(true);
        saveLoadPanel.transform.SetAsLastSibling();

        ChangePanelCount(saveLoadPanel, true);
    }

    public void HideSaveLoad()
    {
        if (saveLoadPanel == null)
            return;
        saveLoadPanel.SetActive(false);

        ChangePanelCount(saveLoadPanel, false);
    }

    // 许愿面板（LikeHeroPanel）：隐藏品质1的卡，底部“确定”/右上角“关闭”，onDone 在关闭时回调
    public void ShowWish(int slot, int pid, System.Action onDone)
    {
        if (likeHeroPanel == null)
            likeHeroPanel = LoadPanel("LikeHeroPanel");
        if (likeHeroPanel == null)
        {
            GameLog.Error("PanelManager 许愿面板加载失败: Prefabs/UIs/LikeHeroPanel");
            onDone?.Invoke();
            return;
        }

        likeHeroPanel.SetActive(true);
        likeHeroPanel.transform.SetAsLastSibling(); // 覆盖在背包等面板之上

        var control = likeHeroPanel.GetComponent<LikeHeroPanelControl>();
        if (control == null)
            GameLog.Error("PanelManager 许愿面板上缺少 LikeHeroPanelControl 组件");
        else
            control.ShowWishPanel(slot, pid, onDone);

        ChangePanelCount(likeHeroPanel, true);
    }

    public void HideLikeHero()
    {
        if (likeHeroPanel == null)
            return;
        likeHeroPanel.SetActive(false);

        ChangePanelCount(likeHeroPanel, false);
    }

    // 占卜面板（GameDivinationPanel）：3 选 1 强化符文，底部按钮=花金币刷新，onDone 在关闭时回调
    public void ShowDivination(int slot, int pid, System.Action onDone)
    {
        if (divinationPanel == null)
            divinationPanel = LoadPanel("GameDivinationPanel");
        if (divinationPanel == null)
        {
            GameLog.Error("PanelManager 占卜面板加载失败: Prefabs/UIs/GameDivinationPanel");
            onDone?.Invoke();
            return;
        }

        divinationPanel.SetActive(true);
        divinationPanel.transform.SetAsLastSibling(); // 覆盖在背包等面板之上

        var control = divinationPanel.GetComponent<LikeHeroPanelControl>();
        if (control == null)
            GameLog.Error("PanelManager 占卜面板上缺少 LikeHeroPanelControl 组件");
        else
            control.ShowDivinationPanel(slot, pid, onDone);

        ChangePanelCount(divinationPanel, true);
    }

    public void HideDivination()
    {
        if (divinationPanel == null)
            return;
        divinationPanel.SetActive(false);

        ChangePanelCount(divinationPanel, false);
    }

    // 礼盒选择面板（GameGiftBoxPanel）：装备礼盒/羁绊礼盒点击后打开，从候选中选1件；关闭后礼盒保留在背包可再次打开
    public void ShowGiftBox(int pid, int boxItemId)
    {
        if (giftBoxPanel == null)
            giftBoxPanel = LoadPanel("GameGiftBoxPanel");
        if (giftBoxPanel == null)
        {
            GameLog.Error("PanelManager 礼盒面板加载失败: Prefabs/UIs/GameGiftBoxPanel");
            return;
        }
        var control = giftBoxPanel.GetComponent<GiftBoxPanelControl>();
        if (control == null)
            control = giftBoxPanel.AddComponent<GiftBoxPanelControl>();
        giftBoxPanel.SetActive(true);
        giftBoxPanel.transform.SetAsLastSibling(); // 覆盖在背包等面板之上
        control.ShowGiftBox(pid, boxItemId, null);

        ChangePanelCount(giftBoxPanel, true);
    }

    public void HideGiftBox()
    {
        if (giftBoxPanel == null)
            return;
        giftBoxPanel.SetActive(false);

        ChangePanelCount(giftBoxPanel, false);
    }

    // 占卜结果展示弹窗（复用礼盒面板 GameGiftBoxPanel）：展示掷出的英雄/道具条目，只能点「确认领取」执行 onConfirm
    public void ShowDivinationReveal(int pid, string title, string tip, List<GiftBoxEntry> entries, Action onConfirm)
    {
        if (giftBoxPanel == null)
            giftBoxPanel = LoadPanel("GameGiftBoxPanel");
        if (giftBoxPanel == null)
        {
            GameLog.Error("PanelManager 占卜结果面板加载失败: Prefabs/UIs/GameGiftBoxPanel");
            onConfirm?.Invoke();
            return;
        }
        var control = giftBoxPanel.GetComponent<GiftBoxPanelControl>();
        if (control == null)
            control = giftBoxPanel.AddComponent<GiftBoxPanelControl>();
        giftBoxPanel.SetActive(true);
        giftBoxPanel.transform.SetAsLastSibling(); // 覆盖在背包等面板之上
        control.ShowReveal(pid, title, tip, entries, onConfirm);

        ChangePanelCount(giftBoxPanel, true);
    }

    // 占卜·工匠直选弹窗（复用礼盒面板）：从候选成装中任选1件，确认后回传所选道具Id直接发放，不产生礼盒道具
    public void ShowDivinationChoice(int pid, string title, string tip, List<int> choices, Action<int> onConfirm)
    {
        if (giftBoxPanel == null)
            giftBoxPanel = LoadPanel("GameGiftBoxPanel");
        if (giftBoxPanel == null)
        {
            GameLog.Error("PanelManager 占卜选择面板加载失败: Prefabs/UIs/GameGiftBoxPanel，自动发放首个候选");
            if (onConfirm != null && choices != null && choices.Count > 0)
                onConfirm.Invoke(choices[0]);
            return;
        }
        var control = giftBoxPanel.GetComponent<GiftBoxPanelControl>();
        if (control == null)
            control = giftBoxPanel.AddComponent<GiftBoxPanelControl>();
        giftBoxPanel.SetActive(true);
        giftBoxPanel.transform.SetAsLastSibling(); // 覆盖在背包等面板之上
        control.ShowDirectChoice(pid, title, tip, choices, onConfirm);

        ChangePanelCount(giftBoxPanel, true);
    }

    // 右侧滑出侧边栏：首次从 Resources/Prefabs/SideBar 实例化并缓存，子面板预制体按 panelName 加载到 SideBar 内容节点
    public void ShowSideBar(string panelName, System.Action<GameObject> onCreated = null)
    {
        GameManager.Instance.PlaySound("Sounds/deck");
        if (sideBar == null)
            sideBar = LoadPanel("SideBar");
        if (sideBar == null)
            return;
        sideBar.SetActive(true);
        sideBar.GetComponent<SideBar>().OnShow(panelName, onCreated);

        ChangePanelCount(sideBar, true);
    }

    // 收起侧边栏：等滑出动画播完再隐藏并移除面板计数，避免中途被根节点隐藏打断动画
    public void HideSideBar(System.Action onComplete = null)
    {
        if (sideBar == null)
        {
            onComplete?.Invoke();
            return;
        }
        GameManager.Instance.PlaySound("Sounds/deck");
        sideBar.GetComponent<SideBar>().OnHide(() =>
        {
            sideBar.SetActive(false);
            ChangePanelCount(sideBar, false);
            onComplete?.Invoke();
        });
    }

    public void ShowGameResult()
    {
        if (gameResultPanel == null)
            gameResultPanel = LoadPanel("GameResultPanel");
        if (gameResultPanel == null)
            return;
        gameResultPanel.SetActive(true);
        gameResultPanel.GetComponent<GameResultPanelManager>().OnShow();

        ChangePanelCount(gameResultPanel, true);
    }

    public void HideGameResult()
    {
        if (gameResultPanel == null)
            return;
        gameResultPanel.GetComponent<GameResultPanelManager>().OnHide();
        gameResultPanel.SetActive(false);

        ChangePanelCount(gameResultPanel, false);
    }

    // 回到游戏初始界面：关闭商店并重建登录/存档面板（首次创建会重新走一遍开场流程）
    public void BackToStartScreen()
    {
        HideShop();

        if (studentTalentPanel != null)
        {
            ChangePanelCount(studentTalentPanel, false);
            Destroy(studentTalentPanel);
            studentTalentPanel = null;
        }
        if (saveLoadPanel != null)
        {
            ChangePanelCount(saveLoadPanel, false);
            Destroy(saveLoadPanel);
            saveLoadPanel = null;
        }
        if (likeHeroPanel != null)
        {
            ChangePanelCount(likeHeroPanel, false);
            Destroy(likeHeroPanel);
            likeHeroPanel = null;
        }
        if (divinationPanel != null)
        {
            ChangePanelCount(divinationPanel, false);
            Destroy(divinationPanel);
            divinationPanel = null;
        }
        if (giftBoxPanel != null)
        {
            ChangePanelCount(giftBoxPanel, false);
            Destroy(giftBoxPanel);
            giftBoxPanel = null;
        }
        ShowSaveLoad();
    }

    public void SendSignal(string name, string parm1, int parm2)
    {
        GameLog.Debug($"PanelManager SendSignal {name} {parm1} {parm2}");
        foreach (var panel in openPanelList)
        {
            GameLog.Debug($"PanelManager SendSignal {panel.name} {name} {parm1} {parm2}");
            if (panel.TryGetComponent<IPanelEvent>(out IPanelEvent p))
                p.SendSignal(name, parm1, parm2);
        }
    }

    private void ChangePanelCount(GameObject panel, bool isShow)
    {
        if(isShow)
        {
            if(!openPanelList.Contains(panel))
                openPanelList.Add(panel);
        }
        else
            openPanelList.Remove(panel);
        if(openPanelList.Count <= 0)
            this.gameObject.SetActive(false);
        else
            this.gameObject.SetActive(true);
    }

    // Update is called once per frame
    void Update()
    {
        
    }

}
