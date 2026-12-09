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

    /// <summary>当前查看的玩家（AI 或未绑定玩家时世界数据清空）</summary>
    private PlayerInfo boundPlayer;

    [SerializeField] private TMP_Text infoText;
    [SerializeField] private TMP_Text recentText;
    [SerializeField] private Button starMapBtn;
    [SerializeField] private Button quizBtn;
    [SerializeField] private Button miniGameBtn;

    public void OnShow(PlayerInfo player)
    {
        boundPlayer = player;
        BindButtons();

        // 只有人类且绑定了存档玩家时，切到他的账号再展示，保证科技点/战绩/入口都指向该玩家
        int accountId = GetAccountId();
        if (accountId > 0)
            StudentManager.SwitchPlayer(accountId);

        RefreshInfo();
    }

    // 当前查看玩家对应的存档账号；AI 或普通配置返回 0（世界页签清空）
    private int GetAccountId()
    {
        if (boundPlayer == null || boundPlayer.isAI || boundPlayer.playerConfig == null)
            return 0;
        return boundPlayer.playerConfig.SavePlayerId;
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
        bool hasAccount = GetAccountId() > 0;
        if (infoText != null)
        {
            infoText.text = hasAccount
                ? string.Format("科技点：{0}    累计获得科技点：{1}\n科技等级：Lv{2}    装备带入槽位：{3}/{4}",
                    StudentManager.TechPoints, StudentManager.GetTotalTechPointsEarned(),
                    StudentManager.GetTechLevel(), StudentManager.GetEquipSlotCount(), PlayerInfo.StudentEquipClaimSlots)
                : "科技点：--    累计获得科技点：--\n科技等级：--    装备带入槽位：--/--";
        }
        if (recentText != null)
            recentText.text = hasAccount ? BuildRecentText() : "最近战绩：暂无";
        SetEntryButtons(hasAccount);
    }

    // AI/未绑定玩家不可进入科技树、答题、小游戏（这些入口会操作当前账号）
    private void SetEntryButtons(bool interactable)
    {
        if (starMapBtn != null) starMapBtn.interactable = interactable;
        if (quizBtn != null) quizBtn.interactable = interactable;
        if (miniGameBtn != null) miniGameBtn.interactable = interactable;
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
