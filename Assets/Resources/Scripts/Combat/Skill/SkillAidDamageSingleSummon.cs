using System;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 关羽·分兵 / 关兴·复仇：对目标造成一次魔法伤害，并在施法者身边召唤一个影分身
/// （攻击/生命按 Strength2 比例 inheritRate 继承本体）。召唤点优先取施法者左右侧贴身位，其次身后；
/// 候选点均踩墙时落回施法者自身位置。
/// </summary>
public class SkillAidDamageSingleSummon : Skill
{
    public SkillAidDamageSingleSummon(int id, Chess unit) : base(id, unit)
    {
    }

    public override bool CheckAidSkill()
    {
        // 单体技能同样走 SelectOnly / SelectFirst（未配 SelectFirst 时沿用当前索敌目标）
        var target = SelectSingleTarget(skillCfg.Range);
        if (target == null)
            return false;
        if (!CheckBurst(target))
            return false;

        // 本体魔法伤害（每次释放只结算一次）
        target.OnSkillDamaged(owner, id, GetSkillDamage());

        // 可选 Debuff（如关兴的减攻"慑"）：伤害后挂给目标；关羽未配 BuffId 时为空操作
        if (target != null && target.hp > 0)
            ApplySkillBuffs(target);

        // 召唤影分身：落在施法者身边，攻击/生命继承本体 × key "inheritRate"
        var shadowPosition = SummonPosition(target.transform.position);
        var shadow = SummonUnit(shadowPosition, CombatConst.SoldierShadow, HeroConfig.GetConfig(owner.heroId).Icon);
        shadow.atk = (int)(owner.atk * GetStr2("inheritRate"));
        shadow.maxHp = (int)(owner.maxHp * GetStr2("inheritRate"));
        shadow.hp = shadow.maxHp;

        PlayCastAnim(AnimEnhance.Special);
        PlaySelfEffect();
        PlaySkillEffect(target, skillCfg.SelfEffect);
        return true;
    }

    /// <summary>
    /// 召唤点：施法者身边（偏移取双方贴身间距，影子与本体同为英雄体型，避免与本体重叠）；
    /// 依次尝试左右侧、身后，候选点踩墙则换下一个，全部被挡时落回施法者自身位置。
    /// </summary>
    private Vector3 SummonPosition(Vector3 targetPos)
    {
        var origin = owner.transform.position;
        var dir = targetPos - origin;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
            dir = owner.transform.forward;
        dir.y = 0f;
        dir.Normalize();

        var side = Vector3.Cross(Vector3.up, dir).normalized;
        var offset = owner.UnitRadius * 2f + CombatConst.UnitSpacingPadding;
        var candidates = new[] { side, -side, -dir };
        foreach (var candidateDir in candidates)
        {
            var pos = origin + candidateDir * offset;
            pos.y = origin.y;
            if (!WorldManager.Instance.CheckPositionBlocked(owner, pos))
                return pos;
        }
        return origin;
    }
}
