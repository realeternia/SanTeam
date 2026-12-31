using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CommonConfig;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class BagControl : MonoBehaviour, IPanelEvent
{
    public Button closeBtn;

    public Button fieldAutoBtn;
    public Button aiSwitchBtn;

    // 背包区域切换按钮：英雄区 / 士兵区互斥显示
    public Button bagHeroBtn;
    public Button bagSoldierBtn;


    // Start is called before the first frame update
    // 声明一个列表用于缓存 cell 对象
    private List<GameObject> cellCache = new List<GameObject>();

    // 士兵升级特效：EffectUI/Open_GiftBox_FX_2，按士兵卡面尺寸缩放
    private const string SoldierLevelFxPath = "Prefabs/EffectUI/Open_GiftBox_FX_2";
    private const float SoldierLevelFxAuthorSize = 2.5f; // 特效预制体原始直径（画布单位）
    private const float SoldierLevelFxDuration = 3f;     // 播完自动销毁
    public GameObject bagHeroRegion;
    public GameObject bagSoldierRegion;
    public GameObject bagItemRegion;
    public GameObject fieldRegion;

    // 世界页签：由 BagPanel.prefab 提供 PanelWorld 与入口按钮
    [SerializeField] private GameObject worldPanel;
    [SerializeField] private Button worldBtn;
    [SerializeField] private StudentWorldTabControl worldTab;
    // 背包页签：英雄 / 战略 / 世界
    private enum BagTab { Hero, Strategy, World }
    private BagTab currentTab = BagTab.Hero;
    public BagRecycler bagInfo;

    public TMP_Text infoText;
    public TMP_Text expText;
    public Image expBar;
    public Button buyExpBtn;
    public TMP_Text sodInfoText;
    public Button sodLvupBtn;
    public Button[] loveBtn;
    // 占卜（强化符文）按钮：与许愿并排，按玩家等级3/5/7级解锁
    public Button[] divBtn;
    // 占卜图标上的提示文字：条件奖励未满足显示「xx回合后 / xx级后」，满足后显示「可领取」
    public TMP_Text[] divHintText;
    // 占卜槽位刷新签名（等级/回合/已选占卜/待领取数量变化时刷新图标）
    private int lastDivRefreshKey;
    // 调试“重置”按钮（仅 Debug 构建可见）：重置当前玩家所有许愿和占卜
    public Button resetBtn;

    // 许愿/占卜槽位未选择时的图标（未解锁用黑白图、已解锁可点击用原色图）
    private const string WishSlotIconPath = "Textures/wish";
    private const string DivSlotIconPath = "Textures/divination";
    private const string WishSlotGrayIconPath = "Textures/wish_gray";
    private const string DivSlotGrayIconPath = "Textures/divination_gray";
    // 是否正在按住已选择的槽位显示提示（松开时隐藏）
    private bool slotTooltipShowing;

    public PlayerInfo bindPlayer;
    public MySelectControl mySelect;

    public TMP_Text sod1AttackText;
    public TMP_Text sod1ArmorText;
    public TMP_Text sod1MagicRText;
    public TMP_Text sod1HpText;

    public TMP_Text sod2AttackText;
    public TMP_Text sod2ArmorText;
    public TMP_Text sod2MagicRText;
    public TMP_Text sod2HpText;

    void Start()
    {
        infoText.raycastTarget = false;
        OnShow();

        closeBtn.onClick.AddListener(() =>
        {      
            PanelManager.Instance.GetTooltip<BaseTooltip>()?.HideTooltip();
            DestroyAllCells();
            PanelManager.Instance.HideBag();
            CardShopManager.Instance.OnShow();
        });
        fieldAutoBtn.onClick.AddListener(() =>
        {
            var p1 = GameManager.Instance.GetPlayer(bindPlayer.pid);
            p1.AutoSetBattleCard();
            UpdateFieldView();
            UpdateExpView();

            GameManager.Instance.PlaySound("Sounds/foot");
        });
        if (bagHeroBtn != null)
        {
            bagHeroBtn.onClick.AddListener(() =>
            {
                GameManager.Instance.PlaySound("Sounds/click");
                SwitchBagTab(BagTab.Hero);
            });
        }
        if (bagSoldierBtn != null)
        {
            bagSoldierBtn.onClick.AddListener(() =>
            {
                GameManager.Instance.PlaySound("Sounds/click");
                SwitchBagTab(BagTab.Strategy);
            });
        }
        SwitchBagTab(BagTab.Hero); // 默认显示英雄页签

        // 许愿按钮：4/6/8级各解锁1个（与占卜交替），点击打开许愿面板
        InitLoveButtons();
        // 占卜按钮：与许愿并排，按玩家等级3/5/7级解锁（与许愿交替），点击打开3选1占卜面板
        InitDivButtons();
        // 调试“重置”按钮：仅 Debug 构建显示
        if (resetBtn != null)
        {
            resetBtn.onClick.AddListener(() =>
            {
                GameManager.Instance.PlaySound("Sounds/click");
                OnResetWishAndDiv();
            });
            resetBtn.gameObject.SetActive(Debug.isDebugBuild);
        }

        // 世界页签：使用 prefab 烘焙好的 PanelWorld 与入口按钮
        BindWorldTab();

        aiSwitchBtn.onClick.AddListener(() =>
        {
            GameManager.Instance.PlaySound("Sounds/click");
            if (bindPlayer == null)
            {
                GameLog.Warn("BagControl.aiSwitchBtn: 未绑定玩家，忽略托管切换");
                return;
            }
            // 局内不再允许把 AI 玩家切成人类玩家；按钮仅对人类席位生效，用于开启/取消 AI 托管
            if (!bindPlayer.isHumanSeat)
            {
                GameLog.Warn($"BagControl.aiSwitchBtn: 玩家{bindPlayer.pid}不是人类席位，忽略托管切换");
                return;
            }
            bindPlayer.SetTrustee(!bindPlayer.isTrustee);
            Bind(bindPlayer);
            GameLog.Info($"玩家{bindPlayer.pid} {(bindPlayer.isTrustee ? "开启" : "取消")}AI托管");
        });
        buyExpBtn.onClick.AddListener(() =>
        {
            if (bindPlayer == null || bindPlayer.isAI)
                return;
            if (!bindPlayer.BuyExp())
            {
                SystemTip.Show($"金币不足，购买经验需要{GameConst.ExpBuyGoldCost}金币");
                return;
            }
            UpdateExpView();
            GameManager.Instance.PlaySound("Sounds/equip");
        });
        sodLvupBtn.onClick.AddListener(() =>
        {
            if (bindPlayer == null || bindPlayer.isAI)
                return;
            if (!bindPlayer.SodLvup())
            {
                SystemTip.Show(bindPlayer.soldierLevel >= GameConst.SoldierMaxLevel
                    ? "士兵等级已满"
                    : $"金币不足，升级士兵需要{bindPlayer.GetSodLvupCost()}金币");
                return;
            }
            UpdateSodView();
            UpdateFieldView(); // 升级后补足新解锁的士兵
            PlaySoldierLevelUpFx();
            GameManager.Instance.PlaySound("Sounds/westrong");
        });

        // 5x5布阵图：最上面一行前3格、最后面一行后2格为小兵格，其余可布阵英雄
        // FieldUnit 缩小为 80x80，格子间距调小为原来的 2/3
        float cellGap = 160f * 2f / 3f;
        float half = (GameConst.FormationGridSize - 1) * cellGap * 0.5f;
        for (int i = 0; i < GameConst.FormationCellCount; i++)
        {
            GameObject fieldUnit = Instantiate(Resources.Load<GameObject>("Prefabs/UIs/Cells/FieldUnit"), fieldRegion.transform);
            var fieldUnitControl = fieldUnit.GetComponent<BagFieldUnitControl>();
            fieldUnitControl.SetInfo(i, 0);
            fieldUnitControl.bagControl = this;

            fieldUnit.GetComponent<RectTransform>().sizeDelta = new Vector2(80, 80);
            // 以原3x3网格中心(250,-331)为基准，向两侧扩展为5x5
            float xOff = cellGap * (i % GameConst.FormationGridSize);
            float yOff = cellGap * (i / GameConst.FormationGridSize);
            fieldUnit.transform.localPosition = new Vector3(260 - half + xOff, -261 + half - yOff, 0);
        }

        // 格子创建完成后刷新一次（OnShow 在格子创建前执行，需补刷）
        if (bindPlayer != null)
            UpdateFieldView();
    }

    // Update is called once per frame
    void Update()
    {
        UpdateSlotTooltipHold();
        // 等级/回合/占卜状态变化时刷新占卜槽位图标（红态与提示文字）
        if (bindPlayer != null && ComputeDivRefreshKey() != lastDivRefreshKey)
            RefreshDivButtons();
    }

    public void OnShow()
    {
        DebugAddZhugeliang();

        // 每次打开背包默认停在羁绊模式，之后由 MySelect 的切换按钮决定显示英雄还是羁绊
        if (mySelect != null)
            mySelect.SetMode(MySelectControl.ViewMode.Bond);

        var currentPlayer = CardShopManager.Instance.GetCurrentPlayer();
        // 人类席位（含托管中）优先绑定当前玩家，否则默认看主玩家
        if (currentPlayer != null && currentPlayer.isHumanSeat)
            Bind(currentPlayer);
        else
            Bind(GameManager.Instance.GetPlayer(0));
    }

    // 调试：打开背包时确保人类玩家拥有诸葛亮(101004)，便于测试英雄技能切换
    private void DebugAddZhugeliang()
    {
        if (!Debug.isDebugBuild)
            return;

        var human = GameManager.Instance.GetPlayer(0);
        if (human == null || human.cards == null || human.cards.ContainsKey(103025))
            return;

        human.cards[103025] = 1;
        GameLog.Debug("调试：背包打开时发放诸葛亮(103025)");
    }

    public void OnHide()
    {
        slotTooltipShowing = false;
        PanelManager.Instance.GetTooltip<BaseTooltip>()?.HideTooltip();
    }

    public void Bind(PlayerInfo p)
    {
        bindPlayer = p;
        UpdateView();

        // bagInfo（英雄列表）只在英雄页签显示
        if (bagInfo != null)
            bagInfo.gameObject.SetActive(!p.isAI && currentTab == BagTab.Hero);
        if (fieldAutoBtn != null)
            fieldAutoBtn.gameObject.SetActive(!p.isAI);
        if (buyExpBtn != null)
            buyExpBtn.gameObject.SetActive(!p.isAI);
        if (sodLvupBtn != null)
            sodLvupBtn.gameObject.SetActive(!p.isAI);

        UpdateFieldView();

        var soldierCfg = SoldierConfig.GetConfig(500001);
        var textAtk = (soldierCfg.Atk + bindPlayer.GetSoldierAtkAdd(soldierCfg)).ToString();
        var textHp = (soldierCfg.Hp + bindPlayer.GetEquippedSoldierHpAdd() + bindPlayer.GetSoldierHpAdd(soldierCfg)).ToString();
        UpdateExpView();
        UpdateSodView();

        RefreshAiSwitchState();
        // 非英雄页签重新绑定玩家时，保持布阵图/自动/AI 切换隐藏
        if (currentTab != BagTab.Hero)
            SetFieldChromeActive(false);

        RefreshWishButtons();
        RefreshDivButtons();

        // 世界页签打开时切换查看玩家：按新绑定的玩家刷新科技点/战绩，AI 则清空
        if (currentTab == BagTab.World && worldPanel != null && worldPanel.activeSelf && worldTab != null)
            worldTab.OnShow(bindPlayer);
    }

    // 托管按钮状态：仅人类席位显示（AI 席位隐藏），文案随托管状态切换
    private void RefreshAiSwitchState()
    {
        if (aiSwitchBtn == null)
            return;

        bool visible = bindPlayer != null && bindPlayer.isHumanSeat;
        aiSwitchBtn.gameObject.SetActive(visible);
        var label = aiSwitchBtn.GetComponentInChildren<TMP_Text>();
        if (label != null)
            label.text = bindPlayer != null && bindPlayer.isTrustee ? "取消托管" : "托管";
    }

    // 初始化许愿按钮：注册点击
    private void InitLoveButtons()
    {
        if (loveBtn == null)
            return;

        for (int i = 0; i < loveBtn.Length; i++)
        {
            if (loveBtn[i] == null)
                continue;

            int slot = i;
            loveBtn[i].onClick.AddListener(() =>
            {
                GameManager.Instance.PlaySound("Sounds/click");
                OnLoveBtnClick(slot);
            });
        }
    }

    // 世界页签入口：直接绑定 prefab 里的 WorldBtn
    private void BindWorldTab()
    {
        if (worldPanel == null || worldBtn == null || worldTab == null)
        {
            GameLog.Warn("BagControl.BindWorldTab: 世界页签 prefab 引用缺失，跳过绑定");
            return;
        }

        worldBtn.onClick.RemoveAllListeners();
        worldBtn.onClick.AddListener(() =>
        {
            if (bindPlayer == null)
            {
                GameLog.Warn("BagControl.BindWorldTab: 未绑定玩家，无法打开世界");
                return;
            }
            SwitchBagTab(BagTab.World);
        });
    }

    // 点击许愿按钮：未解锁给出解锁提示；已选择不响应（按住查看提示）；未选择打开许愿面板
    private void OnLoveBtnClick(int slot)
    {
        if (slot < 0 || slot >= GameConst.WishUnlockLevels.Length)
        {
            GameLog.Warn($"BagControl.OnLoveBtnClick: 许愿槽位{slot}超出配置范围，忽略");
            return;
        }

        if (bindPlayer == null)
        {
            GameLog.Warn("BagControl.OnLoveBtnClick: 未绑定玩家，忽略许愿");
            return;
        }

        if (!HeroSelectionTool.IsWishSlotUnlocked(bindPlayer, slot))
        {
            int unlockLevel = GameConst.WishUnlockLevels[slot];
            SystemTip.Show($"达到{unlockLevel}级解锁许愿（当前{bindPlayer.level}级）");
            return;
        }

        if (HeroSelectionTool.GetWishHeroId(bindPlayer, slot) != 0)
        {
            // 已选择的许愿：按住图标查看英雄提示，点击不再响应
            return;
        }

        PanelManager.Instance.ShowWish(slot, bindPlayer.pid, RefreshWishButtons);
    }

    // 刷新3个许愿按钮：已选择显示对应英雄头像；已解锁未选择显示原色许愿图标；未解锁显示灰色许愿图标
    private void RefreshWishButtons()
    {
        if (loveBtn == null || bindPlayer == null)
            return;

        for (int i = 0; i < loveBtn.Length; i++)
        {
            if (loveBtn[i] == null)
                continue;

            Image img = loveBtn[i].GetComponent<Image>();
            if (img == null)
                continue;

            int heroId = HeroSelectionTool.GetWishHeroId(bindPlayer, i);
            if (heroId != 0 && HeroConfig.HasConfig(heroId))
            {
                img.sprite = Resources.Load<Sprite>("Textures/Skins/" + HeroConfig.GetConfig(heroId).Icon);
                img.color = Color.white;
            }
            else if (HeroSelectionTool.IsWishSlotUnlocked(bindPlayer, i))
            {
                // 已解锁且尚未选择：原色图标，可点击
                img.sprite = LoadLoveBtnSprite(WishSlotIconPath);
                img.color = Color.white;
            }
            else
            {
                // 未解锁：显示黑白化图标，不可点击
                img.sprite = LoadLoveBtnSprite(WishSlotGrayIconPath);
                img.color = Color.white;
            }
        }
    }

    private Sprite LoadLoveBtnSprite(string path)
    {
        var sprite = Resources.Load<Sprite>(path);
        if (sprite == null)
            GameLog.Error("BagControl 加载许愿按钮图标失败: " + path);
        return sprite;
    }

    // 调试：重置当前玩家所有许愿和占卜（仅 Debug 构建可用）
    private void OnResetWishAndDiv()
    {
        if (bindPlayer == null)
        {
            GameLog.Warn("BagControl.OnResetWishAndDiv: 未绑定玩家，忽略重置");
            return;
        }
        HeroSelectionTool.ResetWishes(bindPlayer);
        DivinationManager.ResetDivinations(bindPlayer);
        GameManager.Instance.SaveToFile();
        GameLog.Info($"调试重置：玩家{bindPlayer.pid} 所有许愿和占卜已清空");
        RefreshWishButtons();
        RefreshDivButtons();
        SystemTip.Show("已重置所有许愿和占卜");
    }

    // 初始化占卜按钮：注册点击
    private void InitDivButtons()
    {
        if (divBtn == null)
            return;

        for (int i = 0; i < divBtn.Length; i++)
        {
            if (divBtn[i] == null)
                continue;

            int slot = i;
            divBtn[i].onClick.AddListener(() =>
            {
                GameManager.Instance.PlaySound("Sounds/click");
                OnDivBtnClick(slot);
            });
        }
    }

    // 点击占卜按钮：未解锁给出解锁提示；已选择且条件奖励可领取时点击领取；未选择打开 3 选 1 占卜面板
    private void OnDivBtnClick(int slot)
    {
        if (slot < 0 || slot >= GameConst.DivinationSlotCount)
        {
            GameLog.Warn($"BagControl.OnDivBtnClick: 占卜槽位{slot}超出配置范围，忽略");
            return;
        }
        if (bindPlayer == null)
        {
            GameLog.Warn("BagControl.OnDivBtnClick: 未绑定玩家，忽略占卜");
            return;
        }
        if (!DivinationManager.IsSlotUnlocked(bindPlayer, slot))
        {
            int unlockLevel = GameConst.DivinationUnlockLevels[slot];
            SystemTip.Show($"达到{unlockLevel}级解锁占卜（当前{bindPlayer.level}级）");
            return;
        }
        int chosenId = DivinationManager.GetChosenId(bindPlayer, slot);
        if (chosenId != 0)
        {
            // 已选择的占卜：条件奖励已满足时点击领取；否则按住图标查看强化符文提示，点击不响应
            var claimInfo = DivinationManager.GetSlotClaimInfo(bindPlayer, slot);
            if (claimInfo.hasPending && claimInfo.ready)
                ClaimDivReward(slot);
            return;
        }
        PanelManager.Instance.GetTooltip<BaseTooltip>()?.HideTooltip();
        PanelManager.Instance.ShowDivination(slot, bindPlayer.pid, RefreshDivButtons);
    }

    // 领取指定占卜槽位中条件已满足的奖励：即时奖励直接到账，英雄/道具类弹出结果面板确认领取
    private void ClaimDivReward(int slot)
    {
        int pid = bindPlayer.pid;
        var revealEntries = new List<GiftBoxEntry>();
        int claimed = DivinationManager.ClaimReadyClaimsForReveal(bindPlayer, slot, revealEntries);
        if (claimed <= 0)
            return;
        GameManager.Instance.SaveToFile();
        GameManager.Instance.PlaySound("Sounds/equip");
        UpdateView();
        UpdateExpView();
        RefreshDivButtons();
        if (revealEntries.Count > 0)
        {
            int chosenId = DivinationManager.GetChosenId(bindPlayer, slot);
            string title = chosenId != 0 && DivinationConfig.HasConfig(chosenId) ? DivinationConfig.GetConfig(chosenId).Name : "占卜";
            PanelManager.Instance.ShowDivinationReveal(pid, title, "确认领取以下奖励", revealEntries, () =>
            {
                var p = GameManager.Instance.GetPlayer(pid);
                DivinationManager.GrantRevealEntries(p, revealEntries);
            });
        }
        else
        {
            SystemTip.Show("已领取占卜奖励");
        }
    }

    // 刷新3个占卜按钮：已选择显示对应强化符文图标（条件未满足染红+提示）；已解锁未选择显示原色占卜图标；未解锁显示灰色占卜图标
    private void RefreshDivButtons()
    {
        if (divBtn == null || bindPlayer == null)
            return;

        lastDivRefreshKey = ComputeDivRefreshKey();
        for (int i = 0; i < divBtn.Length; i++)
        {
            if (divBtn[i] == null)
                continue;

            Image img = divBtn[i].GetComponent<Image>();
            if (img == null)
                continue;

            Color tint = Color.white;
            string spritePath = DivSlotIconPath;
            int chosenId = DivinationManager.GetChosenId(bindPlayer, i);
            string hint = "";
            Color hintColor = Color.white;
            if (chosenId != 0 && DivinationConfig.HasConfig(chosenId))
            {
                var cfg = DivinationConfig.GetConfig(chosenId);
                spritePath = "Textures/Divination/" + cfg.Icon;
                tint = SysColor.Divination.GetQualityTint(cfg.Quality);
                // 条件奖励（等级到达/回合延迟）：未满足图标染红并提示剩余条件，满足后提示可领取
                var claimInfo = DivinationManager.GetSlotClaimInfo(bindPlayer, i);
                if (claimInfo.hasPending)
                {
                    hint = claimInfo.hint;
                    if (claimInfo.ready)
                    {
                        hintColor = SysColor.Divination.ClaimReadyHint;
                    }
                    else
                    {
                        tint = SysColor.Divination.PendingRed;
                        hintColor = SysColor.Divination.PendingRed;
                    }
                }
            }
            else if (!DivinationManager.IsSlotUnlocked(bindPlayer, i))
            {
                // 未解锁：显示黑白化图标，不可点击
                spritePath = DivSlotGrayIconPath;
            }

            img.sprite = LoadDivBtnSprite(spritePath);
            img.color = tint;
            if (divHintText != null && i < divHintText.Length && divHintText[i] != null)
            {
                divHintText[i].text = hint;
                divHintText[i].color = hintColor;
                divHintText[i].gameObject.SetActive(hint.Length > 0);
            }
        }
    }

    // 占卜槽位刷新签名：等级、回合、已选占卜与待领取数量任一变化即需刷新图标
    private int ComputeDivRefreshKey()
    {
        if (bindPlayer == null)
            return 0;
        int key = bindPlayer.level * 397 ^ (GameManager.Instance != null ? GameManager.Instance.year : 0);
        for (int i = 0; i < GameConst.DivinationSlotCount; i++)
            key = key * 31 + DivinationManager.GetChosenId(bindPlayer, i);
        key = key * 31 + DivinationManager.GetPendingClaimCount(bindPlayer);
        return key;
    }

    // 按住已选择的许愿/占卜图标显示提示（松开隐藏）：许愿显示英雄 Tooltip，占卜显示强化符文 Tooltip
    private void UpdateSlotTooltipHold()
    {
        if (bindPlayer == null)
            return;

        if (slotTooltipShowing && Input.GetMouseButtonUp(0))
        {
            slotTooltipShowing = false;
            PanelManager.Instance.GetTooltip<BaseTooltip>()?.HideTooltip();
        }

        if (!Input.GetMouseButtonDown(0))
            return;

        if (TryShowWishTooltipAtPointer() || TryShowDivTooltipAtPointer())
            slotTooltipShowing = true;
    }

    private bool TryShowWishTooltipAtPointer()
    {
        if (loveBtn == null)
            return false;
        for (int i = 0; i < loveBtn.Length; i++)
        {
            if (!IsPointerOver(loveBtn[i]))
                continue;
            int heroId = HeroSelectionTool.GetWishHeroId(bindPlayer, i);
            if (heroId == 0 || !HeroConfig.HasConfig(heroId))
                return false;
            var heroCfg = HeroConfig.GetConfig(heroId);
            var friendInfo = ConfigManager.GetHeroFriendInfo(heroId);
            PanelManager.Instance.GetTooltip<TooltipHero>()?.ShowTooltip(ConfigManager.GetHeroSkillConfigs(heroCfg, bindPlayer), friendInfo, heroId, bindPlayer);
            return true;
        }
        return false;
    }

    private bool TryShowDivTooltipAtPointer()
    {
        if (divBtn == null)
            return false;
        for (int i = 0; i < divBtn.Length; i++)
        {
            if (!IsPointerOver(divBtn[i]))
                continue;
            int chosenId = DivinationManager.GetChosenId(bindPlayer, i);
            if (chosenId == 0 || !DivinationConfig.HasConfig(chosenId))
                return false;
            var tip = PanelManager.Instance.GetTooltip<TooltipDivination>();
            if (tip == null)
            {
                GameLog.Warn("BagControl.TryShowDivTooltipAtPointer: 占卜提示创建失败");
                return false;
            }
            tip.ShowTooltip(chosenId);
            return true;
        }
        return false;
    }

    private static bool IsPointerOver(Button btn)
    {
        if (btn == null || !btn.gameObject.activeInHierarchy)
            return false;
        var rt = btn.transform as RectTransform;
        if (rt == null)
            return false;
        return RectTransformUtility.RectangleContainsScreenPoint(rt, Input.mousePosition, WorldManager.Instance.uiCamera);
    }

    private Sprite LoadDivBtnSprite(string path)
    {
        var sprite = Resources.Load<Sprite>(path);
        if (sprite == null)
            GameLog.Error("BagControl 加载占卜按钮图标失败: " + path);
        return sprite;
    }

    // 切换背包页签：英雄 / 战略 / 世界，三个分支各管自己的显示内容
    private void SwitchBagTab(BagTab tab)
    {
        if (tab == BagTab.Hero)
        {
            // ---------------- 英雄页签 ----------------
            if (bagHeroRegion != null)
                bagHeroRegion.SetActive(true);
            if (bagSoldierRegion != null)
                bagSoldierRegion.SetActive(false);
            if (bagItemRegion != null)
                bagItemRegion.SetActive(true);
            if (worldPanel != null && worldPanel.activeSelf && worldTab != null)
                worldTab.OnHide();
            if (worldPanel != null)
                worldPanel.SetActive(false);
            SetSharedBagUiActive(true);
            SetFieldChromeActive(true);
            RefreshAiSwitchState();
            // bagInfo（英雄列表）只在英雄页签显示
            if (bagInfo != null)
                bagInfo.gameObject.SetActive(bindPlayer == null || !bindPlayer.isAI);
        }
        else if (tab == BagTab.Strategy)
        {
            // ---------------- 战略页签 ----------------
            if (bagHeroRegion != null)
                bagHeroRegion.SetActive(false);
            if (bagSoldierRegion != null)
                bagSoldierRegion.SetActive(true);
            if (bagItemRegion != null)
                bagItemRegion.SetActive(true);
            if (worldPanel != null && worldPanel.activeSelf && worldTab != null)
                worldTab.OnHide();
            if (worldPanel != null)
                worldPanel.SetActive(false);
            SetSharedBagUiActive(true);
            SetFieldChromeActive(false);
            if (bagInfo != null)
                bagInfo.gameObject.SetActive(false);
            // 科技树从世界页签返回后，士兵面板可能已有新加成，切页时刷新
            if (bindPlayer != null)
                UpdateSodView();
        }
        else
        {
            // ---------------- 世界页签 ----------------
            if (bagHeroRegion != null)
                bagHeroRegion.SetActive(false);
            if (bagSoldierRegion != null)
                bagSoldierRegion.SetActive(false);
            if (bagItemRegion != null)
                bagItemRegion.SetActive(false);
            SetSharedBagUiActive(false);
            SetFieldChromeActive(false);
            if (bagInfo != null)
                bagInfo.gameObject.SetActive(false);
            if (worldPanel != null)
            {
                worldPanel.SetActive(true);
                if (worldTab != null)
                    worldTab.OnShow(bindPlayer);
            }
        }

        currentTab = tab;
        // 选中的页签用金色高亮，未选中的置灰
        SetTabButtonColor(bagHeroBtn, tab == BagTab.Hero);
        SetTabButtonColor(bagSoldierBtn, tab == BagTab.Strategy);
        SetTabButtonColor(worldBtn, tab == BagTab.World);
    }

    // 星图/答题关闭后刷新世界页签数据
    public void RefreshWorldTab()
    {
        if (worldPanel != null && worldPanel.activeSelf && worldTab != null)
            worldTab.OnShow(bindPlayer);
    }

    // 布阵图 + 自动布阵 + AI 切换：仅英雄页签可见，世界/战略页签统一隐藏
    private void SetFieldChromeActive(bool active)
    {
        if (fieldRegion != null)
            fieldRegion.SetActive(active);
        if (fieldAutoBtn != null)
            fieldAutoBtn.gameObject.SetActive(active && bindPlayer != null && !bindPlayer.isAI);
        if (aiSwitchBtn != null)
            aiSwitchBtn.gameObject.SetActive(active && bindPlayer != null && bindPlayer.isHumanSeat);
    }

    // 世界页签下隐藏英雄/士兵共用的经验、信息、许愿等 UI
    private void SetSharedBagUiActive(bool active)
    {
        if (buyExpBtn != null)
            buyExpBtn.gameObject.SetActive(active);
        if (sodLvupBtn != null)
            sodLvupBtn.gameObject.SetActive(active);
    }

    private void SetTabButtonColor(Button button, bool selected)
    {
        if (button == null)
            return;
        Image img = (button.targetGraphic != null ? button.targetGraphic : button.GetComponent<Image>()) as Image;
        if (img != null)
            img.color = selected ? SysColor.UI.CheckBtnSelected : SysColor.UI.TabUnselected;
    }

    public void SendSignal(string name, string parm1, int parm2)
    {
        if(name == "SelectPlayer")
            Bind(GameManager.Instance.GetPlayer(parm2));
    }

    // 刷新经验文本、经验条宽度、玩家名+等级文本
    private void UpdateExpView()
    {
        var expNext = bindPlayer.GetExpToNext();
        if (bindPlayer.level >= GameConst.PlayerMaxLevel)
        {
            expText.text = "满级";
            expBar.rectTransform.sizeDelta = new Vector2(250, expBar.rectTransform.sizeDelta.y);
        }
        else
        {
            expText.text = bindPlayer.exp + "/" + expNext;
            var rate = expNext > 0 ? (float)bindPlayer.exp / expNext : 0f;
            expBar.rectTransform.sizeDelta = new Vector2(250 * rate, expBar.rectTransform.sizeDelta.y);
        }
        var heroOnField = bindPlayer.battleCards.Count(c => c > 0 && ConfigManager.IsHeroCard(c));
        infoText.text = bindPlayer.playerConfig.Name + " Lv." + bindPlayer.level + " 上阵" + heroOnField + "/" + bindPlayer.GetSlotCount() + "英雄";
    }

    // 刷新士兵等级显示：等级 / 最大等级，以及步兵/弓兵两张属性卡
    private void UpdateSodView()
    {
        var meleeCfg = SoldierConfig.GetConfig(500001);
        var rangedCfg = SoldierConfig.GetConfig(500002);
        sodInfoText.text = string.Format("等级 {0} / {1}", bindPlayer.soldierLevel, GameConst.SoldierMaxLevel);

        // 步兵/弓兵两张卡：基础属性 + 已点亮的科技天赋加成（加成用淡紫色“+N”显示）
        var pct = StudentManager.GetSoldierTalentPercents(bindPlayer);
        UpdateSodStatTexts(meleeCfg, pct, sod1AttackText, sod1ArmorText, sod1MagicRText, sod1HpText);
        UpdateSodStatTexts(rangedCfg, pct, sod2AttackText, sod2ArmorText, sod2MagicRText, sod2HpText);
    }

    // 单个士兵卡的四维属性文本：攻击 / 护甲 / 魔抗 / 生命
    private void UpdateSodStatTexts(SoldierConfig cfg, StudentManager.TalentPercents pct,
        TMP_Text atkText, TMP_Text armorText, TMP_Text magicRText, TMP_Text hpText)
    {
        if (cfg == null)
        {
            GameLog.Error("BagControl.UpdateSodStatTexts: 士兵配置为空");
            return;
        }

        // 基础值口径与战斗一致：攻击/生命含士兵等级成长，生命再含已装备道具 soldierHp 加成
        int atkBase = cfg.Atk + bindPlayer.GetSoldierAtkAdd(cfg);
        int hpBase = cfg.Hp + bindPlayer.GetEquippedSoldierHpAdd() + bindPlayer.GetSoldierHpAdd(cfg);

        SetSodStatText(atkText, atkBase, StudentManager.GetTechBonusAdd(cfg.Atk, pct.Atk));
        SetSodStatText(armorText, cfg.Armor, StudentManager.GetTechBonusAdd(cfg.Armor, pct.Armor));
        SetSodStatText(magicRText, cfg.MagicRes, StudentManager.GetTechBonusAdd(cfg.MagicRes, pct.MagicRes));
        SetSodStatText(hpText, hpBase, StudentManager.GetTechBonusAdd(cfg.Hp, pct.Hp));
    }

    // 有科技加成时显示“基础值+加成”（加成淡紫色），无加成只显示基础值
    private void SetSodStatText(TMP_Text text, int baseValue, int techAdd)
    {
        if (text == null)
            return;
        text.text = techAdd > 0
            ? baseValue + SysColor.ColorText("+" + techAdd, SysColor.Tech.BonusText)
            : baseValue.ToString();
    }

    // 士兵升级特效：在步兵/弓兵两张卡上分别播放
    private void PlaySoldierLevelUpFx()
    {
        PlaySoldierLevelUpFx(FindSoldierImage(sod1AttackText), "步兵");
        PlaySoldierLevelUpFx(FindSoldierImage(sod2AttackText), "弓兵");
    }

    private void PlaySoldierLevelUpFx(RectTransform icon, string tag)
    {
        if (icon == null)
        {
            GameLog.Warn($"BagControl.PlaySoldierLevelUpFx: 未找到{tag}卡节点，跳过特效");
            return;
        }

        var prefab = Resources.Load<GameObject>(SoldierLevelFxPath);
        if (prefab == null)
        {
            GameLog.Error("BagControl.PlaySoldierLevelUpFx: 特效加载失败 " + SoldierLevelFxPath);
            return;
        }

        var fx = Instantiate(prefab, icon);
        // 按卡面宽度缩放；略微向相机方向偏移，保证粒子盖在 UI 之上
        float scale = icon.rect.width / SoldierLevelFxAuthorSize;
        fx.transform.localPosition = new Vector3(0f, 0f, -1f);
        fx.transform.localRotation = Quaternion.identity;
        fx.transform.localScale = Vector3.one * scale;

        // UI 相机只渲染 UI 层，特效预制体默认在 Default 层，需整体改到 UI 层才可见
        int uiLayer = LayerMask.NameToLayer("UI");
        if (uiLayer >= 0)
        {
            foreach (var t in fx.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = uiLayer;
        }

        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
        {
            ps.scalingMode = ParticleSystemScalingMode.Hierarchy;
            ps.Play();
        }
        // 提高排序，确保粒子盖在背包 UI 之上
        foreach (var renderer in fx.GetComponentsInChildren<ParticleSystemRenderer>(true))
            renderer.sortingOrder = 100;

        Destroy(fx, SoldierLevelFxDuration);
    }

    // 属性文本挂在 ImageSod1/ImageSod2 下，向上回溯找到士兵卡根节点
    private RectTransform FindSoldierImage(TMP_Text text)
    {
        if (text == null)
            return null;
        Transform t = text.transform;
        while (t != null)
        {
            if (t.name.StartsWith("ImageSod"))
                return t as RectTransform;
            t = t.parent;
        }
        return null;
    }

    public void UpdateView()
    {
        int index = 0;

        // 装备中的装备不在背包显示：持有数减去已装备数，没有多余副本则不显示（等级仍按持有总数计算）
        var itemCards = bindPlayer.items
            .Select(x => x.ItemId)
            .Distinct()
            .Select(id => new { Key = id, Owned = bindPlayer.GetItemCount(id), Value = bindPlayer.GetItemFreeCount(id) })
            .Where(x => x.Value > 0)
            .ToList();
        var heroCards = bindPlayer.cards.Where(x => ConfigManager.IsHeroCard(x.Key)).ToList();

        // Destroy all child objects in hero region
        foreach(Transform child in bagHeroRegion.transform)
            GameObject.Destroy(child.gameObject);
        // Destroy all child objects in item region
        foreach(Transform child in bagItemRegion.transform)
            GameObject.Destroy(child.gameObject);
        cellCache.Clear();

        foreach (var item in heroCards)
        {
            // 修改原代码，将新创建的 cell 加入缓存
            GameObject heroCell = Instantiate(Resources.Load<GameObject>("Prefabs/UIs/Cells/BagCellHero"), bagHeroRegion.transform);
            cellCache.Add(heroCell);
            int xOff = index % 5;
            int yOff = index / 5;

            heroCell.transform.localPosition = new Vector3(100 + 164 * xOff, -110 - 203 * yOff, 0);

            BagCell bagCell = heroCell.GetComponent<BagCell>();
            bagCell.bagControl = this;
            bagCell.cardId = item.Key;
            bagCell.count = item.Value;
            bagCell.level = HeroSelectionTool.GetCardLevel(item.Value, true);
            bagCell.UpdateHeroInfo();

            index++;
        }
        index = 0;
        foreach (var itemCell in itemCards)
        {
            int available = itemCell.Value;
            // 物品实例每件一格显示（堆叠上限列已删除，不再合并堆叠）
            for (int n = 0; n < available; n++)
            {
                // 修改原代码，将新创建的 cell 加入缓存
                GameObject cell = Instantiate(Resources.Load<GameObject>("Prefabs/UIs/Cells/BagCellItem"), bagItemRegion.transform);
                cellCache.Add(cell);
                int xOff = index % 13;
                int yOff = index / 13;
                cell.transform.localPosition = new Vector3(70 + 104 * xOff, -61 - 104 * yOff, 0);

                BagCell bagCell = cell.GetComponent<BagCell>();
                bagCell.bagControl = this;
                bagCell.cardId = itemCell.Key;
                bagCell.level = HeroSelectionTool.GetCardLevel(itemCell.Owned, false);
                bagCell.count = 1;
                bagCell.UpdateItemInfo();
                index++;
            }
        }
    }

    public void UpdateEquips()
    {
        foreach (Transform child in bagHeroRegion.transform)
        {
            var bagCell = child.GetComponent<BagCell>();
            bagCell.UpdateHeroInfo();
        }
        foreach (Transform child in bagItemRegion.transform)
        {
            var bagCell = child.GetComponent<BagCell>();
            bagCell.UpdateItemInfo();
        }
    }

    private List<GameObject> connectionLines = new List<GameObject>();
    
    public void UpdateFieldView()
    {
        // 清除之前的连接线
        ClearConnectionLines();
        
        // 背包的羁绊列表默认停在"羁绊"模式，并随阵容调整实时刷新（上阵变化后调用方统一走 UpdateFieldView）
        RefreshMySelect();
        
        // 更新所有fieldUnit的信息
        foreach (Transform child in fieldRegion.transform)
        {
            var fieldUnit = child.GetComponent<BagFieldUnitControl>();
            if(fieldUnit != null)
                fieldUnit.SetInfo(fieldUnit.posId, bindPlayer.battleCards.Length > fieldUnit.posId ? bindPlayer.battleCards[fieldUnit.posId] : 0);
        }
        
        // 获取所有有英雄的fieldUnit
        BagFieldUnitControl[] heroUnits = new BagFieldUnitControl[bindPlayer.battleCards.Length];
        foreach (Transform child in fieldRegion.transform)
        {
            var fieldUnit = child.GetComponent<BagFieldUnitControl>();
            if(fieldUnit != null)
                heroUnits[fieldUnit.posId] = fieldUnit;
        }

        // 遍历任意两个节点，检查是否是好友关系
        for (int i = 0; i < heroUnits.Length; i++)
        {
            for (int j = i + 1; j < heroUnits.Length; j++)
            {
                if(heroUnits[i] == null || heroUnits[j] == null)
                    continue;

                int heroId1 = heroUnits[i].myHeroId;
                int heroId2 = heroUnits[j].myHeroId;

                if(heroId1 == 0 || heroId2 == 0 || !ConfigManager.IsHeroCard(heroId1) || !ConfigManager.IsHeroCard(heroId2))
                    continue;
                
                // 检查好友关系：真实所属组 + 装备的代友道具指代组，两组有交集即拉线
                var relIds1 = FriendLineManager.CollectFriendRelationIds(bindPlayer, heroId1);
                var relIds2 = FriendLineManager.CollectFriendRelationIds(bindPlayer, heroId2);
                HeroFriendConfig sharedRel = null;
                foreach (var relId in relIds1)
                {
                    if (!relIds2.Contains(relId))
                        continue;
                    var relCfg = HeroFriendConfig.GetConfig(relId);
                    if (relCfg != null)
                    {
                        sharedRel = relCfg;
                        break;
                    }
                }
                if (sharedRel != null)
                {
                    // 线颜色取该关系行配置的 LineColor（未配置默认暗灰），与战场 FriendLineManager 一致
                    var lineColor = SysColor.FriendLine.DefaultLine;
                    if (!string.IsNullOrEmpty(sharedRel.LineColor))
                        ColorUtility.TryParseHtmlString(sharedRel.LineColor, out lineColor);
                    // 创建连接线
                    CreateConnectionLine(heroUnits[i].transform, heroUnits[j].transform, lineColor, Vector2.zero);
                }
            }
        }
    }
    
    // 创建连接线
    private void CreateConnectionLine(Transform startTransform, Transform endTransform, Color color, Vector2 offset, Sprite sprite = null)
    {
        // 创建一个新的GameObject作为连接线
        GameObject lineObject = new GameObject("ConnectionLine");
        lineObject.transform.SetParent(fieldRegion.transform, false);
        
        // 添加Image组件
        Image lineImage = lineObject.AddComponent<Image>();
        lineImage.color = color; // 设置为半透明的蓝色
        
        // 获取两个点的RectTransform
        RectTransform startRect = startTransform.GetComponent<RectTransform>();
        RectTransform endRect = endTransform.GetComponent<RectTransform>();
        
        // 获取两个点在父容器中的锚点位置（使用anchoredPosition而不是position，更适合UI元素）
        Vector2 startPos = startRect.anchoredPosition;
        Vector2 endPos = endRect.anchoredPosition;
        
        // 计算线段的中点、长度和角度
        Vector2 midPoint = (startPos + endPos) / 2;
        float distance = Vector2.Distance(startPos, endPos);
        float angle = Mathf.Atan2(endPos.y - startPos.y, endPos.x - startPos.x) * Mathf.Rad2Deg;
        
        // 设置线条的位置、大小和旋转
        RectTransform rectTransform = lineObject.GetComponent<RectTransform>();
        rectTransform.anchoredPosition = midPoint + new Vector2(-250, 250) + offset;
        rectTransform.sizeDelta = new Vector2(distance, 10f); // 线条宽度为20
        rectTransform.rotation = Quaternion.Euler(0, 0, angle);

        // 如果提供了sprite，则在线条中间位置创建一个image
        if (sprite != null)
        {
            GameObject spriteObject = new GameObject("LineSprite");
            spriteObject.transform.SetParent(fieldRegion.transform, false);
            
            Image spriteImage = spriteObject.AddComponent<Image>();
            spriteImage.sprite = sprite;
            spriteImage.color = Color.white;
            
            RectTransform spriteRectTransform = spriteObject.GetComponent<RectTransform>();
            spriteRectTransform.anchoredPosition = midPoint + new Vector2(-250, 250) + offset;
            spriteRectTransform.sizeDelta = new Vector2(45, 45); // 设置精灵大小
            
            // 将精灵放在线条上方
            spriteObject.transform.SetSiblingIndex(lineObject.transform.GetSiblingIndex() + 1);
            
            // 保存精灵引用，以便后续清除
            connectionLines.Add(spriteObject);
        }

        // 将线条放在所有UI元素的底层
        lineObject.transform.SetSiblingIndex(0);
        
        // 保存线条引用，以便后续清除
        connectionLines.Add(lineObject);
    }
    
    // 刷新羁绊列表：按 MySelect 当前模式（英雄/羁绊）重算，默认模式在 OnShow 中设为羁绊
    private void RefreshMySelect()
    {
        if (mySelect == null || bindPlayer == null)
            return;
        mySelect.UpdateCards(bindPlayer);
    }

    // 清除所有连接线
    private void ClearConnectionLines()
    {
        foreach (GameObject line in connectionLines)
        {
            if (line != null)
            {
                Destroy(line);
            }
        }
        connectionLines.Clear();
    }

    // 将物品装备到英雄的方法，供拖拽功能使用
    public void EquipItemToHero(int itemCardId, int heroCardId)
    {
        if(itemCardId == 0 || heroCardId == 0)
            return;

        var p1 = GameManager.Instance.GetPlayer(bindPlayer.pid);
        var itemCfg = ItemConfig.GetConfig(itemCardId);

        // 礼盒道具：不能装备到英雄，转为打开礼盒面板
        if (GiftBoxManager.IsGiftBoxEffect(itemCfg.Effect))
        {
            OpenGiftBoxPanel(itemCardId);
            return;
        }

        // 改铸锤（西洋镜）：拖到英雄卡上使用，把该英雄的所有装备随机改铸，不参与装备/消耗逻辑
        if (itemCfg.Effect == "tpreroll")
        {
            RerollHeroEquips(heroCardId);
            return;
        }

        // 分解符只能在合成区使用，拖到英雄身上无效
        if (itemCfg.Effect == "tpsplit")
        {
            SystemTip.Show($"道具{itemCfg.Name}需拖到合成区使用");
            return;
        }

        // 使用限制：目标英雄需属于该技能的好友羁绊组（如万民书限定「仁」）；经验消耗品在英雄满级时不可使用
        if (!p1.CanUseItemToHero(heroCardId, itemCardId))
        {
            if (itemCfg.Effect == "tpexp" || itemCfg.Effect == "tpexp2")
            {
                bool maxLevel = p1.cards.TryGetValue(heroCardId, out int exp) && HeroSelectionTool.IsHeroCardMaxLevel(exp);
                if (maxLevel)
                    SystemTip.Show($"英雄已满级，无法使用道具{itemCfg.Name}");
                else if (itemCfg.Effect == "tpexp2")
                    SystemTip.Show($"道具{itemCfg.Name}仅可对品质{GameConst.ExpItemHighMinHeroQuality}~{GameConst.ExpItemHighMaxHeroQuality}的英雄使用");
                else
                    SystemTip.Show($"道具{itemCfg.Name}仅可对品质1~{GameConst.ExpItemMaxHeroQuality}的英雄使用");
            }
            else
                SystemTip.Show($"只能对拥有{itemCfg.LimitSkillSname}羁绊的英雄使用");
            return;
        }

        // 代友道具：英雄已属于该羁绊组不可装备；同一英雄每种代友道具只能装备1件
        if (itemCfg.Effect == CombatConst.FriendProxyItemEffect)
        {
            if (ConfigManager.HeroHasFriendSkill(heroCardId, itemCfg.RefSkillSname))
            {
                SystemTip.Show($"该英雄已拥有此羁绊，无法装备道具{itemCfg.Name}");
                return;
            }
            if (p1.GetItemIdsOnHero(heroCardId).Contains(itemCardId))
            {
                SystemTip.Show("同一英雄只能装备一件该代友道具");
                return;
            }
        }

        if(itemCfg.RemoveWhenUse)
        {
            if (!p1.UseItemToHero(heroCardId, itemCardId))
                return;

            // 使用消耗场景：播放道具配置的使用音效
            PlayItemUseSound(itemCfg);

            // 消耗品使用后消失：整体刷新背包（经验消耗品会改变英雄卡等级显示）
            RemoveCell(itemCardId);
            UpdateView();
            UpdateFieldView();
        }
        else
        {
            // 装备到空槽：没有空槽或没有多余副本时失败
            if (!p1.Equip(heroCardId, itemCardId))
            {
                SystemTip.Show(p1.GetEquippedCount(itemCardId) >= p1.GetItemCount(itemCardId)
                    ? "没有多余副本可装备" : "装备槽已满，无法装备");
                return;
            }

            GameManager.Instance.PlaySound("Sounds/equip");

            UpdateView(); // 装备后背包不再显示该装备，需整体刷新（内部会重建格子）
            UpdateFieldView(); // 代友道具会影响羁绊连线与左侧羁绊人数，需同步刷新阵型区
        }
    }

    // 播放道具的使用音效：UseSound 为 Resources/Sounds 下的文件名（如 metalhit），空则不播放
    private void PlayItemUseSound(ItemConfig itemCfg)
    {
        if (itemCfg == null || string.IsNullOrEmpty(itemCfg.UseSound))
            return;
        GameManager.Instance.PlaySound("Sounds/" + itemCfg.UseSound);
    }

    // 卸装区：拖英雄过来脱下其所有装备进背包
    public void UnwearHeroEquips(int heroCardId)
    {
        if (heroCardId == 0 || !ConfigManager.IsHeroCard(heroCardId))
            return;

        var p1 = GameManager.Instance.GetPlayer(bindPlayer.pid);
        var equipIds = p1.GetItemIdsOnHero(heroCardId);
        if (equipIds.Count == 0)
        {
            SystemTip.Show("该英雄没有装备");
            return;
        }

        p1.UnwearAllEquips(heroCardId);
        GameManager.Instance.PlaySound("Sounds/equip");

        // 装备图标从英雄卡装备槽飞向物品区，落地后再刷新背包（卸下的装备此时才出现在物品区）
        PlayEquipsFlyToBag(heroCardId, equipIds, () => UpdateView());
    }

    // 卖出区：拖道具过来 → 右侧滑出道具操作面板，卖出/分解在面板内执行（改铸锤改为直接拖到英雄卡上使用）
    public void OpenItemPanel(int itemCardId)
    {
        if (itemCardId == 0 || !ItemConfig.HasConfig(itemCardId) || ConfigManager.IsHeroCard(itemCardId))
        {
            SystemTip.Show("该道具无法打开操作面板");
            return;
        }

        SideItemControl.SetContext(this, itemCardId);
        PanelManager.Instance.ShowSideBar("SideItemControl");
    }

    // 合成按钮的显示条件：该道具是任意一条合成配方的材料（材料是否足够由配方面板里置灰提示）
    public bool CanComposeItem(int itemCardId)
    {
        if (bindPlayer == null || itemCardId == 0 || !ItemConfig.HasConfig(itemCardId) || ConfigManager.IsHeroCard(itemCardId))
            return false;

        foreach (var rcp in ItemCombineConfig.ConfigList)
        {
            if (rcp.ItemA == itemCardId || rcp.ItemB == itemCardId)
                return true;
        }
        return false;
    }

    // 打开合成配方面板：列出与该道具相关的配方（材料不足的置灰），确认后由 ComposeItem 执行
    public void OpenComposeSelector(int itemCardId)
    {
        if (bindPlayer == null)
            return;

        SideComposeSelector.SetContext(bindPlayer.pid, itemCardId, ComposeItem);
        PanelManager.Instance.ShowSideBar("SideComposeSelector");
    }

    // 确认合成：先收起配方面板，再消耗材料产出结果并刷新背包
    private void ComposeItem(ItemCombineConfig recipe)
    {
        if (recipe == null)
        {
            GameLog.Error("BagControl.ComposeItem: 合成配方为空");
            return;
        }

        PanelManager.Instance.HideSideBar(() =>
        {
            var p1 = GameManager.Instance.GetPlayer(bindPlayer.pid);

            // 两件材料合并特效，播完再真正消耗材料产出结果
            PlayMergeAnim(recipe.ItemA, recipe.ItemB, recipe.ResultId, () =>
            {
                if (!p1.CombineTwoItems(recipe.ItemA, recipe.ItemB))
                {
                    SystemTip.Show("材料不足，无法合成");
                    return;
                }

                GameManager.Instance.PlaySound("Sounds/compose");
                UpdateView();
                UpdateFieldView();
            });
        });
    }

    // 卖出区：拖英雄过来 → 右侧滑出英雄操作面板，卸装与卖出都在面板内执行
    public void OpenHeroPanel(int heroCardId)
    {
        if (heroCardId == 0 || !ConfigManager.IsHeroCard(heroCardId))
        {
            SystemTip.Show("只有英雄可以打开此面板");
            return;
        }

        SideHeroControl.SetContext(bindPlayer.pid, heroCardId, UnwearHeroEquips, SellCard);
        PanelManager.Instance.ShowSideBar("SideHeroControl");
    }

    // 分解：消耗1件该装备与1个分解锤(401011)，返还合成前的两件材料（由 SideItemControl 的分解按钮调用）
    public void DecomposeItem(int itemCardId)
    {
        if (bindPlayer == null)
            return;

        var p1 = GameManager.Instance.GetPlayer(bindPlayer.pid);

        var recipe = GetCombineRecipe(itemCardId);
        if (itemCardId == 0 || !ItemConfig.HasConfig(itemCardId) || ConfigManager.IsHeroCard(itemCardId) || recipe == null)
        {
            SystemTip.Show("该道具不是可分解的合成装备");
            return;
        }
        if (p1.GetItemFreeCount(itemCardId) <= 0)
        {
            SystemTip.Show(p1.GetEquippedCount(itemCardId) > 0 ? "该装备已全部装备，需先卸下" : "背包中没有该装备");
            return;
        }
        if (p1.GetItemCount(401011) <= 0)
        {
            SystemTip.Show("缺少分解锤，无法分解");
            return;
        }
        // 一分为二特效：装备弹起后碎裂成两件材料，播完再真正消耗与返还
        PlaySplitAnim(itemCardId, recipe.ItemA, recipe.ItemB, () =>
        {
            if (!p1.DecomposeItem(itemCardId, 401011))
                return;

            GameManager.Instance.PlaySound("Sounds/compose");
            PlayItemUseSound(ItemConfig.HasConfig(401011) ? ItemConfig.GetConfig(401011) : null); // 分解锤被消耗，播放其使用音效
            UpdateView();
            UpdateFieldView();
        });
    }

    // 是否可分解：该道具是合成装备、背包有多余副本、且持有分解锤(401011)
    public bool CanDecomposeItem(int itemCardId)
    {
        if (bindPlayer == null || itemCardId == 0 || !ItemConfig.HasConfig(itemCardId) || ConfigManager.IsHeroCard(itemCardId))
            return false;
        if (GetCombineRecipe(itemCardId) == null)
            return false;

        var p1 = GameManager.Instance.GetPlayer(bindPlayer.pid);
        return p1.GetItemFreeCount(itemCardId) > 0 && p1.GetItemCount(401011) > 0;
    }

    // 查找以该道具为结果的合成配方（即是否为合成装备、可分解）
    private ItemCombineConfig GetCombineRecipe(int itemId)
    {
        foreach (var rcp in ItemCombineConfig.ConfigList)
        {
            if (rcp.ResultId == itemId)
                return rcp;
        }
        return null;
    }

    // 改铸：把改铸锤（西洋镜 401009）拖到英雄卡上使用，消耗1个改铸锤，该英雄身上所有装备随机改铸为同系列的另一件
    public void RerollHeroEquips(int heroCardId)
    {
        if (bindPlayer == null)
            return;

        var p1 = GameManager.Instance.GetPlayer(bindPlayer.pid);
        var equipIds = p1.GetItemIdsOnHero(heroCardId);
        if (equipIds.Count == 0)
        {
            SystemTip.Show("该英雄没有装备");
            return;
        }
        if (p1.GetItemCount(401009) <= 0)
        {
            SystemTip.Show("缺少改铸锤，无法改铸");
            return;
        }

        // 逐件生成改铸结果：同 Id 段内随机另一件装备；没有候选的装备保持原样
        var newIds = new List<int>();
        int changedCount = 0;
        foreach (int itemId in equipIds)
        {
            int seg = itemId / 1000;
            var candidates = (seg == 400 || seg == 402 || seg == 403) ? p1.GetRerollCandidates(itemId) : null;
            if (candidates == null || candidates.Count == 0)
            {
                newIds.Add(itemId);
                continue;
            }
            newIds.Add(candidates[SysRandom.Range(0, candidates.Count)]);
            changedCount++;
        }
        if (changedCount == 0)
        {
            SystemTip.Show("该英雄的装备无法改铸");
            return;
        }

        // 先结算数据（消耗改铸锤并替换装备），再播动画：动画期间隐藏英雄卡上的旧装备图标，结束后统一刷新
        if (!p1.RerollHeroEquips(heroCardId, 401009, newIds))
            return;

        PlayItemUseSound(ItemConfig.HasConfig(401009) ? ItemConfig.GetConfig(401009) : null); // 改铸锤被消耗，播放其使用音效

        // 装备图标从卡上飞出 → 换成改铸结果 → 以不同速度飞回各自槽位
        PlayHeroEquipRerollAnim(heroCardId, equipIds, newIds, () =>
        {
            UpdateView();
            UpdateFieldView();
        });
    }

    // 改铸动画：每件装备从英雄卡槽位向外飞出并放大，飞出后换成改铸结果图标，再以不同速度飞回原槽位
    private void PlayHeroEquipRerollAnim(int heroCardId, List<int> oldIds, List<int> newIds, System.Action onComplete)
    {
        BagCell heroCell = FindHeroCell(heroCardId);
        if (heroCell == null || heroCell.equipImages == null || bagHeroRegion == null
            || oldIds == null || newIds == null || oldIds.Count == 0 || oldIds.Count != newIds.Count)
        {
            GameLog.Warn($"BagControl.PlayHeroEquipRerollAnim: 英雄卡未找到或装备数据不一致，跳过动画 heroCardId={heroCardId}");
            onComplete?.Invoke();
            return;
        }

        const float iconSize = 60f;
        const float baseOutDuration = 0.3f;   // 飞出槽位的基础时长
        const float outDurationStep = 0.08f;  // 每件装备飞出的时长差（多件装备快慢不同）
        const float holdDuration = 0.1f;      // 飞出后换成结果图标的停顿
        const float baseBackDuration = 0.35f; // 飞回槽位的基础时长
        const float backDurationStep = 0.15f; // 每件装备飞回的时长差（多件装备快慢不同）
        const float startDelayStep = 0.06f;   // 多件装备依次出发的间隔
        const float flyOutRadius = 150f;      // 飞出槽位的距离

        // 临时图标容器挂在英雄区同层，动画结束整体销毁
        GameObject containerObj = new GameObject("EquipRerollAnim", typeof(RectTransform));
        RectTransform container = containerObj.GetComponent<RectTransform>();
        container.SetParent(bagHeroRegion.transform.parent, false);
        container.anchoredPosition = Vector2.zero;
        container.SetAsLastSibling();

        RectTransform heroRt = heroCell.transform as RectTransform;
        Vector2 cardCenter = ToContainerPos(container, heroRt);

        int total = 0;
        int done = 0;
        int slots = oldIds.Count;
        for (int i = 0; i < slots; i++)
        {
            RectTransform slotRt = null;
            if (i < heroCell.equipImages.Length && heroCell.equipImages[i] != null)
                slotRt = heroCell.equipImages[i].rectTransform;
            Vector2 start = slotRt != null ? ToContainerPos(container, slotRt) : cardCenter + new Vector2(-30f * i, 0f);

            // 动画期间隐藏卡上的原装备图标（含品质边框），由临时图标代替；动画结束后 UpdateView 重建卡片
            if (slotRt != null)
                heroCell.equipImages[i].enabled = false;
            if (heroCell.equipBorderImages != null && i < heroCell.equipBorderImages.Length && heroCell.equipBorderImages[i] != null)
                heroCell.equipBorderImages[i].enabled = false;

            Image icon = CreateTempItemIcon(container, oldIds[i], start, iconSize);
            if (icon == null)
                continue;
            total++;

            // 以正上方为中心扇形向外飞，避免多件装备飞出后互相重叠
            float angle = Mathf.PI * 0.5f + (i - (slots - 1) * 0.5f) * 0.6f;
            Vector2 outPos = start + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * flyOutRadius;

            float outDuration = baseOutDuration + outDurationStep * i;
            float backDuration = baseBackDuration + backDurationStep * (i % 2);
            int index = i;

            Sequence seq = DOTween.Sequence().SetUpdate(true).SetDelay(startDelayStep * i);
            seq.Append(icon.rectTransform.DOAnchorPos(outPos, outDuration).SetEase(Ease.OutQuad));
            seq.Join(icon.rectTransform.DOScale(1.2f, outDuration));
            // 飞到最高点后换成改铸结果，再稍作停顿
            seq.AppendCallback(() =>
            {
                if (ItemConfig.HasConfig(newIds[index]))
                    icon.sprite = ItemIconLoader.Load(ItemConfig.GetConfig(newIds[index]).Icon);
            });
            seq.AppendInterval(holdDuration);
            seq.Append(icon.rectTransform.DOAnchorPos(start, backDuration).SetEase(Ease.InQuad));
            seq.Join(icon.rectTransform.DOScale(1f, backDuration));
            seq.OnComplete(() =>
            {
                done++;
                if (done >= total)
                {
                    Destroy(containerObj);
                    onComplete?.Invoke();
                }
            });
        }

        if (total == 0)
        {
            Destroy(containerObj);
            onComplete?.Invoke();
        }
    }

    // 在背包英雄区查找英雄卡（找不到返回 null）
    private BagCell FindHeroCell(int heroCardId)
    {
        if (bagHeroRegion == null)
            return null;
        foreach (Transform child in bagHeroRegion.transform)
        {
            var cell = child.GetComponent<BagCell>();
            if (cell != null && cell.cardId == heroCardId)
                return cell;
        }
        return null;
    }

    // 两合一动画（合成）：两个来源道具的图标弹起来碰到一起，合并成一个结果道具图标后飞回背包
    private void PlayMergeAnim(int itemA, int itemB, int resultId, System.Action onComplete)
    {
        if (bagItemRegion == null || !ItemConfig.HasConfig(itemA) || !ItemConfig.HasConfig(itemB) || !ItemConfig.HasConfig(resultId))
        {
            GameLog.Error($"BagControl.PlayMergeAnim: 物品区未就绪或配置缺失，跳过动画 itemA={itemA}, itemB={itemB}, resultId={resultId}");
            onComplete?.Invoke();
            return;
        }

        const float iconSize = 80f;
        const float jumpDuration = 0.4f;  // 两个图标从各自格子飞到屏幕中心
        const float mergeDuration = 0.2f; // 合并出结果图标
        const float flyDuration = 0.35f;  // 结果图标飞向背包
        const float jumpPower = 90f;      // 跳跃高度
        const float touchGap = 14f;       // 两个图标"碰到一起"时的间距

        // 临时图标容器挂在物品区同层，动画结束后整体销毁
        GameObject containerObj = new GameObject("MergeAnim", typeof(RectTransform));
        RectTransform container = containerObj.GetComponent<RectTransform>();
        container.SetParent(bagItemRegion.transform.parent, false);
        container.anchoredPosition = Vector2.zero;
        container.SetAsLastSibling();

        // 结果道具的落脚点 = 背包物品区中心
        Vector2 bagPos = ToContainerPos(container, bagItemRegion.transform as RectTransform);

        Vector2 startA = GetItemStartAnchored(container, itemA, 0, bagPos - new Vector2(120f, 0f));
        Vector2 startB = GetItemStartAnchored(container, itemB, itemA == itemB ? 1 : 0, bagPos + new Vector2(120f, 0f));

        // 碰撞点 = 屏幕中心
        Vector2 meetPos = GetScreenCenterPos(container);

        Image iconA = CreateTempItemIcon(container, itemA, startA, iconSize);
        Image iconB = CreateTempItemIcon(container, itemB, startB, iconSize);
        Image iconResult = CreateTempItemIcon(container, resultId, meetPos, iconSize);
        if (iconA == null || iconB == null || iconResult == null)
        {
            GameLog.Error("BagControl.PlayMergeAnim: 临时图标创建失败，跳过动画");
            Destroy(containerObj);
            onComplete?.Invoke();
            return;
        }

        iconResult.rectTransform.localScale = Vector3.zero; // 结果图标先收起，等两个材料碰到一起再弹出

        // 各自朝对方靠拢，中间留出 touchGap 表示"碰到"
        float dir = startA.x <= startB.x ? 1f : -1f;
        Vector2 endA = meetPos - new Vector2(touchGap, 0f) * dir;
        Vector2 endB = meetPos + new Vector2(touchGap, 0f) * dir;

        Sequence seq = DOTween.Sequence().SetUpdate(true);
        seq.Join(iconA.rectTransform.DOJumpAnchorPos(endA, jumpPower, 1, jumpDuration));
        seq.Join(iconB.rectTransform.DOJumpAnchorPos(endB, jumpPower, 1, jumpDuration));

        // 碰到一起后：两个来源图标缩小淡出，结果道具在碰撞点弹出
        seq.Append(iconResult.rectTransform.DOScale(Vector3.one, mergeDuration).SetEase(Ease.OutBack));
        seq.Join(iconA.DOFade(0f, mergeDuration));
        seq.Join(iconB.DOFade(0f, mergeDuration));
        seq.Join(iconA.rectTransform.DOScale(0f, mergeDuration));
        seq.Join(iconB.rectTransform.DOScale(0f, mergeDuration));

        // 新道具飞向背包
        seq.Append(iconResult.rectTransform.DOAnchorPos(bagPos, flyDuration).SetEase(Ease.InQuad));
        seq.Join(iconResult.rectTransform.DOScale(0.7f, flyDuration));

        seq.OnComplete(() =>
        {
            Destroy(containerObj);
            onComplete?.Invoke();
        });
    }

    // 取背包里该道具对应格子的位置（第 index 个副本，找不到则用兜底位置）
    private Vector2 GetItemStartAnchored(RectTransform container, int itemId, int index, Vector2 fallback)
    {
        List<RectTransform> cells = new List<RectTransform>();
        foreach (Transform child in bagItemRegion.transform)
        {
            var cell = child.GetComponent<BagCell>();
            if (cell != null && cell.cardId == itemId && child is RectTransform rt)
                cells.Add(rt);
        }

        if (cells.Count == 0)
            return fallback;

        return ToContainerPos(container, cells[Mathf.Min(index, cells.Count - 1)]);
    }

    // 一分为二动画（分解）：装备图标弹起后碎裂消失，两件材料在碎裂点弹出并分开飞回背包
    private void PlaySplitAnim(int itemId, int outA, int outB, System.Action onComplete)
    {
        if (bagItemRegion == null || !ItemConfig.HasConfig(itemId) || !ItemConfig.HasConfig(outA) || !ItemConfig.HasConfig(outB))
        {
            GameLog.Error($"BagControl.PlaySplitAnim: 物品区未就绪或配置缺失，跳过动画 itemId={itemId}, outA={outA}, outB={outB}");
            onComplete?.Invoke();
            return;
        }

        const float iconSize = 80f;
        const float jumpDuration = 0.35f; // 装备飞到屏幕中心
        const float popDuration = 0.2f;    // 装备碎裂 + 材料弹出
        const float flyDuration = 0.35f;   // 材料飞向背包
        const float jumpPower = 70f;
        const float spread = 70f;          // 两件材料向左右分开的距离

        // 临时图标容器挂在物品区同层，动画结束后整体销毁
        GameObject containerObj = new GameObject("SplitAnim", typeof(RectTransform));
        RectTransform container = containerObj.GetComponent<RectTransform>();
        container.SetParent(bagItemRegion.transform.parent, false);
        container.anchoredPosition = Vector2.zero;
        container.SetAsLastSibling();

        Vector2 bagPos = ToContainerPos(container, bagItemRegion.transform as RectTransform);
        Vector2 start = GetItemStartAnchored(container, itemId, 0, bagPos);
        Vector2 breakPos = GetScreenCenterPos(container); // 碎裂点 = 屏幕中心

        Image iconSrc = CreateTempItemIcon(container, itemId, start, iconSize);
        Image iconA = CreateTempItemIcon(container, outA, breakPos, iconSize);
        Image iconB = CreateTempItemIcon(container, outB, breakPos, iconSize);
        if (iconSrc == null || iconA == null || iconB == null)
        {
            GameLog.Error("BagControl.PlaySplitAnim: 临时图标创建失败，跳过动画");
            Destroy(containerObj);
            onComplete?.Invoke();
            return;
        }

        iconA.rectTransform.localScale = Vector3.zero;
        iconB.rectTransform.localScale = Vector3.zero;

        Sequence seq = DOTween.Sequence().SetUpdate(true);
        // 装备弹到碎裂点后消失
        seq.Append(iconSrc.rectTransform.DOJumpAnchorPos(breakPos, jumpPower, 1, jumpDuration));
        seq.Insert(jumpDuration, iconSrc.DOFade(0f, popDuration));
        seq.Insert(jumpDuration, iconSrc.rectTransform.DOScale(0f, popDuration));

        // 两件材料在碎裂点弹出
        seq.Insert(jumpDuration, iconA.rectTransform.DOScale(Vector3.one, popDuration).SetEase(Ease.OutBack));
        seq.Insert(jumpDuration, iconB.rectTransform.DOScale(Vector3.one, popDuration).SetEase(Ease.OutBack));

        // 材料向左右分开飞回物品区
        float flyStart = jumpDuration + popDuration;
        seq.Insert(flyStart, iconA.rectTransform.DOAnchorPos(bagPos - new Vector2(spread, 0f), flyDuration).SetEase(Ease.InQuad));
        seq.Insert(flyStart, iconB.rectTransform.DOAnchorPos(bagPos + new Vector2(spread, 0f), flyDuration).SetEase(Ease.InQuad));
        seq.Insert(flyStart, iconA.rectTransform.DOScale(0.6f, flyDuration));
        seq.Insert(flyStart, iconB.rectTransform.DOScale(0.6f, flyDuration));

        seq.OnComplete(() =>
        {
            Destroy(containerObj);
            onComplete?.Invoke();
        });
    }

    // 取屏幕中心（画布中心）在容器内的本地坐标，供合成/分解动画当作撞点
    private Vector2 GetScreenCenterPos(RectTransform container)
    {
        if (container == null)
            return Vector2.zero;

        Canvas canvas = container.GetComponentInParent<Canvas>();
        if (canvas == null || canvas.transform is not RectTransform canvasRect)
        {
            GameLog.Warn("BagControl.GetScreenCenterPos: 未找到父级 Canvas，退回容器原点");
            return Vector2.zero;
        }

        return ToContainerPos(container, canvasRect);
    }

    // 目标世界的中心点 → 容器本地坐标（可直接当子图标的 anchoredPosition）
    private Vector2 ToContainerPos(RectTransform container, RectTransform target)
    {
        if (container == null || target == null)
            return Vector2.zero;
        return container.InverseTransformPoint(target.TransformPoint(target.rect.center));
    }

    // 创建一个临时道具图标（仅用于合成动画，无交互）
    private Image CreateTempItemIcon(RectTransform container, int itemId, Vector2 anchoredPos, float size)
    {
        if (!ItemConfig.HasConfig(itemId))
        {
            GameLog.Error($"BagControl.CreateTempItemIcon: ItemConfig 不存在 itemId={itemId}");
            return null;
        }

        GameObject go = new GameObject("TempItemIcon", typeof(RectTransform), typeof(Image));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(container, false);
        rt.sizeDelta = new Vector2(size, size);
        rt.anchoredPosition = anchoredPos;

        Image img = go.GetComponent<Image>();
        img.sprite = ItemIconLoader.Load(ItemConfig.GetConfig(itemId).Icon);
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    // 卸下/卖出英雄装备的飞行动画：装备图标从英雄卡装备槽依次飞向背包物品区（小跳一下再飞，落地后回调）
    private void PlayEquipsFlyToBag(int heroCardId, List<int> equipIds, System.Action onComplete)
    {
        if (equipIds == null || equipIds.Count == 0 || bagItemRegion == null)
        {
            onComplete?.Invoke();
            return;
        }

        const float iconSize = 60f;
        const float jumpDuration = 0.15f; // 装备从槽位先小跳起来
        const float flyDuration = 0.4f;   // 飞向物品区
        const float jumpPower = 40f;      // 小跳高度
        const float interval = 0.08f;     // 多件装备依次出发的间隔

        // 临时图标容器挂在物品区同层（UpdateView 只清物品区/英雄区子物体，不影响它），动画结束整体销毁
        GameObject containerObj = new GameObject("EquipFlyAnim", typeof(RectTransform));
        RectTransform container = containerObj.GetComponent<RectTransform>();
        container.SetParent(bagItemRegion.transform.parent, false);
        container.anchoredPosition = Vector2.zero;
        container.SetAsLastSibling();

        Vector2 bagPos = ToContainerPos(container, bagItemRegion.transform as RectTransform);

        // 起点：英雄卡的装备槽位（找不到英雄卡则退化到物品区中心，仅起点不同不影响飞行动画）
        var heroCell = FindHeroCell(heroCardId);
        RectTransform heroRt = heroCell != null ? heroCell.transform as RectTransform : null;

        int done = 0;
        int total = 0;
        for (int i = 0; i < equipIds.Count; i++)
        {
            RectTransform slotRt = null;
            if (heroCell != null && heroCell.equipImages != null && i < heroCell.equipImages.Length && heroCell.equipImages[i] != null)
                slotRt = heroCell.equipImages[i].rectTransform;
            Vector2 start = slotRt != null
                ? ToContainerPos(container, slotRt)
                : (heroRt != null ? ToContainerPos(container, heroRt) : bagPos) + new Vector2(0, -30f * i);

            Image icon = CreateTempItemIcon(container, equipIds[i], start, iconSize);
            if (icon == null)
                continue;
            total++;

            // 每个装备：小跳起来 → 飞向物品区中心（同时缩小），多件装备依次延迟出发
            Sequence iconSeq = DOTween.Sequence().SetUpdate(true).SetDelay(interval * i);
            iconSeq.Append(icon.rectTransform.DOJumpAnchorPos(start + new Vector2(0f, jumpPower), jumpPower * 0.5f, 1, jumpDuration));
            iconSeq.Append(icon.rectTransform.DOAnchorPos(bagPos, flyDuration).SetEase(Ease.InQuad));
            iconSeq.Join(icon.rectTransform.DOScale(0.7f, flyDuration));
            iconSeq.OnComplete(() =>
            {
                done++;
                if (done >= total)
                {
                    Destroy(containerObj);
                    onComplete?.Invoke();
                }
            });
        }

        if (total == 0)
        {
            Destroy(containerObj);
            onComplete?.Invoke();
        }
    }

    // 获得道具的飞入动画：图标从屏幕中心依次飞向背包物品区（小跳一下再飞），全部落地后回调（用于刷新背包显示新道具）
    public void PlayItemsFlyToBag(List<int> itemIds, System.Action onComplete)
    {
        if (itemIds == null || itemIds.Count == 0 || bagItemRegion == null)
        {
            onComplete?.Invoke();
            return;
        }

        const float iconSize = 80f;
        const float jumpDuration = 0.2f; // 道具从屏幕中心先小跳起来
        const float flyDuration = 0.4f;  // 飞向物品区
        const float jumpPower = 60f;     // 小跳高度
        const float interval = 0.08f;    // 多个道具依次出发的间隔

        // 临时图标容器挂在物品区同层（UpdateView 只清物品区/英雄区子物体，不影响它），动画结束整体销毁
        GameObject containerObj = new GameObject("ItemFlyAnim", typeof(RectTransform));
        RectTransform container = containerObj.GetComponent<RectTransform>();
        container.SetParent(bagItemRegion.transform.parent, false);
        container.anchoredPosition = Vector2.zero;
        container.SetAsLastSibling();

        Vector2 bagPos = ToContainerPos(container, bagItemRegion.transform as RectTransform);
        Vector2 start = GetScreenCenterPos(container);

        int done = 0;
        int total = 0;
        for (int i = 0; i < itemIds.Count; i++)
        {
            Image icon = CreateTempItemIcon(container, itemIds[i], start, iconSize);
            if (icon == null)
                continue;
            total++;

            Sequence iconSeq = DOTween.Sequence().SetUpdate(true).SetDelay(interval * i);
            iconSeq.Append(icon.rectTransform.DOJumpAnchorPos(start + new Vector2(0f, jumpPower), jumpPower * 0.5f, 1, jumpDuration));
            iconSeq.Append(icon.rectTransform.DOAnchorPos(bagPos, flyDuration).SetEase(Ease.InQuad));
            iconSeq.Join(icon.rectTransform.DOScale(0.7f, flyDuration));
            iconSeq.OnComplete(() =>
            {
                done++;
                if (done >= total)
                {
                    Destroy(containerObj);
                    onComplete?.Invoke();
                }
            });
        }

        if (total == 0)
        {
            Destroy(containerObj);
            onComplete?.Invoke();
        }
    }

    // 物品消耗/出售1个后的格子刷新：每件一格，消耗后直接移除该格
    private void RemoveCell(int itemCardId)
    {
        var cell = cellCache.Find(x => x != null && x.GetComponent<BagCell>().cardId == itemCardId);
        if (cell == null)
            return;
        cellCache.Remove(cell);
        Destroy(cell);
    }

    public void SetHeroForBattle(int heroId, int pos)
    {
        var p1 = GameManager.Instance.GetPlayer(bindPlayer.pid);
        if(p1.isAI)
            return;

        // 布阵失败（该格被小兵占用/超出上阵上限）给出提示
        if (!p1.SetBattlePos(heroId, pos, out string failReason))
        {
            SystemTip.Show(failReason);
            return;
        }

        GameManager.Instance.PlaySound("Sounds/foot");
        UpdateFieldView();
        UpdateExpView();
    }

    // 布阵格之间交换单位（英雄/小兵自由交换位置）
    public void SwapFieldUnit(int fromPos, int toPos)
    {
        var p1 = GameManager.Instance.GetPlayer(bindPlayer.pid);
        if(p1.isAI)
            return;

        p1.SwapBattleUnits(fromPos, toPos);

        GameManager.Instance.PlaySound("Sounds/foot");
        UpdateFieldView();
        UpdateExpView();
    }

    public void SellCard(int cardId)
    {
        var p1 = GameManager.Instance.GetPlayer(bindPlayer.pid);
        if(p1.isAI)
            return;

        // 物品仅掉落获得，不出售；仅英雄可出售（整组）
        if (!ConfigManager.IsHeroCard(cardId))
        {
            SystemTip.Show("物品不可出售");
            return;
        }

        // 卖出前先脱下装备回背包（否则装备会挂在已卖出的英雄上而丢失），装备图标飞向物品区
        var equipIds = p1.GetItemIdsOnHero(cardId);
        if (equipIds.Count > 0)
            p1.UnwearAllEquips(cardId);

        p1.SellCard(cardId, 0);
        GameManager.Instance.PlaySound("Sounds/gold");

        if (equipIds.Count > 0)
        {
            // 等装备飞完再重建背包（卖出英雄消失、卸下的装备出现在物品区）；飞行起点取自英雄卡装备槽，不能提前销毁
            PlayEquipsFlyToBag(cardId, equipIds, () =>
            {
                UpdateView();
                UpdateFieldView();
                UpdateExpView();
            });
        }
        else
        {
            RemoveCell(cardId);
            UpdateFieldView();
            UpdateExpView();
        }
    }

    public void OnCellClick(BagCell cell)
    {
        // 英雄查 cards，物品查 items
        if (ConfigManager.IsHeroCard(cell.cardId) ? !bindPlayer.cards.ContainsKey(cell.cardId) : !bindPlayer.HasCard(cell.cardId))
            return;

        // 礼盒道具：点击打开礼盒面板（关闭后保留在背包，可再次点击打开）
        if (!ConfigManager.IsHeroCard(cell.cardId) && GiftBoxManager.IsGiftBoxItem(cell.cardId))
            OpenGiftBoxPanel(cell.cardId);
    }

    // 打开礼盒面板：等级不足时提示并阻止开启（礼盒保留在背包，背包中会叠禁用角标）
    public void OpenGiftBoxPanel(int boxItemId)
    {
        int needLv = GiftBoxManager.GetRequiredLevel(boxItemId);
        if (needLv > bindPlayer.level)
        {
            SystemTip.Show($"到达{needLv}级后才能开启该礼盒");
            return;
        }
        PanelManager.Instance.ShowGiftBox(bindPlayer.pid, boxItemId);
    }

    // 一次性销毁所有缓存的 cell 对象的函数
    public void DestroyAllCells()
    {
        foreach (var cell in cellCache)
        {
            if (cell != null)
            {
                Destroy(cell);
            }
        }
        cellCache.Clear();
    }    
}
