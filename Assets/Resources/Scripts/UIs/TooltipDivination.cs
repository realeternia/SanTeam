using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CommonConfig;

// 占卜（强化符文）Tooltip：图标 + 名称（按品质上色）+ 描述。
// 结构复用 ToolTipHeroAttr 预制体的图标与文字控件（与 TooltipItem 同一套做法）；
// 由 PanelManager.GetTooltip<TooltipDivination>() 按需创建，BagControl / 占卜面板调用 ShowTooltip(configId) 显示。
public class TooltipDivination : BaseTooltip
{
    private const float Width = 500f;          // 提示框宽度
    private const float IconSize = 80f;        // 图标边长
    private const float NameRowHeight = 40f;   // 名称行高

    private static GameObject attrPrefab;      // 属性格预制体缓存（复用 ToolTipHeroAttr 的图标/文字控件）

    private Image imgIcon;   // 强化符文图标
    private TMP_Text textName; // 名称（按品质上色）
    private TMP_Text textDes;  // 描述（自动换行）

    protected override void Awake()
    {
        base.Awake();
        CreateControls();
    }

    // 复用属性格预制体创建控件：图标(左上) + 名称(图标右侧) + 描述(图标下方)
    private void CreateControls()
    {
        if (attrPrefab == null)
            attrPrefab = Resources.Load<GameObject>("Prefabs/ToolTipHeroAttr");
        if (attrPrefab == null)
        {
            GameLog.Error("TooltipDivination 属性格预制体加载失败: Prefabs/ToolTipHeroAttr");
            return;
        }

        // 图标（左上角）
        var iconGo = Instantiate(attrPrefab, rect);
        var iconCell = iconGo.GetComponent<TooltipHeroAttr>();
        if (iconCell == null || iconCell.img == null)
        {
            GameLog.Error("TooltipDivination 属性格预制体缺少 TooltipHeroAttr 组件或图标控件");
            Destroy(iconGo);
        }
        else
        {
            imgIcon = iconCell.img;
            imgIcon.rectTransform.SetParent(rect, false);
            var rt = imgIcon.rectTransform;
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(20, -20);
            rt.sizeDelta = new Vector2(IconSize, IconSize);
            imgIcon.preserveAspect = true;
            imgIcon.raycastTarget = false;
            imgIcon.gameObject.SetActive(false);
            Destroy(iconGo);
        }

        // 名称（图标右侧）
        var nameGo = Instantiate(attrPrefab, rect);
        var nameCell = nameGo.GetComponent<TooltipHeroAttr>();
        if (nameCell == null || nameCell.text == null)
        {
            GameLog.Error("TooltipDivination 属性格预制体缺少 TooltipHeroAttr 组件或文字控件");
            Destroy(nameGo);
        }
        else
        {
            textName = nameCell.text;
            textName.rectTransform.SetParent(rect, false);
            var rt = textName.rectTransform;
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(115, -25);
            rt.sizeDelta = new Vector2(Width - 135, NameRowHeight);
            textName.fontSize = 30;
            textName.enableWordWrapping = false;
            textName.gameObject.SetActive(false);
            Destroy(nameGo);
        }

        // 描述（图标下方）
        var desGo = Instantiate(attrPrefab, rect);
        var desCell = desGo.GetComponent<TooltipHeroAttr>();
        if (desCell == null || desCell.text == null)
        {
            GameLog.Error("TooltipDivination 属性格预制体缺少 TooltipHeroAttr 组件或文字控件");
            Destroy(desGo);
        }
        else
        {
            textDes = desCell.text;
            textDes.rectTransform.SetParent(rect, false);
            var rt = textDes.rectTransform;
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(20, -110);
            rt.sizeDelta = new Vector2(Width - 40, 30);
            textDes.fontSize = 22;
            textDes.enableWordWrapping = true;
            textDes.gameObject.SetActive(false);
            Destroy(desGo);
        }
    }

    /// <summary>显示指定占卜配置的提示（图标 + 名称 + 描述）</summary>
    public void ShowTooltip(int configId)
    {
        if (!DivinationConfig.HasConfig(configId))
        {
            GameLog.Warn("TooltipDivination.ShowTooltip 配置不存在 id=" + configId);
            HideTooltip();
            return;
        }
        var cfg = DivinationConfig.GetConfig(configId);

        float currentY = 20f;

        // 图标
        if (imgIcon != null)
        {
            var sprite = Resources.Load<Sprite>("Textures/Divination/" + cfg.Icon);
            if (sprite == null)
                GameLog.Error("TooltipDivination 图标缺失: Textures/Divination/" + cfg.Icon);
            imgIcon.sprite = sprite;
            imgIcon.color = SysColor.Divination.GetQualityTint(cfg.Quality);
            imgIcon.gameObject.SetActive(true);
        }
        currentY += IconSize + 10f;

        // 名称（按品质上色）
        if (textName != null)
        {
            string nameHex = ColorUtility.ToHtmlStringRGB(SysColor.Divination.GetQualityTint(cfg.Quality));
            textName.text = "<color=#" + nameHex + ">" + cfg.Name + "</color>";
            textName.gameObject.SetActive(true);
        }

        // 描述（占卜次数受限时追加一行提示，如「可出现于第2、3次占卜」）
        if (textDes != null && !string.IsNullOrEmpty(cfg.Des))
        {
            textDes.gameObject.SetActive(true);
            string slotsHint = FormatSlotsHint(cfg.Slots);
            textDes.text = string.IsNullOrEmpty(slotsHint) ? cfg.Des : cfg.Des + "\n" + slotsHint;
            textDes.rectTransform.anchoredPosition = new Vector2(20, -currentY);
            textDes.rectTransform.sizeDelta = new Vector2(Width - 40, textDes.preferredHeight);
            currentY += textDes.preferredHeight + 15f;
        }
        else if (textDes != null)
        {
            textDes.gameObject.SetActive(false);
        }

        // 调整背景大小，走基类统一显示/定位逻辑（同一时刻只显示一个、贴边不出屏）
        rect.sizeDelta = new Vector2(Width, Mathf.Max(60f, currentY));
        Show();
    }

    // 占卜次数提示：全部 1,2,3 时返回空（不显示）；否则如「可出现于第2、3次占卜」
    private static string FormatSlotsHint(string slots)
    {
        if (string.IsNullOrEmpty(slots))
            return "";
        var list = new List<int>();
        foreach (var seg in slots.Split(','))
        {
            if (int.TryParse(seg.Trim(), out int n))
                list.Add(n);
        }
        list.Sort();
        if (list.Count == 0 || (list.Count >= 3 && list[0] == 1 && list[1] == 2 && list[2] == 3))
            return "";
        return "可出现于第" + string.Join("、", list) + "次占卜";
    }
}
