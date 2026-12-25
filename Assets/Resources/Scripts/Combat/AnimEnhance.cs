/// <summary>
/// 动作强化播放档位：动作本体仍是 UnitHero.controller 的动画状态（sway/spin/saw/throw/flipspin），
/// 强化档位在播放时由 Chess 叠加「速度 / 缩放脉冲 / 描边闪光」等程序化表现。
/// 数值越大优先级越高（同一次动作只保留最高档，低档不覆盖高档）。
/// </summary>
public enum AnimEnhance
{
    /// <summary>普通播放</summary>
    None = 0,
    /// <summary>概率效果起效（概率技能发动、概率翻倍/追加段、概率触发的羁绊/装备/Buff等）</summary>
    Proc = 1,
    /// <summary>暴击（普攻暴击、技能暴击、法暴）</summary>
    Crit = 2,
    /// <summary>技能特殊模式（引导施法、位移、召唤等）</summary>
    Special = 3,
}
