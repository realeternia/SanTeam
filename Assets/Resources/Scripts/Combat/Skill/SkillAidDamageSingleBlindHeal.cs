using UnityEngine;

/// <summary>
/// 单体伤害 + 失准 + 伤害转治疗飞弹（于吉·妖咒）：
/// 对目标结算伤害并挂 BuffId（失准/盲），随后把伤害的 healShare 比例作为治疗量，
/// 从目标位置发射一颗治疗飞弹，飞向目标附近最近的友方英雄，命中时为其回血（类似折射的表现）。
/// 数值键（Strength2）：healShare（治疗转化比例）、healRange（搜索半径，默认 60）、
/// healMissileEffect（飞弹特效，缺省 MagicBuffBlue）、healMissileSpeed（飞弹速度，缺省用单位导弹速度）。
/// </summary>
public class SkillAidDamageSingleBlindHeal : SkillComDamageSingle
{
    public SkillAidDamageSingleBlindHeal(int id, Chess unit) : base(id, unit)
    {
    }

    protected override void AfterDamage(Chess target, int dmg)
    {
        // 先走基类：苦肉反噬 + BuffId（盲/失准）挂载
        base.AfterDamage(target, dmg);

        var share = GetStr2("healShare");
        if (share <= 0f || dmg <= 0 || target == null)
            return;

        // 伤害的一定比例转化为治疗，寻找目标附近最近的友方英雄
        var heal = Mathf.Max(1, Mathf.RoundToInt(dmg * share));
        var range = GetStr2("healRange", 60f);
        var allies = SelectTargetsWithRules(target.transform.position, range, true, 1, "ally;hero", "nearest");
        if (allies == null || allies.Count == 0)
            return;

        var fx = GetStrKey("healMissileEffect");
        if (string.IsNullOrEmpty(fx))
            fx = "MagicBuffBlue";

        // 治疗飞弹：从受伤目标位置飞向友军，命中时只回血不结算伤害
        WorldManager.Instance.CreateHealMissile(owner, allies[0], target.transform.position, id, heal, fx, GetStr2("healMissileSpeed"), effectTint);
    }
}
