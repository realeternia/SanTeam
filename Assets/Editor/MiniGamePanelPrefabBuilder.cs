using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 生成小游戏选择面板预制体：Assets/Resources/Prefabs/UIs/GameMiniGamePanel.prefab。
/// 仅在预制体不存在时自动生成一次；也可通过菜单 Tools/UI/生成小游戏面板 Prefab 手动重新生成。
/// </summary>
[InitializeOnLoad]
public static class MiniGamePanelPrefabBuilder
{
    private const string PrefabPath = "Assets/Resources/Prefabs/UIs/GameMiniGamePanel.prefab";
    private const string FontPath = "Assets/Resources/Fonts/HeiTi SDF.asset";

    static MiniGamePanelPrefabBuilder()
    {
        EditorApplication.delayCall += AutoGenerate;
    }

    private static void AutoGenerate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
            return;
        Generate();
    }

    [MenuItem("Tools/UI/生成小游戏面板 Prefab")]
    public static void Generate()
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null)
            font = TMP_Settings.defaultFontAsset;

        var root = new GameObject("GameMiniGamePanel", typeof(RectTransform), typeof(Image), typeof(GameMiniGamePanel));
        var rootRt = root.GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;

        var bg = root.GetComponent<Image>();
        bg.color = SysColor.Tangram.Background;
        bg.raycastTarget = true;

        CreateText(root.transform, "Title", "小游戏", 46f, Color.white, TextAlignmentOptions.Center,
            new Vector2(0f, 300f), new Vector2(600f, 60f), font);
        var tip = CreateText(root.transform, "Tip", "每个关卡首次通关可获得对应难度的科技点", 26f, SysColor.Tangram.Tip,
            TextAlignmentOptions.Center, new Vector2(0f, -200f), new Vector2(900f, 40f), font);

        var tangramBtn = CreateButton(root.transform, "TangramBtn", "七巧板",
            new Vector2(-220f, 60f), new Vector2(280f, 110f), SysColor.Tangram.LargePiece, font);
        var huarongBtn = CreateButton(root.transform, "HuarongBtn", "华容道",
            new Vector2(220f, 60f), new Vector2(280f, 110f), SysColor.Huarong.BigPiece, font);
        // 关闭按钮与小游戏内保持一致：右上角图标按钮
        var closeBtn = CreateCloseButton(root.transform);

        var view = root.GetComponent<GameMiniGamePanel>();
        var so = new SerializedObject(view);
        so.FindProperty("closeBtn").objectReferenceValue = closeBtn;
        so.FindProperty("tangramBtn").objectReferenceValue = tangramBtn;
        so.FindProperty("huarongBtn").objectReferenceValue = huarongBtn;
        so.FindProperty("tipText").objectReferenceValue = tip;
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();

        GameLog.Info("小游戏面板 Prefab 已生成：" + PrefabPath);
    }

    private static TMP_Text CreateText(Transform parent, string name, string text, float fontSize, Color color,
        TextAlignmentOptions align, Vector2 pos, Vector2 size, TMP_FontAsset font)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var t = go.GetComponent<TMP_Text>();
        t.font = font;
        t.text = text;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.enableWordWrapping = false;
        return t;
    }

    /// <summary>关闭按钮：与小游戏内一致，右上角 80x80 图标按钮。</summary>
    private static Button CreateCloseButton(Transform parent)
    {
        var go = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(-84f, -161f);
        rt.sizeDelta = new Vector2(80f, 80f);

        var img = go.GetComponent<Image>();
        img.color = Color.white;
        img.raycastTarget = true;
        img.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Textures/error.png");
        if (img.sprite == null)
            GameLog.Error("小游戏面板 Prefab：关闭图标加载失败 Assets/Resources/Textures/error.png");

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        return btn;
    }

    private static Button CreateButton(Transform parent, string name, string label, Vector2 pos, Vector2 size,
        Color color, TMP_FontAsset font)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;

        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = true;

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;

        var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelGo.transform.SetParent(go.transform, false);
        var labelRt = labelGo.GetComponent<RectTransform>();
        labelRt.anchorMin = Vector2.zero;
        labelRt.anchorMax = Vector2.one;
        labelRt.offsetMin = Vector2.zero;
        labelRt.offsetMax = Vector2.zero;
        var labelText = labelGo.GetComponent<TMP_Text>();
        labelText.font = font;
        labelText.text = label;
        labelText.fontSize = 32f;
        labelText.color = Color.white;
        labelText.alignment = TextAlignmentOptions.Center;
        labelText.raycastTarget = false;
        return btn;
    }
}
