using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CommonConfig;

/// <summary>
/// 许愿（like 英雄）面板：隐藏品质1的卡，玩家单选一位英雄后点“确定”写入许愿槽位；
/// 右上角“关闭”可暂时不选。由 PanelManager.ShowWish 打开、通过回调通知调用方刷新按钮。
/// 同时复用为占卜（强化符文）3 选 1 面板：由 PanelManager.ShowDivination 打开。
/// </summary>
public class LikeHeroPanelControl : MonoBehaviour
{
    public GameObject pickPanelCellPrefab; // 引用 PickPanelCell 预制体
    public Transform cellParent; // 用于放置单元格的父容器
    public Button okBtn; // 底部“确定”（占卜模式=确定选中的占卜，许愿模式=确定许愿）
    public Button closeBtn; // 右上角“关闭”

    // ---- 占卜面板控件（GameDivinationPanel.prefab 绑定；许愿面板中为空）----
    public TMP_Text divTitleText; // 标题
    public TMP_Text divGoldText; // 金币提示
    public Button[] divOptionRefreshBtns; // 每个候选卡片内的刷新按钮（花金币只刷新该项）
    public Button[] divOptionBtns; // 3 个候选卡片按钮
    public Image[] divOptionIcons; // 候选图标
    public TMP_Text[] divOptionNames; // 候选名称
    public TMP_Text[] divOptionDescs; // 候选描述

    private List<PickPanelCellControl> cellControls = new List<PickPanelCellControl>();

    // ---- 许愿面板运行时状态 ----
    private int wishSlot = -1;
    private int wishPid = -1;
    private System.Action wishDoneCallback;
    private PickPanelCellControl pendingWishCell;

    // ---- 占卜面板运行时状态 ----
    private bool divMode = false;
    private int divSlot = -1;
    private int divPid = -1;
    private System.Action divDoneCallback;
    private List<int> divChoices = new List<int>();
    private int selectedDivId = 0; // 当前选中的候选（点击卡片仅选中+看tips，点确定才提交）
    private int shownDivTipId = 0; // 当前正在显示的占卜tips对应的配置Id

    // Awake 在 Instantiate 时同步执行：先绑定按钮，之后 ShowWishPanel 再显示它们，避免 Start 晚于打开面板导致按钮被隐藏
    private void Awake()
    {
        okBtn.onClick.AddListener(() =>
        {
            GameManager.Instance.PlaySound("Sounds/click");
            if (divMode)
                OnDivConfirm();
            else
                OnWishConfirm();
        });
        closeBtn.onClick.AddListener(() =>
        {
            GameManager.Instance.PlaySound("Sounds/click");
            if (divMode)
                OnDivClose();
            else
                OnWishClose();
        });
        okBtn.gameObject.SetActive(false);
        closeBtn.gameObject.SetActive(false);
    }

    // ---- 占卜面板（3 选 1，可花金币刷新）----

    // 打开占卜面板：由 BagControl 的 divBtn 调用（PanelManager.ShowDivination 已激活本面板）
    public void ShowDivinationPanel(int slot, int pid, System.Action onDone)
    {
        divMode = true;
        divSlot = slot;
        divPid = pid;
        divDoneCallback = onDone;
        divChoices = new List<int>();
        selectedDivId = 0;
        shownDivTipId = 0;

        if (divTitleText != null)
            divTitleText.text = "占卜";
        okBtn.gameObject.SetActive(true);
        closeBtn.gameObject.SetActive(true);
        RefreshDivOptions();
        // 首次打开时掷出的候选立即存档，读档/重开游戏后保持同一组候选（只有手动刷新才变）
        GameManager.Instance.SaveToFile();
    }

    // 刷新 3 个候选卡片（keepSelectedId 仍存在于候选中则保留选中，用于单格刷新）
    private void RefreshDivOptions(int keepSelectedId = 0)
    {
        var player = GameManager.Instance.GetPlayer(divPid);
        if (player == null)
        {
            GameLog.Error($"LikeHeroPanelControl.RefreshDivOptions: 玩家不存在 pid={divPid}");
            return;
        }

        divChoices = DivinationManager.GetOrRollChoices(player, divSlot);
        selectedDivId = keepSelectedId != 0 && divChoices.Contains(keepSelectedId) ? keepSelectedId : 0;
        shownDivTipId = 0;

        int btnCount = divOptionBtns != null ? divOptionBtns.Length : 0;
        for (int i = 0; i < btnCount; i++)
        {
            if (divOptionBtns[i] == null)
                continue;
            bool show = i < divChoices.Count && DivinationConfig.HasConfig(divChoices[i]);
            divOptionBtns[i].gameObject.SetActive(show);
            if (!show)
                continue;

            var cfg = DivinationConfig.GetConfig(divChoices[i]);
            int id = cfg.Id;
            int index = i;
            if (divOptionIcons != null && i < divOptionIcons.Length && divOptionIcons[i] != null)
            {
                var sprite = Resources.Load<Sprite>("Textures/Divination/" + cfg.Icon);
                if (sprite != null)
                    divOptionIcons[i].sprite = sprite;
                else
                    GameLog.Error($"占卜图标缺失: Textures/Divination/{cfg.Icon}");
                divOptionIcons[i].color = SysColor.Divination.GetQualityTint(cfg.Quality);
            }
            if (divOptionNames != null && i < divOptionNames.Length && divOptionNames[i] != null)
            {
                divOptionNames[i].text = cfg.Name;
                divOptionNames[i].color = SysColor.Divination.GetQualityTint(cfg.Quality);
            }
            if (divOptionDescs != null && i < divOptionDescs.Length && divOptionDescs[i] != null)
                divOptionDescs[i].text = cfg.Des;

            divOptionBtns[i].onClick.RemoveAllListeners();
            divOptionBtns[i].onClick.AddListener(() =>
            {
                GameManager.Instance.PlaySound("Sounds/click");
                OnDivOptionClick(id);
            });

            // 卡片内刷新按钮：只刷新本项
            if (divOptionRefreshBtns != null && i < divOptionRefreshBtns.Length && divOptionRefreshBtns[i] != null)
            {
                divOptionRefreshBtns[i].onClick.RemoveAllListeners();
                divOptionRefreshBtns[i].onClick.AddListener(() =>
                {
                    GameManager.Instance.PlaySound("Sounds/click");
                    OnDivRefreshChoice(index);
                });
            }
        }

        ApplyDivSelection();
        UpdateDivRefreshLabel(player);
    }

    private void UpdateDivRefreshLabel(PlayerInfo player)
    {
        if (okBtn == null)
            return;
        int cost = DivinationManager.GetRefreshCost(player);
        var label = okBtn.GetComponentInChildren<TMP_Text>();
        if (label != null)
            label.text = "确定";
        if (divOptionRefreshBtns != null)
        {
            for (int i = 0; i < divOptionRefreshBtns.Length; i++)
            {
                if (divOptionRefreshBtns[i] == null)
                    continue;
                var refreshLabel = divOptionRefreshBtns[i].GetComponentInChildren<TMP_Text>();
                if (refreshLabel != null)
                    refreshLabel.text = $"刷新（{cost}金）";
            }
        }
        if (divGoldText != null)
            divGoldText.text = $"当前金币：{player.gold}";
    }

    // 刷新候选卡片底色：选中项高亮，其余默认色
    private void ApplyDivSelection()
    {
        int btnCount = divOptionBtns != null ? divOptionBtns.Length : 0;
        for (int i = 0; i < btnCount; i++)
        {
            if (divOptionBtns[i] == null)
                continue;
            var img = divOptionBtns[i].GetComponent<Image>();
            if (img == null)
                continue;
            bool selected = selectedDivId != 0 && i < divChoices.Count && divChoices[i] == selectedDivId;
            img.color = selected ? SysColor.Divination.CardSelectedBg : SysColor.Divination.CardNormalBg;
        }
    }

    // 点击候选卡片：仅选中，不直接提交；点底部“确定”才生效（提示由按住卡片时显示）
    private void OnDivOptionClick(int configId)
    {
        if (divSlot < 0)
            return;
        if (!DivinationConfig.HasConfig(configId))
        {
            GameLog.Warn($"LikeHeroPanelControl.OnDivOptionClick: 占卜配置不存在 id={configId}");
            return;
        }
        selectedDivId = configId;
        ApplyDivSelection();
    }

    // 底部“确定”：提交当前选中的占卜
    private void OnDivConfirm()
    {
        if (divSlot < 0)
            return;
        if (selectedDivId == 0)
        {
            SystemTip.Show("请先选择一个占卜");
            return;
        }
        var player = GameManager.Instance.GetPlayer(divPid);
        if (player == null)
        {
            GameLog.Error($"LikeHeroPanelControl.OnDivConfirm: 玩家不存在 pid={divPid}");
            return;
        }
        int pid = divPid;
        string title = DivinationConfig.HasConfig(selectedDivId) ? DivinationConfig.GetConfig(selectedDivId).Name : "占卜";
        var revealEntries = new List<GiftBoxEntry>();
        var choiceSpecs = new List<string>();
        if (!DivinationManager.TryPick(player, divSlot, selectedDivId, revealEntries, choiceSpecs))
        {
            SystemTip.Show("该占卜无法选择");
            return;
        }
        // 英雄/道具类奖励在选定时立即发放，和占卜选择一起存档（展示弹窗仅做展示，关闭=确认领取，不会丢奖励）
        if (revealEntries.Count > 0)
            DivinationManager.GrantRevealEntries(player, revealEntries);
        GameManager.Instance.SaveToFile();
        CloseDivPanel();
        if (choiceSpecs.Count > 0)
        {
            // 自选类占卜（工匠/装备礼盒/羁绊礼盒）：直接弹候选选择窗口，确认后发放所选道具（不再经过礼盒道具）
            string choiceSpec = choiceSpecs[0];
            var choices = GiftBoxManager.GetChoicesByKind(choiceSpec);
            PanelManager.Instance.ShowDivinationChoice(pid, title, "点击选择1件奖励，再点「确定」领取", choices, choiceId =>
            {
                var p = GameManager.Instance.GetPlayer(pid);
                if (p == null || choiceId <= 0)
                {
                    GameLog.Warn($"占卜自选发放失败：玩家{pid} 所选道具{choiceId}");
                    return;
                }
                p.AddItemCard(choiceId);
                GameLog.Debug($"占卜自选：玩家{pid} 候选类型{choiceSpec} 选择道具{choiceId}");
            });
        }
        else if (revealEntries.Count > 0)
        {
            // 英雄/道具类奖励已在上方发放并保存，弹窗只做结果展示（确认/关闭仅关闭面板并播放飞入动画）
            PanelManager.Instance.ShowDivinationReveal(pid, title, "确认领取以下奖励", revealEntries, () => { });
        }
        else
        {
            PanelManager.Instance.RefreshBagIfOpen();
        }
    }

    // 花金币刷新单个候选（只重掷该卡片对应的这一项，其余两项保留）
    private void OnDivRefreshChoice(int index)
    {
        if (divSlot < 0)
            return;
        var player = GameManager.Instance.GetPlayer(divPid);
        if (player == null)
        {
            GameLog.Error($"LikeHeroPanelControl.OnDivRefreshChoice: 玩家不存在 pid={divPid}");
            return;
        }
        int cost = DivinationManager.GetRefreshCost(player);
        if (player.gold < cost)
        {
            SystemTip.Show($"金币不足，刷新需要{cost}金币");
            return;
        }
        if (!DivinationManager.TryRefreshChoice(player, divSlot, index))
        {
            SystemTip.Show("该占卜无法刷新");
            return;
        }
        GameManager.Instance.SaveToFile();
        PanelManager.Instance.GetTooltip<TooltipDivination>()?.HideTooltip();
        RefreshDivOptions(selectedDivId);
    }

    private void OnDivClose()
    {
        if (divSlot < 0)
            return;
        CloseDivPanel();
    }

    private void CloseDivPanel()
    {
        divMode = false;
        divSlot = -1;
        divPid = -1;
        divChoices.Clear();
        selectedDivId = 0;
        shownDivTipId = 0;
        PanelManager.Instance.GetTooltip<TooltipDivination>()?.HideTooltip();

        okBtn.gameObject.SetActive(false);
        closeBtn.gameObject.SetActive(false);
        PanelManager.Instance.HideDivination();

        var callback = divDoneCallback;
        divDoneCallback = null;
        callback?.Invoke();
    }

    // 占卜面板提示：按住候选卡片时显示其tips，松开鼠标即隐藏（不再常驻显示）
    private void Update()
    {
        if (!divMode || divOptionBtns == null)
            return;

        if (!Input.GetMouseButton(0))
        {
            if (shownDivTipId != 0)
            {
                shownDivTipId = 0;
                PanelManager.Instance.GetTooltip<TooltipDivination>()?.HideTooltip();
            }
            return;
        }

        int hold = -1;
        for (int i = 0; i < divOptionBtns.Length; i++)
        {
            if (divOptionBtns[i] == null || !divOptionBtns[i].gameObject.activeSelf)
                continue;
            var rt = (RectTransform)divOptionBtns[i].transform;
            if (RectTransformUtility.RectangleContainsScreenPoint(rt, Input.mousePosition, WorldManager.Instance.uiCamera))
            {
                hold = i;
                break;
            }
        }

        int targetId = 0;
        if (hold >= 0 && hold < divChoices.Count && DivinationConfig.HasConfig(divChoices[hold]))
            targetId = divChoices[hold];

        if (targetId == shownDivTipId)
            return;
        shownDivTipId = targetId;

        var tip = PanelManager.Instance.GetTooltip<TooltipDivination>();
        if (tip == null)
            return;
        if (targetId != 0)
            tip.ShowTooltip(targetId);
        else
            tip.HideTooltip();
    }

    // ---- 许愿面板（格子里只展示品质>1且该玩家尚未许愿的英雄）----

    // 打开许愿面板：由 BagControl 的 loveBtn 调用（PanelManager.ShowWish 已激活本面板）
    public void ShowWishPanel(int slot, int pid, System.Action onDone)
    {
        wishSlot = slot;
        wishPid = pid;
        wishDoneCallback = onDone;
        pendingWishCell = null;

        SetupWishButtons();
        RefreshWishCells();
    }

    // 显示确定（底部居中）与关闭（右上角）按钮，文字与位置在预制体里已配置好
    private void SetupWishButtons()
    {
        okBtn.gameObject.SetActive(true);
        closeBtn.gameObject.SetActive(true);
    }

    // 刷新许愿格子：展示品质>1的英雄，已被该玩家许愿过的英雄保留并标记（不可重复选择）
    private void RefreshWishCells()
    {
        for (int i = cellParent.childCount - 1; i >= 0; i--)
            Destroy(cellParent.GetChild(i).gameObject);
        cellControls.Clear();

        var player = GameManager.Instance.GetPlayer(wishPid);
        List<int> heroPool = HeroSelectionTool.GetHeroPoolCache()
            .Where(heroId => HeroConfig.HasConfig(heroId) && HeroScenario.IsAvailable(heroId))
            .Where(heroId => HeroScenario.GetQuality(heroId) > 1) // 隐藏所有品质1的卡
            .Where(heroId => !ConfigManager.IsKingHero(heroId)) // 主公不参与许愿（与 AI 一致）
            // 排序：品质高的在前，同品质按阵营，再按英雄 Id
            .OrderByDescending(heroId => HeroScenario.GetQuality(heroId))
            .ThenBy(heroId => HeroScenario.GetSide(heroId))
            .ThenBy(heroId => heroId)
            .ToList();

        int itemsPerRow = 13;
        int rows = 7;
        int totalItems = Mathf.Min(heroPool.Count, itemsPerRow * rows);

        float cellWidth = 108f;
        float cellHeight = 108f;
        float spacingX = 0f;
        float spacingY = 2f;

        for (int i = 0; i < totalItems; i++)
        {
            int heroId = heroPool[i];
            HeroConfig heroCfg = HeroConfig.GetConfig(heroId);
            bool wished = HeroSelectionTool.IsWishedHero(player, heroId);

            GameObject cell = Instantiate(pickPanelCellPrefab, cellParent);
            cell.transform.localScale = Vector3.one;

            int row = i / itemsPerRow;
            int col = i % itemsPerRow;
            float posX = 5 + col * (cellWidth + spacingX) + 60;
            float posY = -5 - row * (cellHeight + spacingY) - 60;

            RectTransform rectTransform = cell.GetComponent<RectTransform>();
            rectTransform.anchoredPosition = new Vector2(posX, posY);

            PickPanelCellControl cellControl = cell.GetComponent<PickPanelCellControl>();
            cellControl.heroId = heroId;
            cellControl.wishMode = true;
            cellControl.onWishSelected = OnWishCellSelected;
            cellControls.Add(cellControl);

            cellControl.heroImg.sprite = Resources.Load<Sprite>("Textures/Skins/" + heroCfg.Icon);
            var skillCfgs = ConfigManager.GetHeroSkillConfigs(heroCfg);
            var icon = skillCfgs.Count > 0 ? skillCfgs[0].Icon : "";
            cellControl.jobImg.sprite = Resources.Load<Sprite>("Textures/SkillPic/" + icon);

            cellControl.heroName.text = heroCfg.Name;
            cellControl.heroName.color = SysColor.GetQualityColor(HeroScenario.GetQuality(heroCfg));
            cellControl.bgImg.color = SysColor.GetSideColor(HeroScenario.GetSide(heroCfg));

            // 隐藏原“点赞/禁用”标记图（预制体里默认激活，会挡住整格点击并让卡片变色）
            if (cellControl.forbidImg != null)
                cellControl.forbidImg.gameObject.SetActive(false);

            // 已被该玩家许愿过的英雄：显示红心标记，不挂点击，无法重复选择
            if (wished)
            {
                if (cellControl.forbidImg != null)
                {
                    cellControl.forbidImg.sprite = Resources.Load<Sprite>("Textures/love");
                    cellControl.forbidImg.color = Color.white;
                    cellControl.forbidImg.raycastTarget = false;
                    cellControl.forbidImg.gameObject.SetActive(true);
                }
                cellControl.SetWishHighlight(false);
                continue;
            }

            // 整格可点击：根节点补一个透明按钮（子级按钮除原红心按钮外统一转发为“选中该英雄”）
            var rootBtn = cell.GetComponent<Button>();
            if (rootBtn == null)
            {
                rootBtn = cell.AddComponent<Button>();
                rootBtn.transition = Selectable.Transition.None;
                rootBtn.targetGraphic = cellControl.bgImg;
            }
            foreach (var btn in cell.GetComponentsInChildren<Button>(true))
            {
                if (btn == cellControl.banBtn)
                    continue;
                btn.onClick.AddListener(() => OnWishCellSelected(cellControl));
            }

            cellControl.SetWishHighlight(false);
        }
    }

    // 许愿格子点击：单选高亮（最终由“确定”提交）
    private void OnWishCellSelected(PickPanelCellControl cell)
    {
        if (wishSlot < 0 || cell == null)
            return;

        GameManager.Instance.PlaySound("Sounds/click");
        if (pendingWishCell != null && pendingWishCell != cell)
            pendingWishCell.SetWishHighlight(false);
        pendingWishCell = cell;
        cell.SetWishHighlight(true);
    }

    // 确定：提交当前选中的英雄到许愿槽位（选定后不可修改）
    private void OnWishConfirm()
    {
        if (wishSlot < 0)
            return;

        if (pendingWishCell == null)
        {
            SystemTip.Show("请先选择一位英雄");
            return;
        }

        var player = GameManager.Instance.GetPlayer(wishPid);
        if (HeroSelectionTool.GetWishHeroId(player, wishSlot) != 0)
        {
            SystemTip.Show("该许愿已选择，无法修改");
            CloseWishPanel();
            return;
        }

        HeroSelectionTool.SetWishHero(player, wishSlot, pendingWishCell.heroId);
        GameLog.Debug($"玩家{wishPid} 许愿槽位{wishSlot}选择英雄 {pendingWishCell.heroId}({HeroConfig.GetConfig(pendingWishCell.heroId).Name})");
        // 许愿结果立即写档
        GameManager.Instance.SaveToFile();
        CloseWishPanel();
    }

    // 关闭：暂时不选，直接关闭面板
    private void OnWishClose()
    {
        if (wishSlot < 0)
            return;
        CloseWishPanel();
    }

    private void CloseWishPanel()
    {
        wishSlot = -1;
        wishPid = -1;
        pendingWishCell = null;

        okBtn.gameObject.SetActive(false);
        closeBtn.gameObject.SetActive(false);
        PanelManager.Instance.HideLikeHero();

        var callback = wishDoneCallback;
        wishDoneCallback = null;
        callback?.Invoke();
    }
}
