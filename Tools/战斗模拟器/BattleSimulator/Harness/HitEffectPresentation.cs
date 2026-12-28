// ============================================================
// 战斗模拟器 · HitEffectPresentation 空桩
// 游戏内 HitEffectPresentation 是纯视觉表现组件（命中特效缩放/冲击波/闪光/贴图），模拟器无表现层，
// 仅需满足 Skill 中对 HitEffectPresentation.Apply 的调用，不产生任何行为。
// ============================================================
using CommonConfig;
using UnityEngine;

public class HitEffectPresentation : MonoBehaviour
{
    public static void Apply(GameObject effect, SkillConfig cfg, Color heroTint)
    {
    }
}
