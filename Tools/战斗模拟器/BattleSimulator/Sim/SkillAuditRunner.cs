// ============================================================
// 战斗模拟器 · 剧本武将技能巡检 —— SkillAuditRunner
// 按剧本遍历全部可用武将，逐个安排模拟战斗，统计其专属技能（HeroConfig.Skill1）：
// 施放次数、技能伤害、治疗、护盾、召唤物、战斗日志中的 ERROR/EXCEPTION/WARN。
// 用法：--skill-audit <剧本Id> [--lv 1,5] [--seed n]
// ============================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CommonConfig;
using UnityEngine;

public static class SkillAuditRunner
{
    private const float StepDt = 0.05f;
    private const int MaxSteps = 2400;            // 120s 逻辑时长上限
    private const int SoldierCount = 3;
    private const int SoldierLevel = 1;
    private const float AllyStartHpRate = 0.6f;
    private const float TriggerStartHpRate = 0.4f;

    // 陪练武将池：只选自身强化/单体伤害类，避免召唤/控制等干扰目标技能观测
    private static readonly int[] AllyPool = { 102009, 108009, 107004, 100023, 104002 };
    private static readonly int[] EnemyPool = { 107010, 102015, 104011, 108012, 108013, 103034 };

    private static int _targetHeroId;
    private static int _skillLv1Id;
    private static int _skillCfgId;
    private static int _damageHits;
    private static long _damageTotal;
    private static int _damageMax;
    private static int _healHits;
    private static long _healTotal;
    private static int _shieldHits;
    private static long _shieldTotal;
    private static int _incomingHits;
    private static long _incomingTotal;
    private static int _incomingMax;
    private static readonly List<string> _traceEvents = new List<string>();

    static SkillAuditRunner()
    {
        Chess.OnDamageDealt += (attacker, victim, damage, skillId) =>
        {
            if (_traceEvents.Count < 80)
                _traceEvents.Add((attacker != null ? attacker.heroId + "/" + attacker.id : "null") + "->"
                    + (victim != null ? victim.heroId + "/" + victim.id : "null") + ":" + damage + "(sk" + skillId + ")");
            if (victim != null && victim.isHero && victim.heroId == _targetHeroId && damage > 0)
            {
                _incomingHits++;
                _incomingTotal += damage;
                if (damage > _incomingMax)
                    _incomingMax = damage;
            }
            if (attacker == null || !attacker.isHero || attacker.heroId != _targetHeroId || damage <= 0)
                return;
            // 直伤事件的 skillId 为当前等级行 Id；反伤等走 Skill.id（固定 1 级行 Id）
            if (skillId != _skillLv1Id && skillId != _skillCfgId)
                return;
            _damageHits++;
            _damageTotal += damage;
            if (damage > _damageMax)
                _damageMax = damage;
        };
        Chess.OnHealDealt += (healer, target, amount) =>
        {
            if (healer == null || !healer.isHero || healer.heroId != _targetHeroId || amount <= 0)
                return;
            _healHits++;
            _healTotal += amount;
        };
        BuffShield.OnShieldAdd += (caster, target, amount) =>
        {
            if (caster == null || !caster.isHero || caster.heroId != _targetHeroId || amount <= 0)
                return;
            _shieldHits++;
            _shieldTotal += amount;
        };
    }

    public static void Run(int scenarioId, string levelsText, int seed)
    {
        var levels = ParseLevels(levelsText);
        var heroIds = HeroScenario.GetHeroIds(scenarioId);
        Utf8Console.WriteLine("=== 技能巡检 剧本" + scenarioId + "（" + HeroScenario.GetScenarioName(scenarioId) + "）"
            + " 武将数=" + heroIds.Count + " 技能等级=" + string.Join(",", levels) + " seed=" + seed + " ===");

        int total = 0, ok = 0, fail = 0;
        var allErrors = new Dictionary<string, int>();
        var allWarns = new Dictionary<string, int>();
        var failedRows = new List<string>();

        foreach (int lv in levels)
        {
            foreach (int heroId in heroIds)
            {
                total++;
                var row = AuditHero(heroId, lv, seed, allErrors, allWarns);
                Utf8Console.WriteLine(row.line);
                if (row.ok)
                    ok++;
                else
                {
                    fail++;
                    failedRows.Add("剧本" + scenarioId + " Lv" + lv + " " + row.line);
                }
            }
        }

        Utf8Console.WriteLine("");
        Utf8Console.WriteLine("=== 巡检汇总 剧本" + scenarioId + "：共 " + total + " 项，通过 " + ok + "，异常 " + fail + " ===");
        if (failedRows.Count > 0)
        {
            Utf8Console.WriteLine("--- 异常清单 ---");
            foreach (var r in failedRows)
                Utf8Console.WriteLine(r);
        }
        if (allErrors.Count > 0)
        {
            Utf8Console.WriteLine("--- 战斗日志 ERROR/EXCEPTION（去重） ---");
            foreach (var kv in allErrors.OrderByDescending(k => k.Value))
                Utf8Console.WriteLine("x" + kv.Value + " " + kv.Key);
        }
        if (allWarns.Count > 0)
        {
            Utf8Console.WriteLine("--- 战斗日志 WARN（去重） ---");
            foreach (var kv in allWarns.OrderByDescending(k => k.Value))
                Utf8Console.WriteLine("x" + kv.Value + " " + kv.Key);
        }
    }

    private class AuditRow
    {
        public bool ok;
        public string line;
    }

    private static AuditRow AuditHero(int heroId, int lv, int seed, Dictionary<string, int> allErrors, Dictionary<string, int> allWarns)
    {
        var result = new AuditRow { ok = false };
        var heroCfg = HeroConfig.GetConfig(heroId);
        string heroName = heroCfg != null ? heroCfg.Name : ("hero" + heroId);
        string sname = heroCfg != null ? heroCfg.Skill1 : null;
        var lv1Cfg = string.IsNullOrEmpty(sname) ? null : ConfigManager.GetSkillConfig(sname, 1);
        var lvCfg = string.IsNullOrEmpty(sname) ? null : (ConfigManager.GetSkillConfig(sname, lv) ?? lv1Cfg);
        if (lv1Cfg == null || lvCfg == null)
        {
            result.line = "[FAIL] " + heroId + " " + heroName + " Lv" + lv + " 技能配置缺失 sname=" + sname;
            return result;
        }

        // 受击防御类技能（于禁/满宠/审配等）需要敌人实际打到施法者：只上目标武将，避免陪练吸走仇恨
        bool isDefendSkill = lvCfg.ScriptName == "SkillComDefendBefore" || lvCfg.Type == "防御";
        int allyId = isDefendSkill ? 0 : PickAlly(heroId);
        int enemy1, enemy2;
        PickEnemies(heroId, out enemy1, out enemy2);

        var teamA = new List<(int id, int lv)> { (heroId, lv) };
        if (allyId > 0)
            teamA.Add((allyId, lv));
        var teamB = new List<(int id, int lv)> { (enemy1, lv), (enemy2, lv) };

        _targetHeroId = heroId;
        _skillLv1Id = lv1Cfg.Id;
        _skillCfgId = lvCfg.Id;
        _damageHits = _damageMax = 0;
        _damageTotal = 0;
        _healHits = 0;
        _healTotal = 0;
        _shieldHits = 0;
        _shieldTotal = 0;
        _incomingHits = 0;
        _incomingTotal = 0;
        _incomingMax = 0;
        _traceEvents.Clear();

        string logPath = GetLogPath();
        long logOffset = GetFileLength(logPath);
        var issues = new List<string>();
        int steps = 0;
        int summonCount = 0;
        bool finished = false;
        bool draw = false;
        bool hasWin = false;
        float battleTime = 0f;
        string exception = null;

        try
        {
            var battle = new BattleSim();
            battle.SoldierLevel = SoldierLevel;
            // 隔离个人技能：关闭阵营护盾/好友连锁/职业连锁，避免额外技能干扰伤害/护盾归属
            battle.EnableFactionShield = false;
            battle.EnableFriendLine = false;
            battle.EnableJobLink = false;
            battle.Setup(teamA, teamB, SoldierCount);
            battle.Start(seed);

            // 巡检速测：目标武将的专属技能直接拉满 MP，保证开局即可验证技能逻辑（正式对局靠普攻/受击攒蓝）
            foreach (var c in battle.World.chessList)
            {
                if (c == null || !c.isHero || c.heroId != heroId)
                    continue;
                foreach (var sk in c.skills)
                {
                    if (sk != null && sk.id == _skillLv1Id && sk.skillCfg != null && sk.skillCfg.MpCost > 0)
                        sk.mp = sk.skillCfg.MpCost;
                }
            }

            // 预损血：让治疗/护盾/受击触发类技能有可观测目标；带 hprate 触发条件的武将自身压到 40%
            foreach (var c in battle.World.chessList)
            {
                if (c == null || !c.isHero || c.side != 1)
                    continue;
                if (c.heroId == heroId)
                {
                    if (!string.IsNullOrEmpty(lvCfg.TriggerCondition) && lvCfg.TriggerCondition.Contains("hprate"))
                        c.hp = Math.Max(1, (int)(c.maxHp * TriggerStartHpRate));
                }
                else if (allyId > 0 && c.heroId == allyId)
                    c.hp = Math.Max(1, (int)(c.maxHp * AllyStartHpRate));
            }
            foreach (var c in battle.World.chessList)
            {
                if (c != null && !c.isHero && c.side == 1)
                    c.hp = Math.Max(1, (int)(c.maxHp * AllyStartHpRate));
            }

            var seen = new HashSet<int>();
            foreach (var c in battle.World.chessList)
                if (c != null) seen.Add(c.id);

            while (!battle.IsFinished && steps < MaxSteps)
            {
                battle.Step(StepDt);
                steps++;
                foreach (var c in battle.World.chessList)
                {
                    if (c == null || c.side != 1)
                        continue;
                    if (seen.Add(c.id))
                        summonCount++;
                }
            }
            finished = battle.IsFinished;
            draw = battle.IsDraw;
            hasWin = battle.HasWin;
            battleTime = battle.BattleTime;
        }
        catch (Exception ex)
        {
            exception = ex.GetType().Name + ": " + ex.Message;
        }

        string log = ReadLogFrom(logPath, logOffset);
        int castCount = CountSkillBurst(log, _skillLv1Id, true);
        int checkCount = CountSkillBurst(log, _skillLv1Id, false);
        int errorCount = 0, warnCount = 0;
        foreach (var raw in log.Split('\n'))
        {
            var line = raw.Trim('\r', ' ', '\t', '\uFEFF');
            if (line.Length == 0)
                continue;
            if (line.Contains("[ERROR]") || line.Contains("[EXCEPTION]"))
            {
                errorCount++;
                AddUnique(allErrors, NormalizeLog(line));
            }
            else if (line.Contains("[WARN]"))
            {
                // 与技能逻辑无关的全局表现告警（特效染色/材质缺失）单独忽略，避免淹没技能告警
                if (line.Contains("EffectManager 变色配置无效") || line.Contains("切材质失败"))
                    continue;
                warnCount++;
                AddUnique(allWarns, NormalizeLog(line));
            }
        }

        bool isHeal = lvCfg.HealStrength > 0f || (!string.IsNullOrEmpty(lvCfg.Type) && lvCfg.Type.Contains("疗"));
        bool isDamage = lvCfg.DamageStrength > 0f
            || (!string.IsNullOrEmpty(lvCfg.Type) && (lvCfg.Type.Contains("伤") || lvCfg.Type.Contains("控")));

        if (exception != null)
            issues.Add("异常:" + exception);
        if (!finished && steps >= MaxSteps)
            issues.Add("未结束(步数上限)");
        if (castCount <= 0)
            issues.Add("技能未施放(CheckBurst命中" + checkCount + "次,受击" + _incomingHits + "次/最大" + _incomingMax + ")");
        if (isDamage && castCount > 0 && _damageHits <= 0)
            issues.Add("施放但无技能伤害(事件:" + string.Join(" ", _traceEvents.Skip(Math.Max(0, _traceEvents.Count - 20))) + ")");
        if (isHeal && castCount > 0 && _healHits <= 0)
            issues.Add("施放但无有效治疗");
        if (errorCount > 0)
            issues.Add("日志ERROR=" + errorCount);

        result.ok = issues.Count == 0;
        var sb = new StringBuilder();
        sb.Append(result.ok ? "[OK]   " : "[FAIL] ");
        sb.Append(heroId).Append(" ").Append(heroName);
        sb.Append(" Lv").Append(lv);
        sb.Append(" 品质").Append(HeroScenario.GetQuality(heroId));
        sb.Append(" 技能[").Append(lvCfg.Name).Append("/").Append(sname).Append(" id=").Append(lvCfg.Id).Append("]");
        sb.Append(" 施放=").Append(castCount);
        sb.Append(" 伤害=").Append(_damageHits).Append("次/").Append(_damageTotal).Append("(max").Append(_damageMax).Append(")");
        sb.Append(" 治疗=").Append(_healHits).Append("次/").Append(_healTotal);
        sb.Append(" 护盾=").Append(_shieldHits).Append("次/").Append(_shieldTotal);
        if (summonCount > 0)
            sb.Append(" 召唤/新增=").Append(summonCount);
        sb.Append(" 用时=").Append(battleTime.ToString("F1")).Append("s");
        sb.Append(" 结果=").Append(!finished ? "超时" : (draw ? "平局" : (hasWin ? "甲胜" : "乙胜")));
        if (warnCount > 0)
            sb.Append(" WARN=").Append(warnCount);
        if (issues.Count > 0)
            sb.Append(" | ").Append(string.Join("；", issues));
        result.line = sb.ToString();
        return result;
    }

    private static List<int> ParseLevels(string text)
    {
        var levels = new List<int>();
        if (!string.IsNullOrEmpty(text))
        {
            foreach (var seg in text.Split(','))
            {
                if (int.TryParse(seg.Trim(), out int lv) && lv >= 1 && !levels.Contains(lv))
                    levels.Add(lv);
            }
        }
        if (levels.Count == 0)
            levels.Add(1);
        return levels;
    }

    private static int PickAlly(int heroId)
    {
        foreach (var id in AllyPool)
            if (id != heroId)
                return id;
        return AllyPool[0];
    }

    private static void PickEnemies(int heroId, out int enemy1, out int enemy2)
    {
        enemy1 = 0;
        enemy2 = 0;
        foreach (var id in EnemyPool)
        {
            if (id == heroId)
                continue;
            if (enemy1 == 0)
                enemy1 = id;
            else if (id != enemy1)
            {
                enemy2 = id;
                return;
            }
        }
        if (enemy1 == 0)
            enemy1 = EnemyPool[0];
        if (enemy2 == 0)
            enemy2 = EnemyPool[1];
    }

    private static string GetLogPath()
    {
        return Path.Combine(UnityEngine.Application.persistentDataPath, "Logs",
            "game_" + DateTime.Now.ToString("yyyy-MM-dd") + ".txt");
    }

    private static long GetFileLength(string path)
    {
        try
        {
            var fi = new FileInfo(path);
            return fi.Exists ? fi.Length : 0;
        }
        catch
        {
            return 0;
        }
    }

    private static string ReadLogFrom(string path, long offset)
    {
        try
        {
            if (!File.Exists(path))
                return "";
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                if (offset > fs.Length)
                    offset = fs.Length;
                fs.Seek(offset, SeekOrigin.Begin);
                using (var sr = new StreamReader(fs, Encoding.UTF8))
                    return sr.ReadToEnd();
            }
        }
        catch
        {
            return "";
        }
    }

    // 统计目标技能 CheckBurst 日志次数：burst=true 只数 isBurst=True，否则数全部 CheckBurst 行
    private static int CountSkillBurst(string log, int skillLv1Id, bool onlyBurst)
    {
        string token = "skillId=" + skillLv1Id;
        int count = 0;
        int idx = 0;
        while ((idx = log.IndexOf(token, idx, StringComparison.Ordinal)) >= 0)
        {
            int end = idx + token.Length;
            bool boundary = end >= log.Length || !char.IsDigit(log[end]);
            if (boundary)
            {
                // 向前取本行，判断是否 CheckBurst 以及是否 isBurst=True
                int lineStart = log.LastIndexOf('\n', idx);
                lineStart = lineStart < 0 ? 0 : lineStart + 1;
                string line = log.Substring(lineStart, idx - lineStart + token.Length);
                if (line.Contains("CheckBurst isBurst=") && (!onlyBurst || line.Contains("isBurst=True")))
                    count++;
            }
            idx = end;
        }
        return count;
    }

    private static void AddUnique(Dictionary<string, int> dict, string key)
    {
        if (string.IsNullOrEmpty(key))
            return;
        int cur;
        dict.TryGetValue(key, out cur);
        dict[key] = cur + 1;
    }

    private static string NormalizeLog(string line)
    {
        return Regex.Replace(line, @"^\[[^\]]*\]\[[^\]]*\](\[[^\]]*\])?\s*", "");
    }
}
