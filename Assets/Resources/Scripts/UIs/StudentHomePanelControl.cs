using System;
using System.Text;
using CommonConfig;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 场外主面板（第一页：玩家信息）。由 PanelManager 管理。
/// 展示科技点/等级/最近战绩，左下角提供星图、答题、道具加成等入口。
/// </summary>
public class StudentHomePanelControl : MonoBehaviour
{
    private static Sprite whiteSprite;

    private PlayerInfo player;
    private GameObject bonusOverlay;
    private bool buttonsBound;

    // prefab 生成后可在 Inspector 微调
    [SerializeField] private TMP_Text textTemplate;
    [SerializeField] private TMP_Text techPointsText;
    [SerializeField] private TMP_Text techLevelText;
    [SerializeField] private TMP_Text totalText;
    [SerializeField] private TMP_Text recentText;
    [SerializeField] private Button starMapBtn;
    [SerializeField] private Button quizBtn;
    [SerializeField] private Button bonusBtn;
    [SerializeField] private Button closeBtn;

    public void OnShow()
    {
        player = GameManager.Instance != null ? GameManager.Instance.GetPlayer(0) : null;
        BindButtons();
        RefreshInfo();
    }

    public void OnHide()
    {
        if (bonusOverlay != null)
        {
            Destroy(bonusOverlay);
            bonusOverlay = null;
        }
        // 关闭首页时清掉未关闭的考试覆盖层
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
        if (starMapBtn != null) starMapBtn.onClick.AddListener(OpenStarMap);
        if (quizBtn != null) quizBtn.onClick.AddListener(OpenQuiz);
        if (bonusBtn != null) bonusBtn.onClick.AddListener(ToggleBonusList);
        if (closeBtn != null) closeBtn.onClick.AddListener(() => PanelManager.Instance.HideStudent());
    }

    private void OpenStarMap()
    {
        if (PanelManager.Instance != null)
            PanelManager.Instance.ShowStudentTalent();
    }

    private void OpenQuiz()
    {
        StudentQuizView.Show(transform, textTemplate, RefreshInfo);
    }

    /// <summary>刷新首页信息（科技点/等级/战绩）</summary>
    public void RefreshInfo()
    {
        if (techPointsText != null)
            techPointsText.text = "科技点：" + StudentManager.TechPoints;
        if (techLevelText != null)
            techLevelText.text = string.Format("科技等级：Lv{0}    装备带入槽位：{1}/{2}",
                StudentManager.GetTechLevel(), StudentManager.GetEquipSlotCount(), PlayerInfo.StudentEquipClaimSlots);
        if (totalText != null)
            totalText.text = "累计获得科技点：" + StudentManager.GetTotalTechPointsEarned();
        if (recentText != null)
            recentText.text = BuildRecentText();
    }

    private string BuildRecentText()
    {
        var runs = StudentManager.GetRecentRuns();
        if (runs == null || runs.Count == 0)
            return "最近战绩：暂无";

        var sb = new StringBuilder("最近战绩：");
        for (int i = 0; i < runs.Count; i++)
        {
            var r = runs[i];
            if (r == null)
                continue;
            sb.Append("\n第").Append(r.Rank).Append("名    ").Append(r.Date);
        }
        return sb.ToString();
    }

    // ---------------- 道具加成（星图获得） ----------------

    private void ToggleBonusList()
    {
        if (bonusOverlay != null)
        {
            Destroy(bonusOverlay);
            bonusOverlay = null;
            return;
        }

        bonusOverlay = new GameObject("BonusOverlay", typeof(RectTransform), typeof(Image));
        bonusOverlay.transform.SetParent(transform, false);
        var rt = bonusOverlay.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.SetAsLastSibling();
        var bg = bonusOverlay.GetComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.78f);
        bg.raycastTarget = true;

        var panel = new GameObject("BonusPanel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(bonusOverlay.transform, false);
        var pRt = panel.GetComponent<RectTransform>();
        pRt.anchorMin = pRt.anchorMax = new Vector2(0.5f, 0.5f);
        pRt.pivot = new Vector2(0.5f, 0.5f);
        pRt.sizeDelta = new Vector2(900f, 600f);
        pRt.anchoredPosition = Vector2.zero;
        panel.GetComponent<Image>().color = SysColor.Theme.CellNormal;

        var title = MakeText(panel.transform, "Title", "星图获得的道具加成", 26, Color.white, TextAlignmentOptions.Center);
        Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(840, 44));

        var content = MakeText(panel.transform, "Content", BuildBonusText(), 21, Color.white, TextAlignmentOptions.TopLeft);
        Place(content.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -90), new Vector2(820, 420));

        var close = MakeButton(panel.transform, "BonusClose", "关闭", new Vector2(220, 60), new Vector2(0, 24),
            new Vector2(0.5f, 0), SysColor.Tech.DevelopmentColor, () =>
            {
                Destroy(bonusOverlay);
                bonusOverlay = null;
            }, 24);
        close.transform.SetAsLastSibling();
    }

    private string BuildBonusText()
    {
        var sb = new StringBuilder();
        bool any = false;
        foreach (var cfg in StudentTalentConfig.ConfigList)
        {
            if (cfg == null || cfg.Shape != 2 || !StudentManager.IsUnlocked(cfg.Id))
                continue;
            any = true;
            string itemName = ItemConfig.HasConfig(cfg.ItemId) ? ItemConfig.GetConfig(cfg.ItemId).Name : cfg.Name;
            sb.Append("· ").Append(cfg.Name).Append(" → ").Append(itemName);
            if (player != null && StudentManager.IsEquipClaimed(player, cfg.Id))
                sb.Append("（本局已领取）");
            sb.Append("\n   ").Append(cfg.Des).Append("\n\n");
        }
        if (!any)
            return "尚未点亮任何装备图纸。\n\n去“星图”里点亮方形节点后，即可在局内领取对应装备。";
        return sb.ToString();
    }

    // ---------------- prefab 构建与通用工具 ----------------

    /// <summary>供编辑器一键生成 prefab：只搭静态外壳。</summary>
    public static GameObject BuildPrefabRoot(TMP_Text template)
    {
        var go = new GameObject("StudentHomePanel", typeof(RectTransform), typeof(Image), typeof(StudentHomePanelControl));
        var comp = go.GetComponent<StudentHomePanelControl>();
        comp.textTemplate = template;
        comp.BuildShell();
        comp.textTemplate = comp.recentText != null ? comp.recentText : comp.techPointsText;
        return go;
    }

    private void BuildShell()
    {
        var rt = GetComponent<RectTransform>();
        if (rt == null)
            rt = gameObject.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);

        var bg = GetComponent<Image>();
        if (bg == null)
            bg = gameObject.AddComponent<Image>();
        bg.color = SysColor.Theme.CellNormalDark;
        bg.raycastTarget = true;

        var title = MakeText(transform, "Title", "场外", 36, Color.white, TextAlignmentOptions.Left);
        Place(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -30), new Vector2(400, 60));

        techPointsText = MakeText(transform, "TechPoints", "", 26, SysColor.Tech.DevelopmentColor, TextAlignmentOptions.Left);
        Place(techPointsText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(60, -130), new Vector2(600, 44));

        techLevelText = MakeText(transform, "TechLevel", "", 22, Color.white, TextAlignmentOptions.Left);
        Place(techLevelText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(60, -180), new Vector2(760, 40));

        totalText = MakeText(transform, "Total", "", 22, SysColor.Theme.DisabledTextColor, TextAlignmentOptions.Left);
        Place(totalText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(60, -224), new Vector2(760, 40));

        recentText = MakeText(transform, "Recent", "", 22, Color.white, TextAlignmentOptions.TopLeft);
        Place(recentText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(60, -290), new Vector2(900, 260));

        starMapBtn = MakeButton(transform, "StarMapBtn", "星图", new Vector2(200, 76), new Vector2(40, 40),
            new Vector2(0, 0), SysColor.Tech.BattleColor, null, 26);
        quizBtn = MakeButton(transform, "QuizBtn", "答题", new Vector2(200, 76), new Vector2(40, 136),
            new Vector2(0, 0), SysColor.Tech.InstitutionColor, null, 26);
        bonusBtn = MakeButton(transform, "BonusBtn", "道具加成", new Vector2(200, 76), new Vector2(40, 232),
            new Vector2(0, 0), SysColor.Tech.EngineeringColor, null, 26);

        closeBtn = MakeButton(transform, "CloseBtn", "关闭", new Vector2(140, 60), new Vector2(-40, -30),
            new Vector2(1, 1), SysColor.UI.DropDownNormal, null, 22);
    }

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
            GameLog.Error("StudentHomePanelControl.MakeText: 文本模板缺少 TMP_Text");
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

    private Button MakeButton(Transform parent, string name, string label, Vector2 size, Vector2 pos, Vector2 anchor,
        Color color, Action onClick, int fontSize)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;

        var img = go.GetComponent<Image>();
        img.sprite = GetWhiteSprite();
        img.color = color;
        img.raycastTarget = true;

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(() =>
        {
            if (GameManager.Instance != null)
                GameManager.Instance.PlaySound("Sounds/click");
            onClick?.Invoke();
        });

        var text = MakeText(go.transform, "Label", label, fontSize, Color.white, TextAlignmentOptions.Center);
        if (text != null)
        {
            var trt = text.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
        }
        return btn;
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

    private static Sprite GetWhiteSprite()
    {
#if UNITY_EDITOR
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
}
