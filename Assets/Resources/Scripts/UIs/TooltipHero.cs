using UnityEngine;
using TMPro;
using CommonConfig;
using System.Collections.Generic;
using System.Linq;

public class TooltipHero : BaseTooltip
{
    // 英雄名字 + 等级行：tooltip 最上方显示（仅英雄卡），名字按品质上色
    private const float NameRowHeight = 30f;
    private TMP_Text textName;

    // 卡片属性显示：图标 + 属性值，一行两个（最多4个属性 = 2行）
    private const float AttrRowHeight = 40f;
    private static GameObject attrPrefab;                                           // 属性格预制体缓存
    private readonly List<TooltipHeroAttr> attrCells = new List<TooltipHeroAttr>(); // 属性格（按需生成）

    // 好友连接显示：每组 = 技能图标 + 技能描述(最多2行) + 人员列表(1行)，最多4组
    private const int MaxFriendGroups = 4;
    private readonly List<TooltipHeroSkill> friendRows = new List<TooltipHeroSkill>(); // 好友行（按需扩容）

    // 技能行：每个技能使用一个 ToolTipHeroSkill.prefab（每行固定高度100）
    private const float SkillRowHeight = 100f;
    private static GameObject skillRowPrefab;                             // 预制体缓存
    private readonly List<TooltipHeroSkill> skillRows = new List<TooltipHeroSkill>(); // 按需扩容

    // 技能分类图标：个人技能图标按 SkillConfig.Type 分类显示（图标资源 Textures/SkillPic/stXXXX）
    private static readonly Dictionary<string, string> SkillClassIcons = new Dictionary<string, string>
    {
        { "单伤", "st0001" }, { "群伤", "st0002" }, { "自增", "st0003" }, { "单增", "st0004" },
        { "光环", "st0005" }, { "单控", "st0006" }, { "群增", "st0007" }, { "兵增", "st0008" },
        { "群控", "st0009" }, { "群疗", "st0010" }, { "单疗", "st0011" }, { "召唤", "st0012" },
    };

    // 技能分类图标（stXXXX）：Tooltip 与卡面(CardViewControl)共用；未归类返回 null
    public static string GetClassIcon(string skillType)
    {
        if (!string.IsNullOrEmpty(skillType) && SkillClassIcons.TryGetValue(skillType, out var icon))
            return icon;
        return null;
    }

    // 装备行：每个装备一个 ToolTipHeroEquip.prefab（500x70），英雄身上有装备时显示装备名+图标
    private const float EquipRowHeight = 60f;
    private static GameObject equipRowPrefab;   // 预制体缓存
    private readonly List<TooltipHeroEquip> equipRows = new List<TooltipHeroEquip>(); // 装备行（按需扩容）

    protected override void Awake()
    {
        base.Awake();
        CreateAttrControls();
    }

    // 用属性格预制体生成属性控件（2行×2列，最多10格）
    private void CreateAttrControls()
    {
        if (attrPrefab == null)
            attrPrefab = Resources.Load<GameObject>("Prefabs/ToolTipHeroAttr");
        if (attrPrefab == null)
        {
            GameLog.Error("TooltipHero 属性格预制体加载失败: Prefabs/ToolTipHeroAttr");
            return;
        }

        for (int i = 0; i < 10; i++)
        {
            var go = Instantiate(attrPrefab, rect);
            go.name = "AttrCell" + i;
            var cell = go.GetComponent<TooltipHeroAttr>();
            if (cell == null)
            {
                GameLog.Error("TooltipHero 属性格预制体缺少 TooltipHeroAttr 组件");
                Destroy(go);
                continue;
            }
            int row = i / 2;
            int col = i % 2;
            float baseX = 20f + col * 200f;
            // 属性区顶部让出名字行（名字行底 -50 起再留 15 间距，首行中心 -65）
            float y = -20f - NameRowHeight - 15f - row * AttrRowHeight;
            var rt = (RectTransform)cell.transform;
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(baseX + 20, y);
            attrCells.Add(cell);
        }

        // 英雄名字 + 等级行（复用属性格预制体的文字控件，tooltip 最上方，仅英雄卡显示）
        var nameGo = Instantiate(attrPrefab, rect);
        var nameCell = nameGo.GetComponent<TooltipHeroAttr>();
        if (nameCell == null || nameCell.text == null)
        {
            GameLog.Error("TooltipHero 属性格预制体缺少 TooltipHeroAttr 组件或文字控件");
            Destroy(nameGo);
            return;
        }
        textName = nameCell.text;
        textName.rectTransform.SetParent(rect, false);
        var nameRt = textName.rectTransform;
        nameRt.anchorMin = new Vector2(0, 1);
        nameRt.anchorMax = new Vector2(0, 1);
        nameRt.pivot = new Vector2(0, 1);
        nameRt.anchoredPosition = new Vector2(15, -10);
        nameRt.sizeDelta = new Vector2(360, NameRowHeight);
        textName.gameObject.SetActive(false);
        Destroy(nameGo);
    }

    // 取第 index 个好友行（ToolTipHeroSkill.prefab 实例，按需创建扩容）
    private TooltipHeroSkill GetFriendRow(int index)
    {
        while (friendRows.Count <= index)
        {
            if (skillRowPrefab == null)
                skillRowPrefab = Resources.Load<GameObject>("Prefabs/ToolTipHeroSkill");
            if (skillRowPrefab == null)
            {
                GameLog.Error("TooltipHero 好友行预制体加载失败: Prefabs/ToolTipHeroSkill");
                return null;
            }
            var go = Instantiate(skillRowPrefab, rect);
            go.name = "FriendRow" + friendRows.Count;
            var comp = go.GetComponent<TooltipHeroSkill>();
            if (comp == null)
            {
                GameLog.Error("TooltipHero 好友行预制体缺少 TooltipHeroSkill 组件");
                Destroy(go);
                return null;
            }
            friendRows.Add(comp);
        }
        return friendRows[index];
    }

    // 取第 index 个技能行（ToolTipHeroSkill.prefab 实例，按需创建扩容）
    private TooltipHeroSkill GetSkillRow(int index)
    {
        while (skillRows.Count <= index)
        {
            if (skillRowPrefab == null)
                skillRowPrefab = Resources.Load<GameObject>("Prefabs/ToolTipHeroSkill");
            if (skillRowPrefab == null)
            {
                GameLog.Error("TooltipHero 技能行预制体加载失败: Prefabs/ToolTipHeroSkill");
                return null;
            }
            var go = Instantiate(skillRowPrefab, rect);
            go.name = "SkillRow" + skillRows.Count;
            var comp = go.GetComponent<TooltipHeroSkill>();
            if (comp == null)
            {
                GameLog.Error("TooltipHero 技能行预制体缺少 TooltipHeroSkill 组件");
                Destroy(go);
                return null;
            }
            skillRows.Add(comp);
        }
        return skillRows[index];
    }

    // 取第 index 个装备行（ToolTipHeroEquip.prefab 实例，按需创建扩容，最多=装备数量）
    private TooltipHeroEquip GetEquipRow(int index)
    {
        while (equipRows.Count <= index)
        {
            if (equipRowPrefab == null)
                equipRowPrefab = Resources.Load<GameObject>("Prefabs/ToolTipHeroEquip");
            if (equipRowPrefab == null)
            {
                GameLog.Error("TooltipHero 装备行预制体加载失败: Prefabs/ToolTipHeroEquip");
                return null;
            }
            var go = Instantiate(equipRowPrefab, rect);
            go.name = "EquipRow" + equipRows.Count;
            var comp = go.GetComponent<TooltipHeroEquip>();
            if (comp == null)
            {
                GameLog.Error("TooltipHero 装备行预制体缺少 TooltipHeroEquip 组件");
                Destroy(go);
                return null;
            }
            equipRows.Add(comp);
        }
        return equipRows[index];
    }

    // 基础属性 + 装备加成："11 + 12"（+12 用淡绿），无加成就只显示基础值
    private static string AppendEquip(int baseVal, int bonus)
    {
        if (bonus <= 0)
            return baseVal.ToString();
        return baseVal + " + " + SysColor.ColorText(bonus.ToString(), SysColor.UI.NextLv);
    }

    // 法力获取加成等百分比属性：数值即百分数（40=+40%），显示为 "40% + 20%"
    private static string AppendEquipPercent(int baseVal, int bonus)
    {
        if (bonus <= 0)
            return baseVal + "%";
        return baseVal + "% + " + SysColor.ColorText(bonus + "%", SysColor.UI.NextLv);
    }

    // 攻速/暴击类比例属性：装备给的是比例（0.1=+10%），显示为 "+20%"
    private static string AppendEquipSpeed(int baseVal, float bonusRate)
    {
        if (bonusRate <= 0)
            return baseVal.ToString();
        return baseVal + " + " + SysColor.ColorText(Mathf.RoundToInt(bonusRate * 100) + "%", SysColor.UI.NextLv);
    }

    // 攻击/生命数值后追加评级（与战场信息栏同一套 D~EX+ 刻度）
    private static string GradeSuffix(int value, bool isAtk)
    {
        string grade = isAtk ? BattleGrade.GetAtkGrade(value) : BattleGrade.GetHpGrade(value);
        int index = BattleGrade.GetTierIndex(grade);
        var tiers = SysColor.Grade.Tiers;
        Color color = index >= 0 && index < tiers.Length ? tiers[index] : SysColor.Grade.D;
        return " <color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + grade + "</color>";
    }

    // 排列技能/好友行：锚定 tooltip 左上角，每行固定高度100，按行宽水平居中，自上而下排列；返回累加后的Y
    private float LayoutRow(TooltipHeroSkill row, float currentY, float width)
    {
        var rowRt = (RectTransform)row.transform;
        rowRt.anchorMin = new Vector2(0, 1);
        rowRt.anchorMax = new Vector2(0, 1);
        rowRt.pivot = new Vector2(0.5f, 0.5f);
        rowRt.sizeDelta = new Vector2(width, SkillRowHeight);
        rowRt.anchoredPosition = new Vector2(width * 0.5f, -currentY - SkillRowHeight * 0.5f);
        return currentY + SkillRowHeight;
    }

    public void ShowTooltip(List<SkillConfig> skillCfgs, HashSet<int> friendInfo, int heroId, PlayerInfo player = null, bool isShopCard = false)
    {
        bool hasSkill = skillCfgs != null && skillCfgs.Count > 0;
        bool hasFriend = friendInfo != null && friendInfo.Count > 0;

        // 英雄配置：属性区/名字/职业技能等共用
        var heroCfg = HeroConfig.GetConfig(heroId);

        // 卡片等级：在身上时=卡片等级（可能超5，普通技能显示时截断到5）；商店/排行榜默认1级
        int cardLv = 1;
        // 属性取值与战斗统一：HeroConfig 数值经 PostModify 写回为 1星带品质面板（四主），星级成长走 GetCardAttr
        AttrInfo attr;
        if (player != null)
        {
            int exp = player.cards.TryGetValue(heroId, out int e) ? e : 1;
            cardLv = HeroSelectionTool.GetCardLevel(exp, ConfigManager.IsHeroCard(heroId));
            attr = HeroSelectionTool.GetCardAttr(player, heroId, cardLv);
        }
        else
        {
            // 无玩家上下文（如排行榜）：直接显示写回的 1星带品质面板（无双强度已并入 Atk）
            attr = new AttrInfo() { Atk = heroCfg.Atk, Ap = heroCfg.Ap, Hp = heroCfg.Hp };
        }

        // 属性列表：英雄卡专用，显示全部8项（攻/法/命/攻速/护甲/魔抗/移速/射程，无双已并入攻）
        bool isHero = ConfigManager.IsHeroCard(heroId);
        // 科技树已点亮天赋覆盖的属性键：对应属性图标加金色底图作为区分（每个职业+属性最多一次）
        var talentAttrs = isHero ? StudentManager.GetHeroTalentAttrs(player, heroId) : null;

        // 装备加成汇总：已装备物品（最多3槽）的属性总和（攻/法/命/护甲/魔抗/攻速比例）；
        // 无装备或无玩家上下文（商店/排行榜）时全为0。装备行内容与基础属性数值调整都依赖该汇总
        var equipIds = new List<int>();
        int eAtk = 0, eAp = 0, eHp = 0, eArmor = 0, eMagicRes = 0, eMoveSpeed = 0;
        float eAtkSpeedRate = 0f, eMpRegen = 0f, eHpRegen = 0f;
        var heroEquipIds = player != null && isHero ? player.GetItemIdsOnHero(heroId) : new List<int>();
        if (player != null && isHero)
        {
            foreach (var itemId in heroEquipIds)
            {
                if (itemId == 0)
                    continue;
                equipIds.Add(itemId);
                var ea = HeroSelectionTool.GetCardAttr(player, itemId, 1);
                eAtk += ea.Atk; eAp += ea.Ap; eHp += ea.Hp;
                eArmor += ea.Armor; eMagicRes += ea.MagicRes;
                eAtkSpeedRate += ea.AttackSpeedRate;
                eMpRegen += ea.MpRegen; eHpRegen += ea.HpRegen;
                eMoveSpeed += ea.MoveSpeed;
            }
        }
        bool hasEquip = equipIds.Count > 0;

        string[] attrKeys = new string[] { "atk", "atkspeed", "ap", "mpRegen", "hp", "hpRegen", "armor", "magicres", "movespeed", "range" };
        string[] attrVals = new string[]
        {
            AppendEquip(attr.Atk, eAtk) + GradeSuffix(attr.Atk + eAtk, true),
            AppendEquipSpeed(heroCfg.AtkSpeed, eAtkSpeedRate + attr.AttackSpeedRate),
            AppendEquip(attr.Ap, eAp),
            // 消耗品加成（attrAddons，如万民书 armor+1/magicres+1）与装备加成一起以淡绿附加显示
            AppendEquipPercent(heroCfg.MpRegen, (int)(eMpRegen + attr.MpRegen)),
            AppendEquip(attr.Hp, eHp) + GradeSuffix(attr.Hp + eHp, false),
            AppendEquip(heroCfg.HpRegen, (int)(eHpRegen + attr.HpRegen)),
            AppendEquip(heroCfg.Armor, eArmor + attr.Armor),
            AppendEquip(heroCfg.MagicRes, eMagicRes + attr.MagicRes),
            AppendEquip(heroCfg.MoveSpeed, eMoveSpeed + attr.MoveSpeed), heroCfg.Range.ToString()
        };

        int attrRows = 0;
        int shownAttr = 0;
        int lastShownRow = -1;
        for (int i = 0; i < attrCells.Count; i++)
        {
            bool show = i < attrKeys.Length;
            attrCells[i].gameObject.SetActive(show);
            if (show)
            {
                // 属性图标统一读 HeroAttrConfig 表（name → Icon）
                var attrCfg = HeroAttrConfig.GetConfigByname(attrKeys[i]);
                string attrIcon = string.IsNullOrEmpty(attrCfg.Icon) ? "attrhp" : attrCfg.Icon;
                attrCells[i].SetAttr(attrIcon, attrVals[i]);
                attrCells[i].SetTechBonus(talentAttrs != null && talentAttrs.Contains(attrKeys[i]));
                shownAttr++;
                lastShownRow = i / 2;
            }
        }
        // 按最后一个显示格的所在行计算高度（中间可能有值为0被隐藏的项，不能按显示个数算）
        attrRows = lastShownRow + 1;

        // 英雄名字 + 等级行（名字按品质上色；等级=卡片等级）
        if (textName != null)
        {
            string nameHex = ColorUtility.ToHtmlStringRGB(SysColor.GetQualityColor(HeroScenario.GetQuality(heroCfg)));
            textName.text = "<color=#" + nameHex + ">" + heroCfg.Name + "</color> Lv" + cardLv;
            textName.gameObject.SetActive(true);
        }

        // 没有任何可显示内容时，不弹空 Tip
        if (shownAttr == 0 && !hasSkill && !hasFriend && !hasEquip)
        {
            HideTooltip();
            return;
        }

        float startY = 10f + NameRowHeight + 15f + attrRows * AttrRowHeight; // 起始Y位置（名字行 + 属性区下方）
        float spacing = 5f;   // 控件间距

        // 名字列表单行不换行：先按各行列表量出所需宽度，再统一加宽 tips 并排列
        var layoutRows = new List<TooltipHeroSkill>();
        float rowWidth = TooltipHeroSkill.RowMinWidth;

        // 先隐藏全部技能行，再按需显示（无技能时不残留上次的行）
        for (int i = 0; i < skillRows.Count; i++)
            skillRows[i].gameObject.SetActive(false);

        if (hasSkill)
        {
            // 职业技能行：档位按当前上阵同职业人数（与战斗连锁一致）；列表行显示配置表里所有同职业英雄
            int jobFieldCount = 0;
            string heroJob = null;
            var jobHeroIds = new List<int>();
            if (isHero)
            {
                heroJob = HeroConfig.GetConfig(heroId).Job;
                if (player != null)
                {
                    // 档位：上阵同职业人数
                    foreach (var cardId in player.battleCards)
                    {
                        if (cardId > 0 && ConfigManager.IsHeroCard(cardId) && HeroConfig.GetConfig(cardId).Job == heroJob)
                            jobFieldCount++;
                    }
                }
                // 列表：配置表里所有同职业英雄（含自己，与好友组一致）
                foreach (var cfg in HeroConfig.ConfigList)
                {
                    if (HeroScenario.IsAvailable(cfg.Id) && cfg.Job == heroJob)
                        jobHeroIds.Add(cfg.Id);
                }
            }

            // 个人技能(Skill1)行排在职业技能行之前：非职业技能先入列，职业技能随后
            var orderedSkillCfgs = new List<SkillConfig>();
            foreach (var cfg in skillCfgs)
            {
                if (cfg.Type != "职业")
                    orderedSkillCfgs.Add(cfg);
            }
            foreach (var cfg in skillCfgs)
            {
                if (cfg.Type == "职业")
                    orderedSkillCfgs.Add(cfg);
            }

            for(int i = 0; i < orderedSkillCfgs.Count; i++)
            {
                var row = GetSkillRow(i);
                if (row == null)
                    break;
                row.gameObject.SetActive(true);
                var skillConfig = orderedSkillCfgs[i];
                string skillText;
                if (skillConfig.Type == "职业")
                {
                    // 职业技能（兵种连锁）：技能名 + 效果（当前档描述 + 下一档不同描述括号）
                    // 等级：商店牌默认1级；背包按上阵同职业人数（0级时显示1级效果并置灰）
                    int jobLv = isShopCard || player == null ? 1 : Mathf.Max(1, jobFieldCount);
                    var jobCfg = ConfigManager.GetJobConfig(heroJob);
                    string effect = "";
                    if (jobCfg != null && !string.IsNullOrEmpty(jobCfg.NameS))
                    {
                        var jobSkillCfg = ConfigManager.GetSkillConfig(jobCfg.NameS, jobLv);
                        if (jobSkillCfg != null)
                            effect = ConfigManager.GetSkillDescript(jobSkillCfg, true);
                    }
                    skillText = string.IsNullOrEmpty(effect) ? skillConfig.Name : skillConfig.Name + " " + effect;
                    // 列表行：同职业英雄（按品质倒排；商店全部按品质上色，背包仅上阵的上色）
                    string jobList = BuildHeroNameList(jobHeroIds, player, isShopCard);
                    rowWidth = Mathf.Max(rowWidth, row.SetFriendSkill(skillText, skillConfig.Icon, jobList, jobLv));
                }
                else
                {
                    // 个人技能(Skill1)：等级=卡片等级（最高5），描述取当前等级那一行，
                    // withNext=true 使每个参数位附上下一级数值变动（括号内、淡绿色），与职业/好友行口径一致
                    int skillLv = player != null ? Mathf.Min(cardLv, 5) : 1;
                    var skillLvCfg = ConfigManager.GetSkillConfig(skillConfig.Sname, skillLv) ?? skillConfig;
                    // 按当前英雄（含换技能后借用他人技能）的品质/法术倍率重算展示数值，与战斗结算一致
                    skillText = skillConfig.Name + ConfigManager.GetHeroSkillDescript(skillLvCfg, heroCfg.Id, true); //富文本
                    row.SetSkill(skillText, skillConfig.Type, skillConfig.Icon, skillLv);
                }

                // 每行记录，待最终行宽确定后统一排列（行高固定100）
                layoutRows.Add(row);
            }
        }
        
        // 先隐藏全部好友行，再按需显示（无好友时不残留上次的行）
        for (int i = 0; i < friendRows.Count; i++)
            friendRows[i].gameObject.SetActive(false);

        if (hasFriend)
        {
            int idx = 0;
            foreach (var item in friendInfo)
            {
                if (idx >= MaxFriendGroups)
                    break;
                var friendCfg = HeroFriendConfig.GetConfig(item);
                if (friendCfg == null)
                    continue;

                var row = GetFriendRow(idx);
                if (row == null)
                    break;
                row.gameObject.SetActive(true);

                // 技能描述（最多2行，超出截断）+ 图标：使用组内配置的关联技能
                int present = CountFriendPresent(friendCfg, heroId, player);
                var friendSkillCfg = GetFriendShowSkill(friendCfg, present, out int friendLv);
                if (isShopCard || player == null)
                    friendLv = 1; // 商店牌默认1级；排行榜无上下文也默认1级
                string skillText = "";
                string icon = "";
                if (friendSkillCfg != null)
                {
                    skillText = friendSkillCfg.Name + " " + ConfigManager.GetSkillDescript(friendSkillCfg, true);
                    icon = friendSkillCfg.Icon;
                }

                // 人员列表（1行，不换行，过长时加宽 tips）：按品质倒排；商店全部按品质上色，背包仅上阵的上色
                string listStr = BuildHeroNameList(friendCfg.Heros, player, isShopCard);

                // 图标 + 描述(最多2行) + 列表(1行带底色) 由好友行承载，行高固定与技能行一致
                rowWidth = Mathf.Max(rowWidth, row.SetFriendSkill(skillText, icon, listStr, friendLv));
                layoutRows.Add(row);
                idx++;
            }
        }

        // 最终行宽确定后统一排列技能/好友行（行高固定100，按宽水平居中）
        float currentY = startY;
        foreach (var row in layoutRows)
        {
            row.SetRowWidth(rowWidth);
            currentY = LayoutRow(row, currentY, rowWidth);
        }

        // 装备行（每个装备一个 500x70 行）：显示在技能/好友行之后，图标 + 装备名
        for (int i = 0; i < equipRows.Count; i++)
            equipRows[i].gameObject.SetActive(false);

        if (hasEquip)
        {
            for (int i = 0; i < equipIds.Count; i++)
            {
                var row = GetEquipRow(i);
                if (row == null)
                    break;
                row.gameObject.SetActive(true);
                var itemCfg = ItemConfig.GetConfig(equipIds[i]);
                row.img.sprite = ItemIconLoader.Load(itemCfg.Icon);
                row.textEquip.text = itemCfg.Name + ":" + itemCfg.Des;
                var rowRt = (RectTransform)row.transform;
                rowRt.anchorMin = new Vector2(0, 1);
                rowRt.anchorMax = new Vector2(0, 1);
                rowRt.pivot = new Vector2(0.5f, 0.5f);
                rowRt.sizeDelta = new Vector2(rowWidth, EquipRowHeight);
                rowRt.anchoredPosition = new Vector2(rowWidth * 0.5f, -currentY - EquipRowHeight * 0.5f);
                currentY += EquipRowHeight + spacing;
            }
        }

        // 调整背景大小
        float height = Mathf.Max(50f, currentY + 10f);
        rect.sizeDelta = new Vector2(rowWidth, height);

        // 内容填充完毕，走基类统一显示/定位逻辑（同一时刻只显示一个、贴边不出屏）
        Show();
    }

    // 好友关系组在场（上阵）成员数（不含自己），加上代友道具额外人数（每个道具视为该组1人）
    private static int CountFriendPresent(HeroFriendConfig friendCfg, int heroId, PlayerInfo player)
    {
        int present = 0;
        if (player != null && player.battleCards != null)
        {
            foreach (var mid in friendCfg.Heros)
            {
                if (mid != heroId && player.battleCards.Contains(mid))
                    present++;
            }
            present += FriendLineManager.CountProxyItems(player, player.battleCards, friendCfg.SkillId);
        }
        return present;
    }

    // 好友组提示里展示的技能：使用组内配置的关联技能（等级=在场成员数，0级=未激活，文本按1级档显示）。
    // level 返回实际展示等级（调用方据此置灰），返回 null 表示无可用技能配置
    internal static SkillConfig GetFriendShowSkill(HeroFriendConfig friendCfg, int presentCount, out int level)
    {
        level = CombatConst.FriendSpecialBaseLevel + presentCount;
        // 档位上限为 Lv5：人数或代友道具叠加超过5时按最高档展示（否则取不到配置会导致图标与说明全空）
        if (level > 5)
            level = 5;
        return ConfigManager.GetSkillConfig(friendCfg.SkillId, Mathf.Max(1, level)) ?? ConfigManager.GetSkillConfig(friendCfg.SkillId, 1);
    }

    // 拼英雄名字列表（职业/好友列表共用）：只显示当前剧本出场的英雄（名单与英雄池一致），
    // 按品质倒排（同品质保持原顺序），显示英雄全名；
    // 商店牌：全部名字按品质上色；背包：只有上阵（battleCards 内）的按品质上色，未上阵的保持默认色
    // internal 供 TooltipFriend（羁绊提示）复用
    internal static string BuildHeroNameList(IEnumerable<int> heroIds, PlayerInfo player, bool isShopCard)
    {
        var valid = new List<int>();
        foreach (var hid in heroIds)
        {
            if (HeroConfig.GetConfig(hid) != null && HeroScenario.IsAvailable(hid))
                valid.Add(hid);
        }

        var parts = new List<string>();
        foreach (var hid in valid.OrderByDescending(id => HeroScenario.GetQuality(id)))
        {
            var cfg = HeroConfig.GetConfig(hid);
            string name = cfg.Name;
            if (isShopCard || (player != null && player.battleCards.Contains(hid)))
                name = "<color=#" + ColorUtility.ToHtmlStringRGB(SysColor.GetQualityColor(HeroScenario.GetQuality(cfg))) + ">" + name + "</color>";
            parts.Add(name);
        }
        return string.Join(" ", parts);
    }
}