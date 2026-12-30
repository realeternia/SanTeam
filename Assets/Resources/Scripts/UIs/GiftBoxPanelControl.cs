using System;
using System.Collections.Generic;
using CommonConfig;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// 礼盒面板（GameGiftBoxPanel.prefab，由 PanelManager.ShowGiftBox 运行时挂载本组件）：
// - 候选选择型（装备礼盒/工匠礼盒/羁绊礼盒）：展示候选格，悬停显示道具 Tooltip，点击选中高亮，点底部「确定」消耗礼盒并发放；
// - 开箱展示型（英雄礼盒/奖励礼盒）：展示开出的英雄卡/道具/文本奖励，悬停显示 Tooltip，点「领取」消耗礼盒并发放；
// 关闭按钮只关闭面板不消耗礼盒，可稍后在背包再次点击打开。
public class GiftBoxPanelControl : MonoBehaviour
{
    private const int GridColumns = 6;      // 每行候选格数量
    private const float CellWidth = 130f;   // 候选格宽
    private const float CellHeight = 125f;  // 候选格高
    private const float GapX = 10f;         // 列间距
    private const float GapY = 8f;          // 行间距

    private TMP_Text titleText;
    private TMP_Text tipText;
    private RectTransform content;
    private RectTransform cellTemplate;
    private Button closeBtn;
    private Button confirmBtn;
    private TMP_Text confirmLabel;

    private int pid;
    private int boxItemId;
    private Action onClosed;
    private GiftBoxMode mode;
    private readonly List<GiftBoxEntry> cellTargets = new List<GiftBoxEntry>(); // 与 cellRects 一一对应
    private readonly List<RectTransform> cellRects = new List<RectTransform>();
    private int hoverIndex = -1;
    private int selectedChoiceId; // 候选选择型礼盒当前选中的道具Id（0=未选）
    private bool controlsBound;

    private void Awake()
    {
        BindControls();
    }

    // 绑定 prefab 内控件（prefab 未携带本脚本组件，无法用 SerializeField，按固定路径查找）
    private void BindControls()
    {
        if (controlsBound)
            return;
        controlsBound = true;

        titleText = FindComp<TMP_Text>("Panel/Title");
        tipText = FindComp<TMP_Text>("Panel/Tip");
        content = FindComp<RectTransform>("Panel/Content");
        cellTemplate = FindComp<RectTransform>("Panel/CellTemplate");
        closeBtn = FindComp<Button>("Panel/CloseBtn");
        confirmBtn = FindComp<Button>("Panel/ConfirmBtn");
        confirmLabel = FindComp<TMP_Text>("Panel/ConfirmBtn/Label");
        if (titleText == null || tipText == null || content == null || cellTemplate == null || closeBtn == null || confirmBtn == null)
            GameLog.Error("GiftBoxPanelControl 预制体缺少控件: Panel/Title|Tip|Content|CellTemplate|CloseBtn|ConfirmBtn");
        if (closeBtn != null)
        {
            closeBtn.onClick.RemoveAllListeners();
            closeBtn.onClick.AddListener(OnCloseClick);
        }
        if (confirmBtn != null)
        {
            confirmBtn.onClick.RemoveAllListeners();
            confirmBtn.onClick.AddListener(OnConfirmClick);
            confirmBtn.gameObject.SetActive(false);
        }
        if (cellTemplate != null)
            cellTemplate.gameObject.SetActive(false);
    }

    private T FindComp<T>(string path) where T : Component
    {
        var t = transform.Find(path);
        if (t == null)
            return null;
        return t.GetComponent<T>();
    }

    /// <summary>打开礼盒面板：按礼盒配置生成候选/展示内容</summary>
    public void ShowGiftBox(int pid, int boxItemId, Action onClosed)
    {
        BindControls();
        this.pid = pid;
        this.boxItemId = boxItemId;
        this.onClosed = onClosed;
        hoverIndex = -1;
        if (content == null || cellTemplate == null)
            return;

        if (!ItemConfig.HasConfig(boxItemId))
        {
            GameLog.Error($"GiftBoxPanelControl.ShowGiftBox: 礼盒配置不存在 itemId={boxItemId}");
            return;
        }
        var spec = GiftBoxManager.GetSpec(boxItemId);
        if (spec == null)
            return;
        var player = GameManager.Instance.GetPlayer(pid);
        if (player == null || !GiftBoxManager.CanOpenByLevel(player, boxItemId))
        {
            GameLog.Warn($"GiftBoxPanelControl.ShowGiftBox: 玩家{pid}等级不足，无法开启礼盒{boxItemId}");
            ClosePanel();
            return;
        }

        mode = spec.Mode;
        selectedChoiceId = 0;
        var boxCfg = ItemConfig.GetConfig(boxItemId);
        if (titleText != null)
            titleText.text = boxCfg.Name;
        if (confirmBtn != null)
        {
            confirmBtn.gameObject.SetActive(true);
            if (confirmLabel != null)
                confirmLabel.text = mode == GiftBoxMode.Choice ? "确定" : "领取";
        }
        BuildCells();
    }

    // 生成格子（从 prefab 模板实例化数据项，按网格居中排布）
    private void BuildCells()
    {
        for (int i = content.childCount - 1; i >= 0; i--)
            Destroy(content.GetChild(i).gameObject);
        cellRects.Clear();
        cellTargets.Clear();

        if (mode == GiftBoxMode.Choice)
        {
            foreach (int choiceId in GiftBoxManager.GetChoices(boxItemId))
                cellTargets.Add(new GiftBoxEntry { IsHero = false, Id = choiceId });
        }
        else
        {
            cellTargets.AddRange(GiftBoxManager.GetEntries(boxItemId));
        }

        // 展示型礼盒的纯文本奖励（金币/经验/刷新）不占格子，追加到提示行
        var textLines = new List<string>();
        var displayTargets = new List<GiftBoxEntry>();
        foreach (var t in cellTargets)
        {
            if (!t.IsHero && t.Id <= 0)
            {
                if (!string.IsNullOrEmpty(t.Text))
                    textLines.Add(t.Text);
            }
            else
            {
                displayTargets.Add(t);
            }
        }

        if (tipText != null)
        {
            string baseTip = mode == GiftBoxMode.Choice
                ? "点击选择1件奖励，再点「确定」领取；关闭后可在背包中再次打开"
                : "确认领取以下奖励；关闭后可在背包中再次打开";
            tipText.text = textLines.Count > 0 ? baseTip + "（" + string.Join("，", textLines) + "）" : baseTip;
        }

        int n = displayTargets.Count;
        if (n <= 0)
        {
            cellTargets.Clear();
            return;
        }

        cellTargets.Clear();
        cellTargets.AddRange(displayTargets);

        int cols = Mathf.Min(GridColumns, n);
        int rows = (n + cols - 1) / cols;
        float totalHeight = rows * CellHeight + (rows - 1) * GapY;
        float yTop = totalHeight * 0.5f - CellHeight * 0.5f;

        for (int i = 0; i < n; i++)
        {
            int row = i / cols;
            int col = i % cols;
            int rowStart = row * cols;
            int rowCount = Mathf.Min(cols, n - rowStart);
            float rowWidth = rowCount * CellWidth + (rowCount - 1) * GapX;
            float x = -rowWidth * 0.5f + CellWidth * 0.5f + col * (CellWidth + GapX);
            float y = yTop - row * (CellHeight + GapY);

            var cell = Instantiate(cellTemplate, content);
            cell.gameObject.SetActive(true);
            cell.anchoredPosition = new Vector2(x, y);
            cell.sizeDelta = new Vector2(CellWidth, CellHeight);
            BindCell(cell, cellTargets[i]);
            cellRects.Add(cell);
        }
        ApplyChoiceSelection();
    }

    private void BindCell(RectTransform cell, GiftBoxEntry entry)
    {
        var iconT = cell.Find("Icon");
        var iconImg = iconT != null ? iconT.GetComponent<Image>() : null;
        var nameT = cell.Find("Name");
        var nameText = nameT != null ? nameT.GetComponent<TMP_Text>() : null;

        if (entry.IsHero)
        {
            // 英雄卡：头像取 SkinsBig，名称深色（浅色按钮底）
            var heroCfg = HeroConfig.GetConfig(entry.Id);
            if (iconImg != null)
            {
                var sprite = Resources.Load<Sprite>("Textures/SkinsBig/" + heroCfg.Icon);
                if (sprite == null)
                    GameLog.Error($"GiftBoxPanelControl 英雄头像缺失: Textures/SkinsBig/{heroCfg.Icon}");
                iconImg.sprite = sprite;
            }
            if (nameText != null)
            {
                nameText.text = heroCfg.Name;
                nameText.color = SysColor.Theme.ButtonLightBgText;
            }
        }
        else
        {
            var cfg = ItemConfig.GetConfig(entry.Id);
            if (iconImg != null)
                iconImg.sprite = ItemIconLoader.Load(cfg.Icon);
            if (nameText != null)
            {
                nameText.text = cfg.Name;
                nameText.color = SysColor.Theme.ButtonLightBgText;
            }
        }

        var btn = cell.GetComponent<Button>();
        if (btn != null)
        {
            btn.onClick.RemoveAllListeners();
            if (mode == GiftBoxMode.Choice)
            {
                btn.interactable = true;
                int choiceId = entry.Id;
                btn.onClick.AddListener(() => OnChoiceSelect(choiceId));
            }
            else
            {
                btn.interactable = false; // 展示型仅悬停看 tips，点底部「领取」统一发放
            }
        }
    }

    // 点击候选：仅选中高亮，点底部「确定」才消耗礼盒并发放
    private void OnChoiceSelect(int choiceItemId)
    {
        GameManager.Instance.PlaySound("Sounds/click");
        selectedChoiceId = choiceItemId;
        ApplyChoiceSelection();
    }

    // 刷新候选格底色：选中项暖金高亮，其余默认白
    private void ApplyChoiceSelection()
    {
        for (int i = 0; i < cellRects.Count; i++)
        {
            if (cellRects[i] == null)
                continue;
            var img = cellRects[i].GetComponent<Image>();
            if (img == null)
                continue;
            bool selected = selectedChoiceId != 0 && i < cellTargets.Count && cellTargets[i].Id == selectedChoiceId;
            img.color = selected ? SysColor.Theme.StartOptionSelected : Color.white;
        }
    }

    // 点击底部按钮：候选型校验已选并消耗礼盒发放所选道具；展示型发放全部展示奖励；发放的道具飞向背包道具栏
    private void OnConfirmClick()
    {
        GameManager.Instance.PlaySound("Sounds/click");
        var player = GameManager.Instance.GetPlayer(pid);
        var gainedItemIds = new List<int>();
        if (mode == GiftBoxMode.Choice)
        {
            if (selectedChoiceId == 0)
            {
                SystemTip.Show("请先选择1件奖励");
                return;
            }
            if (!GiftBoxManager.TryOpenGiftBox(player, boxItemId, selectedChoiceId))
            {
                SystemTip.Show("礼盒已不存在或选择无效");
                return;
            }
            gainedItemIds.Add(selectedChoiceId);
        }
        else
        {
            if (!GiftBoxManager.TryConfirmRevealBox(player, boxItemId))
            {
                SystemTip.Show("礼盒已不存在或尚未满足开启条件");
                return;
            }
            foreach (var entry in GiftBoxManager.GetEntries(boxItemId))
            {
                if (!entry.IsHero && entry.Id > 0)
                    gainedItemIds.Add(entry.Id);
            }
        }
        PlayOpenSound();
        GameManager.Instance.SaveToFile();
        ClosePanel();
        // 发放的道具飞向背包道具栏，飞完后刷新背包显示新道具
        PanelManager.Instance.PlayItemsFlyToBag(gainedItemIds);
    }

    private void PlayOpenSound()
    {
        var boxCfg = ItemConfig.GetConfig(boxItemId);
        if (boxCfg != null && !string.IsNullOrEmpty(boxCfg.UseSound))
            GameManager.Instance.PlaySound("Sounds/" + boxCfg.UseSound);
    }

    private void OnCloseClick()
    {
        GameManager.Instance.PlaySound("Sounds/click");
        ClosePanel();
    }

    // 关闭面板（不消耗礼盒）
    private void ClosePanel()
    {
        hoverIndex = -1;
        PanelManager.Instance.GetTooltip<BaseTooltip>()?.HideTooltip();
        PanelManager.Instance.HideGiftBox();
        var cb = onClosed;
        onClosed = null;
        cb?.Invoke();
    }

    // 鼠标悬停格子：道具显示 TooltipItem（装备属性/技能/描述），英雄显示 TooltipHero
    private void Update()
    {
        if (cellRects.Count == 0)
            return;
        int hover = -1;
        for (int i = 0; i < cellRects.Count; i++)
        {
            if (cellRects[i] == null)
                continue;
            if (RectTransformUtility.RectangleContainsScreenPoint(cellRects[i], Input.mousePosition, WorldManager.Instance.uiCamera))
            {
                hover = i;
                break;
            }
        }
        if (hover == hoverIndex)
            return;
        hoverIndex = hover;
        if (hover < 0 || hover >= cellTargets.Count)
        {
            PanelManager.Instance.GetTooltip<BaseTooltip>()?.HideTooltip();
            return;
        }
        var target = cellTargets[hover];
        if (target.IsHero)
        {
            var player = GameManager.Instance.GetPlayer(pid);
            if (player == null)
                return;
            var heroCfg = HeroConfig.GetConfig(target.Id);
            var friendInfo = ConfigManager.GetHeroFriendInfo(target.Id);
            PanelManager.Instance.GetTooltip<TooltipHero>()?.ShowTooltip(ConfigManager.GetHeroSkillConfigs(heroCfg, player), friendInfo, target.Id, player);
        }
        else if (target.Id > 0)
        {
            PanelManager.Instance.GetTooltip<TooltipItem>()?.ShowTooltip(target.Id);
        }
    }

    private void OnDisable()
    {
        hoverIndex = -1;
    }
}
