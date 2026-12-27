using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CommonConfig;

// 战场底部信息栏：默认左右两栏（左己方/右对手），分屏时底部四栏（左半屏己方|对手 + 右半屏己方|对手）
// 每栏一行 cell（英雄 cell + 末尾的小兵汇总 cell，血条/攻击生命评级/防御魔法）；顶部「收起」按钮条透明
public class HeroInfoGroup : MonoBehaviour
{
    // 旧场景 PanelSide1/PanelSide2 面板遗留字段（旧面板已停用，仅保留引用供外部关闭旧节点）
    public GameObject heroInfoRectSide1;
    public GameObject heroInfoRectSide2;
    public GameObject heroPrefab;

    [SerializeField] private RectTransform barRect;
    [SerializeField] private RectTransform[] columnRects;
    [SerializeField] private Image[] columnBgs;
    [SerializeField] private RectTransform[] rowsRoots;
    [SerializeField] private Button toggleButton;
    [SerializeField] private TMP_Text toggleLabel;

    private const int ColumnCount = 4;
    private const float CellWidth = 152f;
    private const float CompactCellWidth = 64f;
    private const float CellHeight = 120f;
    private const float CellGap = 4f;
    private const float ReferenceBarWidth = 1600f; // Canvas 参考宽度（1600×1080），用于布局尚未刷新时的兜底
    private const float TopStripHeight = 40f;
    private const float ColumnTopPad = 4f;
    private const float ColumnBottomPad = 4f;
    private const float CollapsedHeight = TopStripHeight;

    // 小兵图标：兵种配置 Img 为空时按兵种 Id 兜底（玩家近战/远程小兵）
    private const int SoldierMeleeId = 500001;
    private const int SoldierRangedId = 500002;
    private const string SoldierMeleeIconPath = "Textures/UnitPic/sod1";
    private const string SoldierRangedIconPath = "Textures/UnitPic/sod2";

    private readonly int[] columnHeroCounts = new int[ColumnCount];
    private readonly List<HeroInfo>[] columnHeroes =
    {
        new List<HeroInfo>(), new List<HeroInfo>(), new List<HeroInfo>(), new List<HeroInfo>()
    };
    private readonly HeroInfo[] soldierCells = new HeroInfo[ColumnCount];
    private readonly int[] soldierIconIds = new int[ColumnCount]; // 每栏当前小兵 cell 已加载的兵种 Id，0=未加载
    private readonly int[] soldierTotalMax = new int[ColumnCount]; // 每栏本场小兵总数峰值（单位阵亡出列后仍保留总数）
    private const float SortCheckInterval = 0.25f;
    // 紧凑卡片一栏最多显示 6 个 cell：优先最强的 5 个存活英雄 + 存活小兵，小兵阵亡后第 6 格让给英雄
    private const int CompactMaxCells = 6;
    private readonly long[] columnSignatures = new long[ColumnCount]; // 每栏显示状态签名（阵亡/强度/小兵变化），变化后重排
    private readonly List<HeroInfo> layoutBuffer = new List<HeroInfo>();
    private readonly List<HeroInfo> aliveHeroBuffer = new List<HeroInfo>();
    private readonly List<HeroInfo> deadHeroBuffer = new List<HeroInfo>();
    private float sortCheckTimer;
    private int activeColumnCount = 2;
    private bool collapsed;
    private bool toggleBound;

    void Awake()
    {
        // 场景里旧的 PanelSide1 阵容面板组件已停用，不再校验新信息栏绑定
        if (heroInfoRectSide1 != null)
            return;
        BindToggle();
        ValidateBindings();
    }

    // 定时检测各栏阵亡/强度变化，变化时重排（存活的移到前面，紧凑栏位由未显示且存活的强者顶上）
    void Update()
    {
        sortCheckTimer += Time.unscaledDeltaTime;
        if (sortCheckTimer < SortCheckInterval)
            return;
        sortCheckTimer = 0f;
        CheckDeadOrder();
    }

    private void CheckDeadOrder()
    {
        for (int col = 0; col < ColumnCount; col++)
        {
            long signature = ComputeColumnSignature(col);
            if (signature == columnSignatures[col])
                continue;
            columnSignatures[col] = signature;
            LayoutColumn(col);
        }
    }

    // 本栏显示状态签名：英雄数量、各英雄阵亡/强度、小兵阵亡状态与总数峰值
    private long ComputeColumnSignature(int col)
    {
        long signature = 17;
        var list = columnHeroes[col];
        signature = signature * 31 + list.Count;
        for (int i = 0; i < list.Count; i++)
        {
            var info = list[i];
            if (info == null)
                continue;
            signature = signature * 31 + (info.IsDead ? 1 : 0);
            signature = signature * 31 + info.StrengthScore;
        }
        var soldier = soldierCells[col];
        signature = signature * 31 + (soldier != null && soldier.IsDead ? 1 : 0);
        signature = signature * 31 + soldierTotalMax[col];
        return signature;
    }

    private void BindToggle()
    {
        if (toggleBound || toggleButton == null)
            return;
        toggleBound = true;
        toggleButton.onClick.AddListener(() => SetCollapsed(!collapsed));
    }

    private void ValidateBindings()
    {
        if (barRect == null)
            GameLog.Error("战场信息栏缺少 barRect 绑定");
        if (toggleButton == null)
            GameLog.Error("战场信息栏缺少 toggleButton 绑定");
        if (toggleLabel == null)
            GameLog.Error("战场信息栏缺少 toggleLabel 绑定");
        for (int i = 0; i < ColumnCount; i++)
        {
            if (columnRects == null || i >= columnRects.Length || columnRects[i] == null)
                GameLog.Error("战场信息栏缺少 columnRects[" + i + "] 绑定");
            if (columnBgs == null || i >= columnBgs.Length || columnBgs[i] == null)
                GameLog.Error("战场信息栏缺少 columnBgs[" + i + "] 绑定");
            if (rowsRoots == null || i >= rowsRoots.Length || rowsRoots[i] == null)
                GameLog.Error("战场信息栏缺少 rowsRoots[" + i + "] 绑定");
        }
    }

    // 设置某栏底色（按该栏所属玩家颜色生成的低饱和度底色）
    public void SetColumnBgColor(int column, Color color)
    {
        if (columnBgs == null || column < 0 || column >= columnBgs.Length || columnBgs[column] == null)
            return;
        columnBgs[column].color = color;
    }

    // 配置本场栏位数量：2=单屏（左己方右对手），4=分屏（左半屏己方|对手 + 右半屏己方|对手）
    public void Configure(int columnCount)
    {
        activeColumnCount = Mathf.Clamp(columnCount, 2, ColumnCount);
        collapsed = false;
        ResetRows();
        ApplyColumnLayout();
        if (toggleLabel != null)
            toggleLabel.text = "收起";
        ApplyColumnVisibility();
        RefreshBarHeight();
    }

    // 清空英雄行与小兵 cell（新一场开始）
    public void Reset()
    {
        collapsed = false;
        ResetRows();
        if (toggleLabel != null)
            toggleLabel.text = "收起";
        ApplyColumnVisibility();
        RefreshBarHeight();
    }

    // 只清空 cell（切换观战目标时重建，不影响栏位数量与收起状态）
    public void ResetRows()
    {
        for (int i = 0; i < ColumnCount; i++)
        {
            columnHeroCounts[i] = 0;
            columnHeroes[i].Clear();
            soldierCells[i] = null;
            soldierIconIds[i] = 0;
            soldierTotalMax[i] = 0;
            columnSignatures[i] = 0;
            if (rowsRoots == null || i >= rowsRoots.Length || rowsRoots[i] == null)
                continue;
            foreach (Transform child in rowsRoots[i])
                Destroy(child.gameObject);
            CreateSoldierCell(i);
        }
        RefreshBarHeight();
    }

    // 每栏末尾固定一个小兵汇总 cell（存活数/总血量），复用英雄 cell 预制体
    private void CreateSoldierCell(int column)
    {
        if (heroPrefab == null || rowsRoots == null || column >= rowsRoots.Length || rowsRoots[column] == null)
            return;
        var sprite = Instantiate(heroPrefab, rowsRoots[column]);
        var info = sprite.GetComponent<HeroInfo>();
        if (info == null)
        {
            GameLog.Error("战场信息栏小兵 cell 创建失败：预制体缺少 HeroInfo 组件");
            Destroy(sprite);
            return;
        }
        info.SetCompact(false);
        info.SetSoldier(0, 0, 0, 0);
        soldierCells[column] = info;
    }

    public HeroInfo AddHero(int column, int heroId, int level)
    {
        if (column < 0 || column >= activeColumnCount)
        {
            GameLog.Warn("战场信息栏 AddHero 跳过：非法栏位 " + column);
            return null;
        }
        if (rowsRoots == null || column >= rowsRoots.Length || rowsRoots[column] == null || heroPrefab == null)
        {
            GameLog.Error("战场信息栏 AddHero 失败：栏位容器或英雄行预制体缺失");
            return null;
        }

        HeroInfo heroInfo = Instantiate(heroPrefab, rowsRoots[column]).GetComponent<HeroInfo>();
        if (heroInfo == null)
        {
            GameLog.Error("战场信息栏 AddHero 失败：英雄行预制体缺少 HeroInfo 组件");
            return null;
        }

        var heroCfg = HeroConfig.GetConfig(heroId);
        if (heroCfg == null)
        {
            GameLog.Error("战场信息栏 AddHero 失败：英雄配置不存在 heroId=" + heroId);
        }
        else
        {
            heroInfo.SetHeaderSprite(Resources.Load<Sprite>("Textures/Skins/" + heroCfg.Icon));
            heroInfo.SetHeroName(heroCfg.Name, SysColor.GetQualityColor(HeroScenario.GetQuality(heroCfg)));
            heroInfo.SetHeroLevel(level.ToString());
            heroInfo.SetJobIcon(heroCfg);
        }

        columnHeroCounts[column]++;
        columnHeroes[column].Add(heroInfo);
        LayoutColumn(column);
        RefreshBarHeight();
        return heroInfo;
    }

    // 栏内 cell 从左到右排列（英雄在前、小兵汇总 cell 在最后）：每个栏位独立判断，
    // 常规 cell 宽 152 放不下该栏全部 cell 时，本栏整体切换为紧凑 cell（宽 64）；
    // 紧凑时一栏最多显示 6 个 cell：优先最强的 5 个存活英雄 + 存活小兵，小兵阵亡后第 6 格让给英雄，
    // 未显示的存活英雄在已显示单位阵亡后按强度顶上来
    private void LayoutColumn(int column)
    {
        if (column < 0 || column >= ColumnCount)
            return;
        var list = columnHeroes[column];
        var soldier = soldierCells[column];
        int totalN = list.Count + (soldier != null ? 1 : 0);
        if (totalN <= 0)
            return;
        float sectionWidth = rowsRoots != null && column < rowsRoots.Length && rowsRoots[column] != null && rowsRoots[column].rect.width > 1f
            ? rowsRoots[column].rect.width
            : ReferenceBarWidth / activeColumnCount - 16f;
        bool compact = totalN * CellWidth + CellGap * (totalN - 1) > sectionWidth;

        layoutBuffer.Clear();
        if (compact)
            BuildCompactVisibleCells(column, layoutBuffer);
        else
            BuildAllCellsInOrder(column, layoutBuffer);

        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] != null)
                list[i].SetVisible(false);
        }
        if (soldier != null)
            soldier.SetVisible(false);

        int n = layoutBuffer.Count;
        if (n <= 0)
            return;
        float cellWidth = compact ? CompactCellWidth : CellWidth;
        float fitWidth = (sectionWidth - CellGap * (n - 1)) / n;
        cellWidth = Mathf.Max(Mathf.Min(cellWidth, fitWidth), 1f);

        for (int i = 0; i < n; i++)
        {
            var info = layoutBuffer[i];
            info.SetVisible(true);
            info.SetCompact(compact);
            ApplyCellRect(info, i, cellWidth);
        }
    }

    // 常规布局：全部 cell 都显示，存活英雄靠前、阵亡英雄移到后面（组内保持原顺序），小兵固定最后
    private void BuildAllCellsInOrder(int column, List<HeroInfo> visible)
    {
        var list = columnHeroes[column];
        for (int pass = 0; pass < 2; pass++)
        {
            bool wantDead = pass == 1;
            for (int i = 0; i < list.Count; i++)
            {
                var info = list[i];
                if (info == null || info.IsDead != wantDead)
                    continue;
                visible.Add(info);
            }
        }
        var soldier = soldierCells[column];
        if (soldier != null)
            visible.Add(soldier);
    }

    // 紧凑布局：最多 6 格，存活英雄按强度降序优先（存活小兵占 1 格时为 5 个，小兵阵亡/无小兵时为 6 个）；
    // 存活单位不足时用阵亡英雄按强度降序补位，仍不足才补小兵 cell
    private void BuildCompactVisibleCells(int column, List<HeroInfo> visible)
    {
        var list = columnHeroes[column];
        var soldier = soldierCells[column];
        bool soldierAlive = soldier != null && soldierTotalMax[column] > 0 && !soldier.IsDead;
        int heroSlots = CompactMaxCells - (soldierAlive ? 1 : 0);
        aliveHeroBuffer.Clear();
        deadHeroBuffer.Clear();
        for (int i = 0; i < list.Count; i++)
        {
            var info = list[i];
            if (info == null)
                continue;
            InsertByStrength(info.IsDead ? deadHeroBuffer : aliveHeroBuffer, info);
        }
        for (int i = 0; i < aliveHeroBuffer.Count && visible.Count < heroSlots; i++)
            visible.Add(aliveHeroBuffer[i]);
        for (int i = 0; i < deadHeroBuffer.Count && visible.Count < heroSlots; i++)
            visible.Add(deadHeroBuffer[i]);
        if (soldier != null && (soldierAlive || visible.Count < CompactMaxCells))
            visible.Add(soldier);
    }

    // 按强度降序插入（强度相同保持原顺序）
    private static void InsertByStrength(List<HeroInfo> sorted, HeroInfo info)
    {
        int score = info.StrengthScore;
        int index = sorted.Count;
        while (index > 0 && sorted[index - 1].StrengthScore < score)
            index--;
        sorted.Insert(index, info);
    }

    private static void ApplyCellRect(HeroInfo info, int index, float cellWidth)
    {
        var rect = info.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(index * (cellWidth + CellGap), 0f);
        rect.sizeDelta = new Vector2(cellWidth, CellHeight);
    }

    // 更新某栏小兵汇总 cell：存活数/总数、总血量与百分比；soldierId 用于取兵种图标
    public void SetSoldierData(int column, int alive, int total, int curHp, int maxHp, int soldierId)
    {
        if (column < 0 || column >= ColumnCount)
            return;
        var cell = soldierCells[column];
        if (cell == null)
        {
            GameLog.Error("战场信息栏缺少小兵 cell，栏位 " + column);
            return;
        }
        RefreshSoldierIcon(column, cell, soldierId);
        // 总数取本场峰值：小兵阵亡出列后仍显示 0/5 而不是 0/0
        if (total > soldierTotalMax[column])
            soldierTotalMax[column] = total;
        cell.SetSoldier(alive, soldierTotalMax[column], curHp, maxHp);
    }

    // 兵种图标只在兵种变化时加载一次，避免每帧 Resources.Load
    private void RefreshSoldierIcon(int column, HeroInfo cell, int soldierId)
    {
        if (soldierIconIds[column] == soldierId)
            return;
        soldierIconIds[column] = soldierId;
        cell.SetHeaderSprite(LoadSoldierIcon(soldierId));
    }

    // 兵种配置配了 Img（且导入为 Sprite）时优先用；否则玩家近战/远程小兵用 UnitPic 兜底图
    private static Sprite LoadSoldierIcon(int soldierId)
    {
        if (soldierId <= 0)
            return null;
        string path = null;
        var cfg = SoldierConfig.GetConfig(soldierId);
        if (cfg != null && !string.IsNullOrEmpty(cfg.Img))
            path = cfg.Img;
        if (string.IsNullOrEmpty(path))
        {
            if (soldierId == SoldierMeleeId)
                path = SoldierMeleeIconPath;
            else if (soldierId == SoldierRangedId)
                path = SoldierRangedIconPath;
        }
        if (string.IsNullOrEmpty(path))
            return null;
        var sprite = Resources.Load<Sprite>(path);
        if (sprite == null)
            GameLog.Warn("战场信息栏小兵图标加载失败（资源不是 Sprite）: " + path);
        return sprite;
    }

    public void SetCollapsed(bool value)
    {
        collapsed = value;
        if (toggleLabel != null)
            toggleLabel.text = collapsed ? "展开" : "收起";
        ApplyColumnVisibility();
        RefreshBarHeight();
    }

    private void ApplyColumnVisibility()
    {
        for (int i = 0; i < ColumnCount; i++)
        {
            if (columnRects == null || i >= columnRects.Length || columnRects[i] == null)
                continue;
            columnRects[i].gameObject.SetActive(i < activeColumnCount && !collapsed);
        }
    }

    // 2栏时每栏占半屏，4栏时每栏占四分之一屏；顶部留出透明的「收起」按钮条
    private void ApplyColumnLayout()
    {
        if (columnRects == null)
            return;
        float frac = 1f / activeColumnCount;
        float topOffset = TopStripHeight + ColumnTopPad;
        for (int i = 0; i < ColumnCount; i++)
        {
            if (i >= columnRects.Length || columnRects[i] == null)
                continue;
            var rect = columnRects[i];
            rect.anchorMin = new Vector2(i * frac, 0f);
            rect.anchorMax = new Vector2((i + 1) * frac, 1f);
            rect.anchoredPosition = new Vector2(0f, (ColumnBottomPad - topOffset) * 0.5f);
            rect.sizeDelta = new Vector2(-8f, -(topOffset + ColumnBottomPad));
        }
    }

    // 信息栏固定为单行 cell 高度；收起时只留顶部按钮条
    private void RefreshBarHeight()
    {
        if (barRect == null)
            return;
        float height = collapsed
            ? CollapsedHeight
            : TopStripHeight + ColumnTopPad + CellHeight + ColumnBottomPad;
        barRect.sizeDelta = new Vector2(barRect.sizeDelta.x, height);
    }
}
