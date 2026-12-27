using System;

/// <summary>
/// 道具·全能吸血：自身造成的所有伤害（普攻与技能）按 Strength2 键 omniVamp 的比例回复自身生命。
/// 订阅 Chess.OnDamageDealt 静态事件（普攻与技能伤害结算后都会触发）；死亡时退订。
/// 用于道具技能「全能吸血」。
/// </summary>
public class SkillEquipOmniVamp : Skill
{
    private bool subscribed;

    public SkillEquipOmniVamp(int id, Chess unit) : base(id, unit)
    {
    }

    public override void BattleBegin()
    {
        if (!subscribed)
        {
            Chess.OnDamageDealt += OnDamageDealt;
            subscribed = true;
        }
    }

    private void OnDamageDealt(Chess attacker, Chess victim, int damage, int skillId)
    {
        if (!subscribed || attacker != owner || victim == null || victim.playerId == owner.playerId)
            return;
        if (damage <= 0 || owner.hp <= 0)
            return;
        var heal = (int)(damage * GetStr2("omniVamp"));
        if (heal > 0)
            owner.HealTarget(owner, id, heal, false);
    }

    public override void OnDeath()
    {
        if (subscribed)
        {
            Chess.OnDamageDealt -= OnDamageDealt;
            subscribed = false;
        }
    }
}
