using System.Collections;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 夏侯惇·歼灭专用（ScriptName = "SkillAidDamageMissileExplode"）：
/// 向射程内目标发射一枚飞弹（飞弹与命中特效取 HitEffect 对应 EffectConfig 条目的 MissilePath / EffPath，
/// 飞行速度取 SummonSpeed），飞弹到达目标位置时：
/// 主目标承受完整技能伤害（/damagestrength），随后在命中点爆炸——播放 AreaEffect，
/// 对 Area 内排除主目标后的最多 TargetCount 名敌人各造成一半技能伤害（ExplosionDamageRate）。
/// 目标在飞行途中阵亡时，飞弹仍飞向最后记录的位置并触发爆炸（不会因目标死亡吞掉范围伤害）；
/// 施法者在飞行途中死亡则飞弹直接消失不爆炸。
/// 伤害统一走基类 ResolveDamage（CalcDamage 修正 / 双击 / 破盾 / 燃蓝 / 击退 / 驱散 / Buff 归属），
/// 爆炸目标按 SelectOnly / SelectFirst 选取（&lt;=0 为范围内全部）。
/// </summary>
public class SkillAidDamageMissileExplode : SkillComDamageSingle
{
    /// <summary>爆炸对非主目标的伤害倍率（相对主目标的完整技能伤害）</summary>
    private const float ExplosionDamageRate = 0.5f;
    /// <summary>未配 SummonSpeed 时的默认飞行速度（与通用导弹一致）</summary>
    private const float DefaultSummonSpeed = 20f;
    /// <summary>飞行速度换算倍率（与 Missile.MoveToTarget 的 speed × 2.5 保持一致，决定飞弹视觉节奏）</summary>
    private const float SpeedScale = 2.5f;
    /// <summary>飞行推进步长（秒），与 Missile 协程保持一致</summary>
    private const float StepTime = 0.025f;
    /// <summary>飞弹视觉相对单位位置的抬升高度（与 Missile 导弹表现一致）</summary>
    private const float VisualHeightOffset = 5f;
    /// <summary>未配 Area 时的默认爆炸半径</summary>
    private const float DefaultArea = 20f;

    public SkillAidDamageMissileExplode(int id, Chess unit) : base(id, unit)
    {
    }

    public override bool CheckAidSkill()
    {
        var target = SelectSingleTarget(skillCfg.Range);
        if (target == null)
            return false;
        if (!CheckBurst(target))
            return false;

        owner.PlayerAnim(skillCfg.Action);
        PlaySelfEffect();

        owner.StartCoroutine(FlyAndExplode(target));
        GameLog.Debug("SkillAidDamageMissileExplode 歼灭：发射飞弹，目标=" + target.heroId.ToString() + " 技能id=" + id.ToString());
        return true;
    }

    /// <summary>飞弹飞向目标（目标活着时持续追踪、死亡则飞向最后位置），到达后销毁飞弹并爆炸结算范围伤害。</summary>
    private IEnumerator FlyAndExplode(Chess target)
    {
        var startPos = owner.transform.position + Vector3.up * VisualHeightOffset;
        var aimPos = target != null ? target.transform.position + Vector3.up * VisualHeightOffset : startPos;
        var visual = SpawnMissileVisual(startPos);
        var moveSpeed = (skillCfg.SummonSpeed > 0f ? skillCfg.SummonSpeed : DefaultSummonSpeed) * SpeedScale;
        var step = moveSpeed * StepTime;
        var currentPos = startPos;
        var impactPos = owner.transform.position;

        try
        {
            while (true)
            {
                if (owner == null || owner.hp <= 0)
                    yield break;

                if (target != null && target.hp > 0)
                    aimPos = target.transform.position + Vector3.up * VisualHeightOffset;

                var toTarget = aimPos - currentPos;
                var dist = toTarget.magnitude;
                if (dist <= step)
                {
                    currentPos = aimPos;
                    break;
                }

                currentPos += toTarget / dist * step;
                if (visual != null)
                {
                    visual.transform.position = currentPos;
                    if (toTarget.sqrMagnitude > 0.0001f)
                        visual.transform.rotation = Quaternion.LookRotation(toTarget);
                }
                yield return new WaitForSeconds(StepTime);
            }

            if (owner == null || owner.hp <= 0)
                yield break;

            impactPos = target != null && target.hp > 0
                ? target.transform.position
                : aimPos - Vector3.up * VisualHeightOffset;
            ExplodeAt(impactPos, target);
        }
        finally
        {
            if (visual != null)
                UnityEngine.Object.Destroy(visual);
        } 
    }

    /// <summary>命中点结算：主目标承受完整伤害，随后爆炸播放 AreaEffect，对范围内排除主目标后的敌人逐个造成一半伤害并挂 Buff。</summary>
    private void ExplodeAt(Vector3 pos, Chess mainTarget)
    {
        var area = skillCfg.Area > 0f ? skillCfg.Area : DefaultArea;
        var baseDamage = GetSkillDamage();

        // 主目标：飞弹直接命中，完整技能伤害
        if (mainTarget != null && mainTarget.hp > 0)
        {
            ResolveDamage(mainTarget, baseDamage);
            ApplySkillBuffs(mainTarget);
        }

        if (!string.IsNullOrEmpty(skillCfg.AreaEffect))
            PlayAreaEffect(pos);

        // 爆炸范围伤害：排除主目标，每个敌人按完整伤害的一半结算
        var aoeDamage = Mathf.Max(1, Mathf.RoundToInt(baseDamage * ExplosionDamageRate));
        var units = SelectTargets(pos, area, false, skillCfg.TargetCount, mainTarget);
        foreach (var unit in units)
        {
            if (unit == null || unit.hp <= 0)
                continue;
            ResolveDamage(unit, aoeDamage);
            ApplySkillBuffs(unit);
        }
        GameLog.Debug("SkillAidDamageMissileExplode 爆炸：技能id=" + id.ToString() + " 范围=" + area.ToString() + " 命中数=" + units.Count.ToString());
    }

    /// <summary>创建飞弹视觉并挂到战场容器（场外战斗不创建视觉，返回 null 仅走逻辑）。</summary>
    private GameObject SpawnMissileVisual(Vector3 startPos)
    {
        var world = WorldManager.Instance;
        if (owner == null || world == null || !world.IsPresentationVisible(owner.side))
            return null;

        var effectName = skillCfg.HitEffect;
        if (string.IsNullOrEmpty(effectName))
            return null;

        var prefab = Resources.Load<GameObject>(ResolveMissilePath(effectName));
        if (prefab == null)
            prefab = Resources.Load<GameObject>("Prefabs/Effect/" + effectName);
        if (prefab == null)
        {
            GameLog.Warn("SkillAidDamageMissileExplode: 飞弹视觉资源不存在: " + effectName);
            return null;
        }

        var go = UnityEngine.Object.Instantiate(prefab, startPos, prefab.transform.rotation, world.Units.transform);
        var cfg = EffectConfig.GetConfigByName(effectName);
        EffectManager.ApplyTint(go, cfg, effectTint);
        var scale = cfg != null && cfg.MissileScale > 0f ? cfg.MissileScale : prefab.transform.localScale.x;
        ApplyVisualScale(go, scale);
        return go;
    }

    /// <summary>按 EffectConfig 解析导弹预制体路径（与 Missile.ResolveMissilePath 同口径）。</summary>
    private static string ResolveMissilePath(string effectName)
    {
        var cfg = EffectConfig.GetConfigByName(effectName);
        if (cfg != null)
        {
            if (!string.IsNullOrEmpty(cfg.MissilePath))
                return "Prefabs/" + cfg.MissilePath;
            if (!string.IsNullOrEmpty(cfg.EffPath))
                return "Prefabs/" + cfg.EffPath;
        }
        GameLog.Warn("SkillAidDamageMissileExplode: EffectConfig 未配置导弹[" + effectName + "]，回退 Prefabs/Missile 目录");
        return "Prefabs/Missile/" + effectName;
    }

    /// <summary>按世界缩放设置飞弹视觉大小（粒子统一改 Hierarchy，避免父级非等比缩放拉伸）。</summary>
    private static void ApplyVisualScale(GameObject visual, float worldScale)
    {
        foreach (var ps in visual.GetComponentsInChildren<ParticleSystem>(true))
            ps.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var parentScale = visual.transform.parent != null ? visual.transform.parent.lossyScale.x : 1f;
        var localScale = parentScale != 0f ? worldScale / parentScale : worldScale;
        visual.transform.localScale = new Vector3(localScale, localScale, localScale);
    }
}
