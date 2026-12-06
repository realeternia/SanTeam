using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 华容道单个拼块：木质底图 + 武将头像。支持按住拖动，只能沿单轴滑动，
/// 可吸附到合法格位；边界与碰撞由 GameHuarongPanel 通过 ClampDelta 计算。
/// </summary>
public class HuarongPieceView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    /// <summary>拼块与相邻拼块/棋盘边缘之间留的像素缝隙</summary>
    public const float PieceGap = 6f;
    /// <summary>头像占拼块短边的比例</summary>
    private const float HeadFillRatio = 0.72f;

    /// <summary>拼块类型：0=2x2 1=2x1横 2=1x2竖 3=1x1</summary>
    public int PieceType;
    /// <summary>横向占格数</summary>
    public int WidthCells;
    /// <summary>纵向占格数</summary>
    public int HeightCells;
    /// <summary>当前所在列（左上角，0开始）</summary>
    public int Col;
    /// <summary>当前所在行（左上角，0开始）</summary>
    public int Row;

    /// <summary>把请求的格位移裁剪为合法位移（由面板注入）</summary>
    public Func<HuarongPieceView, Vector2Int, Vector2Int> ClampDelta;
    /// <summary>拖动结束并真正移动后回调，参数为实际格位移</summary>
    public Action<HuarongPieceView, Vector2Int> OnMoved;

    private RectTransform rt;
    private RectTransform dragParent;
    private Image headImage;
    private float cellSize;
    private Vector2 pointerStartLocal;
    private Vector2 dragStartAnchored;
    private Vector2Int pendingDelta;
    private bool dragging;
    private bool locked;

    /// <summary>初始化拼块外观。tint 为木纹染色，wood 为木纹底图，heroIcon 为武将头像。</summary>
    public void Setup(int type, int widthCells, int heightCells, float cellPixels, Color tint, Sprite wood, Sprite heroIcon)
    {
        PieceType = type;
        WidthCells = widthCells;
        HeightCells = heightCells;
        cellSize = cellPixels;
        locked = false;
        dragging = false;
        pendingDelta = Vector2Int.zero;

        rt = transform as RectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(widthCells * cellSize - PieceGap, heightCells * cellSize - PieceGap);

        var body = GetComponent<Image>();
        if (body == null)
            body = gameObject.AddComponent<Image>();
        body.sprite = wood;
        body.color = tint;
        body.raycastTarget = true;

        var headTransform = transform.Find("Head");
        if (headTransform == null)
        {
            GameLog.Error("HuarongPieceView.Setup: 预制体缺少 Head 子节点");
            return;
        }
        headImage = headTransform.GetComponent<Image>();
        if (headImage == null)
        {
            GameLog.Error("HuarongPieceView.Setup: Head 子节点缺少 Image");
            return;
        }

        float headSize = Mathf.Min(widthCells, heightCells) * cellSize * HeadFillRatio;
        headImage.rectTransform.sizeDelta = new Vector2(headSize, headSize);
        headImage.rectTransform.anchoredPosition = Vector2.zero;
        headImage.sprite = heroIcon;
        headImage.preserveAspect = true;
        headImage.raycastTarget = false;
    }

    /// <summary>设置逻辑格位并立即把拼块摆到对应锚点坐标。</summary>
    public void SetCell(int col, int row, Vector2 anchoredPosition)
    {
        Col = col;
        Row = row;
        dragStartAnchored = anchoredPosition;
        if (rt == null)
            rt = transform as RectTransform;
        rt.anchoredPosition = anchoredPosition;
    }

    /// <summary>锁定拼块（该关已通关，不再响应拖动）。</summary>
    public void Lock()
    {
        locked = true;
        dragging = false;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (locked || eventData.button != PointerEventData.InputButton.Left)
            return;
        dragParent = rt.parent as RectTransform;
        if (dragParent == null)
            return;

        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(dragParent, eventData.position, eventData.pressEventCamera, out local))
            return;

        pointerStartLocal = local;
        dragStartAnchored = rt.anchoredPosition;
        pendingDelta = Vector2Int.zero;
        dragging = true;
        transform.SetAsLastSibling();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!dragging || locked || dragParent == null)
            return;

        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(dragParent, eventData.position, eventData.pressEventCamera, out local))
            return;

        Vector2 delta = local - pointerStartLocal;
        Vector2Int raw;
        if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
            raw = new Vector2Int(Mathf.RoundToInt(delta.x / cellSize), 0);
        else
            raw = new Vector2Int(0, -Mathf.RoundToInt(delta.y / cellSize));

        Vector2Int clamped = ClampDelta != null ? ClampDelta(this, raw) : raw;
        pendingDelta = clamped;
        rt.anchoredPosition = dragStartAnchored + new Vector2(clamped.x * cellSize, -clamped.y * cellSize);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!dragging)
            return;
        dragging = false;

        if (pendingDelta == Vector2Int.zero)
        {
            rt.anchoredPosition = dragStartAnchored;
            return;
        }

        Vector2Int moved = pendingDelta;
        pendingDelta = Vector2Int.zero;
        Col += moved.x;
        Row += moved.y;
        dragStartAnchored += new Vector2(moved.x * cellSize, -moved.y * cellSize);
        rt.anchoredPosition = dragStartAnchored;

        if (OnMoved != null)
            OnMoved(this, moved);
    }
}
