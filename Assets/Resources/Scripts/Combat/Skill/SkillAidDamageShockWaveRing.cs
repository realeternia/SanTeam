using CommonConfig;
using UnityEngine;

/// <summary>
/// 董卓·暴虐专用（ScriptName = "SkillAidDamageShockWaveRing"）：以自身为中心向周围 8 个方向（每 45°）各射出一道冲击波，
/// 每道复用冲击波方向型导弹流程独立结算（各自最多命中 TargetCount 个目标，互不去重，近距离被相邻多道命中时伤害叠加），
/// 飞行距离由 Range 决定（Range / SummonSpeed 换算飞行时长）。
/// BuffId（暴击提升）为自身增益：施法时挂给自身一次，不挂给命中敌人；命中后处理沿用冲击波统一路径（双击差额/破盾/燃蓝/驱散 + 击退）。
/// </summary>
public class SkillAidDamageShockWaveRing : SkillComDamageShockWave
{
    /// <summary>环形冲击波方向数（每 360/8 = 45° 一道）</summary>
    private const int WaveCount = 8;
    /// <summary>未配 SummonSpeed 时的默认飞行速度（与基类冲击波一致）</summary>
    private const float DefaultSummonSpeed = 20f;
    /// <summary>未配 Range 时的默认飞行距离</summary>
    private const float DefaultRange = 40f;

    public SkillAidDamageShockWaveRing(int id, Chess unit) : base(id, unit)
    {
    }

    public override bool CheckAidSkill()
    {
        // 主动施放：射程内需有敌人锁定目标（方向固定 8 向，不以目标方向为准），再按 MP/CD/概率闸门判定
        var target = SelectSingleTarget(skillCfg.Range);
        if (target == null)
            return false;
        if (!CheckBurst(target))
            return false;

        owner.PlayerAnim(skillCfg.Action);
        PlaySelfEffect();
        ApplySelfBuff();

        var startPos = owner.transform.position;
        var damage = GetSkillDamage();
        var speed = skillCfg.SummonSpeed > 0f ? skillCfg.SummonSpeed : DefaultSummonSpeed;
        var range = skillCfg.Range > 0f ? skillCfg.Range : DefaultRange;
        var flyTime = Mathf.Max(0.05f, range / speed);
        for (var i = 0; i < WaveCount; i++)
        {
            var dir = Quaternion.Euler(0f, i * (360f / WaveCount), 0f) * Vector3.forward;
            WorldManager.Instance.CreateSpellMissile(owner, startPos + dir * range, flyTime, speed, skillCfg.Area, skillCfg.Id, damage, skillCfg.HitEffect, ShockWaveDamageMulti, OnRingHit, effectTint);
        }

        GameLog.Debug("SkillAidDamageShockWaveRing id=" + id.ToString() + " damage=" + damage.ToString());
        return true;
    }

    /// <summary>自身增益 Buff（如暴击提升）：施法时挂给自身一次，不随导弹命中重复挂给敌人。</summary>
    private void ApplySelfBuff()
    {
        if (string.IsNullOrEmpty(skillCfg.BuffId))
            return;

        var buffCfg = BuffConfig.GetConfigByNameS(skillCfg.BuffId);
        if (buffCfg == null)
        {
            GameLog.Error("SkillAidDamageShockWaveRing: 未找到Buff短名：" + skillCfg.BuffId);
            return;
        }
        ApplyBuffToUnit(owner, buffCfg.Id);
    }

    /// <summary>导弹命中后处理：走冲击波统一命中后效果 + 击退，但不把 BuffId 挂给敌人。</summary>
    private void OnRingHit(Chess target)
    {
        if (target == null || target.hp <= 0)
            return;

        ApplyShockWaveHitEffects(target);
        PushTargetBack(target);
    }
}
