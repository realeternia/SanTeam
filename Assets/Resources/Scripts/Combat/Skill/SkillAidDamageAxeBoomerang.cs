using System.Collections;
using System.Collections.Generic;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 许褚·虎啸专用（ScriptName = "SkillAidDamageAxeBoomerang"）：
/// 向目标方向掷出两把飞斧（左右各一把），飞斧沿左右对称的弧形轨迹飞出（路径参考 Dota 兽王·野性之斧），
/// 到达最大射程后回旋收回施法者处；去程与回程各自独立结算命中：
/// 每把飞斧每程最多命中 TargetCount 名敌人，同一程内同一敌人只结算一次（单个敌人单把飞斧最多命中两次：去程一次 + 回程一次）。
/// 命中沿用冲击波统一后处理（双击差额/破盾/燃蓝/驱散 + BuffId + 击退），逐目标伤害倍率取 ShockWaveDamageMulti。
/// 路径：u∈[0,1]，前向距离 = Range × sin(πu)，横向偏移 = ±spread × sin(2πu)
/// （Strength2.spread 为最大半展开，缺省 Range × 0.2；两斧最大间距 = 2 × spread）；
/// u=0.5 为最远折返点；去程耗时 = Range / SummonSpeed，回程速度为去程的 150%（Range 未配时回退 SummonTime 与默认值）。
/// 飞斧视觉取 HitEffect 对应 EffectConfig.MissilePath 预制体；场外战斗不创建视觉，仅结算命中逻辑。
/// </summary>
public class SkillAidDamageAxeBoomerang : SkillComDamageShockWave
{
    /// <summary>飞斧数量（左右各一把，横向偏移方向取 ±1）</summary>
    private const int AxeCount = 2;
    /// <summary>路径推进与命中检测步长（秒），与导弹流程一致</summary>
    private const float StepTime = 0.025f;
    /// <summary>未配 SummonSpeed 时的默认飞行速度（与基类冲击波一致）</summary>
    private const float DefaultSpeed = 20f;
    /// <summary>未配 Range 时的默认最大飞行距离</summary>
    private const float DefaultRange = 60f;
    /// <summary>未配 Area 时的默认命中半径</summary>
    private const float DefaultArea = 15f;
    /// <summary>命中半径相对 Area 的放大倍率（与 Missile.MoveToDirection 的 detectArea 口径一致）</summary>
    private const float DetectAreaScale = 1.5f;
    /// <summary>横向最大半展开相对 Range 的默认比例（两斧最大间距为 2 × 该值 × Range）</summary>
    private const float DefaultSpreadRate = 0.2f;
    /// <summary>未配 Range / SummonSpeed / SummonTime 时的默认去程耗时（秒）</summary>
    private const float DefaultSingleTrip = 1.5f;
    /// <summary>回程速度相对去程的倍率（回程飞回速度 = 去程 × 150%）</summary>
    private const float ReturnSpeedRate = 1.5f;
    /// <summary>飞斧视觉相对单位位置的抬升高度（与 Missile 导弹表现一致）</summary>
    private const float VisualHeightOffset = 2f;
    /// <summary>路径采样求切线用的微小 u 增量</summary>
    private const float TangentDelta = 0.005f;

    /// <summary>单把飞斧的运行状态</summary>
    private class AxeState
    {
        /// <summary>横向偏移方向（-1 左 / +1 右）</summary>
        public int sideSign;
        /// <summary>飞斧视觉实例（场外战斗为 null）</summary>
        public GameObject visual;
        /// <summary>当前这一程已命中的敌人 id（去程/回程各自重置）</summary>
        public readonly HashSet<int> hitIds = new HashSet<int>();
        /// <summary>是否已切换到回程</summary>
        public bool returnPass;
    }

    // 每帧命中检测复用缓冲，避免重复分配
    private readonly List<Chess> detectBuffer = new List<Chess>();
    private readonly List<Chess> candidateBuffer = new List<Chess>();

    public SkillAidDamageAxeBoomerang(int id, Chess unit) : base(id, unit)
    {
    }

    public override bool CheckAidSkill()
    {
        var target = SelectSingleTarget(skillCfg.Range);
        if (target == null)
            return false;
        if (!CheckBurst(null))
            return false;

        owner.PlayerAnim(skillCfg.Action);
        PlaySelfEffect();

        var start = owner.transform.position;
        var forward = target.transform.position - start;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
            forward = owner.transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;
        forward.Normalize();
        var right = Quaternion.Euler(0f, 90f, 0f) * forward;

        var axes = new AxeState[AxeCount];
        for (var i = 0; i < AxeCount; i++)
        {
            axes[i] = new AxeState
            {
                sideSign = i == 0 ? -1 : 1,
                visual = SpawnAxeVisual(start)
            };
        }

        owner.StartCoroutine(FlyAxes(axes, forward, right));
        GameLog.Debug("SkillAidDamageAxeBoomerang 虎啸：掷出 " + AxeCount.ToString() + " 把飞斧，单次伤害 " + GetSkillDamage().ToString() + " 技能id=" + id.ToString());
        return true;
    }

    /// <summary>双斧飞出并回旋收回：去程 u 从 0 到 0.5，回程 u 从 0.5 到 1（回程速度 ×150%，回程重置每把斧的已命中列表）。</summary>
    private IEnumerator FlyAxes(AxeState[] axes, Vector3 forward, Vector3 right)
    {
        var skillDamage = GetSkillDamage();
        var range = skillCfg.Range > 0f ? skillCfg.Range : DefaultRange;
        var speed = skillCfg.SummonSpeed > 0f ? skillCfg.SummonSpeed : DefaultSpeed;
        var outboundTime = skillCfg.Range > 0f
            ? Mathf.Max(0.05f, range / speed)
            : (skillCfg.SummonTime > 0f ? skillCfg.SummonTime / (1f + 1f / ReturnSpeedRate) : DefaultSingleTrip);
        var returnTime = outboundTime / ReturnSpeedRate;
        var totalTime = outboundTime + returnTime;
        var spread = GetStr2("spread", range * DefaultSpreadRate);
        var area = skillCfg.Area > 0f ? skillCfg.Area : DefaultArea;
        var detectRadius = Mathf.Max(0.1f, area * DetectAreaScale);
        var targetCount = skillCfg.TargetCount > 0 ? skillCfg.TargetCount : int.MaxValue;

        var elapsed = 0f;
        try
        {
            while (elapsed < totalTime)
            {
                if (owner == null || owner.hp <= 0)
                    yield break;

                var returnPass = elapsed >= outboundTime;
                float u;
                if (returnPass)
                    u = 0.5f + 0.5f * Mathf.Clamp01((elapsed - outboundTime) / returnTime);
                else
                    u = 0.5f * Mathf.Clamp01(elapsed / outboundTime);
                for (var i = 0; i < axes.Length; i++)
                {
                    var axe = axes[i];
                    if (returnPass && !axe.returnPass)
                    {
                        axe.returnPass = true;
                        axe.hitIds.Clear();
                    }

                    var offset = EvaluateOffset(u, forward, right, range, spread, axe.sideSign);
                    var pos = owner.transform.position + offset;
                    UpdateAxeVisual(axe, pos, forward, right, u, range, spread);
                    DetectHits(axe, pos, detectRadius, targetCount, skillDamage);
                }

                elapsed += StepTime;
                yield return new WaitForSeconds(StepTime);
            }
        }
        finally
        {
            for (var i = 0; i < axes.Length; i++)
            {
                if (axes[i] != null && axes[i].visual != null)
                    UnityEngine.Object.Destroy(axes[i].visual);
            }
        }
    }

    /// <summary>
    /// 路径相对施法者的水平偏移：前向 R×sin(πu)，横向 ±spread×sin(2πu)。
    /// 去程在各自一侧展开，最远点汇合后回程换到另一侧收回（两斧互换左右），与兽王野性之斧的回旋路径一致。
    /// </summary>
    private static Vector3 EvaluateOffset(float u, Vector3 forward, Vector3 right, float range, float spread, int sideSign)
    {
        var forwardDist = range * Mathf.Sin(Mathf.PI * u);
        var sideDist = sideSign * spread * Mathf.Sin(2f * Mathf.PI * u);
        return forward * forwardDist + right * sideDist;
    }

    /// <summary>推进飞斧视觉位置与朝向（无视觉/场外战斗时跳过）。</summary>
    private static void UpdateAxeVisual(AxeState axe, Vector3 pos, Vector3 forward, Vector3 right, float u, float range, float spread)
    {
        if (axe.visual == null)
            return;
        var nextU = Mathf.Min(1f, u + TangentDelta);
        var tangent = EvaluateOffset(nextU, forward, right, range, spread, axe.sideSign)
                      - EvaluateOffset(u, forward, right, range, spread, axe.sideSign);
        tangent.y = 0f;
        if (tangent.sqrMagnitude > 0.0001f)
            axe.visual.transform.rotation = Quaternion.LookRotation(tangent.normalized);
        axe.visual.transform.position = pos + Vector3.up * VisualHeightOffset;
    }

    /// <summary>单个飞斧当前位置的单程命中检测：同一程内每个敌人最多一次，最多命中 TargetCount 名。</summary>
    private void DetectHits(AxeState axe, Vector3 pos, float detectRadius, int targetCount, int baseDamage)
    {
        if (axe.hitIds.Count >= targetCount)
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
            if (unit == null || unit.hp <= 0 || axe.hitIds.Contains(unit.id))
                continue;
            candidateBuffer.Add(unit);
        }
        if (candidateBuffer.Count == 0)
            return;

        var remaining = targetCount - axe.hitIds.Count;
        if (candidateBuffer.Count > remaining)
            world.RandomSelect(candidateBuffer, remaining);
        foreach (var unit in candidateBuffer)
        {
            if (unit == null || unit.hp <= 0)
                continue;
            axe.hitIds.Add(unit.id);
            ResolveAxeHit(unit, baseDamage);
        }
    }

    /// <summary>命中结算：与 Missile.OnCrash 同口径（逐目标倍率 → 统一伤害 → 命中特效 → 冲击波命中后处理）。</summary>
    private void ResolveAxeHit(Chess target, int baseDamage)
    {
        if (target == null || target.hp <= 0)
            return;
        if (baseDamage > 0)
        {
            var damage = Mathf.Max(1, Mathf.RoundToInt(baseDamage * ShockWaveDamageMulti(target)));
            target.OnSkillDamaged(owner, id, damage);
        }
        if (!string.IsNullOrEmpty(skillCfg.HitEffect))
            PlaySkillEffect(target, skillCfg.HitEffect);
        if (target != null && target.hp > 0)
            OnShockWaveHit(target);
    }

    /// <summary>创建单把飞斧的导弹视觉并挂到战场容器（场外战斗不创建视觉，返回 null 仅走逻辑）。</summary>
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
            GameLog.Warn("SkillAidDamageAxeBoomerang: 飞斧视觉资源不存在: " + effectName);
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
        GameLog.Warn("SkillAidDamageAxeBoomerang: EffectConfig 未配置导弹[" + effectName + "]，回退 Prefabs/Missile 目录");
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
