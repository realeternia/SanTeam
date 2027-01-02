using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 单位移动：Chess 的移动决策与位置修正集中在此（转向移动、直行/包抄/挤人、单位间距松弛、叛逃后退）。
/// 只做位置决策与 x/z 位移，不负责索敌(见 UnitTargeting)与动画。
/// </summary>
public class UnitMovement
{
    /// <summary>每 tick 步长系数：步长 = 移速 × 本值(逻辑 tick 固定间隔)</summary>
    private const float TickStep = 0.05f;
    /// <summary>到达途经点的判定系数：与途经点的距离 ≤ 移速 × 本值 即视为到达</summary>
    private const float ArriveRange = 0.1f;
    /// <summary>方向走不通的最低步长比例：削掉间距后剩余位移低于 步长 × 本值 视为该方向走不通</summary>
    private const float MinStepRate = 0.3f;
    /// <summary>挤推位移占正常步长的比例：单次挤推只前进一小段，形成"慢慢挤"的效果</summary>
    private const float PushStepRate = 0.4f;
    /// <summary>挤推方向走不通的最低步长比例</summary>
    private const float PushMinStepRate = 0.5f;
    /// <summary>挤推方向与"自身→目标"方向的最小夹角余弦：低于本值说明是把单位推离目标，不执行</summary>
    private const float PushTargetAlign = 0.2f;
    /// <summary>已移动单位只校正重叠深度超过该值的叠点(米)：普通贴边由移动步长限制接管，避免重复施加</summary>
    private const float MovedOverlap = 1f;
    /// <summary>卡死超时(秒)：连续走不出有效位移超过该时长后启用兜底(先放宽包抄角度，最后允许短距离后退)</summary>
    private const float StuckTimeout = 0.5f;
    /// <summary>卡死兜底依次放宽的包抄角度(度，相对前进方向左右各试一次；常规包抄为 ±45°)</summary>
    private static readonly float[] StuckWideAngles = { 65f, 90f };
    /// <summary>卡死兜底最后允许的短距离后退步长比例(相对正常步长)</summary>
    private const float StuckBackstepRate = 0.6f;

    private Vector3? moveDest;
    // 上次短程寻路重规划时间(移动目标远距离变化大，定期重算途经点)
    private float moveDestPlanTime = -1f;
    // 单位侧向错位方向(±1，按id奇偶分边)：拥挤时叠加横向分量打散同向队列，独行不偏移
    private float laneBias = 1f;
    // 挤人：后方单位本 tick 传来的前推方向(被推单位处理完即清零；顺序不同最多延后一帧)
    private Vector3 pendingPush;
    // 本 tick 是否已通过寻路移动过(已移动的单位只做重度叠点校正)
    private bool movedThisTick;
    // 当前途经点是否为攻击槽位：是则移动时与自身目标也保持间距，贴着目标侧身绕到槽位
    private bool slotGoal;
    // 卡死计时起点：连续走不出有效位移的起始时间(-1=未卡住，成功移动后清零)
    private float stuckSince = -1f;

    private readonly List<Chess> nearUnitsBuffer = new List<Chess>();
    private readonly List<Chess> enemyBuffer = new List<Chess>();

    /// <summary>单位初始化/重置：按 id 设定侧向错位方向，并清空移动状态</summary>
    public void Reset(int id)
    {
        laneBias = id % 2 == 0 ? 1f : -1f;
        moveDest = null;
        pendingPush = Vector3.zero;
        stuckSince = -1f;
    }

    /// <summary>每 tick 开始：清除"本 tick 已移动"标记</summary>
    public void BeginTick()
    {
        movedThisTick = false;
    }

    /// <summary>按当前目标移动：重规划途经点后直行，被挡时依次尝试左右包抄，都走不通则请前方同阵营单位让位；
    /// 停住超时后放宽包抄角度，仍走不通则允许短距离后退</summary>
    public void MoveTowardsTarget(Chess unit)
    {
        if (unit.noMoveCount > 0 || unit.moveSpeed == 0)
            return;

        // 短程寻路重规划：无目的地/到达途经点/定期重算，绕墙取下一格
        float now = Time.time;
        if (moveDest == null
            || now - moveDestPlanTime >= CombatConst.MoveReplanInterval
            || WorldManager.Instance.GetRange(unit.transform.position, moveDest.Value) <= unit.moveSpeed * ArriveRange)
        {
            ReplanMoveDest(unit);
        }

        if (moveDest == null)
            return;

        // 基础移动方向：朝向途经点(直线通畅时途经点即目标位置)
        Vector3 moveDir = moveDest.Value - unit.transform.position;
        moveDir.y = 0;
        float dist = moveDir.magnitude;
        if (dist < 0.01f)
            return;
        moveDir /= dist;

        // 互斥力：与周围过近的单位互相推开(目标除外)，防止贴脸黏住、顺势绕人
        float step = unit.moveSpeed * TickStep;
        // 邻居本 tick 只查一次：互斥力与直行/两侧包抄三个候选共用(同一 tick 内其他单位位置不变)
        RefreshNearUnits(unit, step);
        Vector3 separation = ComputeSeparationPush(unit);
        if (separation.sqrMagnitude > 0.0001f)
        {
            // 只保留侧向分量：去掉与前进方向相反的推力，否则被前方单位顶住时会被反复推回
            float backward = Vector3.Dot(separation, moveDir);
            if (backward < 0f)
                separation -= moveDir * backward;
            if (separation.sqrMagnitude > 0.0001f)
                moveDir = (moveDir + separation).normalized;
        }

        // 侧向错位：拥挤(存在互斥力)时叠加横向分量，打散同向队列；独行时不偏移
        Vector3 lateral = Vector3.Cross(Vector3.up, moveDir) * laneBias
            * CombatConst.MoveLaneBias * Mathf.Min(separation.magnitude, 1f);
        moveDir = (moveDir + lateral).normalized;

        // 直行优先：直行被单位/墙挡住时再考虑包抄(不往后方绕，太远)
        Vector3 sideDir = Vector3.Cross(Vector3.up, moveDir) * laneBias;
        float minStep = step * MinStepRate;
        Vector3 delta;
        Chess blocker;
        // 直行→左右包抄→挤人：直行被单位/墙挡住时先试固定侧向偏好一侧、失败再试另一侧。
        // 试过"按两侧实时空隙择优(选能走更远的一侧)"，但空隙依赖其他单位当前占位，
        // 后更新的单位总被挤到剩下那侧，镜像阵容实测出现 2:8 的阵营偏差，故保留固定偏好
        bool moved = TryGetStepDelta(unit, moveDir * step, minStep, slotGoal, out delta, out blocker)
            || TryGetStepDelta(unit, (moveDir + sideDir).normalized * step, minStep, slotGoal, out delta, out _)
            || TryGetStepDelta(unit, (moveDir - sideDir).normalized * step, minStep, slotGoal, out delta, out _);

        if (!moved)
        {
            if (stuckSince < 0f)
                stuckSince = Time.time;
            // 卡死兜底：停住超时后依次放宽包抄角度，仍走不通则允许短距离后退(避免被围死原地不动)
            if (Time.time - stuckSince >= StuckTimeout)
            {
                for (int i = 0; i < StuckWideAngles.Length && !moved; i++)
                {
                    float angle = StuckWideAngles[i] * Mathf.Deg2Rad;
                    moved = TryGetStepDelta(unit, RotateY(moveDir, angle) * step, minStep, slotGoal, out delta, out _)
                        || TryGetStepDelta(unit, RotateY(moveDir, -angle) * step, minStep, slotGoal, out delta, out _);
                }
                if (!moved)
                {
                    float backStep = step * StuckBackstepRate;
                    moved = TryGetStepDelta(unit, -moveDir * backStep, minStep * StuckBackstepRate, true, out delta, out _);
                }
            }
        }

        if (moved)
        {
            stuckSince = -1f;
            unit.transform.position += delta;
            movedThisTick = true;
            return;
        }

        // 前后左右都被堵死：向正前方同阵营单位传递挤推(由它自行判断前方是否有空隙，有空隙才慢慢前移)
        if (blocker != null && blocker.side == unit.side)
            blocker.RequestPush(moveDir);
    }

    // 绕 y 轴旋转水平方向(弧度，逆时针为正)
    private static Vector3 RotateY(Vector3 dir, float rad)
    {
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        return new Vector3(dir.x * cos + dir.z * sin, 0f, -dir.x * sin + dir.z * cos);
    }

    /// <summary>
    /// 挤推请求：后方单位被堵住且两侧都绕不过去时调用，请前方单位往前让位。
    /// 这里只记录前推方向，实际位移由被推单位在 ApplyPush 中判断"前方是否有空隙"后执行。
    /// </summary>
    public void RequestPush(Vector3 dir)
    {
        dir.y = 0;
        if (dir.sqrMagnitude < 0.0001f)
            return;
        pendingPush = dir.normalized;
    }

    // 挤人：被后方单位顶着时，前方有空隙就慢慢往前挤让位(近战已贴脸/前方无空隙则不动)
    public void ApplyPush(Chess unit)
    {
        Vector3 pushDir = pendingPush;
        pendingPush = Vector3.zero;
        if (pushDir.sqrMagnitude < 0.0001f)
            return;
        // 自己本 tick 已经在走的单位不需要被推(避免叠加加速)，只挤站在原地不动的单位
        if (movedThisTick)
            return;
        // 眩晕/引导/空中/强制位移/静止单位不响应挤推
        if (unit.noActionCount > 0 || unit.castingSkillId > 0 || unit.isJumping || unit.noMoveCount > 0
            || unit.moveSpeed <= 0f || unit.isDummy)
            return;

        // 只能往自身目标方向挤：否则会被挤出射程/推离目标后再自己走回来，形成来回晃
        var target = unit.targetChess;
        if (target != null && target.hp > 0)
        {
            Vector3 toTarget = target.transform.position - unit.transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.0001f && Vector3.Dot(pushDir, toTarget.normalized) < PushTargetAlign)
                return;
        }

        // 慢慢挤：单次挤推位移只有正常移动步长的一小段；挤推连自身目标也算间距，不会把单位挤进对方身体
        float step = unit.moveSpeed * TickStep * PushStepRate;
        RefreshNearUnits(unit, step);
        if (!TryGetStepDelta(unit, pushDir * step, step * PushMinStepRate, true, out var delta, out _))
            return;
        unit.transform.position += delta;
        movedThisTick = true;
    }

    // 叛逃后退：朝初始位置直线移动（不寻路），踩墙则本次不动
    public void MoveBackToSpawn(Chess unit)
    {
        if (unit.moveSpeed <= 0f)
            return;
        Vector3 dir = unit.spawnPosition - unit.transform.position;
        dir.y = 0f;
        float dist = dir.magnitude;
        if (dist < 0.05f)
            return;
        dir /= dist;
        Vector3 next = unit.transform.position + dir * unit.moveSpeed * TickStep;
        if (WorldManager.Instance.CheckPositionBlocked(unit, next))
            return;
        unit.transform.position = next;
        movedThisTick = true;
    }

    // 单位间距松弛(位置级硬约束)：与过近单位沿连线各退一步(本方法负责自身那一半)，
    // 每 tick 执行，覆盖射程内/引导/眩晕/被位移后等所有状态，避免单位围拢成一坨或位移后叠点。
    // minOverlap：只处理重叠深度超过该值的邻居(本 tick 已移动的单位传 MovedOverlap，仅校正瞬移/位移后的重度叠点，
    // 普通贴边接触已由移动步长限制接管，避免重复施加)
    public void ResolveUnitSpacing(Chess unit)
    {
        // 静止召唤物(法术场等 moveSpeed=0)、影子不参与；被强制位移中(noMoveCount>0)交由位移协程控制，避免互相打架
        if (unit.moveSpeed <= 0 || unit.isShadow || unit.noMoveCount > 0)
            return;
        float minOverlap = movedThisTick ? MovedOverlap : 0f;

        var self = unit.transform.position;
        var queryRange = Mathf.Max(CombatConst.UnitSpacingQueryMeters, unit.UnitRadius * 2f + CombatConst.UnitSpacingPadding);
        WorldManager.Instance.GetUnitsInRangeAll(self, queryRange, unit.side, nearUnitsBuffer);
        var nearUnits = nearUnitsBuffer;
        Vector3 push = Vector3.zero;
        foreach (var other in nearUnits)
        {
            if (other == unit || other.hp <= 0 || other.isShadow || other.moveSpeed <= 0)
                continue;
            // 与自身目标(及以自身为目标的单位)不互斥：否则会被推出攻击距离，来回抖动
            if (other == unit.targetChess || other.targetChess == unit)
                continue;

            Vector3 offset = self - other.transform.position;
            offset.y = 0;
            float dist = offset.magnitude;
            float minDist = unit.UnitRadius + other.UnitRadius + CombatConst.UnitSpacingPadding;
            if (dist >= minDist || minDist - dist < minOverlap)
                continue;
            // 完全重合时按 id 奇偶分边给一个固定方向，避免除零且能分开
            if (dist < 0.01f)
                offset = new Vector3(laneBias, 0f, 0f);
            push += offset.normalized * ((minDist - dist) * 0.5f);
        }

        if (push.sqrMagnitude < 0.0001f)
            return;
        // 挤向目标和"被队友往目标方向挤"的分量要剔除：目标对不参与互斥，
        // 若放任这个分量，身后队友会把前方单位一路挤进目标身体里
        var target = unit.targetChess;
        if (target != null && target.hp > 0)
        {
            Vector3 toTarget = target.transform.position - self;
            toTarget.y = 0f;
            float len = toTarget.magnitude;
            if (len > 0.0001f)
            {
                toTarget /= len;
                float along = Vector3.Dot(push, toTarget);
                if (along > 0f)
                    push -= toTarget * along;
            }
        }
        if (push.sqrMagnitude < 0.0001f)
            return;
        // 限制单 tick 位移，逐步推开，避免瞬移抖动
        if (push.magnitude > CombatConst.UnitSpacingMaxStep)
            push = push.normalized * CombatConst.UnitSpacingMaxStep;

        Vector3 next = self + push;
        if (WorldManager.Instance.CheckPositionBlocked(unit, next))
            return; // 推开方向踩墙则本次不动，等下次重规划
        unit.transform.position = next;
    }

    // 短程寻路重规划：朝目标绕墙取下一个途经点；直线通畅则直接朝目标。
    // 贴身攻击的单位优先走向自己被分配的攻击槽位，从不同方向围住目标
    private void ReplanMoveDest(Chess unit)
    {
        moveDestPlanTime = Time.time;
        slotGoal = false;

        // 隐匿期间：移动到离自己最远的敌方单位身后，再外推自身攻击射程（深入敌后偷袭，落点被挡则回退到该单位位置）
        if (unit.HasBuff(CombatConst.StealthBuffId) && TryGetStealthMoveDest(unit, out var stealthDest))
        {
            moveDest = stealthDest;
            return;
        }

        var target = unit.targetChess;
        Vector3 goal = target.transform.position;
        if (UnitTargeting.UsesAttackSlots(unit) && target.TryGetAttackSlot(unit, out var slotPos))
        {
            goal = slotPos;
            slotGoal = true;
        }

        var wp = WorldManager.Instance.FindMoveWaypoint(unit.transform.position, goal);
        if (wp.HasValue)
        {
            var p = wp.Value;
            p.y = unit.transform.position.y;
            moveDest = p;
        }
        else
        {
            // 直线通畅(或无法寻路时直接朝目标)，由踩墙校验兜底
            moveDest = goal;
        }
    }

    /// <summary>
    /// 隐匿移动目的点：取全地图离自身最远的存活敌方单位，目的点 = 该单位位置 + 沿"自身→该单位"方向外推自身攻击射程。
    /// 落点踩墙时回退到该单位位置；找不到敌人返回 false。
    /// </summary>
    private bool TryGetStealthMoveDest(Chess unit, out Vector3 dest)
    {
        dest = Vector3.zero;
        WorldManager.Instance.GetEnemyInRange(unit.transform.position, 0, unit.side, enemyBuffer);
        var enemies = enemyBuffer;
        Chess farthest = null;
        float farthestDist = -1f;
        foreach (var e in enemies)
        {
            if (e == null || e.hp <= 0)
                continue;
            float d = WorldManager.Instance.GetRange(unit.transform.position, e.transform.position);
            if (d > farthestDist)
            {
                farthestDist = d;
                farthest = e;
            }
        }
        if (farthest == null)
            return false;

        var dir = farthest.transform.position - unit.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
            return false;

        var farPos = farthest.transform.position;
        var target = farPos + dir.normalized * unit.attackRange;
        target.y = unit.transform.position.y;
        dest = WorldManager.Instance.CheckPositionBlocked(unit, target) ? farPos : target;
        dest.y = unit.transform.position.y;
        return true;
    }

    // 刷新邻居列表：每 tick 只查一次，供互斥力与直行/包抄候选共用。
    // 查询半径取各用途的最大值(含本 tick 步长)，多扫到的单位在后面按间距阈值过滤，不影响判定
    private void RefreshNearUnits(Chess unit, float step)
    {
        var queryRange = Mathf.Max(CombatConst.UnitSpacingQueryMeters,
            unit.UnitRadius * 2f + CombatConst.UnitSpacingPadding + step);
        WorldManager.Instance.GetUnitsInRangeAll(unit.transform.position, queryRange, unit.side, nearUnitsBuffer);
    }

    // 计算某个方向的移动步长：按前方单位的最小间距收紧，只削掉"朝对方推进"的分量、保留切向分量(可贴着对方侧身绕行)；
    // 收得太狠(<minStep)或下一位置踩墙都视为走不通，返回 false。
    // includeTarget=true 时连自身目标/以自身为目标的单位也参与收紧(挤推、走向攻击槽位用：不能把单位挤进对方身体)。
    // 注意：邻居列表由调用方先 RefreshNearUnits 填好，本方法不再自行查询(避免同一 tick 重复扫全单位)
    private bool TryGetStepDelta(Chess unit, Vector3 dir, float minStep, bool includeTarget, out Vector3 delta, out Chess blocker)
    {
        delta = dir;
        blocker = null;
        float step = dir.magnitude;
        if (step < 0.0001f)
            return false;

        var pos = unit.transform.position;
        float removedMax = 0f;
        foreach (var other in nearUnitsBuffer)
        {
            if (other == unit || other.hp <= 0 || other.isShadow)
                continue;
            // 与自身目标/以自身为目标的单位、完全重合的单位不做间距收紧(与 ResolveUnitSpacing 的豁免一致，
            // 否则被顶住又没人能推开，会永久卡死)
            if (!includeTarget && (other == unit.targetChess || other.targetChess == unit))
                continue;
            Vector3 offset = other.transform.position - pos;
            offset.y = 0f;
            float dist = offset.magnitude;
            if (dist < 0.01f)
                continue;
            float minDist = unit.UnitRadius + other.UnitRadius + CombatConst.UnitSpacingPadding;
            float gap = dist - minDist;
            Vector3 u = offset / dist;
            float along = Vector3.Dot(delta, u);
            if (along <= 0f || gap >= along)
                continue;
            float allowed = Mathf.Max(0f, gap);
            delta -= u * (along - allowed);
            if (along - allowed > removedMax)
            {
                removedMax = along - allowed;
                blocker = other;
            }
        }

        if (delta.magnitude < minStep)
            return false;
        if (WorldManager.Instance.CheckPositionBlocked(unit, pos + delta))
            return false;
        return true;
    }

    // 互斥力：与周围过近的单位互相推开(目标除外)，防止贴脸黏住导致移动卡死。
    // 使用调用方已刷新好的邻居列表，不再自行查询
    private Vector3 ComputeSeparationPush(Chess unit)
    {
        Vector3 push = Vector3.zero;
        var nearUnits = nearUnitsBuffer;
        foreach (var other in nearUnits)
        {
            if (other == unit || other == unit.targetChess || other.hp <= 0 || other.isShadow)
                continue;
            Vector3 offset = unit.transform.position - other.transform.position;
            offset.y = 0;
            float dist = offset.magnitude;
            // 间距阈值按双方占位半径计算（与 ResolveUnitSpacing 的最小中心距同一口径）
            float minDist = unit.UnitRadius + other.UnitRadius + CombatConst.UnitSpacingPadding;
            if (dist < 0.01f || dist >= minDist)
                continue;
            // 同阵营：恒定强推力(>1 压住前进意图)，防止跟屁股堆叠黏住；
            // 敌方(非目标)：线性衰减推开，顺滑擦身而过
            float strength = other.side == unit.side
                ? CombatConst.MoveSeparationAllyForce
                : CombatConst.MoveSeparationForce * (1f - dist / minDist);
            push += offset / dist * strength;
        }
        return push;
    }
}
