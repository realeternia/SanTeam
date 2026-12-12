using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 通用小游戏选关面板：3 列网格、垂直滚动，格子来自 Resources/Prefabs/UIs/Cells/MinigameLevelSelectCell。
/// 华容道 / 七巧板共用，选中格子后关闭面板并把关卡索引回调给调用方。
/// 全屏预制体来自 Resources/Prefabs/UIs/MinigameLevelSelectPanel.prefab。
/// </summary>
public class MinigameLevelSelectPanel : MonoBehaviour
{
    /// <summary>选关面板预制体路径（Resources 下）</summary>
    private const string PrefabPath = "Prefabs/UIs/MinigameLevelSelectPanel";
    /// <summary>选关格子预制体路径（Resources 下）</summary>
    private const string CellPrefabPath = "Prefabs/UIs/Cells/MinigameLevelSelectCell";
    /// <summary>网格列数</summary>
    private const int ColumnCount = 3;

    private static MinigameLevelSelectPanel instance;

    /// <summary>选关格子数据</summary>
    public class LevelItem
    {
        /// <summary>关卡名（显示在格子上）</summary>
        public string name;
        /// <summary>难度（1~5 星）</summary>
        public int difficulty;
        /// <summary>是否已通关</summary>
        public bool cleared;
    }

    [SerializeField] private TMP_Text titleText;
    [SerializeField] private Button closeBtn;
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private RectTransform content;

    private Action<int> onSelected;
    private Action onClosed;
    private GameObject cellPrefab;
    private readonly List<MinigameLevelSelectCell> cells = new List<MinigameLevelSelectCell>();

    /// <summary>打开选关面板。levels 为关卡数据，currentIndex 高亮当前关卡，onSelected 在选中后回调关卡索引。</summary>
    public static void Show(Transform parent, string title, List<LevelItem> levels, int currentIndex,
        Action<int> onSelected, Action onClosed = null)
    {
        if (parent == null)
        {
            GameLog.Error("MinigameLevelSelectPanel.Show: parent 为空，无法打开选关面板");
            return;
        }
        if (instance != null)
        {
            Destroy(instance.gameObject);
            instance = null;
        }

        var prefab = Resources.Load<GameObject>(PrefabPath);
        if (prefab == null)
        {
            GameLog.Error("MinigameLevelSelectPanel.Show: 预制体加载失败 " + PrefabPath);
            return;
        }

        var go = Instantiate(prefab, parent, false);
        var comp = go.GetComponent<MinigameLevelSelectPanel>();
        if (comp == null)
        {
            GameLog.Error("MinigameLevelSelectPanel.Show: 预制体缺少 MinigameLevelSelectPanel 组件");
            Destroy(go);
            return;
        }

        instance = comp;
        comp.onSelected = onSelected;
        comp.onClosed = onClosed;
        comp.transform.SetAsLastSibling();
        comp.Initialize(title, levels, currentIndex);
    }

    private void Initialize(string title, List<LevelItem> levels, int currentIndex)
    {
        if (titleText != null)
            titleText.text = title;
        if (closeBtn != null)
            closeBtn.onClick.AddListener(CloseSelf);

        cellPrefab = Resources.Load<GameObject>(CellPrefabPath);
        if (cellPrefab == null)
            GameLog.Error("MinigameLevelSelectPanel: 选关格子预制体加载失败 " + CellPrefabPath);

        BuildCells(levels, currentIndex);
    }

    private void BuildCells(List<LevelItem> levels, int currentIndex)
    {
        if (content == null)
        {
            GameLog.Error("MinigameLevelSelectPanel: 预制体缺少 content");
            return;
        }

        for (int i = content.childCount - 1; i >= 0; i--)
        {
            var child = content.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
        cells.Clear();

        if (levels == null || levels.Count == 0 || cellPrefab == null)
            return;

        // 按难度升序展示（同难度保持原有先后），点击回调仍用原始索引，调用方映射不受影响
        var order = new List<int>(levels.Count);
        for (int i = 0; i < levels.Count; i++)
            order.Add(i);
        order.Sort((a, b) =>
        {
            int cmp = levels[a].difficulty.CompareTo(levels[b].difficulty);
            return cmp != 0 ? cmp : a.CompareTo(b);
        });

        int currentDisplayIndex = -1;
        for (int i = 0; i < order.Count; i++)
        {
            int levelIndex = order[i];
            var item = levels[levelIndex];
            var go = Instantiate(cellPrefab, content, false);
            var cell = go.GetComponent<MinigameLevelSelectCell>();
            if (cell == null)
            {
                GameLog.Error("MinigameLevelSelectPanel: 选关格子预制体缺少 MinigameLevelSelectCell 组件");
                Destroy(go);
                continue;
            }
            cell.Bind(levelIndex, item.name, item.difficulty, item.cleared, levelIndex == currentIndex, OnCellClicked);
            cells.Add(cell);
            if (levelIndex == currentIndex)
                currentDisplayIndex = cells.Count - 1;
        }

        if (currentDisplayIndex >= 0)
            ScrollTo(currentDisplayIndex);
    }

    /// <summary>把当前关卡所在行滚到可见区域中部。</summary>
    private void ScrollTo(int index)
    {
        if (scrollRect == null || content == null || cells.Count == 0)
            return;

        index = Mathf.Clamp(index, 0, cells.Count - 1);
        Canvas.ForceUpdateCanvases();

        var cell = (RectTransform)cells[index].transform;
        float contentHeight = content.rect.height;
        var viewport = scrollRect.viewport != null ? scrollRect.viewport : (RectTransform)scrollRect.transform;
        float viewHeight = viewport.rect.height;
        float maxScroll = contentHeight - viewHeight;
        if (maxScroll <= 1f)
            return;

        float offset = -cell.anchoredPosition.y - viewHeight * 0.5f;
        scrollRect.verticalNormalizedPosition = Mathf.Clamp01(1f - offset / maxScroll);
    }

    private void OnCellClicked(int index)
    {
        var callback = onSelected;
        CloseSelf();
        callback?.Invoke(index);
    }

    private void CloseSelf()
    {
        var closed = onClosed;
        onClosed = null;
        onSelected = null;
        if (instance == this)
            instance = null;
        Destroy(gameObject);
        closed?.Invoke();
    }
}
