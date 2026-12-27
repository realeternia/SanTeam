using CommonConfig;

/// <summary>
/// 道具·普攻给自己施加 Buff：普攻命中时给自身施加 SkillConfig.BuffId 配置的 Buff（支持逗号分隔多个），
/// 持续 BuffTime 秒；数值由对应 Buff 脚本从 StrengthBuff1 读取。
/// 配合 StackMode=1 的 Buff（如「快」）可做「每次普攻叠一层、按 BuffTime 逐层过期」的持续攻击叠攻速。
/// 用于道具技能「叠速」。
/// </summary>
public class SkillEquipAttackSelfBuff : Skill
{
    public SkillEquipAttackSelfBuff(int id, Chess unit) : base(id, unit)
    {
    }

    public override void OnAttack(Chess defender, int damage)
    {
        if (defender == null || defender.playerId == owner.playerId)
            return;
        var buffIds = GetSkillBuffIds();
        if (buffIds.Count == 0)
            return;
        foreach (var buffId in buffIds)
            BuffManager.AddBuff(owner, owner, id, buffId, skillCfg.BuffTime);
    }
}
