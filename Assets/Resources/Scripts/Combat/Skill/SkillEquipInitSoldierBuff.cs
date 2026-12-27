using System.Linq;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 道具·军威：战斗开始己方全体士兵（非英雄单位）获得属性加成：
/// 攻击力按 Strength2 键 atkRate 提升、最大生命按 maxHpRate 提升（同步补足对应生命）、护甲按 armor 提升。
/// 用于道具技能「军威」（象鞭）。
/// </summary>
public class SkillEquipInitSoldierBuff : Skill
{
    public SkillEquipInitSoldierBuff(int id, Chess unit) : base(id, unit)
    {
    }

    public override void BattleBegin()
    {
        var atkRate = GetStr2("atkRate");
        var maxHpRate = GetStr2("maxHpRate");
        var armor = (int)GetStr2("armor");
        var count = 0;
        foreach (var s in WorldManager.Instance.GetUnitsMySide(owner.side).Where(x => !x.isHero))
        {
            if (atkRate > 0f)
                s.atk += (int)(s.atk * atkRate);
            if (maxHpRate > 0f)
            {
                var addHp = (int)(s.maxHp * maxHpRate);
                s.maxHp += addHp;
                s.hp += addHp;
            }
            if (armor > 0)
                s.armor += armor;
            count++;
        }
        GameLog.Debug($"军威 武将{owner.heroId} 全组士兵{count}名 攻击+{(int)(atkRate * 100)}% 生命+{(int)(maxHpRate * 100)}% 护甲+{armor}");
    }
}
