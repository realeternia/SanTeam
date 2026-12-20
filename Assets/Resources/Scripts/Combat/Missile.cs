using System;
using System.Collections;
using System.Collections.Generic;
using CommonConfig;
using UnityEngine;
using UnityEngine.UI;


public class Missile : MonoBehaviour
{
    public Chess owner;
    public string effectName;
    /// <summary>英雄技能专有色（alpha=0 表示不染色）：技能弹道按该色染导弹本体与命中特效</summary>
    public Color heroTint;
    /// <summary>命中特效名：即导弹特效名（effectName），命中时经 EffectConfig 解析该条目的 EffPath 播放命中特效</summary>
    private string hitEffectName;

    private float size;

    public int skillId;
    public int skillDamage;
    /// <summary>治疗飞弹的治疗量（&gt;0 时命中改为给目标回血，不结算伤害）</summary>
    public int healAmount;
    /// <summary>治疗飞弹命中回调（可空）：配置后由回调自行结算治疗与特效，导弹不再执行默认回血（治疗链用）</summary>
    public Action<Chess> onHealHit;
    /// <summary>命中结算时传给 OnSkillDamaged 的伤害标签（空=普通伤害；折射飞弹传 Refract 标记为派生伤害）</summary>
    public string hurtTag = "";
    /// <summary>每目标伤害倍率回调（可空）：命中单个目标时按该目标计算伤害系数，用于"对特定目标伤害翻倍"类技能（如飞斧对带盾目标）</summary>
    public Func<Chess, float> perTargetDamageMulti;

    /// <summary>每目标命中回调（可空）：命中单个目标结算伤害后调用，用于给命中目标施加额外效果（如惊雷挂减速）</summary>
    public Action<Chess> perTargetOnHit;

    /// <summary>同波共享已命中集合（可空）：同一波同时发射的多发导弹共用一份，目标被本波任一导弹命中后其余导弹跳过，保证同一波内每目标只结算一次</summary>
    public HashSet<Chess> sharedHitTargets;

    // 命中检测复用列表：弹道飞行期间每个检测点查询一次，避免重复分配
    private readonly List<Chess> detectBuffer = new List<Chess>();

    // ---- 纯表现组件参数（对应 SkillTemplateComponentConfig「弹道放大50%/100%」「弹道残影」「弹道空气扰动」） ----
    /// <summary>飞弹缩放倍率键（Strength2）：1.5=放大50%，2=放大100%，未配=1</summary>
    private const string ScaleRateKey = "missileScaleRate";
    /// <summary>3 重残影标记（TargetType）</summary>
    private const string AfterimageFlag = "missileAfterimage";
    /// <summary>空气扰动标记（TargetType）</summary>
    private const string DistortFlag = "missileDistort";
    /// <summary>左右扭动标记（TargetType）</summary>
    private const string WiggleFlag = "missileWiggle";
    /// <summary>双生标记（TargetType）：左右各一个模型，共 2 个</summary>
    private const string TwinFlag = "missileTwin";
    /// <summary>三生标记（TargetType）：原模型居中 + 左右各一个，共 3 个</summary>
    private const string TripleFlag = "missileTriple";
    /// <summary>弹道旋转标记（TargetType）：双生/三生绕飞行中心公转，单发绕飞行轴自转</summary>
    private const string OrbitFlag = "missileOrbit";

    public void Init(Chess sourceChess, float size, string effectName, Color heroTint = default(Color))
    {
        this.effectName = effectName;
        hitEffectName = effectName;
        owner = sourceChess;
        this.size = size;
        this.heroTint = heroTint;
    }

    // 通过 EffectConfig 解析导弹资源路径（相对 Resources）：配置存省略 Prefabs/ 前缀的路径，这里统一补全；
    // 优先取配置的导弹路径，缺失回退特效路径，再回退 Prefabs/Missile 目录
    private static string ResolveMissilePath(string effectName)
    {
        if (!string.IsNullOrEmpty(effectName))
        {
            var cfg = EffectConfig.GetConfigByName(effectName);
            if (cfg != null)
            {
                if (!string.IsNullOrEmpty(cfg.MissilePath))
                    return "Prefabs/" + cfg.MissilePath;
                if (!string.IsNullOrEmpty(cfg.EffPath))
                    return "Prefabs/" + cfg.EffPath;
            }
        }
        if (string.IsNullOrEmpty(effectName))
            return "Prefabs/Missile/";
        GameLog.Warn("Missile 未在EffectConfig中配置特效[" + effectName + "]，回退 Prefabs/Missile 目录加载");
        return "Prefabs/Missile/" + effectName;
    }

    public void SetSkillInfo(int skillId, int damage)
    {
        this.skillId = skillId;        
        skillDamage = damage;
    }

    /// <summary>
    /// 按世界缩放设置导弹可视大小：prefab 内粒子常为 ScalingMode=Local（只认自身 localScale，父级缩放无效），
    /// 这里统一改为 Hierarchy 后缩放导弹根节点，保证 MissileScale 对全部子粒子生效。
    /// </summary>
    private static void ApplyVisualScale(GameObject visual, float worldScale)
    {
        foreach (var ps in visual.GetComponentsInChildren<ParticleSystem>(true))
            ps.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var parentScale = visual.transform.parent != null ? visual.transform.parent.lossyScale.x : 1f;
        var localScale = parentScale != 0 ? worldScale / parentScale : worldScale;
        visual.transform.localScale = new Vector3(localScale, localScale, localScale);
    }

    public void MoveToDirection(Vector3 targetPos, float time, float missileSpeed)
    {
        // 场外战斗不创建导弹可视对象，但导弹移动/命中逻辑照常执行
        bool visible = owner == null || WorldManager.Instance == null || WorldManager.Instance.IsPresentationVisible(owner.side);
        GameObject missileEffect = null;
        if (visible)
        {
            var missilePrefab = Resources.Load<GameObject>(ResolveMissilePath(effectName));
            if (missilePrefab == null)
                missilePrefab = Resources.Load<GameObject>("Prefabs/Effect/" + effectName);
            if (missilePrefab != null)
            {
                missileEffect = Instantiate(missilePrefab, transform.position, missilePrefab.transform.rotation, transform);
                // 世界缩放统一走 EffectConfig.MissileScale，与挂点无关；父级多为非等比缩放，按 X 轴统一标量补偿，避免粒子拉伸变形；未配置时回退 size × prefab 根缩放
                var cfg = EffectConfig.GetConfigByName(effectName);
                EffectManager.ApplyTint(missileEffect, cfg, heroTint);
                float baseScale = cfg != null && cfg.MissileScale > 0 ? cfg.MissileScale : size * missilePrefab.transform.localScale.x;
                ApplyPresentationComponents(missileEffect, baseScale);
            }
        }
        transform.rotation = Quaternion.LookRotation(targetPos - transform.position);
        transform.position += new Vector3(0f, 2f, 0f);

        var detectArea = 10f;
        var targetCount = 1;
        if (skillId > 0)
        {
            var skillCfg = SkillConfig.GetConfig(skillId);
            detectArea = skillCfg.Area * 1.5f;
            targetCount = skillCfg.TargetCount;
        }

        Vector3 startPos = missileEffect != null ? missileEffect.transform.position : transform.position;
        StartCoroutine(MoveMissileToDirection(gameObject, (targetPos - startPos).normalized, time, missileSpeed, detectArea, targetCount));
    }

    public void MoveToTarget(Chess target, float missileSpeed, float missileHight)
    {
        // 场外战斗不创建导弹可视对象，但导弹移动/命中逻辑照常执行
        bool visible = owner == null || WorldManager.Instance == null || WorldManager.Instance.IsPresentationVisible(owner.side);
        if (visible)
        {
            var missilePrefab = Resources.Load<GameObject>(ResolveMissilePath(effectName));
            if (missilePrefab == null)
                missilePrefab = Resources.Load<GameObject>("Prefabs/Effect/" + effectName);
            if (missilePrefab != null)
            {
                GameObject missileEffect = Instantiate(missilePrefab, transform.position, Quaternion.identity, transform);
                // 世界缩放统一走 EffectConfig.MissileScale，与挂点无关；父级多为非等比缩放，按 X 轴统一标量补偿，避免粒子拉伸变形；未配置时回退 prefab 根缩放
                var cfg = EffectConfig.GetConfigByName(effectName);
                EffectManager.ApplyTint(missileEffect, cfg, heroTint);
                float baseScale = cfg != null && cfg.MissileScale > 0 ? cfg.MissileScale : missilePrefab.transform.localScale.x;
                ApplyPresentationComponents(missileEffect, baseScale);
            }
        }
        transform.position += new Vector3(0f, 5f, 0f);

        StartCoroutine(MoveMissileToTarget(gameObject, target, missileSpeed, missileHight));
    }


    // 定义协程方法，控制导弹移动
    IEnumerator MoveMissileToTarget(GameObject missile, Chess target, float missileSpeed, float missileHight)
    {
        var targetPos = target.transform.position + new Vector3(0f, 5f, 0f);

        float journeyLength = WorldManager.Instance.GetRange(missile.transform.position, targetPos);
        float totalLen = journeyLength;
        float realLen = 0;
        float startTime = Time.time;
        float speed = missileSpeed * 2.5f; // 导弹移动速度

        float maxY = missileHight;

        var lastTime = Time.time;
        while (missile != null && !WorldManager.Instance.CheckInRange(missile.transform.position, targetPos, 0.5f))
        {
            // if (owner == null || owner.hp <= 0)
            // {
            //     Destroy(missile);
            //     yield break;
            // }
            if(target != null && target.hp > 0)
                targetPos = target.transform.position + new Vector3(0f, 5f, 0f); //修正目标点
            float distCovered = (Time.time - lastTime) * speed;
            journeyLength = WorldManager.Instance.GetRange(missile.transform.position, targetPos);
            float fractionOfJourney = distCovered / journeyLength;
            
            if (maxY > 0)
            {
                Vector3 horizontalPos = Vector3.Lerp(missile.transform.position, targetPos, fractionOfJourney);

                // GameLog.Debug("fractionOfJourney: " + fractionOfJourney);
                realLen += distCovered * 1.1f;
                if(realLen > totalLen)
                    realLen = totalLen;

                // 计算抛物线高度
                float parabolaHeight = maxY * Mathf.Sin((realLen / totalLen) * Mathf.PI);
                horizontalPos.y += parabolaHeight;
                
                missile.transform.position = horizontalPos;
                missile.transform.rotation = Quaternion.LookRotation(targetPos - missile.transform.position);
            }
            else
            {
                // 直线路径（missileHight=0 的单位如弩手）：同样需要转向飞行方向，否则弹体保持出生朝向
                missile.transform.position = Vector3.Lerp(missile.transform.position, targetPos, fractionOfJourney);
                var lookDir = targetPos - missile.transform.position;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.0001f)
                    missile.transform.rotation = Quaternion.LookRotation(lookDir);
            }
            lastTime = Time.time;
            yield return new WaitForSeconds(0.025f);
        }

        if (missile != null)
        {
            OnCrash(target);
            Destroy(missile);
        }
    }

 // 让hitEffect飞向targetPos的协程
    // 命中检测按“飞行距离”采样（每前进 detectArea×0.5 检测一次），速度越快越早到达检测点，
    // 这样 SummonSpeed/SummonTime 才会真正影响命中时刻；time 仅作为弹道最长存活时间。
    IEnumerator MoveMissileToDirection(GameObject missile, Vector3 direction, float time, float speed, float detectArea, int targetCount)
    {
        Vector3 currentPos = missile.transform.position;
        direction.y = 0;
        float timePast = 0;
        float travelled = 0;
        float checkStep = Mathf.Max(1f, detectArea * 0.5f);
        float nextCheck = checkStep;
        var checkedList = new List<Chess>();

        while (missile != null)
        {
            // if (owner == null || owner.hp <= 0)
            //     yield break;

            // 计算本次移动的距离（基于速度和时间）
            float moveDistance = speed * 0.025f;

            // 按方向和距离移动 
            currentPos = missile.transform.position = currentPos + direction * moveDistance;
            travelled += moveDistance;
            timePast += 0.025f;

            if (travelled >= nextCheck)
            {
                DetectAndHit(currentPos, detectArea, targetCount, checkedList);
                nextCheck = travelled + checkStep;
            }

            if (timePast >= time || checkedList.Count >= targetCount)
            {
                // 结束前补判一次，避免弹道刚好停在两个检测点之间漏掉目标
                if (checkedList.Count < targetCount)
                    DetectAndHit(currentPos, detectArea, targetCount, checkedList);
                if (missile != null)
                {
                    Destroy(missile);
                }
                yield break;
            }

            yield return new WaitForSeconds(0.025f);
        }


    }

    /// <summary>在弹道当前位置采样一次命中：每个目标只结算一次，最多 targetCount 个。</summary>
    private void DetectAndHit(Vector3 pos, float detectArea, int targetCount, List<Chess> checkedList)
    {
        if (checkedList.Count >= targetCount)
            return;

        WorldManager.Instance.GetEnemyInRange(pos, detectArea, owner.side, detectBuffer);
        var unitsInRange = detectBuffer;
        unitsInRange.RemoveAll(x => checkedList.Contains(x) || x.hp <= 0
            || (sharedHitTargets != null && sharedHitTargets.Contains(x))); //每个单位结算一次（同波共享集合内已命中的目标也跳过）
        if (unitsInRange.Count == 0)
            return;

        if (unitsInRange.Count + checkedList.Count > targetCount)
            WorldManager.Instance.RandomSelect(unitsInRange, targetCount - checkedList.Count);

        foreach (var unit in unitsInRange)
        {
            checkedList.Add(unit);
            if (sharedHitTargets != null)
                sharedHitTargets.Add(unit);
            OnCrash(unit);
        }
    }

    private void OnCrash(Chess target)
    {
        if (target == null || target.hp <= 0 || owner == null || owner.hp <= 0)
            return;

        // 治疗飞弹：命中友军只回血并播治疗特效，不结算伤害
        if (healAmount > 0)
        {
            if (onHealHit != null)
            {
                onHealHit(target);
                return;
            }
            owner.HealTarget(target, skillId, healAmount, true);
            EffectManager.PlaySkillEffect(target, hitEffectName, 1.3f, heroTint);
            if (perTargetOnHit != null && target.hp > 0)
                perTargetOnHit(target);
            return;
        }

        if (skillId == 0)
        {
            owner.Attack(target, hitEffectName);
        }
        else
        {
            // 按目标计算伤害倍率（如飞斧对带盾目标翻倍），未配置回调时用原始伤害
            var damage = perTargetDamageMulti != null
                ? Mathf.Max(1, (int)(skillDamage * perTargetDamageMulti(target)))
                : skillDamage;
            target.OnSkillDamaged(owner, skillId, damage, false, hurtTag);
            EffectManager.PlaySkillEffect(target, hitEffectName, 1.3f, heroTint);
            // 命中附加效果（如惊雷减速）：目标仍存活时回调
            if (perTargetOnHit != null && target != null && target.hp > 0)
                perTargetOnHit(target);
        }
    }

    /// <summary>套用纯表现组件：按倍率放大视觉，并按标记挂载旋转 / 残影 / 空气扰动 / 左右扭动 / 双生 / 三生（视觉创建并染色后调用）</summary>
    private void ApplyPresentationComponents(GameObject visual, float baseScale)
    {
        GetPresentationParams(out float scaleRate, out bool afterimage, out bool distort,
            out bool wiggle, out bool twin, out bool triple, out bool orbit);
        float worldScale = baseScale * scaleRate;
        ApplyVisualScale(visual, worldScale);
        if (!afterimage && !distort && !wiggle && !twin && !triple && !orbit)
            return;
        var presentation = gameObject.AddComponent<MissilePresentation>();
        if (triple)
            presentation.SetupMultiModels(visual, worldScale, 3);
        else if (twin)
            presentation.SetupMultiModels(visual, worldScale, 2);
        if (orbit)
            presentation.SetupOrbit(visual);
        if (afterimage)
            presentation.SetupAfterimages(visual);
        if (distort)
            presentation.SetupAirDistortion(visual, worldScale, heroTint);
        if (wiggle)
            presentation.SetupWiggle(visual, worldScale);
    }

    /// <summary>读取当前技能的纯表现组件参数：缩放倍率及各表现标记（无技能配置时取默认值）</summary>
    private void GetPresentationParams(out float scaleRate, out bool afterimage, out bool distort,
        out bool wiggle, out bool twin, out bool triple, out bool orbit)
    {
        scaleRate = 1f;
        afterimage = false;
        distort = false;
        wiggle = false;
        twin = false;
        triple = false;
        orbit = false;
        if (skillId <= 0 || !SkillConfig.HasConfig(skillId))
            return;
        var cfg = SkillConfig.GetConfig(skillId);
        scaleRate = ConfigManager.GetSlotValue(cfg.Strength2, ScaleRateKey, 1f);
        if (scaleRate <= 0f)
            scaleRate = 1f;
        afterimage = HasTargetTypeFlag(cfg.TargetType, AfterimageFlag);
        distort = HasTargetTypeFlag(cfg.TargetType, DistortFlag);
        wiggle = HasTargetTypeFlag(cfg.TargetType, WiggleFlag);
        twin = HasTargetTypeFlag(cfg.TargetType, TwinFlag);
        triple = HasTargetTypeFlag(cfg.TargetType, TripleFlag);
        orbit = HasTargetTypeFlag(cfg.TargetType, OrbitFlag);
    }

    /// <summary>判断 TargetType 标记串是否包含指定标记（与 Skill.HasSkillFlag 同口径）</summary>
    private static bool HasTargetTypeFlag(string targetType, string flag)
    {
        if (string.IsNullOrEmpty(targetType) || string.IsNullOrEmpty(flag))
            return false;
        foreach (var seg in targetType.Split(new[] { ',', '，', ';', '；', '|' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (seg.Trim() == flag)
                return true;
        }
        return false;
    }

    /// <summary>飞弹销毁时从所属对局集合移除，避免对局飞弹列表残留已销毁对象</summary>
    private void OnDestroy()
    {
        if (WorldManager.Instance != null)
            WorldManager.Instance.UnregisterMissile(this);
    }
}