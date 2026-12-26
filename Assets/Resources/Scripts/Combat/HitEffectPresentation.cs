using System.Collections.Generic;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 命中特效纯表现组件：挂在非导弹命中特效根节点上（正式战斗由 Skill.PlaySkillEffect 调用 Apply，EffectTest 对比预览直接使用），
/// 支持放大、冲击波、分裂、双生、旋转、震动、闪光等强化模式，不参与任何战斗结算。
/// 导弹技能的强化表现由 MissilePresentation 处理，二者互不影响。
/// </summary>
public class HitEffectPresentation : MonoBehaviour
{
    // ---- 技能配置键（SkillConfig.Strength2 / TargetType） ----
    /// <summary>命中特效缩放倍率键（Strength2）：1.5=放大50%，未配=1</summary>
    private const string ScaleRateKey = "hitScaleRate";
    /// <summary>冲击波标记（TargetType）：命中点扩散冲击波环</summary>
    private const string ShockwaveFlag = "hitShockwave";
    /// <summary>分裂标记（TargetType）：分裂出 4 个缩小拷贝向 4 个方向飞散</summary>
    private const string SplitFlag = "hitSplit";
    /// <summary>双生标记（TargetType）：左右各一个缩小版同时爆开</summary>
    private const string TwinFlag = "hitTwin";
    /// <summary>垂直双生标记（TargetType）：上方复制一个 75% 缩小版，上下同时爆开</summary>
    private const string VerticalTwinFlag = "hitVerticalTwin";
    /// <summary>旋转标记（TargetType）：命中特效绕竖直轴高速旋转</summary>
    private const string SpinFlag = "hitSpin";
    /// <summary>震动标记（TargetType）：垂直方向快速上下位移并衰减</summary>
    private const string ShakeFlag = "hitShake";
    /// <summary>闪光标记（TargetType）：命中瞬间双层高亮闪光</summary>
    private const string FlashFlag = "hitFlash";

    // ---- 双生参数 ----
    /// <summary>双生左右偏移间距相对命中特效世界缩放的比例</summary>
    private const float MultiOffsetRate = 0.85f;
    /// <summary>双生副本相对原模型的缩放</summary>
    private const float MultiSideScale = 0.85f;

    // ---- 垂直双生参数 ----
    /// <summary>垂直双生上方副本相对命中特效世界缩放的向上偏移比例</summary>
    private const float VerticalTwinOffsetRate = 0.85f;
    /// <summary>垂直双生上方副本相对原模型的缩放（75%）</summary>
    private const float VerticalTwinUpperScale = 0.75f;

    // ---- 旋转参数 ----
    /// <summary>命中特效绕竖直轴旋转角速度（度/秒）</summary>
    private const float SpinSpeedDegrees = 540f;

    // ---- 分裂参数 ----
    /// <summary>分裂拷贝数量（4 个方向）</summary>
    private const int SplitCount = 4;
    /// <summary>分裂拷贝相对原模型的缩放（缩小 30%）</summary>
    private const float SplitScale = 0.7f;
    /// <summary>分裂拷贝飞行距离相对命中特效世界缩放的比例</summary>
    private const float SplitDistanceRate = 1f;
    /// <summary>分裂拷贝初始离位比例（避免与本体完全重叠，保证一眼可见）</summary>
    private const float SplitStartOffsetRatio = 0.12f;
    /// <summary>分裂拷贝飞散并缩小消失的时长（秒）</summary>
    private const float SplitDuration = 0.6f;

    // ---- 震动参数 ----
    /// <summary>垂直震动幅度相对命中特效世界缩放的比例</summary>
    private const float ShakeDistanceRate = 0.35f;
    /// <summary>垂直震动持续时间（秒）</summary>
    private const float ShakeDuration = 0.3f;
    /// <summary>垂直震动振荡次数（半个正弦波为一次上下）</summary>
    private const float ShakeCycles = 1.5f;

    // ---- 材质与程序贴图参数 ----
    /// <summary>基础粒子加色材质（与 MissilePresentation 相同，复用自光环材质）</summary>
    private const string BaseMaterialPath = "Materials/SelfRing_AB";

    // ---- 冲击波参数 ----
    /// <summary>冲击波环存活时间（秒）</summary>
    private const float ShockwaveLifetime = 0.38f;
    /// <summary>冲击波环初始大小相对命中特效世界缩放的比例</summary>
    private const float ShockwaveStartSizeRate = 0.9f;
    /// <summary>冲击波环生命周期结束时的大小倍率</summary>
    private const float ShockwaveEndScale = 2.2f;
    /// <summary>冲击波环透明度</summary>
    private const float ShockwaveAlpha = 0.85f;

    // ---- 闪光参数 ----
    /// <summary>外层光晕存活时间（秒）</summary>
    private const float FlashHaloLifetime = 0.24f;
    /// <summary>外层光晕最大尺寸相对命中特效世界缩放的比例</summary>
    private const float FlashHaloSizeRate = 2.8f;
    /// <summary>内核强光存活时间（秒）</summary>
    private const float FlashCoreLifetime = 0.14f;
    /// <summary>内核强光最大尺寸相对命中特效世界缩放的比例</summary>
    private const float FlashCoreSizeRate = 1.4f;
    /// <summary>闪光与英雄主题色混合比例（越大越偏主题色，越小越接近纯白高亮）</summary>
    private const float FlashTintBlend = 0.35f;

    // 闪光贴图与材质全局复用一次
    private static Material flashMaterial;
    private static Texture2D flashTexture;

    /// <summary>命中特效模型状态（原模型 + 双生克隆），统一驱动旋转与垂直震动</summary>
    private class ModelState
    {
        public Transform transform;
        public Vector3 baseLocalPosition;
        public Quaternion baseLocalRotation;
        public Vector3 baseLocalScale;
    }

    /// <summary>分裂拷贝状态：从命中点沿固定方向飞出并逐渐缩小消失</summary>
    private class SplitState
    {
        public Transform transform;
        public GameObject go;
        public Vector3 direction;
        public Vector3 baseLocalPosition;
        public Vector3 baseLocalScale;
    }

    private Transform visualRoot;
    private readonly List<ModelState> models = new List<ModelState>();
    private readonly List<SplitState> splits = new List<SplitState>();
    private bool spinEnabled;
    private bool shakeEnabled;
    private float elapsed;
    /// <summary>分裂拷贝飞行距离（根节点本地单位，SetupSplit 时按命中特效世界缩放换算）</summary>
    private float splitDistanceLocal;
    /// <summary>垂直震动幅度（根节点本地单位，SetupShake 时按命中特效世界缩放换算）</summary>
    private float shakeDistanceLocal;

    /// <summary>
    /// 正式战斗入口：按技能配置套用命中特效强化（非导弹命中特效专用）。
    /// 缩放优先应用，随后挂载 HitEffectPresentation 并按 TargetType 标记逐个启用强化。
    /// </summary>
    public static void Apply(GameObject effect, SkillConfig cfg, Color heroTint)
    {
        if (effect == null || cfg == null)
            return;

        float scaleRate = ConfigManager.GetSlotValue(cfg.Strength2, ScaleRateKey, 1f);
        if (scaleRate <= 0f)
            scaleRate = 1f;
        if (Mathf.Abs(scaleRate - 1f) > 0.001f)
            effect.transform.localScale *= scaleRate;

        float worldScale = effect.transform.lossyScale.x;
        if (worldScale <= 0f)
            worldScale = 1f;

        bool shockwave = HasTargetTypeFlag(cfg.TargetType, ShockwaveFlag);
        bool split = HasTargetTypeFlag(cfg.TargetType, SplitFlag);
        bool twin = HasTargetTypeFlag(cfg.TargetType, TwinFlag);
        bool verticalTwin = HasTargetTypeFlag(cfg.TargetType, VerticalTwinFlag);
        bool spin = HasTargetTypeFlag(cfg.TargetType, SpinFlag);
        bool shake = HasTargetTypeFlag(cfg.TargetType, ShakeFlag);
        bool flash = HasTargetTypeFlag(cfg.TargetType, FlashFlag);
        if (!shockwave && !split && !twin && !verticalTwin && !spin && !shake && !flash)
            return;

        var presentation = effect.AddComponent<HitEffectPresentation>();
        if (verticalTwin)
            presentation.SetupVerticalTwin(effect, worldScale);
        else if (twin)
            presentation.SetupMultiModels(effect, worldScale, 2);
        if (spin)
            presentation.SetupSpin(effect);
        if (shake)
            presentation.SetupShake(effect, worldScale);
        if (split)
            presentation.SetupSplit(effect, worldScale);
        if (shockwave)
            presentation.SetupShockwave(effect, worldScale, heroTint);
        if (flash)
            presentation.SetupFlash(effect, worldScale, heroTint);
    }

    /// <summary>判断 TargetType 标记串是否包含指定标记（与 Skill.HasSkillFlag 同口径）</summary>
    private static bool HasTargetTypeFlag(string targetType, string flag)
    {
        if (string.IsNullOrEmpty(targetType) || string.IsNullOrEmpty(flag))
            return false;
        foreach (var seg in targetType.Split(new[] { ',', '，', ';', '；', '|' }, System.StringSplitOptions.RemoveEmptyEntries))
        {
            if (seg.Trim() == flag)
                return true;
        }
        return false;
    }

    /// <summary>取带透明度的主题色：未配置英雄色时用白色</summary>
    private static Color ColorWithAlpha(Color tint, float alpha)
    {
        if (tint.a > 0f)
            return new Color(tint.r, tint.g, tint.b, alpha);
        return new Color(1f, 1f, 1f, alpha);
    }

    /// <summary>
    /// 建立统一视觉根：把特效原有子节点（粒子等）收拢到一个中间节点下，
    /// 便于整体复制/旋转/震动/缩放而不影响根节点挂载偏移与缩放。
    /// </summary>
    private Transform EnsureVisualRoot(GameObject visual)
    {
        if (visualRoot != null)
            return visualRoot;
        if (visual == null)
        {
            GameLog.Warn("HitEffectPresentation 缺少命中特效视觉对象，跳过表现创建");
            return null;
        }
        var wrap = new GameObject("HitVisualRoot");
        wrap.transform.SetParent(transform, false);
        wrap.transform.localPosition = Vector3.zero;
        wrap.transform.localRotation = Quaternion.identity;
        wrap.transform.localScale = Vector3.one;
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i);
            if (child == wrap.transform)
                continue;
            child.SetParent(wrap.transform, true);
        }
        visualRoot = wrap.transform;
        models.Clear();
        RegisterModel(visualRoot);
        return visualRoot;
    }

    /// <summary>登记模型基准位姿，供旋转/多生/震动使用</summary>
    private void RegisterModel(Transform t)
    {
        models.Add(new ModelState
        {
            transform = t,
            baseLocalPosition = t.localPosition,
            baseLocalRotation = t.localRotation,
            baseLocalScale = t.localScale,
        });
    }

    /// <summary>克隆一个模型并挂到根节点下（双生/分裂用）</summary>
    private Transform CloneModel(GameObject src, Vector3 localPos, Quaternion localRot, Vector3 localScale)
    {
        var clone = Instantiate(src, transform);
        clone.transform.localPosition = localPos;
        clone.transform.localRotation = localRot;
        clone.transform.localScale = localScale;
        foreach (var ps in clone.GetComponentsInChildren<ParticleSystem>(true))
            ps.Play();
        return clone.transform;
    }

    /// <summary>
    /// 生成双生模型：左右各一个缩小版（共 2 个），沿根节点本地 X 轴对称偏移，不改变命中判定。
    /// </summary>
    public void SetupMultiModels(GameObject visual, float worldScale, int count)
    {
        var root = EnsureVisualRoot(visual);
        if (root == null)
            return;
        float rootScale = transform.lossyScale.x;
        if (rootScale <= 0f)
            rootScale = 1f;
        float offsetLocal = worldScale * MultiOffsetRate / rootScale;

        Vector3 basePos = root.localPosition;
        Quaternion baseRot = root.localRotation;
        Vector3 baseScale = root.localScale;
        models.Clear();

        Vector3 sideScale = baseScale * MultiSideScale;
        Vector3 leftPos = basePos + new Vector3(-offsetLocal, 0f, 0f);
        Vector3 rightPos = basePos + new Vector3(offsetLocal, 0f, 0f);
        root.localPosition = leftPos;
        root.localScale = sideScale;
        var right = CloneModel(root.gameObject, rightPos, baseRot, sideScale);
        RegisterModel(root);
        RegisterModel(right);
    }

    /// <summary>
    /// 生成垂直双生模型：原模型在命中点保持原大小，上方沿根节点本地 Y 轴复制一个缩小到 75% 的副本，
    /// 上下同时爆开，不改变命中判定。
    /// </summary>
    public void SetupVerticalTwin(GameObject visual, float worldScale)
    {
        var root = EnsureVisualRoot(visual);
        if (root == null)
            return;
        float rootScale = transform.lossyScale.x;
        if (rootScale <= 0f)
            rootScale = 1f;
        float offsetLocal = worldScale * VerticalTwinOffsetRate / rootScale;

        Vector3 basePos = root.localPosition;
        Quaternion baseRot = root.localRotation;
        Vector3 baseScale = root.localScale;
        models.Clear();

        var upper = CloneModel(root.gameObject, basePos + Vector3.up * offsetLocal, baseRot, baseScale * VerticalTwinUpperScale);
        RegisterModel(root);
        RegisterModel(upper);
    }

    /// <summary>启用旋转：所有命中特效模型绕竖直轴高速旋转</summary>
    public void SetupSpin(GameObject visual)
    {
        if (visual == null)
        {
            GameLog.Warn("HitEffectPresentation 命中旋转缺少命中特效视觉对象，跳过旋转");
            return;
        }
        if (models.Count == 0)
            EnsureVisualRoot(visual);
        spinEnabled = true;
    }

    /// <summary>
    /// 启用垂直震动：命中特效在垂直方向快速上下位移并逐渐衰减，形成力量感；
    /// 只改变视觉位置，不改变挂载点与命中判定。
    /// </summary>
    public void SetupShake(GameObject visual, float worldScale)
    {
        if (visual == null)
        {
            GameLog.Warn("HitEffectPresentation 命中震动缺少命中特效视觉对象，跳过震动");
            return;
        }
        if (models.Count == 0)
            EnsureVisualRoot(visual);
        float rootScale = transform.lossyScale.x;
        if (rootScale <= 0f)
            rootScale = 1f;
        shakeDistanceLocal = worldScale * ShakeDistanceRate / rootScale;
        shakeEnabled = true;
    }

    /// <summary>
    /// 启用分裂：播放时在命中点生成 4 个缩小 30% 的拷贝，分别朝本地 ±X、±Z 四个方向飞散，
    /// 同时逐渐缩小至消失；原命中特效照常播放。
    /// </summary>
    public void SetupSplit(GameObject visual, float worldScale)
    {
        var root = EnsureVisualRoot(visual);
        if (root == null)
            return;
        splits.Clear();
        float rootScale = transform.lossyScale.x;
        if (rootScale <= 0f)
            rootScale = 1f;
        splitDistanceLocal = worldScale * SplitDistanceRate / rootScale;
        Vector3 basePos = Vector3.zero;
        Quaternion baseRot = root.localRotation;
        Vector3 baseScale = root.localScale;
        Vector3[] dirs =
        {
            Vector3.right, Vector3.left, Vector3.forward, Vector3.back,
        };
        for (int i = 0; i < SplitCount; i++)
        {
            Vector3 dir = dirs[i % dirs.Length];
            Vector3 startPos = basePos + dir * (splitDistanceLocal * SplitStartOffsetRatio);
            var clone = CloneModel(root.gameObject, startPos, baseRot, baseScale * SplitScale);
            splits.Add(new SplitState
            {
                transform = clone,
                go = clone.gameObject,
                direction = dir,
                baseLocalPosition = basePos,
                baseLocalScale = baseScale * SplitScale,
            });
        }
    }

    /// <summary>在根节点下创建一次性爆发粒子系统（子节点按根缩放反向补偿，参数直接按世界单位配置）</summary>
    private ParticleSystem CreateBurstSystem(string name, Vector3 localOffsetWorld, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        float rootScale = transform.lossyScale.x;
        if (rootScale <= 0f)
            rootScale = 1f;
        go.transform.localPosition = localOffsetWorld / rootScale;
        go.transform.localScale = Vector3.one / rootScale;
        var ps = go.AddComponent<ParticleSystem>();
        // AddComponent 后系统会立刻进入播放态，先停止再改 duration 等主模块参数，否则 Unity 会报“播放中不能修改 duration”
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        if (renderer == null)
            renderer = go.AddComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = mat;
        return ps;
    }

    /// <summary>挂载命中冲击波：命中点生成向外扩散并淡出的冲击波环</summary>
    public void SetupShockwave(GameObject visual, float worldScale, Color tint)
    {
        if (visual == null)
        {
            GameLog.Warn("HitEffectPresentation 命中冲击波缺少命中特效视觉对象，跳过冲击波");
            return;
        }
        var mat = Resources.Load<Material>(BaseMaterialPath);
        if (mat == null)
        {
            GameLog.Warn("HitEffectPresentation 命中冲击波缺少材质资源: " + BaseMaterialPath);
            return;
        }
        var ps = CreateBurstSystem("HitShockwave", Vector3.zero, mat);
        var main = ps.main;
        main.duration = ShockwaveLifetime;
        main.startLifetime = ShockwaveLifetime;
        main.startSpeed = 0f;
        main.startSize = Mathf.Max(0.1f, worldScale * ShockwaveStartSizeRate);
        main.startColor = ColorWithAlpha(tint, ShockwaveAlpha);
        main.maxParticles = 1;
        var emission = ps.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)1) });

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(1f, ShockwaveEndScale)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.35f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(gradient);
        ps.Play();
    }

    /// <summary>
    /// 挂载命中闪光：外层高亮光晕（偏白并混入主题色，快速扩张淡出）+ 内核纯白强光，
    /// 双层叠加保证在亮场景下也能一眼看清。
    /// </summary>
    public void SetupFlash(GameObject visual, float worldScale, Color tint)
    {
        if (visual == null)
        {
            GameLog.Warn("HitEffectPresentation 命中闪光缺少命中特效视觉对象，跳过闪光");
            return;
        }
        var mat = GetOrCreateFlashMaterial();
        if (mat == null)
        {
            GameLog.Warn("HitEffectPresentation 命中闪光缺少材质资源: " + BaseMaterialPath);
            return;
        }
        Color haloColor = tint.a > 0f ? Color.Lerp(Color.white, tint, FlashTintBlend) : Color.white;

        // 外层光晕：从小快速扩张到最大尺寸并淡出
        var halo = CreateBurstSystem("HitFlashHalo", Vector3.zero, mat);
        var haloMain = halo.main;
        haloMain.duration = FlashHaloLifetime;
        haloMain.startLifetime = FlashHaloLifetime;
        haloMain.startSpeed = 0f;
        haloMain.startSize = Mathf.Max(0.1f, worldScale * FlashHaloSizeRate);
        haloMain.startColor = new Color(haloColor.r, haloColor.g, haloColor.b, 1f);
        haloMain.maxParticles = 1;
        var haloEmission = halo.emission;
        haloEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)1) });
        var haloSize = halo.sizeOverLifetime;
        haloSize.enabled = true;
        haloSize.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.35f, 0.85f), new Keyframe(1f, 1f)));
        var haloCol = halo.colorOverLifetime;
        haloCol.enabled = true;
        var haloGradient = new Gradient();
        haloGradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.75f, 0.3f), new GradientAlphaKey(0f, 1f) });
        haloCol.color = new ParticleSystem.MinMaxGradient(haloGradient);
        halo.Play();

        // 内核强光：更小更亮，极快衰减
        var core = CreateBurstSystem("HitFlashCore", Vector3.zero, mat);
        var coreMain = core.main;
        coreMain.duration = FlashCoreLifetime;
        coreMain.startLifetime = FlashCoreLifetime;
        coreMain.startSpeed = 0f;
        coreMain.startSize = Mathf.Max(0.1f, worldScale * FlashCoreSizeRate);
        coreMain.startColor = new Color(1f, 1f, 1f, 1f);
        coreMain.maxParticles = 1;
        var coreEmission = core.emission;
        coreEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)1) });
        var coreSize = core.sizeOverLifetime;
        coreSize.enabled = true;
        coreSize.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(1f, 0.9f)));
        var coreCol = core.colorOverLifetime;
        coreCol.enabled = true;
        var coreGradient = new Gradient();
        coreGradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        coreCol.color = new ParticleSystem.MinMaxGradient(coreGradient);
        core.Play();
    }

    /// <summary>重播整段命中表现（EffectTest 循环预览用）：复位分裂拷贝/旋转/震动并重启全部粒子</summary>
    public void Restart()
    {
        elapsed = 0f;
        ResetSplits();
        foreach (var model in models)
        {
            if (model.transform == null)
                continue;
            model.transform.localPosition = model.baseLocalPosition;
            model.transform.localRotation = model.baseLocalRotation;
        }
        foreach (var ps in GetComponentsInChildren<ParticleSystem>(true))
        {
            if (ps != null)
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        foreach (var ps in GetComponentsInChildren<ParticleSystem>(true))
        {
            if (ps != null)
                ps.Play(true);
        }
    }

    /// <summary>把分裂拷贝复位到命中点附近、恢复缩小后的初始缩放并重新激活</summary>
    private void ResetSplits()
    {
        for (int i = 0; i < splits.Count; i++)
        {
            var split = splits[i];
            if (split.transform == null)
                continue;
            if (split.go != null)
                split.go.SetActive(true);
            split.transform.localPosition = split.baseLocalPosition + split.direction * (splitDistanceLocal * SplitStartOffsetRatio);
            split.transform.localScale = split.baseLocalScale;
        }
    }

    /// <summary>逐帧推进：驱动旋转、垂直震动与分裂拷贝飞散缩小</summary>
    private void Update()
    {
        elapsed += Time.deltaTime;

        if (spinEnabled && models.Count > 0)
        {
            Quaternion spinRot = Quaternion.Euler(0f, elapsed * SpinSpeedDegrees, 0f);
            for (int i = 0; i < models.Count; i++)
            {
                var model = models[i];
                if (model.transform != null)
                    model.transform.localRotation = spinRot * model.baseLocalRotation;
            }
        }

        if (shakeEnabled && models.Count > 0)
        {
            float shakeProgress = Mathf.Clamp01(elapsed / ShakeDuration);
            float offset = Mathf.Sin(shakeProgress * Mathf.PI * 2f * ShakeCycles) * (1f - shakeProgress) * shakeDistanceLocal;
            for (int i = 0; i < models.Count; i++)
            {
                var model = models[i];
                if (model.transform != null)
                    model.transform.localPosition = model.baseLocalPosition + Vector3.up * offset;
            }
        }

        if (splits.Count == 0)
            return;
        float progress = Mathf.Clamp01(elapsed / SplitDuration);
        // 缓出飞散：起步快、末端慢，方便看清 4 个方向的分离过程
        float ease = 1f - (1f - progress) * (1f - progress);
        float travel = SplitStartOffsetRatio + (1f - SplitStartOffsetRatio) * ease;
        for (int i = 0; i < splits.Count; i++)
        {
            var split = splits[i];
            if (split.transform == null)
                continue;
            if (progress >= 1f)
            {
                if (split.go != null && split.go.activeSelf)
                    split.go.SetActive(false);
                continue;
            }
            split.transform.localPosition = split.baseLocalPosition + split.direction * (splitDistanceLocal * travel);
            // 线性缩小：前半程仍保持明显体积，后半程平滑缩到 0 消失
            split.transform.localScale = split.baseLocalScale * (1f - progress);
        }
    }

    /// <summary>获取/生成闪光材质：复用粒子加色 Shader，贴图换成运行时生成的径向柔光</summary>
    private static Material GetOrCreateFlashMaterial()
    {
        if (flashMaterial != null)
            return flashMaterial;
        var baseMat = Resources.Load<Material>(BaseMaterialPath);
        if (baseMat == null)
            return null;
        flashTexture = BuildFlashTexture();
        flashMaterial = new Material(baseMat);
        flashMaterial.name = "HitEffectFlash";
        flashMaterial.mainTexture = flashTexture;
        return flashMaterial;
    }

    /// <summary>生成径向柔光贴图（中心高亮、四周平滑衰减，带亮核）</summary>
    private static Texture2D BuildFlashTexture()
    {
        const int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "HitEffectFlash";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            float ny = ((y + 0.5f) / size) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = ((x + 0.5f) / size) * 2f - 1f;
                float d = nx * nx + ny * ny;
                float glow = Mathf.Clamp01(Mathf.Exp(-d * 3.5f) * 1.5f);
                float core = Mathf.Clamp01(Mathf.Exp(-d * 14f) * 1.3f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(glow + core));
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        return tex;
    }

    /// <summary>根节点销毁时清理引用</summary>
    private void OnDestroy()
    {
        models.Clear();
        splits.Clear();
    }
}
