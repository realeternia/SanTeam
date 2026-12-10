using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 通用小游戏选关格子：显示关卡名、难度星级与通关状态，底色区分 未通关 / 已通关 / 当前关卡。
/// 预制体位于 Resources/Prefabs/UIs/Cells/MinigameLevelSelectCell.prefab，华容道与七巧板共用。
/// </summary>
public class MinigameLevelSelectCell : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image background;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text difficultyText;
    [SerializeField] private TMP_Text stateText;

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
        if (difficultyText != null)
            difficultyText.text = string.Format("难度 {0} 星", Mathf.Clamp(difficulty, 1, 5));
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

    private void HandleClick()
    {
        onClick?.Invoke(index);
    }
}
