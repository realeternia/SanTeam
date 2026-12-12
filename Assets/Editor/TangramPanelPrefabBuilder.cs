using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 生成七巧板全屏面板预制体：Assets/Resources/Prefabs/UIs/GameTangramPanel.prefab。
/// 仅在预制体不存在时自动生成一次；也可通过菜单 Tools/UI/生成七巧板面板 Prefab 手动重新生成。
/// </summary>
[InitializeOnLoad]
public static class TangramPanelPrefabBuilder
{
    private const string PrefabPath = "Assets/Resources/Prefabs/UIs/GameTangramPanel.prefab";
    private const string FontPath = "Assets/Resources/Fonts/HeiTi SDF.asset";

    private const float BoardCenterX = -400f;
    private const float BoardCenterY = 0f;

    static TangramPanelPrefabBuilder()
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

    [MenuItem("Tools/UI/生成七巧板面板 Prefab")]
    public static void Generate()
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null)
            font = TMP_Settings.defaultFontAsset;

        var root = new GameObject("GameTangramPanel", typeof(RectTransform), typeof(Image), typeof(StudentTangramView));
        var rootRt = root.GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;

        var bg = root.GetComponent<Image>();
        bg.color = SysColor.Tangram.Background;
        bg.raycastTarget = true;

        var board = CreateImage(root.transform, "BoardBg", SysColor.Tangram.BoardBg,
            new Vector2(720f, 880f), new Vector2(BoardCenterX, BoardCenterY));
        var ghostLayer = CreateLayer(root.transform, "GhostLayer");
        var pieceLayer = CreateLayer(root.transform, "PieceLayer");

        var title = CreateText(root.transform, "Title", "七巧板", 46f, Color.white, TextAlignmentOptions.Center,
            new Vector2(0f, 500f), new Vector2(600f, 60f), font);
        var progress = CreateText(root.transform, "Progress", "", 28f, SysColor.Tangram.Text, TextAlignmentOptions.Center,
            new Vector2(0f, 440f), new Vector2(700f, 40f), font);
        var tip = CreateText(root.transform, "Tip", "拖动拼块靠近轮廓会自动吸附，选中后可用按钮旋转 / 翻转", 24f, SysColor.Tangram.Tip,
            TextAlignmentOptions.Center, new Vector2(0f, -520f), new Vector2(1100f, 36f), font);

        var closeBtn = CreateButton(root.transform, "CloseBtn", "关闭",
            new Vector2(630f, 485f), new Vector2(140f, 56f), SysColor.UI.DropDownNormal, font);
        var resetBtn = CreateButton(root.transform, "ResetBtn", "重来",
            new Vector2(-260f, -470f), new Vector2(160f, 56f), SysColor.UI.DropDownNormal, font);
        var selectBtn = CreateButton(root.transform, "SelectBtn", "选关",
            new Vector2(260f, -470f), new Vector2(160f, 56f), SysColor.UI.MatchColor, font);
        var rotateLeftBtn = CreateButton(root.transform, "RotateLeftBtn", "左转",
            new Vector2(380f, -400f), new Vector2(120f, 50f), SysColor.UI.DropDownNormal, font);
        var rotateRightBtn = CreateButton(root.transform, "RotateRightBtn", "右转",
            new Vector2(510f, -400f), new Vector2(120f, 50f), SysColor.UI.DropDownNormal, font);
        var flipBtn = CreateButton(root.transform, "FlipBtn", "翻转",
            new Vector2(640f, -400f), new Vector2(120f, 50f), SysColor.UI.DropDownNormal, font);

        var view = root.GetComponent<StudentTangramView>();
        var so = new SerializedObject(view);
        so.FindProperty("boardRect").objectReferenceValue = board.GetComponent<RectTransform>();
        so.FindProperty("ghostLayer").objectReferenceValue = ghostLayer;
        so.FindProperty("pieceLayer").objectReferenceValue = pieceLayer;
        so.FindProperty("progressText").objectReferenceValue = progress;
        so.FindProperty("levelNameText").objectReferenceValue = title;
        so.FindProperty("tipText").objectReferenceValue = tip;
        so.FindProperty("closeBtn").objectReferenceValue = closeBtn;
        so.FindProperty("levelSelectBtn").objectReferenceValue = selectBtn;
        so.FindProperty("resetBtn").objectReferenceValue = resetBtn;
        so.FindProperty("rotateLeftBtn").objectReferenceValue = rotateLeftBtn;
        so.FindProperty("rotateRightBtn").objectReferenceValue = rotateRightBtn;
        so.FindProperty("flipBtn").objectReferenceValue = flipBtn;
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();

        GameLog.Info("七巧板面板 Prefab 已生成：" + PrefabPath);
    }

    private static GameObject CreateImage(Transform parent, string name, Color color, Vector2 size, Vector2 pos)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return go;
    }

    private static RectTransform CreateLayer(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return rt;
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
        labelText.fontSize = 26f;
        labelText.color = Color.white;
        labelText.alignment = TextAlignmentOptions.Center;
        labelText.raycastTarget = false;
        return btn;
    }
}
