using UnityEngine;
using CommonConfig;
using System.Collections.Generic;

public static class SysColor
{
    private static readonly Color[] ArmsLevelColors = new Color[]
    {
        new Color(0.5f, 0.5f, 0.5f, 1f),
        Color.white,
        new Color(0.27f, 0.51f, 0.9f, 1f),
        new Color(0.2f, 0.8f, 0.2f, 1f),
        new Color(1f, 0.85f, 0f, 1f),
        new Color(1f, 0.5f, 0f, 1f)
    };

    public static Color GetArmsLevelColor(int level)
    {
        if (level >= 0 && level < ArmsLevelColors.Length)
            return ArmsLevelColors[level];
        return ArmsLevelColors[ArmsLevelColors.Length - 1];
    }

    // 英雄品质色（1普通-白 2优秀-绿 3精良-浅蓝 4史诗-淡紫 5传说-金）
    public static Color GetQualityColor(int quality)
    {
        switch (quality)
        {
            case 1: return new Color(200 / 255f, 200 / 255f, 200 / 255f); // 普通-白（略暗，避免与亮底/白字糊在一起）
            case 2: return new Color(30 / 255f, 255 / 255f, 0 / 255f);    // 优秀-绿
            case 3: return new Color(110 / 255f, 198 / 255f, 255 / 255f); // 精良-浅蓝
            case 4: return new Color(200 / 255f, 160 / 255f, 255 / 255f); // 史诗-淡紫
            case 5: return new Color(255 / 255f, 215 / 255f, 0 / 255f);   // 传说-金
            default: return new Color(200 / 255f, 200 / 255f, 200 / 255f); // 普通-白
        }
    }

    // 阵营背景色（1魏 2蜀 3吴 4晋 5群 6神 10野，颜色数据在 ForceConfig，未登记-灰）
    public static Color GetSideColor(int side)
    {
        var forceCfg = ConfigManager.GetForceConfig(side);
        if (forceCfg != null && !string.IsNullOrEmpty(forceCfg.Colorstr)
            && ColorUtility.TryParseHtmlString(forceCfg.Colorstr, out Color color))
            return color;
        return new Color(50 / 255f, 50 / 255f, 50 / 255f, 255 / 255f);
    }

    // 技能属性连接线颜色（法术-智谋蓝 / 物理-黄绿）
    public static Color GetSkillAttrColor(bool isMagic)
    {
        return isMagic ? new Color(0.55f, 0.55f, 1f, 0.6f) : new Color(0.7f, 0.8f, 0.3f, 0.6f);
    }

    // 技能分类颜色（来源 SkillConfig.Type 字段的颜色规则，如 单伤:#8F3A34,群伤:#B84A40）
    private static Dictionary<string, Color> skillTypeColors;

    public static Color GetSkillTypeColor(string skillType)
    {
        if (skillTypeColors == null)
        {
            skillTypeColors = new Dictionary<string, Color>();
            if (SkillConfig.FieldMeta.TryGetValue("Type", out var meta) && !string.IsNullOrEmpty(meta.fieldRule))
            {
                foreach (var pair in meta.fieldRule.Split(','))
                {
                    int split = pair.IndexOf(':');
                    if (split <= 0)
                        continue;
                    string type = pair.Substring(0, split).Trim();
                    string hex = pair.Substring(split + 1).Trim();
                    if (ColorUtility.TryParseHtmlString(hex, out var color))
                        skillTypeColors[type] = color;
                }
            }
        }
        if (!string.IsNullOrEmpty(skillType) && skillTypeColors.TryGetValue(skillType, out var result))
            return result;
        return Color.white;
    }

    public static Color GetColorByValue(string attrName, int value)
    {
        var cfg = HeroAttrConfig.GetConfigByname(attrName);
        if (cfg == null || string.IsNullOrEmpty(cfg.ColorRule))
            return Color.white;
        return ParseColorRule(cfg.ColorRule, value);
    }

    public static string GetColoredText(string attrName, int value)
    {
        Color color = GetColorByValue(attrName, value);
        string colorHex = ColorUtility.ToHtmlStringRGB(color);
        return $"<color=#{colorHex}>{value}</color>";
    }

    // 富文本着色：返回 <color=#hex>text</color>
    public static string ColorText(string text, Color color)
    {
        return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + text + "</color>";
    }

    public static Color GetTextColorOnBackground(Color bgColor)
    {
        float brightness = 0.299f * bgColor.r + 0.587f * bgColor.g + 0.114f * bgColor.b;
        return brightness > 0.65f ? new Color(0.4f, 0.4f, 0.4f, 1f) : Color.white;
    }

    private static Color ParseColorRule(string rule, int value)
    {
        if (string.IsNullOrEmpty(rule))
            return Color.white;

        string[] rules = rule.Split(',');
        foreach (string r in rules)
        {
            string[] parts = r.Split(':');
            if (parts.Length != 2)
                continue;

            string thresholdStr = parts[0].Trim();
            string colorStr = parts[1].Trim();

            if (TryMatchThreshold(thresholdStr, value))
            {
                if (ColorUtility.TryParseHtmlString(colorStr, out Color color))
                    return color;
            }
        }

        return Color.white;
    }

    private static bool TryMatchThreshold(string thresholdStr, int value)
    {
        if (thresholdStr.Contains("-"))
        {
            string[] range = thresholdStr.Split('-');
            if (range.Length == 2 && int.TryParse(range[0], out int min) && int.TryParse(range[1], out int max))
                return value >= min && value <= max;
        }
        else if (int.TryParse(thresholdStr, out int threshold))
        {
            return value >= threshold;
        }
        return false;
    }

    public static class Theme
    {
        public static readonly Color CellNormal = new Color(0.2f, 0.2f, 0.2f, 0.8f);
        public static readonly Color CellNormalDark = new Color(0, 0, 0, 1);
        public static readonly Color CellSelected = new Color(0.3f, 0.7f, 0.4f, 1f);
        public static readonly Color ButtonLightBgText = new Color(0.18f, 0.13f, 0.06f, 1f);
        public static readonly Color ButtonLightBgSubText = new Color(0.34f, 0.26f, 0.15f, 1f);
        public static readonly Color StartOptionNormal = new Color(1f, 1f, 1f, 1f);
        public static readonly Color StartOptionSelected = new Color(1f, 0.82f, 0.35f, 1f);
        public static readonly Color StartOptionTextNormal = new Color(0.18f, 0.13f, 0.06f, 1f);
        public static readonly Color StartOptionTextSelected = new Color(0.1f, 0.06f, 0.02f, 1f);
        public static readonly Color CellDisabled = new Color(0.1f, 0.1f, 0.1f, 0.5f);
        public static readonly Color ActedHeroTextColor = new Color(0.5f, 0.5f, 0.5f, 1f);
        public static readonly Color DisabledTextColor = new Color(0.75f, 0.75f, 0.75f, 1f); // 禁用/置灰文字（需保证可读）
        public static readonly Color ScenarioSelected = new Color(1f, 1f, 1f, 1f);           // 剧本按钮-选中（高亮）
        public static readonly Color ScenarioNormal = new Color(0.4f, 0.4f, 0.4f, 1f);       // 剧本按钮-未选中（暗调）
    }

    public static class UI
    {
        public static readonly Color DropDownNormal = new Color(0.2f, 0.2f, 0.25f, 0.9f);
        public static readonly Color DropDownSelected = new Color(0.3f, 0.5f, 0.7f, 1f);
        public static readonly Color DropDownHover = new Color(0.35f, 0.35f, 0.4f, 0.95f);

        public static readonly Color BorderColor = new Color(0.5f, 0.5f, 0.5f, 1f);
        public static readonly Color BorderSelectedColor = Color.green;

        public static readonly Color MatchColor = new Color(0.3f, 0.7f, 0.3f, 1f);
        public static readonly Color ConfirmGreen = new Color(0f, 0.4627f, 0.0628f, 1f); // 确认按钮-深绿（与存档面板 ButtonLoad 一致）

        public static readonly Color DragHighlightColor = Color.green;
        public static readonly Color DragResetColor = Color.white;

        public static readonly Color CheckBtnSelected = new Color(1f, 0.843f, 0f, 1f);
        public static readonly Color CheckBtnNormal = new Color(0.15f, 0.15f, 0.15f, 1f);
        public static readonly Color TabUnselected = new Color(0.78f, 0.66f, 0f, 1f); // 页签未选中：比选中金色略深（叠在 buttonbg 底图上）

        public static readonly Color NextLv = new Color(0.4f, 1f, 0.4f); // 技能说明下一档差值-淡绿
        public static readonly Color SkillDesc = new Color(0.55f, 1f, 0.35f); // 技能描述-lime
        public static readonly Color TooltipListBg = new Color(0.24f, 0.22f, 0.2f, 0.9f); // 提示框人员列表底色（比背景略亮，起分隔作用）
        public static readonly Color LegacyScenario = new Color(0.6f, 0.6f, 0.6f, 1f); // 老存档剧本名（无剧本配置）-灰

        public static readonly Color SaveMark = new Color(0.55f, 0.8f, 1f);  // 存档-积分浅蓝
        public static readonly Color SaveGold = new Color(1f, 0.55f, 0.1f);  // 存档-金钱蓝
        public static readonly Color SaveTime = new Color(0.7f, 0.7f, 0.7f);  // 存档-时间灰
        public static readonly Color SaveItemSelected = new Color(0.12f, 0.32f, 0.16f, 1f); // 存档项选中-暗绿
        public static readonly Color BtnClickedGray = new Color(0.4f, 0.4f, 0.4f, 1f); // 已点击按钮置灰
        public static readonly Color LockedIconGray = new Color(0.35f, 0.35f, 0.35f, 1f); // 未解锁图标置灰
    }

    public static class Battle
    {
        public static readonly Color DamageColor = new Color(1f, 0f, 0f);
        public static readonly Color HealColor = new Color(0f, 1f, 0f);
        public static readonly Color FoodLossColor = Color.red;
        public static readonly Color FoodGainColor = Color.green;
        public static readonly Color DeadColor = new Color(0.3f, 0.3f, 0.3f, 1f);
        public static readonly Color HealthLowColor = new Color(0.4f, 0.33f, 0f);
        public static readonly Color HealthNormalColor = new Color(0f, 0.4f, 0.1f);
        public static readonly Color HealthWarningColor = Color.yellow;
        // 血条按敌我关系上色
        public static readonly Color HealthOwnColor = Color.green;                       // 自己军队-绿
        public static readonly Color HealthAllyColor = new Color(0.5f, 0.85f, 1f, 1f);   // 友军-浅蓝
        public static readonly Color HealthEnemyColor = new Color(1f, 0.55f, 0.1f, 1f);  // 敌方-橙
        public static readonly Color HealthSideEvenColor = new Color(1f, 0.7f, 0.8f, 1f);  // 1v1地图其他玩家-浅粉（偶数号位）
        public static readonly Color HealthSideOddColor = new Color(1f, 0.95f, 0.6f, 1f);  // 1v1地图其他玩家-浅黄（奇数号位）
        public static readonly Color HealthTickColor = Color.black;                      // 血条刻度线-黑
        public static readonly Color ManaTickColor = Color.black;                        // 法力条分层刻度线-黑
        public static readonly Color AttackSuccessColor = Color.red;
        public static readonly Color AttackFailColor = Color.green;
        public static readonly Color CapturedOutlineColor = Color.red;
    }

    public static class Hero
    {
        public static readonly Color TierHighColor = Color.red;
        public static readonly Color TierMediumColor = Color.yellow;
        public static readonly Color TierLowColor = Color.green;
    }

    // 好友连线（武将关系 linkline）颜色
    public static class FriendLine
    {
        public static readonly Color DefaultLine = new Color(0.4f, 0.4f, 0.4f, 1f); // 默认连线-暗灰(#666666)
    }

    // 技能专属配色
    public static class Skill
    {
        public static readonly Color DrainLaserGreen = new Color(0.3f, 1f, 0.62f, 1f); // 诸葛·吸血连接激光-绿(#4DFF9E)
    }

    public static class Chess
    {
        public static readonly Color GoldMain = new Color(1f, 0.843f, 0f, 1f);
        public static readonly Color GoldEmission = new Color(1f, 0.7f, 0f, 1f);
        public static readonly Color GoldOutline = new Color(0.9f, 0.7f, 0.1f, 1f);
        public static readonly Color GoldSpec = new Color(1f, 0.9f, 0.5f, 1f);

        public static readonly Color SilverMain = new Color(0.753f, 0.753f, 0.753f, 1f);
        public static readonly Color SilverEmission = new Color(0.4f, 0.4f, 0.45f, 1f);
        public static readonly Color SilverOutline = new Color(0.6f, 0.6f, 0.65f, 1f);
        public static readonly Color SilverSpec = new Color(1f, 1f, 1f, 1f);
    }

    public static class WorldMap
    {
        public static readonly Color RoadFriendlyColor = new Color(0.2f, 0.8f, 0.2f, 0.4f);
        public static readonly Color RoadNeutralColor = new Color(0.6f, 0.5f, 0.35f, 0.4f);
        public static readonly Color RoadHostileColor = new Color(0.9f, 0.2f, 0.2f, 0.4f);
    }

    public static class Tech
    {
        public static readonly Color CoreColor = new Color(0.95f, 0.76f, 0.31f, 1f);     // 核心起点-金
        public static readonly Color MeleeColor = new Color(0.8f, 0.25f, 0.2f, 1f);      // 近战攻击-红
        public static readonly Color DefenseColor = new Color(0.25f, 0.45f, 0.85f, 1f);  // 防御-蓝
        public static readonly Color ArcherColor = new Color(0.2f, 0.65f, 0.3f, 1f);     // 弓箭-绿
        public static readonly Color MageColor = new Color(0.61f, 0.35f, 0.82f, 1f);     // 法师-紫
        public static readonly Color SoldierColor = new Color(0.69f, 0.55f, 0.34f, 1f);  // 士兵-青铜
        public static readonly Color SupportColor = new Color(0.18f, 0.72f, 0.66f, 1f);  // 辅助-青
        public static readonly Color EquipmentColor = new Color(0.85f, 0.7f, 0.15f, 1f); // 装备图纸-黄
        public static readonly Color LockedColor = new Color(0.35f, 0.35f, 0.35f, 1f);
        public static readonly Color EliteBorderColor = new Color(0.72f, 0.53f, 0.04f, 1f); // 贵节点（特殊属性，不含攻击/生命/护甲）-暗金描边
        public static readonly Color BonusText = new Color(200 / 255f, 160 / 255f, 255 / 255f, 1f); // 科技加成数值-淡紫

        public static Color GetCategoryColor(string category)
        {
            switch (category)
            {
                case "Core": return CoreColor;
                case "Melee": return MeleeColor;
                case "Defense": return DefenseColor;
                case "Archer": return ArcherColor;
                case "Mage": return MageColor;
                case "Soldier": return SoldierColor;
                case "Support": return SupportColor;
                default: return LockedColor;
            }
        }
    }

    public static class City
    {
        public static readonly Color LevelColor = new Color(0.56f, 0.93f, 0.56f, 1f);
    }

    // 属性阶级色（职业图标/属性文本分档着色，最低档不着色由调用方保持原色）
    public static class Tier
    {
        public static readonly Color Purple = new Color(0.3f, 0f, 0.6f);   // 顶级-深紫
        public static readonly Color Magenta = new Color(0.8f, 0f, 1f);    // 卓越-洋红
        public static readonly Color Orange = new Color(1f, 0.5f, 0f);     // 优良-橙
        // 其余档位直接使用 Color.red / Color.yellow / Color.green
    }

    // 战场信息栏评级色（S/A/B/C/D）
    public static class Grade
    {
        public static readonly Color S = new Color(1f, 0.3f, 0.2f, 1f);
        public static readonly Color A = new Color(1f, 0.55f, 0.1f, 1f);
        public static readonly Color B = new Color(1f, 0.85f, 0.2f, 1f);
        public static readonly Color C = new Color(0.5f, 0.85f, 0.4f, 1f);
        public static readonly Color D = new Color(0.65f, 0.65f, 0.65f, 1f);

        /// <summary>完整档位配色，顺序与 BattleGrade 档位一致：D, D+, C, C+, B, B+, A, A+, S, S+, SS, SS+, SSS, EX, EX+</summary>
        public static readonly Color[] Tiers =
        {
            new Color(0.65f, 0.65f, 0.65f, 1f), // D
            new Color(0.73f, 0.73f, 0.73f, 1f), // D+
            new Color(0.5f, 0.85f, 0.4f, 1f),   // C
            new Color(0.6f, 0.9f, 0.5f, 1f),    // C+
            new Color(1f, 0.85f, 0.2f, 1f),     // B
            new Color(1f, 0.89f, 0.4f, 1f),     // B+
            new Color(1f, 0.55f, 0.1f, 1f),     // A
            new Color(1f, 0.66f, 0.28f, 1f),    // A+
            new Color(1f, 0.3f, 0.2f, 1f),      // S
            new Color(1f, 0.42f, 0.33f, 1f),    // S+
            new Color(0.88f, 0.14f, 0.37f, 1f), // SS
            new Color(1f, 0.24f, 0.48f, 1f),    // SS+
            new Color(1f, 0.84f, 0f, 1f),       // SSS
            new Color(0f, 0.9f, 1f, 1f),        // EX
            new Color(1f, 0.24f, 0.94f, 1f),    // EX+
        };
    }

    // 卡片相关颜色
    public static class Card
    {
        public static readonly Color SoldGray = new Color(0.3f, 0.3f, 0.3f);            // 售出灰度
        public static readonly Color ItemPanel = new Color(0.6037736f, 0.46531343f, 0.13955145f); // 道具卡面板默认色
        public static readonly Color LockOn = new Color(1f, 0.2f, 0.2f, 1f);             // 锁定图标-红
        public static readonly Color LockOff = Color.white;                              // 未锁定图标-白
    }

    // 占卜图标品质染色（图标资源只保留品质1基础图，运行时按品质染色：1灰 2蓝 3金）
    public static class Divination
    {
        public static readonly Color Quality1 = new Color(0.78f, 0.80f, 0.84f, 1f); // 品质1-灰
        public static readonly Color Quality2 = new Color(0.42f, 0.70f, 1f, 1f);    // 品质2-蓝
        public static readonly Color Quality3 = new Color(1f, 0.84f, 0.32f, 1f);    // 品质3-金
        public static readonly Color CardNormalBg = new Color(0.78f, 0.82f, 0.88f, 0.96f);   // 候选卡片默认底色（压暗冷色，叠在石板底图上）
        public static readonly Color CardSelectedBg = new Color(1.45f, 1.3f, 1f, 1f);       // 候选卡片选中高亮底色（暖金提亮）
        public static readonly Color PendingRed = new Color(1f, 0.32f, 0.32f, 1f);          // 条件奖励未满足：占卜图标染红与提示文字
        public static readonly Color ClaimReadyHint = new Color(0.45f, 1f, 0.5f, 1f);       // 条件奖励已满足：图标「可领取」提示文字-绿

        /// <summary>按占卜品质返回图标染色（1灰 2蓝 3金）</summary>
        public static Color GetQualityTint(int quality)
        {
            switch (quality)
            {
                case 2: return Quality2;
                case 3: return Quality3;
                default: return Quality1;
            }
        }
    }

    // 战斗飘字颜色
    public static class BattleText
    {
        public static readonly Color JobLink = new Color(0.4f, 1f, 0.4f);   // 羁绊加成-绿
        public static readonly Color RealDamage = new Color(0.6f, 0f, 0.8f); // 真实伤害-紫
        public static readonly Color SkillName = new Color(1f, 0.9f, 0.1f);  // 技能触发-金黄
        public static readonly Color Zhiheng = new Color(1f, 0.3f, 0.3f);    // 制衡-红
        public static readonly Color ItemGain = new Color(1f, 0.75f, 0.1f);   // 获得道具-金
        public static readonly Color AmpUp = new Color(1f, 0.35f, 0.25f);      // 随机增伤>100%-红
    }

    // 玩家状态
    public static class Player
    {
        public static readonly Color DeadBg = new Color(0.1f, 0.1f, 0.1f, 0.8f); // 淘汰玩家头像底色（闪烁终止色）
        public static readonly Color ColumnBgNeutral = new Color(0.047f, 0.047f, 0.047f, 0.88f); // 战场信息栏栏位默认底色（无玩家颜色时）

        private const float ColumnBgSatScale = 0.45f; // 栏位底色饱和度缩放（压低玩家色饱和度）
        private const float ColumnBgValue = 0.3f;     // 栏位底色明度（压暗，避免抢前景文字）
        private const float ColumnBgAlpha = 0.88f;    // 栏位底色透明度

        /// <summary>按玩家颜色生成战场信息栏栏位底色：保留色相，压低饱和度并压暗</summary>
        public static Color GetColumnBg(Color playerColor)
        {
            Color.RGBToHSV(playerColor, out float h, out float s, out float v);
            if (s <= 0.01f)
                return ColumnBgNeutral;
            Color c = Color.HSVToRGB(h, s * ColumnBgSatScale, ColumnBgValue);
            c.a = ColumnBgAlpha;
            return c;
        }
    }

    // 背包世界页签（科技/战绩仪表盘）配色
    public static class World
    {
        public static readonly Color Accent = new Color(1f, 0.843f, 0f, 1f);           // 标题/重点数值-金
        public static readonly Color ValueText = Color.white;                            // 指标数值-白
        public static readonly Color LabelText = new Color(0.75f, 0.75f, 0.75f, 1f);    // 指标标签-灰
        public static readonly Color HintText = new Color(0.6f, 0.6f, 0.6f, 1f);        // 底部来源提示-暗灰
        public static readonly Color ProgressFill = new Color(1f, 0.843f, 0f, 1f);      // 科技等级进度条-金
        public static readonly Color Win = new Color(0.35f, 0.85f, 0.4f, 1f);           // 胜场数值-绿
        public static readonly Color Lose = new Color(0.95f, 0.4f, 0.35f, 1f);          // 负场数值-红
        public static readonly Color RankFirst = new Color(1f, 0.843f, 0f, 1f);         // 第1名-金
        public static readonly Color RankSecond = new Color(0.78f, 0.8f, 0.84f, 1f);    // 第2名-银
        public static readonly Color RankThird = new Color(0.85f, 0.55f, 0.3f, 1f);     // 第3名-铜
        public static readonly Color RankOther = new Color(0.7f, 0.7f, 0.7f, 1f);       // 其他名次-灰
        public static readonly Color RankBadgeBg = new Color(0.16f, 0.16f, 0.18f, 1f);  // 名次徽章底色
    }

    // 华容道小游戏配色
    public static class Huarong
    {
        public static readonly Color Background = new Color(0.03f, 0.04f, 0.06f, 0.98f);   // 全屏背景
        public static readonly Color BoardFrame = new Color(0.20f, 0.13f, 0.08f, 1f);      // 棋盘外框
        public static readonly Color BoardBg = new Color(0.38f, 0.27f, 0.17f, 1f);         // 棋盘木纹底色
        public static readonly Color Goal = new Color(0.95f, 0.8f, 0.3f, 0.22f);           // 出口高亮
        public static readonly Color GoalSolved = new Color(0.35f, 0.85f, 0.45f, 0.45f);   // 出口高亮-已通关
        public static readonly Color BigPiece = new Color(0.95f, 0.62f, 0.30f, 1f);        // 曹操-2x2
        public static readonly Color VerticalPiece = new Color(0.55f, 0.75f, 0.50f, 1f);   // 竖将-1x2
        public static readonly Color HorizontalPiece = new Color(0.45f, 0.65f, 0.90f, 1f); // 关羽-2x1
        public static readonly Color SmallPiece = new Color(0.80f, 0.75f, 0.60f, 1f);      // 小兵-1x1
        public static readonly Color Text = new Color(0.8f, 0.85f, 0.9f, 1f);              // 进度等正文
        public static readonly Color Tip = new Color(0.75f, 0.8f, 0.85f, 1f);              // 操作提示
    }

    // 小游戏选关面板配色（华容道 / 七巧板共用）
    public static class LevelSelect
    {
        public static readonly Color MaskBg = new Color(0f, 0f, 0f, 0.65f);                 // 全屏遮罩
        public static readonly Color PanelBg = new Color(0.06f, 0.07f, 0.09f, 1f);          // 面板底色
        public static readonly Color CellNormal = new Color(0.20f, 0.20f, 0.25f, 0.95f);    // 格子-未通关
        public static readonly Color CellCleared = new Color(0.22f, 0.62f, 0.32f, 1f);      // 格子-已通关（明亮绿，需与未通关明显区分）
        public static readonly Color CellCurrent = new Color(0.72f, 0.58f, 0.15f, 1f);      // 格子-当前关卡
        public static readonly Color Text = new Color(1f, 0.95f, 0.85f);                    // 关卡名
        public static readonly Color Difficulty = new Color(1f, 0.75f, 0.1f);               // 难度
        public static readonly Color Cleared = new Color(0.8f, 1f, 0.8f);                   // 已通关（亮底上需偏白保证可读）
        public static readonly Color Uncleared = new Color(0.6f, 0.6f, 0.6f);               // 未通关
        public static readonly Color ResetBtn = new Color(0.2f, 0.2f, 0.25f, 0.9f);          // 重来按钮-常态
        public static readonly Color NextBtn = new Color(0.25f, 0.85f, 0.3f, 1f);           // 下一关按钮-明亮绿
    }

    // 七巧板小游戏配色
    public static class Tangram
    {
        public static readonly Color Background = new Color(0.03f, 0.04f, 0.06f, 0.98f);   // 全屏背景
        public static readonly Color BoardBg = new Color(0.09f, 0.11f, 0.15f, 1f);         // 拼图区底色
        public static readonly Color Ghost = new Color(0.85f, 0.85f, 0.85f, 0.20f);        // 目标轮廓
        public static readonly Color LargePiece = new Color(0.95f, 0.35f, 0.35f, 1f);      // 大三角-红
        public static readonly Color MediumPiece = new Color(0.35f, 0.75f, 0.45f, 1f);     // 中三角-绿
        public static readonly Color SmallPiece = new Color(0.35f, 0.6f, 0.95f, 1f);       // 小三角-蓝
        public static readonly Color SquarePiece = new Color(0.95f, 0.8f, 0.3f, 1f);       // 正方形-黄
        public static readonly Color ParallelogramPiece = new Color(0.7f, 0.5f, 0.95f, 1f); // 平行四边形-紫
        public static readonly Color PiecePlaced = new Color(0.65f, 0.65f, 0.65f, 1f);     // 已放置遮罩
        public static readonly Color Text = new Color(0.8f, 0.85f, 0.9f, 1f);              // 进度等正文
        public static readonly Color Tip = new Color(0.75f, 0.8f, 0.85f, 1f);              // 操作提示
    }
}
