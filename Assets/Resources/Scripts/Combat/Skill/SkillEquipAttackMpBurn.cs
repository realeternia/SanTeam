using CommonConfig;

/// <summary>
/// 道具·普攻概率燃蓝：普攻命中时按 SkillConfig.Rate 概率燃烧目标法力，燃烧量取 Strength2 键 mpBurn。
/// 用于道具技能「法力燃烧」。
/// </summary>
public class SkillEquipAttackMpBurn : Skill
{
    public SkillEquipAttackMpBurn(int id, Chess unit) : base(id, unit)
    {
    }

    public override void OnAttack(Chess defender, int damage)
    {
        if (defender == null || defender.playerId == owner.playerId)
            return;
        if (skillCfg.Rate > 0 && SysRandom.Value >= skillCfg.Rate)
            return;
        BurnMpToTarget(defender, GetStr2("mpBurn"));
    }
}
