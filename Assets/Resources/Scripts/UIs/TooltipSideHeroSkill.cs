using UnityEngine;
using UnityEngine.UI;
using CommonConfig;

// 侧边栏英雄技能 tips：复用 ToolTipHeroSkill.prefab 的技能行（底图 + 分类描边 + 描述），
// 由 PanelManager 在 Prefabs/ToolTipHeroSkill 上运行时挂载本组件，避免新建 prefab / 手写 .meta。
public class TooltipSideHeroSkill : BaseTooltip
{
    private TooltipHeroSkill row;

    protected override void Awake()
    {
        base.Awake();
        row = GetComponent<TooltipHeroSkill>();
        // tips 不参与点击，避免挡住侧边栏的技能选项
        var graphics = GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
            graphics[i].raycastTarget = false;
    }

    // 显示单个技能的 tips（等级按卡片等级，超过 5 级沿用最高级）；heroId 用于按当前英雄重算数值
    public void ShowSkill(SkillConfig cfg, int level, int heroId)
    {
        if (cfg == null)
        {
            HideTooltip();
            return;
        }
        if (row == null)
        {
            GameLog.Error("TooltipSideHeroSkill: ToolTipHeroSkill 组件缺失");
            return;
        }

        int lv = Mathf.Clamp(level, 1, 5);
        var lvCfg = ConfigManager.GetSkillConfig(cfg.Sname, lv) ?? cfg;
        // 换技能后按当前英雄的品质/法术倍率重算展示数值，与战斗结算一致
        string text = cfg.Name + ConfigManager.GetHeroSkillDescript(lvCfg, heroId, true);
        row.SetSkill(text, cfg.Type, cfg.Icon, lv);
        rect.sizeDelta = new Vector2(TooltipHeroSkill.RowMinWidth, 100f);
        Show();
    }
}
