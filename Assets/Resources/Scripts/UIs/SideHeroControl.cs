using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CommonConfig;

// 侧边栏·英雄操作面板：展示英雄名与大图，提供"脱下所有装备"与"卖出"两个操作
// 打开流程：背包卖出区(BagRecycler)拖入英雄 → BagControl.OpenHeroPanel → ShowSideBar("SideHeroControl")
public class SideHeroControl : MonoBehaviour
{
    public TMP_Text textHeroName;
    public Image heroBigImage; // 英雄大图（Textures/SkinsBig，按 HeroConfig.Icon 取）
    public Image[] equipImages; // 大图下方一行最多 3 个装备图标，按槽位顺序
    public Image heroSkillImage; // 英雄技能图标（Textures/qrborder，按分类着色着色后叠加在底图之上）
    public Image heroSkillBorder; // 技能分类色内描边（叠加在技能图标之上）
    public Button heroSkillButton; // 技能图标按钮：显示 tips / 展开可切换技能
    public GameObject skillChooseRoot; // 可切换技能图标容器
    public GameObject skillChooseItemTemplate; // 可切换技能图标模板（Image + Button + Border）
    public Button unwearAllButton;
    public Button sellButton;

    // 可切换技能图标布局：从正上方开始自左向右，每行 3 个；列间距 20、行间距 10（图标 72x72）
    private const int ChooseColumns = 3;
    private const float ChooseItemStepX = 92f;
    private const float ChooseStartOffsetY = 82f;
    private const float ChooseRowStepY = 82f;

    // 技能可切换时叠加在主技能图标上的特效
    private const string SkillSwitchFxPath = "Prefabs/EffectUI/IconEffect_47";
    private const float SkillSwitchFxAuthorSize = 2.1f; // 特效预制体原始直径（画布单位），按图标宽度缩放时约为图标 1.1 倍

    private readonly List<GameObject> skillChooseItems = new List<GameObject>();
    private bool skillChooseOpen;
    private GameObject skillSwitchFx;

    private static int currentPid;
    private static int currentHeroId;
    private static System.Action<int> onUnwearAll;
    private static System.Action<int> onSell;

    /// <summary>
    /// 打开侧边栏前调用：pid 指定取哪名玩家的背包，heroId 为拖入卖出区的英雄卡，
    /// unwearAll/sell 由调用方（BagControl）执行具体逻辑，参数为当前英雄卡 Id
    /// </summary>
    public static void SetContext(int pid, int heroId, System.Action<int> unwearAll, System.Action<int> sell)
    {
        currentPid = pid;
        currentHeroId = heroId;
        onUnwearAll = unwearAll;
        onSell = sell;

        GameLog.Info($"SideHeroControl.SetContext: pid={pid}, heroId={heroId}");
    }

    void Start()
    {
        if (unwearAllButton != null)
            unwearAllButton.onClick.AddListener(OnUnwearAll);
        if (sellButton != null)
            sellButton.onClick.AddListener(OnSell);
        if (heroSkillButton != null)
            heroSkillButton.onClick.AddListener(OnHeroSkillClick);
        if (skillChooseRoot != null)
            skillChooseRoot.SetActive(false);

        RefreshView();
    }

    void RefreshView()
    {
        var heroCfg = HeroConfig.GetConfig(currentHeroId);
        if (heroCfg == null)
        {
            GameLog.Error($"SideHeroControl.RefreshView: HeroConfig 不存在 heroId={currentHeroId}");
            return;
        }

        if (textHeroName != null)
        {
            textHeroName.text = heroCfg.Name;
            textHeroName.color = SysColor.GetQualityColor(HeroScenario.GetQuality(heroCfg));
        }

        // 英雄大图：与背包卡面共用 SkinsBig 资源
        if (heroBigImage != null)
        {
            Sprite bigSprite = Resources.Load<Sprite>("Textures/SkinsBig/" + heroCfg.Icon);
            if (bigSprite == null)
                GameLog.Warn($"SideHeroControl.RefreshView: 英雄大图不存在 Textures/SkinsBig/{heroCfg.Icon}");
            heroBigImage.sprite = bigSprite;
            heroBigImage.enabled = bigSprite != null;
        }

        var player = GameManager.Instance.GetPlayer(currentPid);
        var equipIds = player != null ? player.GetItemIdsOnHero(currentHeroId) : new List<int>();

        // 装备图标：最多 3 个，空槽隐藏
        if (equipImages != null)
        {
            for (int i = 0; i < equipImages.Length; i++)
            {
                if (equipImages[i] == null)
                    continue;

                bool has = i < equipIds.Count;
                equipImages[i].gameObject.SetActive(has);
                if (has)
                    equipImages[i].sprite = ItemIconLoader.Load(ItemConfig.GetConfig(equipIds[i]).Icon);
            }
        }

        // 该英雄没有装备时"脱下所有装备"不可用：可点击用金色，不可点击置灰
        bool hasEquip = equipIds.Count > 0;
        if (unwearAllButton != null)
        {
            unwearAllButton.interactable = hasEquip;
        }

        RefreshHeroSkill(player, heroCfg);
    }

    // 当前英雄卡等级（个人技能等级与卡片等级一致）
    private int GetHeroSkillLevel(PlayerInfo player)
    {
        if (player == null || player.cards == null)
            return 1;
        if (!player.cards.TryGetValue(currentHeroId, out int exp))
            return 1;
        return HeroSelectionTool.GetCardLevel(exp, ConfigManager.IsHeroCard(currentHeroId));
    }

    // 刷新主技能图标：底图 = 当前所选技能图标，上层 = 分类色内描边
    private void RefreshHeroSkill(PlayerInfo player, HeroConfig heroCfg)
    {
        ClearSkillSwitchFx();
        if (heroSkillImage == null)
            return;

        string sname = ConfigManager.GetHeroSkillSname(heroCfg, player);
        var cfg = ConfigManager.GetSkillConfig(sname, 1);
        if (cfg == null)
        {
            GameLog.Error($"SideHeroControl.RefreshHeroSkill: 技能[{sname}]未在SkillConfig中配置");
            heroSkillImage.enabled = false;
            if (heroSkillBorder != null)
                heroSkillBorder.gameObject.SetActive(false);
            return;
        }

        var sprite = TooltipHeroSkill.LoadSkillHeroIcon(cfg.Icon);
        heroSkillImage.sprite = sprite;
        heroSkillImage.enabled = sprite != null;
        heroSkillImage.raycastTarget = true;

        if (heroSkillBorder != null)
        {
            heroSkillBorder.sprite = TooltipHeroSkill.GetSkillBorderSprite(80);
            heroSkillBorder.color = SysColor.GetSkillTypeColor(cfg.Type);
            heroSkillBorder.gameObject.SetActive(sprite != null);
        }

        RefreshSkillSwitchFx(player, heroCfg);
    }

    // 技能可切换时，在主技能图标上播放图标特效
    private void RefreshSkillSwitchFx(PlayerInfo player, HeroConfig heroCfg)
    {
        var options = ConfigManager.GetHeroSkillChooseOptions(heroCfg);
        bool canSwitch = player != null && !player.isAI && options != null && options.Count > 1;
        if (!canSwitch || heroSkillImage == null)
            return;

        var prefab = Resources.Load<GameObject>(SkillSwitchFxPath);
        if (prefab == null)
        {
            GameLog.Error("SideHeroControl.RefreshSkillSwitchFx: 特效加载失败 " + SkillSwitchFxPath);
            return;
        }

        var iconRect = heroSkillImage.rectTransform;
        skillSwitchFx = Instantiate(prefab, iconRect);
        // 按图标宽度缩放；略微向相机方向偏移，保证粒子盖在 UI 之上
        float scale = iconRect.rect.width / SkillSwitchFxAuthorSize;
        skillSwitchFx.transform.localPosition = new Vector3(0f, 0f, -1f);
        skillSwitchFx.transform.localRotation = Quaternion.identity;
        skillSwitchFx.transform.localScale = Vector3.one * scale;

        // UI 相机只渲染 UI 层，特效预制体默认在 Default 层，需整体改到 UI 层才可见
        int uiLayer = LayerMask.NameToLayer("UI");
        if (uiLayer >= 0)
        {
            foreach (var t in skillSwitchFx.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = uiLayer;
        }

        foreach (var ps in skillSwitchFx.GetComponentsInChildren<ParticleSystem>(true))
        {
            ps.scalingMode = ParticleSystemScalingMode.Hierarchy;
            ps.Play();
        }
        // 提高排序，确保粒子盖在技能图标之上
        foreach (var renderer in skillSwitchFx.GetComponentsInChildren<ParticleSystemRenderer>(true))
            renderer.sortingOrder = 100;
    }

    private void ClearSkillSwitchFx()
    {
        if (skillSwitchFx != null)
        {
            Destroy(skillSwitchFx);
            skillSwitchFx = null;
        }
    }

    // 点击技能图标：始终显示当前技能 tips；玩家有可切换技能时展开/收起选项
    private void OnHeroSkillClick()
    {
        GameManager.Instance.PlaySound("Sounds/click");

        var player = GameManager.Instance.GetPlayer(currentPid);
        var heroCfg = HeroConfig.GetConfig(currentHeroId);
        if (heroCfg == null)
        {
            GameLog.Error($"SideHeroControl.OnHeroSkillClick: HeroConfig 不存在 heroId={currentHeroId}");
            return;
        }

        string sname = ConfigManager.GetHeroSkillSname(heroCfg, player);
        int lv = GetHeroSkillLevel(player);
        var cfg = ConfigManager.GetSkillConfig(sname, Mathf.Clamp(lv, 1, 5)) ?? ConfigManager.GetSkillConfig(sname, 1);
        if (cfg == null)
        {
            GameLog.Error($"SideHeroControl.OnHeroSkillClick: 技能[{sname}]未在SkillConfig中配置");
            return;
        }
        PanelManager.Instance.GetTooltip<TooltipSideHeroSkill>()?.ShowSkill(cfg, lv, heroCfg.Id);

        var options = ConfigManager.GetHeroSkillChooseOptions(heroCfg);
        bool canSwitch = player != null && !player.isAI && options != null && options.Count > 1;
        skillChooseOpen = canSwitch && !skillChooseOpen;
        RefreshSkillChoose(player, heroCfg, sname, options);
    }

    // 刷新可切换技能图标：主图标右侧排列，当前选中项放大
    private void RefreshSkillChoose(PlayerInfo player, HeroConfig heroCfg, string selected, List<string> options)
    {
        if (skillChooseRoot == null)
            return;

        skillChooseRoot.SetActive(skillChooseOpen);
        if (!skillChooseOpen)
            return;
        if (skillChooseItemTemplate == null || options == null)
        {
            GameLog.Warn("SideHeroControl.RefreshSkillChoose: 选项模板或选项列表为空");
            return;
        }

        while (skillChooseItems.Count < options.Count)
        {
            var go = Instantiate(skillChooseItemTemplate, skillChooseRoot.transform);
            go.name = "SkillChooseItem_" + skillChooseItems.Count;
            skillChooseItems.Add(go);
        }

        for (int i = 0; i < skillChooseItems.Count; i++)
        {
            var item = skillChooseItems[i];
            bool used = i < options.Count;
            item.SetActive(used);
            if (!used)
                continue;

            string sname = options[i];
            var cfg = ConfigManager.GetSkillConfig(sname, 1);
            var icon = item.GetComponent<Image>();
            var border = item.transform.Find("Border")?.GetComponent<Image>();
            var button = item.GetComponent<Button>();
            if (cfg == null || icon == null || button == null)
            {
                item.SetActive(false);
                continue;
            }

            var sprite = TooltipHeroSkill.LoadSkillHeroIcon(cfg.Icon);
            icon.sprite = sprite;
            icon.enabled = sprite != null;
            if (border != null)
            {
                border.sprite = TooltipHeroSkill.GetSkillBorderSprite(72);
                border.color = SysColor.GetSkillTypeColor(cfg.Type);
                border.gameObject.SetActive(sprite != null);
            }

            item.transform.localScale = sname == selected ? Vector3.one * 1.12f : Vector3.one;
            int row = i / ChooseColumns;
            int col = i % ChooseColumns;
            var rt = (RectTransform)item.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(
                col * ChooseItemStepX,
                ChooseStartOffsetY + row * ChooseRowStepY);

            string choice = sname;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => OnChooseSkill(choice));
        }
    }

    // 选中可切换技能：写入玩家选择、存档并刷新显示
    private void OnChooseSkill(string sname)
    {
        var player = GameManager.Instance.GetPlayer(currentPid);
        if (player == null || player.isAI)
            return;

        var heroCfg = HeroConfig.GetConfig(currentHeroId);
        if (heroCfg == null || !ConfigManager.IsHeroSkillChooseOption(heroCfg, sname))
        {
            GameLog.Warn($"SideHeroControl.OnChooseSkill: 技能[{sname}]不在英雄[{currentHeroId}]的可切换列表");
            return;
        }
        if (!player.SetHeroSkillChoice(currentHeroId, sname))
            return;

        GameManager.Instance.PlaySound("Sounds/click");
        GameManager.Instance.SaveToFile();

        skillChooseOpen = false;
        RefreshView();
        if (skillChooseRoot != null)
            skillChooseRoot.SetActive(false);

        int lv = GetHeroSkillLevel(player);
        var cfg = ConfigManager.GetSkillConfig(sname, Mathf.Clamp(lv, 1, 5)) ?? ConfigManager.GetSkillConfig(sname, 1);
        if (cfg != null)
            PanelManager.Instance.GetTooltip<TooltipSideHeroSkill>()?.ShowSkill(cfg, lv, heroCfg.Id);
    }

    void OnDisable()
    {
        if (PanelManager.Instance != null)
            PanelManager.Instance.GetTooltip<BaseTooltip>()?.HideTooltip();
    }

    // 脱下所有装备：先收起侧边栏，再由背包执行卸装并播放装备飞回物品区的动画
    void OnUnwearAll()
    {
        if (onUnwearAll == null)
        {
            GameLog.Warn("SideHeroControl.OnUnwearAll: 未设置卸装回调，直接关闭侧边栏");
            PanelManager.Instance.HideSideBar();
            return;
        }

        GameManager.Instance.PlaySound("Sounds/click");
        PanelManager.Instance.HideSideBar(() => onUnwearAll(currentHeroId));
    }

    // 卖出英雄：先收起侧边栏，再走背包的卖出流程（内含装备卸下与飞回动画）
    void OnSell()
    {
        if (onSell == null)
        {
            GameLog.Warn("SideHeroControl.OnSell: 未设置卖出回调，直接关闭侧边栏");
            PanelManager.Instance.HideSideBar();
            return;
        }

        GameManager.Instance.PlaySound("Sounds/click");
        PanelManager.Instance.HideSideBar(() => onSell(currentHeroId));
    }
}
