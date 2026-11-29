/// <summary>
/// 失准 Buff（短名"盲"）：降低攻击方普攻命中率。
/// 数值取施加技能 StrengthBuff1 的 "missRate"（0~1，0.75=75% 落空），
/// 普攻结算时由 Chess.Attack 按该概率直接落空（不触发目标闪避）。
/// </summary>
public class BuffMissRate : Buff
{
    public BuffMissRate(int id, int skillId, Chess caster, Chess target, float lastTime)
     : base(id, skillId, caster, target, lastTime)
    {
    }

    public override void OnAdd(Chess chess, Chess caster)
    {
        base.OnAdd(chess, caster);
        owner.missRate += GetStrBuff("missRate");
    }

    public override void OnRemove(Chess chess)
    {
        owner.missRate -= GetStrBuff("missRate");
        if (owner.missRate < 0f)
            owner.missRate = 0f;
        base.OnRemove(chess);
    }
}
