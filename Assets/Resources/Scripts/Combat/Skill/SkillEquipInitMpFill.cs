using CommonConfig;

/// <summary>
/// 道具·开局回蓝：战斗开始立即给自身所有有蓝耗的主动技能充能，充能量取 Strength2 键 mpFill，
/// 走 Chess.GainMp 统一入口（受 mpRegen 法力获取加成影响，自动裁剪到各技能上限）。
/// 用于道具技能「开局回蓝」。
/// </summary>
public class SkillEquipInitMpFill : Skill
{
    public SkillEquipInitMpFill(int id, Chess unit) : base(id, unit)
    {
    }

    public override void BattleBegin()
    {
        owner.GainMp(GetStr2("mpFill"));
    }
}
