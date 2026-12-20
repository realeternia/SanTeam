using System.Collections;
using UnityEngine;

/// <summary>
/// 陆逊·火海（炮，ScriptName = "SkillAidDamageCastingBarrage"）：姜维·流光（SkillAidDamageLineLaser）的持续施法扩展。
/// 引导期间无法移动/普攻（castingSkillId>0），被晕眩/死亡立即打断；
/// 起手锁定施法方向，首波立即发射，之后每 hitInterval 秒追加一波，共 hitCount 波；
/// 每波按 SummonCount 发导弹在 ±LaserSpreadAngle 内均匀平铺（各自独立结算、互不去重，同一目标可被多发叠加命中），
/// 命中附加效果走基类 OnMissileHit（未配置 BuffId 时不挂 buff）。
/// </summary>
public class SkillAidDamageCastingBarrage : SkillAidDamageLineLaser
{
    /// <summary>未配置 hitCount 时的默认波数</summary>
    private const int DefaultWaveCount = 1;
    /// <summary>未配置 hitInterval 时的默认波间隔(秒)</summary>
    private const float DefaultWaveInterval = 0.75f;
    /// <summary>未配置 SummonCount 时的默认每波导弹数</summary>
    private const int DefaultMissileCount = 4;

    public SkillAidDamageCastingBarrage(int id, Chess unit) : base(id, unit)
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

        // 起手锁定朝向，引导期间每波沿同一方向平铺发射
        var forward = CalcForward(owner.transform.position, target);
        // 引导状态：引导期内 castingSkillId>0，MoveAndFight 提前返回（无法移动/普攻），被晕眩/死亡打断
        owner.StartCasting(id, CastBarrage(forward));
        return true;
    }

    private IEnumerator CastBarrage(Vector3 forward)
    {
        var waveCount = Mathf.Max(1, (int)GetStr2("hitCount", DefaultWaveCount));
        var waveInterval = Mathf.Max(0.05f, GetStr2("hitInterval", DefaultWaveInterval));
        var missileCount = skillCfg.SummonCount > 0 ? skillCfg.SummonCount : DefaultMissileCount;
        var damage = GetSkillDamage();

        for (var wave = 0; wave < waveCount; wave++)
        {
            // 被动打断（晕眩/死亡）：BreakCasting 已把 castingSkillId 置0，此处结束引导
            if (owner == null || owner.hp <= 0 || owner.castingSkillId != id)
                yield break;

            // 引导期间每波播放一次施法动作
            owner.PlayerAnim(skillCfg.Action);

            var startPos = owner.transform.position;
            for (var i = 0; i < missileCount; i++)
            {
                // 平铺：多发时在 ±LaserSpreadAngle 内等距分布（首尾落在两侧偏转角上），单发时朝正前方
                var angle = missileCount > 1
                    ? -LaserSpreadAngle + i * (2f * LaserSpreadAngle / (missileCount - 1))
                    : 0f;
                var dir = Quaternion.Euler(0f, angle, 0f) * forward;
                FireLaser(startPos, dir, damage);
            }

            GameLog.Debug("SkillAidDamageCastingBarrage id=" + id.ToString() + " wave=" + (wave + 1).ToString() + "/" + waveCount.ToString() + " missiles=" + missileCount.ToString() + " damage=" + damage.ToString());

            if (wave < waveCount - 1)
                yield return new WaitForSeconds(waveInterval);
        }
    }
}
