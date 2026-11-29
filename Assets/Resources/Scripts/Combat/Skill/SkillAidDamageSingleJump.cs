using System.Collections;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 特化跳跃技能（邓艾·险渡 / 吕蒙·白衣袭）：跃向 Range 内最远的敌方英雄（SelectFirst=heroFirst;farthest，
/// 无英雄时退化为最远小兵），落地时对其造成一次单体技能伤害并施加 BuffId 对应的 BuffTime 秒；
/// 停留 Strength2.stayTime 秒（未配则 BuffTime）后沿抛物线跳回起跳点（仅自身存活时）。
/// 两段跳跃统一走 Skill.JumpTo（跳跃期间 isJumping，击退/拖拽/换位等外部位移无法打断，动作必播完）。
/// </summary>
public class SkillAidDamageSingleJump : Skill
{
    /// <summary>跳跃峰值高度（世界单位）</summary>
    private const float JumpHeight = 18f;
    /// <summary>单段跳跃耗时（秒）</summary>
    private const float JumpDuration = 0.6f;
    /// <summary>落点与目标的水平距离候选（依次尝试，被挡则收短，最后落到目标脚下）</summary>
    private static readonly float[] LandDists = { 12f, 6f, 0f };

    /// <summary>整段跳跃流程（去程/停留/回程）进行中，期间禁止重复发动</summary>
    private bool sequenceRunning;

    public SkillAidDamageSingleJump(int id, Chess unit) : base(id, unit)
    {
    }

    public override bool CheckAidSkill()
    {
        if (owner.hp <= 0 || owner.isJumping || sequenceRunning)
            return false;

        // 目标：按 SelectOnly / SelectFirst 选（典型 enemy + heroFirst;farthest，无英雄时退化为最远的小兵）
        var picked = SelectTargets(owner.transform.position, skillCfg.Range, false, 1);
        var target = picked.Count > 0 ? picked[0] : null;
        if (target == null)
            return false;
        if (!CheckBurst(target))
            return false;

        // 整段（去程 + 停留 + 回程）锁住寻路，避免落地后自行走开；同时防止 CD 内重复发动
        sequenceRunning = true;
        owner.noMoveCount++;
        owner.LockTarget(target);
        owner.StartCoroutine(JumpSequence(target));
        return true;
    }

    IEnumerator JumpSequence(Chess target)
    {
        try
        {
            var groundY = owner.baseY + owner.heightOffset;
            var origin = owner.transform.position;
            origin.y = groundY;
            var landPos = CalcLandPos(target, groundY);

            owner.PlayerAnim(skillCfg.Action);
            PlaySelfEffect();

            // 去程：抛物线跳到目标身前（桩协程不展开嵌套枚举器，须手动逐段推进）
            var jump = JumpTo(landPos, JumpHeight, JumpDuration);
            while (jump.MoveNext())
                yield return jump.Current;

            if (owner == null || owner.hp <= 0)
                yield break;

            // 落地：先结算一次单体技能伤害，再施加 Buff（陷阵/嘲讽）
            var buffIds = GetSkillBuffIds();
            if (buffIds.Count == 0)
                GameLog.Error($"SkillAidDamageSingleJump: 缺少 Buff 配置 BuffId={skillCfg.BuffId} 技能id={id}");
            var damage = GetSkillDamage();
            if (target != null && target.hp > 0)
            {
                if (damage > 0)
                    target.OnSkillDamaged(owner, id, damage);
                foreach (var buffId in buffIds)
                    BuffManager.AddBuff(target, owner, id, buffId, skillCfg.BuffTime);
                if (!string.IsNullOrEmpty(skillCfg.HitEffect))
                    PlaySkillEffect(target, skillCfg.HitEffect);
            }

            // 停留 stayTime 秒（未配则 BuffTime；吕蒙·白衣袭 嘲讽 3 秒但停留 5 秒），期间自身可继续普攻
            yield return new WaitForSeconds(Mathf.Max(0.1f, GetStr2("stayTime", skillCfg.BuffTime)));

            if (owner == null || owner.hp <= 0)
                yield break;

            // 回程：跳回起跳点
            owner.PlayerAnim(skillCfg.Action);
            PlaySelfEffect();
            var back = JumpTo(origin, JumpHeight, JumpDuration);
            while (back.MoveNext())
                yield return back.Current;

            if (owner == null || owner.hp <= 0)
                yield break;
            owner.FindTarget();
        }
        finally
        {
            // 死亡/异常退出也要恢复寻路锁，避免复活后永久站桩
            if (owner != null)
                owner.noMoveCount--;
            sequenceRunning = false;
        }
    }

    // 落点：目标当前位置沿「目标→自身」方向外推 LandDistance（即目标身前）；落点被挡时逐步收短，避免落进障碍
    private Vector3 CalcLandPos(Chess target, float groundY)
    {
        var dir = owner.transform.position - target.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
            dir = owner.transform.forward;
        dir = dir.normalized;

        var targetPos = target.transform.position;
        foreach (var dist in LandDists)
        {
            var pos = targetPos + dir * dist;
            pos.y = groundY;
            if (dist <= 0f || !WorldManager.Instance.CheckPositionBlocked(owner, pos))
                return pos;
        }
        var fallback = targetPos;
        fallback.y = groundY;
        return fallback;
    }
}
