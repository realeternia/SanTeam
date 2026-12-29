// ============================================================
// 战斗模拟器 · 程序入口
// 启动方式（均无需传参，配置入口见下）：
//   无参数            打开 GDI+ 主窗体（seed / 双方阵容在窗体中配置）
//   --cli             交互式命令行（输入 help 查看命令）
//   --headless       无界面跑一场战斗，供自动化验证
//                    可选参数：--seed <n> --soldier <n> --a <ids> --b <ids> [--test-mp 1] [--scenario <id>]
//                    --test-mp 1：测试模式速测，英雄初始技能MP拉满+生命×5（不改落盘配置）
//                    --scenario <id>：按指定剧本（1黄巾/2群雄/3鼎立/4归晋；-1全剧本取最高品质）重算品质与技能强度
//                    （如 --headless --seed 1 --soldier 10 --a 102025,103017 --b 102001）
//   --skill-audit <剧本Id> [--lv 1,5] [--seed n]
//                    逐武将跑模拟战斗，统计专属技能施放/伤害/治疗/护盾/异常日志
// ============================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CommonConfig;
using UnityEngine;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Any(a => a == "--cli"))
        {
            CliRunner.Run();
            return;
        }

        // 技能切换/剧本品质验证：无需界面，打印各剧本下诸葛亮自身技能与借用钟会技能的数值、tips 与战斗内配置
        if (args.Any(a => a == "--verify-skills"))
        {
            UnityEngine.Application.SetPersistentDataPath(Path.Combine(Path.GetTempPath(), "bs_headless_logs"));
            ConfigManager.Init();
            VerifySkillSwitch();
            return;
        }

        bool headless = args.Any(a => a == "--headless");
        bool audit = args.Any(a => a == "--skill-audit");
        int auditScenario = 0, auditSeed = 20260101;
        string auditLevels = "1";
        if (audit)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (i + 1 >= args.Length)
                    break;
                if (args[i] == "--skill-audit" && int.TryParse(args[i + 1], out int sc)) auditScenario = sc;
                else if (args[i] == "--lv") auditLevels = args[i + 1];
                else if (args[i] == "--seed" && int.TryParse(args[i + 1], out int sd)) auditSeed = sd;
            }
            UnityEngine.Application.SetPersistentDataPath(Path.Combine(Path.GetTempPath(), "bs_skill_audit_logs"));
        }
        else if (headless)
        {
            // headless 复现：日志重定向到临时目录，避免与运行中的 GUI 实例抢写同一 GameLog
            UnityEngine.Application.SetPersistentDataPath(Path.Combine(Path.GetTempPath(), "bs_headless_logs"));
        }

        // 初始化游戏配置（加载全部配置类）
        ConfigManager.Init();

        if (audit)
        {
            if (auditScenario <= 0)
            {
                Utf8Console.WriteLine("用法: --skill-audit <剧本Id> [--lv 1,5] [--seed n]");
                return;
            }
            HeroScenario.SetCurrent(auditScenario);
            SkillAuditRunner.Run(auditScenario, auditLevels, auditSeed);
            return;
        }

        if (headless)
        {
            // headless：解析可选参数 seed/soldier/a/b/scenario，未指定则随机阵容 + seed 1
            int seed = 1, soldier = 0, testMp = 0, scenario = 0;
            List<int> teamA = null, teamB = null;
            List<(int id, int lv)> leveledA = null, leveledB = null;
            var equips = new List<EquipSpec>();
            for (int i = 0; i < args.Length; i++)
            {
                if (i + 1 >= args.Length)
                    break;
                if (args[i] == "--seed" && int.TryParse(args[i + 1], out int s)) seed = s;
                else if (args[i] == "--soldier" && int.TryParse(args[i + 1], out int sl)) soldier = Math.Max(0, sl);
                else if (args[i] == "--test-mp" && int.TryParse(args[i + 1], out int tm)) testMp = Math.Max(0, tm);
                else if (args[i] == "--scenario" && int.TryParse(args[i + 1], out int sc)) scenario = sc;
                else if (args[i] == "--a")
                {
                    teamA = HeroLineup.ParseHeroList(args[i + 1]);
                    leveledA = HeroLineup.ParseHeroLevelList(args[i + 1]);
                }
                else if (args[i] == "--b")
                {
                    teamB = HeroLineup.ParseHeroList(args[i + 1]);
                    leveledB = HeroLineup.ParseHeroLevelList(args[i + 1]);
                }
                else if (args[i] == "--equip")
                {
                    // 格式 pid:heroId:itemId，可重复；pid 0=甲 1=乙
                    var parts = args[i + 1].Split(':');
                    if (parts.Length == 3 && int.TryParse(parts[0], out int pid) && int.TryParse(parts[1], out int h) && int.TryParse(parts[2], out int it))
                        equips.Add(new EquipSpec(pid, h, it));
                    else
                        GameLog.Warn("--equip 格式应为 pid:heroId:itemId，忽略: " + args[i + 1]);
                }
            }
            if (scenario != 0)
                HeroScenario.SetCurrent(scenario);
            string eqDesc = string.Join(",", equips.Select(e => e.pid + ":" + e.heroId + ":" + e.itemId));
            if (equips.Count > 0)
                Utf8Console.WriteLine("装备注入: " + eqDesc);
            CliRunner.RunBattle(seed, teamA, teamB, soldier, testMp, equips, leveledA, leveledB);
            return;
        }

        // GUI：seed 与双方阵容均通过窗体控件配置
        System.Windows.Forms.Application.EnableVisualStyles();
        System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
        System.Windows.Forms.Application.Run(new MainForm());
    }

    // 验证：各剧本品质下“自身技能 vs 借用技能”的烘焙数值、tips 描述，以及战斗内技能实例配置
    private static void VerifySkillSwitch()
    {
        const int zhugeliangId = 101004;
        const int zhonghuiId = 105005;
        const string ownSname = "诸葛亮";
        const string swapSname = "钟会";

        var ownRow = ConfigManager.GetSkillConfig(ownSname, 1);
        var swapRow = ConfigManager.GetSkillConfig(swapSname, 1);
        if (ownRow == null || swapRow == null)
        {
            Utf8Console.WriteLine("[FAIL] 未找到技能配置 诸葛亮/钟会");
            return;
        }

        Utf8Console.WriteLine("初始全局值 诸葛亮[" + ownRow.Name + "] 伤害=" + ownRow.DamageStrength + " 治疗=" + ownRow.HealStrength);
        Utf8Console.WriteLine("初始全局值 钟会[" + swapRow.Name + "] 伤害=" + swapRow.DamageStrength + " 治疗=" + swapRow.HealStrength);

        foreach (int scenario in new[] { 1, 2, 3 })
        {
            HeroScenario.SetCurrent(scenario);
            int qz = HeroScenario.GetQuality(zhugeliangId);
            int qh = HeroScenario.GetQuality(zhonghuiId);
            var zOwn = HeroScenario.BuildHeroSkillConfig(zhugeliangId, ownRow);
            var zSwap = HeroScenario.BuildHeroSkillConfig(zhugeliangId, swapRow);
            var hOwn = HeroScenario.BuildHeroSkillConfig(zhonghuiId, swapRow);

            Utf8Console.WriteLine("");
            Utf8Console.WriteLine("=== 剧本" + scenario + "（" + HeroScenario.GetScenarioName(scenario) + "）诸葛亮品质=" + qz + " 钟会品质=" + qh + " ===");
            Utf8Console.WriteLine("诸葛亮 自己[" + ownRow.Name + "] 伤害=" + zOwn.DamageStrength.ToString("F1") + " 治疗=" + zOwn.HealStrength.ToString("F1"));
            Utf8Console.WriteLine("诸葛亮 借用[" + swapRow.Name + "] 伤害=" + zSwap.DamageStrength.ToString("F1") + " 治疗=" + zSwap.HealStrength.ToString("F1"));
            Utf8Console.WriteLine("钟会   自己[" + swapRow.Name + "] 伤害=" + hOwn.DamageStrength.ToString("F1") + " 治疗=" + hOwn.HealStrength.ToString("F1"));
            Utf8Console.WriteLine("tips 诸葛亮(自己): " + StripRich(ConfigManager.GetHeroSkillDescript(ownRow, zhugeliangId, true)));
            Utf8Console.WriteLine("tips 诸葛亮(借用): " + StripRich(ConfigManager.GetHeroSkillDescript(swapRow, zhugeliangId, true)));
        }

        // 找一个不同剧本品质不同的英雄，验证同一技能行在不同剧本下按当前剧本品质重算
        HeroConfig varied = null;
        int v1 = 0, v2 = 0, v3 = 0, v4 = 0;
        foreach (var h in HeroConfig.ConfigList)
        {
            if (string.IsNullOrEmpty(h.Skill1))
                continue;
            int q1 = HeroScenario.GetQuality(h.Id, 1);
            int q2 = HeroScenario.GetQuality(h.Id, 2);
            int q3 = HeroScenario.GetQuality(h.Id, 3);
            int q4 = HeroScenario.GetQuality(h.Id, 4);
            if (q1 != q2 || q2 != q3 || q3 != q4)
            {
                varied = h; v1 = q1; v2 = q2; v3 = q3; v4 = q4;
                break;
            }
        }
        if (varied != null)
        {
            var variedRow = ConfigManager.GetSkillConfig(varied.Skill1, 1);
            Utf8Console.WriteLine("");
            Utf8Console.WriteLine("=== 剧本品质不同的英雄：" + varied.Name + "（品质 剧本1=" + v1 + " 剧本2=" + v2 + " 剧本3=" + v3 + " 剧本4=" + v4 + "）===");
            foreach (int s in new[] { 1, 2, 3, 4 })
            {
                HeroScenario.SetCurrent(s);
                var cfg = HeroScenario.BuildHeroSkillConfig(varied.Id, variedRow);
                Utf8Console.WriteLine("剧本" + s + " 品质=" + HeroScenario.GetQuality(varied.Id)
                    + " 技能[" + variedRow.Name + "]伤害=" + cfg.DamageStrength.ToString("F1")
                    + " tips: " + StripRich(ConfigManager.GetHeroSkillDescript(variedRow, varied.Id, true)));
            }
        }

        // 战斗内验证：甲=诸葛亮（切换为钟会技能），乙=钟会（原技能），同技能行应因英雄不同而数值不同
        HeroScenario.SetCurrent(2);
        float expectZ = HeroScenario.BuildHeroSkillConfig(zhugeliangId, swapRow).DamageStrength;
        float expectH = HeroScenario.BuildHeroSkillConfig(zhonghuiId, swapRow).DamageStrength;

        var battle = new BattleSim();
        battle.Setup(new List<int> { zhugeliangId }, new List<int> { zhonghuiId }, 0);
        battle.Game.players[0].heroSkillChoices[zhugeliangId] = swapSname;
        battle.Start(2026);

        Utf8Console.WriteLine("");
        Utf8Console.WriteLine("=== 战斗内个人技能配置（剧本2）===");
        foreach (var c in battle.World.chessList)
        {
            if (c == null || !c.isHero)
                continue;
            foreach (var sk in c.skills)
            {
                if (sk == null || sk.skillCfg == null)
                    continue;
                if (sk.skillCfg.Sname != ownSname && sk.skillCfg.Sname != swapSname)
                    continue;
                Utf8Console.WriteLine((c.side == 1 ? "甲" : "乙") + " " + HeroConfig.GetConfig(c.heroId).Name
                    + " 技能[" + sk.skillCfg.Name + "] id=" + sk.skillCfg.Id
                    + " 伤害=" + sk.skillCfg.DamageStrength.ToString("F1")
                    + " 治疗=" + sk.skillCfg.HealStrength.ToString("F1") + " Level=" + sk.Level);
            }
        }

        float actualZ = GetHeroSkillDamage(battle, zhugeliangId, swapSname);
        float actualH = GetHeroSkillDamage(battle, zhonghuiId, swapSname);
        Utf8Console.WriteLine("校验 诸葛亮借用技能伤害=" + actualZ.ToString("F1") + " 期望=" + expectZ.ToString("F1")
            + " -> " + (Math.Abs(actualZ - expectZ) < 0.01f ? "PASS" : "FAIL"));
        Utf8Console.WriteLine("校验 钟会自己技能伤害=" + actualH.ToString("F1") + " 期望=" + expectH.ToString("F1")
            + " -> " + (Math.Abs(actualH - expectH) < 0.01f ? "PASS" : "FAIL"));
        Utf8Console.WriteLine("校验 同技能行不同英雄数值不同 -> " + (Math.Abs(actualZ - actualH) > 0.01f ? "PASS" : "FAIL"));

        // 强制满 MP 后跑一小段，确认替换后的技能实际释放
        foreach (var c in battle.World.chessList)
        {
            if (c == null || !c.isHero)
                continue;
            foreach (var sk in c.skills)
            {
                if (sk != null && sk.skillCfg != null && sk.skillCfg.MpCost > 0)
                    sk.mp = sk.skillCfg.MpCost;
            }
        }
        int steps = 0;
        while (!battle.IsFinished && steps < 600)
        {
            battle.Step(0.05f);
            steps++;
        }
        var hits = battle.HitFx.FindAll(h => h.skillName == swapRow.Name && h.attackerName == "诸葛亮");
        Utf8Console.WriteLine("诸葛亮释放替换技能[" + swapRow.Name + "]命中 " + hits.Count + " 次，样例伤害(已减抗)="
            + string.Join(",", hits.Take(5).Select(h => h.damage)));

        Utf8Console.WriteLine("");
        Utf8Console.WriteLine("=== 可切换技能选项 ===");
        foreach (int id in new[] { 101005, 102003, 102026, 103007, 105002 })
        {
            var h = HeroConfig.GetConfig(id);
            Utf8Console.WriteLine(h.Name + "[" + h.Id + "] -> " + string.Join(",", ConfigManager.GetHeroSkillChooseOptions(h)));
        }
    }

    private static float GetHeroSkillDamage(BattleSim battle, int heroId, string sname)
    {
        foreach (var c in battle.World.chessList)
        {
            if (c == null || !c.isHero || c.heroId != heroId)
                continue;
            foreach (var sk in c.skills)
            {
                if (sk != null && sk.skillCfg != null && sk.skillCfg.Sname == sname)
                    return sk.skillCfg.DamageStrength;
            }
        }
        return -1f;
    }

    // 去掉富文本颜色标签，便于控制台阅读
    private static string StripRich(string text)
    {
        return string.IsNullOrEmpty(text) ? "" : Regex.Replace(text, "<[^>]+>", "");
    }
}


