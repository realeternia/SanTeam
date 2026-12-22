using System.Collections;
using System.Collections.Generic;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 裴秀·旋斧专用（ScriptName = "SkillAidDamageSpiralAxe"）：
/// 以施法者为中心掷出一把飞斧，飞斧沿漩涡状轨迹由内向外螺旋飞出（类似暗黑圣骑士天堂之拳/祝福之锤的旋出路径），
/// 飞到 Range 距离后消失；飞行期间对路径附近的敌人逐个结算一次伤害，总命中数受 TargetCount 限制（走 targetcount 配置）。
/// 路径：t∈[0,1]，半径 = Range × t，角度 = turns × 2π × t（Strength2.turns 配螺旋圈数，缺省 3 圈）；
/// 飞行时长 = Range / SummonSpeed（SummonSpeed 未配时取默认速度）。
/// 命中方圆为 Area（直接作为飞斧的命中半径），每个敌人整次技能只结算一次；命中走伤害体系统一路径
/// （逐目标伤害修正、命中特效、破盾/燃蓝/击退/驱散、苦肉与 Buff 归属均复用 SkillComDamageSingle.ResolveHit）。
/// 飞斧视觉取 HitEffect 对应 EffectConfig.MissilePath 预制体；场外战斗不创建视觉，仅结算命中逻辑。
/// </summary>
public class SkillAidDamageSpiralAxe : SkillComDamageSingle
{
    /// <summary>路径推进与命中检测步长（秒），与导弹流程一致</summary>
    private const float StepTime = 0.025f;
    /// <summary>未配 SummonSpeed 时的默认飞行速度（与冲击波导弹默认一致）</summary>
    private const float DefaultSpeed = 20f;
    /// <summary>未配 Range 时的默认最大飞行距离</summary>
    private const float DefaultRange = 65f;
    /// <summary>未配 Area 时的默认命中半径</summary>
    private const float DefaultArea = 20f;
    /// <summary>未配 turns 时的默认螺旋圈数</summary>
    private const float DefaultTurns = 3f;
    /// <summary>飞斧视觉相对单位位置的抬升高度（与 Missile 导弹表现一致）</summary>
    private const float VisualHeightOffset = 2f;
    /// <summary>路径采样求切线用的微小 t 增量</summary>
    private const float TangentDelta = 0.005f;

    // 每帧命中检测复用缓冲，避免重复分配
    private readonly List<Chess> detectBuffer = new List<Chess>();
    private readonly List<Chess> candidateBuffer = new List<Chess>();
    // 整次施放已命中的敌人 id（每个目标只伤害一次）
    private readonly HashSet<int> hitIds = new HashSet<int>();

    public SkillAidDamageSpiralAxe(int id, Chess unit) : base(id, unit)
    {
    }

    public override bool CheckAidSkill()
    {
        if (moving)
            return false;

        // 施放前需射程内存在可锁定目标（螺旋以自身为中心全向飞出，不以目标方向为准）
        var target = SelectSingleTarget(skillCfg.Range);
        if (target == null)
            return false;
        if (!CanCast(target))
            return false;

        PlayCast(target);

        var center = owner.transform.position;
        var visual = SpawnAxeVisual(center);
        owner.StartCoroutine(FlyAxe(center, visual));
        GameLog.Debug("SkillAidDamageSpiralAxe 旋斧：掷出螺旋飞斧，单次伤害 " + GetSkillDamage().ToString() + " 技能id=" + id.ToString());
        return true;
    }

    /// <summary>单飞斧螺旋外飞：t 从 0 到 1，半径与角度随时间推进；命中数达到 TargetCount 后飞斧继续飞出至射程再消失。</summary>
    private IEnumerator FlyAxe(Vector3 center, GameObject visual)
    {
        var range = skillCfg.Range > 0f ? skillCfg.Range : DefaultRange;
        var speed = skillCfg.SummonSpeed > 0f ? skillCfg.SummonSpeed : DefaultSpeed;
        var duration = Mathf.Max(0.05f, range / speed);
        var area = skillCfg.Area > 0f ? skillCfg.Area : DefaultArea;
        var targetCount = skillCfg.TargetCount > 0 ? skillCfg.TargetCount : int.MaxValue;
        var turns = Mathf.Max(0.1f, GetStr2("turns", DefaultTurns));

        hitIds.Clear();
        var elapsed = 0f;
        try
        {
            while (elapsed < duration)
            {
                if (owner == null || owner.hp <= 0)
                    yield break;

                var t = Mathf.Clamp01(elapsed / duration);
                var offset = EvaluateOffset(t, range, turns);
                var pos = center + offset;
                UpdateAxeVisual(visual, pos, t, range, turns);
                DetectHits(pos, area, targetCount);

                elapsed += StepTime;
                yield return new WaitForSeconds(StepTime);
            }
        }
        finally
        {
            if (visual != null)
                UnityEngine.Object.Destroy(visual);
        }
    }

    /// <summary>漩涡路径相对施法者中心的水平偏移：半径线性外扩，角度随 t 旋转 turns 圈。</summary>
    private static Vector3 EvaluateOffset(float t, float range, float turns)
    {
        var radius = range * t;
        var angle = t * turns * 2f * Mathf.PI;
        return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
    }

    /// <summary>推进飞斧视觉位置与朝向（无视觉/场外战斗时跳过）。</summary>
    private static void UpdateAxeVisual(GameObject visual, Vector3 pos, float t, float range, float turns)
    {
        if (visual == null)
            return;
        var nextT = Mathf.Min(1f, t + TangentDelta);
        var tangent = EvaluateOffset(nextT, range, turns) - EvaluateOffset(t, range, turns);
        tangent.y = 0f;
        if (tangent.sqrMagnitude > 0.0001f)
            visual.transform.rotation = Quaternion.LookRotation(tangent.normalized);
        visual.transform.position = pos + Vector3.up * VisualHeightOffset;
    }

    /// <summary>飞斧当前位置的命中检测：同一敌人整次施放只结算一次，总命中数不超过 TargetCount。</summary>
    private void DetectHits(Vector3 pos, float detectRadius, int targetCount)
    {
        if (hitIds.Count >= targetCount)
            return;
        var world = WorldManager.Instance;
        if (world == null)
            return;
        TargetSelector.GetHostileInRange(owner, pos, detectRadius, detectBuffer);
        if (detectBuffer.Count == 0)
            return;

        candidateBuffer.Clear();
        foreach (var unit in detectBuffer)
        {
            if (unit == null || unit.hp <= 0 || hitIds.Contains(unit.id))
                continue;
            candidateBuffer.Add(unit);
        }
        if (candidateBuffer.Count == 0)
            return;

        var remaining = targetCount - hitIds.Count;
        if (candidateBuffer.Count > remaining)
            world.RandomSelect(candidateBuffer, remaining);
        foreach (var unit in candidateBuffer)
        {
            if (unit == null || unit.hp <= 0)
                continue;
            hitIds.Add(unit.id);
            ResolveHit(unit);
        }
    }

    /// <summary>创建飞斧的导弹视觉并挂到战场容器（场外战斗不创建视觉，返回 null 仅走逻辑）。</summary>
    private GameObject SpawnAxeVisual(Vector3 start)
    {
        var world = WorldManager.Instance;
        if (owner == null || world == null || !world.IsPresentationVisible(owner.side))
            return null;

        var effectName = skillCfg.HitEffect;
        var prefab = Resources.Load<GameObject>(ResolveAxeMissilePath(effectName));
        if (prefab == null)
            prefab = Resources.Load<GameObject>("Prefabs/Effect/" + effectName);
        if (prefab == null)
        {
            GameLog.Warn("SkillAidDamageSpiralAxe: 飞斧视觉资源不存在: " + effectName);
            return null;
        }

        var go = UnityEngine.Object.Instantiate(prefab, start + Vector3.up * VisualHeightOffset, prefab.transform.rotation, world.Units.transform);
        var cfg = EffectConfig.GetConfigByName(effectName);
        EffectManager.ApplyTint(go, cfg, effectTint);
        var scale = cfg != null && cfg.MissileScale > 0f
            ? cfg.MissileScale
            : (skillCfg.Area > 0f ? skillCfg.Area : DefaultArea) * prefab.transform.localScale.x;
        ApplyVisualScale(go, scale);
        return go;
    }

    /// <summary>按 EffectConfig 解析导弹预制体路径（与 Missile.ResolveMissilePath 同口径）。</summary>
    private static string ResolveAxeMissilePath(string effectName)
    {
        if (!string.IsNullOrEmpty(effectName))
        {
            var cfg = EffectConfig.GetConfigByName(effectName);
            if (cfg != null)
            {
                if (!string.IsNullOrEmpty(cfg.MissilePath))
                    return "Prefabs/" + cfg.MissilePath;
                if (!string.IsNullOrEmpty(cfg.EffPath))
                    return "Prefabs/" + cfg.EffPath;
            }
        }
        if (string.IsNullOrEmpty(effectName))
            return "Prefabs/Missile/";
        GameLog.Warn("SkillAidDamageSpiralAxe: EffectConfig 未配置导弹[" + effectName + "]，回退 Prefabs/Missile 目录");
        return "Prefabs/Missile/" + effectName;
    }

    /// <summary>按世界缩放设置飞斧视觉大小（粒子统一改 Hierarchy，避免父级非等比缩放拉伸）。</summary>
    private static void ApplyVisualScale(GameObject visual, float worldScale)
    {
        foreach (var ps in visual.GetComponentsInChildren<ParticleSystem>(true))
            ps.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var parentScale = visual.transform.parent != null ? visual.transform.parent.lossyScale.x : 1f;
        var localScale = parentScale != 0f ? worldScale / parentScale : worldScale;
        visual.transform.localScale = new Vector3(localScale, localScale, localScale);
    }
}
