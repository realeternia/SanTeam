using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 七巧板单个拼块：支持鼠标拖动、点选；旋转/翻转由面板上的按钮触发。
/// 由 StudentTangramView 创建并负责吸附/完成判定。
/// </summary>
public class TangramPieceView : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    /// <summary>拼块渲染时向外扩的像素，避免相邻拼块之间露出底色缝</summary>
    private const float EdgeInflate = 1.5f;

    /// <summary>拼块类型：0 大三角 1 中三角 2 小三角 3 正方形 4 平行四边形</summary>
    public int PieceType;
    /// <summary>是否已锁定（本题已完成，不再响应操作）</summary>
    public bool Placed;
    /// <summary>是否左右翻转（镜像）</summary>
    public bool Flipped;
    /// <summary>当前旋转角度（度，逆时针）</summary>
    public float RotationDeg;

    /// <summary>点选回调</summary>
    public Action<TangramPieceView> OnSelected;
    /// <summary>旋转/翻转后回调</summary>
    public Action<TangramPieceView> OnChanged;
    /// <summary>开始拖动回调（用于拼块离开目标格时恢复灰色轮廓）</summary>
    public Action<TangramPieceView> OnDragStarted;
    /// <summary>拖动结束后回调（用于吸附判定）</summary>
    public Action<TangramPieceView> OnDragFinished;

    private RectTransform rt;
    private TangramPolygonGraphic graphic;
    private Vector2[] basePoints;
    private float unit;
    private Color baseColor;
    private RectTransform dragParent;
    private Vector2 grabOffset;
    private bool dragging;

    public RectTransform Rect { get { return rt; } }
    public TangramPolygonGraphic Graphic { get { return graphic; } }
    public Vector2[] BasePoints { get { return basePoints; } }

    /// <summary>初始化拼块外观。basePoints 为以重心为原点的本地顶点（单位：格），texture 为底图纹理。</summary>
    public void Setup(int type, Vector2[] centeredPoints, float unitPixels, Color color, Texture texture)
    {
        PieceType = type;
        basePoints = centeredPoints;
        unit = unitPixels;
        baseColor = color;
        Placed = false;
        Flipped = false;
        RotationDeg = 0f;

        rt = transform as RectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);

        // CanvasRenderer 是 Graphic 渲染/射线检测的必要组件，批量创建时可能不会自动补上
        if (GetComponent<CanvasRenderer>() == null)
            gameObject.AddComponent<CanvasRenderer>();

        graphic = GetComponent<TangramPolygonGraphic>();
        if (graphic == null)
            graphic = gameObject.AddComponent<TangramPolygonGraphic>();
        graphic.color = color;
        graphic.SetTexture(texture);
        graphic.raycastTarget = true;

        Vector2[] scaled = new Vector2[centeredPoints.Length];
        // 顶点以重心为原点，矩形需覆盖所有顶点（Graphic 的矩形区域用于鼠标命中检测）
        float maxAbsX = 0f, maxAbsY = 0f;
        for (int i = 0; i < centeredPoints.Length; i++)
        {
            scaled[i] = centeredPoints[i] * unitPixels;
            // 稍微向外扩，抵消相邻拼块边缘抗锯齿时露出的底缝
            float len = scaled[i].magnitude;
            if (len > 0.01f)
                scaled[i] += scaled[i] / len * EdgeInflate;
            maxAbsX = Mathf.Max(maxAbsX, Mathf.Abs(scaled[i].x));
            maxAbsY = Mathf.Max(maxAbsY, Mathf.Abs(scaled[i].y));
        }
        rt.sizeDelta = new Vector2(maxAbsX * 2f + 24f, maxAbsY * 2f + 24f);
        graphic.SetPoints(scaled);

        ApplyTransform();
    }

    /// <summary>把拼块直接吸附到目标变换</summary>
    /// <summary>把拼块移到目标格位置（仍可继续拖动、旋转、翻转）。</summary>
    public void PlaceAt(Vector2 anchoredPos, float rotationDeg, bool flipped)
    {
        RotationDeg = NormalizeAngle(rotationDeg);
        Flipped = flipped;
        rt.anchoredPosition = anchoredPos;
        ApplyTransform();
    }

    /// <summary>在当前位置锁定拼块（题目完成时调用）。</summary>
    public void Lock()
    {
        Placed = true;
        dragging = false;
        if (graphic != null)
        {
            graphic.color = baseColor;
            graphic.raycastTarget = false;
        }
    }

    /// <summary>设置选中状态（选中时提亮，便于按钮操作）</summary>
    public void SetSelected(bool selected)
    {
        if (graphic == null)
            return;
        graphic.color = selected ? Color.Lerp(baseColor, Color.white, 0.35f) : baseColor;
    }

    /// <summary>计算拼块当前在父容器坐标系下的顶点</summary>
    public Vector2[] GetCurrentPoints()
    {
        var result = new Vector2[basePoints.Length];
        float rad = RotationDeg * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        Vector2 pos = rt.anchoredPosition;
        for (int i = 0; i < basePoints.Length; i++)
        {
            float x = basePoints[i].x * unit;
            float y = basePoints[i].y * unit;
            if (Flipped)
                x = -x;
            result[i] = new Vector2(x * cos - y * sin, x * sin + y * cos) + pos;
        }
        return result;
    }

    public static float NormalizeAngle(float angle)
    {
        angle %= 360f;
        if (angle < 0f)
            angle += 360f;
        return angle;
    }

    private void ApplyTransform()
    {
        if (rt == null)
            return;
        rt.localRotation = Quaternion.Euler(0f, 0f, RotationDeg);
        rt.localScale = new Vector3(Flipped ? -1f : 1f, 1f, 1f);
    }

    /// <summary>按角度旋转（正数逆时针，负数顺时针），由面板按钮调用。</summary>
    public void RotateBy(float deltaDeg)
    {
        if (Placed)
            return;
        RotationDeg = NormalizeAngle(RotationDeg + deltaDeg);
        ApplyTransform();
        if (OnChanged != null)
            OnChanged(this);
    }

    /// <summary>左右翻转，由面板按钮调用。</summary>
    public void FlipPiece()
    {
        if (Placed)
            return;
        Flipped = !Flipped;
        ApplyTransform();
        if (OnChanged != null)
            OnChanged(this);
    }

    // ---------------- 鼠标交互 ----------------

    public void OnPointerDown(PointerEventData eventData)
    {
        if (Placed)
            return;
        if (eventData.button != PointerEventData.InputButton.Left)
            return;
        transform.SetAsLastSibling();
        if (OnSelected != null)
            OnSelected(this);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        dragging = false;
        if (Placed || eventData.button != PointerEventData.InputButton.Left)
            return;

        dragParent = rt.parent as RectTransform;
        if (dragParent == null)
            return;

        Vector2 local;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(dragParent, eventData.position, eventData.pressEventCamera, out local))
        {
            grabOffset = rt.anchoredPosition - local;
            dragging = true;
            transform.SetAsLastSibling();
            if (OnDragStarted != null)
                OnDragStarted(this);
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!dragging || Placed || dragParent == null)
            return;

        Vector2 local;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(dragParent, eventData.position, eventData.pressEventCamera, out local))
            rt.anchoredPosition = local + grabOffset;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!dragging)
            return;
        dragging = false;
        if (OnDragFinished != null)
            OnDragFinished(this);
    }

}
