using CommonConfig;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 背包“世界”页签：科技点/科技等级/装备槽位 + PvP 战绩/最近战绩，提供科技树、答题、小游戏入口。
/// 静态布局已烘焙在 BagPanel.prefab 的 PanelWorld 下。
/// </summary>
public class StudentWorldTabControl : MonoBehaviour
{
    private bool buttonsBound;

    /// <summary>当前查看的玩家（AI 或未绑定玩家时世界数据清空）</summary>
    private PlayerInfo boundPlayer;

    [SerializeField] private TMP_Text headerSubText;
    [SerializeField] private TMP_Text techPointsText;
    [SerializeField] private TMP_Text totalTechText;
    [SerializeField] private TMP_Text techLevelText;
    [SerializeField] private TMP_Text techInvestText;
    [SerializeField] private TMP_Text techNextText;
    [SerializeField] private RectTransform techProgressFill;
    [SerializeField] private TMP_Text equipSlotText;
    [SerializeField] private TMP_Text equipClaimText;
    [SerializeField] private TMP_Text winCountText;
    [SerializeField] private TMP_Text loseCountText;
    [SerializeField] private TMP_Text winRateText;
    [SerializeField] private TMP_Text lastFightText;
    [SerializeField] private TMP_Text lastMarkText;
    [SerializeField] private TMP_Text lastGoldText;
    [SerializeField] private TMP_Text recentEmptyText;
    [SerializeField] private TMP_Text[] recentRankTexts = new TMP_Text[5];
    [SerializeField] private TMP_Text[] recentDateTexts = new TMP_Text[5];
    [SerializeField] private Image[] recentBadgeImages = new Image[5];
    [SerializeField] private Button starMapBtn;
    [SerializeField] private TMP_Text starMapSubText;
    [SerializeField] private Button quizBtn;
    [SerializeField] private TMP_Text quizSubText;
    [SerializeField] private Button miniGameBtn;
    [SerializeField] private TMP_Text miniGameSubText;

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
        if (starMapBtn != null) starMapBtn.onClick.AddListener(OpenStarMap);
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

    /// <summary>刷新世界页签（科技数据/战绩/入口状态）</summary>
    public void RefreshInfo()
    {
        int accountId = GetAccountId();
        if (accountId <= 0)
        {
            SetPlaceholder();
            SetEntryButtons(false);
            return;
        }

        string playerName = boundPlayer.playerConfig != null ? boundPlayer.playerConfig.Name : "玩家";
        int techLevel = StudentManager.GetTechLevel();
        if (headerSubText != null)
            headerSubText.text = string.Format("{0} · 科技等级 Lv.{1}", playerName, techLevel);

        // ---------------- 科技区 ----------------
        if (techPointsText != null)
        {
            techPointsText.text = StudentManager.TechPoints.ToString();
            techPointsText.color = SysColor.World.Accent;
        }
        if (totalTechText != null)
            totalTechText.text = StudentManager.GetTotalTechPointsEarned().ToString();
        if (techLevelText != null)
            techLevelText.text = "科技等级 Lv." + techLevel;

        int investedInLevel, needNext;
        StudentManager.GetTechLevelProgress(out investedInLevel, out needNext);
        if (techInvestText != null)
            techInvestText.text = "已投入 " + StudentManager.GetTotalInvested() + " 点";
        if (techNextText != null)
            techNextText.text = "下一级还需 " + needNext + " 点";
        RefreshTechProgress(investedInLevel, needNext);

        int slotCount = StudentManager.GetEquipSlotCount();
        if (equipSlotText != null)
            equipSlotText.text = string.Format("装备带入槽位 {0}/{1}", slotCount, PlayerInfo.StudentEquipClaimSlots);
        if (equipClaimText != null)
            equipClaimText.text = BuildEquipClaimText(slotCount);

        // ---------------- 战绩区 ----------------
        int wins = StudentManager.GetPvpWinCount(accountId);
        int loses = StudentManager.GetPvpLoseCount(accountId);
        if (winCountText != null)
        {
            winCountText.text = wins.ToString();
            winCountText.color = SysColor.World.Win;
        }
        if (loseCountText != null)
        {
            loseCountText.text = loses.ToString();
            loseCountText.color = SysColor.World.Lose;
        }
        if (winRateText != null)
        {
            winRateText.text = wins + loses > 0 ? Mathf.RoundToInt(wins * 100f / (wins + loses)) + "%" : "--";
            winRateText.color = SysColor.World.Accent;
        }

        int fightMark, mark, gold;
        StudentManager.GetLastScore(accountId, out fightMark, out mark, out gold);
        bool hasLastScore = fightMark > 0 || mark > 0 || gold > 0;
        if (lastFightText != null)
            lastFightText.text = hasLastScore ? "战力 " + fightMark : "战力 --";
        if (lastMarkText != null)
            lastMarkText.text = hasLastScore ? "综合 " + mark : "综合 --";
        if (lastGoldText != null)
            lastGoldText.text = hasLastScore ? "金币 " + gold : "金币 --";

        RefreshRecentRuns();

        // ---------------- 入口状态 ----------------
        bool quizAnswered = StudentManager.HasAnsweredQuizToday();
        if (starMapSubText != null)
            starMapSubText.text = string.Format("已点亮 {0}/{1}",
                StudentManager.GetUnlockedTalentCount(), StudentManager.GetTalentCount());
        if (quizSubText != null)
            quizSubText.text = quizAnswered ? "今日已答" : "今日可答";
        if (miniGameSubText != null)
        {
            int cleared = StudentManager.GetTangramClearedCount() + StudentManager.GetHuarongClearedCount();
            int total = GameTangramConfig.ConfigList.Count + GameHuarongConfig.ConfigList.Count;
            miniGameSubText.text = string.Format("已通关 {0}/{1}", cleared, total);
        }
        SetEntryButtons(true);
        // 今日已答后置灰禁用答题入口，副标题已说明状态
        if (quizBtn != null)
            quizBtn.interactable = !quizAnswered;
    }

    // AI/未绑定玩家：清空全部数据（入口由调用方置灰）
    private void SetPlaceholder()
    {
        if (headerSubText != null) headerSubText.text = "未绑定存档玩家";
        if (techPointsText != null) techPointsText.text = "--";
        if (totalTechText != null) totalTechText.text = "--";
        if (techLevelText != null) techLevelText.text = "科技等级 --";
        if (techInvestText != null) techInvestText.text = "";
        if (techNextText != null) techNextText.text = "下一级还需 -- 点";
        RefreshTechProgress(0, 0);
        if (equipSlotText != null) equipSlotText.text = "装备带入槽位 --/--";
        if (equipClaimText != null) equipClaimText.text = "暂无存档账号数据";
        if (winCountText != null) winCountText.text = "--";
        if (loseCountText != null) loseCountText.text = "--";
        if (winRateText != null) winRateText.text = "--";
        if (lastFightText != null) lastFightText.text = "战力 --";
        if (lastMarkText != null) lastMarkText.text = "综合 --";
        if (lastGoldText != null) lastGoldText.text = "金币 --";
        HideRecentRows();
        if (recentEmptyText != null)
        {
            recentEmptyText.text = "暂无战绩";
            recentEmptyText.gameObject.SetActive(true);
        }
        if (starMapSubText != null) starMapSubText.text = "已点亮 --/--";
        if (quizSubText != null) quizSubText.text = "未绑定";
        if (miniGameSubText != null) miniGameSubText.text = "已通关 --/--";
    }

    // 科技等级进度条：按当前等级内已投入/本级总需求缩放填充宽度
    private void RefreshTechProgress(int investedInLevel, int needNext)
    {
        if (techProgressFill == null)
            return;
        int total = investedInLevel + needNext;
        float rate = total > 0 ? Mathf.Clamp01((float)investedInLevel / total) : 0f;
        RectTransform bar = techProgressFill.parent as RectTransform;
        float width = bar != null ? bar.rect.width : 0f;
        techProgressFill.sizeDelta = new Vector2(width * rate, techProgressFill.sizeDelta.y);
        Image fill = techProgressFill.GetComponent<Image>();
        if (fill != null)
            fill.color = SysColor.World.ProgressFill;
    }

    // 装备槽位副文案：未满级时提示下一级解锁的槽位，满级提示全部解锁
    private string BuildEquipClaimText(int slotCount)
    {
        int claimed = StudentManager.GetClaimedCount(boundPlayer);
        if (slotCount >= PlayerInfo.StudentEquipClaimSlots)
            return string.Format("本局已领 {0} 件 · 装备槽位已全部解锁", claimed);
        return string.Format("本局已领 {0} 件 · 再升 1 级解锁第 {1} 个槽位", claimed, slotCount + 1);
    }

    // 最近战绩列表：最多 5 行（prefab 内预烘焙），按条数显隐并给名次徽章着色
    private void RefreshRecentRuns()
    {
        var runs = StudentManager.GetRecentRuns();
        int rowCount = recentRankTexts != null ? recentRankTexts.Length : 0;
        int count = runs != null ? Mathf.Min(runs.Count, rowCount) : 0;
        for (int i = 0; i < rowCount; i++)
        {
            bool show = i < count;
            TMP_Text rankText = recentRankTexts != null && i < recentRankTexts.Length ? recentRankTexts[i] : null;
            TMP_Text dateText = recentDateTexts != null && i < recentDateTexts.Length ? recentDateTexts[i] : null;
            Image badge = recentBadgeImages != null && i < recentBadgeImages.Length ? recentBadgeImages[i] : null;

            if (rankText != null)
            {
                rankText.gameObject.SetActive(show);
                if (show)
                {
                    var run = runs[i];
                    Color color = GetRankColor(run.Rank);
                    rankText.text = "第" + run.Rank + "名";
                    rankText.color = color;
                    if (badge != null)
                        badge.color = color;
                }
            }
            if (badge != null)
                badge.gameObject.SetActive(show);
            if (dateText != null)
            {
                dateText.gameObject.SetActive(show);
                if (show)
                    dateText.text = runs[i].Date;
            }
        }

        if (recentEmptyText != null)
        {
            recentEmptyText.text = "暂无战绩，完成一局对战后记录";
            recentEmptyText.gameObject.SetActive(count == 0);
        }
    }

    private void HideRecentRows()
    {
        if (recentRankTexts != null)
        {
            for (int i = 0; i < recentRankTexts.Length; i++)
            {
                if (recentRankTexts[i] != null)
                    recentRankTexts[i].gameObject.SetActive(false);
            }
        }
        if (recentDateTexts != null)
        {
            for (int i = 0; i < recentDateTexts.Length; i++)
            {
                if (recentDateTexts[i] != null)
                    recentDateTexts[i].gameObject.SetActive(false);
            }
        }
        if (recentBadgeImages != null)
        {
            for (int i = 0; i < recentBadgeImages.Length; i++)
            {
                if (recentBadgeImages[i] != null)
                    recentBadgeImages[i].gameObject.SetActive(false);
            }
        }
    }

    private static Color GetRankColor(int rank)
    {
        switch (rank)
        {
            case 1: return SysColor.World.RankFirst;
            case 2: return SysColor.World.RankSecond;
            case 3: return SysColor.World.RankThird;
            default: return SysColor.World.RankOther;
        }
    }

    // AI/未绑定玩家不可进入科技树、答题、小游戏（这些入口会操作当前账号）
    private void SetEntryButtons(bool interactable)
    {
        if (starMapBtn != null) starMapBtn.interactable = interactable;
        if (quizBtn != null) quizBtn.interactable = interactable;
        if (miniGameBtn != null) miniGameBtn.interactable = interactable;
    }
}
