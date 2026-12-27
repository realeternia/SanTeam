using UnityEngine;
using CommonConfig;

// 战斗信息栏属性评级：攻击/生命按绝对刻度映射到 D~EX+
// 刻度范围：D 起点 = 1 星 Q1 卡的最弱基础数值，SSS 顶端 = 满星 Q5 卡的最强基础数值
// 档位之间等比递增（越高级的区间越宽），超出 SSS 顶端（装备/Buff 加成）继续走 EX / EX+
public static class BattleGrade
{
    // 由低到高的完整档位序列
    private static readonly string[] Tiers =
    {
        "D", "D+", "C", "C+", "B", "B+", "A", "A+", "S", "S+", "SS", "SS+", "SSS", "EX", "EX+"
    };
    // D~SSS 共 13 档铺满 [min, max]，EX/EX+ 依次再向上各占一个等比区间
    private const int MainTierCount = 13;

    private static bool inited;
    private static float atkMin;
    private static float atkRatio;
    private static float hpMin;
    private static float hpRatio;

    public static string GetAtkGrade(int value)
    {
        EnsureInit();
        return Calc(value, atkMin, atkRatio);
    }

    public static string GetHpGrade(int value)
    {
        EnsureInit();
        return Calc(value, hpMin, hpRatio);
    }

    // 档位序号（用于取 SysColor.Grade.Tiers 颜色）
    public static int GetTierIndex(string tier)
    {
        if (string.IsNullOrEmpty(tier))
            return 0;
        for (int i = 0; i < Tiers.Length; i++)
        {
            if (Tiers[i] == tier)
                return i;
        }
        return 0;
    }

    private static string Calc(float value, float min, float ratio)
    {
        if (min <= 0f || ratio <= 1f)
            return "-";
        if (value <= min)
            return Tiers[0];
        // 加极小容差，避免顶端数值恰好等于 max 时因浮点误差落到下一档
        int index = Mathf.FloorToInt(Mathf.Log(value / min) / Mathf.Log(ratio) + 0.0001f);
        if (index < 0)
            index = 0;
        if (index >= Tiers.Length)
            index = Tiers.Length - 1;
        return Tiers[index];
    }

    // 首次使用时按英雄配置全表 + 星级/品质成长系数算出攻击/生命刻度
    private static void EnsureInit()
    {
        if (inited)
            return;
        inited = true;

        if (CombatConst.StarStatFactors == null || CombatConst.StarStatFactors.Length == 0
            || CombatConst.QualityAttrFactors == null || CombatConst.QualityAttrFactors.Length == 0)
        {
            GameLog.Error("BattleGrade 初始化失败：星级/品质成长系数表为空");
            atkMin = hpMin = 1f;
            atkRatio = hpRatio = 1f;
            return;
        }

        float minStar = CombatConst.StarStatFactors[0];
        float maxStar = CombatConst.StarStatFactors[CombatConst.StarStatFactors.Length - 1];
        int qualityCount = CombatConst.QualityAttrFactors.Length;

        // 每张卡的品质是固定的（由剧本 Scenario 决定），所以强弱上下限要按各自的品质系数算，
        // 不能拿「基础最高值 × 最大品质系数」这种现实中不存在的组合
        float atkLowest = 0f;
        float atkHighest = 0f;
        float hpLowest = 0f;
        float hpHighest = 0f;
        bool hasValue = false;
        var list = HeroConfig.ConfigList;
        if (list != null)
        {
            foreach (var cfg in list)
            {
                if (cfg == null || cfg.Atk <= 0 || cfg.Hp <= 0)
                    continue;
                int quality = HeroScenario.GetQuality(cfg);
                if (quality <= 0)
                    continue;
                float qf = CombatConst.QualityAttrFactors[Mathf.Clamp(quality - 1, 0, qualityCount - 1)];
                float aLo = cfg.Atk * minStar * qf;
                float aHi = cfg.Atk * maxStar * qf;
                float hLo = cfg.Hp * minStar * qf;
                float hHi = cfg.Hp * maxStar * qf;
                if (!hasValue)
                {
                    atkLowest = aLo;
                    atkHighest = aHi;
                    hpLowest = hLo;
                    hpHighest = hHi;
                    hasValue = true;
                    continue;
                }
                atkLowest = Mathf.Min(atkLowest, aLo);
                atkHighest = Mathf.Max(atkHighest, aHi);
                hpLowest = Mathf.Min(hpLowest, hLo);
                hpHighest = Mathf.Max(hpHighest, hHi);
            }
        }

        if (!hasValue)
        {
            GameLog.Error("BattleGrade 初始化失败：HeroConfig 中找不到有效的攻击/生命基础值");
            atkMin = hpMin = 1f;
            atkRatio = hpRatio = 1f;
            return;
        }

        atkMin = atkLowest;
        hpMin = hpLowest;
        atkRatio = Mathf.Pow(Mathf.Max(atkHighest, atkMin * 1.01f) / atkMin, 1f / (MainTierCount - 1));
        hpRatio = Mathf.Pow(Mathf.Max(hpHighest, hpMin * 1.01f) / hpMin, 1f / (MainTierCount - 1));
    }
}
