using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 李儒·鸩酒专用（ScriptName = "SkillAidDamageAreaChain"）：
/// 以当前目标为基准点，沿"施法者→目标"方向由近到远依次释放 3 个半径为 Area 的毒泉范围伤害：
/// 落点以目标点为中心、按 Range 均分前后偏移（Range=50 时即 目标点-25、目标点、目标点+25），
/// 每 SummonHitInterval 秒（默认 0.5s）结算一次，对每个落点 Area 范围内最多 TargetCount 名敌人造成法术伤害，
/// 并使其中毒/降低治疗（同一目标本次施放只挂一次 BuffId，避免多段叠加）。
/// 顺发：放完毒泉后施法者可继续移动/普攻，后续毒泉由协程独立结算，施法者死亡则中止。
/// </summary>
public class SkillAidDamageAreaChain : SkillComDamageSingle
{
    /// <summary>未配置 SummonCount 时的默认释放个数</summary>
    private const int DefaultBlastCount = 3;
    /// <summary>未配置 SummonHitInterval 时的默认释放间隔（秒）</summary>
    private const float DefaultBlastInterval = 0.5f;

    public SkillAidDamageAreaChain(int id, Chess unit) : base(id, unit)
    {
    }

    public override bool CheckAidSkill()
    {
        // 单体技能同样走 SelectOnly / SelectFirst（未配 SelectFirst 时沿用当前索敌目标）
        var target = SelectSingleTarget(skillCfg.Range);
        if (target == null)
            return false;
        if (!CheckBurst(target))
            return false;

        owner.PlayerAnim(skillCfg.Action);
        PlaySelfEffect();

        var origin = owner.transform.position;
        var targetPos = target.transform.position;

        // 前方方向：施法者→目标（水平）；两者重合时退化为施法者朝向
        var dir = targetPos - origin;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
            dir = owner.transform.forward;
        dir.y = 0f;
        dir.Normalize();

        // 落点：以目标点为中点，沿前方按 Range 等距分布（count=3、Range=50 → 偏移 -25 / 0 / +25）
        var blastCount = skillCfg.SummonCount > 0 ? skillCfg.SummonCount : DefaultBlastCount;
        var halfSpan = 18;
        var positions = new List<Vector3>(blastCount);
        for (var i = 0; i < blastCount; i++)
        {
            var offset = blastCount > 1 ? Mathf.Lerp(-halfSpan, halfSpan, (float)i / (blastCount - 1)) : 0f;
            var pos = targetPos + dir * offset;
            pos.y = targetPos.y;
            positions.Add(pos);
        }

        GameLog.Debug("鸩酒：" + owner.name + " 依次释放 " + positions.Count + " 段毒泉，单段伤害 " + GetSkillDamage());
        owner.StartCoroutine(DelayBlasts(positions));
        return true;
    }

    private IEnumerator DelayBlasts(List<Vector3> positions)
    {
        var interval = skillCfg.SummonHitInterval > 0f ? skillCfg.SummonHitInterval : DefaultBlastInterval;
        var baseDamage = GetSkillDamage();
        // 同一次施放的多个毒泉对同一目标只挂一次 BuffId，避免"毒/减疗"按段叠加
        var buffed = new HashSet<Chess>();
        for (var i = 0; i < positions.Count; i++)
        {
            if (i > 0)
                yield return new WaitForSeconds(interval);
            // 施法者死亡则中止后续毒泉
            if (owner == null || owner.hp <= 0)
                yield break;

            var pos = positions[i];
            PlayAreaEffect(pos);

            // 每段落点按 SelectOnly / SelectFirst 选（默认敌方，随机取 TargetCount 名）
            var unitsInRange = SelectTargets(pos, skillCfg.Area, false, skillCfg.TargetCount);
            foreach (var unit in unitsInRange)
            {
                // 统一伤害路径：逐目标经 CalcDamage 修正 → 双击 / 直伤 + 命中特效 → 破盾 / 燃蓝 / 击退 / 驱散
                ResolveDamage(unit, baseDamage);
                if (buffed.Add(unit))
                    ApplySkillBuffs(unit);
            }
        }
    }
}
