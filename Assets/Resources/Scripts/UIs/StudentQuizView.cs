using System;
using System.Collections;
using System.Collections.Generic;
using CommonConfig;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 每日考试视图（语文/数学，每次从 StudentQuizConfig 抽 10 题，4 选 1）。
/// 运行时创建的独立覆盖层，可挂在场外首页或星图面板下；每天一次，每题答对 +1 科技点。
/// </summary>
public class StudentQuizView : MonoBehaviour
{
    private static StudentQuizView instance;
    private static Sprite whiteSprite;

    private TMP_Text textTemplate;
    private Action onClosed;
    private Transform examPanel;

    private readonly List<StudentQuizConfig> examQuestions = new List<StudentQuizConfig>();
    private int examIndex;
    private int examCorrect;
    private TMP_Text examProgressText;
    private TMP_Text examScoreText;
    private TMP_Text examQuestionText;
    private TMP_Text examFeedbackText;
    private readonly Button[] examOptionButtons = new Button[4];
    private readonly TMP_Text[] examOptionLabels = new TMP_Text[4];

    /// <summary>打开考试覆盖层。parent 为所在面板根节点；template 用于克隆字体；onClosed 在关闭时回调。</summary>
    public static void Show(Transform parent, TMP_Text template, Action onClosed)
    {
        if (parent == null)
        {
            GameLog.Error("StudentQuizView.Show: parent 为空，无法打开考试");
            return;
        }
        if (instance != null)
        {
            instance.onClosed = onClosed;
            instance.transform.SetAsLastSibling();
            return;
        }

        var go = new GameObject("StudentQuizView", typeof(RectTransform), typeof(Image), typeof(StudentQuizView));
        var comp = go.GetComponent<StudentQuizView>();
        comp.textTemplate = template;
        comp.onClosed = onClosed;
        comp.Build(parent);
        instance = comp;
    }

    private void Build(Transform parent)
    {
        transform.SetParent(parent, false);
        transform.SetAsLastSibling();
        var rt = GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
        var img = GetComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0.78f);
        img.raycastTarget = true;

        ShowCategorySelect();
    }

    private void Clear()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
    }

    // ---------------- 科目选择 ----------------

    private void ShowCategorySelect()
    {
        if (StudentManager.HasAnsweredQuizToday())
        {
            SystemTip.Show("今日已考过，明天再来");
            CloseSelf();
            return;
        }

        var categories = new List<string>();
        foreach (var cfg in StudentQuizConfig.ConfigList)
        {
            if (cfg == null || string.IsNullOrEmpty(cfg.Category))
                continue;
            if (!categories.Contains(cfg.Category))
                categories.Add(cfg.Category);
        }
        if (categories.Count == 0)
        {
            GameLog.Error("StudentQuizView.ShowCategorySelect: StudentQuizConfig 题目为空");
            SystemTip.Show("题库为空");
            CloseSelf();
            return;
        }

        Clear();
        var panel = CreateCenterPanel(transform, "QuizCategoryPanel", new Vector2(720f, 420f));

        MakeButton(panel.transform, "CategoryCancel", "×", new Vector2(56, 56), new Vector2(-16, -16),
            new Vector2(1, 1), SysColor.UI.DropDownNormal, CloseSelf, 28);

        var title = MakeText(panel.transform, "Title", "每日考试", 28, Color.white, TextAlignmentOptions.Center);
        Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -26), new Vector2(660, 48));

        var desc = MakeText(panel.transform, "Desc",
            "选择科目，每次抽 " + StudentManager.ExamQuestionCount + " 题，每题答对 +1 科技点（每天一次）",
            20, SysColor.Theme.DisabledTextColor, TextAlignmentOptions.Center);
        Place(desc.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -82), new Vector2(680, 40));

        float totalWidth = categories.Count * 220f + (categories.Count - 1) * 40f;
        for (int i = 0; i < categories.Count; i++)
        {
            string category = categories[i];
            float x = -totalWidth * 0.5f + 110f + i * 260f;
            MakeButton(panel.transform, "Category_" + category, category, new Vector2(220, 90),
                new Vector2(x, -40), new Vector2(0.5f, 0.5f), SysColor.Tech.InstitutionColor,
                () => StartExam(category), 30);
        }
    }

    // ---------------- 考试 ----------------

    private void StartExam(string category)
    {
        var pool = new List<StudentQuizConfig>();
        foreach (var cfg in StudentQuizConfig.ConfigList)
        {
            if (cfg != null && cfg.Category == category)
                pool.Add(cfg);
        }
        if (pool.Count == 0)
        {
            GameLog.Error("StudentQuizView.StartExam: 分类[" + category + "]没有题目");
            SystemTip.Show("该科目暂无题目");
            return;
        }

        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = SysRandom.Range(0, i + 1);
            var tmp = pool[i];
            pool[i] = pool[j];
            pool[j] = tmp;
        }

        examQuestions.Clear();
        int take = Mathf.Min(StudentManager.ExamQuestionCount, pool.Count);
        for (int i = 0; i < take; i++)
            examQuestions.Add(pool[i]);

        examIndex = 0;
        examCorrect = 0;
        Clear();
        BuildExamUI(category);
        RenderQuestion();
    }

    private void BuildExamUI(string category)
    {
        var panel = CreateCenterPanel(transform, "ExamPanel", new Vector2(860f, 560f));
        examPanel = panel.transform;

        MakeButton(panel.transform, "ExamCancel", "×", new Vector2(56, 56), new Vector2(-16, -16),
            new Vector2(1, 1), SysColor.UI.DropDownNormal, CloseSelf, 28);

        var title = MakeText(panel.transform, "Title", category + "考试", 26, Color.white, TextAlignmentOptions.Center);
        Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(520, 44));

        examProgressText = MakeText(panel.transform, "Progress", "", 22, SysColor.UI.SaveMark, TextAlignmentOptions.Left);
        Place(examProgressText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -24), new Vector2(300, 40));

        examScoreText = MakeText(panel.transform, "Score", "", 22, SysColor.UI.NextLv, TextAlignmentOptions.Right);
        Place(examScoreText.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -24), new Vector2(300, 40));

        examQuestionText = MakeText(panel.transform, "Question", "", 30, Color.white, TextAlignmentOptions.Center);
        Place(examQuestionText.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -84), new Vector2(800, 64));

        for (int i = 0; i < 4; i++)
        {
            int optIndex = i;
            var b = MakeButton(panel.transform, "ExamOption" + i, "", new Vector2(700, 66),
                new Vector2(0, 60 - i * 78), new Vector2(0.5f, 0.5f), SysColor.UI.DropDownNormal,
                () => OnExamOption(optIndex), 24);
            examOptionButtons[i] = b;
            examOptionLabels[i] = b.GetComponentInChildren<TMP_Text>();
        }

        examFeedbackText = MakeText(panel.transform, "Feedback", "", 22, SysColor.UI.NextLv, TextAlignmentOptions.Center);
        Place(examFeedbackText.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(800, 44));
    }

    private void RenderQuestion()
    {
        if (this == null)
            return;
        if (examIndex >= examQuestions.Count)
        {
            ShowExamResult();
            return;
        }

        var q = examQuestions[examIndex];
        examProgressText.text = string.Format("第 {0}/{1} 题", examIndex + 1, examQuestions.Count);
        examScoreText.text = string.Format("答对 {0}", examCorrect);
        examQuestionText.text = q.Question;

        string[] options = { q.Option1, q.Option2, q.Option3, q.Option4 };
        for (int i = 0; i < 4; i++)
        {
            if (examOptionLabels[i] != null)
                examOptionLabels[i].text = string.Format("{0}. {1}", (char)('A' + i), options[i]);
            if (examOptionButtons[i] != null)
                examOptionButtons[i].interactable = true;
        }
        examFeedbackText.text = "";
    }

    private void OnExamOption(int index)
    {
        if (examIndex >= examQuestions.Count)
            return;

        var q = examQuestions[examIndex];
        bool correct = (index + 1) == q.Answer;
        if (correct)
            examCorrect++;

        for (int i = 0; i < 4; i++)
        {
            if (examOptionButtons[i] != null)
                examOptionButtons[i].interactable = false;
        }
        examFeedbackText.text = correct ? "回答正确" : "回答错误，正确答案：" + GetOptionText(q, q.Answer);
        examFeedbackText.color = correct ? SysColor.UI.NextLv : SysColor.Battle.DamageColor;

        examIndex++;
        StartCoroutine(NextQuestionRoutine());
    }

    private IEnumerator NextQuestionRoutine()
    {
        yield return new WaitForSeconds(0.6f);
        if (this == null)
            yield break;
        RenderQuestion();
    }

    private void ShowExamResult()
    {
        int points = StudentManager.SubmitExam(examCorrect);

        examProgressText.text = "考试结束";
        examScoreText.text = "";
        examQuestionText.text = string.Format("答对 {0}/{1} 题", examCorrect, examQuestions.Count);
        examFeedbackText.text = points > 0
            ? string.Format("获得科技点 +{0}", points)
            : "今日已考过，本次不计奖励";
        examFeedbackText.color = SysColor.UI.NextLv;
        examFeedbackText.rectTransform.anchoredPosition = new Vector2(0f, 110f);

        for (int i = 0; i < 4; i++)
        {
            if (examOptionLabels[i] != null)
                examOptionLabels[i].text = "";
            if (examOptionButtons[i] != null)
                examOptionButtons[i].interactable = false;
        }

        MakeButton(examPanel, "ExamClose", "关闭", new Vector2(240, 64), new Vector2(0, 24),
            new Vector2(0.5f, 0), SysColor.Tech.DevelopmentColor, CloseSelf, 26);
    }

    private static string GetOptionText(StudentQuizConfig q, int answer)
    {
        switch (answer)
        {
            case 1: return q.Option1;
            case 2: return q.Option2;
            case 3: return q.Option3;
            case 4: return q.Option4;
            default: return "";
        }
    }

    /// <summary>关闭当前考试覆盖层（如果存在）。</summary>
    public static void Close()
    {
        if (instance != null)
            instance.CloseSelf();
    }

    private void CloseSelf()
    {
        onClosed?.Invoke();
        instance = null;
        Destroy(gameObject);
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
                Destroy(fit);
        }
        else
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            t = go.GetComponent<TMP_Text>();
        }
        if (t == null)
        {
            GameLog.Error("StudentQuizView.MakeText: 文本模板缺少 TMP_Text");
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

    private static GameObject CreateCenterPanel(Transform parent, string name, Vector2 size)
    {
        var panel = new GameObject(name, typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(parent, false);
        var rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = Vector2.zero;
        var img = panel.GetComponent<Image>();
        img.color = SysColor.Theme.CellNormal;
        img.raycastTarget = true;
        return panel;
    }

    private static Sprite GetWhiteSprite()
    {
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
