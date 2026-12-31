using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CommonConfig;
using UnityEngine;

public static class ConfigManager
{
    private static Dictionary<int, Dictionary<int, int>> heroFriendDict = new Dictionary<int, Dictionary<int, int>>();
    private static Dictionary<int, HashSet<int>> heroFriendInfoDict = new Dictionary<int, HashSet<int>>(); // heroId, heroId, level
    // 好友连锁·特殊：英雄 -> (好友 -> 关联技能缩写Sname / 连线颜色)，仅在关系配置了 SkillId(非空) 时记录
    private static Dictionary<int, Dictionary<int, string>> heroFriendSkillDict = new Dictionary<int, Dictionary<int, string>>();
    // 英雄可切换技能：heroId -> 选项列表（首项固定为 HeroConfig.Skill1），PostModify 中构建
    private static Dictionary<int, List<string>> heroSkillChooseDict = new Dictionary<int, List<string>>();
    // 英雄专属技能描述缓存：key = 技能行Id_heroId_withNext_剧本Id；配置重载时清空，剧本切换靠 key 隔离
    private static Dictionary<string, string> heroSkillDescriptCache = new Dictionary<string, string>();
    private static Dictionary<int, Dictionary<int, string>> heroFriendColorDict = new Dictionary<int, Dictionary<int, string>>();
    private static Dictionary<string, JobConfig> jobDict = new Dictionary<string, JobConfig>();
    private static Dictionary<string, SkillConfig> skillDict = new Dictionary<string, SkillConfig>();

    private static bool hasInit = false;

    /// <summary>主公（王）的职业短名</summary>
    private const string KingJobName = "王";

    public static void Init()
    {
        if (hasInit)
            return;
        hasInit = true;
        
        HeroConfig.Load();
        ScenarioConfig.Load();
        SkillConfig.Load();
        SkillBaseConfig.Load();
        SkillTemplateConfig.Load();
        SkillTemplateComponentConfig.Load();
        BuffConfig.Load();
        ItemConfig.Load();
        SoldierConfig.Load();
        GameRoundConfig.Load();
        MapConfig.Load();
        PlayerConfig.Load();
        HeroFriendConfig.Load();
        PlayerLevelConfig.Load();
        SoldierLevelConfig.Load();
        FormulaLearnAttrConfig.Load();
        JobConfig.Load();
        ForceConfig.Load();
        HeroAttrConfig.Load();
        SystemAttrConfig.Load();
        ItemCombineConfig.Load();
        DivinationConfig.Load();
        EffectConfig.Load();
        StudentTalentConfig.Load();
        StudentQuizConfig.Load();
        GameTangramConfig.Load();
        GameHuarongConfig.Load();
        EndRewardConfig.Load();

        ConfigManager.PostModify();      

        GameLog.Debug("ConfigManager Init fin");
    }

    public static void PostModify()
    {
        HeroScenario.Reset();
        heroSkillDescriptCache.Clear();
        ApplySkillBase();
        foreach (var jobCfg in JobConfig.ConfigList)
        {
            jobDict.Add(jobCfg.NameS, jobCfg);
        }      
        foreach (var skillCfg in SkillConfig.ConfigList)
        {
            // 每个技能在配置表中展开为1-5级多行，按缩写去重时优先取5级作为代表（数值各级相同）
            if (!skillDict.ContainsKey(skillCfg.Sname) || skillCfg.Lv == 5)
                skillDict[skillCfg.Sname] = skillCfg;
        }

        // 英雄品质/阵营不再写回 HeroConfig，统一由 HeroScenario 按当前剧本的 Scenario1/2/3/4 字段解析。
        // 数值写回（百分比语义）：HeroConfig 数值列 = 相对 JobConfig 职业基准的百分比修正（0=无修正用基准，非0=±%）
        foreach (var heroCfg in HeroConfig.ConfigList)
        {
            var jobCfg = GetJobConfig(heroCfg.Job);
            if (jobCfg == null)
            {
                GameLog.Error(string.Format("ConfigManager.PostModify: 英雄[{0}]职业[{1}]缺少 JobConfig，无法写回基准属性", heroCfg.Name, heroCfg.Job));
                continue;
            }

            // 法术倍率：英雄配置为0时继承职业值，非0时用英雄值覆盖（法系 扇/相/棋/鼓/琴/医 职业值为1.5）
            float magicRate = Mathf.Approximately(heroCfg.MagicRate, 0f) ? jobCfg.MagicRate : heroCfg.MagicRate;

            // 次级面板（移速/射程/攻速/护甲/魔抗/生命回复）：写回 = 职业基准×(1+修正%/100)，不乘品质系数
            heroCfg.MoveSpeed = (int)Math.Round(jobCfg.MoveSpeed * (100f + heroCfg.MoveSpeed) / 100f);
            heroCfg.Range = (int)Math.Round(jobCfg.Range * (100f + heroCfg.Range) / 100f);
            heroCfg.AtkSpeed = (int)Math.Round(jobCfg.AtkSpeed * (100f + heroCfg.AtkSpeed) / 100f);
            heroCfg.Armor = (int)Math.Round(jobCfg.Armor * (100f + heroCfg.Armor) / 100f);
            heroCfg.MagicRes = (int)Math.Round(jobCfg.MagicRes * (100f + heroCfg.MagicRes) / 100f);
            heroCfg.HpRegen = (int)Math.Round(jobCfg.HpRegen * (100f + heroCfg.HpRegen) / 100f);
            // 法力回复加成（%）为百分比语义：职业基准 + 英雄修正（加法叠加，不做基准倍乘），
            // 避免职业基准为 0 时英雄修正被清零
            heroCfg.MpRegen = jobCfg.MpRegen + heroCfg.MpRegen;
            heroCfg.Ap = (int)Math.Round(jobCfg.Ap * (100f + heroCfg.Ap) / 100f);
            // 主属性（攻击/生命）：先缓存“品质无关基准” = 职业基准×(1+修正%/100)（攻击再÷法术倍率 MagicRate），
            // 实际面板由 HeroScenario 按当前剧本品质乘以 CombatConst.QualityAttrFactors[Q-1]（Q1=×1、Q2=×1.31、Q3=×1.51、Q4=×1.65、Q5=×1.76）
            // 注：法术(Ap) 不乘品质系数（保持次级面板口径），仅攻击/生命参与品质加成
            float baseAtk = jobCfg.Atk * (100f + heroCfg.Atk) / 100f / magicRate;
            float baseHp = jobCfg.Hp * (100f + heroCfg.Hp) / 100f;
            HeroScenario.RegisterBaseHeroPanel(heroCfg.Id, baseAtk, baseHp);

            // 英雄专属技能（HeroConfig.Skill1 指向的技能缩写）的伤害/治疗基值修正：
            //   ①品质：伤害 × CombatConst.QualitySkillDamageFactors[Q-1]、治疗 × CombatConst.QualitySkillHealFactors[Q-1]（由 HeroScenario 按当前剧本品质应用）
            //   ②MP消耗：× MpCost/CombatConst.SkillMpStandard（基准MpCost=100，钳制到[SkillMpFactorMin,SkillMpFactorMax]）
            //   ③法术倍率：× MagicRate（法系技能更强，与英雄攻击÷MagicRate对冲）
            // 这里只缓存原始强度与②③系数，切换剧本时由 HeroScenario 重新烘焙，保证技能数值与当前剧本品质一致。
            // 技能数值行按 Sname 唯一归属一名英雄；职业兵种技能/好友连锁技能/道具技能的 Sname 非英雄名，不参与该修正。
            if (string.IsNullOrEmpty(heroCfg.Skill1))
                continue;
            foreach (var skillCfg in SkillConfig.ConfigList)
            {
                if (skillCfg.Sname != heroCfg.Skill1)
                    continue;
                float mpFactor = Mathf.Clamp(skillCfg.MpCost / CombatConst.SkillMpStandard,
                    CombatConst.SkillMpFactorMin, CombatConst.SkillMpFactorMax);
                HeroScenario.RegisterBaseSkillStrength(heroCfg.Id, skillCfg, skillCfg.DamageStrength, skillCfg.HealStrength, mpFactor * magicRate);
            }
        }

        // 构建英雄可切换技能列表（含 Skill1），并登记为专属技能（不重复烘焙强度）
        BuildHeroSkillChooseCache();

        // 按当前剧本烘焙英雄面板与专属技能强度（新游戏/读档切换剧本时由 HeroScenario.SetCurrent 再次调用）
        HeroScenario.SetCurrent(HeroScenario.CurrentId);

        // 好友关系缓存在此先按静态配置建好；InitFriend 增删动态好友组后会再次重建
        RebuildHeroFriendDicts();
    }

    /// <summary>
    /// 模板化技能的"待应用"数据替换：SkillConfig 为唯一数据源，效果列平时直接生效；
    /// 仅当 SkillBaseConfig 里存在待应用行（工具「应用」前的暂存）时，才用同 Id 行覆盖对应效果列。
    /// </summary>
    private static void ApplySkillBase()
    {
        if (SkillBaseConfig.ConfigList.Count == 0)
        {
            GameLog.Debug("ConfigManager.ApplySkillBase: 无待应用数据，跳过");
            return;
        }

        int applied = 0;
        foreach (var skillCfg in SkillConfig.ConfigList)
        {
            if (string.IsNullOrEmpty(skillCfg.Template))
                continue;
            if (!SkillBaseConfig.HasConfig(skillCfg.Id))
            {
                // 无待应用行 = 使用 SkillConfig 自身数值，属正常状态
                continue;
            }

            // 只覆盖模板/组件能改写的效果列；身份列与表现列（ScriptName/Action/特效/Icon/Link/
            // DamageType/HurtTag/ItemId）一律以 SkillConfig 为准，避免 SkillBase 生成后
            // 表现层改动被旧值回写吞掉。StartMpRate 仅在组件显式配置（>0）时覆盖，保留手配值。
            var baseCfg = SkillBaseConfig.GetConfig(skillCfg.Id);
            skillCfg.Rate = baseCfg.Rate;
            skillCfg.CD = baseCfg.CD;
            skillCfg.MpCost = baseCfg.MpCost;
            if (baseCfg.StartMpRate > 0f)
                skillCfg.StartMpRate = baseCfg.StartMpRate;
            if (baseCfg.MpLimit > 0)
                skillCfg.MpLimit = baseCfg.MpLimit;
            skillCfg.TriggerCondition = baseCfg.TriggerCondition;
            skillCfg.Range = baseCfg.Range;
            skillCfg.Area = baseCfg.Area;
            skillCfg.SelectOnly = baseCfg.SelectOnly;
            skillCfg.SelectFirst = baseCfg.SelectFirst;
            skillCfg.TargetType = baseCfg.TargetType;
            skillCfg.TargetCount = baseCfg.TargetCount;
            skillCfg.DamageStrength = baseCfg.DamageStrength;
            skillCfg.HealStrength = baseCfg.HealStrength;
            skillCfg.Strength2 = baseCfg.Strength2;
            skillCfg.StrengthBuff1 = baseCfg.StrengthBuff1;
            skillCfg.BuffId = baseCfg.BuffId;
            skillCfg.BuffTime = baseCfg.BuffTime;
            skillCfg.SummonTag = baseCfg.SummonTag;
            skillCfg.SummonCount = baseCfg.SummonCount;
            skillCfg.SummonTime = baseCfg.SummonTime;
            skillCfg.SummonHitInterval = baseCfg.SummonHitInterval;
            skillCfg.SummonSpeed = baseCfg.SummonSpeed;
            applied++;
        }
        GameLog.Debug(string.Format("ConfigManager.ApplySkillBase: 模板化技能数据替换 {0} 行", applied));
    }

    public static void InitFriend()
    {
        // 先收集需要移除的键，然后移除
        List<int> idsToRemove = new List<int>();
        foreach (var config in HeroFriendConfig.ConfigList)
        {
            if (config.Id >= 1000)  // 注意这里应该是Id而不是id
                idsToRemove.Add(config.Id);
        }
        
        foreach (int id in idsToRemove)
            HeroFriendConfig.Remove(id);

        foreach(var f in GameManager.Instance.friendRdData)
        {
            GameLog.Debug($"创建{f.id} / {f.name} 配对: {string.Join(",", f.friendIds.Select(id => HeroConfig.GetConfig(id).Name))}");
            var config = new HeroFriendConfig(f.id, f.name, 2, "", f.friendIds, "", "");
            HeroFriendConfig.Add(f.id, config);
        }

        RebuildHeroFriendDicts();
    }

    /// <summary>
    /// 按 HeroFriendConfig 重建好友关系缓存（两两配对/成员组/特殊连锁/连线色）。
    /// 配置加载后（PostModify）与 InitFriend 增删动态好友组后都要重建：
    /// 编辑器工具（如预设模拟器）只走 Init()，不经过 InitFriend，也必须能拿到好友组信息。
    /// </summary>
    private static void RebuildHeroFriendDicts()
    {
        heroFriendDict.Clear();
        heroFriendInfoDict.Clear();
        heroFriendSkillDict.Clear();
        heroFriendColorDict.Clear();
        foreach (var heroFriendCfg in HeroFriendConfig.ConfigList)
        {
            var friendIds = heroFriendCfg.Heros;
            for (int i = 0; i < friendIds.Length; i++)
            {
                for (int j = i + 1; j < friendIds.Length; j++)
                {
                    int id1 = friendIds[i];
                    int id2 = friendIds[j];

                    // 双向添加，确保两两配对
                    if (!heroFriendDict.ContainsKey(id1))
                        heroFriendDict.Add(id1, new Dictionary<int, int>());
                    heroFriendDict[id1][id2] = Math.Max(heroFriendCfg.Level, heroFriendDict[id1].ContainsKey(id2) ? heroFriendDict[id1][id2] : 0);

                    if (!heroFriendDict.ContainsKey(id2))
                        heroFriendDict.Add(id2, new Dictionary<int, int>());
                    heroFriendDict[id2][id1] = Math.Max(heroFriendCfg.Level, heroFriendDict[id2].ContainsKey(id1) ? heroFriendDict[id2][id1] : 0);

                    // 记录该关系行配置的连线颜色（普通/特殊通用；同一对先配先得，未配置跳过）
                    AddFriendPairColor(id1, id2, heroFriendCfg.LineColor);

                    // 特殊连锁（配置了关联技能）：记录技能缩写与连线颜色
                    if (!string.IsNullOrEmpty(heroFriendCfg.SkillId))
                        AddFriendSpecialPair(id1, id2, heroFriendCfg.SkillId, heroFriendCfg.LineColor);

                }
                if (!heroFriendInfoDict.ContainsKey(friendIds[i]))
                    heroFriendInfoDict.Add(friendIds[i], new HashSet<int>());
                heroFriendInfoDict[friendIds[i]].Add(heroFriendCfg.Id);
            }
        }
    }

    // 双向记录一对英雄的特殊连锁关联技能缩写与连线颜色（同一对保留先配置的）
    private static void AddFriendSpecialPair(int id1, int id2, string skillSname, string lineColor)
    {
        if (!heroFriendSkillDict.ContainsKey(id1))
            heroFriendSkillDict.Add(id1, new Dictionary<int, string>());
        if (!heroFriendSkillDict[id1].ContainsKey(id2))
        {
            heroFriendSkillDict[id1][id2] = skillSname;
            if (!heroFriendColorDict.ContainsKey(id1))
                heroFriendColorDict.Add(id1, new Dictionary<int, string>());
            heroFriendColorDict[id1][id2] = lineColor;
        }

        if (!heroFriendSkillDict.ContainsKey(id2))
            heroFriendSkillDict.Add(id2, new Dictionary<int, string>());
        if (!heroFriendSkillDict[id2].ContainsKey(id1))
        {
            heroFriendSkillDict[id2][id1] = skillSname;
            if (!heroFriendColorDict.ContainsKey(id2))
                heroFriendColorDict.Add(id2, new Dictionary<int, string>());
            heroFriendColorDict[id2][id1] = lineColor;
        }
    }

    // 记录一对英雄的连线颜色（未配置跳过；同一对保留先配置的）
    private static void AddFriendPairColor(int id1, int id2, string lineColor)
    {
        if (string.IsNullOrEmpty(lineColor))
            return;
        if (!heroFriendColorDict.ContainsKey(id1))
            heroFriendColorDict.Add(id1, new Dictionary<int, string>());
        if (!heroFriendColorDict[id1].ContainsKey(id2))
            heroFriendColorDict[id1][id2] = lineColor;
        if (!heroFriendColorDict.ContainsKey(id2))
            heroFriendColorDict.Add(id2, new Dictionary<int, string>());
        if (!heroFriendColorDict[id2].ContainsKey(id1))
            heroFriendColorDict[id2][id1] = lineColor;
    }

    // 好友连锁·特殊：返回两个英雄之间的关联技能缩写（非空表示特殊连线，空表示普通连线）
    public static string GetFriendSkillId(int heroId, int friendId)
    {
        if (heroFriendSkillDict.TryGetValue(heroId, out Dictionary<int, string> value))
            return value.ContainsKey(friendId) ? value[friendId] : "";
        return "";
    }

    // 好友连锁·特殊：返回两个英雄之间特殊连线的颜色（未配置则返回空字符串）
    public static string GetFriendLineColor(int heroId, int friendId)
    {
        if (heroFriendColorDict.TryGetValue(heroId, out Dictionary<int, string> value))
            return value.ContainsKey(friendId) ? value[friendId] : "";
        return "";
    }

    public static int GetFriendLevel(int heroId, int friendId)
    {
        if (heroFriendDict.TryGetValue(heroId, out Dictionary<int, int> value))
        {   
            return value.ContainsKey(friendId) ? value[friendId] : 0;
        }
        return 0;
    }
    
    public static HashSet<int> GetHeroFriendInfo(int heroId)
    {
        if (heroFriendInfoDict.TryGetValue(heroId, out HashSet<int> value))
        {
            return value;
        }
        return null;
    }

    // 英雄是否属于指定技能缩写的好友羁绊组（道具使用限制等按技能缩写判定时复用，如万民书限定「仁」）
    public static bool HeroHasFriendSkill(int heroId, string sname)
    {
        if (string.IsNullOrEmpty(sname))
            return true;

        var relIds = GetHeroFriendInfo(heroId);
        if (relIds == null)
            return false;

        foreach (var relId in relIds)
        {
            var relCfg = HeroFriendConfig.GetConfig(relId);
            if (relCfg != null && relCfg.SkillId == sname)
                return true;
        }
        return false;
    }

    // 英雄技能列表：职业兵种技能 + 个人技能(Skill1)，按缩写去重。
    // 默认取各缩写的1级行（界面显示统一1级）。战斗创建后按来源修正：
    // 个人技能按卡片等级、兵种技能由JobLinkManager、好友特殊技能由FriendLineManager 各自 SetLevel 匹配 Sname+等级 的行。
    // 配置中未登记的缩写（如技能表缺失）跳过并告警，避免绑定固定Id时抛异常。
    public static List<SkillConfig> GetHeroSkillConfigs(HeroConfig heroCfg)
    {
        return GetHeroSkillConfigs(heroCfg, null);
    }

    // 指定玩家上下文：个人技能使用该玩家当前选择的技能（AI/无记录回退 Skill1）
    public static List<SkillConfig> GetHeroSkillConfigs(HeroConfig heroCfg, PlayerInfo player)
    {
        var list = new List<SkillConfig>();
        var jobCfg = GetJobConfig(heroCfg.Job);
        if (jobCfg != null)
            AddHeroSkillCfg(list, jobCfg.NameS);
        AddHeroSkillCfg(list, GetHeroSkillSname(heroCfg, player));
        return list;
    }

    // 英雄当前使用的专属技能缩写：玩家有合法选择则用选择，否则回退 Skill1
    public static string GetHeroSkillSname(HeroConfig heroCfg, PlayerInfo player)
    {
        if (heroCfg == null)
            return null;
        if (player == null || player.isAI)
            return heroCfg.Skill1;
        string chosen = player.GetHeroSkillSname(heroCfg.Id, heroCfg.Skill1);
        if (string.IsNullOrEmpty(chosen) || chosen == heroCfg.Skill1)
            return heroCfg.Skill1;
        if (!IsHeroSkillChooseOption(heroCfg, chosen))
        {
            GameLog.Warn($"ConfigManager.GetHeroSkillSname: 英雄[{heroCfg.Name}]选择的技能[{chosen}]已不在SkillChoose中，回退Skill1");
            return heroCfg.Skill1;
        }
        return chosen;
    }

    // 英雄可切换技能列表（首项为 Skill1）；未构建缓存时返回只含 Skill1 的列表
    public static List<string> GetHeroSkillChooseOptions(HeroConfig heroCfg)
    {
        if (heroCfg == null)
            return new List<string>();
        if (heroSkillChooseDict.TryGetValue(heroCfg.Id, out var options))
            return options;
        return new List<string> { heroCfg.Skill1 };
    }

    // 是否为该英雄的可切换技能选项
    public static bool IsHeroSkillChooseOption(HeroConfig heroCfg, string sname)
    {
        if (heroCfg == null || string.IsNullOrEmpty(sname))
            return false;
        return GetHeroSkillChooseOptions(heroCfg).Contains(sname);
    }

    // 构建可切换技能缓存：Skill1 + SkillChoose（去重、校验配置），并登记为英雄专属技能
    private static void BuildHeroSkillChooseCache()
    {
        heroSkillChooseDict.Clear();
        var ownedSnames = new HashSet<string>();
        foreach (var heroCfg in HeroConfig.ConfigList)
        {
            if (!string.IsNullOrEmpty(heroCfg.Skill1))
                ownedSnames.Add(heroCfg.Skill1);
        }

        foreach (var heroCfg in HeroConfig.ConfigList)
        {
            var options = new List<string>();
            AddHeroSkillChooseOption(options, heroCfg.Skill1, heroCfg);
            if (!string.IsNullOrEmpty(heroCfg.SkillChoose))
            {
                foreach (var raw in heroCfg.SkillChoose.Split(new[] { ',', '，', ';', '；' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string sname = raw.Trim();
                    if (sname == heroCfg.Skill1)
                        continue;
                    if (!AddHeroSkillChooseOption(options, sname, heroCfg))
                        continue;
                    if (!ownedSnames.Contains(sname))
                        GameLog.Warn($"HeroConfig[{heroCfg.Name}] 的 SkillChoose 技能[{sname}]不是任何英雄的 Skill1，将不会按英雄品质烘焙伤害/治疗");
                }
            }
            heroSkillChooseDict[heroCfg.Id] = options;
            foreach (var sname in options)
                HeroScenario.RegisterExclusiveSkillSname(sname);
        }
    }

    // 校验并加入一个可切换技能选项；非法（缺失配置/职业/连接/道具技能）记录告警
    private static bool AddHeroSkillChooseOption(List<string> options, string sname, HeroConfig heroCfg)
    {
        if (string.IsNullOrEmpty(sname) || options.Contains(sname))
            return false;
        var cfg = GetSkillConfig(sname, 1);
        if (cfg == null)
        {
            GameLog.Warn($"HeroConfig[{heroCfg.Name}] 的技能[{sname}]未在SkillConfig中配置，已跳过");
            return false;
        }
        if (cfg.Type == "职业" || cfg.Type == "连接" || cfg.Type == "道具")
        {
            GameLog.Warn($"HeroConfig[{heroCfg.Name}] 的技能[{sname}]类型为[{cfg.Type}]，不能作为可切换专属技能");
            return false;
        }
        options.Add(sname);
        return true;
    }

    private static void AddHeroSkillCfg(List<SkillConfig> list, string sname)
    {
        if (string.IsNullOrEmpty(sname))
            return;
        foreach (var c in list)
        {
            if (c.Sname == sname)
                return; // 同一技能只保留一个，避免重复实例
        }
        var cfg = GetSkillConfig(sname, 1);
        if (cfg == null)
        {
            GameLog.Warn($"技能缩写[{sname}]未在SkillConfig中配置，暂不加入英雄技能");
            return;
        }
        list.Add(cfg);
    }

    public static bool IsHeroCard(int cardId)
    {
        return cardId < 200000;
    }

    /// <summary>是否为布阵小兵单位（步兵/弓兵及其精锐形态）</summary>
    public static bool IsSoldierUnit(int unitId)
    {
        return IsMeleeSoldier(unitId) || IsRangedSoldier(unitId);
    }

    /// <summary>是否为近战士兵（步兵/精锐步兵）</summary>
    public static bool IsMeleeSoldier(int unitId)
    {
        return unitId == GameConst.SoldierMeleeId || unitId == GameConst.SoldierMeleeEliteId;
    }

    /// <summary>是否为远程士兵（弓兵/精锐弓兵）</summary>
    public static bool IsRangedSoldier(int unitId)
    {
        return unitId == GameConst.SoldierRangedId || unitId == GameConst.SoldierRangedEliteId;
    }

    public static JobConfig GetJobConfig(string jobName)
    {
        if (jobDict.TryGetValue(jobName, out JobConfig value))
        {
            return value;
        }
        return null;
    }

    // 剧本阵营短名转阵营Id：统一按 ForceConfig.Names 匹配，新增势力只需配表，无需改代码
    public static int ParseSideName(string sideName)
    {
        if (string.IsNullOrEmpty(sideName))
            return 0;
        foreach (var forceCfg in ForceConfig.ConfigList)
        {
            if (!string.IsNullOrEmpty(forceCfg.Names) && sideName.StartsWith(forceCfg.Names))
                return forceCfg.Id;
        }
        return 0;
    }

    // 势力配置：按阵营Id(HeroConfig.Side)取，未登记返回 null
    public static ForceConfig GetForceConfig(int side)
    {
        return ForceConfig.HasConfig(side) ? ForceConfig.GetConfig(side) : null;
    }

    // 势力主公英雄Id：不再配表，按当前剧本动态取该势力可用英雄中职业为“王”且Id最小者（未登记返回0）
    public static int GetKingHeroId(int side)
    {
        int kingId = 0;
        foreach (var heroCfg in HeroConfig.ConfigList)
        {
            if (!HeroScenario.IsAvailable(heroCfg.Id))
                continue;
            if (HeroScenario.GetSide(heroCfg) != side)
                continue;
            if (heroCfg.Job != KingJobName)
                continue;
            if (kingId == 0 || heroCfg.Id < kingId)
                kingId = heroCfg.Id;
        }
        return kingId;
    }

    // 是否某势力的主公（王）：当前剧本中职业为“王”的英雄即主公
    // （剧本3 三家归晋的主公为 刘禅/曹叡/孙皓，不同剧本主公不同，故按英雄职业判定而非固定Id）
    public static bool IsKingHero(int heroId)
    {
        if (!HeroConfig.HasConfig(heroId))
            return false;
        return HeroConfig.GetConfig(heroId).Job == KingJobName;
    }

    public static SkillConfig GetSkillConfig(string skillName)
    {
        if (skillDict.TryGetValue(skillName, out SkillConfig value))
        {
            return value;
        }
        return null;
    }

    // 按 缩写+等级 取技能配置：同一技能在 SkillConfig 表按 Sname 展开为 Lv1~5 多行，
    // 战斗/界面（兵种连锁档位、好友特殊连线、技能等级切换）按需定位到具体等级行；未配置对应等级行返回 null。
    public static SkillConfig GetSkillConfig(string sname, int lv)
    {
        foreach (var skillCfg in SkillConfig.ConfigList)
        {
            if (skillCfg.Sname == sname && skillCfg.Lv == lv)
                return skillCfg;
        }
        return null;
    }

    // 按剧本开始年份 + 回合序号计算年份：round 为 1 基回合（第 1 回合 = 剧本开始年份）
    public static int GetYear(int scenarioId, int round)
    {
        int startYear = GameConst.DefaultScenarioStartYear;
        if (ScenarioConfig.HasConfig(scenarioId))
            startYear = ScenarioConfig.GetConfig(scenarioId).StartYear;
        else
            GameLog.Warn("剧本配置不存在id=" + scenarioId + "，年份回退为 " + startYear);
        return startYear + Math.Max(1, round) - 1;
    }

    // 年份名（如 "184年"），供回合日志与存档列表展示
    public static string GetYearName(int scenarioId, int round)
    {
        return GetYear(scenarioId, round) + "年";
    }

    // 技能完整描述：Lv1 的 Descript 为模板（内联 /字段名 动态引用，如 /strength2-1、/strengthbuff1-2、/damagestrength、/range、/rate，
    // 以及 /linkself-xxx、/linkteam-xxx、/auroattrs-xxx 子字段），引擎把其中动态引用替换为该等级行对应字段值；
    // 其余等级 Descript 留空时自动回退 Lv1 模板并按本级字段替换；无动态引用的整型文案（结构兜底）原样返回。
    // withNext=true 为"当前+下一级"模式：每个数值字段后附下一级不同值（括号内、淡绿色，相同则不附）；供职业/好友连接技能档位提示使用
    public static string GetSkillDescript(SkillConfig cfg, bool withNext = false)
    {
        if (cfg == null)
            return "";
        var templateCfg = cfg;
        if (string.IsNullOrEmpty(cfg.Descript))
            templateCfg = GetSkillConfig(cfg.Sname, 1) ?? cfg;
        if (templateCfg == null || string.IsNullOrEmpty(templateCfg.Descript))
            return "";
        // 当前等级展示 = 模板(内联字段引用)替换为本级字段值；withNext 时带下一级比较
        var nextCfg = withNext ? GetSkillConfig(cfg.Sname, cfg.Lv + 1) : null;
        return SubstituteFieldRefs(templateCfg.Descript, cfg, nextCfg);
    }

    // 英雄专属技能描述：数值按当前英雄（含换技能后借用他人技能）的品质/法术倍率重算，
    // 当前级与下一级都按同一英雄重算，避免借用技能时括号内下一级沿用原拥有者的数值。
    public static string GetHeroSkillDescript(SkillConfig cfg, int heroId, bool withNext = false)
    {
        if (cfg == null)
            return "";
        var templateCfg = cfg;
        if (string.IsNullOrEmpty(cfg.Descript))
            templateCfg = GetSkillConfig(cfg.Sname, 1) ?? cfg;
        if (templateCfg == null || string.IsNullOrEmpty(templateCfg.Descript))
            return "";

        // 一局内剧本固定，描述（含下一级括号值）按「技能行 + 英雄 + 剧本」缓存，避免 tooltip 反复克隆/替换
        string cacheKey = string.Concat(cfg.Id, "_", heroId, "_", withNext ? "1" : "0", "_", HeroScenario.CurrentId);
        if (heroSkillDescriptCache.TryGetValue(cacheKey, out string cached))
            return cached;

        var displayCfg = HeroScenario.BuildHeroSkillConfig(heroId, cfg);
        SkillConfig nextDisplay = null;
        if (withNext)
        {
            var nextCfg = GetSkillConfig(cfg.Sname, cfg.Lv + 1);
            if (nextCfg != null)
                nextDisplay = HeroScenario.BuildHeroSkillConfig(heroId, nextCfg);
        }
        var text = SubstituteFieldRefs(templateCfg.Descript, displayCfg, nextDisplay);
        heroSkillDescriptCache[cacheKey] = text;
        return text;
    }

    // 把 Descript(内联字段引用)中的 "/字段名" 动态引用替换为 cfg 对应字段的数值（字段名大小写不敏感）；非字母开头的斜杠(如/1 /2)不动
    // nextCfg != null 时（withNext）：对输出数值的字段，若下一级取值与当前不同，在括号内以淡绿附上下一级值
    private static string SubstituteFieldRefs(string input, SkillConfig cfg, SkillConfig nextCfg = null)
    {
        if (string.IsNullOrEmpty(input))
            return input;
        var sb = new StringBuilder();
        for (int i = 0; i < input.Length;)
        {
            if (input[i] == '/' && i + 1 < input.Length && IsAsciiLetter(input[i + 1]))
            {
                int j = i + 1;
                // 字段名仅允许 ASCII 字符（字母/数字/_/-）。不能用 char.IsLetterOrDigit，否则中文字符（Unicode 字母）会被误并入字段名，
                // 导致 "/damagestrength法术伤害" 被解析成 fieldName="damagestrength法术伤害" 而查不到字段、原样输出
                while (j < input.Length && IsFieldNameChar(input[j]))
                    j++;
                var fieldName = input.Substring(i + 1, j - i - 1);
                // 可选百分比修饰符：/字段名% 表示该数字字段按百分比输出（如 strength=0.3 -> 30%）
                bool pct = i < input.Length && j < input.Length && input[j] == '%';
                int adv = j + (pct ? 1 : 0);
                var val = GetFieldRefValue(cfg, fieldName, pct);
                if (val != null)
                {
                    sb.Append(val);
                    // withNext：数值字段且下一级取值不同时，附下一级值（括号、淡绿）
                    if (nextCfg != null && IsNumericField(fieldName))
                    {
                        var nextVal = GetFieldRefValue(nextCfg, fieldName, pct);
                        if (nextVal != null && nextVal != val)
                            sb.Append(SysColor.ColorText("(" + nextVal + ")", SysColor.UI.NextLv));
                    }
                }
                else
                    sb.Append('/').Append(fieldName); // 未知字段保持原样
                i = adv;
            }
            else
            {
                sb.Append(input[i]);
                i++;
            }
        }
        return sb.ToString();
    }

    // ASCII 字母（a-z/A-Z）。字段名首字符必须是 ASCII 字母，不能用 char.IsLetter，否则中文（Unicode 字母）会被误判为字段起始
    private static bool IsAsciiLetter(char c)
    {
        return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
    }

    // 字段名合法字符：ASCII 字母/数字/_/-（不含中文）
    private static bool IsFieldNameChar(char c)
    {
        return IsAsciiLetter(c) || (c >= '0' && c <= '9') || c == '_' || c == '-';
    }

    // 输出数值的字段（withNext 括号比较用）；文本类字段(name/type/buffid/auroattrs/linkself/linkteam 整体串)不参与
    private static bool IsNumericField(string field)
    {
        var f = field.ToLowerInvariant();
        switch (f)
        {
            case "rate": case "cd": case "range": case "area":
            case "damagestrength": case "healstrength": case "bufftime": case "summontime": case "summonspeed":
            case "mpcost": case "targetcount":
            case "summoncount": case "lv":
                return true;
            default:
                // 数值槽下标引用：/strength2-N、/strengthbuff1-N（N 从1开始）
                return f.StartsWith("strength2-", StringComparison.OrdinalIgnoreCase)
                    || f.StartsWith("strengthbuff1-", StringComparison.OrdinalIgnoreCase)
                    || f.StartsWith("auroattrs-", StringComparison.OrdinalIgnoreCase)
                    || f.StartsWith("linkself-", StringComparison.OrdinalIgnoreCase)
                    || f.StartsWith("linkteam-", StringComparison.OrdinalIgnoreCase);
        }
    }

    // 动态字段取值与格式化：占位符后跟 % 时按百分比输出（×100 带 %），否则按字面值输出（点数/秒数等）
    private static string GetFieldRefValue(SkillConfig cfg, string fieldName, bool pct)
    {
        switch (fieldName.ToLowerInvariant())
        {
            case "rate": return PercentText(cfg.Rate);
            case "cd": return pct ? PercentText(cfg.CD) : cfg.CD.ToString("0.##");
            case "range": return pct ? PercentText(cfg.Range) : cfg.Range.ToString("0.##");
            case "area": return pct ? PercentText(cfg.Area) : cfg.Area.ToString("0.##");
            case "damagestrength": return pct ? PercentText(cfg.DamageStrength) : cfg.DamageStrength.ToString("0.##");
            case "healstrength": return pct ? PercentText(cfg.HealStrength) : cfg.HealStrength.ToString("0.##");
            case "bufftime": return pct ? PercentText(cfg.BuffTime) : cfg.BuffTime.ToString("0.##");
            case "summontime": return pct ? PercentText(cfg.SummonTime) : cfg.SummonTime.ToString("0.##");
            case "summonspeed": return pct ? PercentText(cfg.SummonSpeed) : cfg.SummonSpeed.ToString("0.##");
            case "mpcost": return cfg.MpCost.ToString();
            case "startmprate": return pct ? PercentText(cfg.StartMpRate) : cfg.StartMpRate.ToString("0.##");
            case "targetcount": return cfg.TargetCount.ToString();
            case "lv": return cfg.Lv.ToString();
            case "name": return cfg.Name ?? "";
            case "sname": return cfg.Sname ?? "";
            case "type": return cfg.Type ?? "";
            case "buffid": return cfg.BuffId ?? "";
            case "summontag": return cfg.SummonTag ?? "";
            case "summoncount": return cfg.SummonCount.ToString();
            case "linkself": return cfg.LinkSelf ?? "";
            case "linkteam": return cfg.LinkTeam ?? "";
            default:
                // 数值槽 key 引用：/strength2-<key>、/strengthbuff1-<key>（key 为 "k:v,k:v" 串中的键名）
                if (fieldName.StartsWith("strength2-", StringComparison.OrdinalIgnoreCase))
                    return SlotText(cfg.Strength2, fieldName.Substring("strength2-".Length), pct);
                if (fieldName.StartsWith("strengthbuff1-", StringComparison.OrdinalIgnoreCase))
                    return SlotText(cfg.StrengthBuff1, fieldName.Substring("strengthbuff1-".Length), pct);
                // 子字段引用：/字段-属性名（如 /linkself-armor、/linkteam-mpRegen）展开为其中单个具体属性数值
                if (fieldName.StartsWith("linkself-", StringComparison.OrdinalIgnoreCase))
                    return GetAttrFieldValue(cfg.LinkSelf, fieldName.Substring("linkself-".Length), pct);
                if (fieldName.StartsWith("linkteam-", StringComparison.OrdinalIgnoreCase))
                    return GetAttrFieldValue(cfg.LinkTeam, fieldName.Substring("linkteam-".Length), pct);
                // 整数数值字段偏移引用：/targetcount-1（如"对目标及附近 targetcount-1 名敌人"）
                return GetOffsetIntFieldValue(cfg, fieldName);
        }
    }

    // 整数数值字段的加减偏移引用：/字段名+整数、/字段名-整数（如 /targetcount-1 = 目标数-1）；
    // 仅支持简单整数字段，避免与 /strength2-key、/linkself-attr 等子字段语法冲突；不匹配返回 null（占位符原样输出）
    private static string GetOffsetIntFieldValue(SkillConfig cfg, string fieldName)
    {
        int signIdx = -1;
        for (int i = fieldName.Length - 1; i > 0; i--)
        {
            char c = fieldName[i];
            if (c == '+' || c == '-')
            {
                signIdx = i;
                break;
            }
            if (c < '0' || c > '9')
                break;
        }
        if (signIdx <= 0 || signIdx == fieldName.Length - 1)
            return null;

        int baseVal;
        switch (fieldName.Substring(0, signIdx).ToLowerInvariant())
        {
            case "targetcount": baseVal = cfg.TargetCount; break;
            case "summoncount": baseVal = cfg.SummonCount; break;
            case "mpcost": baseVal = cfg.MpCost; break;
            case "lv": baseVal = cfg.Lv; break;
            default: return null;
        }

        int offset;
        if (!int.TryParse(fieldName.Substring(signIdx + 1), out offset))
            return null;
        if (fieldName[signIdx] == '-')
            offset = -offset;
        return Mathf.Max(0, baseVal + offset).ToString();
    }

    // 从 "属性名+数值,..." 组合串中取指定属性的单个数值；pct=true 时按百分比输出（如 crit+0.03 -> 3%）
    private static string GetAttrFieldValue(string attrs, string attrName, bool pct)
    {
        if (string.IsNullOrEmpty(attrs) || string.IsNullOrEmpty(attrName))
            return null;
        foreach (var rawSeg in attrs.Split(','))
        {
            var seg = rawSeg.Trim();
            int i = 0;
            while (i < seg.Length && (char.IsLetter(seg[i]) || seg[i] == '_'))
                i++;
            if (i == 0 || i >= seg.Length) continue;
            if (!string.Equals(seg.Substring(0, i), attrName, StringComparison.OrdinalIgnoreCase))
                continue;
            var rest = seg.Substring(i).Trim();
            float sign = 1f;
            if (rest.StartsWith("-")) { sign = -1f; rest = rest.Substring(1).TrimStart(); }
            else if (rest.StartsWith("+")) { rest = rest.Substring(1).TrimStart(); }
            float v;
            if (!float.TryParse(rest, System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out v))
                return null;
            v *= sign;
            if (pct) return (v * 100).ToString("0.##") + "%";
            return v.ToString("0.##");
        }
        return null;
    }

    // 数值槽 key 引用取值：按 key 从 "k:v,k:v" 串取值；缺失/非法返回 null（占位符原样输出）
    private static string SlotText(string slots, string key, bool pct)
    {
        var v = GetSlotValue(slots, key, float.NaN);
        if (float.IsNaN(v))
            return null;
        return pct ? PercentText(v) : v.ToString("0.##");
    }

    /// <summary>
    /// 从数值槽字符串（格式 "key:value,key:value"，key 大小写不敏感）中按 key 取值；
    /// 未配置 / key 不存在 / 数值非法时返回 def。
    /// </summary>
    public static float GetSlotValue(string slots, string key, float def = 0f)
    {
        if (string.IsNullOrEmpty(slots) || string.IsNullOrEmpty(key))
            return def;
        foreach (var seg in slots.Split(new[] { ',', '，', ';', '；' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var s = seg.Trim();
            int i = s.IndexOf(':');
            if (i <= 0)
                continue;
            if (!string.Equals(s.Substring(0, i).Trim(), key, StringComparison.OrdinalIgnoreCase))
                continue;
            float v;
            if (float.TryParse(s.Substring(i + 1).Trim(), System.Globalization.NumberStyles.Float,
                               System.Globalization.CultureInfo.InvariantCulture, out v))
                return v;
            return def;
        }
        return def;
    }

    private static string PercentText(float v)
    {
        return (v * 100).ToString("0.##") + "%";
    }
}
