using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CommonConfig;

public class HeroInfo : MonoBehaviour
{
    public TMP_Text heroName;
    public TMP_Text heroGradeTxt;
    public TMP_Text heroDefTxt;
    public Image heroImage;
    public Image healthImg;
    public Image errorImg;
    public Image classImg;

    // 紧凑布局组（cell 宽 50）：一栏英雄过多、常规布局放不下时启用
    public GameObject normalRoot;
    public GameObject compactRoot;
    public Image compactHead;
    public TMP_Text compactNameTxt;
    public Image compactHpFill;
    public TMP_Text compactGradeTxt;

    // 阵亡后整格压暗：底色加深 + 整格透明度降低
    private const float DeadCellAlpha = 0.6f;
    private static readonly Color DeadCellBgColor = new Color(0.02f, 0.02f, 0.02f, 0.9f);

    private int curAtk;
    private int curHp;
    private int curMaxHp;
    private bool isSoldier;
    private int strengthScore;
    private CanvasGroup cellGroup;
    private Image cellBg;
    private Color normalBgColor = Color.white;
    private Color nameColor = Color.white;
    private readonly Color levelColor = new Color(0.9f, 0.9f, 0.9f, 1f);
    private string nameStr = string.Empty;
    private string levelStr = string.Empty;

    void Awake()
    {
        cellGroup = GetComponent<CanvasGroup>();
        if (cellGroup == null)
            cellGroup = gameObject.AddComponent<CanvasGroup>();
        cellBg = GetComponent<Image>();
        if (cellBg != null)
            normalBgColor = cellBg.color;
        if (errorImg != null)
            errorImg.gameObject.SetActive(false);
    }

    // 切换常规/紧凑布局（只切换预制体内已有的两组节点，不在运行时拼 UI）
    public void SetCompact(bool compact)
    {
        if (normalRoot != null)
            normalRoot.SetActive(!compact);
        if (compactRoot != null)
            compactRoot.SetActive(compact);
    }

    // 显示/隐藏整个 cell（紧凑栏位只显示筛选出的 cell，未显示的仍在后台刷新数据）
    public void SetVisible(bool visible)
    {
        if (gameObject.activeSelf != visible)
            gameObject.SetActive(visible);
    }

    // 强度分：攻击/生命评级档位之和，用于紧凑栏位优先显示最强英雄
    public int StrengthScore
    {
        get { return strengthScore; }
    }

    // 英雄/小兵等级文本（常规组与紧凑组同时设置，显示为「名字 等级」一行，如「于禁 1」）
    public void SetHeroLevel(string level)
    {
        levelStr = level ?? string.Empty;
        RefreshNameText();
    }

    // 小兵汇总 cell：存活数/总数、总血量与百分比（复用英雄 cell 的节点，评级位置改显示百分比）
    public void SetSoldier(int aliveCount, int totalCount, int hp, int maxHp)
    {
        isSoldier = true;
        SetHeroName("兵", Color.white);
        SetHeroLevel(aliveCount + "/" + totalCount);
        if (heroDefTxt != null)
            heroDefTxt.text = hp + "/" + maxHp;
        SetHpRate(hp, maxHp);
    }

    // 是否已阵亡（初始未初始化血量时不视为阵亡，避免刚创建就被排到后面）
    public bool IsDead
    {
        get { return curMaxHp > 0 && curHp <= 0; }
    }

    // 头像（常规组与紧凑组同时设置）
    public void SetHeaderSprite(Sprite sprite)
    {
        if (heroImage != null)
            heroImage.sprite = sprite;
        if (compactHead != null)
            compactHead.sprite = sprite;
    }

    // 英雄名（常规组与紧凑组同时设置；等级由 SetHeroLevel 提供，最终拼成「名字 等级」一行）
    public void SetHeroName(string name, Color color)
    {
        nameStr = name ?? string.Empty;
        nameColor = color;
        RefreshNameText();
    }

    // 拼「名字 等级」一行：名字用品质色，等级数字用浅灰；阵亡时整体转灰；紧凑组名字与等级之间不留空格
    private void RefreshNameText()
    {
        bool dead = curMaxHp > 0 && curHp <= 0;
        Color nc = dead ? Color.gray : nameColor;
        Color lc = dead ? Color.gray : levelColor;
        string namePart = "<color=#" + ColorUtility.ToHtmlStringRGB(nc) + ">" + nameStr + "</color>";
        string levelPart = string.IsNullOrEmpty(levelStr)
            ? string.Empty
            : "<color=#" + ColorUtility.ToHtmlStringRGB(lc) + ">" + levelStr + "</color>";
        if (heroName != null)
        {
            heroName.text = string.IsNullOrEmpty(levelPart) ? namePart : namePart + " " + levelPart;
            heroName.color = Color.white;
        }
        if (compactNameTxt != null)
        {
            compactNameTxt.text = namePart + levelPart;
            compactNameTxt.color = Color.white;
        }
    }

    // 职业图标（职业技能图标，约定与布阵格 jobIcon 一致：Textures/SkillPic/ + 职业技能 Icon）
    public void SetJobIcon(HeroConfig heroCfg)
    {
        if (classImg == null)
            return;
        var skillCfgs = ConfigManager.GetHeroSkillConfigs(heroCfg);
        classImg.sprite = skillCfgs.Count > 0
            ? Resources.Load<Sprite>("Textures/SkillPic/" + skillCfgs[0].Icon)
            : null;
    }

    // 刷新战斗属性显示：攻击/生命只显示评级，防御/魔法显示数值
    public void SetAttr(int atk, int armor, int magicRes)
    {
        curAtk = atk;
        if (heroDefTxt != null)
            heroDefTxt.text = "防" + armor + " 抗" + magicRes;
        RefreshGrades();
    }

    public void SetHpRate(int hp, int maxHp)
    {
        curMaxHp = maxHp;
        curHp = hp;
        float hpRate = maxHp > 0 ? (float)hp / maxHp : 0f;
        float clampRate = Mathf.Clamp01(hpRate);
        if (healthImg != null)
            healthImg.rectTransform.anchorMax = new Vector2(clampRate, 1f);
        if (compactHpFill != null)
            compactHpFill.rectTransform.anchorMax = new Vector2(clampRate, 1f);
        bool dead = hpRate <= 0;
        ApplyDeadVisual(dead);
        if (errorImg != null)
            errorImg.gameObject.SetActive(dead);
        RefreshNameText();
        if (compactHead != null)
            compactHead.color = dead ? Color.gray : Color.white;
        if (hpRate <= 0.5f)
        {
            if (healthImg != null)
                healthImg.color = Color.yellow;
            if (compactHpFill != null)
                compactHpFill.color = Color.yellow;
        }
        else
        {
            if (healthImg != null)
                healthImg.color = Color.green;
            if (compactHpFill != null)
                compactHpFill.color = Color.green;
        }
        RefreshGrades();
    }

    private void RefreshGrades()
    {
        if (isSoldier)
        {
            // 小兵 cell：评级位置显示总血量百分比
            int pct = curMaxHp > 0 ? Mathf.RoundToInt(Mathf.Clamp01((float)curHp / curMaxHp) * 100f) : 0;
            string pctText = pct + "%";
            if (heroGradeTxt != null)
                heroGradeTxt.text = pctText;
            if (compactGradeTxt != null)
                compactGradeTxt.text = pctText;
            return;
        }
        string atkGrade = BattleGrade.GetAtkGrade(curAtk);
        string hpGrade = BattleGrade.GetHpGrade(curMaxHp);
        strengthScore = BattleGrade.GetTierIndex(atkGrade) + BattleGrade.GetTierIndex(hpGrade);
        if (heroGradeTxt != null)
        {
            heroGradeTxt.text = SysColor.ColorText("攻" + atkGrade, GetGradeColor(atkGrade))
                + " " + SysColor.ColorText("命" + hpGrade, GetGradeColor(hpGrade));
        }
        if (compactGradeTxt != null)
        {
            compactGradeTxt.text = SysColor.ColorText(atkGrade, GetGradeColor(atkGrade))
                + "/" + SysColor.ColorText(hpGrade, GetGradeColor(hpGrade));
        }
    }

    // 阵亡后整个 cell 再压暗一点（底色加深 + 整格降低透明度）
    private void ApplyDeadVisual(bool dead)
    {
        if (cellGroup != null)
            cellGroup.alpha = dead ? DeadCellAlpha : 1f;
        if (cellBg != null)
            cellBg.color = dead ? DeadCellBgColor : normalBgColor;
    }

    private static Color GetGradeColor(string grade)
    {
        int index = BattleGrade.GetTierIndex(grade);
        var tiers = SysColor.Grade.Tiers;
        if (index >= 0 && index < tiers.Length)
            return tiers[index];
        return SysColor.Grade.D;
    }
}
