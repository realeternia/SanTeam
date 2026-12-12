using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 通用小游戏选关格子：显示关卡名、难度星级图标与通关状态，底色区分 未通关 / 已通关 / 当前关卡。
/// 预制体位于 Resources/Prefabs/UIs/Cells/MinigameLevelSelectCell.prefab，华容道与七巧板共用。
/// </summary>
public class MinigameLevelSelectCell : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image background;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private Image[] difficultyStars;
    [SerializeField] private TMP_Text stateText;

    /// <summary>相邻难度星图标之间的水平间距（UI 单位）。</summary>
    private const float StarSpacing = 30f;

    private int index;
    private Action<int> onClick;

    /// <summary>填充一格数据；isCurrent 高亮当前正在玩的关卡。</summary>
    public void Bind(int index, string levelName, int difficulty, bool cleared, bool isCurrent, Action<int> onClick)
    {
        this.index = index;
        this.onClick = onClick;

        if (button != null)
        {
            button.onClick.RemoveListener(HandleClick);
            button.onClick.AddListener(HandleClick);
        }
        if (nameText != null)
            nameText.text = levelName;
        RefreshDifficulty(difficulty);
        if (stateText != null)
        {
            stateText.text = cleared ? "已通关" : "未通关";
            stateText.color = cleared ? SysColor.LevelSelect.Cleared : SysColor.LevelSelect.Uncleared;
        }
        if (background != null)
        {
            background.color = isCurrent
                ? SysColor.LevelSelect.CellCurrent
                : cleared ? SysColor.LevelSelect.CellCleared : SysColor.LevelSelect.CellNormal;
        }
    }

    /// <summary>按难度点亮 1-5 个星图标，并让点亮的星整体居中。</summary>
    private void RefreshDifficulty(int difficulty)
    {
        if (difficultyStars == null || difficultyStars.Length == 0)
        {
            GameLog.Error("MinigameLevelSelectCell: 预制体缺少 difficultyStars");
            return;
        }

        int count = Mathf.Clamp(difficulty, 1, difficultyStars.Length);
        for (int i = 0; i < difficultyStars.Length; i++)
        {
            Image star = difficultyStars[i];
            if (star == null)
                continue;
            bool lit = i < count;
            star.gameObject.SetActive(lit);
            if (lit)
                star.rectTransform.anchoredPosition = new Vector2((i - (count - 1) * 0.5f) * StarSpacing, 0f);
        }
    }

    private void HandleClick()
    {
        onClick?.Invoke(index);
    }
}
