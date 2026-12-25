using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using CommonConfig;
using UnityEditor;

/// <summary>
/// 技能动作（SkillConfig.Action）校验工具：
/// · Action 必须是 UnitHero.controller 中存在的 AnimatorState 名（否则报错）；
/// · 主动施法脚本（SkillCom*/SkillAid*）的 Action 为空视为漏配（有 MP 消耗报错，无 MP 的周期施法仅提示）；
/// · 动作约定：普攻 sway（Chess 硬编码）、普通近战技能 spin、位移类技能 saw、远程技能 throw、
///   光环/辅助/强化 Buff/治疗/召唤等技能 flipspin；
/// · 默认映射表按「ScriptName 优先、Template 兜底」，仅用于漏配建议与提示，不强制覆盖已有手配。
/// 菜单：Tools/技能配置/校验技能 Action
/// </summary>
public static class SkillActionValidator
{
    private const string ControllerPath = "Assets/Resources/Anims/UnitHero.controller";
    private const string MenuPath = "Tools/技能配置/校验技能 Action";

    /// <summary>按 ScriptName 的默认 Action（优先于 Template）</summary>
    private static readonly Dictionary<string, string> ScriptDefaultActions = new Dictionary<string, string>
    {
        // 通用战斗脚本：伤害类默认近战 spin，远程/弹道类默认 throw
        {"SkillComDamageSingle", "spin"},
        {"SkillComDamageArea", "spin"},
        {"SkillComDamageShockWave", "throw"},
        {"SkillComDamageJumpChain", "throw"},
        {"SkillComDamageHitRegion", "throw"},
        // 光环/辅助/强化/治疗/防御统一 flipspin
        {"SkillComBuffSingle", "flipspin"},
        {"SkillComBuffArea", "flipspin"},
        {"SkillComBuffAura", "flipspin"},
        {"SkillComHealSingle", "flipspin"},
        {"SkillComHealArea", "flipspin"},
        {"SkillComHealAreaCasting", "flipspin"},
        {"SkillComHealJumpChain", "flipspin"},
        {"SkillComDefendBefore", "flipspin"},
        {"SkillComInitAttr", ""},
        // 辅助/特化脚本
        {"SkillAidSpinAttack", "spin"},
        {"SkillAidDamageSingleJump", "saw"},
        {"SkillAidDamageLineCharge", "saw"},
        {"SkillAidDamageChainBlink", "saw"},
        {"SkillAidDamageSingleDashStealth", "saw"},
        {"SkillAidDamageAxeBoomerang", "throw"},
        {"SkillAidDamageSpiralAxe", "throw"},
        {"SkillAidDamageCastingBarrage", "throw"},
        {"SkillAidDamageCastingLine", "throw"},
        {"SkillAidDamageCastingFrontal", "throw"},
        {"SkillAidDamageCastingDrain", "throw"},
        {"SkillAidDamageCastingDrainLaser", "throw"},
        {"SkillAidDamageLineLaser", "throw"},
        {"SkillAidDamageLineVolley", "throw"},
        {"SkillAidDamageMissileExplode", "throw"},
        {"SkillAidDamageShockWaveRing", "throw"},
        {"SkillAidDamageAreaWall", "throw"},
        {"SkillAidAreaWallBuff", "throw"},
        {"SkillAidDamageAreaChain", "throw"},
        {"SkillAidDamageAreaTeamBuff", "spin"},
        {"SkillAidDamageSingleBlindHeal", "throw"},
        {"SkillAidDamageSingleSummon", "flipspin"},
        {"SkillAidSummonSingleClone", "flipspin"},
        {"SkillAidHealSingleLowHp", "flipspin"},
        // 装备/羁绊里会播动作的脚本
        {"SkillEquipHitWall", "throw"},
        {"SkillEquipAttackShieldPierce", "spin"},
        {"SkillEquipAttackArmorPierce", ""},
        {"SkillBondAttackSpeedAttack", "flipspin"},
        {"SkillBondBacklineStrike", "throw"},
        {"SkillBondHitFireArea", "throw"},
        {"SkillBondHitRepeat", "spin"},
        {"SkillBondAreaBuff", "flipspin"},
        {"SkillBondAttackedShield", "flipspin"},
        {"SkillBondBuffLowHp", "flipspin"},
        {"SkillBondSelfBuff", "flipspin"},
        {"SkillBondSelfShield", "flipspin"},
        {"SkillBondInitAttrChange", "flipspin"},
    };

    /// <summary>按 Template 的默认 Action（ScriptName 未登记时兜底）</summary>
    private static readonly Dictionary<string, string> TemplateDefaultActions = new Dictionary<string, string>
    {
        {"光环中", "flipspin"},
        {"单体伤害大", "spin"},
        {"单体伤害中", "spin"},
        {"单体伤害小", "spin"},
        {"群体伤害自身中心中", "spin"},
        {"群体伤害自身中心小", "spin"},
        {"群体伤害近距离大", "throw"},
        {"群体伤害近距离中", "throw"},
        {"群体伤害近距离小", "throw"},
        {"冲击波伤害大", "throw"},
        {"冲击波伤害中", "throw"},
        {"冲击波伤害小", "throw"},
        {"持续伤害大", "throw"},
        {"持续伤害小", "throw"},
        {"跳跃弹射-伤害大", "throw"},
        {"跳跃弹射-伤害中", "throw"},
        {"跳跃弹射-治疗中", "flipspin"},
        {"单体治疗中", "flipspin"},
        {"单体治疗小", "flipspin"},
        {"范围治疗大", "flipspin"},
        {"范围治疗中", "flipspin"},
        {"范围治疗小", "flipspin"},
        {"持续治疗中", "flipspin"},
        {"单体友方增益", "flipspin"},
        {"群体友方增益", "flipspin"},
        {"自身强化", "flipspin"},
        {"防御", "flipspin"},
        {"初始属性", ""},
    };

    /// <summary>主动施法脚本：这些脚本施放时会调用 PlayerAnim(skillCfg.Action)</summary>
    private static readonly HashSet<string> ActiveCastScripts = new HashSet<string>
    {
        "SkillComDamageSingle", "SkillComDamageArea", "SkillComDamageShockWave",
        "SkillComDamageJumpChain", "SkillComDamageHitRegion",
        "SkillComBuffSingle", "SkillComBuffArea", "SkillComBuffAura",
        "SkillComHealSingle", "SkillComHealArea", "SkillComHealAreaCasting", "SkillComHealJumpChain",
        "SkillComDefendBefore",
        "SkillAidSpinAttack", "SkillAidDamageSingleJump", "SkillAidDamageLineCharge",
        "SkillAidDamageAxeBoomerang", "SkillAidDamageSpiralAxe",
        "SkillAidDamageCastingBarrage", "SkillAidDamageCastingLine", "SkillAidDamageCastingFrontal",
        "SkillAidDamageCastingDrain", "SkillAidDamageCastingDrainLaser",
        "SkillAidDamageLineLaser", "SkillAidDamageLineVolley", "SkillAidDamageMissileExplode",
        "SkillAidDamageShockWaveRing", "SkillAidDamageAreaWall", "SkillAidAreaWallBuff",
        "SkillAidDamageAreaChain", "SkillAidDamageAreaTeamBuff", "SkillAidDamageChainBlink",
        "SkillAidDamageSingleDashStealth", "SkillAidDamageSingleSummon", "SkillAidSummonSingleClone",
        "SkillAidDamageSingleBlindHeal", "SkillAidHealSingleLowHp",
    };

    [MenuItem(MenuPath)]
    public static void ValidateFromMenu()
    {
        Validate();
    }

    /// <summary>执行校验：返回是否无错误。错误用 GameLog.Error，提示用 GameLog.Warn/Info。</summary>
    public static bool Validate()
    {
        var states = LoadControllerStates();
        if (states.Count == 0)
        {
            GameLog.Error("技能动作校验：读取控制器状态表失败 " + ControllerPath);
            return false;
        }

        var errorCount = 0;
        var warnCount = 0;
        var mismatchCount = 0;
        var seen = new HashSet<string>();

        foreach (var cfg in SkillConfig.ConfigList)
        {
            if (cfg == null || string.IsNullOrEmpty(cfg.Sname) || !seen.Add(cfg.Sname))
                continue;

            var action = cfg.Action ?? "";
            var defaultAction = GetDefaultAction(cfg);

            // 1. Action 必须是 controller 中存在的状态名
            if (action.Length > 0 && !states.Contains(action))
            {
                GameLog.Error($"技能动作非法：{cfg.Sname}（{cfg.Name}）Action=\"{action}\" 不在 {ControllerPath} 状态表内（可用：{string.Join("/", states)}）");
                errorCount++;
                continue;
            }

            // 2. 主动施法脚本漏配 Action
            if (ActiveCastScripts.Contains(cfg.ScriptName) && action.Length == 0)
            {
                var suggest = string.IsNullOrEmpty(defaultAction) ? "" : $"，建议默认动作 \"{defaultAction}\"";
                if (cfg.MpCost > 0f)
                {
                    GameLog.Error($"技能动作漏配：{cfg.Sname}（{cfg.Name}）脚本={cfg.ScriptName} 有 MP 消耗但 Action 为空{suggest}");
                    errorCount++;
                }
                else if (cfg.CD > 0f)
                {
                    GameLog.Warn($"技能动作未配：{cfg.Sname}（{cfg.Name}）脚本={cfg.ScriptName} 无 MP 周期施放但 Action 为空（不需要动作可忽略）{suggest}");
                    warnCount++;
                }
            }

            // 3. 与默认映射不一致：仅统计提示，不强制
            if (action.Length > 0 && !string.IsNullOrEmpty(defaultAction) && action != defaultAction)
                mismatchCount++;
        }

        if (errorCount == 0 && warnCount == 0)
            GameLog.Info($"技能动作校验通过：共 {seen.Count} 个技能，全部 Action 合法且主动技能无漏配（与默认映射不一致 {mismatchCount} 个，仅提示）");
        else
            GameLog.Info($"技能动作校验完成：技能 {seen.Count} 个，错误 {errorCount} 个，提示 {warnCount} 个，与默认映射不一致 {mismatchCount} 个");

        return errorCount == 0;
    }

    /// <summary>读取 UnitHero.controller 的全部 AnimatorState 名（解析控制器 YAML 中的 !u!1102 块）</summary>
    private static HashSet<string> LoadControllerStates()
    {
        var states = new HashSet<string>();
        if (!File.Exists(ControllerPath))
        {
            GameLog.Error("技能动作校验：找不到控制器文件 " + ControllerPath);
            return states;
        }
        var text = File.ReadAllText(ControllerPath);
        foreach (Match m in Regex.Matches(text, @"--- !u!1102 &-?\d+[\s\S]*?m_Name: ([^\r\n]+)"))
            states.Add(m.Groups[1].Value.Trim());
        return states;
    }

    /// <summary>取默认动作：ScriptName 优先，Template 兜底；未登记返回 null</summary>
    private static string GetDefaultAction(SkillConfig cfg)
    {
        if (!string.IsNullOrEmpty(cfg.ScriptName) && ScriptDefaultActions.TryGetValue(cfg.ScriptName, out var byScript))
            return byScript;
        if (!string.IsNullOrEmpty(cfg.Template) && TemplateDefaultActions.TryGetValue(cfg.Template, out var byTemplate))
            return byTemplate;
        return null;
    }
}
