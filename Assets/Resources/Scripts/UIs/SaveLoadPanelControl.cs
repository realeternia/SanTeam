using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using CommonConfig;

/// <summary>
/// 登录/存档面板：开始画面点击后展示存档列表（读档或新游戏），进入商店后隐藏。
/// 该脚本由 PanelManager 在加载 SaveLoadPanel 预制体时动态补挂，节点引用在 Awake 中按预制体结构查找。
/// </summary>
public class SaveLoadPanelControl : MonoBehaviour
{
    private GameObject startPanel;
    private TMP_Text startText;
    private GameObject loadGamePanel;
    private Button loadGameBtn;
    private Button newGameBtn;

    private Tween startTextTween;
    private const float StartPanelFadeDuration = 1.5f; // 开始面板点击后渐隐时长
    private bool startPanelClicked;

    // 存档列表容器（运行时创建）与生成的存档项
    private RectTransform loadItemRoot;
    private readonly List<LoadGameItem> loadItems = new List<LoadGameItem>();
    private int selectedSlot = -1;

    // 删除确认模式：>=0 表示待删除的槽位，此时两个按钮变为「取消删除/确认删除」
    private int pendingDeleteSlot = -1;
    private TMP_Text loadGameBtnText;
    private TMP_Text newGameBtnText;
    private string loadGameBtnOriginText;
    private string newGameBtnOriginText;

    // 剧本选择面板（新游戏时展示，节点来自预制体）：剧本格子 + 描述 + 高品质武将头像 + 确定按钮
    private GameObject scenarioPanel;
    private readonly List<int> scenarioIds = new List<int>();
    private readonly List<RawImage> scenarioImages = new List<RawImage>();
    private readonly List<RectTransform> scenarioRects = new List<RectTransform>();
    private int selectedScenarioId = -1;
    private TMP_Text scenarioDesText;
    private RectTransform scenarioAvatarRoot;
    private RectTransform scenarioRow;
    private RawImage scenarioCellTemplate;
    private Button scenarioConfirmBtn;

    // 剧本面板右下角的「选择」存档玩家按钮及其头像/名字
    private Button playerSelectBtn;
    private Image playerSelectAvatar;
    private TMP_Text playerSelectName;
    private int selectedPlayerId = PlayerBook.GetWang(); // 当前新游戏选择的存档玩家（默认旺仔200）

    // 开局模式下拉选择（右下）：单人/多人/多人合作 + 第二名玩家选择
    private Button scenarioModeBtn;
    private TMP_Text scenarioModeBtnText;
    private Transform scenarioModeMenu;
    private Button scenarioModeBlocker;
    private Button scenarioModeOptionSingleBtn;
    private Button scenarioModeOptionMultiBtn;
    private Button scenarioModeOptionCoopBtn;
    private bool modeMenuOpen;
    private Button playerSelect2Btn;
    private Image playerSelect2Avatar;
    private TMP_Text playerSelect2Name;
    private int selectedHumanCount = 1;
    private bool selectedTeamMode = false;
    private int selectedPlayerId2 = -1;

    private const float ScenarioImageWidth = 432f;  // 剧本图宽（720:320 = 72:32 等比）
    private const float ScenarioImageHeight = 192f; // 剧本图高（432:192 = 72:32）
    private const float ScenarioCardNormalScale = 0.82f;  // 未选中剧本卡片缩放（卡片堆叠显示）
    private const float ScenarioCardSelectedScale = 1.08f; // 选中剧本卡片放大倍数
    private const float ScenarioCardStep = 305f;          // 剧本卡片中心横向间距（小于未选中卡片宽度，形成堆叠）
    private const float ScenarioCardSelectedY = 12f;      // 选中剧本卡片上移量
    private const float ScenarioCardTweenDuration = 0.22f; // 剧本卡片选中/取消选中动画时长
    private const float ScenarioAvatarSize = 96f;   // 武将头像尺寸
    private const float ScenarioAvatarGap = 10f;    // 武将头像横向间距
    private const int ScenarioAvatarCount = 10;     // 预览的高品质武将数量

    private void Awake()
    {
        // 预制体未绑定脚本，节点引用按固定结构在运行时查找
        startPanel = transform.Find("StartPanel") != null ? transform.Find("StartPanel").gameObject : null;
        startText = transform.Find("StartPanel/Text (TMP)") != null ? transform.Find("StartPanel/Text (TMP)").GetComponent<TMP_Text>() : null;
        loadGamePanel = transform.Find("LoadSavePanel") != null ? transform.Find("LoadSavePanel").gameObject : null;
        loadGameBtn = transform.Find("LoadSavePanel/ButtonLoad") != null ? transform.Find("LoadSavePanel/ButtonLoad").GetComponent<Button>() : null;
        newGameBtn = transform.Find("LoadSavePanel/Cancel") != null ? transform.Find("LoadSavePanel/Cancel").GetComponent<Button>() : null;

        if (startPanel == null || startText == null || loadGamePanel == null || loadGameBtn == null || newGameBtn == null)
            GameLog.Error("SaveLoadPanelControl 子节点绑定失败，请检查 SaveLoadPanel 预制体结构");

        // 剧本选择面板为预制体中的静态节点（由 Editor 构建器写入）
        var scenarioRt = FindByPath<RectTransform>("ScenarioPanel");
        scenarioPanel = scenarioRt != null ? scenarioRt.gameObject : null;
        scenarioDesText = FindByPath<TMP_Text>("ScenarioPanel/ScenarioDes");
        scenarioAvatarRoot = FindByPath<RectTransform>("ScenarioPanel/ScenarioAvatars");
        scenarioRow = FindByPath<RectTransform>("ScenarioPanel/ScenarioRow");
        scenarioCellTemplate = FindByPath<RawImage>("ScenarioPanel/ScenarioCellTemplate");
        scenarioConfirmBtn = FindByPath<Button>("ScenarioPanel/ScenarioConfirm");
        playerSelectBtn = FindByPath<Button>("ScenarioPanel/ScenarioPlayerSelect");
        playerSelectAvatar = FindByPath<Image>("ScenarioPanel/ScenarioPlayerSelect/Avatar");
        playerSelectName = FindByPath<TMP_Text>("ScenarioPanel/ScenarioPlayerSelect/Name");
        scenarioModeBtn = FindByPath<Button>("ScenarioPanel/ScenarioModeButton");
        scenarioModeBtnText = FindByPath<TMP_Text>("ScenarioPanel/ScenarioModeButton/Text (TMP)");
        scenarioModeMenu = FindByPath<Transform>("ScenarioPanel/ScenarioModeMenu");
        scenarioModeBlocker = FindByPath<Button>("ScenarioPanel/ScenarioModeMenuBlocker");
        scenarioModeOptionSingleBtn = FindByPath<Button>("ScenarioPanel/ScenarioModeMenu/ScenarioModeOptionSingle");
        scenarioModeOptionMultiBtn = FindByPath<Button>("ScenarioPanel/ScenarioModeMenu/ScenarioModeOptionMulti");
        scenarioModeOptionCoopBtn = FindByPath<Button>("ScenarioPanel/ScenarioModeMenu/ScenarioModeOptionCoop");
        playerSelect2Btn = FindByPath<Button>("ScenarioPanel/ScenarioPlayerSelect2");
        playerSelect2Avatar = FindByPath<Image>("ScenarioPanel/ScenarioPlayerSelect2/Avatar");
        playerSelect2Name = FindByPath<TMP_Text>("ScenarioPanel/ScenarioPlayerSelect2/Name");
    }

    // 按固定路径查找节点组件，缺失时记录错误并返回 null
    private T FindByPath<T>(string path) where T : Component
    {
        var node = transform.Find(path);
        if (node == null)
        {
            GameLog.Error("SaveLoadPanelControl 未找到节点: " + path);
            return null;
        }

        var component = node.GetComponent<T>();
        if (component == null)
        {
            GameLog.Error("SaveLoadPanelControl 节点缺少组件 " + typeof(T).Name + ": " + path);
            return null;
        }
        return component;
    }

    // Start is called before the first frame update
    void Start()
    {
        if (startPanel == null || loadGamePanel == null || loadGameBtn == null || newGameBtn == null)
            return;

        // 存档面板：读档按钮默认隐藏，选中某个存档项后再显示
        loadGameBtn.onClick.AddListener(() =>
        {
            GameManager.Instance.PlaySound("Sounds/click");
            OnLoadGameClick();
        });
        newGameBtn.onClick.AddListener(() =>
        {
            GameManager.Instance.PlaySound("Sounds/click");
            OnNewGameClick();
        });
        loadGameBtn.gameObject.SetActive(false);

        // 剧本面板的确定/选择玩家按钮（各绑定一次）
        if (scenarioConfirmBtn != null)
        {
            scenarioConfirmBtn.onClick.AddListener(() =>
            {
                GameManager.Instance.PlaySound("Sounds/click");
                SetModeMenuOpen(false);
                OnScenarioConfirm();
            });
        }
        if (playerSelectBtn != null)
        {
            playerSelectBtn.onClick.AddListener(() =>
            {
                GameManager.Instance.PlaySound("Sounds/click");
                SetModeMenuOpen(false);
                PanelManager.Instance.ShowPlayerSelect(PlayerBook.GetSavePlayerIds(), selectedPlayerId, OnPlayerSelected, null);
            });
        }
        if (scenarioModeBtn != null)
        {
            scenarioModeBtn.onClick.AddListener(() =>
            {
                GameManager.Instance.PlaySound("Sounds/click");
                SetModeMenuOpen(!modeMenuOpen);
            });
        }
        if (scenarioModeBlocker != null)
        {
            scenarioModeBlocker.onClick.AddListener(() =>
            {
                GameManager.Instance.PlaySound("Sounds/click");
                SetModeMenuOpen(false);
            });
        }
        if (scenarioModeOptionSingleBtn != null)
            scenarioModeOptionSingleBtn.onClick.AddListener(() => { GameManager.Instance.PlaySound("Sounds/click"); SelectStartMode(1, false); });
        if (scenarioModeOptionMultiBtn != null)
            scenarioModeOptionMultiBtn.onClick.AddListener(() => { GameManager.Instance.PlaySound("Sounds/click"); SelectStartMode(2, false); });
        if (scenarioModeOptionCoopBtn != null)
            scenarioModeOptionCoopBtn.onClick.AddListener(() => { GameManager.Instance.PlaySound("Sounds/click"); SelectStartMode(2, true); });
        if (playerSelect2Btn != null)
        {
            playerSelect2Btn.onClick.AddListener(() =>
            {
                GameManager.Instance.PlaySound("Sounds/click");
                SetModeMenuOpen(false);
                OpenPlayer2Select();
            });
        }

        // 缓存两个按钮的文本与原始文字（删除确认模式下需临时改成取消/确认删除）
        loadGameBtnText = GetButtonText(loadGameBtn);
        newGameBtnText = GetButtonText(newGameBtn);
        loadGameBtnOriginText = loadGameBtnText != null ? loadGameBtnText.text : "";
        newGameBtnOriginText = newGameBtnText != null ? newGameBtnText.text : "";

        // 启动画面（Unity 内置）结束后进入开始面板：隐藏读档/新游戏面板、开始面板与上方玩家信息
        loadGamePanel.SetActive(false);
        startPanel.SetActive(false);
        SetPlayerInfoVisible(false);
        PlayIntro();
    }

    // 进入开始面板：播放开始 BGM，再展示开始面板
    private void PlayIntro()
    {
        BGMPlayer.Instance.PlaySound("BGMs/start");

        ShowStartPanel();
    }

    // 上方玩家信息（TopBar 上每个玩家一个 PlayerInfo）
    private void SetPlayerInfoVisible(bool visible)
    {
        if (GameManager.Instance == null || GameManager.Instance.players == null)
        {
            GameLog.Warn("SaveLoadPanelControl 获取玩家列表失败，跳过上方玩家信息显隐");
            return;
        }

        foreach (var player in GameManager.Instance.players)
        {
            if (player == null)
                continue;
            // 显示时按淘汰状态处理（已淘汰/生命≤0的玩家不能因为开面板重新复活），隐藏时全部隐藏
            if (visible)
                player.ApplyEliminatedState();
            else
                player.gameObject.SetActive(false);
        }
    }

    // 点击开始面板后的流程（读档 / 新游戏 → 进入商店）
    private void BeginSelection()
    {
        if (GameManager.Instance.GetUsedSaveSlots().Count > 0)
        {
            loadGamePanel.SetActive(true);
            BuildLoadGameItems();
        }
        else
        {
            ShowScenarioPanel();
        }
    }

    // 按已用存档数量生成存档项列表
    private void BuildLoadGameItems()
    {
        if (loadItemRoot == null)
        {
            var rootGo = new GameObject("LoadGameItemRoot", typeof(RectTransform));
            rootGo.transform.SetParent(loadGamePanel.transform, false);
            loadItemRoot = rootGo.GetComponent<RectTransform>();
            loadItemRoot.anchorMin = loadItemRoot.anchorMax = new Vector2(0.5f, 0.5f);
            loadItemRoot.pivot = new Vector2(0.5f, 0.5f);
            loadItemRoot.anchoredPosition = Vector2.zero;
            loadItemRoot.sizeDelta = new Vector2(700, 900);
        }

        for (int i = loadItemRoot.childCount - 1; i >= 0; i--)
            Destroy(loadItemRoot.GetChild(i).gameObject);
        loadItems.Clear();

        // 重建列表时退出删除确认模式
        if (pendingDeleteSlot >= 0)
            ExitDeleteMode();

        selectedSlot = -1;
        loadGameBtn.gameObject.SetActive(false);

        var slots = GameManager.Instance.GetUsedSaveSlots();
        var prefab = Resources.Load<GameObject>("Prefabs/UIs/Cells/LoadGameItem");
        if (prefab == null)
        {
            GameLog.Error("SaveLoadPanelControl 加载存档项预制体失败: Prefabs/UIs/Cells/LoadGameItem");
            return;
        }

        for (int i = 0; i < slots.Count; i++)
        {
            int slot = slots[i];
            var summary = GameManager.Instance.GetSaveSummary(slot);

            GameObject go = Instantiate(prefab, loadItemRoot);
            go.transform.localScale = Vector3.one;

            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(-220, 260 - i * 130);
            rt.sizeDelta = new Vector2(700, 120);

            var item = go.GetComponent<LoadGameItem>();
            item.Setup(slot, summary, OnLoadItemSelected, OnLoadItemDeleteRequested);
            loadItems.Add(item);
        }

        // 新游戏始终可用（槽位已满时覆盖选中的存档）
        newGameBtn.gameObject.SetActive(true);

        // 默认选中第一个存档，使读档按钮立即可见
        if (loadItems.Count > 0)
            OnLoadItemSelected(loadItems[0].Slot);
    }

    // 选中某存档项：背景变色并显示读档按钮；切换到其它项时退出删除确认模式
    private void OnLoadItemSelected(int slot)
    {
        if (pendingDeleteSlot >= 0 && pendingDeleteSlot != slot)
            ExitDeleteMode();

        selectedSlot = slot;
        foreach (var item in loadItems)
            item.SetSelected(item.Slot == slot);
        loadGameBtn.gameObject.SetActive(true);
    }

    // 点击存档项的删除：进入删除确认模式（继续游戏→取消删除，重新开始→确认删除）
    private void OnLoadItemDeleteRequested(int slot)
    {
        EnterDeleteMode(slot);
    }

    // 进入删除确认模式：按钮文字变化 + DoTween 效果，被点项的删除按钮置灰
    private void EnterDeleteMode(int slot)
    {
        pendingDeleteSlot = slot;
        selectedSlot = slot;
        loadGameBtn.gameObject.SetActive(true);

        foreach (var item in loadItems)
        {
            item.SetSelected(item.Slot == slot);
            item.SetDeletePending(item.Slot == slot);
        }

        SetConfirmButtons("取消删除", "确认删除");
    }

    // 退出删除确认模式：还原按钮文字与存档项删除按钮外观
    private void ExitDeleteMode()
    {
        pendingDeleteSlot = -1;

        foreach (var item in loadItems)
            item.SetDeletePending(false);

        SetConfirmButtons(loadGameBtnOriginText, newGameBtnOriginText);
    }

    private void SetConfirmButtons(string loadText, string newText)
    {
        if (loadGameBtnText != null)
            loadGameBtnText.text = loadText;
        if (newGameBtnText != null)
            newGameBtnText.text = newText;

        PlayButtonChangeEffect(loadGameBtn);
        PlayButtonChangeEffect(newGameBtn);
    }

    // 按钮文字变化时的 DoTween 弹跳效果
    private void PlayButtonChangeEffect(Button btn)
    {
        if (btn == null)
            return;

        var t = btn.transform;
        t.DOKill();
        t.localScale = Vector3.one;
        t.DOPunchScale(Vector3.one * 0.15f, 0.3f, 8, 1);
    }

    private TMP_Text GetButtonText(Button btn)
    {
        if (btn == null)
            return null;

        var text = btn.GetComponentInChildren<TMP_Text>(true);
        if (text == null)
            GameLog.Warn("SaveLoadPanelControl 按钮未找到文本子节点: " + btn.name);
        return text;
    }

    // 确认删除：删除待删槽位并重建列表；全部删完则进入新游戏
    private void ConfirmDelete()
    {
        int slot = pendingDeleteSlot;
        ExitDeleteMode();

        GameManager.Instance.DeleteSave(slot);

        if (GameManager.Instance.GetUsedSaveSlots().Count == 0)
        {
            loadGamePanel.SetActive(false);
            ShowScenarioPanel();
        }
        else
        {
            BuildLoadGameItems();
        }
    }

    // 点击读档：删除确认模式下作为「取消删除」；否则加载选中槽位并进入游戏
    private void OnLoadGameClick()
    {
        if (pendingDeleteSlot >= 0)
        {
            ExitDeleteMode();
            return;
        }

        if (selectedSlot < 0)
        {
            GameLog.Warn("SaveLoadPanelControl 未选中任何存档，忽略读档");
            return;
        }

        // 读档前先整体重置玩家，避免存档中未覆盖的字段沿用上一局残留数据
        GameManager.Instance.ResetPlayersForNewGame();

        if (GameManager.Instance.LoadFromSave(selectedSlot))
        {
            GameManager.Instance.InitFriend(true);
            GameManager.Instance.InitHeros(true);
            CardShopManager.RequestResetGameState();
            EnterShop();
        }
        else
        {
            GameLog.Error("SaveLoadPanelControl 读档失败 slot=" + selectedSlot);
        }
    }

    // 点击新游戏：删除确认模式下作为「确认删除」；否则优先分配新槽位（槽位已满则覆盖选中的存档）
    private void OnNewGameClick()
    {
        if (pendingDeleteSlot >= 0)
        {
            ConfirmDelete();
            return;
        }

        int slot = GameManager.Instance.CreateNewSaveSlot();
        if (slot < 0)
        {
            int overwrite = selectedSlot >= 0 ? selectedSlot : 0;
            GameManager.Instance.currentSaveSlot = overwrite;
            GameLog.Warn("存档槽位已满，新游戏将覆盖槽位 " + overwrite);
        }
        ShowScenarioPanel();
    }

    // 新游戏剧本选择：剧本格子（选中高亮、未选中暗调）+ 确定进入游戏
    private void ShowScenarioPanel()
    {
        loadGamePanel.SetActive(false);
        if (scenarioPanel == null)
        {
            GameLog.Error("SaveLoadPanelControl 剧本面板节点缺失，请检查 SaveLoadPanel 预制体");
            return;
        }

        scenarioPanel.SetActive(true);
        scenarioPanel.transform.SetAsLastSibling();
        BuildScenarioCells();
        SelectScenario(GameConst.DefaultScenarioId);

        // 每次打开剧本面板都恢复默认旺仔与默认模式（单人），并刷新选择按钮显示
        selectedPlayerId = PlayerBook.GetWang();
        selectedHumanCount = 1;
        selectedTeamMode = false;
        selectedPlayerId2 = -1;
        SetModeMenuOpen(false);
        if (playerSelectBtn != null)
            SelectPlayer(selectedPlayerId);
        if (selectedPlayerId2 < 0 || selectedPlayerId2 == selectedPlayerId)
            selectedPlayerId2 = FindDefaultSecondPlayer(selectedPlayerId);
        RefreshOptionVisuals();
        RefreshPlayer2View();
    }

    // 默认第二名人类玩家：除第一名外第一个存档玩家（无则 -1）
    private int FindDefaultSecondPlayer(int excludeId)
    {
        foreach (int id in PlayerBook.GetSavePlayerIds())
        {
            if (id != excludeId)
                return id;
        }
        return -1;
    }

    // 选择开局模式：单人(1人默认)/多人(2人默认)/多人合作(2人团队)
    private void SelectStartMode(int humanCount, bool team)
    {
        humanCount = Mathf.Clamp(humanCount, 1, 2);
        if (humanCount >= 2)
        {
            if (selectedPlayerId2 < 0 || selectedPlayerId2 == selectedPlayerId || !PlayerConfig.HasConfig(selectedPlayerId2))
                selectedPlayerId2 = FindDefaultSecondPlayer(selectedPlayerId);
            if (selectedPlayerId2 < 0)
            {
                SystemTip.Show("没有可选择的第二名存档玩家");
                return;
            }
        }
        selectedHumanCount = humanCount;
        selectedTeamMode = humanCount >= 2 && team;
        SetModeMenuOpen(false);
        RefreshOptionVisuals();
        RefreshPlayer2View();
    }

    // 模式下拉菜单显隐（打开时显示全屏遮罩，点击遮罩或选择选项后关闭）
    private void SetModeMenuOpen(bool open)
    {
        modeMenuOpen = open;
        if (scenarioModeMenu != null)
            scenarioModeMenu.gameObject.SetActive(open);
        if (scenarioModeBlocker != null)
            scenarioModeBlocker.gameObject.SetActive(open);
        if (scenarioModeBtnText != null)
            scenarioModeBtnText.text = "模式：" + GetStartModeName();
    }

    private string GetStartModeName()
    {
        if (selectedHumanCount < 2)
            return "单人";
        return selectedTeamMode ? "多人合作" : "多人";
    }

    // 刷新模式下拉选项高亮与触发按钮文案
    private void RefreshOptionVisuals()
    {
        bool single = selectedHumanCount == 1;
        bool multi = selectedHumanCount >= 2 && !selectedTeamMode;
        bool coop = selectedHumanCount >= 2 && selectedTeamMode;
        SetOptionButtonSelected(scenarioModeOptionSingleBtn, single);
        SetOptionButtonSelected(scenarioModeOptionMultiBtn, multi);
        SetOptionButtonSelected(scenarioModeOptionCoopBtn, coop);
        if (scenarioModeBtnText != null)
            scenarioModeBtnText.text = "模式：" + GetStartModeName();
    }

    private void SetOptionButtonSelected(Button button, bool selected)
    {
        if (button == null)
            return;
        Image img = (button.targetGraphic != null ? button.targetGraphic : button.GetComponent<Image>()) as Image;
        if (img != null)
            img.color = selected ? SysColor.Theme.StartOptionSelected : SysColor.Theme.StartOptionNormal;
        var label = button.GetComponentInChildren<TMP_Text>();
        if (label != null)
            label.color = selected ? SysColor.Theme.StartOptionTextSelected : SysColor.Theme.StartOptionTextNormal;
    }

    // 刷新第二名玩家选择按钮显隐与信息（多人/多人合作时在玩家1下方出现）
    private void RefreshPlayer2View()
    {
        bool show = selectedHumanCount == 2;
        if (playerSelect2Btn != null)
            playerSelect2Btn.gameObject.SetActive(show);
        if (!show || selectedPlayerId2 < 0 || !PlayerConfig.HasConfig(selectedPlayerId2))
            return;
        var cfg = PlayerConfig.GetConfig(selectedPlayerId2);
        if (playerSelect2Avatar != null)
        {
            var sprite = Resources.Load<Sprite>("Textures/" + cfg.Imgpath);
            if (sprite == null)
                GameLog.Warn("SaveLoadPanelControl 玩家2头像加载失败: Textures/" + cfg.Imgpath);
            playerSelect2Avatar.sprite = sprite;
        }
        if (playerSelect2Name != null)
            playerSelect2Name.text = cfg.Name;
    }

    // 打开第二名玩家选择面板（排除已被玩家1选中的存档玩家）
    private void OpenPlayer2Select()
    {
        var candidates = new List<int>();
        foreach (int id in PlayerBook.GetSavePlayerIds())
        {
            if (id != selectedPlayerId)
                candidates.Add(id);
        }
        if (candidates.Count == 0)
        {
            SystemTip.Show("没有可选择的第二名存档玩家");
            return;
        }
        int current = candidates.Contains(selectedPlayerId2) ? selectedPlayerId2 : candidates[0];
        PanelManager.Instance.ShowPlayerSelect(candidates, current, SelectPlayer2, null);
    }

    // 选择第二名存档玩家
    private void SelectPlayer2(int playerId)
    {
        if (playerId == selectedPlayerId)
        {
            SystemTip.Show("第二名玩家不能与第一名玩家相同");
            return;
        }
        if (!PlayerConfig.HasConfig(playerId) || PlayerConfig.GetConfig(playerId).SavePlayerId <= 0)
        {
            GameLog.Warn("SaveLoadPanelControl 玩家2 Id[" + playerId + "]无效或不是存档玩家，忽略选择");
            return;
        }
        selectedPlayerId2 = playerId;
        RefreshPlayer2View();
    }

    // 按剧本配置实例化剧本格子（模板来自预制体 ScenarioCellTemplate）
    private void BuildScenarioCells()
    {
        if (scenarioRow == null || scenarioCellTemplate == null)
        {
            GameLog.Error("SaveLoadPanelControl 剧本格子容器或模板缺失，无法生成剧本列表");
            return;
        }

        for (int i = scenarioRow.childCount - 1; i >= 0; i--)
        {
            var oldChild = scenarioRow.GetChild(i);
            oldChild.DOKill();
            var oldImg = oldChild.GetComponent<RawImage>();
            if (oldImg != null)
                oldImg.DOKill();
            oldChild.gameObject.SetActive(false);
            Destroy(oldChild.gameObject);
        }
        scenarioIds.Clear();
        scenarioImages.Clear();
        scenarioRects.Clear();

        // 剧本按开始年份排序，从左到右对应时代顺序
        var scenarios = ScenarioConfig.ConfigList.OrderBy(c => c.StartYear).ThenBy(c => c.Id).ToList();
        if (scenarios.Count == 0)
        {
            GameLog.Error("SaveLoadPanelControl 剧本配置为空，跳过剧本格子创建");
            return;
        }

        for (int i = 0; i < scenarios.Count; i++)
        {
            var cfg = scenarios[i];
            int scenarioId = cfg.Id;

            var go = Instantiate(scenarioCellTemplate.gameObject, scenarioRow);
            go.name = "Scenario_" + scenarioId;
            go.SetActive(true);

            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(ScenarioImageWidth, ScenarioImageHeight);
            rt.anchoredPosition = new Vector2((i - (scenarios.Count - 1) / 2f) * ScenarioCardStep, 0f);
            rt.localScale = Vector3.one * ScenarioCardNormalScale;

            var rawImg = go.GetComponent<RawImage>();
            rawImg.texture = Resources.Load<Texture2D>("Textures/Scenario/" + cfg.Pic);
            if (rawImg.texture == null)
                GameLog.Error("SaveLoadPanelControl 剧本图片加载失败: Textures/Scenario/" + cfg.Pic);
            rawImg.color = SysColor.Theme.ScenarioNormal;
            rawImg.raycastTarget = true;

            var btn = go.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = rawImg;
            btn.onClick.AddListener(() =>
            {
                GameManager.Instance.PlaySound("Sounds/click");
                SelectScenario(scenarioId);
            });

            scenarioIds.Add(scenarioId);
            scenarioImages.Add(rawImg);
            scenarioRects.Add(rt);
        }
    }

    // 按剧本重建前 10 名高品质武将头像（品质降序，同品质按英雄Id）
    private void BuildScenarioAvatars(int scenarioId)
    {
        if (scenarioAvatarRoot == null)
            return;

        for (int i = scenarioAvatarRoot.childCount - 1; i >= 0; i--)
            Destroy(scenarioAvatarRoot.GetChild(i).gameObject);

        var heroes = HeroConfig.ConfigList
            .Where(c => c != null && c.Id > 0 && HeroScenario.IsAvailable(c.Id, scenarioId))
            .OrderByDescending(c => HeroScenario.GetQuality(c.Id, scenarioId))
            .ThenBy(c => c.Id)
            .Take(ScenarioAvatarCount)
            .ToList();

        float totalWidth = heroes.Count * ScenarioAvatarSize + (heroes.Count - 1) * ScenarioAvatarGap;
        for (int i = 0; i < heroes.Count; i++)
        {
            var heroCfg = heroes[i];

            var go = new GameObject("Avatar_" + heroCfg.Id, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(scenarioAvatarRoot, false);

            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(ScenarioAvatarSize, ScenarioAvatarSize);
            rt.anchoredPosition = new Vector2(
                -totalWidth / 2 + ScenarioAvatarSize / 2 + i * (ScenarioAvatarSize + ScenarioAvatarGap),
                0);

            var img = go.GetComponent<Image>();
            img.sprite = Resources.Load<Sprite>("Textures/Skins/" + heroCfg.Icon);
            if (img.sprite == null)
                GameLog.Warn("SaveLoadPanelControl 武将头像加载失败: Textures/Skins/" + heroCfg.Icon);
            img.preserveAspect = true;
            img.raycastTarget = false;
        }
    }

    // 应用所选存档玩家：校验后更新按钮显示，并同步 GameManager 当前玩家
    private void SelectPlayer(int playerId)
    {
        if (!PlayerConfig.HasConfig(playerId) || PlayerConfig.GetConfig(playerId).SavePlayerId <= 0)
        {
            GameLog.Warn("SaveLoadPanelControl 玩家Id[" + playerId + "]无效或不是存档玩家，忽略选择");
            return;
        }

        var cfg = PlayerConfig.GetConfig(playerId);
        selectedPlayerId = playerId;

        if (playerSelectAvatar != null)
        {
            var sprite = Resources.Load<Sprite>("Textures/" + cfg.Imgpath);
            if (sprite == null)
                GameLog.Warn("SaveLoadPanelControl 玩家头像加载失败: Textures/" + cfg.Imgpath);
            playerSelectAvatar.sprite = sprite;
        }

        if (playerSelectName != null)
            playerSelectName.text = cfg.Name;

        if (GameManager.Instance != null)
            GameManager.Instance.currentPlayerId = playerId;

        // 玩家1变化后，若玩家2与之相同或失效则重选默认第二名玩家
        if (selectedPlayerId2 == playerId || (selectedPlayerId2 >= 0 && !PlayerConfig.HasConfig(selectedPlayerId2)))
            selectedPlayerId2 = FindDefaultSecondPlayer(selectedPlayerId);
        RefreshPlayer2View();
    }

    // 玩家选择面板确认回调（取消时回调为 null，不改变当前选择）
    private void OnPlayerSelected(int playerId)
    {
        SelectPlayer(playerId);
    }

    // 选中剧本：选中卡片放大并置顶突出，未选中卡片缩小堆叠在后，带 Tween 过渡
    private void SelectScenario(int scenarioId)
    {
        if (!scenarioIds.Contains(scenarioId))
        {
            GameLog.Warn("SaveLoadPanelControl 剧本Id[" + scenarioId + "]不在可选列表中，改为选中第一个");
            scenarioId = scenarioIds.Count > 0 ? scenarioIds[0] : GameConst.DefaultScenarioId;
        }

        selectedScenarioId = scenarioId;
        int count = scenarioIds.Count;
        for (int i = 0; i < scenarioImages.Count; i++)
        {
            var img = scenarioImages[i];
            var rt = i < scenarioRects.Count ? scenarioRects[i] : null;
            if (img == null || rt == null)
                continue;

            bool selected = scenarioIds[i] == scenarioId;
            Vector2 targetPos = new Vector2((i - (count - 1) / 2f) * ScenarioCardStep, selected ? ScenarioCardSelectedY : 0f);
            float targetScale = selected ? ScenarioCardSelectedScale : ScenarioCardNormalScale;
            Color targetColor = selected ? SysColor.Theme.ScenarioSelected : SysColor.Theme.ScenarioNormal;

            rt.DOKill();
            img.DOKill();
            rt.DOAnchorPos(targetPos, ScenarioCardTweenDuration).SetEase(Ease.OutQuad).SetUpdate(true);
            rt.DOScale(targetScale, ScenarioCardTweenDuration).SetEase(Ease.OutQuad).SetUpdate(true);
            img.DOColor(targetColor, ScenarioCardTweenDuration).SetUpdate(true);
        }

        // 先按从左到右恢复堆叠顺序，再把选中卡片移到最后（显示在最前）
        for (int i = 0; i < scenarioRects.Count; i++)
        {
            if (scenarioRects[i] == null || scenarioIds[i] == scenarioId)
                continue;
            scenarioRects[i].SetAsLastSibling();
        }
        for (int i = 0; i < scenarioRects.Count; i++)
        {
            if (scenarioIds[i] == scenarioId && scenarioRects[i] != null)
            {
                scenarioRects[i].SetAsLastSibling();
                break;
            }
        }

        // 切换剧本时刷新历史描述与该剧本的高品质武将头像
        if (scenarioDesText != null)
            scenarioDesText.text = ScenarioConfig.HasConfig(scenarioId) ? ScenarioConfig.GetConfig(scenarioId).Des : "";
        BuildScenarioAvatars(scenarioId);
    }

    // 点击确定：隐藏剧本面板并按所选剧本开始新游戏
    private void OnScenarioConfirm()
    {
        if (selectedScenarioId < 0)
        {
            GameLog.Warn("SaveLoadPanelControl 未选中剧本，使用默认剧本 " + GameConst.DefaultScenarioId);
            selectedScenarioId = GameConst.DefaultScenarioId;
        }

        if (selectedHumanCount == 2)
        {
            if (selectedPlayerId2 < 0 || selectedPlayerId2 == selectedPlayerId || !PlayerConfig.HasConfig(selectedPlayerId2))
                selectedPlayerId2 = FindDefaultSecondPlayer(selectedPlayerId);
            if (selectedPlayerId2 < 0)
            {
                SystemTip.Show("没有可选择的第二名存档玩家，请改为单人开局");
                return;
            }
        }

        if (scenarioPanel != null)
            scenarioPanel.SetActive(false);
        StartNewGame(selectedScenarioId);
    }

    // 开始一局新游戏：不再展示选牌/like 面板，所有英雄直接进入随机池并进入商店
    private void StartNewGame(int scenarioId)
    {
        if (GameManager.Instance.currentSaveSlot < 0)
            GameManager.Instance.CreateNewSaveSlot();

        // 先应用所选存档玩家：玩家槽位用该玩家、账号切换到该玩家、新存档归属该玩家
        GameManager.Instance.currentPlayerId = selectedPlayerId;
        StudentManager.SwitchPlayer(selectedPlayerId);

        CardShopManager.RequestResetGameState();
        // 所选剧本决定英雄池（ResetPlayersForNewGame 内按剧本重算），进而影响商店出卡
        GameManager.Instance.scenarioId = scenarioId;
        // 应用开局选项：人类玩家数、模式（默认/团队）、第二名玩家
        GameManager.Instance.humanPlayerCount = selectedHumanCount;
        GameManager.Instance.teamMode = selectedTeamMode;
        GameManager.Instance.secondHumanPlayerId = selectedHumanCount == 2 ? selectedPlayerId2 : 0;
        // 重置全部玩家，避免上一局的卡片/等级/生命等数据残留到新的一局
        GameManager.Instance.ResetPlayersForNewGame();
        loadGamePanel.SetActive(false);
        GameManager.Instance.InitHeros(false);
        GameManager.Instance.InitFriend(false);
        // 新开局首次进入商店时写一次存档（由 ShopBegin 消费该标记）
        GameManager.Instance.pendingNewGameSave = true;
        EnterShop();
    }

    // 从开始界面进入商店：面板若已创建（回到开始界面后再开一局）需手动重新走一遍 ShopBegin
    private void EnterShop()
    {
        SetPlayerInfoVisible(true);
        bool shopExisted = PanelManager.Instance.cardShopPanel != null;
        PanelManager.Instance.ShowShop();
        if (shopExisted && PanelManager.Instance.cardShopPanel != null)
            PanelManager.Instance.cardShopPanel.GetComponent<CardShopManager>()?.ShopBegin();
        PanelManager.Instance.HideSaveLoad();
    }

    // 显示开始面板：startText 循环缩放，任意点击后进入读档/新游戏流程
    private void ShowStartPanel()
    {
        startPanel.SetActive(true);
        startPanelClicked = false;

        // 渐隐用 CanvasGroup（预制体未挂时运行时添加）
        var canvasGroup = startPanel.GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = startPanel.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 1f;

        var startBtn = startPanel.GetComponent<Button>();
        if (startBtn == null)
        {
            startBtn = startPanel.AddComponent<Button>();
            startBtn.transition = Selectable.Transition.None;
            startBtn.targetGraphic = startPanel.GetComponent<Graphic>();
        }
        startBtn.onClick.AddListener(OnStartPanelClick);

        PlayStartTextLoop();
    }

    // 开始文字循环缩放动画
    private void PlayStartTextLoop()
    {
        if (startText == null)
        {
            GameLog.Warn("SaveLoadPanelControl.startText 未绑定，跳过开始文字动画");
            return;
        }

        startText.transform.localScale = Vector3.one;
        startTextTween = startText.transform
            .DOScale(1.15f, 0.6f)
            .SetLoops(-1, LoopType.Yoyo)
            .SetEase(Ease.InOutSine)
            .SetUpdate(true);
    }

    // 点击开始面板：播放音效 → 渐隐 → 消失后显示 LoadSave 页面（含上方玩家信息）
    private void OnStartPanelClick()
    {
        if (startPanelClicked)
            return;
        startPanelClicked = true;

        if (startTextTween != null)
        {
            startTextTween.Kill();
            startTextTween = null;
        }

        GameManager.Instance.PlaySound("Sounds/biang");

        var canvasGroup = startPanel.GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = startPanel.AddComponent<CanvasGroup>();

        canvasGroup.DOFade(0f, StartPanelFadeDuration).OnComplete(() =>
        {
            startPanel.SetActive(false);
            canvasGroup.alpha = 1f; // 还原透明度，便于后续复用

            // 玩家信息保持隐藏，进入商店时才显示
            BeginSelection();
        });
    }
}
