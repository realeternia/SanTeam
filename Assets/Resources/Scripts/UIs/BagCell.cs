using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using CommonConfig;

public class BagCell : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    public int cardId;
    public int count;
    public int level;
    public TMP_Text textItemName;
    public TMP_Text textItemCount;

    public Image itemImage;
    public Image jobImage;
    public Image[] skillImg;
    public Image[] equipImages; // 最多3件装备槽，需在预制体上按槽位顺序拖入引用
    public Image[] equipBorderImages; // 最多3件装备槽，需在预制体上按槽位顺序拖入引用
    public Image heroBorderImg;
    
    public Button cellButton;
    public BagControl bagControl;

    public Image expBar;
    public Image borderImg;
    public Image lockOverlay; // 礼盒等级不足时叠加的禁用角标（无法使用提示）

    private GameObject dragInstance;
    private Transform originalParent;
    private Vector3 originalPosition;
    
    // Start is called before the first frame update
    void Start()
    {
        cellButton.onClick.AddListener(() =>
        {
            GameManager.Instance.PlaySound("Sounds/click");
            bagControl.OnCellClick(this);
        });

        // PointerDown 会被 cellButton（子物体）拦截，需挂转发组件把按下/抬起事件转发过来
        var forwarder = cellButton.gameObject.GetComponent<BagCellPointerForwarder>();
        if (forwarder == null)
            forwarder = cellButton.gameObject.AddComponent<BagCellPointerForwarder>();
        forwarder.bagCell = this;
    }
    
    public void UpdateHeroInfo()
    {
        var heroCfg = HeroConfig.GetConfig(cardId);
        textItemName.text = heroCfg.Name + level;
        textItemName.color = SysColor.GetQualityColor(HeroScenario.GetQuality(heroCfg));

        // 英雄卡外框按品质上色（1白 2绿 3蓝 4紫）
        if (heroBorderImg != null)
            heroBorderImg.color = SysColor.GetQualityColor(HeroScenario.GetQuality(heroCfg));

        // 显示已装备的装备（最多3个槽位）
        var slots = bagControl.bindPlayer.GetItemIdsOnHero(cardId);
        if (equipImages != null)
        {
            for (int i = 0; i < equipImages.Length; i++)
            {
                bool has = i < slots.Count;
                equipImages[i].gameObject.SetActive(has);
                if (has)
                {
                    equipImages[i].sprite = ItemIconLoader.Load(ItemConfig.GetConfig(slots[i]).Icon);
                    // 装备槽边框按装备品质上色（1白 2绿 3蓝 4紫，同英雄品质）
                    if (equipBorderImages != null && i < equipBorderImages.Length)
                        equipBorderImages[i].color = SysColor.GetQualityColor(ItemConfig.GetConfig(slots[i]).Quality);
                }
            }
        }

        itemImage.sprite = Resources.Load<Sprite>("Textures/SkinsBig/" + heroCfg.Icon);

        // 显示职业图标：取职业技能（GetHeroSkillConfigs 第一项为 JobConfig.NameS）的图标
        if (jobImage != null)
        {
            var skillCfgs = ConfigManager.GetHeroSkillConfigs(heroCfg);
            jobImage.gameObject.SetActive(skillCfgs.Count > 0);
            if (skillCfgs.Count > 0)
                jobImage.sprite = Resources.Load<Sprite>("Textures/SkillPic/" + skillCfgs[0].Icon);
        }

        // 技能图标：slot0=国家图标，slot1/2=好友羁绊图标（无则隐藏）
        if (skillImg != null)
        {
            foreach (var img in skillImg)
            {
                if (img != null)
                    GetSkillIconNode(img).SetActive(false);
            }

            // slot0：英雄所属势力的国家图标（野势力无图标，隐藏）
            var forceCfg = ForceConfig.HasConfig(HeroScenario.GetSide(heroCfg)) ? ForceConfig.GetConfig(HeroScenario.GetSide(heroCfg)) : null;
            if (forceCfg != null && !string.IsNullOrEmpty(forceCfg.Icon) && skillImg[0] != null)
            {
                skillImg[0].sprite = Resources.Load<Sprite>("Textures/Icons/" + forceCfg.Icon);
                GetSkillIconNode(skillImg[0]).SetActive(true);
            }

            // slot1/2：好友组关联技能图标（羁绊），按组 Id 升序保证展示稳定
            var bondIcons = GetFriendBondIcons(cardId);
            for (int i = 0; i < bondIcons.Count && i + 1 < skillImg.Length; i++)
            {
                if (skillImg[i + 1] == null)
                    continue;
                skillImg[i + 1].sprite = Resources.Load<Sprite>("Textures/SkillPic/" + bondIcons[i]);
                GetSkillIconNode(skillImg[i + 1]).SetActive(true);
            }
        }

        expBar.rectTransform.sizeDelta = new Vector2(140 * HeroSelectionTool.GetExpRate(count, true), 20);
    }

    // 技能图标外层通常套了一圈容器(外框+图标)，显示/隐藏时操作父节点，避免外框残留
    // 父节点是本卡根节点（图标直接挂在卡上）时退回操作图标自身
    private GameObject GetSkillIconNode(Image img)
    {
        var parent = img.transform.parent;
        return parent != null && parent != transform ? parent.gameObject : img.gameObject;
    }

    // 好友羁绊图标：英雄所在好友组的关联技能图标（无关联技能/无图标则跳过）
    private List<string> GetFriendBondIcons(int heroId)
    {
        var icons = new List<string>();
        var friendInfo = ConfigManager.GetHeroFriendInfo(heroId);
        if (friendInfo == null)
            return icons;

        foreach (var relId in friendInfo.OrderBy(id => id))
        {
            var relCfg = HeroFriendConfig.GetConfig(relId);
            if (relCfg == null || string.IsNullOrEmpty(relCfg.SkillId))
                continue;
            var relSkillCfg = ConfigManager.GetSkillConfig(relCfg.SkillId);
            if (relSkillCfg != null && !string.IsNullOrEmpty(relSkillCfg.Icon))
                icons.Add(relSkillCfg.Icon);
        }
        return icons;
    }


    public void UpdateItemInfo()
    {
        // 装备升级机制已移除：物品按堆叠上限分格（默认1 每格一件），堆叠格右下角显示持有数量
        var itemCfg = ItemConfig.GetConfig(cardId);
        itemImage.sprite = ItemIconLoader.Load(itemCfg.Icon);

        // item 边框按品质上色（1白 2绿 3蓝 4紫，同英雄品质）
        if (borderImg != null)
            borderImg.color = SysColor.GetQualityColor(itemCfg.Quality);

        // 有副本处于装备中时显示角标
        bool equipped = bagControl.bindPlayer.GetEquippedCount(cardId) > 0;

        expBar.rectTransform.sizeDelta = new Vector2(0, 15);

        // 堆叠数量：仅堆叠格（count>1）显示，单格物品不显示
        if (textItemCount != null)
            textItemCount.text = count > 1 ? count.ToString() : "";

        // 礼盒等级不足：叠加禁用角标（表示暂时无法使用/开启）
        if (lockOverlay != null)
        {
            bool locked = GiftBoxManager.IsGiftBoxItem(cardId)
                          && bagControl != null && bagControl.bindPlayer != null
                          && !GiftBoxManager.CanOpenByLevel(bagControl.bindPlayer, cardId);
            lockOverlay.gameObject.SetActive(locked);
        }
    }


    public void OnSelect(bool isSelect)
    {
        if(isSelect)
        {
            cellButton.image.color = Color.green;
        }
        else
        {
            cellButton.image.color = Color.white;
        }
    }

    // 开始拖动时调用
    public void OnBeginDrag(PointerEventData eventData)
    {
        // 拖拽开始时隐藏 tooltip
        PanelManager.Instance.GetTooltip<BaseTooltip>()?.HideTooltip();

        if(bagControl.bindPlayer.isAI)
            return;

        GameManager.Instance.PlaySound("Sounds/drag");

        // 保存原始位置和父对象
        originalParent = transform.parent;
        originalPosition = transform.localPosition;
        
        // 创建拖动时的预览对象
        dragInstance = new GameObject("DragIcon");
        dragInstance.transform.SetParent(GameObject.Find("Canvas").transform, false); // 设置到Canvas下
        dragInstance.transform.localScale = Vector3.one;
        
        // 添加Image组件显示图标
        Image dragImage = dragInstance.AddComponent<Image>();
        if(ConfigManager.IsHeroCard(cardId))
        {
            var heroCfg = HeroConfig.GetConfig(cardId);
            dragImage.sprite = Resources.Load<Sprite>("Textures/Skins/" + heroCfg.Icon);
        }
        else
        {
            var effect = ItemConfig.GetConfig(cardId).Effect;
            // attr/tpattr 为英雄装备/消耗品，tpexp 为经验消耗品，tpsplit 为分解符，tpreroll 为改铸锤(西洋镜，拖到英雄卡上改铸其全部装备)，friendrep 为代友道具（均可拖到合成区/英雄）
            if(effect != "attr" && effect != "tpattr" && effect != "tpexp" && effect != "tpsplit" && effect != "tpreroll" && effect != CombatConst.FriendProxyItemEffect)
                return;
            dragImage.sprite = itemImage.sprite;
        }
        dragImage.rectTransform.sizeDelta = new Vector2(100, 100); // 适当放大图标以便于查看
        dragImage.raycastTarget = false; // 不阻挡射线检测
        
        // 确保拖动图标在最上层显示
        dragInstance.transform.SetAsLastSibling();
        
        // 使当前对象半透明
        CanvasGroup canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 0.5f;
        canvasGroup.blocksRaycasts = false;
    }

    // 拖动过程中调用
    public void OnDrag(PointerEventData eventData)
    {
        if (dragInstance == null)
            return;
        
        // 更新拖动实例的位置，跟随鼠标移动
        Vector3 worldPosition;
        RectTransformUtility.ScreenPointToWorldPointInRectangle(
            GameObject.Find("Canvas").GetComponent<RectTransform>(),
            Input.mousePosition,
            eventData.pressEventCamera,
            out worldPosition);
        
        dragInstance.transform.position = worldPosition;
       // bagControl.OnCellClick(this);
    }

    // 结束拖动时调用
    public void OnEndDrag(PointerEventData eventData)
    {
        RemoveTagImg();
    }

    public void OnDestroy()
    {
        RemoveTagImg();
    }

    public void RemoveTagImg()
    {
       // GameLog.Debug("RemoveTagImg");
            // 恢复对象的透明度和射线检测
        CanvasGroup canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = true;
        }
        
        // 确保拖动实例被正确销毁
        if (dragInstance != null)
        {
            // 立即隐藏拖动图标
            Image dragImage = dragInstance.GetComponent<Image>();
            if (dragImage != null)
                dragImage.enabled = false;
            
            // 销毁对象
            Destroy(dragInstance);
            // 重置引用
            dragInstance = null;
        }
    }

    // 当有物体拖放到此对象上时调用
    public void OnDrop(PointerEventData eventData)
    {
        // 只有英雄才能接收拖放
        if (!ConfigManager.IsHeroCard(cardId))
            return;
        
        // 获取拖动的BagCell
        GameObject draggedObject = eventData.pointerDrag;
        if (draggedObject == null)
            return;
        
        BagCell draggedCell = draggedObject.GetComponent<BagCell>();
        if (draggedCell == null || ConfigManager.IsHeroCard(draggedCell.cardId))
            return;
        
        // 调用装备方法，与equipBtn相同的功能
        RemoveTagImg();
        bagControl.EquipItemToHero(draggedCell.cardId, this.cardId);

        bagControl.OnCellClick(draggedCell);
        
    }

    // 按住卡片显示 tooltip（由 cellButton 上的 BagCellPointerForwarder 转发调用）
    public void ShowTooltip()
    {
        if (PanelManager.Instance.GetTooltip<TooltipHero>() == null || bagControl == null || bagControl.bindPlayer == null)
            return;

        var player = bagControl.bindPlayer;

        if (ConfigManager.IsHeroCard(cardId))
        {
            var heroCfg = HeroConfig.GetConfig(cardId);
            var friendInfo = ConfigManager.GetHeroFriendInfo(cardId);
            PanelManager.Instance.GetTooltip<TooltipHero>().ShowTooltip(ConfigManager.GetHeroSkillConfigs(heroCfg, player), friendInfo, cardId, player);
        }
        else
        {
            PanelManager.Instance.GetTooltip<TooltipItem>()?.ShowTooltip(cardId);
        }
    }

    // 松开卡片隐藏 tooltip
    public void HideTooltip()
    {
        PanelManager.Instance.GetTooltip<BaseTooltip>()?.HideTooltip();
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
