using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 生成华容道全屏面板预制体：Assets/Resources/Prefabs/UIs/GameHuarongPanel.prefab。
/// 仅在预制体不存在时自动生成一次；也可通过菜单 Tools/UI/生成华容道面板 Prefab 手动重新生成。
/// </summary>
[InitializeOnLoad]
public static class HuarongPanelPrefabBuilder
{
    private const string PrefabPath = "Assets/Resources/Prefabs/UIs/GameHuarongPanel.prefab";
    private const string FontPath = "Assets/Resources/Fonts/HeiTi SDF.asset";
    private const string WoodPath = "Assets/Resources/Textures/gamewood.png";

    private const float BoardCenterX = -240f;
    private const float BoardCenterY = -20f;
    private const float CellSize = 150f;

    static HuarongPanelPrefabBuilder()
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

    [MenuItem("Tools/UI/生成华容道面板 Prefab")]
    public static void Generate()
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null)
            font = TMP_Settings.defaultFontAsset;

        var wood = AssetDatabase.LoadAssetAtPath<Sprite>(WoodPath);
        if (wood == null)
            GameLog.Error("华容道 PrefabBuilder: 木纹底图加载失败 " + WoodPath);

        var root = new GameObject("GameHuarongPanel", typeof(RectTransform), typeof(Image), typeof(GameHuarongPanel));
        var rootRt = root.GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;

        var bg = root.GetComponent<Image>();
        bg.color = SysColor.Huarong.Background;
        bg.raycastTarget = true;

        CreateImage(root.transform, "BoardFrame", SysColor.Huarong.BoardFrame,
            new Vector2(CellSize * 4f + 40f, CellSize * 5f + 40f), new Vector2(BoardCenterX, BoardCenterY), null);
        var board = CreateImage(root.transform, "BoardBg", SysColor.Huarong.BoardBg,
            new Vector2(CellSize * 4f, CellSize * 5f), new Vector2(BoardCenterX, BoardCenterY), wood);

        var pieceLayer = CreateLayer(root.transform, "PieceLayer");
        var goal = CreateImage(pieceLayer, "GoalHighlight", SysColor.Huarong.Goal,
            new Vector2(CellSize * 2f - 6f, CellSize * 2f - 6f),
            new Vector2(BoardCenterX, BoardCenterY - CellSize * 1.5f), null);
        var pieceTemplate = CreatePieceTemplate(pieceLayer, wood);

        CreateText(root.transform, "Title", "华容道", 46f, Color.white, TextAlignmentOptions.Center,
            new Vector2(BoardCenterX, 500f), new Vector2(600f, 60f), false, font);
        var progress = CreateText(root.transform, "Progress", "", 26f, SysColor.Huarong.Text, TextAlignmentOptions.Center,
            new Vector2(BoardCenterX, 450f), new Vector2(700f, 40f), false, font);
        var tip = CreateText(root.transform, "Tip", "拖动方块移动，让曹操到达底部出口", 22f, SysColor.Huarong.Tip,
            TextAlignmentOptions.Center, new Vector2(BoardCenterX, -450f), new Vector2(700f, 36f), false, font);

        var levelName = CreateText(root.transform, "LevelName", "", 34f, SysColor.Huarong.Text, TextAlignmentOptions.Center,
            new Vector2(360f, 380f), new Vector2(300f, 50f), false, font);
        var moveText = CreateText(root.transform, "MoveText", "步数：0", 28f, SysColor.Huarong.Text, TextAlignmentOptions.Center,
            new Vector2(360f, 325f), new Vector2(300f, 40f), false, font);
        CreateText(root.transform, "Help", "拖动方块\n让曹操到达\n底部出口", 22f, SysColor.Huarong.Tip,
            TextAlignmentOptions.Center, new Vector2(360f, 30f), new Vector2(340f, 140f), true, font);

        var closeBtn = CreateButton(root.transform, "CloseBtn", "关闭",
            new Vector2(700f, 485f), new Vector2(140f, 54f), SysColor.UI.DropDownNormal, font);
        var prevBtn = CreateButton(root.transform, "PrevBtn", "上一关",
            new Vector2(280f, 230f), new Vector2(150f, 54f), SysColor.UI.DropDownNormal, font);
        var nextBtn = CreateButton(root.transform, "NextBtn", "下一关",
            new Vector2(460f, 230f), new Vector2(150f, 54f), SysColor.UI.MatchColor, font);
        var resetBtn = CreateButton(root.transform, "ResetBtn", "重来",
            new Vector2(360f, 155f), new Vector2(180f, 54f), SysColor.UI.DropDownNormal, font);

        var view = root.GetComponent<GameHuarongPanel>();
        var so = new SerializedObject(view);
        so.FindProperty("boardRect").objectReferenceValue = board.rectTransform;
        so.FindProperty("goalRect").objectReferenceValue = goal.rectTransform;
        so.FindProperty("pieceLayer").objectReferenceValue = pieceLayer;
        so.FindProperty("pieceTemplate").objectReferenceValue = pieceTemplate;
        so.FindProperty("progressText").objectReferenceValue = progress;
        so.FindProperty("levelNameText").objectReferenceValue = levelName;
        so.FindProperty("moveText").objectReferenceValue = moveText;
        so.FindProperty("tipText").objectReferenceValue = tip;
        so.FindProperty("closeBtn").objectReferenceValue = closeBtn;
        so.FindProperty("prevBtn").objectReferenceValue = prevBtn;
        so.FindProperty("resetBtn").objectReferenceValue = resetBtn;
        so.FindProperty("nextBtn").objectReferenceValue = nextBtn;
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();

        GameLog.Info("华容道面板 Prefab 已生成：" + PrefabPath);
    }

    private static HuarongPieceView CreatePieceTemplate(Transform parent, Sprite wood)
    {
        var go = new GameObject("PieceTemplate", typeof(RectTransform), typeof(Image), typeof(HuarongPieceView));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(CellSize, CellSize);

        var body = go.GetComponent<Image>();
        body.sprite = wood;
        body.color = Color.white;
        body.raycastTarget = true;

        var head = new GameObject("Head", typeof(RectTransform), typeof(Image));
        head.transform.SetParent(go.transform, false);
        var headRt = head.GetComponent<RectTransform>();
        headRt.anchorMin = headRt.anchorMax = new Vector2(0.5f, 0.5f);
        headRt.pivot = new Vector2(0.5f, 0.5f);
        headRt.sizeDelta = new Vector2(CellSize * 0.72f, CellSize * 0.72f);
        headRt.anchoredPosition = Vector2.zero;
        var headImage = head.GetComponent<Image>();
        headImage.raycastTarget = false;
        headImage.preserveAspect = true;

        go.SetActive(false);
        return go.GetComponent<HuarongPieceView>();
    }

    private static Image CreateImage(Transform parent, string name, Color color, Vector2 size, Vector2 pos, Sprite sprite)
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
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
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
        TextAlignmentOptions align, Vector2 pos, Vector2 size, bool wrap, TMP_FontAsset font)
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
        t.enableWordWrapping = wrap;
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
        labelText.fontSize = 24f;
        labelText.color = Color.white;
        labelText.alignment = TextAlignmentOptions.Center;
        labelText.raycastTarget = false;
        return btn;
    }
}
