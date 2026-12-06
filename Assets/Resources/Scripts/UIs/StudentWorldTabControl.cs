using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 背包“世界”页签：科技点/等级/最近战绩，提供科技树、答题、小游戏入口。
/// 静态布局已烘焙在 BagPanel.prefab 的 PanelWorld 下。
/// </summary>
public class StudentWorldTabControl : MonoBehaviour
{
    private bool buttonsBound;

    [SerializeField] private TMP_Text infoText;
    [SerializeField] private TMP_Text recentText;
    [SerializeField] private Button starMapBtn;
    [SerializeField] private Button quizBtn;
    [SerializeField] private Button miniGameBtn;

    public void OnShow()
    {
        BindButtons();
        RefreshInfo();
    }

    public void OnHide()
    {
        // 关闭世界页签时清掉未关闭的考试覆盖层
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
        if (starMapBtn != null)
        {
            starMapBtn.onClick.AddListener(OpenStarMap);
            var label = starMapBtn.GetComponentInChildren<TMP_Text>();
            if (label != null)
                label.text = "科技树";
        }
        if (quizBtn != null) quizBtn.onClick.AddListener(OpenQuiz);
        if (miniGameBtn != null) miniGameBtn.onClick.AddListener(OpenMiniGame);
    }

    private void OpenStarMap()
    {
        if (PanelManager.Instance != null)
            PanelManager.Instance.ShowStudentTalent();
    }

    private void OpenQuiz()
    {
        if (PanelManager.Instance != null)
            PanelManager.Instance.ShowStudentQuiz(RefreshInfo);
        else
            StudentQuizView.Show(GetOverlayParent(), RefreshInfo);
    }

    private void OpenMiniGame()
    {
        if (PanelManager.Instance != null)
            PanelManager.Instance.ShowMiniGame(RefreshInfo);
        else
            GameMiniGamePanel.Show(GetOverlayParent(), RefreshInfo);
    }

    // 答题覆盖层挂到全屏根节点，避免被 860x620 的页签裁掉
    private Transform GetOverlayParent()
    {
        if (PanelManager.Instance != null)
            return PanelManager.Instance.transform;
        return transform;
    }

    /// <summary>刷新首页信息（科技点/等级/战绩）</summary>
    public void RefreshInfo()
    {
        if (infoText != null)
            infoText.text = string.Format("科技点：{0}    累计获得科技点：{1}\n科技等级：Lv{2}    装备带入槽位：{3}/{4}",
                StudentManager.TechPoints, StudentManager.GetTotalTechPointsEarned(),
                StudentManager.GetTechLevel(), StudentManager.GetEquipSlotCount(), PlayerInfo.StudentEquipClaimSlots);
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
}
