using System.Collections;
using System.Collections.Generic;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 通用"跳跃治疗链"技能（ScriptName = "SkillComHealJumpChain"）：医疗波式的连续跳跃治疗。
///
/// 首跳按 SelectOnly / SelectFirst 在 Area 内选（典型 ally;hero;notFullHp + lowestHp），
/// 随后每跳寻找最近的、尚未治疗过的友方英雄，共 TargetCount 跳；
/// 每跳按 GetSkillHeal() 治疗，治疗量按 Strength2[jumpDecay]（默认 0.85）逐跳递减（张宝·妖疗）。
/// 每跳发射治疗飞弹（HitEffect 配 MissilePath），飞到目标才结算治疗/命中特效/范围特效，再进入下一跳。
/// 伤害弹射见 SkillComDamageJumpChain。
/// </summary>
public class SkillComHealJumpChain : SkillComHealSingle
{
    /// <summary>治疗跳间隔(秒)</summary>
    private const float HealInterval = 0.2f;
    /// <summary>等待治疗飞弹命中的超时(秒)</summary>
    private const float JumpMissileTimeout = 5f;

    public SkillComHealJumpChain(int id, Chess unit) : base(id, unit)
    {
    }

    /// <summary>每跳相对上一跳的衰减系数：模板默认 0.85，组件可覆盖（无衰减=1 / 衰减中=0.7 / 衰减大=0.5）</summary>
    private float GetJumpDecay()
    {
        return Mathf.Clamp(GetStr2(CombatConst.JumpChainDecayKey, CombatConst.JumpChainDecay), 0f, 1f);
    }

    public override bool CheckAidSkill()
    {
        // 首跳目标：按 SelectOnly / SelectFirst 选出（典型 ally;hero;notFullHp + lowestHp）
        var picked = SelectTargets(owner.transform.position, skillCfg.Area, true, 1);
        var first = picked.Count > 0 ? picked[0] : null;
        if (first == null)
            return false;

        if (!CheckBurst(null))
            return false;

        owner.PlayerAnim(skillCfg.Action);
        PlaySelfEffect();
        owner.StartCoroutine(HealTicks(first, GetJumpDecay()));
        return true;
    }

    private IEnumerator HealTicks(Chess first, float decay)
    {
        var healedList = new List<Chess>();
        var current = first;
        var currentHeal = GetSkillHeal();
        var jumps = Mathf.Max(1, skillCfg.TargetCount);
        var fromPos = owner != null ? owner.transform.position : Vector3.zero;

        for (var i = 0; i < jumps && current != null; i++)
        {
            if (owner == null || owner.hp <= 0)
                yield break;

            // 发射治疗飞弹：从施法者/上一个目标飞向当前目标，飞到才结算治疗与特效
            var hit = false;
            Chess hitTarget = null;
            var jumpIndex = i;
            var heal = currentHeal;
            var target = current;
            WorldManager.Instance.CreateHealMissile(owner, target, fromPos, id, heal, skillCfg.HitEffect, 0f, effectTint, t =>
            {
                HealUnit(t, heal, false);
                PlayAreaEffect(t.transform.position);
                GameLog.Debug($"妖疗 技能id={id} 等级={Level} 第{jumpIndex + 1}跳 治疗={heal} 目标={t.heroId}");
                hit = true;
                hitTarget = t;
            });

            // 等待飞弹命中（施法者/目标阵亡或超时则中止后续跳）
            var waited = 0f;
            while (!hit && waited < JumpMissileTimeout)
            {
                if (owner == null || owner.hp <= 0 || target == null || target.hp <= 0)
                    yield break;
                waited += Time.deltaTime;
                yield return null;
            }
            if (!hit)
                yield break;

            healedList.Add(hitTarget);
            fromPos = hitTarget.transform.position;

            // 下一跳：按 SelectOnly / SelectFirst 在 Area 内选（典型 ally;hero;notFullHp + lowestHp），跳过已治疗过的
            current = FindNextTarget(hitTarget.transform.position, healedList);
            currentHeal = Mathf.RoundToInt(currentHeal * decay);

            yield return new WaitForSeconds(HealInterval);
        }
    }

    // 在 from 周围 Area 内按选人规则找下一个友方目标（跳过已结算过的单位）
    private Chess FindNextTarget(Vector3 from, List<Chess> skipList)
    {
        var picked = SelectTargets(from, skillCfg.Area, true, 1, null, x => !skipList.Contains(x));
        return picked.Count > 0 ? picked[0] : null;
    }
}
