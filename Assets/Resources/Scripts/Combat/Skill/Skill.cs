using System;
using System.Collections;
using System.Collections.Generic;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 技能类，处理技能相关逻辑。
///
/// 通用组件效果（TargetType 标记 / Strength2 键）统一在基类实现，派生技能直接调用，不要重复实现：
/// · 伤害修正 ApplyDamageModifiers：execute(execHp/execRate)、shieldBonus、missingHp、vsJob、soldierDamage、critRateBonus
/// · 概率翻倍 TryDoubleDamage：doubleChance/doubleRate
/// · 破盾追加 ApplyAntiShieldBonus：antiShield/antiShieldRate
/// · 命中效果 ApplyMpBurn / ApplyMpTransfer / ApplyDispel：mpBurn、mpTransfer、dispel
/// · 击退 PushTargetBack：pushMin/pushMax
/// · 苦肉反噬 HurtSelfByDamage：selfHurt
/// · Buff 归属 ApplySkillBuffs / ApplyBuffToUnit：selfBuff 仅正面 Buff 挂自身（负面/控制仍挂目标），
///   护盾类自动写护盾值；负面 Buff 可用 Strength2[debuffTime] 覆盖持续时间（特化技能可覆写归属）
/// 各效果均为「标记或键配了才生效」，未配置时是 no-op。
/// </summary>

public class Skill
{
    /// <summary>施法音效资源目录（SkillConfig.Sound 为其下的文件名，不含扩展名）</summary>
    private const string SkillSoundDir = "Sounds/Skill/";

    public int id;
    public Chess owner;
    public SkillConfig skillCfg;
    private float lastUpdateTime; // 上次更新CD的时间
    public bool isBurst;
    /// <summary>本次施放起手强化档位（CheckBurst 概率发动时记为 Proc，供 PlayCastAnim 消费一次后清空）</summary>
    protected AnimEnhance castEnhance = AnimEnhance.None;

    /// <summary>
    /// 英雄技能专有色（HeroConfig.EffectColor；alpha=0 表示不染色）。
    /// 仅英雄个人技能(Skill1)在 Chess 初始化时赋值，其余技能保持默认值，不受英雄染色影响。
    /// </summary>
    public Color effectTint;

    /// <summary>
    /// 有效技能等级：默认取配置等级(skillCfg.Lv=5)，由连锁机制(兵种连锁/好友连锁·特殊)修正
    /// </summary>
    public int Level;

    public int skillId{ get{ return skillCfg.Id; } }

    public float mp; // 当前技能MP，开局按 SkillConfig.StartMpRate 填充（默认0），之后由普攻/受击获取法力，满值=MpCost（MpLimit>0 时最多累积到 MpLimit×MpCost）
    /// <summary>本次发动前的MP累积量（CheckBurst 清零 mp 前记录，供"清空/转移全部法力"类技能读取）</summary>
    public float mpBeforeBurst;

    /// <summary>
    /// 统一技能伤害公式：DamageType=0 法术 = DamageStrength × (100 + ap) / 100（ap 为百分比加成，ap=0 时伤害=DamageStrength）；
    /// DamageType=1/2 物理/真实 = DamageStrength + atk。魔抗/护甲减免在 OnSkillDamaged 内处理（真实伤害无视抗性与护盾）
    /// </summary>
    public int GetSkillDamage()
    {
        return GetSkillDamage(skillCfg, owner);
    }

    /// <summary>
    /// 统一技能伤害公式（静态重载，供 Buff 等无 Skill 实例处复用，按传入配置与属性主体计算）：
    /// DamageType=0 法术 = DamageStrength × (100 + ap) / 100；DamageType=1/2 物理/真实 = DamageStrength + atk。
    /// 配置或属性主体为空时返回 0。
    /// </summary>
    public static int GetSkillDamage(SkillConfig cfg, Chess attrOwner)
    {
        if (cfg == null || attrOwner == null)
            return 0;
        if (cfg.DamageType == CombatConst.DamageTypeMagic)
            return (int)(cfg.DamageStrength * (100 + attrOwner.GetAttr("ap")) / 100);
        else
            return (int)(cfg.DamageStrength + attrOwner.GetAttr("atk"));
    }

    /// <summary>
    /// 分时结算技能的单跳伤害：DamageStrength 视为整段持续时间内的总伤害，按跳数 ticks 均分
    /// （四舍五入，每跳至少 1；总伤害为 0 时仍为 0）。供火墙/火焰场/雷电阵等周期性跳伤技能使用。
    /// </summary>
    protected int GetTickDamage(int ticks)
    {
        var total = GetSkillDamage();
        if (total <= 0)
            return 0;
        if (ticks <= 1)
            return total;
        return Mathf.Max(1, Mathf.RoundToInt((float)total / ticks));
    }

    /// <summary>
    /// 统一技能治疗公式（独立于伤害公式）：治疗量 = HealStrength × (100 + ap) / 100，ap=0 时治疗量=HealStrength。
    /// 治疗永远是法术向（ap 成长），不套用物理/真实伤害的 atk 计算，禁止用 GetSkillDamage 充当治疗。
    /// </summary>
    public int GetSkillHeal()
    {
        return GetSkillHeal(skillCfg, owner);
    }

    /// <summary>
    /// 统一技能治疗公式（静态重载，供 Buff 等无 Skill 实例处复用）：治疗量 = HealStrength × (100 + ap) / 100。
    /// 配置或属性主体为空时返回 0。
    /// </summary>
    public static int GetSkillHeal(SkillConfig cfg, Chess attrOwner)
    {
        if (cfg == null || attrOwner == null)
            return 0;
        return (int)(cfg.HealStrength * (100 + attrOwner.GetAttr("ap")) / 100);
    }

    /// <summary>
    /// 统一护盾公式（除国家护盾外，所有套盾技能统一走此公式，随法强成长）：
    /// 护盾量 = Strength2[key] × (100 + ap) / 100，ap=0 时护盾量 = Strength2[key]（配置中直接写基础值）。
    /// 默认键为 "shield"；未配置该键时回退到 "shieldPerLv"（Strength2 值 × 技能等级，Lv1=×1 … Lv5=×5，
    /// 用于只配一个基准值就让护盾随等级成长），两者都未配置返回 0，不回退到最大生命或攻击比例。
    /// </summary>
    public int GetSkillShield(string key = "shield")
    {
        var v = GetStr2(key);
        if (v <= 0f && key == "shield")
            v = GetStr2("shieldPerLv") * Mathf.Max(1, Level);
        if (v <= 0f)
            return 0;
        return Mathf.Max(1, (int)(v * (100 + owner.GetAttr("ap")) / 100f));
    }

    /// <summary>
    /// 解析 SkillConfig.BuffId：支持英文/中文逗号、分号分隔的多个 Buff 短名（如 "盾,甲"），
    /// 返回对应的 BuffId 列表（未配置时返回空列表）。单个短名沿用 BuffConfig.GetConfigByNameS。
    /// </summary>
    protected List<int> GetSkillBuffIds()
    {
        return GetSkillBuffIds(skillCfg);
    }

    /// <summary>
    /// 静态重载：解析 SkillConfig.BuffId（英文/中文逗号、分号分隔），供 Buff 等无 Skill 实例处复用。
    /// 未配置返回空列表；短名找不到对应 BuffConfig 时跳过并记录日志。
    /// </summary>
    public static List<int> GetSkillBuffIds(SkillConfig cfg)
    {
        var ids = new List<int>();
        if (cfg == null || string.IsNullOrEmpty(cfg.BuffId))
            return ids;

        foreach (var seg in cfg.BuffId.Split(new[] { ',', '，', ';', '；' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var name = seg.Trim();
            if (name.Length == 0)
                continue;
            var buffCfg = BuffConfig.GetConfigByNameS(name);
            if (buffCfg == null)
            {
                GameLog.Error($"GetSkillBuffIds: 未找到Buff短名：{name} 技能id={cfg.Id}");
                continue;
            }
            ids.Add(buffCfg.Id);
        }
        return ids;
    }

    /// <summary>
    /// 按 key 读取 Strength2 数值槽（key 为 "k:v,k:v" 串中的键名），未配置 / key 不存在时返回 def。
    /// 通用模板通过它读取伤害倍率/护盾量等参数，避免各技能脚本按下标硬编码。
    /// </summary>
    protected float GetStr2(string key, float def = 0f)
    {
        return ConfigManager.GetSlotValue(skillCfg == null ? null : skillCfg.Strength2, key, def);
    }

    /// <summary>
    /// 按 key 读取 StrengthBuff1 数值槽（key 为 "k:v,k:v" 串中的键名），未配置 / key 不存在时返回 def。
    /// </summary>
    protected float GetStrBuff(string key, float def = 0f)
    {
        return ConfigManager.GetSlotValue(skillCfg == null ? null : skillCfg.StrengthBuff1, key, def);
    }

    /// <summary>
    /// 按 key 读取 Strength2 字符串槽（key 为 "k:v,k:v" 串中的键名），未配置 / key 不存在时返回 null。
    /// </summary>
    protected string GetStrKey(string key)
    {
        var raw = skillCfg == null ? null : skillCfg.Strength2;
        if (string.IsNullOrEmpty(raw) || string.IsNullOrEmpty(key))
            return null;
        foreach (var seg in raw.Split(new[] { ',', '，', ';', '；' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var s = seg.Trim();
            var i = s.IndexOf(':');
            if (i <= 0)
                continue;
            if (!string.Equals(s.Substring(0, i).Trim(), key, StringComparison.OrdinalIgnoreCase))
                continue;
            return s.Substring(i + 1).Trim();
        }
        return null;
    }

    /// <summary>战斗内成功施法次数（由 SkillManager 在施放成功后累计，供逐次施法增伤读取）。</summary>
    protected int castTimes;

    /// <summary>施放成功后由 SkillManager 统一调用，累计本技能的施法次数。</summary>
    public void OnCastSuccess()
    {
        castTimes++;
    }

    /// <summary>
    /// permanent 型自身成长技能（TargetType 含 permanent）：施放成功后由 SkillManager 统一调用，
    /// 读取 Strength2 的 selfAtkSpeed 永久叠加到施法者攻速（当前仅马岱·连射引用该键）。
    /// </summary>
    public void ApplyPermanentGrowth()
    {
        if (!HasSkillFlag("permanent"))
            return;
        var atkSpeed = GetStr2("selfAtkSpeed");
        if (atkSpeed != 0f)
            owner.attackSpeedRate += atkSpeed;
    }

    /// <summary>
    /// 我方存活小兵数量（不含英雄、影子与已阵亡单位）。
    /// </summary>
    protected int CountMySoldiers()
    {
        var count = 0;
        foreach (var unit in WorldManager.Instance.GetUnitsMySide(owner.side))
        {
            if (unit != null && !unit.isHero && unit.hp > 0)
                count++;
        }
        return count;
    }

    /// <summary>
    /// 士兵士气：施放成功后给我方全体存活小兵各叠加一层「士兵士气」
    /// （CombatConst.SoldierMoraleBuffId，StackMode=1 共存，每层 +攻击/+护甲）。
    /// TargetType 含 morale 即生效（由技能组件「士兵士气」写入），作用范围为我方全部小兵（不按距离筛选）。
    /// </summary>
    public void ApplySoldierMorale()
    {
        if (!HasSkillFlag("morale"))
            return;

        var count = 0;
        foreach (var unit in WorldManager.Instance.GetUnitsMySide(owner.side))
        {
            if (unit == null || unit.isHero || unit.hp <= 0)
                continue;
            BuffManager.AddBuff(unit, owner, id, CombatConst.SoldierMoraleBuffId, CombatConst.SoldierMoraleTime);
            count++;
        }
        if (count > 0)
            GameLog.Debug($"士兵士气：{owner.name} 为我方 {count} 名小兵各叠一层士气 技能id={id}");
    }

    /// <summary>
    /// 士兵回蓝：施放成功后按我方存活小兵数量直接回复 MP。
    /// Strength2.soldierMpRestore 即每名士兵回复量（组件「士兵回蓝」写入），未配/为 0 则不生效；
    /// 单次最多回复 CombatConst.SoldierMpRestoreMax 点。
    /// </summary>
    public void RestoreMpBySoldier()
    {
        if (skillCfg == null || skillCfg.MpCost <= 0f)
            return;

        var perSoldier = GetStr2("soldierMpRestore");
        if (perSoldier <= 0f)
            return;

        var count = CountMySoldiers();
        if (count <= 0)
            return;

        var restore = Mathf.Min(count * perSoldier, CombatConst.SoldierMpRestoreMax);
        AddMp(restore);
        GameLog.Debug($"士兵回蓝：{owner.name} 按 {count} 名小兵回复 MP {restore:0.##} 技能id={id}");
    }

    // ---- 通用组件效果（TargetType 标记 / Strength2 键，所有通用技能共享） ----

    /// <summary>
    /// 伤害类组件修正：execute(execHp/execRate)、shieldBonus、missingHp、highHp、vsJob、soldierDamage、critRateBonus、
    /// randomAmp、distanceAmp、isolatedAmp、shieldedAmp、fullHp、castStack。
    /// 未配置的标记与键均为 no-op，可在任意单体/范围伤害结算前直接调用。
    /// </summary>
    protected int ApplyDamageModifiers(int dmg, Chess target)
    {
        if (target == null)
            return dmg;
        if (HasSkillFlag("execute") && target.HpRate < GetStr2("execHp"))
            dmg = (int)(dmg * GetStr2("execRate", 1f));
        if (HasSkillFlag("shieldBonus") && target.GetBuff(CombatConst.ShieldBuffId) is BuffShield)
            dmg = Math.Max(1, (int)(dmg * GetStr2("shieldBonusRate", 1f)));
        if (HasSkillFlag("missingHp"))
            dmg += (int)(dmg * GetStr2("missingHpRate") * (1f - owner.HpRate));
        // 高血增伤：目标生命比例高于阈值时按比例提升本次伤害
        if (HasSkillFlag("highHp") && target.HpRate > GetStr2("highHpThreshold", 0.5f))
            dmg = (int)(dmg * (1f + GetStr2("highHpRate")));
        if (HasSkillFlag("vsJob") && IsTargetJobMatched(target))
            dmg = Math.Max(1, (int)(dmg * GetStr2("vsJobRate", 2f)));
        var soldierRate = GetStr2("soldierDamage");
        if (soldierRate > 0f)
        {
            var soldierCount = CountMySoldiers();
            if (soldierCount > 0)
                dmg = Math.Max(1, (int)(dmg * (1f + soldierCount * soldierRate)));
        }
        // 暴击率加成：技能伤害按「施法者暴击率 + critRateBonus」判定暴击，不依赖弹道形态
        // 携带「技暴」Buff 时技能也可暴击（按施法者暴击率判定）
        var critRateBonus = GetStr2("critRateBonus");
        bool skillCritEnabled = critRateBonus > 0f || owner.GetBuff(CombatConst.SkillCritBuffId) != null;
        if (skillCritEnabled && SysRandom.Value < owner.critRate + critRateBonus)
        {
            dmg = Math.Max(1, (int)(dmg * (1f + owner.critDamageMulti)));
            WorldManager.Instance.AddBattleText("暴!", target.transform.position, new Vector2(0, 40), Color.red, 3);
            owner.Anim.PlayEnhance(AnimEnhance.Crit);
        }
        // 法术暴击：携带法暴 Buff 时，法术技能伤害按概率翻倍
        if (skillCfg != null && skillCfg.DamageType == CombatConst.DamageTypeMagic
            && owner.GetBuff(CombatConst.MagicCritBuffId) is BuffMagicCrit magicCrit
            && SysRandom.Value < magicCrit.Chance)
        {
            dmg = Math.Max(1, (int)(dmg * magicCrit.Rate));
            WorldManager.Instance.AddBattleText("法暴!", target.transform.position, new Vector2(0, 40), SysColor.BattleText.AmpUp, 3);
            owner.Anim.PlayEnhance(AnimEnhance.Crit);
        }
        // 随机增伤：每次结算在 randomAmpMin~randomAmpMax 倍之间随机，>100% 时飘红字
        if (HasSkillFlag("randomAmp"))
        {
            var min = GetStr2("randomAmpMin", 0.8f);
            var max = GetStr2("randomAmpMax", 1.5f);
            var amp = SysRandom.Range(min, max);
            dmg = Math.Max(1, (int)(dmg * amp));
            if (amp > 1f)
                WorldManager.Instance.AddBattleText($"增伤{Mathf.RoundToInt(amp * 100f)}%", target.transform.position, new Vector2(0, 40), SysColor.BattleText.AmpUp, 3);
        }
        // 距离增伤：按施法者到目标的距离线性提升倍率（distanceAmpMin → distanceAmpMax）
        if (HasSkillFlag("distanceAmp"))
        {
            // 跨度取技能射程（含「射程中/大」组件加成），弹道在施法瞬间结算
            // 距离只取水平(x,z)分量：浮空/跳跃单位 transform.position.y 抬高，用 Vector3.Distance 会虚高增伤
            var span = Mathf.Max(1f, skillCfg.Range > 0f ? skillCfg.Range : 40f);
            var delta = target.transform.position - owner.transform.position;
            delta.y = 0f;
            var dist = delta.magnitude;
            var rate = Mathf.Clamp01(dist / span);
            var amp = Mathf.Lerp(GetStr2("distanceAmpMin", 1f), GetStr2("distanceAmpMax", 2f), rate);
            dmg = Math.Max(1, (int)(dmg * amp));
            if (amp > 1f)
                WorldManager.Instance.AddBattleText($"距离增伤{Mathf.RoundToInt(amp * 100f)}%", target.transform.position,
                    new Vector2(0, 40), SysColor.BattleText.AmpUp, 3);
        }
        // 孤立增伤：目标周围 isolatedRange 格内没有其他敌方英雄
        if (HasSkillFlag("isolatedAmp"))
        {
            var aroundHeroes = 0;
            foreach (var unit in TargetSelector.GetHostileInRange(owner, target.transform.position, GetStr2("isolatedRange", 1f)))
            {
                if (unit.isHero)
                    aroundHeroes++;
            }
            if (aroundHeroes <= 1)
                dmg = Math.Max(1, (int)(dmg * (1f + GetStr2("isolatedAmpRate", 0.4f))));
        }
        // 有盾增伤：施法者自身带护盾时提升伤害
        if (HasSkillFlag("shieldedAmp") && owner.GetBuff(CombatConst.ShieldBuffId) is BuffShield)
            dmg = Math.Max(1, (int)(dmg * (1f + GetStr2("shieldedAmpRate", 0.3f))));
        // 满血增伤：施法者处于满血时提升伤害
        if (HasSkillFlag("fullHp") && owner.HpRate >= 1f)
            dmg = Math.Max(1, (int)(dmg * (1f + GetStr2("fullHpRate", 0.25f))));
        // 逐次施法增伤：本场第 2 次施放起每多施放一次叠一层（首次不计），上限 castStackMax 层
        if (HasSkillFlag("castStack"))
        {
            var stack = Mathf.Min(castTimes, (int)GetStr2("castStackMax", 5f));
            if (stack > 0)
                dmg = Math.Max(1, (int)(dmg * (1f + stack * GetStr2("castStackRate", 0.1f))));
        }
        return dmg;
    }

    /// <summary>目标职业是否命中 Strength2 的 vsJob 列表（竖线分隔职业短名，如"盾|士"）。</summary>
    protected bool IsTargetJobMatched(Chess target)
    {
        var raw = skillCfg != null ? skillCfg.Strength2 : null;
        if (string.IsNullOrEmpty(raw) || target == null || !target.isHero || target.heroId <= 0)
            return false;
        var heroCfg = HeroConfig.GetConfig(target.heroId);
        if (heroCfg == null || string.IsNullOrEmpty(heroCfg.Job))
            return false;
        foreach (var seg in raw.Split(','))
        {
            var idx = seg.IndexOf(':');
            if (idx <= 0 || seg.Substring(0, idx).Trim() != "vsJob")
                continue;
            foreach (var job in seg.Substring(idx + 1).Split('|'))
            {
                if (job.Trim() == heroCfg.Job)
                    return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 受击来源是否命中 Strength2 的 DamageSource 限定：any/all/未配置 = 都算；
    /// hero = 仅英雄，soldier = 仅小兵，多个用竖线分隔（如 "hero|soldier"）。供所有受击类技能复用。
    /// </summary>
    protected bool IsDamageSourceMatched(Chess source)
    {
        var raw = GetStrKey("DamageSource");
        if (string.IsNullOrEmpty(raw) || raw == "any" || raw == "all")
            return true;
        if (source == null)
            return false;
        foreach (var seg in raw.Split('|', ','))
        {
            var v = seg.Trim();
            if (v == "hero" && source.isHero)
                return true;
            if (v == "soldier" && !source.isHero)
                return true;
        }
        return false;
    }

    /// <summary>概率翻倍（doubleChance/doubleRate）：触发时把 dmg 翻倍并返回 true。</summary>
    protected bool TryDoubleDamage(ref int dmg)
    {
        if (!HasSkillFlag("doubleChance") || SysRandom.Value >= GetStr2("doubleChance"))
            return false;
        dmg = Math.Max(1, (int)(dmg * GetStr2("doubleRate", 2f)));
        owner.Anim.PlayEnhance(AnimEnhance.Proc);
        return true;
    }

    /// <summary>
    /// 概率双击的差额追加：伤害已由外部（如导弹）结算时使用，按 doubleRate 追加差额部分并播暴击文本。
    /// </summary>
    protected void ApplyDoubleDamageBonus(Chess target, int dealtDamage)
    {
        if (target == null || dealtDamage <= 0)
            return;
        if (!HasSkillFlag("doubleChance") || SysRandom.Value >= GetStr2("doubleChance"))
            return;
        var extra = Math.Max(1, (int)(dealtDamage * (GetStr2("doubleRate", 2f) - 1f)));
        target.OnSkillDamaged(owner, id, extra);
        WorldManager.Instance.AddBattleText("暴击", target.transform.position,
            new Vector2(0, 80), SysColor.BattleText.SkillName, 3);
        owner.Anim.PlayEnhance(AnimEnhance.Proc);
    }

    /// <summary>破盾追加：目标带吸收盾时按 antiShieldRate × 基础伤害追加一次 AntiShield 标签伤害。</summary>
    protected void ApplyAntiShieldBonus(Chess target, int baseDamage)
    {
        if (target == null || !HasSkillFlag("antiShield"))
            return;
        if (!(target.GetBuff(CombatConst.ShieldBuffId) is BuffShield))
            return;
        var extra = Math.Max(1, (int)(baseDamage * GetStr2("antiShieldRate", 1f)));
        target.OnSkillDamaged(owner, id, extra, false, CombatConst.AntiShieldHurtTag);
    }

    /// <summary>命中燃蓝：配置 mpBurn 键时燃烧目标法力，每次结算一次。</summary>
    protected void ApplyMpBurn(Chess target)
    {
        if (HasSkillFlag("mpBurn"))
            BurnMpToTarget(target, GetStr2("mpBurn"));
    }

    /// <summary>
    /// 命中法力转移（组件「法力转移」）：按 mpBurn 燃烧目标法力，实燃量 × mpShareRate（默认 1）
    /// 转给 mpTransferRange 内“法力最低、最近”的一名友军（不含施法者）；范围内无友军时只燃不转。
    /// 配置 mpTransfer 标记时由本方法统一处理，不再走 ApplyMpBurn，避免重复燃烧。
    /// </summary>
    protected int ApplyMpTransfer(Chess target)
    {
        if (target == null || !HasSkillFlag("mpTransfer"))
            return 0;

        var burned = BurnMpToTarget(target, GetStr2("mpBurn"));
        if (burned <= 0)
            return 0;

        var share = Mathf.RoundToInt(burned * GetStr2("mpShareRate", 1f));
        if (share <= 0)
            return burned;

        var range = GetStr2("mpTransferRange", skillCfg.Area > 0f ? skillCfg.Area : skillCfg.Range);
        var receiver = SelectTargetsWithRules(owner.transform.position, range, true, 1,
            "ally;notSelf;inFight", "lowestMp;nearest");
        if (receiver.Count == 0)
        {
            GameLog.Debug($"法力转移：{target.name} 燃蓝 {burned} 点，范围内无友军，只燃不转 技能id={id}");
            return burned;
        }

        var ally = receiver[0];
        foreach (var s in ally.skills)
        {
            if (s.skillCfg == null || s.skillCfg.MpCost <= 0 || s.IsMpFull())
                continue;
            s.AddMp(share);
        }

        GameLog.Debug($"法力转移：{target.name} 燃蓝 {burned} 点，转给 {ally.name} {share} 点 技能id={id}");
        return burned;
    }

    /// <summary>命中驱散：dispel 标记时驱散目标正面 Buff。</summary>
    protected void ApplyDispel(Chess target)
    {
        if (HasSkillFlag("dispel"))
            BuffManager.DispelPositive(target);
    }

    /// <summary>击退：配置 pushMax 时沿"自身→目标"方向推开 pushMin~pushMax，踩墙则原地不动。</summary>
    protected void PushTargetBack(Chess target)
    {
        if (target == null)
            return;
        var maxDistance = GetStr2("pushMax");
        if (maxDistance <= 0f || target.isJumping)
            return;
        var minDistance = Mathf.Min(GetStr2("pushMin"), maxDistance);
        var dir = target.transform.position - owner.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
            dir = owner.transform.forward;
        var pushPos = target.transform.position + dir.normalized * SysRandom.Range(minDistance, maxDistance);
        pushPos.y = target.transform.position.y;
        if (!WorldManager.Instance.CheckPositionBlocked(target, pushPos))
            target.transform.position = pushPos;
    }

    /// <summary>拖回出生点：配置 pullToSpawn 键时把目标强制拉回其自己一方的出生点（target.spawnPosition），无视阻挡。</summary>
    protected void PullTargetToSpawn(Chess target)
    {
        if (target == null || target.isJumping)
            return;
        if (GetStr2("pullToSpawn") <= 0f)
            return;
        target.MoveTo(target.spawnPosition, true);
        GameLog.Debug($"拖回出生点：{target.name} 被拉回其己方出生点 技能id={id}");
    }

    /// <summary>苦肉反噬：selfHurt 标记时按本次伤害比例扣自身生命，濒死不致死（最少留 1 点）。</summary>
    protected void HurtSelfByDamage(int dmg)
    {
        if (!HasSkillFlag("selfHurt"))
            return;
        var selfDmg = (int)(dmg * GetStr2("selfHurt", 0.2f));
        if (selfDmg <= 0 || owner.hp <= 1)
            return;
        var actual = Mathf.Min(selfDmg, owner.hp - 1);
        owner.hp -= actual;
        WorldManager.Instance.AddBattleText("-" + actual, owner.transform.position,
            new Vector2(0, 60), SysColor.BattleText.RealDamage, 3);
        owner.OnHpChanged();
    }

    /// <summary>
    /// Buff 归属：selfBuff 只把正面 Buff 挂自身，负面/控制 Buff（如"乱"/"缓"）仍挂目标；缺省全部挂目标。
    /// 特化技能可覆写自定义归属（如白衣袭首段挂目标、其余挂自身）。
    /// </summary>
    protected virtual void ApplySkillBuffs(Chess target)
    {
        var buffIds = GetSkillBuffIds();
        if (buffIds.Count == 0)
            return;
        if (HasSkillFlag("selfBuff"))
        {
            foreach (var buffId in buffIds)
                ApplyBuffToUnit(IsPositiveBuff(buffId) ? owner : target, buffId);
            return;
        }
        foreach (var buffId in buffIds)
            ApplyBuffToUnit(target, buffId);
    }

    /// <summary>Buff 是否正面（BuffConfig.IsPositive）；selfBuff/allyShield 下仅正面 Buff 改挂自身/友军。</summary>
    protected static bool IsPositiveBuff(int buffId)
    {
        var buffCfg = BuffConfig.GetConfig(buffId);
        return buffCfg != null && buffCfg.IsPositive;
    }

    /// <summary>给单位施加一段 Buff；护盾类 Buff 按统一护盾公式写入护盾值。</summary>
    protected void ApplyBuffToUnit(Chess unit, int buffId)
    {
        BuffManager.AddBuff(unit, owner, id, buffId, GetBuffTime(buffId));
        var shield = unit.GetBuff(buffId) as BuffShield;
        if (shield != null)
            shield.AddHp(GetSkillShield());
    }

    /// <summary>
    /// Buff 持续时间：负面 Buff（BuffConfig.IsPositive=false，如乱/停/惑/嘲/缓/破等）可用 Strength2 的 debuffTime 覆盖，
    /// 供同一技能混配增益+负面时各自独立（如典韦：护甲取 BuffTime=5，眩晕取 debuffTime=1.5）；缺省取 BuffTime。
    /// </summary>
    protected float GetBuffTime(int buffId)
    {
        var buffCfg = BuffConfig.GetConfig(buffId);
        if (buffCfg != null && !buffCfg.IsPositive)
        {
            var debuffTime = GetStr2("debuffTime");
            if (debuffTime > 0f)
                return debuffTime;
        }
        return skillCfg.BuffTime;
    }

    /// <summary>
    /// 对目标燃烧指定量法力（燃烧量由上层技能按自身配置约定选取字段后传入，0/负数不生效），返回实际燃烧量。
    /// </summary>
    protected int BurnMpToTarget(Chess target, float amount)
    {
        if (target == null || target.hp <= 0 || amount <= 0f)
            return 0;
        return target.BurnMp(amount);
    }

    /// <summary>
    /// 按 SkillConfig.SelectOnly（硬过滤）/ SelectFirst（优先级链）选取技能目标，单体/群体共用。
    /// defaultAlly=true 表示 SelectOnly 未指定阵营时默认选友方；limit&lt;=0 表示不限制数量。
    /// </summary>
    protected List<Chess> SelectTargets(Vector3 center, float range, bool defaultAlly, int limit,
        Chess exclude = null, Func<Chess, bool> extraFilter = null)
    {
        return TargetSelector.Select(owner, center, range, defaultAlly, skillCfg.SelectOnly, skillCfg.SelectFirst,
            limit, exclude, extraFilter);
    }

    /// <summary>对已有候选（几何命中、逐跳等）按本技能的 SelectOnly/SelectFirst 过滤、排序、截断</summary>
    protected List<Chess> SelectTargets(List<Chess> candidates, Vector3 center, int limit,
        Chess exclude = null, Func<Chess, bool> extraFilter = null)
    {
        return TargetSelector.Filter(owner, center, candidates, skillCfg.SelectOnly, skillCfg.SelectFirst,
            limit, exclude, extraFilter);
    }

    /// <summary>
    /// 次要场景显式规则选人：同一技能行存在两套选取规则时使用（如主目标按配置、附带目标按固定规则）。
    /// </summary>
    protected List<Chess> SelectTargetsWithRules(Vector3 center, float range, bool defaultAlly, int limit,
        string selectOnly, string selectFirst, Chess exclude = null, Func<Chess, bool> extraFilter = null)
    {
        return TargetSelector.Select(owner, center, range, defaultAlly, selectOnly, selectFirst,
            limit, exclude, extraFilter);
    }

    /// <summary>
    /// 单体技能选目标：未配 SelectFirst 时沿用当前索敌目标（Range&gt;0 时做射程校验）；
    /// 配了 SelectFirst 时按优先级链挑最合适的一个，候选为空再回退当前目标。
    /// </summary>
    protected Chess SelectSingleTarget(float range)
    {
        var current = owner.targetChess;

        if (string.IsNullOrEmpty(skillCfg.SelectFirst))
        {
            if (current == null || current.hp <= 0)
                return null;
            if (range > 0f && !WorldManager.Instance.CheckInRange(owner, current, range))
                return null;
            return current;
        }

        var candidates = SelectTargets(owner.transform.position, range, false, 1);
        if (candidates.Count == 0)
        {
            if (current == null || current.hp <= 0)
                return null;
            if (range > 0f && !WorldManager.Instance.CheckInRange(owner.transform.position, current.transform.position, range))
                return null;
            return current;
        }
        return candidates[0];
    }

    // ---- 技能折射（组件：主伤害落地后按比例扩散到额外目标） ----

    /// <summary>本次施放是否已经折射过（CheckBurst 成功时重置，保证一次施放只折射一次）</summary>
    private bool refractUsed;

    /// <summary>多个折射目标之间的结算间隔（秒），避免视觉上同时爆开</summary>
    private const float RefractHitInterval = 0.12f;

    /// <summary>
    /// 技能折射：以 center 为中心、按 refractRadius 选 refractCount 个目标（排除主目标），
    /// 各造成 GetSkillDamage 原始值 × (refractRate + refractAmp) 的派生伤害（Refract 标签，不再二次派生）。
    /// 每次施放最多触发一次。
    /// </summary>
    protected int TryRefract(Chess mainTarget, Vector3 center, int baseDamage)
    {
        var rate = GetStr2("refractRate");
        if (rate <= 0f || baseDamage <= 0 || refractUsed)
            return 0;

        var radius = GetStr2("refractRadius", CombatConst.DefaultRefractRadius);
        var rawCount = (int)GetStr2("refractCount", 1f);
        var only = GetStrKey("refractSelectOnly");
        if (string.IsNullOrEmpty(only))
            only = "enemy";
        only = only.Replace('|', ';');

        var targets = TargetSelector.Select(owner, center, radius, false, only, "", rawCount, mainTarget);
        if (targets.Count == 0)
            return 0;

        refractUsed = true;
        var ratio = Mathf.Min(1f, rate + GetStr2("refractAmp"));
        var dmg = Mathf.Max(1, Mathf.RoundToInt(baseDamage * ratio));

        var valid = new List<Chess>();
        foreach (var unit in targets)
        {
            if (unit != null && unit.hp > 0)
                valid.Add(unit);
        }
        if (valid.Count == 0)
            return 0;

        if (HasSkillFlag("refractMissile"))
        {
            // 折射飞弹：以主目标位置为起点，按 refractSpeed 飞向每个折射目标，命中时带 Refract 标签结算
            var speed = GetStr2("refractSpeed", CombatConst.DefaultRefractMissileSpeed);
            foreach (var unit in valid)
                WorldManager.Instance.CreateSpellMissile(owner, unit, center, id, dmg, skillCfg.HitEffect, speed,
                    null, effectTint, CombatConst.RefractHurtTag);
        }
        else if (valid.Count == 1)
            ApplyRefractHit(valid[0], dmg);
        else
            owner.StartCoroutine(RefractHitsSequential(valid, dmg));

        GameLog.Debug($"折射：{owner.name} 技能id={id} 目标数={valid.Count} 单次伤害={dmg}");
        return valid.Count;
    }

    /// <summary>多个折射目标按 RefractHitInterval 依次结算，避免同一帧全部弹出。</summary>
    private IEnumerator RefractHitsSequential(List<Chess> targets, int dmg)
    {
        for (var i = 0; i < targets.Count; i++)
        {
            if (i > 0)
                yield return new WaitForSeconds(RefractHitInterval);
            ApplyRefractHit(targets[i], dmg);
        }
    }

    /// <summary>对单个折射目标结算派生伤害并播放命中特效。</summary>
    private void ApplyRefractHit(Chess unit, int dmg)
    {
        if (unit == null || unit.hp <= 0)
            return;
        unit.OnSkillDamaged(owner, id, dmg, false, CombatConst.RefractHurtTag);
        if (!string.IsNullOrEmpty(skillCfg.HitEffect))
            PlaySkillEffect(unit, skillCfg.HitEffect);
    }

    /// <summary>
    /// 判断 SkillConfig.TargetType 是否包含指定行为标记。
    /// TargetType 原本是“选取点”单选字段，现向后兼容地扩展为标记列表：
    /// 多项以英文/中文逗号、分号或竖线分隔（如 "self,missile"），逐项精确匹配。
    /// </summary>
    protected bool HasSkillFlag(string flag)
    {
        if (skillCfg == null || string.IsNullOrEmpty(skillCfg.TargetType) || string.IsNullOrEmpty(flag))
            return false;
        foreach (var seg in skillCfg.TargetType.Split(new[] { ',', '，', ';', '；', '|' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (seg.Trim() == flag)
                return true;
        }
        return false;
    }

    public Skill(int id, Chess unit)
    {
        this.id = id;
        this.owner = unit;

        skillCfg = SkillConfig.GetConfig(id);
        Level = skillCfg.Lv;
    }

    /// <summary>
    /// 设置技能等级（连锁机制：兵种连锁/好友连锁·特殊）
    /// 实际起效的配置 = 同一Sname组内 level 匹配的那一行；
    /// 等级超出该组已配置的最高等级行时（个人技能按卡片等级可超过5级）按最高等级行生效，等级不足1时按1级行生效
    /// </summary>
    public void SetLevel(int lv)
    {
        Level = lv;
        var targetLv = Mathf.Max(1, lv);
        var newCfg = ConfigManager.GetSkillConfig(skillCfg.Sname, targetLv);
        if (newCfg == null)
        {
            foreach (var cfg in SkillConfig.ConfigList)
            {
                if (cfg.Sname != skillCfg.Sname)
                    continue;
                if (newCfg == null || cfg.Lv > newCfg.Lv)
                    newCfg = cfg;
            }
        }
        if (newCfg != null)
            skillCfg = newCfg;
    }

    /// <summary>
    /// 更新技能CD时间
    /// </summary>
    public void UpdateCD()
    {
        if (skillCfg.CD > 0)
        {
            if (IsInCD())
            {
                return;
            }

            lastUpdateTime = Time.time;
        }
    }

    /// <summary>
    /// 检查技能是否在CD中
    /// </summary>
    /// <returns>如果在CD中返回true，否则返回false</returns>
    public bool IsInCD()
    {
        if(skillCfg.CD <= 0)
            return false;

        return Time.time < lastUpdateTime + skillCfg.CD;
    }

    // 为技能增加法力（普攻/受击获取、法力分享等共用），结果裁剪到 [0, MpCap]
    public void AddMp(float add)
    {
        if (skillCfg.MpCost <= 0)
            return;
        mp = Mathf.Clamp(mp + add, 0f, MpCap);
    }

    /// <summary>MP累积上限：MpLimit>0 时为 MpLimit × MpCost，否则为 1 × MpCost</summary>
    public float MpCap => skillCfg.MpCost <= 0 ? 0f : skillCfg.MpCost * (skillCfg.MpLimit > 0 ? skillCfg.MpLimit : 1);

    // 法力燃烧：直接扣减当前技能MP（仅对设置了MpCost的技能生效），返回实际燃烧量
    public int BurnMp(float amount)
    {
        if (skillCfg.MpCost <= 0 || amount <= 0f || mp <= 0f)
            return 0;
        var before = mp;
        mp = Mathf.Clamp(mp - amount, 0f, MpCap);
        return (int)(before - mp);
    }

    // MP是否已满（未设置MpCost的技能不受MP限制）
    public bool IsMpFull()
    {
        return skillCfg.MpCost <= 0 || mp >= skillCfg.MpCost;
    }

    public bool CheckBurst(Chess target)
    {
        // 设置了MpCost的技能：MP未满时无法发动
        if (!IsMpFull())
        {
            isBurst = false;
            return false;
        }

        var rate = skillCfg.Rate;
        if (rate > 0 && rate < 1 && target != null && target != owner)
        {
            // 不再按双方属性差值放大/缩小发动概率，仅保留其他技能/机制对概率的修正(如百出)
            SkillManager.OnCheckBurst(owner, skillCfg, ref rate);
        }

        isBurst = !IsInCD() && (skillCfg.Rate <= 0 || SysRandom.Value < rate);

        // 触发条件不满足（如 hprate<50=自身生命低于50%）则本次不触发技能
        if (isBurst && !MeetTriggerCondition())
            isBurst = false;

        GameLog.Debug("CheckBurst isBurst=" + isBurst.ToString() + " skillId=" + id.ToString());
        if(isBurst)
        {
            refractUsed = false; // 新一次施放：允许折射一次
            UpdateCD();
            mpBeforeBurst = mp; // 记录发动前累积量，供"转移全部法力"类技能读取
            mp = Mathf.Max(0f, mp - skillCfg.MpCost); // 每次发动扣除 1×MpCost，剩余MP可留到下一次（MpLimit>0 时）
            RestoreMpBySoldier(); // 士兵回蓝组件：发动后按存活小兵数直接回复MP
            PlayCastSound();
        }
        // 概率发动（Rate 介于 0~1 且本次触发）：记录起手强化档位（Proc），供 PlayCastAnim 消费
        castEnhance = isBurst && skillCfg.Rate > 0f && skillCfg.Rate < 1f ? AnimEnhance.Proc : AnimEnhance.None;
        return isBurst;
    }

    /// <summary>
    /// 播放施法动作：合并「显式传入的特殊模式」与「CheckBurst 概率发动」取最高档，概率档位消费一次后清空。
    /// </summary>
    protected void PlayCastAnim(AnimEnhance enhance = AnimEnhance.None)
    {
        var final = enhance > castEnhance ? enhance : castEnhance;
        castEnhance = AnimEnhance.None;
        if (owner != null)
            owner.Anim.Play(skillCfg.Action, final);
    }

    /// <summary>
    /// 播放施法音效：取 SkillConfig.Sound（Resources/Sounds/Skill 下的文件名，不含扩展名），
    /// 在 CheckBurst 确认发动时统一调用一次；Sound 为空表示该技能不播放音效。
    /// 仅在镜头可视区域内的战斗播放；8人同场战场（两队混战/全场混战）只播人类玩家自己单位的技能音效。
    /// </summary>
    private void PlayCastSound()
    {
        if (string.IsNullOrEmpty(skillCfg.Sound) || owner == null)
            return;
        var world = WorldManager.Instance;
        if (world != null)
        {
            if (!world.ShouldPlaySkillSound(owner))
                return;
        }
        else if (!owner.presentationVisible)
        {
            return;
        }
        GameManager.Instance.PlaySound(SkillSoundDir + skillCfg.Sound);
    }

    // 技能触发条件是否满足（TriggerCondition为空表示无条件触发）
    // 支持格式：键+比较符+数值，如 hprate<50=自身生命低于50%；多条件用;分隔，全部满足才可触发
    private bool MeetTriggerCondition()
    {
        var condStr = skillCfg.TriggerCondition;
        if (string.IsNullOrEmpty(condStr))
            return true;

        foreach (var seg in condStr.Split(';'))
        {
            var s = seg.Trim();
            if (s.Length == 0)
                continue;

            // 拆分比较符（先匹配多字符 <= >= == !=，再匹配单字符 < >）
            var op = "";
            var opIdx = -1;
            for (var i = 0; i < s.Length; i++)
            {
                var two = i + 1 < s.Length ? s.Substring(i, 2) : "";
                if (two == "<=" || two == ">=" || two == "==" || two == "!=")
                {
                    op = two;
                    opIdx = i;
                    break;
                }
                var one = s[i].ToString();
                if (one == "<" || one == ">")
                {
                    op = one;
                    opIdx = i;
                    break;
                }
            }
            if (op == "" || opIdx <= 0)
            {
                GameLog.Warn("无法解析技能触发条件：" + s + "，技能id=" + skillCfg.Id);
                return false; // 配置异常时不触发，避免条件形同虚设
            }

            float val;
            if (!float.TryParse(s.Substring(opIdx + op.Length).Trim(), out val))
            {
                GameLog.Warn("技能触发条件数值无效：" + s + "，技能id=" + skillCfg.Id);
                return false;
            }

            var key = s.Substring(0, opIdx).Trim();
            // 条件键取值统一走 Chess.GetAttr（hprate=自身生命百分比0~100），不在技能侧重复维护属性映射
            int cur;
            try
            {
                cur = owner.GetAttr(key);
            }
            catch (Exception)
            {
                GameLog.Warn("未知的技能触发条件键：" + key + "，技能id=" + skillCfg.Id);
                return false; // 配置异常时不触发，避免条件形同虚设
            }

            var satisfied = false;
            switch (op)
            {
                case "<": satisfied = cur < val; break;
                case "<=": satisfied = cur <= val; break;
                case ">": satisfied = cur > val; break;
                case ">=": satisfied = cur >= val; break;
                case "==": satisfied = Mathf.Approximately(cur, val); break;
                case "!=": satisfied = !Mathf.Approximately(cur, val); break;
            }
            if (!satisfied)
                return false;
        }
        return true;
    }

    public virtual void BattleBegin()
    {

    }

    /// <summary>
    /// 每逻辑帧驱动（Chess.LogicUpdate → SkillManager.Tick）：光环等需要持续计时/消耗的技能覆写。
    /// </summary>
    public virtual void Tick(float deltaTime)
    {

    }

    /// <summary>
    /// 开局初始MP：按 SkillConfig.StartMpRate（开局MP比例，默认0）填充，mp = MpCost × StartMpRate（上限 MpCost）。
    /// 由 SkillManager.BattleBegin 在各技能 BattleBegin 之后统一调用；MpCost=0 的技能不受MP限制，无需填充。
    /// </summary>
    public void InitStartMp()
    {
        if (skillCfg == null || skillCfg.MpCost <= 0 || skillCfg.StartMpRate <= 0f)
            return;
        mp = Mathf.Clamp(skillCfg.MpCost * skillCfg.StartMpRate, 0f, MpCap);
    }

    // 死亡时触发（Chess.Ondying 调用）
    public virtual void OnDeath()
    {

    }

    public virtual void AimTarget(Chess target)
    {

    }

    public virtual void OnAttack(Chess defender, int damage)
    {
    }

    public virtual void OnAttacked(Chess attacker, int damage)
    {
    }

    // buff 移除事件：本单位任一 buff 被移除时由 Chess.OnBuffRemoved 派发（如天人守城护盾破爆炸）
    public virtual void OnBuffRemoved(Chess chess, Buff buff)
    {
    }

    // 伤害计算阶段·攻击方：调整伤害基数与倍率（普攻与技能伤害统一进入；castSkillCfg 为当前施放的技能，null=普攻）
    public virtual void BeforeCalDamage(Chess target, SkillConfig castSkillCfg, ref int damageBase, ref float damageMulti, ref string effect, string hurtTag, bool isFeedback)
    {
    }

    // 伤害计算阶段·受击方：调整受伤基数与倍率（普攻与技能伤害统一进入）
    public virtual void BeforeCalDamaged(Chess caster, SkillConfig castSkillCfg, ref int damageBase, ref float damageMulti, ref string effect, string hurtTag, bool isFeedback)
    {
    }

    public virtual bool CheckAidSkill()
    {
        return false;
    }

    public virtual void OnCheckBurst(SkillConfig checkSkillCfg, ref float rate)
    {
        
    }

    public virtual void OnAddBuff(Chess target, ref int buffId, int skillId, ref float time)
    {
        
    }

    public virtual void OnBeAddBuff(Chess caster, ref int buffId, int checkSkillId, ref float time)
    {
        
    }

    /// <summary>
    /// 护甲修正增量：物理伤害结算时，对受击方护甲的倍率增量（最终倍率 = 1 + Σ各技能增量；0=不改变护甲）。
    /// 多个技能按加法叠加：破甲类(攻击方, isAttackerSide=true)返回负值（如 -0.3 → 护甲×0.7，完全无视=返回-1）；
    /// 加甲类(受击方, isAttackerSide=false)返回正值（如 0.2 → 护甲×1.2）。
    /// 注意：不能把"DamageStrength 即生效"做进默认实现，否则扇(ModifyBuffTime)/速射(ModifyShootSpeed)等
    /// 无关技能因 DamageStrength>0 会让持有者凭空获得护甲加成，必须显式覆写。
    /// </summary>
    public virtual float GetArmorDelta(bool isAttackerSide)
    {
        return 0f;
    }

    public virtual void OnHealTarget(Chess target, int checkSkillId, ref int addon)
    {
        
    }

    /// <summary>
    /// 召唤技能单位（法术场/分身等）：在指定位置创建单位，并将技能配置的 SummonTag 标记到召唤物上
    /// </summary>
    protected Chess SummonUnit(Vector3 pos, int soldierId, string imgPath = "")
    {
        var unit = WorldManager.Instance.SpawnUnitsForRegion(owner.GetPlayerInfo(), soldierId, -1, pos, owner.side, imgPath);
        if (!string.IsNullOrEmpty(skillCfg.SummonTag))
            unit.SummonTag = skillCfg.SummonTag;
        return unit;
    }

    /// <summary>
    /// 召唤技能法术场(501001)：创建并标记 SummonTag、设置存在时长，返回召唤物与存在时长（时长同时用于技能特效生命周期）
    /// </summary>
    protected Chess SummonMagicField(Vector3 pos, out float summonTime)
    {
        var magicStub = SummonUnit(pos, CombatConst.SoldierMagicField);
        summonTime = GetSummonTime();
        magicStub.SetLifeTime(summonTime);
        return magicStub;
    }

    /// <summary>
    /// 播放范围特效（范围技能统一入口）：在 pos 处播 skillCfg.AreaEffect，缩放按 skillCfg.Area 相对基准半径放大。
    /// 特效挂在战场场景容器上而非施法者节点，落点固定，不随施法者移动/转向漂移。
    /// rotation 非空时按该朝向摆放（矩形/扇形范围需要与施法方向对齐）。
    /// AreaEffect 未配置时静默跳过（范围施法可以没有视觉表现）。
    /// </summary>
    protected GameObject PlayAreaEffect(Vector3 pos, float time = 1.3f, Quaternion? rotation = null)
    {
        if (string.IsNullOrEmpty(skillCfg.AreaEffect))
            return null;
        if (time <= 0f)
            time = skillCfg.SummonTime > 0f ? skillCfg.SummonTime : 1.3f;
        return EffectManager.PlayPosSkillEffect(pos, skillCfg.Area, skillCfg.AreaEffect, time, rotation, effectTint);
    }

    /// <summary>
    /// 播放施法自身特效（施法/触发瞬间在施法者自身身上播 skillCfg.SelfEffect，取"增益/目标"类特效）。
    /// SelfEffect 未配置时静默跳过。
    /// </summary>
    protected GameObject PlaySelfEffect(float time = 1.3f)
    {
        if (string.IsNullOrEmpty(skillCfg.SelfEffect))
            return null;
        return EffectManager.PlaySkillEffect(owner, skillCfg.SelfEffect, time, effectTint);
    }

    /// <summary>播放命中/目标特效并套用英雄专有色（技能内统一走本方法，勿直接调 EffectManager.PlaySkillEffect）</summary>
    protected GameObject PlaySkillEffect(Chess target, string effect, float time = 1.3f)
    {
        var go = EffectManager.PlaySkillEffect(target, effect, time, effectTint);
        // 非导弹命中特效：套用命中强化表现（导弹的强化由 Missile.ApplyPresentationComponents 处理）
        if (go != null && !string.IsNullOrEmpty(skillCfg.HitEffect) && effect == skillCfg.HitEffect && !HasSkillFlag("missile"))
            HitEffectPresentation.Apply(go, skillCfg, effectTint);
        return go;
    }

    /// <summary>播放常驻自身特效并套用英雄专有色</summary>
    protected GameObject PlayPersistentEffect(Chess target, string effect)
    {
        return EffectManager.PlayPersistentEffect(target, effect, effectTint);
    }

    /// <summary>播放跟随型导弹拖尾并套用英雄专有色</summary>
    protected GameObject PlayFollowMissileEffect(Chess unit, string effect, float time = 0f)
    {
        return EffectManager.PlayFollowMissileEffect(unit, effect, time, effectTint);
    }

    public float GetSummonTime()
    {
        return skillCfg.SummonTime;
    }

    // ---- 空中位移（跳跃/飞行/俯冲）通用封装 ----

    /// <summary>空中位移采样步长（秒），与战斗逻辑时钟 0.05s 对齐，保证模拟器与真机时长一致</summary>
    protected const float AirMoveStepTime = 0.05f;

    /// <summary>
    /// 进入空中位移状态：标记 owner.isJumping（位移期间外部位移技能 MoveTo 会被忽略）并锁住寻路，
    /// 保证位移动作不会被击退、换位、拖拽类技能打断，必然完整播完；仅单位死亡（销毁）会终止。
    /// 仅锁位移（地面冲锋/后退等不获得空中保命）；高空跳跃/飞行请用 BeginAirborne。须与 EndAirMove 成对调用。
    /// </summary>
    protected void BeginAirMove()
    {
        if (owner == null)
            return;
        owner.isJumping = true;
        owner.noMoveCount++;
    }

    /// <summary>结束空中位移状态：清除跳跃标记并解锁寻路</summary>
    protected void EndAirMove()
    {
        if (owner == null)
            return;
        owner.isJumping = false;
        owner.noMoveCount--;
    }

    /// <summary>
    /// 进入空中状态（高空跳跃/飞行/俯冲）：在 BeginAirMove 的位移锁定基础上追加 owner.isAirborne，
    /// 期间单位不会死亡（致命伤害保留 1 点生命）且无法被打断（位移锁定 + 免疫负面/控制 Buff）。由 JumpTo / 特化飞行技能在起跳时调用，
    /// 落地（跳跃结束）时用 EndAirborne 结束。须与 EndAirborne 成对调用。
    /// </summary>
    protected void BeginAirborne()
    {
        if (owner == null)
            return;
        BeginAirMove();
        owner.isAirborne = true;
    }

    /// <summary>结束空中状态：清除空中标记并结束空中位移锁定</summary>
    protected void EndAirborne()
    {
        if (owner == null)
            return;
        owner.isAirborne = false;
        EndAirMove();
    }

    /// <summary>
    /// 空中位移通用实现：duration 秒内按 curve(t)（t=0~1）计算每步位置并直接写入 owner 位置，结束时落到 curve(1)。
    /// 注意：须在技能顶层协程里手动逐段推进（var e = AirMove(...); while (e.MoveNext()) yield return e.Current;），
    /// 不能直接 yield return 本枚举器——模拟器桩协程不展开嵌套 IEnumerator。
    /// 位移状态由调用方用 BeginAirMove/EndAirMove（或 BeginAirborne/EndAirborne）管理。
    /// </summary>
    protected IEnumerator AirMove(float duration, Func<float, Vector3> curve, Action onComplete = null)
    {
        var total = Mathf.Max(0.05f, duration);
        var elapsed = 0f;
        while (elapsed < total)
        {
            if (owner == null || owner.hp <= 0)
                yield break;
            owner.transform.position = curve(Mathf.Clamp01(elapsed / total));
            elapsed += AirMoveStepTime;
            yield return new WaitForSeconds(AirMoveStepTime);
        }
        if (owner == null)
            yield break;
        owner.transform.position = curve(1f);
        onComplete?.Invoke();
    }

    /// <summary>
    /// 抛物线跳跃到 dest：水平方向直线插值，垂直方向叠加 4h·t(1-t) 抛物线（t=0.5 时最高 height）。
    /// 全程处于空中状态（BeginAirborne/EndAirborne：外部位移被忽略、寻路锁定、不会死亡、不可被打断），
    /// 落地（跳跃结束）时结束。
    /// 调用方须手动逐段推进：var e = JumpTo(...); while (e.MoveNext()) yield return e.Current;
    /// </summary>
    protected IEnumerator JumpTo(Vector3 dest, float height, float duration, Action onComplete = null)
    {
        if (owner == null || owner.hp <= 0)
            yield break;
        if (owner.isJumping)
        {
            GameLog.Warn("跳跃失败：单位已在空中位移中 id=" + id);
            yield break;
        }

        BeginAirborne();

        var groundY = owner.baseY + owner.heightOffset;
        var start = owner.transform.position;
        start.y = groundY;
        dest.y = groundY;

        var total = Mathf.Max(0.05f, duration);
        var elapsed = 0f;
        var alive = true;
        while (elapsed < total)
        {
            if (owner == null || owner.hp <= 0)
            {
                alive = false;
                break;
            }
            var t = Mathf.Clamp01(elapsed / total);
            var pos = Vector3.Lerp(start, dest, t);
            pos.y = groundY + 4f * height * t * (1f - t); // 抛物线：中点最高
            owner.transform.position = pos;
            elapsed += AirMoveStepTime;
            yield return new WaitForSeconds(AirMoveStepTime);
        }

        EndAirborne();
        if (!alive || owner == null)
            yield break;
        owner.transform.position = dest;
        onComplete?.Invoke();
    }

}
