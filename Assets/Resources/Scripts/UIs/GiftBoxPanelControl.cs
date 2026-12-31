using System;
using System.Collections.Generic;
using CommonConfig;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// 礼盒面板（GameGiftBoxPanel.prefab，由 PanelManager.ShowGiftBox / ShowDivinationReveal / ShowDivinationChoice 运行时挂载本组件）：
// - 候选选择型（装备礼盒/工匠礼盒/羁绊礼盒）：展示候选格，按住格子显示道具 Tooltip（松开隐藏），点击选中高亮，点底部「确定」消耗礼盒并发放；
// - 直接选择型（占卜工匠奖励）：展示候选成装，点击选中高亮，点底部「确定」直接发放所选道具（不消耗礼盒）；
// - 结果展示型（占卜奖励弹窗）：展示掷出的英雄卡/道具（可混合），按住显示 Tooltip，点「确认领取」发放；
// 三种模式均显示右上角关闭按钮：候选选择型关闭=取消（不消耗礼盒，可稍后在背包再次点击打开）；占卜展示/直选关闭=领取后关闭（等同确认）。
public class GiftBoxPanelControl : MonoBehaviour
{
    private const int GridColumns = 8;      // 每行候选格数量（装备礼盒 36 件成装 → 5 行；Content 宽 1400 可容纳 8×162.5+7×10=1370）
    private const float CellWidth = 162.5f;   // 候选格宽
    private const float CellHeight = 156.25f; // 候选格高
    private const float GapX = 10f;         // 列间距
    private const float GapY = 6f;          // 行间距（5 行 = 5×156.25+4×6 = 805.25 ≤ Content 高 806）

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
    private Action onConfirm; // 结果展示型：点「确认领取」时执行的发放回调
    private List<GiftBoxEntry> revealEntries; // 结果展示型：外部传入的展示条目
    private GiftBoxMode mode;
    private readonly List<GiftBoxEntry> cellTargets = new List<GiftBoxEntry>(); // 与 cellRects 一一对应
    private readonly List<RectTransform> cellRects = new List<RectTransform>();
    private readonly List<int> cellQualities = new List<int>(); // 与 cellRects 一一对应：英雄/道具品质（决定格子底色）
    private int hoverIndex = -1;
    private bool holdingTip; // 按住格子显示 Tooltip 中（松开隐藏）
    private int selectedChoiceId; // 候选选择型礼盒当前选中的道具Id（0=未选）
    private List<int> directChoices; // 直接选择型：候选道具Id列表
    private Action<int> directOnConfirm; // 直接选择型：点「确定」时回传所选道具Id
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
        if (titleText == null || content == null || cellTemplate == null || closeBtn == null || confirmBtn == null)
            GameLog.Error("GiftBoxPanelControl 预制体缺少控件: Panel/Title|Content|CellTemplate|CloseBtn|ConfirmBtn");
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

    /// <summary>打开礼盒面板：按礼盒配置生成候选内容（候选选择型）</summary>
    public void ShowGiftBox(int pid, int boxItemId, Action onClosed)
    {
        BindControls();
        this.pid = pid;
        this.boxItemId = boxItemId;
        this.onClosed = onClosed;
        onConfirm = null;
        revealEntries = null;
        directChoices = null;
        directOnConfirm = null;
        hoverIndex = -1;
        holdingTip = false;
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
        if (closeBtn != null)
            closeBtn.gameObject.SetActive(true);
        if (confirmBtn != null)
        {
            confirmBtn.gameObject.SetActive(true);
            if (confirmLabel != null)
                confirmLabel.text = "确定";
        }
        BuildCells();
    }

    /// <summary>打开结果展示弹窗（占卜奖励复用）：展示掷出的英雄/道具条目，隐藏关闭按钮，只能点「确认领取」执行 onConfirm</summary>
    public void ShowReveal(int pid, string title, string tip, List<GiftBoxEntry> entries, Action onConfirm)
    {
        BindControls();
        this.pid = pid;
        boxItemId = 0;
        onClosed = null;
        this.onConfirm = onConfirm;
        revealEntries = entries ?? new List<GiftBoxEntry>();
        directChoices = null;
        directOnConfirm = null;
        mode = GiftBoxMode.Reveal;
        hoverIndex = -1;
        holdingTip = false;
        selectedChoiceId = 0;
        if (content == null || cellTemplate == null)
            return;

        if (titleText != null)
            titleText.text = title;
        if (tipText != null)
            tipText.text = tip;
        if (closeBtn != null)
            closeBtn.gameObject.SetActive(true);
        if (confirmBtn != null)
        {
            confirmBtn.gameObject.SetActive(true);
            if (confirmLabel != null)
                confirmLabel.text = "确认领取";
        }
        BuildCells();
    }

    /// <summary>打开直接选择弹窗（占卜工匠奖励）：从候选成装中任选1件，点「确定」直接执行 onConfirm(所选道具Id)，不消耗礼盒</summary>
    public void ShowDirectChoice(int pid, string title, string tip, List<int> choices, Action<int> onConfirm)
    {
        BindControls();
        this.pid = pid;
        boxItemId = 0;
        onClosed = null;
        this.onConfirm = null;
        revealEntries = null;
        directChoices = choices;
        directOnConfirm = onConfirm;
        mode = GiftBoxMode.DirectChoice;
        hoverIndex = -1;
        holdingTip = false;
        selectedChoiceId = 0;
        if (content == null || cellTemplate == null)
            return;
        if (directChoices == null || directChoices.Count == 0)
        {
            GameLog.Error($"GiftBoxPanelControl.ShowDirectChoice: 候选列表为空 pid={pid}");
            ClosePanel();
            return;
        }

        if (titleText != null)
            titleText.text = title;
        if (tipText != null)
            tipText.text = tip;
        if (closeBtn != null)
            closeBtn.gameObject.SetActive(true);
        if (confirmBtn != null)
        {
            confirmBtn.gameObject.SetActive(true);
            if (confirmLabel != null)
                confirmLabel.text = "确定";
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
        cellQualities.Clear();

        if (mode == GiftBoxMode.Choice)
        {
            foreach (int choiceId in GiftBoxManager.GetChoices(boxItemId))
                cellTargets.Add(new GiftBoxEntry { IsHero = false, Id = choiceId });
        }
        else if (mode == GiftBoxMode.DirectChoice)
        {
            if (directChoices != null)
            {
                foreach (int choiceId in directChoices)
                    cellTargets.Add(new GiftBoxEntry { IsHero = false, Id = choiceId });
            }
        }
        else if (revealEntries != null)
        {
            cellTargets.AddRange(revealEntries);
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

        if (tipText != null && mode == GiftBoxMode.Choice)
        {
            string baseTip = "点击选择1件奖励，再点「确定」领取；关闭后可在背包中再次打开";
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
            cellQualities.Add(GetEntryQuality(cellTargets[i]));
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
            // 英雄卡：头像取 Skins，名称深色（浅色按钮底）
            var heroCfg = HeroConfig.GetConfig(entry.Id);
            if (iconImg != null)
            {
                var sprite = Resources.Load<Sprite>("Textures/Skins/" + heroCfg.Icon);
                if (sprite == null)
                    GameLog.Error($"GiftBoxPanelControl 英雄头像缺失: Textures/Skins/{heroCfg.Icon}");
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
            if (mode == GiftBoxMode.Choice || mode == GiftBoxMode.DirectChoice)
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

    // 条目品质（英雄取 HeroScenario.GetQuality，道具取 ItemConfig.Quality）
    private static int GetEntryQuality(GiftBoxEntry entry)
    {
        if (entry.IsHero)
        {
            var heroCfg = HeroConfig.GetConfig(entry.Id);
            return heroCfg != null ? HeroScenario.GetQuality(heroCfg) : 1;
        }
        if (entry.Id > 0)
        {
            var cfg = ItemConfig.GetConfig(entry.Id);
            return cfg != null ? cfg.Quality : 1;
        }
        return 1;
    }

    // 刷新候选格底色：跟随英雄/道具品质色，选中项暖金高亮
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
            int quality = i < cellQualities.Count ? cellQualities[i] : 1;
            img.color = selected ? SysColor.Theme.StartOptionSelected : SysColor.GetQualityColor(quality);
        }
    }

    // 点击底部按钮：候选型校验已选并消耗礼盒发放所选道具；结果展示型执行确认回调发放；发放的道具飞向背包道具栏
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
            PlayOpenSound();
        }
        else if (mode == GiftBoxMode.DirectChoice)
        {
            if (selectedChoiceId == 0)
            {
                SystemTip.Show("请先选择1件奖励");
                return;
            }
            var cb = directOnConfirm;
            directOnConfirm = null;
            if (cb == null)
            {
                GameLog.Warn("GiftBoxPanelControl.OnConfirmClick: 直接选择型缺少确认回调");
                ClosePanel();
                return;
            }
            cb.Invoke(selectedChoiceId);
            gainedItemIds.Add(selectedChoiceId);
            GameManager.Instance.PlaySound("Sounds/equip");
        }
        else
        {
            var cb = onConfirm;
            onConfirm = null;
            if (cb == null)
            {
                GameLog.Warn("GiftBoxPanelControl.OnConfirmClick: 结果展示型缺少确认回调");
                ClosePanel();
                return;
            }
            cb.Invoke();
            foreach (var entry in cellTargets)
            {
                if (entry != null && !entry.IsHero && entry.Id > 0)
                    gainedItemIds.Add(entry.Id);
            }
        }
        GameManager.Instance.SaveToFile();
        ClosePanel();
        // 发放的道具飞向背包道具栏，飞完后刷新背包显示新道具
        PanelManager.Instance.PlayItemsFlyToBag(gainedItemIds);
    }

    private void PlayOpenSound()
    {
        if (boxItemId <= 0)
            return;
        var boxCfg = ItemConfig.GetConfig(boxItemId);
        if (boxCfg != null && !string.IsNullOrEmpty(boxCfg.UseSound))
            GameManager.Instance.PlaySound("Sounds/" + boxCfg.UseSound);
    }

    // 关闭按钮：候选选择型=取消（不消耗礼盒）；占卜展示/直选=领取后关闭（等同确认按钮，避免丢弃奖励）
    private void OnCloseClick()
    {
        GameManager.Instance.PlaySound("Sounds/click");
        if (mode == GiftBoxMode.Choice)
        {
            ClosePanel();
            return;
        }
        OnConfirmClick();
    }

    // 关闭面板
    private void ClosePanel()
    {
        hoverIndex = -1;
        holdingTip = false;
        onConfirm = null;
        revealEntries = null;
        directChoices = null;
        directOnConfirm = null;
        PanelManager.Instance.GetTooltip<BaseTooltip>()?.HideTooltip();
        PanelManager.Instance.HideGiftBox();
        var cb = onClosed;
        onClosed = null;
        cb?.Invoke();
    }

    // 按住格子显示 Tooltip（道具→TooltipItem：装备属性/技能/描述；英雄→TooltipHero），松开隐藏
    private void Update()
    {
        if (cellRects.Count == 0)
            return;
        if (holdingTip)
        {
            if (!Input.GetMouseButton(0))
            {
                holdingTip = false;
                hoverIndex = -1;
                PanelManager.Instance.GetTooltip<BaseTooltip>()?.HideTooltip();
            }
            return;
        }
        if (!Input.GetMouseButtonDown(0))
            return;
        int hit = -1;
        for (int i = 0; i < cellRects.Count; i++)
        {
            if (cellRects[i] == null)
                continue;
            if (RectTransformUtility.RectangleContainsScreenPoint(cellRects[i], Input.mousePosition, WorldManager.Instance.uiCamera))
            {
                hit = i;
                break;
            }
        }
        if (hit < 0 || hit >= cellTargets.Count)
            return;
        var target = cellTargets[hit];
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
        else
        {
            return;
        }
        hoverIndex = hit;
        holdingTip = true;
    }

    private void OnDisable()
    {
        hoverIndex = -1;
        holdingTip = false;
    }
}
