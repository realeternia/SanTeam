using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CommonConfig;
using DG.Tweening;
using UnityEngine.EventSystems;
using System.Linq;

public class CardViewControl : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public int cardId;
    public bool isSold = false;
    public bool isLocked = false; // 是否已锁定（仅独立买卡商店的人类私有卡位有效）
    public int shopSlotIndex = -1; // 商店卡位索引（独立买卡模式使用，-1=未登记）
    public int priceI; //单价
    public int roundLeft;
    public bool isHeroCard;
    public Image soldImage;    
    public TMP_Text cardName;    
    public TMP_Text price;
    public TMP_Text roundLeftText;
    public GameObject roundLeftIconNode;
    public Button buyButton;
    public Button lockButton;

    public GameObject isHeroCardNode;
    public GameObject isItemCardNode;

    //英雄卡相关
    public Image heroImage;
    // 槽位：0=职业兵种图标，1=英雄技能分类图标(stXXXX)，2/3=好友组关联技能图标
    public Image[] heroSkillImage;
    public Image kingdomImage;


    public Image itemImage;
    public GameObject effectGreen;
    public GameObject effectYellow;
    public GameObject effectGray;
    public GameObject effectLayer;

    // Start is called before the first frame update
    void Start()
    {
        cardName.raycastTarget = false;

        if (lockButton != null)
        {
            lockButton.onClick.AddListener(() => CardShopManager.Instance.ToggleLock(this));
        }

        buyButton.onClick.AddListener(() =>
        {
            var nowPlayer = CardShopManager.Instance.GetCurrentPlayer();
            if (!nowPlayer.isAI)
            {
                // 满级(Lv5)英雄卡不再提供经验，禁止继续购买
                if (isHeroCard && nowPlayer.cards.TryGetValue(cardId, out int curExp) && HeroSelectionTool.IsHeroCardMaxLevel(curExp))
                {
                    SystemTip.Show("该英雄已满级，无法继续购买");
                    return;
                }

                // 一次只能购买 1 张（数量选择功能已移除）
                CardShopManager.Instance.RequestBuy(this, nowPlayer, priceI);
            }
            else
            {
                // 对手(AI)回合：牌面仍可点击查看，但无法购买
                SystemTip.Show("当前是对手回合，无法购买");
            }
        });
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        PanelManager.Instance.GetTooltip<BaseTooltip>()?.HideTooltip();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        GameLog.Debug($"UI 元素被按下，位置：{eventData.position}");

        // 属性取值在 Tooltip 内部统一走 GetCardAttr（与战斗一致），这里只需传当前玩家
        var player = CardShopManager.Instance.GetCurrentPlayer();

        if (isHeroCard)
        {
            var heroCfg = HeroConfig.GetConfig(cardId);
            var friendInfo = ConfigManager.GetHeroFriendInfo(cardId);
            // 商店牌：职业技能默认显示1级
            PanelManager.Instance.GetTooltip<TooltipHero>()?.ShowTooltip(ConfigManager.GetHeroSkillConfigs(heroCfg, player), friendInfo, cardId, player, true);
        }
        else
        {
            PanelManager.Instance.GetTooltip<TooltipItem>()?.ShowTooltip(cardId);
        }
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void Init(int cid, bool isHero, int shopOpenIndex)
    {
        cardId = cid;
        isHeroCard = isHero;
        // 新卡默认未锁定；是否显示锁定按钮由商店模式（CardShopManager.SetLockMode）统一控制
        isLocked = false;
        SetLockButtonVisible(false);

        if (isHero)
        {
            isHeroCardNode.SetActive(true);
            isItemCardNode.SetActive(false);

            var heroCfg = HeroConfig.GetConfig(cid);
            heroImage.sprite = Resources.Load<Sprite>("Textures/SkinsBig/" + heroCfg.Icon);
            cardName.text = heroCfg.Name;
            // 卡片名字固定白色，不按品质着色
            cardName.color = Color.white;

            // 卡面技能图标：slot0=职业兵种技能，slot1=英雄个人技能分类图标，slot2/3=好友组关联技能图标，无则不显示
            var jobCfg = ConfigManager.GetJobConfig(heroCfg.Job);
            var jobSkillCfg = jobCfg != null ? ConfigManager.GetSkillConfig(jobCfg.NameS) : null;

            // slot1：英雄个人技能(Skill1)按分类取图标(stXXXX)
            var heroSkillCfg = string.IsNullOrEmpty(heroCfg.Skill1) ? null : ConfigManager.GetSkillConfig(heroCfg.Skill1);
            string heroClassIcon = heroSkillCfg != null ? TooltipHero.GetClassIcon(heroSkillCfg.Type) : null;

            // 好友组特殊连接技能图标（HeroFriendConfig.SkillId 非空），按组 Id 升序保证展示稳定
            var friendSkillIcons = new List<string>();
            var friendInfo = ConfigManager.GetHeroFriendInfo(cid);
            if (friendInfo != null)
            {
                foreach (var relId in friendInfo.OrderBy(id => id))
                {
                    var relCfg = HeroFriendConfig.GetConfig(relId);
                    if (relCfg == null || string.IsNullOrEmpty(relCfg.SkillId))
                        continue;
                    var relSkillCfg = ConfigManager.GetSkillConfig(relCfg.SkillId);
                    if (relSkillCfg != null && !string.IsNullOrEmpty(relSkillCfg.Icon))
                        friendSkillIcons.Add(relSkillCfg.Icon);
                }
            }

            for (int i = 0; i < heroSkillImage.Length; i++)
            {
                string icon = null;
                if (i == 0)
                {
                    if (jobSkillCfg != null && !string.IsNullOrEmpty(jobSkillCfg.Icon))
                        icon = jobSkillCfg.Icon;
                }
                else if (i == 1)
                {
                    icon = heroClassIcon;
                }
                else if (i - 2 < friendSkillIcons.Count)
                {
                    icon = friendSkillIcons[i - 2];
                }

                bool show = icon != null;
                // slot0 直接是图标节点；slot1/2/3 外面多套了一层容器（外框+图标），需隐藏/显示父节点，否则外框残留
                GameObject node = (i == 0 || heroSkillImage[i].transform.parent == null)
                    ? heroSkillImage[i].gameObject
                    : heroSkillImage[i].transform.parent.gameObject;
                node.SetActive(show);
                if (show)
                    heroSkillImage[i].sprite = Resources.Load<Sprite>("Textures/SkillPic/" + icon);
            }

            // 卡面底图按卡片品质着色（原为按阵营着色）
            gameObject.GetComponent<Image>().color = SysColor.GetQualityColor(HeroScenario.GetQuality(heroCfg));

            // 国家图标：显示英雄所属势力图标（野势力无图标，隐藏）
            var forceCfg = ForceConfig.HasConfig(HeroScenario.GetSide(heroCfg)) ? ForceConfig.GetConfig(HeroScenario.GetSide(heroCfg)) : null;
            bool hasKingdomIcon = forceCfg != null && !string.IsNullOrEmpty(forceCfg.Icon);
            if (kingdomImage != null)
            {
                kingdomImage.gameObject.SetActive(hasKingdomIcon);
                if (hasKingdomIcon)
                    kingdomImage.sprite = Resources.Load<Sprite>("Textures/Icons/" + forceCfg.Icon);
            }

            priceI = HeroSelectionTool.GetPrice(heroCfg);

            UpdateEffects();
        }
        else
        {
            isHeroCardNode.SetActive(false);
            isItemCardNode.SetActive(true);

            var itemCfg = ItemConfig.GetConfig(cid);
            cardName.text = itemCfg.Name;
            itemImage.sprite = ItemIconLoader.Load(itemCfg.Icon);

            // 物品仅掉落获得，不参与商店购买，价格恒为0（物品卡不再出现于商店）
            priceI = 0;

            UpdateEffects();
        }

        price.text = priceI.ToString();

        // 单人选卡（独立买卡）模式卡面没有倒计时节点：缺 roundLeftText/roundLeftIconNode 时不计算也不显示剩余轮次
        if (roundLeftText == null && roundLeftIconNode == null)
            return;

        roundLeft = 3;
        if (roundLeftIconNode != null)
            roundLeftIconNode.SetActive(true);
        UpdateRoundLeft();
    }

    /// <summary>把本卡位转成一份“可购卡报价”（供商店模式/AI 统一处理）</summary>
    public ShopOffer ToOffer()
    {
        return new ShopOffer
        {
            cardId = cardId,
            isHero = isHeroCard,
            price = priceI,
            view = this,
        };
    }

    // 刷新剩余轮数显示
    public void UpdateRoundLeft()
    {
        if (roundLeftText != null)
            roundLeftText.text = roundLeft.ToString();
    }

    // 设置锁定状态并刷新图标颜色（红色=锁定，白色=未锁定）
    public void SetLocked(bool locked)
    {
        isLocked = locked;
        RefreshLockVisual();
    }

    // 显示/隐藏锁定按钮（仅独立买卡商店的人类私有卡位显示）
    public void SetLockButtonVisible(bool visible)
    {
        if (lockButton != null)
            lockButton.gameObject.SetActive(visible);
    }

    // 锁定图标颜色：锁定红色，未锁定白色
    private void RefreshLockVisual()
    {
        if (lockButton == null)
            return;
        var icon = lockButton.targetGraphic;
        if (icon != null)
            icon.color = isLocked ? SysColor.Card.LockOn : SysColor.Card.LockOff;
    }

    // 根据当前显示玩家的卡牌/好友情况重算效果标记（卡片刷新后也会重新计算）
    private void UpdateEffects()
    {
        var owner = ResolveEffectPlayer();
        if (owner == null)
            return;

        if (isHeroCard)
        {
            var heroCfg = HeroConfig.GetConfig(cardId);
            if (owner.HasCard(cardId))
            {
                effectGreen.SetActive(true);
                effectYellow.SetActive(false);
                effectGray.SetActive(false);
            }
            else if (owner.HasFriend(cardId))
            {
                effectGreen.SetActive(false);
                effectYellow.SetActive(true);
                effectGray.SetActive(false);
            }
            else if (HasSameJob(owner, heroCfg.Job))
            {
                effectGreen.SetActive(false);
                effectYellow.SetActive(false);
                effectGray.SetActive(true);
            }
            else
            {
                effectGreen.SetActive(false);
                effectYellow.SetActive(false);
                effectGray.SetActive(false);
            }
        }
        else
        {
            if (owner.HasCard(cardId))
                effectGreen.SetActive(true);
            else
                effectGreen.SetActive(false);
        }

        // 刷新的同时同步特效层容器（进入战斗前容器会被隐藏，回到商店换卡后需要重新显示）
        UpdateEffectLayer();
    }

    // 卡面提示参照的玩家：优先商店“当前切换到的玩家”，未设置时回退到玩家0
    private PlayerInfo ResolveEffectPlayer()
    {
        var shop = CardShopManager.Instance;
        var player = shop != null ? shop.GetEffectPlayer() : null;
        return player != null ? player : GameManager.Instance.GetPlayer(0);
    }

    /// <summary>
    /// 重算卡面提示（绿=已拥有 / 黄=好友关联 / 灰=同职业）。
    /// 多人商店切到某个玩家后必须按该玩家重算，否则提示会停留在上一个玩家的数据上；
    /// 已售出的卡保持售出态（提示节点由 OnSold 关闭），不重新点亮。
    /// </summary>
    public void RefreshEffects()
    {
        if (isSold)
            return;
        UpdateEffects();
    }

    // 玩家已拥有（卡牌集合中）与指定职业相同的英雄
    private bool HasSameJob(PlayerInfo player0, string job)
    {
        foreach (var ownedId in player0.cards.Keys)
        {
            if (HeroConfig.HasConfig(ownedId) && HeroConfig.GetConfig(ownedId).Job == job)
                return true;
        }
        return false;
    }

    private void SetColoredText(TMP_Text text, int value)
    {
        if (value >= 95)
        {
            text.color = Color.red;
        }
        else if (value >= 90)
        {
            text.color = Color.yellow;
        }

        text.text = value.ToString();
    }

    public void OnSold(PlayerInfo playerInfo)
    {
        // 一次买走整张卡：直接置为已售出
        isSold = true;
        isLocked = false;
        buyButton.gameObject.SetActive(false);
        SetLockButtonVisible(false);
        soldImage.gameObject.SetActive(true);

        if (effectGreen != null) //道具的情况
            effectGreen.SetActive(false);
        if (effectYellow != null) //道具的情况
            effectYellow.SetActive(false);
        if (effectGray != null) //道具的情况
            effectGray.SetActive(false);

        //把heroImage变灰色 - 改为将整个panel变成灰度图
        SetGrayscaleEffect();
        soldImage.color = playerInfo.lineColor;

        // AI 买卡默认后台结算不播飞卡动画；需要给人类展示 AI 选牌过程时正常播放
        if (playerInfo == null || !playerInfo.isAI || CardShopManager.AiPresentationVisible)
            MoveToPlayerInfo(playerInfo);
    }

    private void SetGrayscaleEffect()
    {
        // 获取所有Image组件并应用灰度效果（特效节点除外，售出时隐藏、刷新后由Init重新显示）
        Image[] allImages = GetComponentsInChildren<Image>(true);
        
        foreach (Image img in allImages)
        {
            if (img == null || IsEffectNode(img))
                continue;
            // 设置灰度颜色
            img.color = new Color(SysColor.Card.SoldGray.r, SysColor.Card.SoldGray.g, SysColor.Card.SoldGray.b, img.color.a);
        }
        
        // 获取所有TextMeshProUGUI组件并应用灰度效果
        TMP_Text[] allTMPTexts = GetComponentsInChildren<TMP_Text>(true);
        foreach (var tmpText in allTMPTexts)
        {
            if (tmpText != null)
            {
                // 设置TMP文本为灰色
                tmpText.color = Color.gray;
            }
        }
    }

    // 特效节点（effectGreen/effectYellow/effectLayer）不做灰度处理
    private bool IsEffectNode(Image img)
    {
        var go = img.gameObject;
        return (effectGreen != null && go.transform.IsChildOf(effectGreen.transform))
            || (effectYellow != null && go.transform.IsChildOf(effectYellow.transform))
            || (effectLayer != null && go.transform.IsChildOf(effectLayer.transform));
    }

    // 恢复灰度前的颜色：直接代码重新赋值，不缓存
    public void RestoreColor()
    {
        var panel = gameObject.GetComponent<Image>();
        if (isHeroCard)
            panel.color = Color.white; // Init 会重新赋品质色
        else
            panel.color = SysColor.Card.ItemPanel; // 道具卡面板默认色

        foreach (Image img in GetComponentsInChildren<Image>(true))
        {
            if (img == null || img == panel || IsEffectNode(img))
                continue;
            img.color = Color.white;
        }
        foreach (TMP_Text t in GetComponentsInChildren<TMP_Text>(true))
        {
            if (t != null)
                t.color = Color.white;
        }

        // 复色后重新按锁定状态着色锁定图标，避免被统一恢复成白色
        RefreshLockVisual();
    }

    // 卡位被刷新前，重置售出状态
    public void ResetSold()
    {
        isSold = false;
        RestoreColor();
        soldImage.gameObject.SetActive(false);
        buyButton.gameObject.SetActive(true);
        SetLockButtonVisible(CardShopManager.Instance != null && CardShopManager.Instance.LockEnabled);
    }

    // 买卡后卡牌飞向玩家头像：DoTween 加速曲线（起步慢、越飞越快），同时缩到 50%
    private void MoveToPlayerInfo(PlayerInfo playerInfo)
    {
        // 创建一个新的Image对象并缓存
        var movingCardPrefab = Resources.Load<GameObject>("Prefabs/MovingCard");
        var movingCardImage = Instantiate(movingCardPrefab);
        Canvas canvas = FindObjectOfType<Canvas>();
        movingCardImage.transform.SetParent(canvas.transform, false);
        Image img = movingCardImage.GetComponent<Image>();
        img.sprite = isHeroCard ? heroImage.sprite : itemImage.sprite;

        // 获取Canvas的RectTransform
        RectTransform canvasRect = canvas.transform as RectTransform;

        // 计算起始位置：将当前卡片的屏幕坐标转换为Canvas局部坐标
        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(WorldManager.Instance.uiCamera, transform.position);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, WorldManager.Instance.uiCamera, out Vector2 startLocalPos);
        
        // 计算目标位置：将PlayerInfo的屏幕坐标转换为Canvas局部坐标
        Vector2 targetScreenPoint = RectTransformUtility.WorldToScreenPoint(WorldManager.Instance.uiCamera, playerInfo.transform.position);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, targetScreenPoint, WorldManager.Instance.uiCamera, out Vector2 targetLocalPos);

        targetLocalPos += new Vector2(80, 0);

        // 移动动画
        const float duration = 0.7f; // 移动持续时间
        const float shrinkScale = 0.5f; // 最终缩小到50%

        RectTransform cardRect = movingCardImage.GetComponent<RectTransform>();
        cardRect.anchoredPosition = startLocalPos;

        cardRect.DOAnchorPos(targetLocalPos, duration).SetEase(Ease.InQuad);
        cardRect.DOSizeDelta(cardRect.sizeDelta * shrinkScale, duration).SetEase(Ease.InQuad)
            .OnComplete(() => Destroy(movingCardImage));
    }

    public void ShowEffectLayer(bool isShow)
    {
        effectLayer.SetActive(isShow);
    }

    // 同步特效层容器：绿/黄/灰（与背包已拥有卡重复/好友/同职业关联）任意一个点亮时显示容器
    public void UpdateEffectLayer()
    {
        if (effectLayer == null)
            return;
        bool show = (effectGreen != null && effectGreen.activeSelf)
            || (effectYellow != null && effectYellow.activeSelf)
            || (effectGray != null && effectGray.activeSelf);
        effectLayer.SetActive(show);
    }

}
