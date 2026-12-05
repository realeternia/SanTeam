using System;
using System.Collections;
using System.Collections.Generic;
using CommonConfig;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 每日考试视图（语文/数学等，每次从 StudentQuizConfig 抽 10 题，4 选 1）。
/// 全屏面板，静态布局来自 Resources/Prefabs/UIs/StudentQuizPanel.prefab（可在 Inspector 调整）。
/// 每天一次：语文/数学等从 StudentQuizConfig 抽 10 题（每答对 2 题 +1 科技点）；
/// 七巧板当天随机抽 2 题（每完成 1 题 +3 科技点），与答题共用每日一次。
/// </summary>
public class StudentQuizView : MonoBehaviour
{
    /// <summary>科目选择中的七巧板入口（每日考试的一种，与答题共用每日次数）</summary>
    private const string TangramCategory = "七巧板";

    private static StudentQuizView instance;

    private Action onClosed;
    private bool buttonsBound;

    private readonly List<StudentQuizConfig> examQuestions = new List<StudentQuizConfig>();
    private int examIndex;
    private int examCorrect;

    [Header("科目选择")]
    [SerializeField] private GameObject categoryPanel;
    [SerializeField] private RectTransform categoryRoot;
    [SerializeField] private Button categoryButtonTemplate;
    [SerializeField] private Button categoryCloseBtn;

    [Header("考试")]
    [SerializeField] private GameObject examPanel;
    [SerializeField] private TMP_Text examTitleText;
    [SerializeField] private TMP_Text examProgressText;
    [SerializeField] private TMP_Text examScoreText;
    [SerializeField] private TMP_Text examQuestionText;
    [SerializeField] private TMP_Text examFeedbackText;
    [SerializeField] private Button examCloseBtn;
    [SerializeField] private Button examFinishBtn;
    [SerializeField] private Button[] examOptionButtons = new Button[4];
    [SerializeField] private TMP_Text[] examOptionLabels = new TMP_Text[4];
    public Button gmResetBtn;

    /// <summary>打开考试全屏面板。parent 为所在面板根节点；onClosed 在关闭时回调。</summary>
    public static void Show(Transform parent, Action onClosed)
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

        var prefab = Resources.Load<GameObject>("Prefabs/UIs/StudentQuizPanel");
        if (prefab == null)
        {
            GameLog.Error("StudentQuizView.Show: 预制体加载失败 Prefabs/UIs/StudentQuizPanel");
            return;
        }
        var go = Instantiate(prefab, parent, false);
        var comp = go.GetComponent<StudentQuizView>();
        if (comp == null)
        {
            GameLog.Error("StudentQuizView.Show: 预制体缺少 StudentQuizView 组件");
            Destroy(go);
            return;
        }

        instance = comp;
        comp.onClosed = onClosed;
        comp.transform.SetAsLastSibling();
        comp.Initialize();
    }

    private void Initialize()
    {
        BindButtons();
        ShowCategorySelect();
    }

    private void BindButtons()
    {
        if (buttonsBound)
            return;
        buttonsBound = true;
        if (categoryCloseBtn != null) categoryCloseBtn.onClick.AddListener(CloseSelf);
        if (examCloseBtn != null) examCloseBtn.onClick.AddListener(CloseSelf);
        if (examFinishBtn != null)
        {
            examFinishBtn.onClick.AddListener(CloseSelf);
            examFinishBtn.gameObject.SetActive(false);
        }
        for (int i = 0; i < examOptionButtons.Length; i++)
        {
            int optIndex = i;
            if (examOptionButtons[i] != null)
                examOptionButtons[i].onClick.AddListener(() => OnExamOption(optIndex));
        }
        if (categoryButtonTemplate != null)
            categoryButtonTemplate.gameObject.SetActive(false);
        if (gmResetBtn != null)
        {
            gmResetBtn.gameObject.SetActive(Debug.isDebugBuild);
            gmResetBtn.onClick.AddListener(OnGmReset);
        }
    }

    private void OnGmReset()
    {
        StudentManager.ResetQuizToday();
        SystemTip.Show("已重置今日考试次数");
    }

    // ---------------- 科目选择 ----------------

    private void ShowCategorySelect()
    {
        var categories = new List<string>();
        foreach (var cfg in StudentQuizConfig.ConfigList)
        {
            if (cfg == null || string.IsNullOrEmpty(cfg.Category))
                continue;
            if (!categories.Contains(cfg.Category))
                categories.Add(cfg.Category);
        }
        // 七巧板也是每日考试的一种，与答题共用每日一次
        if (!categories.Contains(TangramCategory))
            categories.Add(TangramCategory);
        if (categories.Count == 0)
        {
            GameLog.Error("StudentQuizView.ShowCategorySelect: StudentQuizConfig 题目为空");
            SystemTip.Show("题库为空");
            CloseSelf();
            return;
        }

        if (categoryPanel != null) categoryPanel.SetActive(true);
        if (examPanel != null) examPanel.SetActive(false);

        // 清掉上次动态生成的科目按钮（保留模板）
        if (categoryRoot != null && categoryButtonTemplate != null)
        {
            for (int i = categoryRoot.childCount - 1; i >= 0; i--)
            {
                var child = categoryRoot.GetChild(i).gameObject;
                if (child == categoryButtonTemplate.gameObject)
                    continue;
                child.SetActive(false);
                Destroy(child);
            }

            float totalWidth = categories.Count * 220f + (categories.Count - 1) * 40f;
            for (int i = 0; i < categories.Count; i++)
            {
                string category = categories[i];
                var btn = Instantiate(categoryButtonTemplate, categoryRoot);
                btn.gameObject.SetActive(true);
                var rt = btn.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(220f, 90f);
                rt.anchoredPosition = new Vector2(-totalWidth * 0.5f + 110f + i * 260f, -40f);
                var label = btn.GetComponentInChildren<TMP_Text>();
                if (label != null)
                {
                    label.text = category;
                    // 七巧板是随机抽题，按钮上显示题库的难度范围
                    if (category == TangramCategory)
                    {
                        label.text = TangramCategory + " 难度" + TangramDifficultyRange() + "星";
                        label.fontSize = 24f;
                    }
                }
                btn.onClick.AddListener(() => StartExam(category));
            }
        }
    }

    // ---------------- 考试 ----------------

    /// <summary>七巧板题库的难度范围，如 "2-4"；各题难度相同时只返回一个数。</summary>
    private static string TangramDifficultyRange()
    {
        int min = int.MaxValue, max = int.MinValue;
        foreach (var cfg in GameTangramConfig.ConfigList)
        {
            if (cfg == null)
                continue;
            min = Mathf.Min(min, cfg.Difficulty);
            max = Mathf.Max(max, cfg.Difficulty);
        }
        if (min == int.MaxValue)
        {
            GameLog.Error("StudentQuizView: GameTangramConfig 题库为空");
            return "0";
        }
        return min == max ? min.ToString() : min + "-" + max;
    }

    private void StartExam(string category)
    {
        if (StudentManager.HasAnsweredQuizToday())
        {
            SystemTip.Show("今日已考过，明天再来");
            return;
        }

        if (category == TangramCategory)
        {
            OpenTangram();
            return;
        }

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
        if (categoryPanel != null) categoryPanel.SetActive(false);
        if (examPanel != null) examPanel.SetActive(true);
        if (examTitleText != null) examTitleText.text = category + "考试";
        if (examFinishBtn != null) examFinishBtn.gameObject.SetActive(false);
        for (int i = 0; i < examOptionButtons.Length; i++)
        {
            if (examOptionButtons[i] != null)
                examOptionButtons[i].gameObject.SetActive(true);
        }
        RenderQuestion();
    }

    private void OpenTangram()
    {
        if (categoryPanel != null)
            categoryPanel.SetActive(false);
        Transform parent = PanelManager.Instance != null ? PanelManager.Instance.transform : transform.parent;
        StudentTangramView.Show(parent, () =>
        {
            if (this != null && categoryPanel != null)
                categoryPanel.SetActive(true);
        });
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
        if (examProgressText != null)
            examProgressText.text = string.Format("第 {0}/{1} 题", examIndex + 1, examQuestions.Count);
        if (examScoreText != null)
            examScoreText.text = string.Format("答对 {0}", examCorrect);
        if (examQuestionText != null)
            examQuestionText.text = q.Question;

        string[] options = { q.Option1, q.Option2, q.Option3, q.Option4 };
        for (int i = 0; i < 4; i++)
        {
            if (examOptionLabels[i] != null)
                examOptionLabels[i].text = string.Format("{0}. {1}", (char)('A' + i), options[i]);
            if (examOptionButtons[i] != null)
                examOptionButtons[i].interactable = true;
        }
        if (examFeedbackText != null)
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
        if (examFeedbackText != null)
        {
            examFeedbackText.text = correct ? "回答正确" : "回答错误，正确答案：" + GetOptionText(q, q.Answer);
            examFeedbackText.color = correct ? SysColor.UI.NextLv : SysColor.Battle.DamageColor;
        }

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

        if (examProgressText != null)
            examProgressText.text = "考试结束";
        if (examScoreText != null)
            examScoreText.text = "";
        if (examQuestionText != null)
            examQuestionText.text = string.Format("答对 {0}/{1} 题", examCorrect, examQuestions.Count);
        if (examFeedbackText != null)
        {
            examFeedbackText.text = points > 0
                ? string.Format("获得科技点 +{0}（每答对2题得1点）", points)
                : "每答对2题得1点，本次未获得科技点";
            examFeedbackText.color = SysColor.UI.NextLv;
        }

        for (int i = 0; i < 4; i++)
        {
            if (examOptionLabels[i] != null)
                examOptionLabels[i].text = "";
            if (examOptionButtons[i] != null)
                examOptionButtons[i].gameObject.SetActive(false);
        }
        if (examFinishBtn != null)
            examFinishBtn.gameObject.SetActive(true);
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

    /// <summary>关闭当前考试面板（如果存在）。</summary>
    public static void Close()
    {
        if (instance != null)
            instance.CloseSelf();
    }

    private void CloseSelf()
    {
        onClosed?.Invoke();
        if (instance == this)
            instance = null;
        Destroy(gameObject);
    }
}
