using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 七巧板多边形填充图形：按顶点顺序生成三角扇网格（仅用于凸多边形）。
/// 顶点使用本地坐标，配合 RectTransform 的旋转/缩放实现拼块造型。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class TangramPolygonGraphic : MaskableGraphic, ICanvasRaycastFilter
{
    private Vector2[][] polygons = new Vector2[0][];
    private Texture texture;

    /// <summary>底图纹理（为空时使用纯色填充）。</summary>
    public override Texture mainTexture
    {
        get { return texture != null ? texture : base.mainTexture; }
    }

    /// <summary>设置多边形底图纹理，颜色仍由 color 染色保留。</summary>
    public void SetTexture(Texture tex)
    {
        if (texture == tex)
            return;
        texture = tex;
        SetMaterialDirty();
        SetVerticesDirty();
    }

    /// <summary>设置多边形顶点（本地坐标，需按顺序围成凸多边形）。</summary>
    public void SetPoints(Vector2[] pts)
    {
        polygons = new[] { pts ?? new Vector2[0] };
        SetVerticesDirty();
    }

    /// <summary>设置多个多边形（每个都是凸多边形），合并成一个网格绘制，相邻边不会露出底色缝。</summary>
    public void SetPolygons(Vector2[][] polys)
    {
        polygons = polys ?? new Vector2[0][];
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (polygons == null)
            return;

        bool hasTexture = texture != null;
        Color32 color32 = color;
        for (int p = 0; p < polygons.Length; p++)
        {
            var points = polygons[p];
            if (points == null || points.Length < 3)
                continue;

            // 有底图时按顶点包围盒映射 UV，让木纹完整铺满整块拼图
            float minX = 0f, minY = 0f, width = 1f, height = 1f;
            if (hasTexture)
            {
                minX = minY = float.MaxValue;
                float maxX = float.MinValue, maxY = float.MinValue;
                for (int i = 0; i < points.Length; i++)
                {
                    minX = Mathf.Min(minX, points[i].x);
                    minY = Mathf.Min(minY, points[i].y);
                    maxX = Mathf.Max(maxX, points[i].x);
                    maxY = Mathf.Max(maxY, points[i].y);
                }
                width = Mathf.Max(0.0001f, maxX - minX);
                height = Mathf.Max(0.0001f, maxY - minY);
            }

            int start = vh.currentVertCount;
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 uv = hasTexture
                    ? new Vector2((points[i].x - minX) / width, (points[i].y - minY) / height)
                    : Vector2.zero;
                vh.AddVert(points[i], color32, uv);
            }

            // 凸多边形三角扇
            for (int i = 1; i < points.Length - 1; i++)
                vh.AddTriangle(start, start + i, start + i + 1);
        }
    }

    /// <summary>命中检测使用真实多边形，避免相邻拼块的包围盒互相遮挡点击。</summary>
    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        if (polygons == null || polygons.Length == 0 || polygons[0].Length < 3)
            return false;

        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out local))
            return false;
        return PointInPolygon(local, polygons[0]);
    }

    private static bool PointInPolygon(Vector2 p, Vector2[] poly)
    {
        bool inside = false;
        int j = poly.Length - 1;
        for (int i = 0; i < poly.Length; i++)
        {
            if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
            {
                inside = !inside;
            }
            j = i;
        }
        return inside;
    }
}
