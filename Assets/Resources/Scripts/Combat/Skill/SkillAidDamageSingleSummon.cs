using System;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 关羽·分兵：对目标造成一次魔法伤害，并以目标单位为对称中心，在本体的镜像位置召唤一个影分身
/// （攻击/生命按 Strength2 比例 inheritRate 继承本体）。镜像点踩墙时回退到目标身后 Area 距离处。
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

        // 召唤影分身：落在"以目标为对称中心、本体位置的镜像点"，攻击/生命继承本体 × key "inheritRate"
        var shadowPosition = MirrorPosition(target.transform.position);
        var shadow = SummonUnit(shadowPosition, CombatConst.SoldierShadow, HeroConfig.GetConfig(owner.heroId).Icon);
        shadow.atk = (int)(owner.atk * GetStr2("inheritRate"));
        shadow.maxHp = (int)(owner.maxHp * GetStr2("inheritRate"));
        shadow.hp = shadow.maxHp;

        owner.PlayerAnim(skillCfg.Action);
        PlaySelfEffect();
        PlaySkillEffect(target, skillCfg.SelfEffect);
        return true;
    }

    /// <summary>本体位置以目标点为对称中心的镜像点；镜像点踩墙时回退到目标前方 Area 距离处（沿本体→目标方向）</summary>
    private Vector3 MirrorPosition(Vector3 targetPos)
    {
        var mirror = targetPos * 2f - owner.transform.position;
        mirror.y = owner.transform.position.y;
        if (!WorldManager.Instance.CheckPositionBlocked(owner, mirror))
            return mirror;

        var dir = targetPos - owner.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
            dir = owner.transform.forward;
        dir.y = 0f;
        var fallback = targetPos + dir.normalized * skillCfg.Area;
        fallback.y = owner.transform.position.y;
        return fallback;
    }
}
