using CommonConfig;
using UnityEngine;

/// <summary>
/// 姜维·流光（车，ScriptName = "SkillAidDamageLineLaser"）：向正前方及左右各 25° 共 3 道激光，
/// 每道复用惊雷的方向型导弹流程独立结算（各自最多命中原有 TargetCount 个目标，互不去重，
/// 同一目标被多道命中时伤害叠加），命中附加效果走基类 OnMissileHit（未配置 BuffId 时不挂 buff）。
/// 朝向计算与单道激光发射封装为 protected 辅助方法，供陆逊·火海（SkillAidDamageCastingBarrage）复用。
/// </summary>
public class SkillAidDamageLineLaser : SkillComDamageShockWave
{
    /// <summary>扇形左右两侧相对正前方的偏转角（度）</summary>
    protected const float LaserSpreadAngle = 25f;

    public SkillAidDamageLineLaser(int id, Chess unit) : base(id, unit)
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

        owner.PlayerAnim(skillCfg.Action);
        PlaySelfEffect();

        var startPos = owner.transform.position;
        var forward = CalcForward(startPos, target);
        var damage = GetSkillDamage();
        // 目标点只用于确定飞行方向（协程内取方向向量归一化），实际飞行距离由 SummonTime × SummonSpeed 决定；
        // 每道激光是独立导弹（各自维护已命中列表），同一目标被多道命中时叠加结算
        for (int i = -1; i <= 1; i++)
        {
            var dir = Quaternion.Euler(0f, i * LaserSpreadAngle, 0f) * forward;
            FireLaser(startPos, dir, damage);
        }

        GameLog.Debug("SkillAidDamageLineLaser id=" + id.ToString() + " damage=" + damage.ToString());

        return true;
    }

    /// <summary>取施法者指向目标的水平单位方向；两者重合时退化为正前方 (0,0,1)。</summary>
    protected Vector3 CalcForward(Vector3 startPos, Chess target)
    {
        var forward = target.transform.position - startPos;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
            forward = new Vector3(0f, 0f, 1f);
        return forward.normalized;
    }

    /// <summary>
    /// 沿 dir 发射一道方向型导弹（飞行时长取 SummonTime、速度取 SummonSpeed、命中判定宽度取 Area），
    /// 命中附加效果走基类 OnMissileHit（未配置 BuffId 时不挂 buff）。
    /// </summary>
    protected void FireLaser(Vector3 startPos, Vector3 dir, int damage)
    {
        WorldManager.Instance.CreateSpellMissile(owner, startPos + dir * skillCfg.Range, GetSummonTime(), skillCfg.SummonSpeed, skillCfg.Area, skillCfg.Id, damage, skillCfg.HitEffect, null, OnMissileHit, effectTint);
    }
}
