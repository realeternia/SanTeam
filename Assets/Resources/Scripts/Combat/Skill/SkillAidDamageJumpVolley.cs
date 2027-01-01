using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 黄忠·乱射（ScriptName = "SkillAidDamageJumpVolley"）：原地跳起 → 滞空漂浮 → 3 箭射完 → 下落回原地。
/// 选人规则沿用乱射口径：主目标在施法者 Range（射程）内锁定；每箭以当前主目标为中心，
/// 在 Area（范围）内的存活敌方单位中随机抽 1 人（SysRandom，可重复命中同一目标）；
/// 主目标阵亡后从施法者 Range 内随机补一个新主目标作为新的乱射中心。
/// 滞空期间（缓慢上下浮动 + 左右轻摆的漂浮感）每 Strength2[hitInterval]（默认 0.6）秒射 1 箭，
/// 共 Strength2[hitCount]（默认 3）箭，3 箭全部射完并短暂停顿后才开始下落。
/// 单箭伤害 / 飞弹表现 / 命中特效 / Buff / 通用组件全部复用 SkillComDamageSingle（TargetType 含 missile 时走飞弹结算）。
/// 起跳到落地全程处于空中状态（BeginAirborne/EndAirborne：锁寻路与位移、不会死亡、不可被打断），连射期间禁止重复发动。
/// Strength2 参数：hitCount、hitInterval、jumpHeight、riseTime、fallTime。
/// </summary>
public class SkillAidDamageJumpVolley : SkillComDamageSingle
{
    /// <summary>未配置 hitCount 时的默认箭数</summary>
    private const int DefaultArrowCount = 3;
    /// <summary>未配置 hitInterval 时的默认箭间隔（秒）</summary>
    private const float DefaultArrowInterval = 0.6f;
    /// <summary>未配置 jumpHeight 时的默认滞空高度（世界单位）</summary>
    private const float DefaultJumpHeight = 18f;
    /// <summary>未配置 riseTime 时的默认起跳上升时长（秒）</summary>
    private const float DefaultRiseTime = 0.35f;
    /// <summary>未配置 fallTime 时的默认落地下降时长（秒）</summary>
    private const float DefaultFallTime = 0.3f;
    /// <summary>箭间隔下限（秒），避免配置 0 导致同帧连射</summary>
    private const float MinArrowInterval = 0.05f;
    /// <summary>起跳/落地时长下限（秒）</summary>
    private const float MinPhaseTime = 0.05f;
    /// <summary>升到滞空高度后、第一箭前的短暂停顿（秒），让“先跳起、再滞空射箭”的阶段清晰</summary>
    private const float FirstShotDelay = 0.15f;
    /// <summary>最后一箭射出后、开始下落前的短暂滞空停顿（秒），确保“3 箭射完才下来”</summary>
    private const float LastShotHold = 0.15f;
    /// <summary>滞空漂浮：缓慢上下浮动幅度（世界单位）</summary>
    private const float HoverBobAmplitude = 1.8f;
    /// <summary>滞空漂浮：上下浮动角速度（弧度/秒）</summary>
    private const float HoverBobAngularSpeed = 2.6f;
    /// <summary>滞空漂浮：左右轻微横移幅度（世界单位）</summary>
    private const float HoverSwayAmplitude = 0.5f;
    /// <summary>滞空漂浮：左右横移角速度（弧度/秒）</summary>
    private const float HoverSwayAngularSpeed = 1.6f;
    /// <summary>时间比较容差（秒），避免 0.05 步进累计误差导致发射时点偏移一帧</summary>
    private const float TimeEpsilon = 0.0001f;

    /// <summary>本次连射的当前乱射中心目标（每箭以它为中心在 Area 内随机；阵亡后换新主目标）</summary>
    private Chess volleyAimTarget;

    public SkillAidDamageJumpVolley(int id, Chess unit) : base(id, unit)
    {
    }

    public override bool CheckAidSkill()
    {
        if (moving)
            return false;

        // 主目标：施法者 Range 内当前索敌目标（乱射中心）
        var target = SelectTarget();
        if (target == null)
            return false;
        if (!CanCast(target))
            return false;

        PlayCast(target);
        moving = true;
        volleyAimTarget = target;
        owner.StartCoroutine(Volley(CalcForwardDir(target)));
        return true;
    }

    /// <summary>前方方向：自身→施法目标水平方向；重合时退化为自身朝向。</summary>
    private Vector3 CalcForwardDir(Chess target)
    {
        var dir = target.transform.position - owner.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
        {
            dir = owner.transform.forward;
            dir.y = 0f;
        }
        return dir.sqrMagnitude < 0.0001f ? Vector3.forward : dir.normalized;
    }

    /// <summary>
    /// 跳跃 + 连射主流程（同一时间轴）：起跳上升 → 滞空漂浮并逐箭发射（3 箭射完）→ 下落到起跳点。
    /// 全程处于空中状态并锁寻路/位移，落地或异常退出时在 finally 里复位。
    /// </summary>
    private IEnumerator Volley(Vector3 forwardDir)
    {
        var start = owner.transform.position;
        var groundY = owner.baseY + owner.heightOffset;
        var basePos = new Vector3(start.x, groundY, start.z);
        // 滞空漂浮的左右横移方向：取前方方向的水平垂直方向，轻摆不改变前后站位
        var swayDir = new Vector3(-forwardDir.z, 0f, forwardDir.x);
        var jumpHeight = Mathf.Max(0f, GetStr2("jumpHeight", DefaultJumpHeight));
        var riseTime = Mathf.Max(MinPhaseTime, GetStr2("riseTime", DefaultRiseTime));
        var fallTime = Mathf.Max(MinPhaseTime, GetStr2("fallTime", DefaultFallTime));
        var hitCount = Mathf.Max(1, (int)GetStr2("hitCount", DefaultArrowCount));
        var interval = Mathf.Max(MinArrowInterval, GetStr2("hitInterval", DefaultArrowInterval));

        // 时间轴：上升 riseTime → 滞空（首箭停顿 + 箭间隔 + 末箭停顿）→ 下降 fallTime
        var firstShotTime = riseTime + FirstShotDelay;
        var hoverDuration = FirstShotDelay + (hitCount - 1) * interval + LastShotHold;
        var hoverEndTime = riseTime + hoverDuration;
        var totalTime = hoverEndTime + fallTime;
        // 滞空终点相位（保证下落起点高度/横移与漂浮终点连续，不会跳变）
        var hoverEndBob = Mathf.Sin(hoverDuration * HoverBobAngularSpeed) * HoverBobAmplitude;
        var hoverEndSway = Mathf.Sin(hoverDuration * HoverSwayAngularSpeed) * HoverSwayAmplitude;

        // 空中状态：锁寻路/位移 + isAirborne（不会死亡、免疫负面 Buff/控制），落地时在 finally 里结束
        BeginAirborne();
        try
        {
            var elapsed = 0f;
            var shotIndex = 0;
            while (owner != null && owner.hp > 0)
            {
                Vector3 pos;
                if (elapsed < riseTime)
                {
                    // 1) 起跳上升：缓出（先快后慢）升到滞空高度
                    var t = Mathf.Clamp01(elapsed / riseTime);
                    var easeOut = 1f - (1f - t) * (1f - t);
                    pos = basePos;
                    pos.y = groundY + jumpHeight * easeOut;
                }
                else if (elapsed < hoverEndTime)
                {
                    // 2) 滞空漂浮：滞空高度附近缓慢上下浮动 + 左右轻摆
                    var hoverElapsed = elapsed - riseTime;
                    pos = basePos + swayDir * (Mathf.Sin(hoverElapsed * HoverSwayAngularSpeed) * HoverSwayAmplitude);
                    pos.y = groundY + jumpHeight + Mathf.Sin(hoverElapsed * HoverBobAngularSpeed) * HoverBobAmplitude;
                }
                else
                {
                    // 3) 下落：从滞空末位置缓入加速落回起跳点
                    var t = Mathf.Clamp01((elapsed - hoverEndTime) / fallTime);
                    var easeIn = t * t;
                    pos = basePos + swayDir * (hoverEndSway * (1f - t));
                    pos.y = Mathf.Lerp(groundY + jumpHeight + hoverEndBob, groundY, easeIn);
                }
                owner.transform.position = pos;

                // 4) 滞空期间到达发射时点：每箭以当前主目标为中心，在 Area 范围内随机抽 1 人（允许重复；无可选目标则该箭落空）
                while (shotIndex < hitCount && elapsed >= firstShotTime + shotIndex * interval - TimeEpsilon)
                {
                    var pick = PickRandomTarget();
                    if (pick != null)
                        ResolveHit(pick);
                    shotIndex++;
                }

                if (elapsed >= totalTime - TimeEpsilon)
                    break;

                yield return new WaitForSeconds(AirMoveStepTime);
                elapsed += AirMoveStepTime;
            }
        }
        finally
        {
            // 异常退出也要复位位置与空中/寻路锁，避免残留状态导致单位卡位或永久锁位
            if (owner != null)
                owner.transform.position = basePos;
            EndAirborne();
            moving = false;
            volleyAimTarget = null;
        }
    }

    /// <summary>
    /// 每箭独立随机（乱射口径）：以当前主目标为中心，在 skillCfg.Area 范围内按技能行 SelectOnly/SelectFirst
    /// 选出存活敌方候选，用 SysRandom 随机抽 1 人（允许重复命中同一目标）。
    /// 主目标阵亡时先从施法者 Range（skillCfg.Range）内随机补一个新主目标作为新的乱射中心。
    /// </summary>
    private Chess PickRandomTarget()
    {
        if (volleyAimTarget == null || volleyAimTarget.hp <= 0)
        {
            var retarget = SelectTargets(owner.transform.position, skillCfg.Range, false, 0);
            if (retarget.Count == 0)
                return null;
            volleyAimTarget = retarget[SysRandom.Range(0, retarget.Count)];
        }

        var center = volleyAimTarget.transform.position;
        var candidates = SelectTargets(center, skillCfg.Area, false, 0);
        if (candidates.Count == 0)
            return volleyAimTarget.hp > 0 ? volleyAimTarget : null;
        return candidates[SysRandom.Range(0, candidates.Count)];
    }
}
