using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 单位索敌：Chess 的目标选择决策集中在此（候选筛选、打分、目标粘性、攻击槽位登记）。
/// 选出的目标写回 Chess.targetChess；移动决策见 UnitMovement。
/// </summary>
public class UnitTargeting
{
    /// <summary>重新索敌间隔(秒)</summary>
    private const float RetargetInterval = 3f;
    /// <summary>参与打分的候选数量上限(先按距离取最近的若干个，再按分数择优)</summary>
    private const int ScoreCount = 3;
    /// <summary>最近敌人不在射程内时的候选扩展范围(米)：取距离 ≤ 最近距离 + 本值 的敌人参与打分</summary>
    private const float CandidateRange = 10f;
    /// <summary>目标切换分差阈值：新目标分数需超过现目标分数 + 本值 才切换，防止分数接近时来回换目标</summary>
    private const float SwitchMargin = 15f;
    /// <summary>目标周围还有空闲攻击槽位时的加分(仅贴身攻击的单位参与)</summary>
    private const float SlotFreeBonus = 25f;
    /// <summary>攻击槽位数量上限：被攻击者周围一圈最多划分的槽位数(按体型可以少于该值)</summary>
    private const int AttackSlotCount = 6;

    private float lastTargetUpdateTime;
    // 查询与打分复用缓冲，避免每 tick 分配
    private readonly List<Chess> unitBuffer = new List<Chess>();
    private readonly List<Chess> enemyBuffer = new List<Chess>();
    private readonly List<(Chess chess, float distance)> targetCandidates = new List<(Chess, float)>();
    private readonly List<(Chess chess, float distance)> targetFiltered = new List<(Chess, float)>();
    private readonly List<(Chess chess, float score)> targetScored = new List<(Chess, float score)>();
    // 本单位的攻击槽位登记表(下标=槽位号，值为占用者，空槽为 null)。
    // 占用者换目标/阵亡后不主动维护，下次访问时清理
    private readonly List<Chess> slotHolders = new List<Chess>();

    /// <summary>是否到下一次重新索敌的时间</summary>
    public bool IsRetargetDue
    {
        get { return Time.time - lastTargetUpdateTime >= RetargetInterval; }
    }

    /// <summary>锁定指定目标(技能用)，并重新开始索敌计时</summary>
    public void LockTarget(Chess unit, Chess target)
    {
        unit.targetChess = target;
        lastTargetUpdateTime = Time.time;
    }

    // 寻找side不等于自己的单位
    public void FindTarget(Chess unit)
    {
        // 记录本次索敌时间，供 IsRetargetDue 按 RetargetInterval 定时重算（否则 3 秒后每 tick 都会重新索敌）
        lastTargetUpdateTime = Time.time;
        if (unit.attackRange == 0)
            return;

        // 混乱：索敌改为最近的己方单位（攻击自己人）
        if (unit.chaosCount > 0)
        {
            FindChaosTarget(unit);
            return;
        }

        // 嘲讽：身上挂着嘲讽 Buff(BuffTaunt) 时强制把嘲讽者(BuffTaunt.caster)作为目标；
        // 嘲讽者已阵亡/已离场则忽略该嘲讽，回落到常规索敌（Buff 由技能 BuffId="嘲" 命中时施加）；
        // 嘲讽者带隐匿(BuffStealth) 时同样忽略（隐匿是嘲讽的反效果，无法被锁定）
        var tauntBuff = unit.GetBuff(CombatConst.TauntBuffId);
        if (tauntBuff != null && tauntBuff.caster != null && tauntBuff.caster.hp > 0
            && !tauntBuff.caster.HasBuff(CombatConst.StealthBuffId))
        {
            unit.targetChess = tauntBuff.caster;
            return;
        }

        // 获取所有敌方单位：range传0表示全地图索敌（单位必须知道远处敌人的位置才能向其推进，近战单位射程近不能因此失去索敌能力）
        WorldManager.Instance.GetEnemyInRange(unit.transform.position, 0, unit.side, enemyBuffer);

        // 收集所有有效目标及其距离（复用缓冲，避免每3秒生成临时 List）
        targetCandidates.Clear();
        foreach (Chess chess in enemyBuffer)
        {
            if (chess == unit || chess == null)
                continue;
            // 隐匿：身上挂着隐匿 Buff 的敌方单位无法被锁定（嘲讽的反效果），直接跳过
            if (chess.HasBuff(CombatConst.StealthBuffId))
                continue;
            float distance = WorldManager.Instance.GetRange(unit.transform.position, chess.transform.position);
            targetCandidates.Add((chess, distance));
        }

        // 组队模式（两大阵营）：优先锁定与自己号位配对的 1v1 对手（1↔2、3↔4、5↔6、7↔8），
        // 配对对手全部阵亡/隐匿后再回落到其他号位的敌人
        if (WorldManager.Instance.MapRule == 1)
        {
            bool hasPaired = false;
            for (int i = 0; i < targetCandidates.Count; i++)
            {
                if ((targetCandidates[i].chess.side + 1) / 2 == (unit.side + 1) / 2)
                {
                    hasPaired = true;
                    break;
                }
            }
            if (hasPaired)
            {
                int write = 0;
                for (int i = 0; i < targetCandidates.Count; i++)
                {
                    var candidate = targetCandidates[i];
                    if ((candidate.chess.side + 1) / 2 == (unit.side + 1) / 2)
                        targetCandidates[write++] = candidate;
                }
                targetCandidates.RemoveRange(write, targetCandidates.Count - write);
            }
        }

        // 如果没有有效目标，直接返回
        if (targetCandidates.Count == 0)
        {
            unit.targetChess = null;
            return;
        }

        // 按距离排序
        targetCandidates.Sort((a, b) => a.distance.CompareTo(b.distance));

        // 获取最近单位的距离
        float nearestDistance = targetCandidates[0].distance;
        // 判定"射程内"同样叠加双方占位半径，与 CheckInAttackRange 的命中口径保持一致
        float nearestReach = unit.attackRange + unit.UnitRadius + targetCandidates[0].chess.UnitRadius;

        targetFiltered.Clear();
        if (nearestDistance <= nearestReach)
        {
            // 有射程内的，就继续找一个射程内的
            float reach = unit.attackRange + unit.UnitRadius;
            for (int i = 0; i < targetCandidates.Count; i++)
            {
                var candidate = targetCandidates[i];
                if (candidate.distance <= reach + candidate.chess.UnitRadius)
                    targetFiltered.Add(candidate);
            }
        }
        else
        {
            float limit = nearestDistance + CandidateRange;
            for (int i = 0; i < targetCandidates.Count; i++)
            {
                var candidate = targetCandidates[i];
                if (candidate.distance <= limit)
                    targetFiltered.Add(candidate);
            }
        }

        // 如果筛选后不足3个，则取全部；只对前3个打分
        int takeCount = Mathf.Min(ScoreCount, targetFiltered.Count);
        bool useSlots = UsesAttackSlots(unit);
        float currentScore = float.NegativeInfinity;
        targetScored.Clear();
        for (int i = 0; i < takeCount; i++)
        {
            var candidate = targetFiltered[i];
            float score = CalculateTargetScore(candidate.chess);
            // 攻击槽位：需贴身攻击的单位优先选择周围还有空位的敌人，避免全员挤在同一个敌人正面
            if (useSlots && candidate.chess.GetFreeAttackSlotCount(unit) > 0)
                score += SlotFreeBonus;
            if (candidate.chess == unit.targetChess)
                currentScore = score;
            targetScored.Add((candidate.chess, score));
        }

        // 按分数降序排序
        targetScored.Sort((a, b) => b.score.CompareTo(a.score));

        // 目标粘性：现目标仍在候选中且分数与新目标接近时保持不变，避免在分数相近的敌人之间来回切换
        Chess best = targetScored[0].chess;
        if (currentScore > float.NegativeInfinity && targetScored[0].score - currentScore < SwitchMargin)
            best = unit.targetChess;

        unit.targetChess = best;
    }

    /// <summary>是否使用攻击槽位：需要贴身攻击(攻击距离低于近战上限)的单位适用，远程单位不适用</summary>
    public static bool UsesAttackSlots(Chess unit)
    {
        return unit.attackRange < CombatConst.MeleeRange;
    }

    /// <summary>本单位周围还剩多少个空闲攻击槽位(按攻击者的体型计算槽位容量)</summary>
    public int GetFreeAttackSlotCount(Chess unit, Chess attacker)
    {
        CleanSlotHolders(unit);
        int occupied = 0;
        foreach (var holder in slotHolders)
        {
            if (holder != null)
                occupied++;
        }
        return Mathf.Max(0, SlotCapacity(unit, attacker) - occupied);
    }

    /// <summary>
    /// 为攻击者分配本单位周围的攻击槽位并返回槽位世界坐标：优先取离攻击者方向最近、未被占用且没被墙占用的空槽。
    /// 槽位已满或全部被墙占用时返回 false，由调用方退回为直接走向本单位中心。
    /// </summary>
    public bool TryGetAttackSlot(Chess unit, Chess attacker, out Vector3 pos)
    {
        pos = Vector3.zero;
        CleanSlotHolders(unit);
        int capacity = SlotCapacity(unit, attacker);
        // 已登记过槽位的攻击者直接复用原槽位：攻击中的单位每 tick 都会调用登记，
        // 若重新按角度挑空槽会一人占两个槽，而且没必要重复查邻居
        for (int i = 0; i < slotHolders.Count && i < capacity; i++)
        {
            if (slotHolders[i] != attacker)
                continue;
            var held = unit.transform.position + SlotDirection(i, capacity) * SlotRing(unit, attacker);
            held.y = attacker.transform.position.y;
            pos = held;
            return true;
        }

        int occupiedMask = 0;
        for (int i = 0; i < slotHolders.Count && i < capacity; i++)
        {
            if (slotHolders[i] != null && slotHolders[i] != attacker)
                occupiedMask |= 1 << i;
        }

        // 攻击者相对本单位的方向角，用于挑选最近的空槽
        var offset = attacker.transform.position - unit.transform.position;
        offset.y = 0f;
        float angle = offset.sqrMagnitude > 0.01f ? Mathf.Atan2(offset.z, offset.x) * Mathf.Rad2Deg : 0f;

        // 槽位点占位检查只需查一次：以本单位为中心，半径覆盖整圈槽位 + 可能压在槽位上的邻居
        float ring = SlotRing(unit, attacker);
        WorldManager.Instance.GetUnitsInRangeAll(unit.transform.position,
            ring + CombatConst.UnitSpacingQueryMeters, attacker.side, unitBuffer);

        // 按与攻击者方向的夹角从小到大逐个尝试，取第一个可用空槽
        int triedMask = 0;
        for (int n = 0; n < capacity; n++)
        {
            int slot = -1;
            float bestDiff = float.MaxValue;
            for (int i = 0; i < capacity; i++)
            {
                if ((triedMask & (1 << i)) != 0)
                    continue;
                float diff = Mathf.Abs(Mathf.DeltaAngle(angle, i * 360f / capacity));
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    slot = i;
                }
            }
            triedMask |= 1 << slot;
            if ((occupiedMask & (1 << slot)) != 0)
                continue;

            var slotPos = unit.transform.position + SlotDirection(slot, capacity) * ring;
            slotPos.y = attacker.transform.position.y;
            if (WorldManager.Instance.CheckPositionBlocked(attacker, slotPos))
                continue;
            // 槽位点被别的单位占住则换下一个空槽：两个单位贴得近时，一方的槽位点会落在另一方身上
            if (IsSlotPosBlocked(unit, attacker, slotPos))
                continue;

            while (slotHolders.Count <= slot)
                slotHolders.Add(null);
            slotHolders[slot] = attacker;
            pos = slotPos;
            return true;
        }
        return false;
    }

    // 槽位点是否已被其他单位占住：距离小于"对方半径 + 攻击者半径"就站不下(会互相顶着)
    private bool IsSlotPosBlocked(Chess unit, Chess attacker, Vector3 slotPos)
    {
        foreach (var other in unitBuffer)
        {
            if (other == null || other == unit || other == attacker || other.hp <= 0 || other.isShadow)
                continue;
            Vector3 offset = slotPos - other.transform.position;
            offset.y = 0f;
            if (offset.magnitude < other.UnitRadius + attacker.UnitRadius)
                return true;
        }
        return false;
    }

    // 混乱：在己方存活单位中选最近的作为攻击目标
    private void FindChaosTarget(Chess unit)
    {
        WorldManager.Instance.GetUnitsInRangeAll(unit.transform.position, 0, unit.side, unitBuffer);
        var allUnits = unitBuffer;
        Chess nearest = null;
        float nearestDist = float.MaxValue;
        foreach (var other in allUnits)
        {
            if (other == null || other == unit || other.hp <= 0 || other.side != unit.side)
                continue;
            float d = WorldManager.Instance.GetRange(unit.transform.position, other.transform.position);
            if (d < nearestDist)
            {
                nearestDist = d;
                nearest = other;
            }
        }
        unit.targetChess = nearest;
    }

    // 计算目标分数
    private static float CalculateTargetScore(Chess target)
    {
        float score = target.isHero ? 10 : 30;

        // 生命值权重（生命值越低分数越高）
        var targetHpRate = (float)target.hp / target.maxHp;
        if (targetHpRate < 0.5f)
            score += (0.5f - targetHpRate) * 100f + 10;

        return score;
    }

    // 槽位容量：一圈周长 ÷ 单个攻击者占用的弧长(攻击者直径 + 间距余量)，上限 AttackSlotCount
    private static int SlotCapacity(Chess unit, Chess attacker)
    {
        float arc = attacker.UnitRadius * 2f + CombatConst.UnitSpacingPadding;
        return Mathf.Clamp(Mathf.FloorToInt(2f * Mathf.PI * SlotRing(unit, attacker) / arc), 1, AttackSlotCount);
    }

    // 槽位到本单位中心的距离：双方占位半径之和 + 间距余量(仍在贴身攻击距离内)
    private static float SlotRing(Chess unit, Chess attacker)
    {
        return unit.UnitRadius + attacker.UnitRadius + CombatConst.UnitSpacingPadding;
    }

    private static Vector3 SlotDirection(int slot, int capacity)
    {
        float rad = slot * 2f * Mathf.PI / capacity;
        return new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
    }

    // 清理失效的槽位占用：已阵亡、或攻击目标已不是本单位的攻击者
    private void CleanSlotHolders(Chess unit)
    {
        for (int i = 0; i < slotHolders.Count; i++)
        {
            var holder = slotHolders[i];
            if (holder != null && (holder.hp <= 0 || holder.targetChess != unit))
                slotHolders[i] = null;
        }
    }
}
