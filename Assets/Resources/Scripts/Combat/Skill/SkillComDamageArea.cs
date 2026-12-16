﻿using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 通用"范围伤害 + 可选 Buff"技能（ScriptName = "SkillComDamageArea"）：
/// 取中心点 skillCfg.Area 半径内的敌人（选人规则见 SelectOnly / SelectFirst，TargetCount&lt;=0 时范围内全部）
/// 造成技能伤害；每个目标再按 SkillConfig.BuffId 挂 Buff（英文/中文逗号或分号分隔可配多个，未配置则纯伤害），时长 BuffTime。
/// 范围特效播在中心点、命中特效播在每个受击目标身上。
/// · centerDouble = 锁定目标（首个目标）承受 centerRate 倍伤害（袁绍·名门），其余目标正常伤害。
/// · selfDash/selfJump = 先冲/跳到中心点再播特效结算（典韦·天降恶来）；selfBuff = 正面 Buff 改挂给自身（负面/控制 Buff 仍挂敌人）。
/// · allyShield = 非嘲讽正面 Buff 同时挂给自身与 Area 内其他友军（李严·护军）。
/// · BuffId 含"嘲" = 被命中的敌人必定挂嘲讽 Buff（CombatConst.TauntBuffId）并立即重算索敌，
///   实现"强制攻击指定目标（施法者）"；嘲讽与 selfBuff/allyShield 的增益分流互不影响。
///
/// 中心点由基类 SelectTarget 决定：配 TargetType:self 时以自身为中心（近战贴脸 AoE，不做射程校验，
/// 如张绣·枪出如龙 / 魏延·奇袭 / 刘晔·卸甲）；缺省以锁定目标为中心（远程需在 Range 射程内，
/// 如司马昭·篡逆 / 钟会·惊雷）。
/// 每个目标的伤害计算与落地全部走基类 CalcDamage / ApplyDamage，因此弹道(missile)、高血增伤(highHp)、
/// execute / shieldBonus / missingHp / vsJob / soldierDamage / critRateBonus 等组件自动生效；燃蓝由基类 ApplyMpBurn 统一结算。
/// </summary>
public class SkillComDamageArea : SkillComDamageSingle
{
    public SkillComDamageArea(int id, Chess unit) : base(id, unit)
    {
    }

    public override bool CheckAidSkill()
    {
        if (moving)
            return false;

        // 中心目标：self 标记时以自身为中心，否则按射程锁定目标（均由基类 SelectTarget 判定）
        var target = SelectTarget();
        if (target == null)
            return false;

        var center = GetCastCenter(target);
        var units = SelectTargets(center, skillCfg.Area, false, skillCfg.TargetCount);

        // 中心双倍：锁定目标承受 centerRate 倍伤害；若未被范围选人选中则补进来，保证主目标必中
        EnsureCenterDoubleTarget(units, target);

        // 范围内无可命中目标时不发动：避免空放消耗 MP/CD 并播放无意义特效（自身中心型远程施法尤甚）
        if (units.Count == 0)
            return false;

        if (!CanCast(target))
            return false;

        PlayCast(target);

        // 移动类组件：先冲到目标身前（dashStop）或跳到落点，再以自身落点为圆心播范围特效并结算
        // （张苞·蛇矛冲进人群旋风斩 / 典韦·天降恶来）
        if (BeginMove(CalcApproachPos(target), () =>
            {
                var landCenter = owner.transform.position;
                var hitUnits = SelectTargets(landCenter, skillCfg.Area, false, skillCfg.TargetCount);
                EnsureCenterDoubleTarget(hitUnits, target);
                PlayAreaEffect(landCenter);
                ApplyAreaDamage(target, hitUnits);
            }))
            return true;

        PlayAreaEffect(center);
        ApplyAreaDamage(target, units);
        return true;
    }

    /// <summary>
    /// 范围伤害 + Buff：嘲讽（BuffId 含"嘲"）始终挂给被命中的敌人并立即重算索敌；
    /// 其余 Buff 默认逐个挂给命中目标，selfBuff 时正面 Buff 挂自身，allyShield 时正面 Buff 挂自身与 Area 内友军；
    /// 负面/控制 Buff（如"乱"/"缓"）始终挂给被命中的敌人，不受 selfBuff/allyShield 影响。
    /// </summary>
    private void ApplyAreaDamage(Chess target, List<Chess> units)
    {
        // Buff 由 SkillConfig.BuffId 短名指定（如"缓"=减速、"嘲"=嘲讽），支持多个（如"甲,嘲"）
        var buffIds = GetSkillBuffIds();
        var baseDamage = GetSkillDamage();
        var toSelf = BuffsToSelf;
        // 正面 Buff 是否改挂自身/友军（selfBuff / allyShield），此时不再挂给敌方命中目标
        var support = toSelf || BuffsToAllies;
        // 同时有 selfBuff 与 allyShield 时按 allyShield 处理（自身 + 周围友军），不能只给自己
        var selfOnly = toSelf && !BuffsToAllies;
        var taunt = buffIds.Contains(CombatConst.TauntBuffId);
        foreach (var u in units)
        {
            // 主目标双倍由伤害基类统一处理（centerDouble / centerRate）
            var dmg = ResolveDamage(u, ApplyCenterDouble(baseDamage, u == target));
            // 导弹型：Buff 归属已延后到飞弹命中回调，施法瞬间不再挂
            if (IsMissileDeferred(dmg))
                continue;

            // 嘲讽：无论 Buff 是否改挂自身/友军，都挂给被命中的敌人（挂载后由 BuffManager 立即重算索敌）
            if (taunt && u != null && u.hp > 0)
                ApplyBuffToUnit(u, CombatConst.TauntBuffId);
            if (support)
            {
                // 负面/控制 Buff：selfBuff/allyShield 只改正面 Buff 归属，负面仍挂给被命中的敌人
                if (u != null && u.hp > 0)
                {
                    foreach (var buffId in buffIds)
                    {
                        if (buffId == CombatConst.TauntBuffId || IsPositiveBuff(buffId))
                            continue;
                        ApplyBuffToUnit(u, buffId);
                    }
                }
                continue;
            }
            foreach (var buffId in buffIds)
            {
                if (buffId == CombatConst.TauntBuffId)
                    continue;
                ApplyBuffToUnit(u, buffId);
            }
        }

        if (support)
            ApplySupportBuffs(buffIds, selfOnly);
    }

    /// <summary>非嘲讽正面 Buff 的分流：selfOnly=true 只挂自身；否则挂自身与 Area 内其他友军（allyShield）。</summary>
    private void ApplySupportBuffs(List<int> buffIds, bool selfOnly)
    {
        var allies = selfOnly
            ? null
            : SelectTargetsWithRules(owner.transform.position, skillCfg.Area, true, 0, "ally", "", owner);

        foreach (var buffId in buffIds)
        {
            if (buffId == CombatConst.TauntBuffId || !IsPositiveBuff(buffId))
                continue;
            ApplyBuffToUnit(owner, buffId);
            if (allies == null)
                continue;
            foreach (var ally in allies)
            {
                if (ally == null || ally.hp <= 0)
                    continue;
                ApplyBuffToUnit(ally, buffId);
            }
        }
    }
}
