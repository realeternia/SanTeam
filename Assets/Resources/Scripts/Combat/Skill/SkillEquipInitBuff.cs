using CommonConfig;

/// <summary>
/// 道具·开场自身增益：战斗开始时给自己施加 SkillConfig.BuffId 配置的 Buff（支持逗号分隔多个），
/// 持续 BuffTime 秒；数值由对应 Buff 脚本从 StrengthBuff1 语义 key 读取（道具技能不参与英雄品质/法强修正）。
/// 护盾类 Buff 按统一护盾公式写入护盾值（Strength2 键 shield）。
/// 用于闪避（"闪" evade）、法术暴击（"法暴" magicCritChance/magicCritRate）、吸血（"吸" suck）、
/// 增伤（"重" damageUp）、反伤（"反" reflect）、开局护盾（"盾" shield）等道具技能。
/// </summary>
public class SkillEquipInitBuff : Skill
{
    public SkillEquipInitBuff(int id, Chess unit) : base(id, unit)
    {
    }

    public override void BattleBegin()
    {
        var buffIds = GetSkillBuffIds();
        if (buffIds.Count == 0)
            return;
        foreach (var buffId in buffIds)
            ApplyBuffToUnit(owner, buffId);
    }
}
