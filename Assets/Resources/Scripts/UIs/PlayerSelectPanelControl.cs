using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 玩家选择全屏面板：静态布局来自 Resources/Prefabs/UIs/GamePlayerSelectPanel.prefab，
/// 候选玩家格子由 Resources/Prefabs/UIs/Cells/PlayerSelectCell.prefab 动态实例化并水平排列。
/// 由 PanelManager.ShowPlayerSelect 打开，确定/取消时通过回调通知调用方。
/// </summary>
public class PlayerSelectPanelControl : MonoBehaviour
{
    private const string CellPrefabPath = "Prefabs/UIs/Cells/PlayerSelectCell";
    private const float CellWidth = 180f;
    private const float CellHeight = 220f;
    private const float CellSpacing = 60f;

    [SerializeField] private RectTransform playerRoot;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private Button confirmBtn;
    [SerializeField] private Button cancelBtn;

    private readonly List<PlayerSelectCellControl> cells = new List<PlayerSelectCellControl>();
    private System.Action<int> confirmCallback;
    private System.Action cancelCallback;
    private int selectedPlayerId = -1;

    /// <summary>打开面板时填充候选玩家并绑定确认/取消回调</summary>
    public void Initialize(List<int> candidatePlayerIds, int defaultSelectedId, System.Action<int> onConfirm, System.Action onCancel)
    {
        confirmCallback = onConfirm;
        cancelCallback = onCancel;
        selectedPlayerId = -1;

        if (titleText != null)
            titleText.text = "选择玩家";

        if (confirmBtn != null)
            confirmBtn.interactable = true;

        BindButtons();

        if (playerRoot == null)
        {
            GameLog.Error("玩家选择面板缺少 playerRoot 引用");
            return;
        }

        ClearCells();

        if (candidatePlayerIds == null || candidatePlayerIds.Count == 0)
        {
            GameLog.Warn("玩家选择面板候选玩家为空，确认按钮置为不可用");
            if (confirmBtn != null)
                confirmBtn.interactable = false;
            return;
        }

        var cellPrefab = Resources.Load<GameObject>(CellPrefabPath);
        if (cellPrefab == null)
        {
            GameLog.Error("玩家选择面板加载玩家格子预制体失败: " + CellPrefabPath);
            if (confirmBtn != null)
                confirmBtn.interactable = false;
            return;
        }

        float totalWidth = candidatePlayerIds.Count * CellWidth + (candidatePlayerIds.Count - 1) * CellSpacing;
        float startX = -(totalWidth - CellWidth) * 0.5f;

        for (int i = 0; i < candidatePlayerIds.Count; i++)
        {
            int playerId = candidatePlayerIds[i];

            var go = Instantiate(cellPrefab, playerRoot);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(CellWidth, CellHeight);
            rt.anchoredPosition = new Vector2(startX + i * (CellWidth + CellSpacing), 0f);

            var cell = go.GetComponent<PlayerSelectCellControl>();
            if (cell == null)
            {
                GameLog.Error("玩家格子预制体上缺少 PlayerSelectCellControl 组件: " + CellPrefabPath);
                Destroy(go);
                continue;
            }

            cell.Setup(playerId, false, OnCellClicked);
            cells.Add(cell);
        }

        int initialId = candidatePlayerIds.Contains(defaultSelectedId) ? defaultSelectedId : candidatePlayerIds[0];
        SetSelected(initialId);
    }

    // 点击某个格子：切换选中高亮
    private void OnCellClicked(int playerId)
    {
        SetSelected(playerId);
    }

    private void SetSelected(int playerId)
    {
        selectedPlayerId = playerId;
        foreach (var cell in cells)
            cell.SetSelected(cell.PlayerId == playerId);
    }

    // 按钮监听幂等：重复 Initialize 时先移除旧监听再绑定
    private void BindButtons()
    {
        if (confirmBtn != null)
        {
            confirmBtn.onClick.RemoveAllListeners();
            confirmBtn.onClick.AddListener(OnConfirmClicked);
        }
        else
        {
            GameLog.Error("玩家选择面板缺少确定按钮引用");
        }

        if (cancelBtn != null)
        {
            cancelBtn.onClick.RemoveAllListeners();
            cancelBtn.onClick.AddListener(OnCancelClicked);
        }
        else
        {
            GameLog.Error("玩家选择面板缺少取消按钮引用");
        }
    }

    private void ClearCells()
    {
        for (int i = playerRoot.childCount - 1; i >= 0; i--)
            Destroy(playerRoot.GetChild(i).gameObject);
        cells.Clear();
    }

    private void OnConfirmClicked()
    {
        PlayClickSound();
        HidePanel();

        if (selectedPlayerId < 0)
        {
            GameLog.Warn("玩家选择面板确认时未选中任何玩家");
            return;
        }
        confirmCallback?.Invoke(selectedPlayerId);
    }

    private void OnCancelClicked()
    {
        PlayClickSound();
        HidePanel();
        cancelCallback?.Invoke();
    }

    private static void PlayClickSound()
    {
        if (GameManager.Instance == null)
        {
            GameLog.Error("玩家选择面板播放点击音效失败：GameManager 未初始化");
            return;
        }
        GameManager.Instance.PlaySound("Sounds/click");
    }

    private static void HidePanel()
    {
        if (PanelManager.Instance == null)
        {
            GameLog.Error("玩家选择面板关闭失败：PanelManager 未初始化");
            return;
        }
        PanelManager.Instance.HidePlayerSelect();
    }
}
