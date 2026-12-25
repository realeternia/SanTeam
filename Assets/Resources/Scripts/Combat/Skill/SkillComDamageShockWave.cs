using System.Collections;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 通用方向型范围导弹技能流程（ScriptName = "SkillComDamageShockWave"）：
/// 朝目标位置发射导弹，伤害由飞行中的导弹逐个命中路径上的敌人结算（最多 TargetCount 名）。
/// 配置了 BuffId 时额外给命中目标挂该 buff（如惊雷减速，比例取 Buff 短名对应键，如「缓」= slow），
/// 未配置 BuffId 的技能不挂 buff。
/// 配置了 Strength2 的 pushMin/pushMax 时，命中后沿"自身→目标"方向把目标随机推开 pushMin~pushMax 距离。
/// 多段冲击波：Strength2 配 hitCount（>1）与 hitInterval 时，首波立即发射，之后每 hitInterval 秒追加一波（默认 1 波，行为不变）；
/// 另可配 extraHitChance（0~1）与 extraHitCount，按概率追加额外波数（如夏侯渊·猎鹰 50% 概率多射 1 波）。
/// 多箭随机散射（太史慈·连珠）见 SkillAidDamageLineVolley；环形 8 向冲击波（董卓·暴虐）见 SkillAidDamageShockWaveRing。
/// </summary>
public class SkillComDamageShockWave : SkillComDamageSingle
{
    public SkillComDamageShockWave(int id, Chess unit) : base(id, unit)
    {
    }

    public override bool CheckAidSkill()
    {
        // 单体技能同样走 SelectOnly / SelectFirst（未配 SelectFirst 时沿用当前索敌目标）
        var target = SelectSingleTarget(skillCfg.Range);
        if (target == null)
            return false;

        if (!CheckBurst(null))
            return false;

        PlayCastAnim();
        PlaySelfEffect();

        FireWave(target);

        // 多段冲击波：hitCount>1 时按 hitInterval 秒间隔追加（默认 1 波，保持原有单体冲击波行为）；extraHitChance 概率追加额外波数
        var extraHits = RollExtraHits();
        var hitCount = Mathf.Max(1, (int)GetStr2("hitCount", 1f)) + extraHits;
        if (extraHits > 0)
            owner.Anim.PlayEnhance(AnimEnhance.Proc);
        if (hitCount > 1)
            owner.StartCoroutine(ExtraWaves(target, hitCount, Mathf.Max(0.05f, GetStr2("hitInterval", 0.3f))));

        return true;
    }

    /// <summary>向目标当前位置发射一发冲击波导弹（伤害走统一组件修正）。</summary>
    private void FireWave(Chess target)
    {
        if (target == null || target.hp <= 0)
            return;

        var targetPos = target.transform.position; // 使用目标位置而不是自身位置
        var damage = GetSkillDamage(); // 固定系数 + 比例系数×关联属性
        // 飞行时长按技能射程换算（Range / SummonSpeed），射程组件加大 Range 后冲击波能真正打满更远射程；
        // 未配射程时回退 SummonTime。
        var speed = skillCfg.SummonSpeed > 0f ? skillCfg.SummonSpeed : 20f;
        var flyTime = skillCfg.Range > 0f ? Mathf.Max(0.05f, skillCfg.Range / speed) : GetSummonTime();
        // 逐目标伤害修正：斩杀/护盾加成/残血增伤/兵种克制/最大生命追加折算成导弹倍率，与其他伤害形态共用同一套组件
        WorldManager.Instance.CreateSpellMissile(owner, targetPos, flyTime, speed, skillCfg.Area, skillCfg.Id, damage, skillCfg.HitEffect, ShockWaveDamageMulti, OnShockWaveHit, effectTint);

        GameLog.Debug("SkillComDamageShockWave id=" + id.ToString() + " damage=" + damage.ToString());
    }

    /// <summary>额外波次：每 hitInterval 秒对当前目标位置再发一波；施法者或目标死亡则停止。</summary>
    private IEnumerator ExtraWaves(Chess target, int hitCount, float interval)
    {
        for (var i = 1; i < hitCount; i++)
        {
            yield return new WaitForSeconds(interval);
            if (owner == null || owner.hp <= 0)
                yield break;
            if (target == null || target.hp <= 0)
                yield break;
            FireWave(target);
        }
    }

    // 导弹命中单个目标后的附加效果：挂减速（未配置 BuffId 的技能不挂 buff）+ 按配置击退；protected 供姜维·流光等复用同一命中处理
    protected void OnMissileHit(Chess target)
    {
        if (target == null || target.hp <= 0)
            return;

        if (!string.IsNullOrEmpty(skillCfg.BuffId))
        {
            var buffCfg = BuffConfig.GetConfigByNameS(skillCfg.BuffId);
            if (buffCfg == null)
                GameLog.Error("SkillComDamageShockWave: 未找到Buff短名：" + skillCfg.BuffId);
            else
                BuffManager.AddBuff(target, owner, id, buffCfg.Id, skillCfg.BuffTime);
        }

        PushTargetBack(target);
    }

    /// <summary>逐目标伤害倍率：把统一伤害修正（CalcDamage）折算到导弹伤害上（基础伤害<=0 时不修正）。</summary>
    protected float ShockWaveDamageMulti(Chess target)
    {
        var baseDamage = GetSkillDamage();
        return baseDamage <= 0 ? 1f : CalcDamage(target, baseDamage) / (float)baseDamage;
    }

    /// <summary>导弹命中后处理：补统一伤害路径的命中后效果（双击差额/破盾/燃蓝/驱散），再走原有的挂 Buff + 击退。</summary>
    protected void OnShockWaveHit(Chess target)
    {
        ApplyShockWaveHitEffects(target);
        OnMissileHit(target);
    }

    /// <summary>命中后的统一效果（双击差额/破盾/燃蓝/驱散）；供子类复用（如董卓·暴虐 Buff 挂自身，命中不走 OnMissileHit）。</summary>
    protected void ApplyShockWaveHitEffects(Chess target)
    {
        ApplyDoubleDamageBonus(target, CalcDamage(target));
        ApplyAntiShieldBonus(target, GetSkillDamage());
        ApplyMpBurn(target);
        ApplyDispel(target);
    }
}
