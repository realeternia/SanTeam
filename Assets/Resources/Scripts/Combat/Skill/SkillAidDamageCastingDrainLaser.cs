using System.Collections;
using UnityEngine;

/// <summary>
/// 诸葛亮·禳星（ScriptName = "SkillAidDamageCastingDrainLaser"）：
/// 瞬发后持续 SummonTime 秒，用绿色粗激光连接施法者与目标并吸取生命：
/// · 施法时给目标挂 BuffId（乱）持续 BuffTime 秒（晕眩），期间不再刷新；
/// · 之后每秒结算一次：DamageStrength 视为 SummonTime 内总伤害，按跳数均分（GetTickDamage）对目标造成法术伤害，并按 Strength2[suck] 比例把每跳伤害回复自身（吸血不算治疗，不吃治疗加成）；
/// · 非持续施法：施法者可自由移动/普攻，由协程独立维持伤害；自身每跳重播 SelfEffect（持续闪烁）；
/// · 激光两点始终连接自身与目标（双方移动实时跟随），自身或目标死亡时立即销毁并结束吸取。
/// </summary>
public class SkillAidDamageCastingDrainLaser : Skill
{
    /// <summary>伤害与吸血结算间隔（秒），共结算 SummonTime / TickInterval 次</summary>
    private const float TickInterval = 1f;
    /// <summary>连接激光粗细倍率（相对郭嘉·遗计的固定激光更粗）</summary>
    private const float LaserThicknessScale = 1.8f;

    /// <summary>吸取进行中（防止上一个吸取未结束时重复释放叠加多条激光）</summary>
    private bool draining;

    public SkillAidDamageCastingDrainLaser(int id, Chess unit) : base(id, unit)
    {
    }

    public override bool CheckAidSkill()
    {
        if (draining)
            return false;

        // 单体技能走 SelectSingleTarget（未配 SelectFirst 时沿用当前索敌目标并校验射程）
        var target = SelectSingleTarget(skillCfg.Range);
        if (target == null)
            return false;
        if (!CheckBurst(target))
            return false;

        owner.PlayerAnim(skillCfg.Action);
        PlaySelfEffect();

        // 非持续施法：不进 StartCasting（不锁移动/普攻），由协程独立维持 5 秒吸取
        owner.StartCoroutine(DrainChannel(target));
        return true;
    }

    IEnumerator DrainChannel(Chess target)
    {
        draining = true;

        // 施法时施加一次晕眩（持续 BuffTime 秒，期间不刷新，总控制时长即 BuffTime）
        var stunIds = GetSkillBuffIds();
        foreach (var buffId in stunIds)
            BuffManager.AddBuff(target, owner, id, buffId, skillCfg.BuffTime);

        // 激光视觉：点到点连接自身与当前目标，双方移动时两点实时跟随
        var beam = LaserBeamController.SpawnConnect(owner, target, 0f, SysColor.Skill.DrainLaserGreen, LaserThicknessScale);

        var duration = Mathf.Max(0.1f, skillCfg.SummonTime);
        var endTime = Time.time + duration;
        // DamageStrength 为整段总伤害，按跳数均分，避免每秒伤害过高（与火墙/火焰场等持续伤害技能一致）
        var tickDamage = GetTickDamage(Mathf.Max(1, Mathf.RoundToInt(duration / TickInterval)));
        var suck = GetStr2("suck");
        while (Time.time < endTime)
        {
            // 自身死亡：结束吸取
            if (owner == null || owner.hp <= 0)
                break;

            // 目标死亡：提前结束吸取
            if (target == null || target.hp <= 0)
                break;

            owner.PlayerAnim(skillCfg.Action);
            // 自身持续闪烁特效：每跳重播一次，覆盖整个吸取过程
            PlaySelfEffect();

            var damage = tickDamage;
            if (damage > 0)
            {
                target.OnSkillDamaged(owner, skillId, damage);
                // 吸血：把造成的伤害按 suck 比例回复自身生命
                if (suck > 0f)
                    owner.HealTarget(owner, skillId, Mathf.RoundToInt(damage * suck), false);
                PlaySkillEffect(target, skillCfg.HitEffect);
                if (beam != null)
                    beam.PlayImpact(target);
            }

            yield return new WaitForSeconds(TickInterval);
        }

        if (beam != null)
            beam.Dispose();
        draining = false;
    }
}
