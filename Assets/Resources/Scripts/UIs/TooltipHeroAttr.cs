using UnityEngine;
using UnityEngine.UI;
using TMPro;

// 属性单元格：图标 + 属性值（ToolTipHeroAttr.prefab，属性区每格一个）
public class TooltipHeroAttr : MonoBehaviour
{
    public Image img;
    public TMP_Text text;

    // 科技加成金色底图（运行时创建，默认隐藏）
    private static Sprite techBgSprite;
    private Image techBg;

    // 设置属性：图标 + 数值
    public void SetAttr(string icon, string value)
    {
        img.sprite = Resources.Load<Sprite>("Textures/Icons/" + icon);
        text.text = value;
    }

    /// <summary>科技天赋对当前属性有加成时，在图标后垫一层金色底图作为区分。</summary>
    public void SetTechBonus(bool active)
    {
        if (!active)
        {
            if (techBg != null)
                techBg.gameObject.SetActive(false);
            return;
        }
        if (techBg == null)
            CreateTechBg();
        techBg.gameObject.SetActive(true);
    }

    private void CreateTechBg()
    {
        var go = new GameObject("TechBonusBg", typeof(RectTransform), typeof(Image));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(transform, false);
        rt.SetAsFirstSibling(); // 压在图标下层
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);

        // 与 Icon 同中心、外扩一圈形成底框
        RectTransform iconRt = img != null ? img.rectTransform : null;
        rt.anchoredPosition = iconRt != null ? iconRt.anchoredPosition : new Vector2(-10f, 0f);
        Vector2 iconSize = iconRt != null ? iconRt.sizeDelta : new Vector2(38f, 38f);
        rt.sizeDelta = iconSize + new Vector2(8f, 8f);

        techBg = go.GetComponent<Image>();
        techBg.sprite = GetTechBgSprite();
        techBg.type = Image.Type.Sliced;
        techBg.color = SysColor.Tech.CoreColor; // 金色
        techBg.raycastTarget = false;
    }

    // 圆角方块底图（运行时生成一次并缓存；九宫格拉伸保证任意尺寸圆角不变形）
    private static Sprite GetTechBgSprite()
    {
        if (techBgSprite != null)
            return techBgSprite;

        const int size = 32;
        const float radius = 8f;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f;
                float py = y + 0.5f;
                // 距最近圆角圆心的距离：矩形内部点为 0，四角按圆弧衰减
                float cx = Mathf.Clamp(px, radius, size - radius);
                float cy = Mathf.Clamp(py, radius, size - radius);
                float dist = Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
                byte alpha = (byte)(Mathf.Clamp01(radius - dist + 0.5f) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        techBgSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f,
            0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        return techBgSprite;
    }
}
