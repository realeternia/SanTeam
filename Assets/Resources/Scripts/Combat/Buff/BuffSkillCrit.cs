/// <summary>
/// 技暴（技能可暴击，正面 Buff，短名"技暴"）：状态标记 Buff，本身不产生属性效果。
/// 携带期间技能伤害在 Skill.ApplyDamageModifiers 中按施法者暴击率判定暴击，并享受暴击伤害倍率。
/// 用于道具技能「技能暴击」。
/// </summary>
public class BuffSkillCrit : Buff
{
    public BuffSkillCrit(int id, int skillId, Chess caster, Chess target, float lastTime)
        : base(id, skillId, caster, target, lastTime)
    {
    }
}
