using System;
using System.Collections;
using System.Collections.Generic;
using CommonConfig;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 每日考试视图（语文/数学/英语/科学混合，每次从 StudentQuizConfig 随机抽 10 题，4 选 1）。
/// 全屏面板，静态布局来自 Resources/Prefabs/UIs/StudentQuizPanel.prefab（可在 Inspector 调整）。
/// 每天一次：打开后直接从全部题库随机抽题（每答对 2 题 +1 科技点），不再按科目选择；
/// 抽到的题目与作答进度会写入账号存档，中途退出再次进入从下一题继续，题目不变。
/// 七巧板/华容道已拆分为独立小游戏，不在此处。
/// </summary>
public class StudentQuizView : MonoBehaviour
{
    private static StudentQuizView instance;

    private Action onClosed;
    private bool buttonsBound;

    private readonly List<StudentQuizConfig> examQuestions = new List<StudentQuizConfig>();
    private int examIndex;
    private int examCorrect;

    [Header("科目选择（已废弃，保留预制体引用用于隐藏）")]
    [SerializeField] private GameObject categoryPanel;

    [Header("考试")]
    [SerializeField] private GameObject examPanel;
    [SerializeField] private TMP_Text examProgressText;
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
        if (categoryPanel != null) categoryPanel.SetActive(false);
        if (StudentManager.HasAnsweredQuizToday())
        {
            SystemTip.Show("今日已考过，明天再来");
            CloseSelf();
            return;
        }
        StartExam();
    }

    private void BindButtons()
    {
        if (buttonsBound)
            return;
        buttonsBound = true;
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

    // ---------------- 考试 ----------------

    private void StartExam()
    {
        // 今日有未完成的答题进度：沿用原题目与进度继续
        if (TryResumeExam())
            return;

        var pool = new List<StudentQuizConfig>();
        foreach (var cfg in StudentQuizConfig.ConfigList)
        {
            if (cfg != null)
                pool.Add(cfg);
        }
        if (pool.Count == 0)
        {
            GameLog.Error("StudentQuizView.StartExam: StudentQuizConfig 题目为空");
            SystemTip.Show("题库为空");
            CloseSelf();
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
        SaveQuizProgress();
        ShowExamPanel();
        RenderQuestion();
    }

    /// <summary>恢复今日未完成的答题进度：题目顺序、已答题数、已答对数都不变。</summary>
    private bool TryResumeExam()
    {
        var ids = new List<int>();
        int answered;
        int correct;
        if (!StudentManager.TryGetQuizProgress(ids, out answered, out correct))
            return false;

        var questions = new List<StudentQuizConfig>();
        for (int i = 0; i < ids.Count; i++)
        {
            if (!StudentQuizConfig.HasConfig(ids[i]))
            {
                // 题库调整导致旧题目失效，丢弃进度重新出题
                GameLog.Warn("StudentQuizView.TryResumeExam: 进度含无效题目 id=" + ids[i] + "，重新出题");
                StudentManager.ClearQuizProgress();
                StudentManager.Save();
                return false;
            }
            questions.Add(StudentQuizConfig.GetConfig(ids[i]));
        }

        examQuestions.Clear();
        examQuestions.AddRange(questions);
        examIndex = Mathf.Clamp(answered, 0, examQuestions.Count);
        examCorrect = Mathf.Clamp(correct, 0, examIndex);
        ShowExamPanel();
        RenderQuestion();
        return true;
    }

    /// <summary>切到答题页并重置选项按钮状态。</summary>
    private void ShowExamPanel()
    {
        if (categoryPanel != null) categoryPanel.SetActive(false);
        if (examPanel != null) examPanel.SetActive(true);
        if (examFinishBtn != null) examFinishBtn.gameObject.SetActive(false);
        for (int i = 0; i < examOptionButtons.Length; i++)
        {
            if (examOptionButtons[i] != null)
                examOptionButtons[i].gameObject.SetActive(true);
        }
    }

    /// <summary>把当前题目与答题进度写入账号存档，中途退出后可继续。</summary>
    private void SaveQuizProgress()
    {
        var ids = new List<int>(examQuestions.Count);
        for (int i = 0; i < examQuestions.Count; i++)
            ids.Add(examQuestions[i].Id);
        StudentManager.SaveQuizProgress(ids, examIndex, examCorrect);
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
            examProgressText.text = FormatScoreText();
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

    /// <summary>成绩富文本："答对数/总题数  答对数对答错数错"，对错数量分别着色。</summary>
    private string FormatScoreText()
    {
        int wrong = Mathf.Max(0, examIndex - examCorrect);
        string correctHex = ColorUtility.ToHtmlStringRGB(SysColor.UI.NextLv);
        string wrongHex = ColorUtility.ToHtmlStringRGB(SysColor.Battle.DamageColor);
        return string.Format(
            "<color=#{0}>{1}</color>/{2}  <color=#{0}>{3}对</color><color=#{4}>{5}错</color>",
            correctHex, examCorrect, examQuestions.Count, examCorrect, wrongHex, wrong);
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
        SaveQuizProgress();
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
            examProgressText.text = "考试结束  " + FormatScoreText();
        if (examQuestionText != null)
            examQuestionText.text = "本次考试已完成";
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
