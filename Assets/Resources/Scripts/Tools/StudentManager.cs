using System;
using System.Collections.Generic;
using System.IO;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 账号维度管理器：每个存档玩家一份独立账号存档（科技点/科技树/每日答题/战绩/分数）。
/// 存档独立于单局存档，文件为 persistentDataPath/account_save_&lt;playerId&gt;.json，跨战局永久保留。
/// </summary>
public static class StudentManager
{
    /// <summary>账号存档文件名前缀（按玩家区分，完整为 account_save_&lt;playerId&gt;.json）</summary>
    private const string SaveFilePrefix = "account_save_";
    /// <summary>旧全局存档名（仅用于迁移到旺仔账号）</summary>
    private const string LegacySaveFileName = "student_save.json";
    /// <summary>旧存档名（Meta 时期，仅用于迁移到旺仔账号）</summary>
    private const string LegacyMetaSaveFileName = "meta_save.json";
    /// <summary>圆形属性天赋</summary>
    private const int ShapeCircle = 1;
    /// <summary>方形装备天赋</summary>
    private const int ShapeSquare = 2;
    /// <summary>作用对象：全体</summary>
    private const int TargetAll = 0;
    /// <summary>作用对象：指定职业</summary>
    private const int TargetJob = 1;
    /// <summary>作用对象：士兵（真正的士兵单位，不含英雄与召唤物）</summary>
    private const int TargetSoldier = 2;
    /// <summary>科技树中心起点节点（默认已学会，无属性效果，不能重复学习）</summary>
    public const int RootTalentId = 7001;
    /// <summary>每点累计投入科技点对应的科技等级（影响装备带入槽位开放）</summary>
    private const int PointsPerTechLevel = 15;
    /// <summary>每次考试抽取的题目数量</summary>
    public const int ExamQuestionCount = 10;
    /// <summary>每获胜一场获得的科技点</summary>
    private const int WinTechPoints = 1;
    /// <summary>最近战绩最多保留条数</summary>
    private const int RecentRunLimit = 5;

    /// <summary>当前账号对应的存档玩家 Id（默认旺仔 200）</summary>
    private static int currentPlayerId = PlayerBook.GetWang();
    /// <summary>当前账号玩家 Id（只读）</summary>
    public static int CurrentPlayerId
    {
        get { return currentPlayerId; }
    }

    /// <summary>当前账号数据</summary>
    private static AccountData data;
    /// <summary>已加载的账号缓存（playerId → 账号）</summary>
    private static readonly Dictionary<int, AccountData> accountCache = new Dictionary<int, AccountData>();

    /// <summary>指定玩家账号存档路径</summary>
    private static string GetSavePath(int playerId)
    {
        return Application.persistentDataPath + "/" + SaveFilePrefix + playerId + ".json";
    }

    /// <summary>旧全局存档路径（迁移用）</summary>
    private static string LegacySavePath
    {
        get { return Application.persistentDataPath + "/" + LegacySaveFileName; }
    }

    /// <summary>旧 Meta 存档路径（迁移用）</summary>
    private static string LegacyMetaSavePath
    {
        get { return Application.persistentDataPath + "/" + LegacyMetaSaveFileName; }
    }

    /// <summary>当前可用科技点</summary>
    public static int TechPoints
    {
        get
        {
            EnsureLoaded();
            return data.TechPoints;
        }
    }

    /// <summary>累计获得的科技点</summary>
    public static int GetTotalTechPointsEarned()
    {
        EnsureLoaded();
        return data.TotalTechPointsEarned;
    }

    /// <summary>累计投入（已学会节点消耗之和），用于计算科技等级/装备槽位</summary>
    public static int GetTotalInvested()
    {
        EnsureLoaded();
        int total = 0;
        if (data.Talents == null)
            return 0;
        for (int i = 0; i < data.Talents.Count; i++)
        {
            int id = data.Talents[i];
            if (!StudentTalentConfig.HasConfig(id))
                continue;
            total += StudentTalentConfig.GetConfig(id).Cost;
        }
        return total;
    }

    /// <summary>科技等级（1 起，按累计投入提升）</summary>
    public static int GetTechLevel()
    {
        return 1 + GetTotalInvested() / PointsPerTechLevel;
    }

    /// <summary>本局可带入的装备数量（随科技等级开放，最多3个）</summary>
    public static int GetEquipSlotCount()
    {
        return Mathf.Clamp(GetTechLevel(), 1, PlayerInfo.StudentEquipClaimSlots);
    }

    /// <summary>科技等级进度：当前等级内已投入点数、升到下一级还需点数</summary>
    public static void GetTechLevelProgress(out int investedInLevel, out int needNext)
    {
        int invested = GetTotalInvested();
        investedInLevel = invested % PointsPerTechLevel;
        needNext = PointsPerTechLevel - investedInLevel;
    }

    /// <summary>已点亮天赋节点数（含默认已学会的起点节点）</summary>
    public static int GetUnlockedTalentCount()
    {
        EnsureLoaded();
        int count = 0;
        foreach (var cfg in StudentTalentConfig.ConfigList)
        {
            if (cfg != null && IsUnlocked(cfg.Id))
                count++;
        }
        return count;
    }

    /// <summary>天赋节点总数（含起点节点）</summary>
    public static int GetTalentCount()
    {
        int count = 0;
        foreach (var cfg in StudentTalentConfig.ConfigList)
        {
            if (cfg != null)
                count++;
        }
        return count;
    }

    /// <summary>是否已学会（中心起点节点默认已学会）</summary>
    public static bool IsUnlocked(int talentId)
    {
        EnsureLoaded();
        if (talentId == RootTalentId)
            return true;
        return data.HasTalent(talentId);
    }

    /// <summary>前置天赋是否全部点亮</summary>
    public static bool IsPrerequisiteMet(StudentTalentConfig cfg)
    {
        if (cfg == null || string.IsNullOrEmpty(cfg.Prerequisites))
            return true;
        string[] parts = cfg.Prerequisites.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            int id;
            if (!int.TryParse(parts[i].Trim(), out id))
                continue;
            if (!IsUnlocked(id))
                return false;
        }
        return true;
    }

    /// <summary>能否学习该天赋（不扣费，仅校验）</summary>
    public static bool CanUnlock(StudentTalentConfig cfg, out string reason)
    {
        EnsureLoaded();
        if (cfg == null)
        {
            reason = "天赋配置为空";
            return false;
        }
        if (cfg.Id == RootTalentId)
        {
            reason = "起点节点无需学习";
            return false;
        }
        if (IsUnlocked(cfg.Id))
        {
            reason = "该天赋已学会";
            return false;
        }
        if (!IsPrerequisiteMet(cfg))
        {
            reason = "前置天赋尚未点亮";
            return false;
        }
        if (data.TechPoints < cfg.Cost)
        {
            reason = string.Format("科技点不足（需要{0}，当前{1}）", cfg.Cost, data.TechPoints);
            return false;
        }
        reason = null;
        return true;
    }

    /// <summary>学习天赋：扣科技点并记录为已学会（一次性）</summary>
    public static bool Unlock(StudentTalentConfig cfg, out string reason)
    {
        if (!CanUnlock(cfg, out reason))
            return false;

        data.TechPoints -= cfg.Cost;
        if (!data.HasTalent(cfg.Id))
            data.Talents.Add(cfg.Id);
        Save();
        GameLog.Debug(string.Format("场外天赋学会：{0}(id={1})", cfg.Name, cfg.Id));
        return true;
    }

    /// <summary>GM：直接增加可用科技点（仅调试用）</summary>
    public static void AddTechPoints(int amount)
    {
        EnsureLoaded();
        data.TechPoints += amount;
        Save();
    }

    /// <summary>GM：清空已学天赋并把科技点重置为 0（累计获得统计保留，仅调试用）</summary>
    public static void ResetTalents()
    {
        EnsureLoaded();
        data.Talents.Clear();
        data.TechPoints = 0;
        Save();
        GameLog.Info("场外科技已重置：天赋已清空，科技点归零");
    }

    /// <summary>
    /// 把已点亮的圆形属性天赋按百分比叠加到指定英雄的最终属性上（仅存档玩家席位生效）。
    /// 天赋 Value 统一为百分比点数（5=+5%）；由 HeroSelectionTool.GetCardAttr 统一调用，
    /// 战斗、卡片商店与 Bag/排行榜 Tooltip 因此自动一致。
    /// </summary>
    public static void ApplyHeroBonuses(PlayerInfo player, int heroId, AttrInfo attr)
    {
        if (player == null || attr == null)
            return;
        // 场外加成按席位绑定的存档玩家账号结算，AI 不享受
        if (player.isAI)
            return;
        int accountId = player.playerConfig != null ? player.playerConfig.SavePlayerId : 0;
        if (accountId <= 0)
            return;
        if (!HeroConfig.HasConfig(heroId))
            return;

        var heroCfg = HeroConfig.GetConfig(heroId);
        AccountData account = GetAccount(accountId);

        TalentPercents pct = default(TalentPercents);
        var applied = new HashSet<string>();
        foreach (var cfg in StudentTalentConfig.ConfigList)
        {
            if (cfg == null || cfg.Shape != ShapeCircle)
                continue;
            if (!IsUnlockedInAccount(account, cfg.Id))
                continue;
            // 士兵天赋不作用于英雄；全体与指定职业天赋才叠加到英雄属性
            if (cfg.TargetType == TargetSoldier)
                continue;
            if (cfg.TargetType == TargetJob && cfg.TargetValue != heroCfg.Job)
                continue;
            if (cfg.TargetType != TargetAll && cfg.TargetType != TargetJob)
                continue;
            // 同一「职业（或全体）+ 属性」只计算一次，避免多分支重复节点叠加
            if (!applied.Add(TalentKey(cfg)))
                continue;
            pct.Add(cfg.EffectAttr, cfg.Value);
        }
        if (pct.IsEmpty)
            return;
        ApplyHeroPercents(pct, heroCfg, attr);
    }

    /// <summary>把百分比加点折算到英雄属性：四主属性直接放大，次级属性按职业基准折算为附加值。</summary>
    private static void ApplyHeroPercents(TalentPercents pct, HeroConfig heroCfg, AttrInfo attr)
    {
        // 四主属性：按百分比放大英雄面板值（含星级成长）
        attr.Atk = GrowPercent(attr.Atk, pct.Atk);
        attr.Ap = GrowPercent(attr.Ap, pct.Ap);
        attr.Hp = GrowPercent(attr.Hp, pct.Hp);
        // 攻速/暴击是比例属性：百分比点直接叠加到比例（0.05 = +5%）
        if (pct.AtkSpeed != 0)
            attr.AttackSpeedRate += pct.AtkSpeed / 100f;
        if (pct.Crit != 0)
            attr.CritRate += pct.Crit / 100f;
        // 次级属性：战斗与 Tooltip 都按「职业基准 + attr 附加值」计算，这里把基准的百分比折算成附加值
        attr.Armor += GrowPercent(heroCfg.Armor, pct.Armor) - heroCfg.Armor;
        attr.MagicRes += GrowPercent(heroCfg.MagicRes, pct.MagicRes) - heroCfg.MagicRes;
        attr.MoveSpeed += GrowPercent(heroCfg.MoveSpeed, pct.MoveSpeed) - heroCfg.MoveSpeed;
        attr.HpRegen += GrowPercent(heroCfg.HpRegen, pct.HpRegen) - heroCfg.HpRegen;
        attr.MpRegen += GrowPercent(heroCfg.MpRegen, pct.MpRegen) - heroCfg.MpRegen;
    }

    /// <summary>
    /// 取已点亮“士兵”天赋的百分比加点（仅存档玩家席位生效；AI/空玩家返回全 0）。
    /// 战斗加成与界面展示共用这一套统计，保证显示值与实战值一致。
    /// </summary>
    public static TalentPercents GetSoldierTalentPercents(PlayerInfo player)
    {
        TalentPercents pct = default(TalentPercents);
        if (player == null)
            return pct;
        // 场外加成按席位绑定的存档玩家账号结算，AI 不享受
        if (player.isAI)
            return pct;
        int accountId = player.playerConfig != null ? player.playerConfig.SavePlayerId : 0;
        if (accountId <= 0)
            return pct;

        AccountData account = GetAccount(accountId);
        var applied = new HashSet<string>();
        foreach (var cfg in StudentTalentConfig.ConfigList)
        {
            if (cfg == null || cfg.Shape != ShapeCircle)
                continue;
            if (cfg.TargetType != TargetSoldier)
                continue;
            if (!IsUnlockedInAccount(account, cfg.Id))
                continue;
            // 士兵每种属性只计算一次
            if (!applied.Add(TalentKey(cfg)))
                continue;
            pct.Add(cfg.EffectAttr, cfg.Value);
        }
        return pct;
    }

    /// <summary>
    /// 把已点亮的“士兵”天赋按百分比叠加到新生成的士兵单位上（仅人类玩家）。
    /// 只作用于真正的士兵，不含英雄与技能召唤物；需在设置完士兵基础属性、Init 之前调用。
    /// </summary>
    public static void ApplySoldierBonuses(PlayerInfo player, Chess unit)
    {
        if (player == null || unit == null)
            return;

        TalentPercents pct = GetSoldierTalentPercents(player);
        if (pct.IsEmpty)
            return;

        // 数值型属性按基础值百分比放大；攻速/暴击/闪避属于比例属性，直接叠加百分比点
        unit.maxHp = GrowPercent(unit.maxHp, pct.Hp);
        unit.atk = GrowPercent(unit.atk, pct.Atk);
        unit.ap = GrowPercent(unit.ap, pct.Ap);
        unit.armor = GrowPercent(unit.armor, pct.Armor);
        unit.magicRes = GrowPercent(unit.magicRes, pct.MagicRes);
        if (pct.MoveSpeed != 0)
            unit.moveSpeed *= 1f + pct.MoveSpeed / 100f;
        if (pct.HpRegen != 0)
            unit.hpRegen *= 1f + pct.HpRegen / 100f;
        if (pct.MpRegen != 0)
            unit.mpRegen *= 1f + pct.MpRegen / 100f;
        if (pct.AtkSpeed != 0)
            unit.attackSpeedRate += pct.AtkSpeed / 100f;
        if (pct.Crit != 0)
            unit.critRate += pct.Crit / 100f;
        if (pct.Dodge != 0)
            unit.dodgeRate += pct.Dodge / 100f;
    }

    /// <summary>
    /// 该英雄当前已点亮天赋覆盖的属性键集合（全体/指定职业，按「职业+属性」去重）。
    /// 卡片 Tooltip 用它对对应属性图标加金色底图；AI 或未点亮时返回空集合。
    /// </summary>
    public static HashSet<string> GetHeroTalentAttrs(PlayerInfo player, int heroId)
    {
        var attrs = new HashSet<string>();
        if (player == null || player.isAI)
            return attrs;
        int accountId = player.playerConfig != null ? player.playerConfig.SavePlayerId : 0;
        if (accountId <= 0)
            return attrs;
        if (!HeroConfig.HasConfig(heroId))
            return attrs;

        var heroCfg = HeroConfig.GetConfig(heroId);
        AccountData account = GetAccount(accountId);

        foreach (var cfg in StudentTalentConfig.ConfigList)
        {
            if (cfg == null || cfg.Shape != ShapeCircle)
                continue;
            if (!IsUnlockedInAccount(account, cfg.Id))
                continue;
            if (cfg.TargetType == TargetSoldier)
                continue;
            if (cfg.TargetType == TargetJob && cfg.TargetValue != heroCfg.Job)
                continue;
            if (cfg.TargetType != TargetAll && cfg.TargetType != TargetJob)
                continue;
            if (string.IsNullOrEmpty(cfg.EffectAttr))
                continue;
            attrs.Add(cfg.EffectAttr);
        }
        return attrs;
    }

    /// <summary>天赋去重键：同一「作用对象 + 属性」只计算一次。</summary>
    private static string TalentKey(StudentTalentConfig cfg)
    {
        string target = cfg.TargetType == TargetJob ? cfg.TargetValue : "*";
        return target + "|" + cfg.EffectAttr;
    }

    /// <summary>指定账号是否已学会该天赋（中心起点节点恒为已学会）</summary>
    private static bool IsUnlockedInAccount(AccountData account, int talentId)
    {
        if (talentId == RootTalentId)
            return true;
        return account != null && account.HasTalent(talentId);
    }

    /// <summary>数值按百分比放大：pct 为百分比点数（5=+5%），四舍五入取整。</summary>
    private static int GrowPercent(int baseValue, int pct)
    {
        if (baseValue == 0 || pct == 0)
            return baseValue;
        return (int)Math.Round(baseValue * (1f + pct / 100f), MidpointRounding.AwayFromZero);
    }

    /// <summary>科技百分比加点换算后的附加值（取整规则与战斗内一致；pct 为点数，5=+5%）。</summary>
    public static int GetTechBonusAdd(int baseValue, int pct)
    {
        return GrowPercent(baseValue, pct) - baseValue;
    }

    /// <summary>科技树圆形天赋的百分比加点累加器（键 → 百分比点数，5=+5%）。</summary>
    public struct TalentPercents
    {
        public int Atk;
        public int Ap;
        public int Hp;
        public int Armor;
        public int MagicRes;
        public int MoveSpeed;
        public int HpRegen;
        public int MpRegen;
        public int AtkSpeed;
        public int Crit;
        public int Dodge;

        public bool IsEmpty
        {
            get
            {
                return Atk == 0 && Ap == 0 && Hp == 0 && Armor == 0 && MagicRes == 0
                    && MoveSpeed == 0 && HpRegen == 0 && MpRegen == 0
                    && AtkSpeed == 0 && Crit == 0 && Dodge == 0;
            }
        }

        public void Add(string key, int value)
        {
            if (string.IsNullOrEmpty(key) || value == 0)
                return;
            switch (key)
            {
                case "atk": Atk += value; break;
                case "ap": Ap += value; break;
                case "hp": Hp += value; break;
                case "armor": Armor += value; break;
                case "magicres": MagicRes += value; break;
                case "movespeed": MoveSpeed += value; break;
                case "hpRegen": HpRegen += value; break;
                case "mpRegen": MpRegen += value; break;
                case "atkspeed": AtkSpeed += value; break;
                case "crit": Crit += value; break;
                case "dodge": Dodge += value; break;
                default:
                    GameLog.Warn("StudentManager.TalentPercents: 未知属性键 " + key);
                    break;
            }
        }
    }

    /// <summary>本局已领取的装备天赋数量</summary>
    public static int GetClaimedCount(PlayerInfo player)
    {
        if (player == null || player.studentEquipClaims == null)
            return 0;
        int count = 0;
        for (int i = 0; i < player.studentEquipClaims.Length; i++)
        {
            if (player.studentEquipClaims[i] > 0)
                count++;
        }
        return count;
    }

    /// <summary>该装备天赋本局是否已领取</summary>
    public static bool IsEquipClaimed(PlayerInfo player, int talentId)
    {
        if (player == null || player.studentEquipClaims == null)
            return false;
        for (int i = 0; i < player.studentEquipClaims.Length; i++)
        {
            if (player.studentEquipClaims[i] == talentId)
                return true;
        }
        return false;
    }

    /// <summary>
    /// 领取方形装备天赋：把对应道具放进玩家背包（未装备），并把天赋Id记入本局领取槽位。
    /// 每局每个装备天赋只能领一次，且总领取数受科技等级开放的槽位限制。
    /// </summary>
    public static bool ClaimEquip(PlayerInfo player, StudentTalentConfig cfg, out string reason)
    {
        if (player == null)
        {
            reason = "未绑定玩家";
            return false;
        }
        if (!player.isHumanSeat)
        {
            reason = "仅人类玩家可领取";
            return false;
        }
        if (cfg == null || cfg.Shape != ShapeSquare)
        {
            reason = "该节点不是装备天赋";
            return false;
        }
        if (!IsUnlocked(cfg.Id))
        {
            reason = "请先点亮该装备天赋";
            return false;
        }
        if (cfg.ItemId <= 0 || !ItemConfig.HasConfig(cfg.ItemId))
        {
            reason = "装备道具配置不存在";
            return false;
        }
        if (IsEquipClaimed(player, cfg.Id))
        {
            reason = "该装备本局已领取";
            return false;
        }

        int slots = GetEquipSlotCount();
        if (GetClaimedCount(player) >= slots)
        {
            reason = string.Format("本局装备带入槽位已满（{0}/{1}），提升科技等级可解锁更多", slots, PlayerInfo.StudentEquipClaimSlots);
            return false;
        }

        if (player.studentEquipClaims == null || player.studentEquipClaims.Length < PlayerInfo.StudentEquipClaimSlots)
            player.studentEquipClaims = new int[PlayerInfo.StudentEquipClaimSlots];

        int slotIndex = -1;
        for (int i = 0; i < player.studentEquipClaims.Length; i++)
        {
            if (player.studentEquipClaims[i] <= 0)
            {
                slotIndex = i;
                break;
            }
        }
        if (slotIndex < 0)
        {
            reason = "没有可用的装备带入槽位";
            return false;
        }

        player.studentEquipClaims[slotIndex] = cfg.Id;
        player.items.Add(new PlayerInfo.SerializableItemSlot(cfg.ItemId, 0));

        if (GameManager.Instance != null)
            GameManager.Instance.SaveToFile();

        GameLog.Debug(string.Format("场外装备领取：玩家{0} 天赋{1}({2}) → 道具{3} 放入背包", player.pid, cfg.Id, cfg.Name, cfg.ItemId));
        reason = null;
        return true;
    }

    /// <summary>对局结算按名次给当前账号发放额外科技点（走指定账号重载）</summary>
    public static int AwardRunPoints(int rank)
    {
        return AwardRunPoints(currentPlayerId, rank);
    }

    /// <summary>对局结算按名次给指定玩家账号发放额外科技点（数值来自 EndRewardConfig）</summary>
    public static int AwardRunPoints(int playerId, int rank)
    {
        AccountData account = GetAccount(playerId);
        string rankName = GetRankRewardName(rank);
        int points = ComputeRankPoints(rank);
        account.TechPoints += points;
        account.TotalTechPointsEarned += points;
        SaveAccount(playerId);
        GameLog.Debug(string.Format("账号结算(玩家{0})：第{1}名（{2}），发放额外科技点{3}，当前{4}", playerId, rank, rankName, points, account.TechPoints));
        return points;
    }

    /// <summary>按名次查结束奖励表得到科技点（第1~6名/其他）</summary>
    private static int ComputeRankPoints(int rank)
    {
        string rankName = GetRankRewardName(rank);
        foreach (var reward in EndRewardConfig.ConfigList)
        {
            if (reward != null && reward.Name == rankName)
                return reward.TechPoints;
        }
        return 0;
    }

    /// <summary>名次对应的结束奖励表名称（第7名及以后统一为“其他”）</summary>
    private static string GetRankRewardName(int rank)
    {
        switch (rank)
        {
            case 1: return "第一名";
            case 2: return "第二名";
            case 3: return "第三名";
            case 4: return "第四名";
            case 5: return "第五名";
            case 6: return "第六名";
            default: return "其他";
        }
    }

    /// <summary>当前账号每获胜一场获得科技点（走指定账号重载）</summary>
    public static int AwardWinPoint()
    {
        return AwardWinPoint(currentPlayerId);
    }

    /// <summary>指定玩家账号每获胜一场获得科技点，并累计 PvP 胜利场次</summary>
    public static int AwardWinPoint(int playerId)
    {
        AccountData account = GetAccount(playerId);
        account.TechPoints += WinTechPoints;
        account.TotalTechPointsEarned += WinTechPoints;
        account.PvpWinCount++;
        SaveAccount(playerId);
        GameLog.Debug(string.Format("账号结算(玩家{0})：获胜奖励科技点{1}，累计胜利{2}场", playerId, WinTechPoints, account.PvpWinCount));
        return WinTechPoints;
    }

    /// <summary>指定玩家账号累计一场 PvP 失败</summary>
    public static void AwardPvpLose(int playerId)
    {
        AccountData account = GetAccount(playerId);
        account.PvpLoseCount++;
        SaveAccount(playerId);
        GameLog.Debug(string.Format("账号结算(玩家{0})：PvP失败，累计失败{1}场", playerId, account.PvpLoseCount));
    }

    /// <summary>记录指定玩家账号最近一局的分数（战力分数 / 综合分数 / 金币）</summary>
    public static void RecordPvpScore(int playerId, int fightMark, int mark, int gold)
    {
        AccountData account = GetAccount(playerId);
        account.LastFightMark = fightMark;
        account.LastMark = mark;
        account.LastGold = gold;
        SaveAccount(playerId);
        GameLog.Debug(string.Format("账号结算(玩家{0})：记录分数 战力{1} 综合{2} 金币{3}", playerId, fightMark, mark, gold));
    }

    /// <summary>当前账号的 PvP 累计胜利场次</summary>
    public static int GetPvpWinCount(int playerId)
    {
        return GetAccount(playerId).PvpWinCount;
    }

    /// <summary>当前账号的 PvP 累计失败场次</summary>
    public static int GetPvpLoseCount(int playerId)
    {
        return GetAccount(playerId).PvpLoseCount;
    }

    /// <summary>读取指定玩家账号最近一局的分数，返回综合分数（mark）</summary>
    public static int GetLastScore(int playerId, out int fightMark, out int mark, out int gold)
    {
        AccountData account = GetAccount(playerId);
        fightMark = account.LastFightMark;
        mark = account.LastMark;
        gold = account.LastGold;
        return mark;
    }

    /// <summary>记录当前账号一局结算战绩（走指定账号重载）</summary>
    public static void RecordRunResult(int rank)
    {
        RecordRunResult(currentPlayerId, rank);
    }

    /// <summary>记录指定玩家账号一局结算战绩（供场外首页展示，最多 RecentRunLimit 条）</summary>
    public static void RecordRunResult(int playerId, int rank)
    {
        AccountData account = GetAccount(playerId);
        if (account.RecentRuns == null)
            account.RecentRuns = new List<StudentRunRecord>();
        account.RecentRuns.Insert(0, new StudentRunRecord
        {
            Rank = rank,
            Date = DateTime.Now.ToString("MM-dd HH:mm")
        });
        while (account.RecentRuns.Count > RecentRunLimit)
            account.RecentRuns.RemoveAt(account.RecentRuns.Count - 1);
        SaveAccount(playerId);
    }

    /// <summary>最近战绩（最新在前）</summary>
    public static List<StudentRunRecord> GetRecentRuns()
    {
        EnsureLoaded();
        return data.RecentRuns;
    }

    /// <summary>今日是否已答过题</summary>
    public static bool HasAnsweredQuizToday()
    {
        EnsureLoaded();
        return data.LastQuizDate == TodayKey();
    }

    /// <summary>
    /// 读取今日未完成的答题进度：题目 Id、已答题数、已答对数。
    /// 无进度或进度已过期（非今日）返回 false。
    /// </summary>
    public static bool TryGetQuizProgress(List<int> questionIds, out int answeredCount, out int correctCount)
    {
        EnsureLoaded();
        answeredCount = 0;
        correctCount = 0;
        if (data.QuizQuestionIds == null || data.QuizQuestionIds.Count == 0)
            return false;

        // 跨天后旧进度作废，重新抽题
        if (data.QuizProgressDate != TodayKey())
        {
            ClearQuizProgress();
            Save();
            return false;
        }

        questionIds.AddRange(data.QuizQuestionIds);
        answeredCount = Mathf.Clamp(data.QuizAnsweredCount, 0, questionIds.Count);
        correctCount = Mathf.Clamp(data.QuizCorrectCount, 0, answeredCount);
        return true;
    }

    /// <summary>保存今日答题进度（题目 Id、已答题数、已答对数），中途退出后可按原题继续</summary>
    public static void SaveQuizProgress(List<int> questionIds, int answeredCount, int correctCount)
    {
        EnsureLoaded();
        if (questionIds == null || questionIds.Count == 0)
        {
            GameLog.Warn("StudentManager.SaveQuizProgress: 题目列表为空，忽略保存");
            return;
        }

        if (data.QuizQuestionIds == null)
            data.QuizQuestionIds = new List<int>();
        data.QuizQuestionIds.Clear();
        data.QuizQuestionIds.AddRange(questionIds);
        data.QuizAnsweredCount = Mathf.Clamp(answeredCount, 0, questionIds.Count);
        data.QuizCorrectCount = Mathf.Clamp(correctCount, 0, data.QuizAnsweredCount);
        data.QuizProgressDate = TodayKey();
        Save();
    }

    /// <summary>清空今日答题进度（交卷或 GM 重置时调用，不写盘）</summary>
    public static void ClearQuizProgress()
    {
        EnsureLoaded();
        if (data.QuizQuestionIds == null)
            data.QuizQuestionIds = new List<int>();
        data.QuizQuestionIds.Clear();
        data.QuizAnsweredCount = 0;
        data.QuizCorrectCount = 0;
        data.QuizProgressDate = "";
    }

    /// <summary>
    /// 提交每日考试结果：每天只能考一次，每答对 2 题发 1 科技点。返回本次获得的科技点。
    /// </summary>
    public static int SubmitExam(int correctCount)
    {
        EnsureLoaded();
        if (HasAnsweredQuizToday())
            return 0;

        data.LastQuizDate = TodayKey();
        ClearQuizProgress();
        int points = Mathf.Clamp(correctCount, 0, ExamQuestionCount) / 2;
        if (points > 0)
        {
            data.TechPoints += points;
            data.TotalTechPointsEarned += points;
        }
        Save();
        GameLog.Debug(string.Format("场外答题：答对{0}/{1}，获得科技点{2}", correctCount, ExamQuestionCount, points));
        return points;
    }

    /// <summary>GM：重置今日考试记录（仅调试用），重置后可再次参加每日答题 / 七巧板</summary>
    public static void ResetQuizToday()
    {
        EnsureLoaded();
        data.LastQuizDate = "";
        ClearQuizProgress();
        Save();
        GameLog.Debug("GM：已重置今日考试次数");
    }

    /// <summary>
    /// 提交七巧板单题结果：每题首次完成才发放科技点，点数取题目配表 TechPoints，重复完成返回 0。
    /// 小游戏不占用每日次数。
    /// </summary>
    public static int SubmitTangramPuzzle(int puzzleId, int rewardPoints)
    {
        EnsureLoaded();
        if (data.TangramCleared == null)
            data.TangramCleared = new List<int>();
        if (data.TangramCleared.Contains(puzzleId))
            return 0;

        data.TangramCleared.Add(puzzleId);
        int points = Mathf.Max(0, rewardPoints);
        data.TechPoints += points;
        data.TotalTechPointsEarned += points;
        Save();
        GameLog.Debug(string.Format("场外七巧板：首次完成题目{0}，获得科技点{1}", puzzleId, points));
        return points;
    }

    /// <summary>
    /// 提交华容道单关结果：每关首次通关才发放科技点，点数取关卡配表 TechPoints，重复通关返回 0。
    /// 小游戏不占用每日次数。
    /// </summary>
    public static int SubmitHuarongLevel(int levelId, int rewardPoints)
    {
        EnsureLoaded();
        if (data.HuarongCleared == null)
            data.HuarongCleared = new List<int>();
        if (data.HuarongCleared.Contains(levelId))
            return 0;

        data.HuarongCleared.Add(levelId);
        int points = Mathf.Max(0, rewardPoints);
        data.TechPoints += points;
        data.TotalTechPointsEarned += points;
        Save();
        GameLog.Debug(string.Format("场外华容道：首次通过关卡{0}，获得科技点{1}", levelId, points));
        return points;
    }

    /// <summary>指定七巧板题目是否已首次完成</summary>
    public static bool IsTangramCleared(int puzzleId)
    {
        EnsureLoaded();
        return data.TangramCleared != null && data.TangramCleared.Contains(puzzleId);
    }

    /// <summary>指定华容道关卡是否已首次通关</summary>
    public static bool IsHuarongCleared(int levelId)
    {
        EnsureLoaded();
        return data.HuarongCleared != null && data.HuarongCleared.Contains(levelId);
    }

    /// <summary>七巧板已首通题目数</summary>
    public static int GetTangramClearedCount()
    {
        EnsureLoaded();
        return data.TangramCleared != null ? data.TangramCleared.Count : 0;
    }

    /// <summary>华容道已首通关卡数</summary>
    public static int GetHuarongClearedCount()
    {
        EnsureLoaded();
        return data.HuarongCleared != null ? data.HuarongCleared.Count : 0;
    }

    private static string TodayKey()
    {
        return DateTime.Now.ToString("yyyyMMdd");
    }

    // 首次访问时懒加载当前账号；账号文件不存在/损坏时回退为空账号
    private static void EnsureLoaded()
    {
        data = GetAccount(currentPlayerId);
    }

    /// <summary>取指定玩家账号（缓存优先；不存在则读取/新建，首次时把旧全局存档迁移到旺仔账号）</summary>
    private static AccountData GetAccount(int playerId)
    {
        AccountData account;
        if (accountCache.TryGetValue(playerId, out account))
            return account;

        account = null;
        bool migrated = false;
        string path = GetSavePath(playerId);
        try
        {
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                if (!string.IsNullOrEmpty(json))
                    account = JsonUtility.FromJson<AccountData>(json);
            }

            // 旺仔（200）账号不存在或旧文件损坏时，尝试迁移旧全局存档
            if (account == null && playerId == PlayerBook.GetWang())
            {
                string legacyPath = null;
                if (File.Exists(LegacySavePath))
                    legacyPath = LegacySavePath;
                else if (File.Exists(LegacyMetaSavePath))
                    legacyPath = LegacyMetaSavePath;

                if (legacyPath != null)
                {
                    string legacyJson = File.ReadAllText(legacyPath);
                    if (!string.IsNullOrEmpty(legacyJson))
                        account = JsonUtility.FromJson<AccountData>(legacyJson);
                    if (account != null)
                    {
                        migrated = true;
                        GameLog.Info(string.Format("账号存档已从{0}迁移到玩家{1}账号", Path.GetFileName(legacyPath), playerId));
                    }
                }
            }
        }
        catch (Exception e)
        {
            GameLog.Error("账号存档读取失败(玩家" + playerId + "): " + e.Message);
        }

        if (account == null)
            account = new AccountData();
        account.PlayerId = playerId;
        NormalizeAccount(account);

        accountCache[playerId] = account;
        if (migrated)
            SaveAccount(playerId);
        return account;
    }

    /// <summary>所有 List 字段判空初始化</summary>
    private static void NormalizeAccount(AccountData account)
    {
        if (account.Talents == null)
            account.Talents = new List<int>();
        if (account.RecentRuns == null)
            account.RecentRuns = new List<StudentRunRecord>();
        if (account.LastQuizDate == null)
            account.LastQuizDate = "";
        if (account.QuizQuestionIds == null)
            account.QuizQuestionIds = new List<int>();
        if (account.QuizProgressDate == null)
            account.QuizProgressDate = "";
        if (account.TangramCleared == null)
            account.TangramCleared = new List<int>();
        if (account.HuarongCleared == null)
            account.HuarongCleared = new List<int>();
    }

    /// <summary>切换当前账号：先把当前账号写盘，再加载目标玩家账号；目标玩家无存档时立即新建落盘</summary>
    public static void SwitchPlayer(int playerId)
    {
        if (playerId == currentPlayerId)
        {
            EnsureLoaded();
            EnsureAccountFile(playerId);
            return;
        }
        Save();
        int oldPlayerId = currentPlayerId;
        currentPlayerId = playerId;
        data = GetAccount(playerId);
        EnsureAccountFile(playerId);
        GameLog.Info(string.Format("账号切换：玩家{0} → 玩家{1}", oldPlayerId, playerId));
    }

    /// <summary>账号存档文件不存在时立即写入，保证切到新玩家时立刻生成其存档</summary>
    private static void EnsureAccountFile(int playerId)
    {
        if (File.Exists(GetSavePath(playerId)))
            return;
        SaveAccount(playerId);
    }

    /// <summary>写入当前账号存档</summary>
    public static void Save()
    {
        EnsureLoaded();
        SaveAccount(currentPlayerId);
    }

    /// <summary>写入指定玩家账号存档（仅写已缓存账号）</summary>
    public static void SaveAccount(int playerId)
    {
        AccountData account;
        if (!accountCache.TryGetValue(playerId, out account))
        {
            GameLog.Warn("账号存档写入失败：玩家" + playerId + "账号尚未加载");
            return;
        }
        try
        {
            string json = JsonUtility.ToJson(account, true);
            File.WriteAllText(GetSavePath(playerId), json);
        }
        catch (Exception e)
        {
            GameLog.Error("账号存档写入失败(玩家" + playerId + "): " + e.Message);
        }
    }
}
