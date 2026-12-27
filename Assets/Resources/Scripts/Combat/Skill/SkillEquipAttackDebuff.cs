using CommonConfig;

/// <summary>
/// 道具·普攻概率减益：普攻命中时按 SkillConfig.Rate 概率给目标施加 SkillConfig.BuffId 配置的负面 Buff
/// （支持逗号分隔多个，如 "破,慑"），持续 BuffTime 秒；数值由对应 Buff 脚本从 StrengthBuff1 语义 key 读取。
/// Rate=0 表示每次普攻必中（如淬毒飞刀持续掉血）。
/// 用于概率减防（"器破" armorDown）、概率减攻（"器慑" atkDown）、概率减速（"缓" slow/atkSpeed）、
/// 中毒持续掉血（"器毒" dot）等道具技能。
/// </summary>
public class SkillEquipAttackDebuff : Skill
{
    public SkillEquipAttackDebuff(int id, Chess unit) : base(id, unit)
    {
    }

    public override void OnAttack(Chess defender, int damage)
    {
        if (defender == null || defender.playerId == owner.playerId)
            return;
        if (skillCfg.Rate > 0 && SysRandom.Value >= skillCfg.Rate)
            return;

        var buffIds = GetSkillBuffIds();
        if (buffIds.Count == 0)
            return;
        foreach (var buffId in buffIds)
            BuffManager.AddBuff(defender, owner, id, buffId, skillCfg.BuffTime);
    }
}
