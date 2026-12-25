using System.Collections;
using UnityEngine;

/// <summary>
/// 单位动作播放与强化表现：
/// 动作本体是 UnitHero.controller 的动画状态（sway/spin/saw/throw/flipspin），
/// 强化档位（AnimEnhance）通过程序化叠加「速度 / 缩放脉冲 / 描边闪光」实现，不新增动画资源。
/// 由 Chess 持有（Chess.Anim），协程借 Chess 启动，生命周期随单位 GameObject。
/// </summary>
public class UnitAnim
{
    /// <summary>默认静止状态名（强化叠加时用于判断当前是否仍在播动作）</summary>
    private const string IdleAnimState = "idle";
    /// <summary>动作状态退出时间（与 UnitHero.controller 各状态 m_ExitTime 一致，用于估算强化持续时长）</summary>
    private const float AnimEnhanceExitTime = 0.75f;
    /// <summary>强化表现最短时长（秒）</summary>
    private const float AnimEnhanceMinDuration = 0.15f;
    /// <summary>强化触发去重时间（秒），避免多目标结算同帧重复触发</summary>
    private const float AnimEnhanceDebounce = 0.12f;
    /// <summary>缩放脉冲上升段占比（快起慢落）</summary>
    private const float AnimEnhancePulseRise = 0.3f;
    /// <summary>暴击强化速度倍率</summary>
    private const float CritEnhanceSpeed = 1.6f;
    /// <summary>暴击强化缩放峰值</summary>
    private const float CritEnhanceScale = 1.18f;
    /// <summary>概率起效强化速度倍率</summary>
    private const float ProcEnhanceSpeed = 1.3f;
    /// <summary>概率起效强化缩放峰值</summary>
    private const float ProcEnhanceScale = 1.1f;
    /// <summary>特殊模式强化速度倍率</summary>
    private const float SpecialEnhanceSpeed = 1.45f;
    /// <summary>特殊模式强化缩放峰值</summary>
    private const float SpecialEnhanceScale = 1.15f;
    /// <summary>sway 动作强化速度修正（普攻强调力度）</summary>
    private const float SwayEnhanceSpeedRate = 1.1f;
    /// <summary>spin 动作强化速度修正（近战旋转强调力度）</summary>
    private const float SpinEnhanceSpeedRate = 1.15f;
    /// <summary>saw 动作强化速度修正</summary>
    private const float SawEnhanceSpeedRate = 1f;
    /// <summary>throw 动作强化速度修正（远程略收）</summary>
    private const float ThrowEnhanceSpeedRate = 0.95f;
    /// <summary>flipspin 动作强化速度修正</summary>
    private const float FlipspinEnhanceSpeedRate = 1f;
    /// <summary>暴击强化描边闪光色（金）</summary>
    private static readonly Color CritEnhanceColor = new Color(1f, 0.82f, 0.2f, 1f);
    /// <summary>概率起效强化描边闪光色（青）</summary>
    private static readonly Color ProcEnhanceColor = new Color(0.3f, 0.9f, 1f, 1f);
    /// <summary>特殊模式强化描边闪光色（紫）</summary>
    private static readonly Color SpecialEnhanceColor = new Color(0.85f, 0.55f, 1f, 1f);

    /// <summary>单次强化播放的表现参数</summary>
    private struct AnimEnhanceProfile
    {
        public float speed;
        public float scale;
        public Color flashColor;
    }

    private readonly Chess owner;
    private Animator animator;
    private Vector3 baseScale = Vector3.zero;
    private Color baseOutlineColor = Color.white;
    private Coroutine animEnhanceCoroutine;
    private string currentAnimName = "";
    private AnimEnhance activeEnhance = AnimEnhance.None;
    private float lastEnhanceTime = -999f;

    public UnitAnim(Chess owner)
    {
        this.owner = owner;
    }

    /// <summary>初始化：记录基准缩放与描边色（在 Chess.Init 设置完实体尺寸、材质与描边色后调用）</summary>
    public void Init(Color outlineColor)
    {
        baseScale = owner.transform.localScale;
        baseOutlineColor = outlineColor;
    }

    /// <summary>播放动作（可附带强化档位：起手就确定的强化走这里，如概率发动、特殊模式）</summary>
    public void Play(string name, AnimEnhance enhance = AnimEnhance.None)
    {
        if (string.IsNullOrEmpty(name))
            return;
        if (!owner.presentationVisible)
            return;
        var animator = GetAnimator();
        if (animator == null)
            return;

        // 新动作开始：先复位上一段强化表现，再按本次档位播放
        ResetAnimEnhance(animator);
        currentAnimName = name;
        if (enhance == AnimEnhance.None)
        {
            animator.Play(name);
            return;
        }

        var profile = GetAnimEnhanceProfile(name, enhance);
        activeEnhance = enhance;
        lastEnhanceTime = Time.time;
        animator.speed = profile.speed;
        animator.Play(name);
        animEnhanceCoroutine = owner.StartCoroutine(AnimEnhanceRoutine(animator, profile));
    }

    /// <summary>
    /// 命中/触发时才确定的强化播放（普攻暴击、技能暴击/法暴、概率翻倍/触发等）：
    /// 不重播动作，在当前动作上叠加缩放脉冲 + 描边闪光；当前动作仍在播放时同步提速，已播完则只叠加强化表现。
    /// 传入 replayAction 时改为按强化档位重播该动作。
    /// </summary>
    public void PlayEnhance(AnimEnhance enhance, string replayAction = null)
    {
        if (enhance == AnimEnhance.None || !owner.presentationVisible)
            return;
        if (!string.IsNullOrEmpty(replayAction))
        {
            Play(replayAction, enhance);
            return;
        }
        var animator = GetAnimator();
        if (animator == null)
            return;

        // 同一段强化内低档不覆盖高档；短时间去重，避免多目标结算重复触发
        if (animEnhanceCoroutine != null && enhance <= activeEnhance)
            return;
        if (Time.time - lastEnhanceTime < AnimEnhanceDebounce && enhance <= activeEnhance)
            return;

        ResetAnimEnhance(animator);
        activeEnhance = enhance;
        lastEnhanceTime = Time.time;

        var action = string.IsNullOrEmpty(currentAnimName) ? "sway" : currentAnimName;
        var profile = GetAnimEnhanceProfile(action, enhance);
        var stateInfo = animator.GetCurrentAnimatorStateInfo(0);
        var playingAction = !string.IsNullOrEmpty(currentAnimName)
            && !stateInfo.IsName(IdleAnimState) && stateInfo.normalizedTime < 1f;
        if (playingAction)
            animator.speed = profile.speed;
        animEnhanceCoroutine = owner.StartCoroutine(AnimEnhanceRoutine(animator, profile));
    }

    /// <summary>更新 Animator 采样开关：场外停止采样，隐藏时复位进行中的强化表现</summary>
    public void SetPresentationVisible(bool visible)
    {
        var animator = GetAnimator();
        if (animator == null)
            return;
        animator.cullingMode = visible ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullCompletely;
        // 场外隐藏时复位强化表现（速度/缩放/描边），避免恢复镜头时残留
        if (!visible)
            ResetAnimEnhance(animator);
    }

    /// <summary>停止强化表现并复位速度、缩放、描边色</summary>
    public void Reset()
    {
        ResetAnimEnhance(GetAnimator());
    }

    private Animator GetAnimator()
    {
        if (animator == null)
            animator = owner.GetComponent<Animator>();
        return animator;
    }

    /// <summary>停止强化表现协程并复位速度、缩放、描边色</summary>
    private void ResetAnimEnhance(Animator animator)
    {
        if (animEnhanceCoroutine != null)
        {
            owner.StopCoroutine(animEnhanceCoroutine);
            animEnhanceCoroutine = null;
        }
        activeEnhance = AnimEnhance.None;
        if (animator != null)
            animator.speed = 1f;
        if (baseScale != Vector3.zero)
            owner.transform.localScale = baseScale;
        if (owner.material != null && owner.material.HasProperty("_OutlineColor"))
            owner.material.SetColor("_OutlineColor", baseOutlineColor);
    }

    /// <summary>按强化档位叠加缩放脉冲 + 描边闪光，并在动作时长结束后复位速度/缩放/描边</summary>
    private IEnumerator AnimEnhanceRoutine(Animator animator, AnimEnhanceProfile profile)
    {
        var stateInfo = animator != null ? animator.GetCurrentAnimatorStateInfo(0) : default(AnimatorStateInfo);
        var duration = Mathf.Max(AnimEnhanceMinDuration,
            stateInfo.length * AnimEnhanceExitTime / Mathf.Max(0.01f, profile.speed));
        var startScale = baseScale != Vector3.zero ? baseScale : owner.transform.localScale;
        var hasOutline = owner.material != null && owner.material.HasProperty("_OutlineColor");
        var elapsed = 0f;
        while (elapsed < duration)
        {
            var t = elapsed / duration;
            var pulse = t < AnimEnhancePulseRise
                ? Mathf.SmoothStep(0f, 1f, t / AnimEnhancePulseRise)
                : Mathf.SmoothStep(1f, 0f, (t - AnimEnhancePulseRise) / (1f - AnimEnhancePulseRise));
            owner.transform.localScale = startScale * (1f + (profile.scale - 1f) * pulse);
            if (hasOutline)
                owner.material.SetColor("_OutlineColor", Color.Lerp(baseOutlineColor, profile.flashColor, pulse));
            elapsed += Time.deltaTime;
            yield return null;
        }
        owner.transform.localScale = startScale;
        if (hasOutline && owner.material != null)
            owner.material.SetColor("_OutlineColor", baseOutlineColor);
        if (animator != null)
            animator.speed = 1f;
        animEnhanceCoroutine = null;
    }

    /// <summary>按动作与强化档位取表现参数（档位基础值 × 动作速度修正）</summary>
    private static AnimEnhanceProfile GetAnimEnhanceProfile(string action, AnimEnhance enhance)
    {
        float speed;
        float scale;
        Color color;
        switch (enhance)
        {
            case AnimEnhance.Crit:
                speed = CritEnhanceSpeed; scale = CritEnhanceScale; color = CritEnhanceColor; break;
            case AnimEnhance.Proc:
                speed = ProcEnhanceSpeed; scale = ProcEnhanceScale; color = ProcEnhanceColor; break;
            case AnimEnhance.Special:
                speed = SpecialEnhanceSpeed; scale = SpecialEnhanceScale; color = SpecialEnhanceColor; break;
            default:
                return new AnimEnhanceProfile { speed = 1f, scale = 1f, flashColor = Color.white };
        }
        switch (action)
        {
            case "sway": speed *= SwayEnhanceSpeedRate; break;
            case "spin": speed *= SpinEnhanceSpeedRate; break;
            case "saw": speed *= SawEnhanceSpeedRate; break;
            case "throw": speed *= ThrowEnhanceSpeedRate; break;
            case "flipspin": speed *= FlipspinEnhanceSpeedRate; break;
        }
        return new AnimEnhanceProfile { speed = speed, scale = scale, flashColor = color };
    }
}
