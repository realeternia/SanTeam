using System.Collections.Generic;
using CommonConfig;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 场外科技树面板：静态布局来自 Resources/Prefabs/UIs/StudentTalentPanel.prefab（可在 Inspector 微调），
/// 动态节点、连线、浮动详情 tips 仍由代码生成。由背包“世界”页签的科技树按钮打开，覆盖全屏。
/// </summary>
public class StudentTalentPanelControl : MonoBehaviour
{
    // 运行时创建的通用 Sprite（白色方块 / 圆形 / 箭头），全局缓存
    private static Sprite whiteSprite;
    private static Sprite circleSprite;
    private static Sprite arrowSprite;

    // 节点尺寸：宽 > 高，形成偏椭圆的圆节点
    private const float NodeWidth = 160f;
    private const float NodeHeight = 100f;
    // 箭头尺寸
    private const float ArrowLength = 28f;
    private const float ArrowHeight = 20f;

    // 科技点亮特效：EffectUI/Open_GiftBox_FX_2，点亮成功后在对应格子上播放
    private const string UnlockFxPath = "Prefabs/EffectUI/Open_GiftBox_FX_2";
    private const float UnlockFxAuthorSize = 2.5f; // 特效预制体原始直径（画布单位）
    private const float UnlockFxDuration = 3f;     // 播完自动销毁

    private PlayerInfo player;

    // 以下引用会在生成 prefab 时序列化，便于在 Inspector 里微调布局
    [SerializeField] private TMP_Text textTemplate;
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private RectTransform content;
    [SerializeField] private TMP_Text techInfoText;
    [SerializeField] private TMP_Text detailNameText;
    [SerializeField] private TMP_Text detailDescText;
    [SerializeField] private Button actionBtn;
    [SerializeField] private TMP_Text actionLabel;
    [SerializeField] private Button closeBtn;
    [SerializeField] private Button zoomInBtn;
    [SerializeField] private Button zoomOutBtn;

    public Button GmAddTechPointBtn;
    public Button GmClearTechPointBtn;
    private bool buttonsBound;

    private int selectedId;
    private Dictionary<int, Outline> nodeOutlines = new Dictionary<int, Outline>();
    private float graphWidth;
    private float graphHeight;
    private float zoom = 1f;
    private bool graphCentered;
    // 节点详情改成跟随节点显示的 tips，默认隐藏
    private GameObject detailPanelObj;
    private RectTransform detailPanelRt;
    private GameObject detailBlocker;

    /// <summary>PanelManager 打开面板时调用</summary>
    public void OnShow()
    {
        player = GameManager.Instance != null ? GameManager.Instance.GetPlayer(0) : null;
        BindButtons();
        SetupDetailPanel();
        ExpandGraph();
        OverlayHeaderOnGraph();
        RefreshAll();
        HideDetail();
    }

    public void OnHide()
    {
        HideDetail();
        // 离开星图时清掉未关闭的考试覆盖层
        var quizzes = GetComponentsInChildren<StudentQuizView>(true);
        for (int i = 0; i < quizzes.Length; i++)
        {
            if (quizzes[i] != null)
                Destroy(quizzes[i].gameObject);
        }
    }

    private void BindButtons()
    {
        if (buttonsBound)
            return;
        buttonsBound = true;
        if (closeBtn != null) closeBtn.onClick.AddListener(Close);
        if (zoomInBtn != null) zoomInBtn.onClick.AddListener(() => ChangeZoom(0.15f));
        if (zoomOutBtn != null) zoomOutBtn.onClick.AddListener(() => ChangeZoom(-0.15f));
        if (actionBtn != null) actionBtn.onClick.AddListener(OnActionClick);

        // GM 按钮仅在调试构建（含编辑器）中显示
        if (GmAddTechPointBtn != null)
        {
            GmAddTechPointBtn.onClick.AddListener(OnGmAddTechPoint);
            GmAddTechPointBtn.gameObject.SetActive(Debug.isDebugBuild);
        }
        if (GmClearTechPointBtn != null)
        {
            GmClearTechPointBtn.onClick.AddListener(OnGmClearTechPoint);
            GmClearTechPointBtn.gameObject.SetActive(Debug.isDebugBuild);
        }

        // 旧 prefab 里可能保存了字体不支持的“＋/－”，运行时统一改成 ASCII
        SetButtonLabel(zoomInBtn, "+");
        SetButtonLabel(zoomOutBtn, "-");
    }

    private static void SetButtonLabel(Button btn, string text)
    {
        if (btn == null)
            return;
        var label = btn.GetComponentInChildren<TMP_Text>();
        if (label != null)
            label.text = text;
    }

    /// <summary>GM：每次点击增加 50 科技点</summary>
    private void OnGmAddTechPoint()
    {
        StudentManager.AddTechPoints(50);
        RefreshTop();
        UpdateDetail();
        GameLog.Info("GM：科技点 +50，当前 " + StudentManager.TechPoints);
    }

    /// <summary>GM：清空已学科技并重置科技点</summary>
    private void OnGmClearTechPoint()
    {
        StudentManager.ResetTalents();
        selectedId = 0;
        RefreshAll();
        HideDetail();
    }

    private void ChangeZoom(float delta)
    {
        zoom = Mathf.Clamp(zoom + delta, 0.6f, 1.8f);
        if (content != null)
            content.localScale = new Vector3(zoom, zoom, 1f);
    }

    private void RefreshAll()
    {
        if (content == null)
            return;
        RefreshTop();
        RebuildGraph();
        UpdateDetail();
    }

    private void RefreshTop()
    {
        if (techInfoText == null)
            return;
        techInfoText.text = string.Format("科技点 {0,3}", StudentManager.TechPoints);
    }

    private void RebuildGraph()
    {
        if (content == null)
            return;

        // 图尺寸按配置坐标实时计算（prefab 里的 content 尺寸可能为空，运行时必须重算）
        float maxX = 0f, maxY = 0f;
        foreach (var cfg in StudentTalentConfig.ConfigList)
        {
            if (cfg == null)
                continue;
            if (cfg.PosX > maxX) maxX = cfg.PosX;
            if (cfg.PosY > maxY) maxY = cfg.PosY;
        }
        graphWidth = Mathf.Max(400f, maxX + 220f);
        graphHeight = Mathf.Max(400f, maxY + 220f);
        content.sizeDelta = new Vector2(graphWidth, graphHeight);

        // 首次打开时居中显示核心节点，之后保留玩家拖拽位置
        float hPos = graphCentered && scroll != null ? scroll.horizontalNormalizedPosition : 0.5f;
        float vPos = graphCentered && scroll != null ? scroll.verticalNormalizedPosition : 0.5f;

        for (int i = content.childCount - 1; i >= 0; i--)
        {
            var child = content.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
        nodeOutlines.Clear();

        // 先画连线（在节点下层）
        foreach (var cfg in StudentTalentConfig.ConfigList)
        {
            if (cfg == null || string.IsNullOrEmpty(cfg.Prerequisites))
                continue;
            foreach (int preId in ParseIds(cfg.Prerequisites))
            {
                if (!StudentTalentConfig.HasConfig(preId))
                    continue;
                var pre = StudentTalentConfig.GetConfig(preId);
                bool active = StudentManager.IsUnlocked(preId) && StudentManager.IsUnlocked(cfg.Id);
                Color color = active ? SysColor.Tech.GetCategoryColor(cfg.Category) : SysColor.Tech.LockedColor;
                CreateLine(new Vector2(pre.PosX, pre.PosY), new Vector2(cfg.PosX, cfg.PosY), color, cfg.Shape == 2);
            }
        }

        // 再画节点（在上层）
        foreach (var cfg in StudentTalentConfig.ConfigList)
        {
            if (cfg == null)
                continue;
            CreateNode(cfg);
        }

        if (scroll != null)
        {
            scroll.horizontalNormalizedPosition = Mathf.Clamp01(hPos);
            scroll.verticalNormalizedPosition = Mathf.Clamp01(vPos);
        }
        graphCentered = true;
    }

    private void CreateLine(Vector2 from, Vector2 to, Color color, bool targetSquare)
    {
        Vector2 dir = to - from;
        float length = dir.magnitude;
        if (length <= 0.01f)
            return;

        Vector2 unit = dir / length;
        float edge = targetSquare ? GetSquareEdge(unit) : GetEllipseEdge(unit);
        Vector2 tip = to - unit * (edge + 2f);
        Vector2 lineEnd = tip - unit * ArrowLength;
        Vector2 lineDir = lineEnd - from;
        float lineLength = lineDir.magnitude;
        if (lineLength <= 1f)
            return;

        float angle = Mathf.Atan2(lineDir.y, lineDir.x) * Mathf.Rad2Deg;
        var line = new GameObject("Line", typeof(RectTransform), typeof(Image));
        line.transform.SetParent(content, false);
        var rt = line.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = from + lineDir * 0.5f;
        rt.sizeDelta = new Vector2(lineLength, 5f);
        rt.localRotation = Quaternion.Euler(0f, 0f, angle);

        var img = line.GetComponent<Image>();
        img.sprite = GetWhiteSprite();
        img.color = color;
        img.raycastTarget = false;

        CreateArrow(tip, unit, angle, color);
    }

    private void CreateArrow(Vector2 tip, Vector2 unit, float angle, Color color)
    {
        var arrow = new GameObject("Arrow", typeof(RectTransform), typeof(Image));
        arrow.transform.SetParent(content, false);
        var rt = arrow.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = tip - unit * (ArrowLength * 0.5f);
        rt.sizeDelta = new Vector2(ArrowLength, ArrowHeight);
        rt.localRotation = Quaternion.Euler(0f, 0f, angle);

        var img = arrow.GetComponent<Image>();
        img.sprite = GetArrowSprite();
        img.color = color;
        img.raycastTarget = false;
    }

    private static float GetEllipseEdge(Vector2 unit)
    {
        float a = unit.x / (NodeWidth * 0.5f);
        float b = unit.y / (NodeHeight * 0.5f);
        return 1f / Mathf.Sqrt(a * a + b * b);
    }

    private static float GetSquareEdge(Vector2 unit)
    {
        float tx = Mathf.Abs(unit.x) > 0.0001f ? (NodeWidth * 0.5f) / Mathf.Abs(unit.x) : float.MaxValue;
        float ty = Mathf.Abs(unit.y) > 0.0001f ? (NodeHeight * 0.5f) / Mathf.Abs(unit.y) : float.MaxValue;
        return Mathf.Min(tx, ty);
    }

    private void CreateNode(StudentTalentConfig cfg)
    {
        bool unlocked = StudentManager.IsUnlocked(cfg.Id);

        var node = new GameObject("Node_" + cfg.Id, typeof(RectTransform), typeof(Image), typeof(Button));
        node.transform.SetParent(content, false);
        var rt = node.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(cfg.PosX, cfg.PosY);
        rt.sizeDelta = new Vector2(NodeWidth, NodeHeight);

        var img = node.GetComponent<Image>();
        img.sprite = cfg.Shape == 2 ? GetWhiteSprite() : GetCircleSprite();
        img.preserveAspect = false;
        img.raycastTarget = true;
        Color baseColor = cfg.Shape == 2 ? SysColor.Tech.EquipmentColor : SysColor.Tech.GetCategoryColor(cfg.Category);
        // 是否已学只用颜色区分：已学显示分类/装备色，未学（含未学图纸）统一灰色
        img.color = unlocked ? baseColor : SysColor.Tech.LockedColor;

        var btn = node.GetComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.None;
        int id = cfg.Id;
        btn.onClick.AddListener(() =>
        {
            if (GameManager.Instance != null)
                GameManager.Instance.PlaySound("Sounds/click");
            SelectNode(id);
        });

        // 职业节点：左侧职业图标 + 右侧属性名（如 车图标 + 攻击）
        // 图纸节点：左侧道具图标 + 右侧“图纸”；其它节点仍显示名称
        bool isJobNode = cfg.Shape == 1 && cfg.TargetType == 1 && !string.IsNullOrEmpty(cfg.TargetValue);
        if (isJobNode)
        {
            CreateIconTextContent(node.transform, GetJobIcon(cfg.TargetValue), GetAttrDisplayName(cfg.EffectAttr));
        }
        else if (cfg.Shape == 2)
        {
            CreateIconTextContent(node.transform, GetItemIcon(cfg.ItemId), "图纸");
        }
        else
        {
            var nameText = MakeText(node.transform, "Name", cfg.Name, 28, Color.white, TextAlignmentOptions.Center);
            Place(nameText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(NodeWidth - 16f, NodeHeight - 20f));
        }

        // 贵节点（非攻击/生命/护甲属性）与方形图纸节点常驻暗金色描边，便于识别
        if (cfg.Shape == 2 || (cfg.Shape == 1 && !string.IsNullOrEmpty(cfg.EffectAttr) && cfg.EffectAttr != "atk" && cfg.EffectAttr != "hp" && cfg.EffectAttr != "armor"))
        {
            var border = node.AddComponent<Outline>();
            border.effectColor = SysColor.Tech.EliteBorderColor;
            border.effectDistance = new Vector2(3f, -3f);
        }

        // 选中高亮：Outline 由 SelectNode 控制
        var outline = node.AddComponent<Outline>();
        outline.effectColor = Color.white;
        outline.effectDistance = new Vector2(3f, -3f);
        outline.enabled = false;
        nodeOutlines[cfg.Id] = outline;
    }

    /// <summary>节点内容：左侧图标 + 右侧文本（职业节点=职业图标+属性名；图纸节点=道具图标+“图纸”）。</summary>
    private void CreateIconTextContent(Transform parent, Sprite icon, string label)
    {
        if (icon != null)
        {
            var iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(parent, false);
            var iconRt = iconObj.GetComponent<RectTransform>();
            iconRt.anchorMin = iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = new Vector2(-44f, 0f);
            iconRt.sizeDelta = new Vector2(48f, 48f);

            var iconImg = iconObj.GetComponent<Image>();
            iconImg.sprite = icon;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
        }
        else
        {
            GameLog.Warn("StudentTalentPanelControl: 科技节点图标缺失 " + label);
        }

        var labelText = MakeText(parent, "Label", label, 26, Color.white, TextAlignmentOptions.Center);
        Place(labelText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(28f, 0f), new Vector2(76f, NodeHeight - 20f));
    }

    /// <summary>职业图标：职业技能 Icon → Textures/SkillPic。</summary>
    private static Sprite GetJobIcon(string jobName)
    {
        var jobCfg = ConfigManager.GetJobConfig(jobName);
        if (jobCfg == null)
            return null;
        var skillCfg = ConfigManager.GetSkillConfig(jobCfg.NameS, 1);
        if (skillCfg == null || string.IsNullOrEmpty(skillCfg.Icon))
            return null;
        return Resources.Load<Sprite>("Textures/SkillPic/" + skillCfg.Icon);
    }

    /// <summary>图纸节点的道具图标：ItemConfig.Icon。</summary>
    private static Sprite GetItemIcon(int itemId)
    {
        var itemCfg = ItemConfig.GetConfig(itemId);
        if (itemCfg == null || string.IsNullOrEmpty(itemCfg.Icon))
            return null;
        return ItemIconLoader.Load(itemCfg.Icon);
    }

    /// <summary>属性键转中文名（HeroAttrConfig.Cname），缺失时回退原键。</summary>
    private static string GetAttrDisplayName(string key)
    {
        if (string.IsNullOrEmpty(key))
            return "";
        var cfg = HeroAttrConfig.GetConfigByname(key);
        return cfg != null && !string.IsNullOrEmpty(cfg.Cname) ? cfg.Cname : key;
    }

    // ---------------- 详情 tips ----------------

    private void SelectNode(int id)
    {
        if (!StudentTalentConfig.HasConfig(id))
            return;
        selectedId = id;
        foreach (var kv in nodeOutlines)
        {
            if (kv.Value != null)
                kv.Value.enabled = (kv.Key == selectedId);
        }
        UpdateDetail();
        ShowDetailPanel(id);
    }

    // 详情 tips 的静态布局：浮动面板，默认隐藏
    private void SetupDetailPanel()
    {
        if (detailPanelObj == null && detailNameText != null)
            detailPanelObj = detailNameText.transform.parent.gameObject;
        if (detailPanelObj == null)
            return;

        detailPanelRt = detailPanelObj.GetComponent<RectTransform>();
        if (detailPanelRt == null)
            return;

        // 面板尺寸与子控件布局由 prefab 决定，运行时只负责按节点位置移动面板
        detailPanelRt.anchorMin = new Vector2(0.5f, 0.5f);
        detailPanelRt.anchorMax = new Vector2(0.5f, 0.5f);
        detailPanelRt.pivot = new Vector2(0f, 0.5f);

        detailPanelObj.SetActive(false);
    }

    // 绘制区域铺满面板，四周只留 10px，标题/科技点浮在图上
    private void ExpandGraph()
    {
        if (scroll == null)
            return;
        var graphRt = scroll.transform as RectTransform;
        if (graphRt == null)
            return;
        graphRt.offsetMin = new Vector2(10f, 10f);
        graphRt.offsetMax = new Vector2(-10f, -10f);
    }

    // 标题、科技点、缩放/关闭按钮移到 Graph 之上，避免被节点遮挡
    private void OverlayHeaderOnGraph()
    {
        var title = transform.Find("Title");
        if (title != null)
            title.SetAsLastSibling();
        if (techInfoText != null)
            techInfoText.transform.SetAsLastSibling();
        if (zoomOutBtn != null)
            zoomOutBtn.transform.SetAsLastSibling();
        if (zoomInBtn != null)
            zoomInBtn.transform.SetAsLastSibling();
        if (closeBtn != null)
            closeBtn.transform.SetAsLastSibling();
    }

    private void ShowDetailPanel(int id)
    {
        SetupDetailPanel();
        if (detailPanelObj == null || detailPanelRt == null)
            return;

        CreateDetailBlocker();
        if (detailBlocker != null)
        {
            // 遮罩压到浮动标题之上，点击任意非 tips 区域都能收起
            detailBlocker.transform.SetAsLastSibling();
            detailBlocker.SetActive(true);
        }

        var node = content != null ? content.Find("Node_" + id) as RectTransform : null;
        var parentRt = detailPanelRt.parent as RectTransform;
        float w = detailPanelRt.sizeDelta.x;
        float h = detailPanelRt.sizeDelta.y;

        Vector2 local = Vector2.zero;
        if (node != null && parentRt != null)
            local = parentRt.InverseTransformPoint(node.position);

        float x = local.x + NodeWidth * 0.5f + 16f;
        if (parentRt != null && x + w > parentRt.rect.xMax - 16f)
            x = local.x - NodeWidth * 0.5f - 16f - w;
        float y = local.y;

        if (parentRt != null)
        {
            x = Mathf.Clamp(x, parentRt.rect.xMin + 16f, parentRt.rect.xMax - w - 16f);
            float minY = parentRt.rect.yMin + h * 0.5f + 16f;
            float maxY = parentRt.rect.yMax - 214f - h * 0.5f - 16f;
            if (maxY < minY)
                maxY = minY;
            y = Mathf.Clamp(y, minY, maxY);
        }

        detailPanelRt.anchoredPosition = new Vector2(x, y);
        detailPanelObj.SetActive(true);
        detailPanelObj.transform.SetAsLastSibling();
        // 顶部标题/缩放/关闭按钮始终压在 tips 与遮罩之上，保证可点击
        OverlayHeaderOnGraph();
    }

    private void CreateDetailBlocker()
    {
        if (detailBlocker != null)
            return;
        detailBlocker = new GameObject("DetailBlocker", typeof(RectTransform), typeof(Image), typeof(Button));
        detailBlocker.transform.SetParent(transform, false);
        var rt = detailBlocker.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = new Vector2(0f, -208f);
        var img = detailBlocker.GetComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0.001f);
        img.raycastTarget = true;
        var btn = detailBlocker.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(HideDetail);
        detailBlocker.SetActive(false);
    }

    private void HideDetail()
    {
        if (detailPanelObj != null)
            detailPanelObj.SetActive(false);
        if (detailBlocker != null)
            detailBlocker.SetActive(false);
    }

    private void UpdateDetail()
    {
        if (detailNameText == null)
            return;

        if (selectedId <= 0 || !StudentTalentConfig.HasConfig(selectedId))
        {
            detailNameText.text = "点击节点查看详情";
            detailDescText.text = "圆形节点为永久属性天赋（学会后永久生效）；方形节点为装备图纸，解锁后可带入装备（每局最多3件）。";
            SetAction("");
            return;
        }

        var cfg = StudentTalentConfig.GetConfig(selectedId);
        bool isRoot = cfg.Id == StudentManager.RootTalentId;
        bool unlocked = StudentManager.IsUnlocked(cfg.Id);

        detailNameText.text = isRoot ? cfg.Name + "（起点）" : cfg.Name;
        detailDescText.text = cfg.Des;

        if (isRoot)
        {
            SetAction("");
        }
        else if (cfg.Shape == 2)
        {
            if (!unlocked)
            {
                // 不可点亮时也保持可点击，点击后由 OnActionClick 统一弹出原因提示
                SetAction(string.Format("点亮{0}", cfg.Cost));
            }
            else if (StudentManager.IsEquipClaimed(player, cfg.Id))
            {
                SetAction("本局已领取");
            }
            else
            {
                int claimed = StudentManager.GetClaimedCount(player);
                int slots = StudentManager.GetEquipSlotCount();
                SetAction(string.Format("领取装备（{0}/{1}）", claimed, slots));
            }
        }
        else
        {
            SetAction(unlocked ? "已学会" : string.Format("点亮{0}", cfg.Cost));
        }
    }

    private void SetAction(string label)
    {
        if (actionBtn == null)
            return;
        actionBtn.gameObject.SetActive(!string.IsNullOrEmpty(label));
        actionBtn.interactable = true;
        if (actionLabel != null)
            actionLabel.text = label;
    }

    private void OnActionClick()
    {
        if (selectedId <= 0 || !StudentTalentConfig.HasConfig(selectedId))
            return;

        var cfg = StudentTalentConfig.GetConfig(selectedId);
        if (cfg.Id == StudentManager.RootTalentId)
            return;
        string reason;

        if (cfg.Shape == 2 && StudentManager.IsUnlocked(cfg.Id))
        {
            if (!StudentManager.ClaimEquip(player, cfg, out reason))
            {
                SystemTip.Show(reason);
                return;
            }
            SystemTip.Show("已放入背包，可在背包内装备给武将");
            if (PanelManager.Instance != null)
                PanelManager.Instance.RefreshBagIfOpen();
            RefreshAll();
            return;
        }

        if (!StudentManager.Unlock(cfg, out reason))
        {
            SystemTip.Show(reason);
            return;
        }
        // 点亮成功音效
        if (GameManager.Instance != null)
            GameManager.Instance.PlaySound("Sounds/techfin");
        RefreshAll();
        PlayUnlockFx(cfg.Id);
        // 学习成功后关闭当前详情 tips
        HideDetail();
    }

    /// <summary>点亮成功后在该科技节点（格子）上播放特效</summary>
    private void PlayUnlockFx(int id)
    {
        if (content == null)
            return;
        // RefreshAll 用 Destroy 延迟销毁旧节点，同名的已禁用旧节点当帧仍在 content 下，
        // 新节点最后创建，所以从尾部往前找才是刚重建出来的有效节点
        RectTransform node = null;
        string nodeName = "Node_" + id;
        for (int i = content.childCount - 1; i >= 0; i--)
        {
            var child = content.GetChild(i);
            if (child.name == nodeName)
            {
                node = child as RectTransform;
                break;
            }
        }
        if (node == null)
        {
            GameLog.Warn("StudentTalentPanelControl.PlayUnlockFx: 未找到节点 Node_" + id + "，跳过特效");
            return;
        }

        var prefab = Resources.Load<GameObject>(UnlockFxPath);
        if (prefab == null)
        {
            GameLog.Error("StudentTalentPanelControl.PlayUnlockFx: 特效加载失败 " + UnlockFxPath);
            return;
        }

        var fx = Instantiate(prefab, node);
        // 按格子宽度缩放；略微向相机方向偏移，保证粒子盖在 UI 之上
        float scale = NodeWidth / UnlockFxAuthorSize;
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
        // 提高排序，确保粒子盖在科技树 UI 之上
        foreach (var renderer in fx.GetComponentsInChildren<ParticleSystemRenderer>(true))
            renderer.sortingOrder = 100;

        Destroy(fx, UnlockFxDuration);
    }

    // ---------------- 通用构建工具 ----------------

    private TMP_Text MakeText(Transform parent, string name, string text, int fontSize, Color color, TextAlignmentOptions align)
    {
        TMP_Text t;
        if (textTemplate != null)
        {
            var go = Instantiate(textTemplate.gameObject, parent);
            go.name = name;
            go.SetActive(true);
            t = go.GetComponent<TMP_Text>();
            var fit = go.GetComponent<ContentSizeFitter>();
            if (fit != null)
            {
                if (Application.isPlaying)
                    Destroy(fit);
                else
                    DestroyImmediate(fit);
            }
        }
        else
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            t = go.GetComponent<TMP_Text>();
        }

        if (t == null)
        {
            GameLog.Error("StudentTalentPanelControl.MakeText: 文本模板缺少 TMP_Text，创建空文本占位");
            return null;
        }

        t.rectTransform.localScale = Vector3.one;
        t.rectTransform.localRotation = Quaternion.identity;
        t.text = text;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.enableWordWrapping = true;
        return t;
    }

    private static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        if (rt == null)
            return;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static List<int> ParseIds(string csv)
    {
        var list = new List<int>();
        if (string.IsNullOrEmpty(csv))
            return list;
        string[] parts = csv.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            int id;
            if (int.TryParse(parts[i].Trim(), out id))
                list.Add(id);
        }
        return list;
    }

    private static Sprite GetWhiteSprite()
    {
#if UNITY_EDITOR
        // 编辑器里生成 prefab 时使用内置持久化 Sprite，否则运行时生成的 Sprite 无法被 prefab 保存
        if (!Application.isPlaying)
        {
            var builtin = UnityEditor.AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            if (builtin != null)
                return builtin;
        }
#endif
        if (whiteSprite != null)
            return whiteSprite;
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        var pixels = new Color32[16];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = new Color32(255, 255, 255, 255);
        tex.SetPixels32(pixels);
        tex.Apply();
        whiteSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
        return whiteSprite;
    }

    private static Sprite GetCircleSprite()
    {
        if (circleSprite != null)
            return circleSprite;
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        float radius = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - radius;
                float dy = y + 0.5f - radius;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                // 边缘 1.5px 抗锯齿
                byte alpha = (byte)(Mathf.Clamp01(radius - dist) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        return circleSprite;
    }

    private static Sprite GetArrowSprite()
    {
        if (arrowSprite != null)
            return arrowSprite;

        const int w = 64;
        const int h = 48;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var pixels = new Color32[w * h];
        float halfH = h * 0.5f;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                // 左侧为底边，向右收拢成三角箭头
                float t = Mathf.Clamp01((x + 0.5f) / (w - 1f) - 0.08f) / 0.92f;
                float maxHalf = (1f - t) * (halfH - 2f);
                float dy = Mathf.Abs(y + 0.5f - halfH);
                byte alpha = (byte)(Mathf.Clamp01(maxHalf - dy) * 255f);
                pixels[y * w + x] = new Color32(255, 255, 255, alpha);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        arrowSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        return arrowSprite;
    }

    private void Close()
    {
        if (PanelManager.Instance != null)
            PanelManager.Instance.HideStudentTalent();
        else
            Destroy(gameObject);
    }
}
