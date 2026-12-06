using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 小游戏选择面板（与每日答题平级）：提供七巧板、华容道两个入口。
/// 小游戏不限制每日次数，每个关卡首次通关按难度发放科技点。
/// 全屏预制体来自 Resources/Prefabs/UIs/GameMiniGamePanel.prefab。
/// </summary>
public class GameMiniGamePanel : MonoBehaviour
{
    /// <summary>全屏面板预制体路径（Resources 下）</summary>
    private const string PrefabPath = "Prefabs/UIs/GameMiniGamePanel";
    /// <summary>小游戏背景音乐（Resources 下）</summary>
    private const string BgmPath = "BGMs/minigame";

    private static GameMiniGamePanel instance;

    private Action onClosed;
    private bool buttonsBound;
    /// <summary>进入小游戏前的背景音乐，关闭时恢复</summary>
    private string previousBgm;

    [SerializeField] private Button closeBtn;
    [SerializeField] private Button tangramBtn;
    [SerializeField] private Button huarongBtn;
    [SerializeField] private TMP_Text tipText;

    /// <summary>打开小游戏选择面板。parent 为所在面板根节点；onClosed 在关闭时回调。</summary>
    public static void Show(Transform parent, Action onClosed)
    {
        if (parent == null)
        {
            GameLog.Error("GameMiniGamePanel.Show: parent 为空，无法打开小游戏面板");
            return;
        }
        if (instance != null)
        {
            instance.onClosed = onClosed;
            instance.transform.SetAsLastSibling();
            return;
        }

        var prefab = Resources.Load<GameObject>(PrefabPath);
        if (prefab == null)
        {
            GameLog.Error("GameMiniGamePanel.Show: 预制体加载失败 " + PrefabPath);
            return;
        }

        var go = Instantiate(prefab, parent, false);
        var comp = go.GetComponent<GameMiniGamePanel>();
        if (comp == null)
        {
            GameLog.Error("GameMiniGamePanel.Show: 预制体缺少 GameMiniGamePanel 组件");
            Destroy(go);
            return;
        }

        instance = comp;
        comp.onClosed = onClosed;
        comp.transform.SetAsLastSibling();
        comp.Initialize();
    }

    /// <summary>关闭当前小游戏面板（如果存在）。</summary>
    public static void Close()
    {
        if (instance != null)
            instance.CloseSelf();
    }

    private void Initialize()
    {
        EnterBgm();
        BindButtons();
    }

    /// <summary>进入小游戏：记录当前 BGM 并切换到小游戏背景音乐</summary>
    private void EnterBgm()
    {
        if (BGMPlayer.Instance == null)
            return;
        previousBgm = BGMPlayer.Instance.CurrentPath;
        BGMPlayer.Instance.PlaySound(BgmPath);
    }

    /// <summary>退出小游戏：恢复进入前的背景音乐</summary>
    private void ExitBgm()
    {
        if (BGMPlayer.Instance == null || string.IsNullOrEmpty(previousBgm))
        {
            previousBgm = null;
            return;
        }
        BGMPlayer.Instance.PlaySound(previousBgm);
        previousBgm = null;
    }

    private void BindButtons()
    {
        if (buttonsBound)
            return;
        buttonsBound = true;
        if (closeBtn != null) closeBtn.onClick.AddListener(CloseSelf);
        if (tangramBtn != null) tangramBtn.onClick.AddListener(OpenTangram);
        if (huarongBtn != null) huarongBtn.onClick.AddListener(OpenHuarong);
        if (tipText != null)
            tipText.text = "每个关卡首次通关可获得对应难度的科技点";
    }

    private void OpenTangram()
    {
        StudentTangramView.Show(GetOverlayParent(), null);
    }

    private void OpenHuarong()
    {
        GameHuarongPanel.Show(GetOverlayParent(), null);
    }

    /// <summary>小游戏与选择面板挂在同一父节点上，保证叠在面板上方。</summary>
    private Transform GetOverlayParent()
    {
        if (transform.parent != null)
            return transform.parent;
        if (PanelManager.Instance != null)
            return PanelManager.Instance.transform;
        return transform;
    }

    private void CloseSelf()
    {
        ExitBgm();
        if (onClosed != null)
            onClosed();
        if (instance == this)
            instance = null;
        Destroy(gameObject);
    }
}
