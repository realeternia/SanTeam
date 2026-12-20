using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 飞弹纯表现组件：挂在飞行的根节点上（正式战斗由 Missile 添加，EffectTest 对比预览直接使用），
/// 负责「弹道残影」的 3 重延迟跟随残影与「弹道空气扰动」的环形扩散粒子，不参与任何战斗结算。
/// </summary>
public class MissilePresentation : MonoBehaviour
{
    /// <summary>残影重数</summary>
    private const int AfterimageCount = 3;
    /// <summary>相邻两重残影的轨迹延迟间隔（秒）</summary>
    private const float AfterimageInterval = 0.12f;
    /// <summary>第一重（离飞弹最近）残影的透明度系数，后续每重递减</summary>
    private const float AfterimageFirstAlpha = 0.55f;
    /// <summary>每重残影的透明度递减量</summary>
    private const float AfterimageAlphaStep = 0.18f;
    /// <summary>残影轨迹历史在最大延迟之外额外保留的时长（秒），避免历史列表无限增长</summary>
    private const float AfterimageHistoryMargin = 0.25f;
    /// <summary>空气扰动环材质（Resources 路径，取现有自光环材质）</summary>
    private const string DistortRingMaterialPath = "Materials/SelfRing_AB";
    /// <summary>空气流动粒子的基础材质（复用粒子加色 Shader，运行时替换为程序生成的气流条纹贴图）</summary>
    private const string DistortFlowBaseMaterialPath = "Materials/SelfRing_AB";
    /// <summary>空气扰动环粒子存活时间（秒，弱化后缩短）</summary>
    private const float DistortRingLifetime = 0.35f;
    /// <summary>空气扰动环发射频率（个/秒，弱化后降低）</summary>
    private const float DistortRingRate = 8f;
    /// <summary>空气扰动环初始大小相对飞弹世界缩放的比例（弱化后缩小）</summary>
    private const float DistortRingSizeRate = 0.6f;
    /// <summary>空气扰动环透明度（弱化后降低）</summary>
    private const float DistortRingAlpha = 0.25f;
    /// <summary>空气扰动环生命周期结束时的大小倍率（向外扩散）</summary>
    private const float DistortRingEndScale = 1.8f;
    /// <summary>空气扰动环粒子系统最大粒子数</summary>
    private const int DistortRingMaxParticles = 16;
    /// <summary>空气扰动发射点前移到飞弹头部的距离相对飞弹世界缩放的比例</summary>
    private const float DistortRingForwardOffset = 0.45f;
    /// <summary>空气扰动环形状半径相对飞弹世界缩放的比例</summary>
    private const float DistortRingShapeRadiusRate = 0.12f;
    /// <summary>空气流动粒子存活时间（秒）</summary>
    private const float FlowLifetime = 0.4f;
    /// <summary>空气流动粒子发射频率（个/秒）</summary>
    private const float FlowRate = 30f;
    /// <summary>空气流动粒子最大数量</summary>
    private const int FlowMaxParticles = 40;
    /// <summary>空气流动粒子初始宽度相对飞弹世界缩放的比例</summary>
    private const float FlowStartSizeRate = 0.35f;
    /// <summary>空气流动发射范围半径相对飞弹世界缩放的比例</summary>
    private const float FlowShapeRadiusRate = 0.28f;
    /// <summary>空气流动径向扩散速度相对飞弹世界缩放的比例</summary>
    private const float FlowRadialSpeedRate = 0.35f;
    /// <summary>空气流动向后的速度相对飞弹世界缩放的比例（模拟气流从头部向后绕过弹体）</summary>
    private const float FlowBackSpeedRate = 2.2f;
    /// <summary>空气流动围绕 Y 轴的旋转速度（弧度/秒，营造绕流旋转感）</summary>
    private const float FlowSwirlRate = 2.5f;
    /// <summary>空气流动粒子拉伸长度倍率（Stretch 渲染模式的长度系数）</summary>
    private const float FlowStretchLength = 4f;
    /// <summary>空气流动粒子按速度拉伸的系数</summary>
    private const float FlowVelocityScale = 0.08f;
    /// <summary>空气流动粒子透明度</summary>
    private const float FlowAlpha = 0.7f;
    /// <summary>光波尾巴起点相对飞弹尾部的后移距离比例（相对飞弹世界缩放）</summary>
    private const float TailBackOffsetRate = 0.6f;
    /// <summary>光波尾巴拖尾时长（秒）</summary>
    private const float TailTime = 0.45f;
    /// <summary>光波尾巴起始宽度相对飞弹世界缩放的比例</summary>
    private const float TailWidthRate = 0.5f;
    /// <summary>光波尾巴拖尾点最小间距</summary>
    private const float TailMinVertexDistance = 0.08f;
    /// <summary>光波尾巴透明度</summary>
    private const float TailAlpha = 0.85f;
    /// <summary>光波尾巴左右摆动幅度相对飞弹世界缩放的比例</summary>
    private const float TailWobbleAmplitudeRate = 0.12f;
    /// <summary>光波尾巴摆动频率（弧度/秒）</summary>
    private const float TailWobbleFrequency = 20f;
    /// <summary>双生/三生左右偏移间距相对飞弹世界缩放的比例</summary>
    private const float MultiOffsetRate = 0.7f;
    /// <summary>左右扭动横向摆动幅度相对飞弹世界缩放的比例</summary>
    private const float WiggleAmplitudeRate = 0.22f;
    /// <summary>左右扭动摆动频率（弧度/秒）</summary>
    private const float WiggleFrequency = 9f;
    /// <summary>左右扭动偏航角度（度）</summary>
    private const float WiggleYawDegrees = 14f;
    /// <summary>双生/三生对称扭动横向摆动幅度相对飞弹世界缩放的比例（大于双生间距，确保左右副本能交叉越过中心）</summary>
    private const float MultiWiggleAmplitudeRate = 1.25f;
    /// <summary>双生/三生对称扭动偏航角度（度）</summary>
    private const float MultiWiggleYawDegrees = 24f;
    /// <summary>弹道旋转基础角速度（度/秒），双生/三生时模型绕飞行中心公转，单发时绕飞行轴自转</summary>
    private const float OrbitAngularSpeedDegrees = 720f;
    /// <summary>弹道旋转角速度变化幅度（0~1），让公转速度呈快慢变化，增强旋转观感</summary>
    private const float OrbitSpeedVariance = 0.35f;
    /// <summary>弹道旋转速度变化频率（弧度/秒）</summary>
    private const float OrbitSpeedVarianceFrequency = 3f;

    // 气流条纹贴图与材质全局复用一次（避免每颗飞弹重复生成纹理/材质）
    private static Material airFlowMaterial;
    private static Texture2D airFlowTexture;
    // 光波尾巴贴图与材质全局复用一次
    private static Material lightTailMaterial;
    private static Texture2D lightTailTexture;

    /// <summary>尾部光波拖尾状态（双生/三生时每个模型各一条）</summary>
    private class TailState
    {
        public Transform transform;
        public Vector3 baseLocalPos;
        public float wobbleAmplitudeLocal;
    }

    /// <summary>一重残影：属于某个飞弹模型副本，克隆该副本视觉并按延迟沿飞行轨迹跟随</summary>
    private class AfterimageGhost
    {
        public GameObject go;
        public float delay;
        public Quaternion rotOffset;
        public Vector3 baseLocalPosition;
        public bool multiSide;
        public int sideSign;
    }

    /// <summary>飞弹模型状态（原模型 + 双生/三生克隆），统一驱动左右扭动、旋转、残影与扰动对齐</summary>
    private class ModelState
    {
        public Transform transform;
        public Vector3 baseLocalPosition;
        public Quaternion baseLocalRotation;
        /// <summary>是否为双生/三生中的多模型副本</summary>
        public bool multiSide;
        /// <summary>多模型中的左右侧：-1 左，+1 右，0 三生中间（扭动时保持居中）</summary>
        public int sideSign;
        /// <summary>该副本对应的表现挂点（空气扰动/光波尾巴等挂在其下，随扭动/旋转同步）</summary>
        public Transform effectAnchor;
    }

    private readonly List<AfterimageGhost> afterimageGhosts = new List<AfterimageGhost>();
    private readonly List<TailState> lightTails = new List<TailState>();
    private readonly List<Vector3> trailPositions = new List<Vector3>();
    private readonly List<Quaternion> trailRotations = new List<Quaternion>();
    private readonly List<float> trailTimes = new List<float>();
    private readonly List<ModelState> modelStates = new List<ModelState>();
    private bool wiggleEnabled;
    private float wiggleAmplitudeLocal;
    private float multiWiggleAmplitudeLocal;
    private bool orbitEnabled;

    /// <summary>确保模型状态列表至少包含一个默认模型（单发无多生时也建立基准位姿）</summary>
    private void EnsureModelStates(GameObject visual)
    {
        if (modelStates.Count > 0 || visual == null)
            return;
        RegisterModel(visual.transform, visual.transform.localPosition, visual.transform.localRotation);
    }

    /// <summary>创建残影：为每个模型副本各克隆 3 重残影并逐重降低透明度，挂在根节点下随根节点销毁</summary>
    public void SetupAfterimages(GameObject visual)
    {
        if (visual == null)
        {
            GameLog.Warn("MissilePresentation 弹道残影缺少飞弹视觉对象，跳过残影创建");
            return;
        }
        EnsureModelStates(visual);
        afterimageGhosts.Clear();
        trailPositions.Clear();
        trailRotations.Clear();
        trailTimes.Clear();

        for (int m = 0; m < modelStates.Count; m++)
        {
            var state = modelStates[m];
            var copyVisual = state.transform != null ? state.transform.gameObject : visual;
            var src = copyVisual.transform;
            var rotOffset = Quaternion.Inverse(transform.rotation) * src.rotation;
            for (int i = 0; i < AfterimageCount; i++)
            {
                var ghost = Instantiate(copyVisual, src.position, src.rotation, transform);
                ghost.transform.localScale = src.localScale;
                float alpha = Mathf.Max(0f, AfterimageFirstAlpha - AfterimageAlphaStep * i);
                foreach (var ps in ghost.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ScaleParticleAlpha(ps, alpha);
                    ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ps.Play(false);
                }
                afterimageGhosts.Add(new AfterimageGhost
                {
                    go = ghost,
                    delay = AfterimageInterval * (i + 1),
                    rotOffset = rotOffset,
                    baseLocalPosition = state.baseLocalPosition,
                    multiSide = state.multiSide,
                    sideSign = state.sideSign,
                });
            }
        }
    }

    /// <summary>
    /// 生成双生/三生模型：双生=左右各一个模型（共 2 个），三生=原模型居中 + 左右各一个（共 3 个），
    /// 左右沿根节点本地 X 轴对称偏移，不改变命中判定。
    /// </summary>
    public void SetupMultiModels(GameObject visual, float worldScale, int count)
    {
        if (visual == null)
        {
            GameLog.Warn("MissilePresentation 双生/三生缺少飞弹视觉对象，跳过模型复制");
            return;
        }
        float rootScale = transform.lossyScale.x;
        if (rootScale <= 0f)
            rootScale = 1f;
        float offsetLocal = worldScale * MultiOffsetRate / rootScale;

        var src = visual.transform;
        Vector3 basePos = src.localPosition;
        Quaternion baseRot = src.localRotation;
        Vector3 baseScale = src.localScale;

        modelStates.Clear();
        if (count == 2)
        {
            Vector3 leftPos = basePos + new Vector3(-offsetLocal, 0f, 0f);
            Vector3 rightPos = basePos + new Vector3(offsetLocal, 0f, 0f);
            src.localPosition = leftPos;
            var right = CloneModel(visual, rightPos, baseRot, baseScale);
            RegisterModel(src, leftPos, baseRot, true, -1);
            RegisterModel(right, rightPos, baseRot, true, 1);
        }
        else
        {
            var left = CloneModel(visual, basePos + new Vector3(-offsetLocal, 0f, 0f), baseRot, baseScale);
            var right = CloneModel(visual, basePos + new Vector3(offsetLocal, 0f, 0f), baseRot, baseScale);
            RegisterModel(src, basePos, baseRot, true, 0);
            RegisterModel(left, basePos + new Vector3(-offsetLocal, 0f, 0f), baseRot, true, -1);
            RegisterModel(right, basePos + new Vector3(offsetLocal, 0f, 0f), baseRot, true, 1);
        }
    }

    /// <summary>
    /// 启用弹道旋转：双生/三生时各模型绕飞行中心（根节点本地 Z 轴）公转，单发时模型绕飞行轴自转；
    /// 与残影/扰动/光波尾巴/左右扭动兼容，不影响命中判定。
    /// </summary>
    public void SetupOrbit(GameObject visual)
    {
        if (visual == null)
        {
            GameLog.Warn("MissilePresentation 弹道旋转缺少飞弹视觉对象，跳过旋转");
            return;
        }
        EnsureModelStates(visual);
        orbitEnabled = true;
    }

    /// <summary>启用左右扭动：所有飞弹模型沿根节点本地 X 轴做正弦左右偏移，并叠加轻微左右偏航</summary>
    public void SetupWiggle(GameObject visual, float worldScale)
    {
        if (visual == null)
        {
            GameLog.Warn("MissilePresentation 左右扭动缺少飞弹视觉对象，跳过扭动");
            return;
        }
        if (modelStates.Count == 0)
        {
            var t = visual.transform;
            RegisterModel(t, t.localPosition, t.localRotation);
        }
        float rootScale = transform.lossyScale.x;
        if (rootScale <= 0f)
            rootScale = 1f;
        wiggleAmplitudeLocal = worldScale * WiggleAmplitudeRate / rootScale;
        multiWiggleAmplitudeLocal = worldScale * MultiWiggleAmplitudeRate / rootScale;
        wiggleEnabled = true;
    }

    /// <summary>克隆一个飞弹模型并挂到根节点下（双生/三生用）</summary>
    private Transform CloneModel(GameObject visual, Vector3 localPos, Quaternion localRot, Vector3 localScale)
    {
        var clone = Instantiate(visual, transform.position, transform.rotation, transform);
        clone.transform.localPosition = localPos;
        clone.transform.localRotation = localRot;
        clone.transform.localScale = localScale;
        foreach (var ps in clone.GetComponentsInChildren<ParticleSystem>(true))
            ps.Play();
        return clone.transform;
    }

    /// <summary>登记飞弹模型及其基准本地位姿与多生侧向信息，供左右扭动/旋转逐帧驱动</summary>
    private void RegisterModel(Transform t, Vector3 baseLocalPos, Quaternion baseLocalRot, bool multiSide = false, int sideSign = 0)
    {
        modelStates.Add(new ModelState
        {
            transform = t,
            baseLocalPosition = baseLocalPos,
            baseLocalRotation = baseLocalRot,
            multiSide = multiSide,
            sideSign = sideSign,
        });
    }

    /// <summary>清空残影轨迹历史与所有光波尾巴（循环预览回到起点时调用，避免残影在起点与终点之间拉出长条）</summary>
    public void ResetTrail()
    {
        trailPositions.Clear();
        trailRotations.Clear();
        trailTimes.Clear();
        for (int i = 0; i < lightTails.Count; i++)
        {
            var t = lightTails[i];
            if (t.transform == null)
                continue;
            var trail = t.transform.GetComponent<TrailRenderer>();
            if (trail != null)
                trail.Clear();
        }
    }

    /// <summary>
    /// 挂载空气扰动：为每个飞弹模型副本创建一个表现挂点，在各自头部创建环形粒子与气流、尾部光波拖尾，
    /// 双生/三生时各副本的扰动与拖尾按各自偏移对齐并随左右扭动同步。
    /// </summary>
    public void SetupAirDistortion(GameObject visual, float worldScale, Color tint)
    {
        var mat = Resources.Load<Material>(DistortRingMaterialPath);
        if (mat == null)
        {
            GameLog.Warn("MissilePresentation 空气扰动缺少材质资源: " + DistortRingMaterialPath);
            return;
        }
        EnsureModelStates(visual);
        if (modelStates.Count == 0)
            RegisterModel(null, Vector3.zero, Quaternion.identity);
        lightTails.Clear();

        float rootScale = transform.lossyScale.x;
        if (rootScale <= 0f)
            rootScale = 1f;
        for (int i = 0; i < modelStates.Count; i++)
        {
            var state = modelStates[i];
            var anchorGo = new GameObject("PresentationAnchor");
            anchorGo.transform.SetParent(transform, false);
            anchorGo.transform.localPosition = state.baseLocalPosition;
            anchorGo.transform.localRotation = Quaternion.identity;
            state.effectAnchor = anchorGo.transform;

            // 头部发射点：根节点本地 +Z 为飞行方向，按世界缩放换算到根节点本地单位
            Vector3 headLocalPos = new Vector3(0f, 0f, worldScale * DistortRingForwardOffset / rootScale);
            SetupAirDistortionForAnchor(anchorGo.transform, headLocalPos, worldScale, tint, mat, rootScale);
            SetupAirFlow(anchorGo.transform, headLocalPos, worldScale, tint, rootScale);
            SetupLightTail(anchorGo.transform, worldScale, tint, rootScale);
        }
    }

    /// <summary>在单个模型副本的挂点下创建空气扰动环形粒子发射器（发射点位于该副本头部）</summary>
    private void SetupAirDistortionForAnchor(Transform anchor, Vector3 localPos, float worldScale, Color tint, Material mat, float rootScale)
    {
        var go = new GameObject("AirDistortion");
        go.transform.SetParent(anchor, false);
        go.transform.localPosition = localPos;
        // 根节点可能带 prefab 缩放（正式战斗导弹根常见 5 倍），子节点反向缩放抵消，让 Hierarchy 缩放后的粒子世界尺寸=1:1，
        // 这样本地空间发射半径、速度与尺寸都直接按世界单位配置
        go.transform.localScale = Vector3.one / rootScale;
        var ps = go.AddComponent<ParticleSystem>();
        ps.scalingMode = ParticleSystemScalingMode.Hierarchy;

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        // Local 空间粒子随头部一起飞行，不会遗留在弹体后方变成尾迹
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = DistortRingLifetime;
        main.startSpeed = 0f;
        main.startSize = Mathf.Max(0.1f, worldScale * DistortRingSizeRate);
        Color ringColor = tint.a > 0f
            ? new Color(tint.r, tint.g, tint.b, DistortRingAlpha)
            : new Color(1f, 1f, 1f, DistortRingAlpha);
        main.startColor = ringColor;
        main.maxParticles = DistortRingMaxParticles;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = DistortRingRate;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = Mathf.Max(0.02f, worldScale * DistortRingShapeRadiusRate);

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(1f, DistortRingEndScale)));

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.75f, 0.55f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        if (renderer == null)
            renderer = go.AddComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = mat;

        ps.Play();
    }

    /// <summary>在模型副本挂点下挂载空气流动粒子：围绕头部发射长条气流粒子，随弹体后掠、外扩并轻微旋转</summary>
    private void SetupAirFlow(Transform anchor, Vector3 localPos, float worldScale, Color tint, float rootScale)
    {
        var mat = GetOrCreateAirFlowMaterial();
        if (mat == null)
        {
            GameLog.Warn("MissilePresentation 空气流动缺少材质资源: " + DistortFlowBaseMaterialPath);
            return;
        }
        var go = new GameObject("AirFlow");
        go.transform.SetParent(anchor, false);
        go.transform.localPosition = localPos;
        if (rootScale <= 0f)
            rootScale = 1f;
        go.transform.localScale = Vector3.one / rootScale;
        var ps = go.AddComponent<ParticleSystem>();
        ps.scalingMode = ParticleSystemScalingMode.Hierarchy;

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = FlowLifetime;
        main.startSize = Mathf.Max(0.05f, worldScale * FlowStartSizeRate);
        Color flowColor = tint.a > 0f
            ? new Color(tint.r, tint.g, tint.b, FlowAlpha)
            : new Color(1f, 1f, 1f, FlowAlpha);
        main.startColor = flowColor;
        main.maxParticles = FlowMaxParticles;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = FlowRate;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = Mathf.Max(0.05f, worldScale * FlowShapeRadiusRate);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        // Unity 要求速度/轨道速度各分量曲线模式一致：这里全部显式设为 TwoConstants（区间常量），避免默认 Constant 混用报警
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(-worldScale * FlowBackSpeedRate, -worldScale * FlowBackSpeedRate * 0.6f);
        vel.radial = new ParticleSystem.MinMaxCurve(worldScale * FlowRadialSpeedRate, worldScale * FlowRadialSpeedRate * 2f);
        vel.speedModifier = new ParticleSystem.MinMaxCurve(1f, 1f);
        vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.orbitalY = new ParticleSystem.MinMaxCurve(-FlowSwirlRate, FlowSwirlRate);
        vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.15f)));

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.55f, 0.6f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        if (renderer == null)
            renderer = go.AddComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = FlowStretchLength;
        renderer.velocityScale = FlowVelocityScale;
        renderer.sharedMaterial = mat;

        ps.Play();
    }

    /// <summary>获取/生成空气流动材质：复用粒子加色 Shader，贴图换成运行时生成的柔边条纹</summary>
    private static Material GetOrCreateAirFlowMaterial()
    {
        if (airFlowMaterial != null)
            return airFlowMaterial;
        var baseMat = Resources.Load<Material>(DistortFlowBaseMaterialPath);
        if (baseMat == null)
            return null;
        airFlowTexture = BuildAirFlowTexture();
        airFlowMaterial = new Material(baseMat);
        airFlowMaterial.name = "MissileAirFlow";
        airFlowMaterial.mainTexture = airFlowTexture;
        return airFlowMaterial;
    }

    /// <summary>生成柔边气流条纹贴图：中间粗两端细、沿长度方向首尾淡出</summary>
    private static Texture2D BuildAirFlowTexture()
    {
        const int width = 64;
        const int height = 8;
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.name = "MissileAirFlow";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            float ny = ((y + 0.5f) / height) * 2f - 1f;
            float thickness = Mathf.Exp(-ny * ny * 4f);
            for (int x = 0; x < width; x++)
            {
                float nx = (x + 0.5f) / width;
                float along = Mathf.Sin(nx * Mathf.PI);
                pixels[y * width + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(along * thickness));
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        return tex;
    }

    /// <summary>在模型副本挂点下挂载尾部光波尾巴：尾部创建加色光带拖尾，并带轻微左右摆动</summary>
    private void SetupLightTail(Transform anchor, float worldScale, Color tint, float rootScale)
    {
        var mat = GetOrCreateLightTailMaterial();
        if (mat == null)
        {
            GameLog.Warn("MissilePresentation 光波尾巴缺少材质资源: " + DistortFlowBaseMaterialPath);
            return;
        }
        var go = new GameObject("LightTail");
        go.transform.SetParent(anchor, false);
        go.transform.localScale = Vector3.one / rootScale;
        // 尾部起点：挂点本地 -Z 后移（飞行方向为本地 forward）
        Vector3 localPos = new Vector3(0f, 0f, -worldScale * TailBackOffsetRate / rootScale);
        go.transform.localPosition = localPos;

        var trail = go.AddComponent<TrailRenderer>();
        trail.time = TailTime;
        trail.minVertexDistance = TailMinVertexDistance;
        trail.widthMultiplier = Mathf.Max(0.05f, worldScale * TailWidthRate);
        trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.35f, 0.8f), new Keyframe(1f, 0f));
        trail.textureMode = LineTextureMode.Stretch;
        trail.alignment = LineAlignment.View;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.sharedMaterial = mat;

        Color tailColor = tint.a > 0f
            ? new Color(tint.r, tint.g, tint.b, 1f)
            : new Color(1f, 1f, 1f, 1f);
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(tailColor, 0f), new GradientColorKey(tailColor, 1f) },
            new[]
            {
                new GradientAlphaKey(TailAlpha, 0f),
                new GradientAlphaKey(TailAlpha * 0.75f, 0.3f),
                new GradientAlphaKey(TailAlpha * 0.3f, 0.7f),
                new GradientAlphaKey(0f, 1f),
            });
        trail.colorGradient = gradient;
        trail.Clear();
        trail.emitting = true;

        lightTails.Add(new TailState
        {
            transform = go.transform,
            baseLocalPos = localPos,
            wobbleAmplitudeLocal = rootScale > 0f ? worldScale * TailWobbleAmplitudeRate / rootScale : worldScale * TailWobbleAmplitudeRate,
        });
    }

    /// <summary>获取/生成光波尾巴材质：复用粒子加色 Shader，贴图换成运行时生成的柔边光带</summary>
    private static Material GetOrCreateLightTailMaterial()
    {
        if (lightTailMaterial != null)
            return lightTailMaterial;
        var baseMat = Resources.Load<Material>(DistortFlowBaseMaterialPath);
        if (baseMat == null)
            return null;
        lightTailTexture = BuildLightTailTexture();
        lightTailMaterial = new Material(baseMat);
        lightTailMaterial.name = "MissileLightTail";
        lightTailMaterial.mainTexture = lightTailTexture;
        return lightTailMaterial;
    }

    /// <summary>生成柔边光带贴图：中间亮、上下边缘柔和衰减</summary>
    private static Texture2D BuildLightTailTexture()
    {
        const int width = 32;
        const int height = 8;
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.name = "MissileLightTail";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            float ny = ((y + 0.5f) / height) * 2f - 1f;
            float thickness = Mathf.Exp(-ny * ny * 5f);
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(thickness));
        }
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        return tex;
    }

    /// <summary>光波尾巴摆动：每条尾巴每帧在各自基准位附近做同步正弦偏移，形成波动的光带</summary>
    private void UpdateLightTailWobble()
    {
        if (lightTails.Count == 0)
            return;
        float phase = Time.time * TailWobbleFrequency;
        for (int i = 0; i < lightTails.Count; i++)
        {
            var t = lightTails[i];
            if (t.transform == null)
                continue;
            float amp = t.wobbleAmplitudeLocal;
            t.transform.localPosition = t.baseLocalPos
                + new Vector3(Mathf.Sin(phase) * amp, Mathf.Cos(phase * 0.85f) * amp * 0.7f, 0f);
        }
    }

    /// <summary>计算弹道旋转当前角度（度）：基础角速度叠加正弦快慢变化，使旋转更明显</summary>
    private static float GetOrbitAngleDegrees(float time)
    {
        float baseAngle = time * OrbitAngularSpeedDegrees;
        if (OrbitSpeedVariance <= 0f || OrbitSpeedVarianceFrequency <= 0f)
            return baseAngle;
        // 角速度 = OrbitAngularSpeedDegrees * (1 + OrbitSpeedVariance * sin(time * freq))，积分得到角度
        float modulation = OrbitAngularSpeedDegrees * OrbitSpeedVariance / OrbitSpeedVarianceFrequency
            * Mathf.Cos(time * OrbitSpeedVarianceFrequency);
        return baseAngle - modulation;
    }

    /// <summary>
    /// 模型运动更新：统一叠加弹道旋转（双生/三生绕中心公转、单发自转）与左右扭动
    /// （双生/三生时左右对称扭动：左右副本反向偏移、反向偏航，三生中间副本保持居中），
    /// 并同步驱动各副本的表现挂点，保证扰动/光波尾巴始终对齐。
    /// </summary>
    private void UpdateModelMotion()
    {
        if ((!wiggleEnabled && !orbitEnabled) || modelStates.Count == 0)
            return;
        float now = Time.time;
        float orbitAngle = orbitEnabled ? GetOrbitAngleDegrees(now) : 0f;
        Quaternion orbitRot = orbitEnabled ? Quaternion.Euler(0f, 0f, orbitAngle) : Quaternion.identity;
        float wiggleSin = wiggleEnabled ? Mathf.Sin(now * WiggleFrequency) : 0f;
        for (int i = 0; i < modelStates.Count; i++)
        {
            var state = modelStates[i];
            Vector3 pos = orbitEnabled ? orbitRot * state.baseLocalPosition : state.baseLocalPosition;
            float offsetX = 0f;
            float yaw = 0f;
            if (wiggleEnabled)
            {
                if (state.multiSide)
                {
                    // 对称扭动：左右副本反向偏移、反向偏航并交叉越过中心；三生中间副本（sideSign=0）保持不摆
                    if (state.sideSign != 0)
                    {
                        offsetX = -state.sideSign * wiggleSin * multiWiggleAmplitudeLocal;
                        yaw = -state.sideSign * wiggleSin * MultiWiggleYawDegrees;
                    }
                }
                else
                {
                    offsetX = wiggleSin * wiggleAmplitudeLocal;
                    yaw = wiggleSin * WiggleYawDegrees;
                }
            }
            pos += new Vector3(offsetX, 0f, 0f);
            if (state.transform != null)
            {
                state.transform.localPosition = pos;
                state.transform.localRotation = orbitRot * (state.baseLocalRotation * Quaternion.Euler(0f, yaw, 0f));
            }
            if (state.effectAnchor != null)
            {
                state.effectAnchor.localPosition = pos;
                state.effectAnchor.localRotation = orbitRot * Quaternion.Euler(0f, yaw, 0f);
            }
        }
    }

    /// <summary>残影跟随：记录飞行根节点轨迹，各重残影按自身延迟读取轨迹采样点并跟随（越靠后越晚、越淡）</summary>
    private void Update()
    {
        UpdateLightTailWobble();
        UpdateModelMotion();
        if (afterimageGhosts.Count == 0)
            return;

        float now = Time.time;
        trailTimes.Add(now);
        trailPositions.Add(transform.position);
        trailRotations.Add(transform.rotation);
        float maxDelay = AfterimageInterval * AfterimageCount;
        while (trailTimes.Count > 1 && now - trailTimes[0] > maxDelay + AfterimageHistoryMargin)
        {
            trailTimes.RemoveAt(0);
            trailPositions.RemoveAt(0);
            trailRotations.RemoveAt(0);
        }

        foreach (var ghost in afterimageGhosts)
        {
            if (ghost.go == null)
                continue;
            float sampleTime = now - ghost.delay;
            int idx = trailTimes.Count - 1;
            while (idx > 0 && trailTimes[idx] > sampleTime)
                idx--;
            // 旋转与扭动按延迟采样时刻还原，使残影与对应副本的历史位姿完全一致
            Quaternion orbitRot = orbitEnabled
                ? Quaternion.Euler(0f, 0f, GetOrbitAngleDegrees(sampleTime))
                : Quaternion.identity;
            Vector3 localPos = orbitEnabled ? orbitRot * ghost.baseLocalPosition : ghost.baseLocalPosition;
            float wiggleOffsetX = 0f;
            float wiggleYaw = 0f;
            if (wiggleEnabled)
            {
                float wiggleSin = Mathf.Sin(sampleTime * WiggleFrequency);
                if (ghost.multiSide)
                {
                    if (ghost.sideSign != 0)
                    {
                        wiggleOffsetX = -ghost.sideSign * wiggleSin * multiWiggleAmplitudeLocal;
                        wiggleYaw = -ghost.sideSign * wiggleSin * MultiWiggleYawDegrees;
                    }
                }
                else
                {
                    wiggleOffsetX = wiggleSin * wiggleAmplitudeLocal;
                    wiggleYaw = wiggleSin * WiggleYawDegrees;
                }
            }
            localPos += new Vector3(wiggleOffsetX, 0f, 0f);
            Vector3 offsetWorld = trailRotations[idx] * Vector3.Scale(transform.lossyScale, localPos);
            ghost.go.transform.position = trailPositions[idx] + offsetWorld;
            ghost.go.transform.rotation = trailRotations[idx] * (orbitRot * (ghost.rotOffset * Quaternion.Euler(0f, wiggleYaw, 0f)));
        }
    }

    /// <summary>按系数缩放粒子透明度（同时处理 startColor 与 colorOverLifetime，保留原始 alpha 比例）</summary>
    private static void ScaleParticleAlpha(ParticleSystem ps, float factor)
    {
        var main = ps.main;
        main.startColor = ScaleGradientAlpha(main.startColor, factor);
        var col = ps.colorOverLifetime;
        if (col.enabled)
            col.color = ScaleGradientAlpha(col.color, factor);
    }

    /// <summary>按系数缩放 MinMaxGradient 的透明度（覆盖 Color / TwoColors / Gradient / TwoGradients 四种模式）</summary>
    private static ParticleSystem.MinMaxGradient ScaleGradientAlpha(ParticleSystem.MinMaxGradient g, float factor)
    {
        switch (g.mode)
        {
            case ParticleSystemGradientMode.Color:
                return new ParticleSystem.MinMaxGradient(ScaleAlpha(g.color, factor));
            case ParticleSystemGradientMode.TwoColors:
                return new ParticleSystem.MinMaxGradient(ScaleAlpha(g.colorMin, factor), ScaleAlpha(g.colorMax, factor));
            case ParticleSystemGradientMode.Gradient:
                return new ParticleSystem.MinMaxGradient(ScaleGradientAlphaKeys(g.gradient, factor));
            default:
                return new ParticleSystem.MinMaxGradient(ScaleGradientAlphaKeys(g.gradientMin, factor), ScaleGradientAlphaKeys(g.gradientMax, factor));
        }
    }

    /// <summary>缩放颜色 alpha</summary>
    private static Color ScaleAlpha(Color c, float factor)
    {
        c.a *= factor;
        return c;
    }

    /// <summary>缩放 Gradient 所有 alpha 关键帧</summary>
    private static Gradient ScaleGradientAlphaKeys(Gradient grad, float factor)
    {
        var colorKeys = grad.colorKeys;
        var alphaKeys = grad.alphaKeys;
        for (int i = 0; i < alphaKeys.Length; i++)
            alphaKeys[i].alpha *= factor;
        var result = new Gradient();
        result.SetKeys(colorKeys, alphaKeys);
        return result;
    }

    /// <summary>根节点销毁时清理残影与拖尾引用</summary>
    private void OnDestroy()
    {
        afterimageGhosts.Clear();
        lightTails.Clear();
        trailTimes.Clear();
        trailPositions.Clear();
        trailRotations.Clear();
        modelStates.Clear();
    }
}
