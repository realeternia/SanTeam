using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 生成玩家选择相关预制体：
/// Assets/Resources/Prefabs/UIs/Cells/PlayerSelectCell.prefab（玩家格子）
/// Assets/Resources/Prefabs/UIs/GamePlayerSelectPanel.prefab（全屏面板）
/// 仅在预制体缺失时自动生成一次；也可通过菜单 Tools/UI/生成玩家选择面板 Prefab 手动重新生成。
/// </summary>
[InitializeOnLoad]
public static class PlayerSelectPanelPrefabBuilder
{
    private const string CellPrefabPath = "Assets/Resources/Prefabs/UIs/Cells/PlayerSelectCell.prefab";
    private const string PanelPrefabPath = "Assets/Resources/Prefabs/UIs/GamePlayerSelectPanel.prefab";
    private const string FontPath = "Assets/Resources/Fonts/HeiTi SDF.asset";

    static PlayerSelectPanelPrefabBuilder()
    {
        EditorApplication.delayCall += AutoGenerate;
        // Play 模式下重编译会导致 delayCall 丢失：回到编辑模式时再补一次缺失检查
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode)
            AutoGenerate();
    }

    private static void AutoGenerate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        bool cellExists = AssetDatabase.LoadAssetAtPath<GameObject>(CellPrefabPath) != null;
        bool panelExists = AssetDatabase.LoadAssetAtPath<GameObject>(PanelPrefabPath) != null;
        if (cellExists && panelExists)
            return;
        Generate();
    }

    [MenuItem("Tools/UI/生成玩家选择面板 Prefab")]
    public static void Generate()
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null)
            font = TMP_Settings.defaultFontAsset;

        GenerateCellPrefab(font);
        GeneratePanelPrefab(font);

        AssetDatabase.SaveAssets();
    }

    // 玩家格子：底色 + 头像 + 名字，整格可点击
    private static void GenerateCellPrefab(TMP_FontAsset font)
    {
        var root = new GameObject("PlayerSelectCell", typeof(RectTransform), typeof(Image), typeof(Button),
            typeof(PlayerSelectCellControl));
        var rt = root.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(180f, 220f);

        var bg = root.GetComponent<Image>();
        bg.color = SysColor.Theme.CellNormal;
        bg.raycastTarget = true;

        var btn = root.GetComponent<Button>();
        btn.targetGraphic = bg;

        // 头像图保持 Image 默认白色，加载成功后直接显示原图（不额外染色）
        var avatarRt = CreateRect(root.transform, "Avatar", new Vector2(140f, 140f), new Vector2(0f, 20f));
        var avatarImg = avatarRt.gameObject.AddComponent<Image>();
        avatarImg.raycastTarget = false;
        var nameText = CreateText(root.transform, "Name", "", 26f, SysColor.Tangram.Text,
            TextAlignmentOptions.Center, new Vector2(0f, -82f), new Vector2(170f, 40f), font);

        var cell = root.GetComponent<PlayerSelectCellControl>();
        var so = new SerializedObject(cell);
        so.FindProperty("bgImg").objectReferenceValue = bg;
        so.FindProperty("avatarImg").objectReferenceValue = avatarImg;
        so.FindProperty("nameText").objectReferenceValue = nameText;
        so.FindProperty("button").objectReferenceValue = btn;
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, CellPrefabPath);
        Object.DestroyImmediate(root);

        GameLog.Info("玩家选择格子 Prefab 已生成：" + CellPrefabPath);
    }

    // 全屏面板：遮罩背景 + 标题 + 格子容器 + 底部取消/确定
    private static void GeneratePanelPrefab(TMP_FontAsset font)
    {
        var root = new GameObject("GamePlayerSelectPanel", typeof(RectTransform), typeof(Image),
            typeof(PlayerSelectPanelControl));
        var rt = root.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        var bg = root.GetComponent<Image>();
        bg.color = SysColor.Theme.CellNormalDark;
        bg.raycastTarget = true;

        var title = CreateText(root.transform, "Title", "选择玩家", 46f, SysColor.Tangram.Text,
            TextAlignmentOptions.Center, new Vector2(0f, 380f), new Vector2(600f, 60f), font);
        var playersRoot = CreateRect(root.transform, "PlayersRoot", new Vector2(1000f, 300f), Vector2.zero);
        var cancelBtn = CreateButton(root.transform, "CancelBtn", "取消", new Vector2(-260f, -470f),
            new Vector2(160f, 56f), SysColor.UI.DropDownNormal, font);
        var confirmBtn = CreateButton(root.transform, "ConfirmBtn", "确定", new Vector2(260f, -470f),
            new Vector2(160f, 56f), SysColor.UI.MatchColor, font);

        var panel = root.GetComponent<PlayerSelectPanelControl>();
        var so = new SerializedObject(panel);
        so.FindProperty("playerRoot").objectReferenceValue = playersRoot;
        so.FindProperty("titleText").objectReferenceValue = title;
        so.FindProperty("confirmBtn").objectReferenceValue = confirmBtn;
        so.FindProperty("cancelBtn").objectReferenceValue = cancelBtn;
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PanelPrefabPath);
        Object.DestroyImmediate(root);

        GameLog.Info("玩家选择面板 Prefab 已生成：" + PanelPrefabPath);
    }

    private static RectTransform CreateRect(Transform parent, string name, Vector2 size, Vector2 pos)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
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
        labelText.color = SysColor.Tangram.Text;
        labelText.alignment = TextAlignmentOptions.Center;
        labelText.raycastTarget = false;
        return btn;
    }
}
