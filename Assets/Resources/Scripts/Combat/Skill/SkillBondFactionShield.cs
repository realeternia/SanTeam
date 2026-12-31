using CommonConfig;
using UnityEngine;

/// <summary>
/// 国家护盾技能：战斗开始(BattleBegin)时按技能等级(1~5)给自身施加同阵营护盾。
/// 护盾 = 最大生命 × 键 shield（0.15~0.75，对应配置行 2000001~2000005，同阵营 2~6 人）；
/// 主公(王)上阵时护盾比例额外 +诸侯职业技能(王)当级 键 shield（与旧默认护盾机制一致）。
/// 技能由 FactionShieldManager 在战斗开始时按同阵营人数授予对应等级，效果统一走 Buff 系统。
/// 占卜加成：factionShieldPct 提升护盾量；factionShieldAtk 使国家羁绊生效的英雄额外获得攻击。
/// </summary>
public class SkillBondFactionShield : Skill
{
    /// <summary>主公(王)上阵时，提供额外护盾加成的诸侯职业技能缩写（技能Id按 Lv 取 SkillConfig，护盾额外 = 该技能当级 键 shield）</summary>
    private const string KingSkillSname = "王";

    public SkillBondFactionShield(int id, Chess unit) : base(id, unit)
    {
    }

    public override void BattleBegin()
    {
        var buffCfg = BuffConfig.GetConfigByNameS(skillCfg.BuffId);
        if (buffCfg == null)
        {
            GameLog.Error($"国家护盾技能缺少护盾Buff配置: BuffId={skillCfg.BuffId} 技能id={id}");
            return;
        }

        var player = owner.GetPlayerInfo();
        int shieldPct = DivinationManager.GetFactionShieldPct(player);
        float rate = (GetStr2("shield") + GetKingShieldBonus()) * (1f + Mathf.Max(0, shieldPct) / 100f);
        var shieldHp = (int)(owner.maxHp * rate);
        BuffManager.AddBuff(owner, owner, id, buffCfg.Id, skillCfg.BuffTime);
        var shield = owner.GetBuff(buffCfg.Id) as BuffShield;
        if (shield != null)
            shield.AddHp(shieldHp);
        GameLog.Debug($"国家护盾 技能id={id} 等级={Level} 护盾={shieldHp}({rate * 100:0}%)");

        // 占卜「龙威」：国家羁绊生效（即获得国家护盾）的英雄额外获得攻击
        int atkPct = DivinationManager.GetFactionShieldAtkPct(player);
        if (atkPct > 0)
        {
            int atkAdd = Mathf.RoundToInt(owner.atk * atkPct / 100f);
            JobLinkManager.ApplyAttr(owner, "atk", atkAdd);
            GameLog.Debug($"国家护盾 占卜加攻 技能id={id} 攻击+{atkAdd}({atkPct}%)");
        }
    }

    // 统计本侧上阵主公(王)数量（战斗开始时结算一次）
    private int CountKingOnSide()
    {
        int count = 0;
        foreach (var unit in WorldManager.Instance.GetUnitsMySide(owner.side))
        {
            if (unit.isHero && unit.hp > 0 && ConfigManager.IsKingHero(unit.heroId))
                count++;
        }
        return count;
    }

    // 主公(王)上阵：同阵营护盾额外 = 诸侯职业技能(王)对应等级(王数)的 键 shield（读配置，不硬编码）
    private float GetKingShieldBonus()
    {
        int kingCount = CountKingOnSide();
        if (kingCount <= 0)
            return 0f;
        var kingSkill = ConfigManager.GetSkillConfig(KingSkillSname, kingCount);
        if (kingSkill == null)
        {
            GameLog.Error($"诸侯技能配置缺失: Sname={KingSkillSname} Lv={kingCount}");
            return 0f;
        }
        return ConfigManager.GetSlotValue(kingSkill.Strength2, "shield");
    }
}
