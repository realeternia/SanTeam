using TMPro;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 为已有 SaveLoadPanel 预制体补写「剧本选择面板」静态节点：
/// ScenarioPanel（标题/描述/头像行/剧本行/确定按钮/玩家选择按钮/剧本格子模板）。
/// 仅在根节点下缺少 ScenarioPanel 时自动生成一次；也可通过菜单 Tools/UI/生成剧本选择面板 Prefab 节点 强制重建。
/// </summary>
[InitializeOnLoad]
public static class SaveLoadScenarioPrefabBuilder
{
    private const string PrefabPath = "Assets/Resources/Prefabs/UIs/SaveLoadPanel.prefab";
    private const string ScenarioPanelName = "ScenarioPanel";

    static SaveLoadScenarioPrefabBuilder()
    {
        EditorApplication.delayCall += AutoGenerate;
        // Play 模式下重编译会丢失 delayCall：回到编辑模式时再补一次缺失检查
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

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
            return;
        if (prefab.transform.Find(ScenarioPanelName) != null)
            return;

        Generate(false);
    }

    [MenuItem("Tools/UI/生成剧本选择面板 Prefab 节点")]
    public static void GenerateFromMenu()
    {
        Generate(true);
    }

    private static void Generate(bool rebuild)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            GameLog.Error("剧本选择面板构建器：未找到预制体 " + PrefabPath);
            return;
        }

        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (root == null)
        {
            GameLog.Error("剧本选择面板构建器：加载预制体内容失败 " + PrefabPath);
            return;
        }

        try
        {
            var existing = root.transform.Find(ScenarioPanelName);
            if (existing != null)
            {
                if (!rebuild)
                    return;
                Object.DestroyImmediate(existing.gameObject);
            }

            var textTemplate = FindTextTemplate(root.transform);
            if (textTemplate == null)
                GameLog.Warn("剧本选择面板构建器：未找到可复用的 TMP 文本节点，回退默认字体");

            BuildScenarioPanel(root.transform, textTemplate);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            GameLog.Info("剧本选择面板节点已写入预制体：" + PrefabPath);
        }
        catch (System.Exception e)
        {
            GameLog.Error("剧本选择面板构建器：生成失败 " + e.Message);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
    }

    // 复用预制体已有 TMP 文本的字体资源与材质，保证新文本字体一致
    private static TMP_Text FindTextTemplate(Transform root)
    {
        var texts = root.GetComponentsInChildren<TMP_Text>(true);
        foreach (var text in texts)
        {
            if (text != null && text.font != null)
                return text;
        }
        return null;
    }

    private static void BuildScenarioPanel(Transform root, TMP_Text textTemplate)
    {
        var panelGo = new GameObject(ScenarioPanelName, typeof(RectTransform), typeof(Image));
        panelGo.transform.SetParent(root, false);

        var panelRt = panelGo.GetComponent<RectTransform>();
        panelRt.anchorMin = Vector2.zero;
        panelRt.anchorMax = Vector2.one;
        panelRt.offsetMin = Vector2.zero;
        panelRt.offsetMax = Vector2.zero;

        var panelImg = panelGo.GetComponent<Image>();
        panelImg.color = SysColor.Theme.CellNormalDark;
        panelImg.raycastTarget = true;

        CreateText(panelGo.transform, "ScenarioTitle", "选择剧本",
            new Vector2(0f, 300f), new Vector2(800f, 90f), 60f, textTemplate);
        CreateText(panelGo.transform, "ScenarioDes", "",
            new Vector2(0f, -60f), new Vector2(1200f, 100f), 30f, textTemplate);
        CreateRect(panelGo.transform, "ScenarioAvatars", new Vector2(1050f, 96f), new Vector2(0f, -150f));
        CreateRect(panelGo.transform, "ScenarioRow", new Vector2(1440f, 192f), new Vector2(0f, 120f));
        CreateConfirmButton(panelGo.transform, textTemplate);
        CreatePlayerSelectButton(panelGo.transform, textTemplate);
        CreateCellTemplate(panelGo.transform);

        panelGo.SetActive(false);
    }

    // 确定按钮：绿色底 + 居中文字，点击逻辑由运行时绑定
    private static void CreateConfirmButton(Transform parent, TMP_Text textTemplate)
    {
        var go = new GameObject("ScenarioConfirm", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, -300f);
        rt.sizeDelta = new Vector2(200f, 80f);

        var img = go.GetComponent<Image>();
        img.color = SysColor.UI.ConfirmGreen;
        img.raycastTarget = true;

        var btn = go.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = img;

        CreateText(go.transform, "Text (TMP)", "确定",
            Vector2.zero, new Vector2(200f, 80f), 36f, textTemplate);
    }

    // 右下角玩家选择按钮：头像 + 名字 + 「选择」标签，点击逻辑由运行时绑定
    private static void CreatePlayerSelectButton(Transform parent, TMP_Text textTemplate)
    {
        var go = new GameObject("ScenarioPlayerSelect", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(540f, -380f);
        rt.sizeDelta = new Vector2(200f, 200f);

        var bg = go.GetComponent<Image>();
        bg.color = SysColor.UI.DropDownNormal;
        bg.raycastTarget = true;

        var btn = go.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = bg;

        var avatarGo = new GameObject("Avatar", typeof(RectTransform), typeof(Image));
        avatarGo.transform.SetParent(go.transform, false);
        var avatarRt = avatarGo.GetComponent<RectTransform>();
        avatarRt.anchorMin = avatarRt.anchorMax = new Vector2(0.5f, 0.5f);
        avatarRt.pivot = new Vector2(0.5f, 0.5f);
        avatarRt.anchoredPosition = new Vector2(0f, 30f);
        avatarRt.sizeDelta = new Vector2(120f, 120f);
        var avatarImg = avatarGo.GetComponent<Image>();
        avatarImg.preserveAspect = true;
        avatarImg.raycastTarget = false;

        CreateText(go.transform, "Name", "",
            new Vector2(0f, -62f), new Vector2(180f, 36f), 26f, textTemplate);
        CreateText(go.transform, "Label", "选择",
            new Vector2(0f, -96f), new Vector2(180f, 30f), 22f, textTemplate);
    }

    // 剧本格子模板：运行时按剧本配置实例化（RawImage + Button）
    private static void CreateCellTemplate(Transform parent)
    {
        var go = new GameObject("ScenarioCellTemplate", typeof(RectTransform), typeof(RawImage), typeof(Button));
        go.transform.SetParent(parent, false);

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(432f, 192f);

        var rawImg = go.GetComponent<RawImage>();
        rawImg.raycastTarget = true;

        var btn = go.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = rawImg;

        go.SetActive(false);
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

    private static TMP_Text CreateText(Transform parent, string name, string content,
        Vector2 pos, Vector2 size, float fontSize, TMP_Text template)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var text = go.GetComponent<TMP_Text>();
        if (template != null)
        {
            text.font = template.font;
            text.fontSharedMaterial = template.fontSharedMaterial;
        }
        else
        {
            text.font = TMP_Settings.defaultFontAsset;
        }

        text.text = content;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.enableWordWrapping = false;
        return text;
    }
}
