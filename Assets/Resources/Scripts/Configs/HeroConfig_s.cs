﻿﻿﻿﻿using System;
using System.Collections;
using System.Collections.Generic;

namespace CommonConfig
{
    public class HeroConfig
    {
        public class FieldMetaInfo
        {
            public string fieldName;
            public string fieldType;
            public int fieldWidth;
            public string fieldRule;
            public bool fieldIndex;
            public FieldMetaInfo(string name, string type, int width = 0, string rule = "", bool index = false)
            {
                fieldName = name;
                fieldType = type;
                fieldWidth = width;
                fieldRule = rule;
                fieldIndex = index;
            }
        }

        public class CellMeta
        {
            public int row;
            public int col;
            public int? foreColor;
            public int? backColor;
            public CellMeta(int row, int col, int? foreColor, int? backColor)
            {
                this.row = row;
                this.col = col;
                this.foreColor = foreColor;
                this.backColor = backColor;
            }
        }

        private static Dictionary<string, FieldMetaInfo> fieldMeta = new Dictionary<string, FieldMetaInfo>()
        {
            {"Id", new FieldMetaInfo("序列", "int", 60)},
            {"Name", new FieldMetaInfo("名字", "string", 0)},
            {"Version", new FieldMetaInfo("版本", "float", 60, "1.0:#384639,1.1:#333954")},
            {"Job", new FieldMetaInfo("职业", "string", 0)},
            {"Scenario1", new FieldMetaInfo("剧本1·黄巾起义180（品质:阵营，如3:蜀；空=该剧本不出场）", "string", 72, "qs,1:#C8C8C8,2:#1EFF00,3:#6EC6FF,4:#C8A0FF,5:#FFD700")},
            {"Scenario2", new FieldMetaInfo("剧本2·群雄割据194（品质:阵营，如3:蜀；空=该剧本不出场）", "string", 72, "qs,1:#C8C8C8,2:#1EFF00,3:#6EC6FF,4:#C8A0FF,5:#FFD700")},
            {"Scenario3", new FieldMetaInfo("剧本3·三国鼎立220（品质:阵营，如3:蜀；空=该剧本不出场）", "string", 68, "qs,1:#C8C8C8,2:#1EFF00,3:#6EC6FF,4:#C8A0FF,5:#FFD700")},
            {"Scenario4", new FieldMetaInfo("剧本4·三家归晋263（品质:阵营，如3:蜀；空=该剧本不出场）", "string", 72, "qs,1:#C8C8C8,2:#1EFF00,3:#6EC6FF,4:#C8A0FF,5:#FFD700")},
            {"Atk", new FieldMetaInfo("攻击（0=职业基准，>0与职业相加）", "int", 60, "95-100:#FF9900,90-94:#995500,80-89:#33CC33")},
            {"Ap", new FieldMetaInfo("法术强度（0=职业基准，>0与职业相加）", "int", 60, "95-100:#FF9900,90-94:#995500,80-89:#33CC33")},
            {"MagicRate", new FieldMetaInfo("法术倍率（0=继承职业；非0时覆盖职业值。该英雄专属技能伤害/治疗×本值、英雄攻击÷本值）", "float", 60)},
            {"Hp", new FieldMetaInfo("生命", "int", 60)},
            {"AtkP", new FieldMetaInfo("攻击成长百分比（每星，如80=每星+80%）", "int", 60)},
            {"HpP", new FieldMetaInfo("生命成长百分比（每星）", "int", 60)},
            {"AtkSpeed", new FieldMetaInfo("攻速（0=职业基准，>0与职业相加；30=每秒攻击1次，攻速20=1.5秒/次，15=2秒/次）", "int", 83)},
            {"HpRegen", new FieldMetaInfo("生命回复/秒（0=职业基准，非0=相对职业基准±%）", "int", 60)},
            {"MpRegen", new FieldMetaInfo("法力获取加成（%，加法叠加到职业基准；如 +20=额外+20%）", "int", 60)},
            {"Armor", new FieldMetaInfo("护甲（0=职业基准，>0与职业相加）", "int", 60)},
            {"MagicRes", new FieldMetaInfo("魔抗（0=职业基准，>0与职业相加）", "int", 79)},
            {"MoveSpeed", new FieldMetaInfo("移动速度（0=职业默认，>0与职业相加）", "int", 81)},
            {"Range", new FieldMetaInfo("攻击距离（0=职业默认，>0与职业相加）", "int", 60)},
            {"Skill1", new FieldMetaInfo("技能", "string", 0)},
            {"SkillChoose", new FieldMetaInfo("可切换技能（逗号分隔的Sname；空=不可切换；不含Skill1）", "string", 0)},
            {"EffectColor", new FieldMetaInfo("技能特效专有色（#RRGGBB；空=释放技能不染色，品质>=4英雄配置专属色）", "string", 90)},
            {"Icon", new FieldMetaInfo("背景图", "string", 0)},
        };

        public static Dictionary<string, FieldMetaInfo> FieldMeta { get { return fieldMeta; } }

        private static List<CellMeta> cellMeta = new List<CellMeta>();
        public static List<CellMeta> CellMetas { get { return cellMeta; } }

        /// <summary>
        ///序列
        /// </summary>
        public int Id;
        /// <summary>
        ///名字
        /// </summary>
        public string Name;
        /// <summary>
        ///版本（1.0=老武将，1.1=新增武将批次）
        /// </summary>
        public float Version;
        /// <summary>
        ///职业
        /// </summary>
        public string Job;
        /// <summary>
        ///剧本1·黄巾起义180（品质:阵营，如3:蜀；空=该剧本不出场）
        /// </summary>
        public string Scenario1;
        /// <summary>
        ///剧本2·群雄割据194（品质:阵营，如3:蜀；空=该剧本不出场）
        /// </summary>
        public string Scenario2;
        /// <summary>
        ///剧本3·三国鼎立220（品质:阵营，如3:蜀；空=该剧本不出场）
        /// </summary>
        public string Scenario3;
        /// <summary>
        ///剧本4·三家归晋263（品质:阵营，如3:蜀；空=该剧本不出场）
        /// </summary>
        public string Scenario4;
        /// <summary>
        ///攻击（0=职业基准，>0与职业相加）
        /// </summary>
        public int Atk;
        /// <summary>
        ///法术强度（0=职业基准，>0与职业相加）
        /// </summary>
        public int Ap;
        /// <summary>
        ///法术倍率（0=继承职业；非0时覆盖职业值。该英雄专属技能伤害/治疗×本值、英雄攻击÷本值）
        /// </summary>
        public float MagicRate;
        /// <summary>
        ///生命
        /// </summary>
        public int Hp;
        /// <summary>
        ///攻击成长百分比（每星，如80=每星+80%）
        /// </summary>
        public int AtkP;
        /// <summary>
        ///生命成长百分比（每星）
        /// </summary>
        public int HpP;
        /// <summary>
        ///攻速（0=职业基准，>0与职业相加；20=每秒攻击1次，40=每秒2次）
        /// </summary>
        public int AtkSpeed;
        /// <summary>
        ///生命回复/秒（0=职业基准，非0=相对职业基准±%）
        /// </summary>
        public int HpRegen;
        /// <summary>
        ///法力获取加成（%，加法叠加到职业基准值；普攻/受击获得法力时按此百分比提升）
        /// </summary>
        public int MpRegen;
        /// <summary>
        ///护甲
        /// </summary>
        public int Armor;
        /// <summary>
        ///魔抗（0=职业基准，>0与职业相加）
        /// </summary>
        public int MagicRes;
        /// <summary>
        ///移动速度（0=职业默认，>0与职业相加）
        /// </summary>
        public int MoveSpeed;
        /// <summary>
        ///攻击距离（0=职业默认，>0与职业相加）
        /// </summary>
        public int Range;
        /// <summary>
        ///技能
        /// </summary>
        public string Skill1;
        /// <summary>
        ///可切换技能（逗号分隔的Sname；空=不可切换；不含Skill1）
        /// </summary>
        public string SkillChoose;
        /// <summary>
        ///技能特效专有色（#RRGGBB；空=释放技能不染色，品质>=4英雄配置专属色）
        /// </summary>
        public string EffectColor;
        /// <summary>
        ///背景图
        /// </summary>
        public string Icon;


        public HeroConfig(int Id, string Name, float Version, string Job, string Scenario1, string Scenario2, string Scenario3, string Scenario4, int Atk, int Ap, float MagicRate, int Hp, int AtkP, int HpP, int AtkSpeed, int HpRegen, int MpRegen, int Armor, int MagicRes, int MoveSpeed, int Range, string Skill1, string SkillChoose, string EffectColor, string Icon)
        {
            this.Id = Id;
            this.Name = Name;
            this.Version = Version;
            this.Job = Job;
            this.Scenario1 = Scenario1;
            this.Scenario2 = Scenario2;
            this.Scenario3 = Scenario3;
            this.Scenario4 = Scenario4;
            this.Atk = Atk;
            this.Ap = Ap;
            this.MagicRate = MagicRate;
            this.Hp = Hp;
            this.AtkP = AtkP;
            this.HpP = HpP;
            this.AtkSpeed = AtkSpeed;
            this.HpRegen = HpRegen;
            this.MpRegen = MpRegen;
            this.Armor = Armor;
            this.MagicRes = MagicRes;
            this.MoveSpeed = MoveSpeed;
            this.Range = Range;
            this.Skill1 = Skill1;
            this.SkillChoose = SkillChoose;
            this.EffectColor = EffectColor;
            this.Icon = Icon;
        }

        public HeroConfig() { }

        private static Dictionary<int, HeroConfig> config = new Dictionary<int, HeroConfig>();
        public static Dictionary<int, HeroConfig>.ValueCollection ConfigList
        {
            get { return config.Values; }
        }

        public static void Refresh(Dictionary<int, HeroConfig> dict)
        {
            config.Clear();
            config = dict;
            RebuildIndex();
        }

        public static void Load()
        {
            config.Clear();
            config[100001] = new HeroConfig(100001, "刘备", 1.0f, "王", "3:蜀", "4:蜀", "4:蜀", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "刘备", "", "#66D17A", "liubei");
            config[100002] = new HeroConfig(100002, "曹操", 1.0f, "王", "4:魏", "5:魏", "5:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "曹操", "", "#C9A227", "caocao");
            config[100003] = new HeroConfig(100003, "孙权", 1.0f, "王", "", "", "3:吴", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "孙权", "", "", "sunquan");
            config[100004] = new HeroConfig(100004, "董卓", 1.0f, "王", "5:董", "4:董", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "董卓", "", "#8B0000", "dongzhuo");
            config[100005] = new HeroConfig(100005, "司马炎", 1.0f, "王", "", "", "", "2:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "司马炎", "", "", "simayan");
            config[100006] = new HeroConfig(100006, "袁绍", 1.0f, "王", "4:袁", "2:袁", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "袁绍", "", "", "yuanshao");
            config[100007] = new HeroConfig(100007, "刘璋", 1.1f, "王", "", "1:璋", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "刘璋", "", "", "liuzhang");
            config[100008] = new HeroConfig(100008, "刘表", 1.1f, "王", "", "2:表", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "刘表", "", "", "liubiao");
            config[100009] = new HeroConfig(100009, "马腾", 1.1f, "王", "", "2:马", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "马腾", "", "", "mateng");
            config[100011] = new HeroConfig(100011, "刘禅", 1.0f, "王", "", "", "", "1:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "刘禅", "", "", "liushan");
            config[100012] = new HeroConfig(100012, "曹叡", 1.1f, "王", "", "", "", "2:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "曹叡", "", "", "caorui");
            config[100013] = new HeroConfig(100013, "孙皓", 1.1f, "王", "", "", "", "1:吴", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "孙皓", "", "", "sunhao");
            config[100023] = new HeroConfig(100023, "孙坚", 1.0f, "王", "5:吴", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "孙坚", "", "#D94F2B", "sunjian");
            config[100024] = new HeroConfig(100024, "刘宏", 1.2f, "王", "2:汉", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "liuhong");
            config[101001] = new HeroConfig(101001, "赵云", 1.0f, "士", "", "5:蜀", "5:蜀", "4:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "赵云", "", "#CFE6FF", "zhaoyun");
            config[101002] = new HeroConfig(101002, "张飞", 1.0f, "枪", "4:蜀", "5:蜀", "4:蜀", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "张飞", "", "#8B1A1A", "zhangfei");
            config[101003] = new HeroConfig(101003, "马超", 1.0f, "马", "", "4:马", "4:蜀", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "马超", "", "#7FC8FF", "machao");
            config[101004] = new HeroConfig(101004, "诸葛亮", 1.0f, "工", "", "", "5:蜀", "5:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "诸葛亮", "钟会", "#4FB8FF", "zhugeliang");
            config[101005] = new HeroConfig(101005, "关羽", 1.0f, "车", "4:蜀", "5:蜀", "5:蜀", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "关羽", "张飞", "#00BFA5", "guanyu");
            config[101006] = new HeroConfig(101006, "徐庶", 1.0f, "炮", "", "3:蜀", "3:蜀", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "徐庶", "", "", "xusu");
            config[101007] = new HeroConfig(101007, "魏延", 1.0f, "戟", "", "2:表", "3:蜀", "3:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "魏延", "", "", "weiyan");
            config[101008] = new HeroConfig(101008, "黄忠", 1.0f, "弓", "3:野", "4:表", "3:蜀", "4:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "黄忠", "", "#E8B84B", "huangzhong");
            config[101009] = new HeroConfig(101009, "周仓", 1.0f, "盾", "2:蜀", "1:蜀", "1:蜀", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "周仓", "", "", "zhoucang");
            config[101010] = new HeroConfig(101010, "姜维", 1.0f, "车", "", "", "4:蜀", "5:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "姜维", "", "#65D6E8", "jiangwei");
            config[101011] = new HeroConfig(101011, "马岱", 1.0f, "弩", "", "2:马", "2:蜀", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "马岱", "", "", "madai");
            config[101012] = new HeroConfig(101012, "庞统", 1.0f, "棋", "", "4:表", "4:蜀", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "庞统", "", "#FF7A3D", "pangtong");
            config[101013] = new HeroConfig(101013, "李严", 1.0f, "士", "", "2:璋", "2:蜀", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "李严", "", "", "liyan");
            config[101014] = new HeroConfig(101014, "张松", 1.0f, "扇", "", "1:璋", "1:蜀", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "张松", "", "", "zhangsong");
            config[101015] = new HeroConfig(101015, "蒋琬", 1.0f, "医", "", "", "1:蜀", "1:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "蒋琬", "", "", "jiangwan");
            config[101016] = new HeroConfig(101016, "孙乾", 1.0f, "鼓", "1:蜀", "1:蜀", "1:蜀", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "孙乾", "", "", "sunqian");
            config[101017] = new HeroConfig(101017, "费祎", 1.0f, "鼓", "", "", "2:蜀", "2:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "费祎", "", "", "feiyi");
            config[101018] = new HeroConfig(101018, "马谡", 1.0f, "枪", "", "", "1:蜀", "2:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "马谡", "", "", "masu");
            config[101019] = new HeroConfig(101019, "马良", 1.0f, "相", "", "", "2:蜀", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "马良", "", "", "maliang");
            config[101020] = new HeroConfig(101020, "法正", 1.0f, "棋", "", "2:璋", "3:蜀", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "法正", "", "", "fazheng");
            config[101022] = new HeroConfig(101022, "严颜", 1.0f, "盾", "", "2:璋", "2:蜀", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "严颜", "", "", "yanyan");
            config[101023] = new HeroConfig(101023, "黄月英", 1.0f, "工", "", "", "2:蜀", "2:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "黄月英", "", "", "huangyueying");
            config[101024] = new HeroConfig(101024, "孟获", 1.0f, "锤", "", "", "", "3:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "孟获", "", "", "menghuo");
            config[101025] = new HeroConfig(101025, "夏侯霸", 1.1f, "马", "", "", "", "2:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "夏侯霸", "", "", "xiahouba");
            config[101026] = new HeroConfig(101026, "廖化", 1.1f, "马", "", "", "1:蜀", "1:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "廖化", "", "", "liaohua");
            config[101029] = new HeroConfig(101029, "杨仪", 1.1f, "相", "", "", "", "2:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "杨仪", "", "", "yangyi");
            config[101031] = new HeroConfig(101031, "谯周", 1.1f, "棋", "", "", "", "1:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "谯周", "", "", "qiaozhou");
            config[101032] = new HeroConfig(101032, "祝融", 1.1f, "弩", "", "", "", "2:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "祝融", "", "", "zhurong");
            config[101033] = new HeroConfig(101033, "关平", 1.1f, "枪", "", "", "2:蜀", "3:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "关平", "", "", "guanping");
            config[101034] = new HeroConfig(101034, "关兴", 1.1f, "戟", "", "", "", "4:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "关兴", "", "#66BB6A", "guanxing");
            config[101035] = new HeroConfig(101035, "张苞", 1.1f, "枪", "", "", "", "3:蜀", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "张苞", "", "", "zhangbao");
            config[101040] = new HeroConfig(101040, "糜竺", 1.2f, "士", "2:蜀", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "mizhu");
            config[101041] = new HeroConfig(101041, "简雍", 1.2f, "鼓", "2:蜀", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "jianyong");
            config[101042] = new HeroConfig(101042, "糜芳", 1.2f, "弩", "1:蜀", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "mifang");
            config[102001] = new HeroConfig(102001, "郭嘉", 1.0f, "棋", "", "4:魏", "4:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "郭嘉", "", "#7FA8FF", "guojia");
            config[102002] = new HeroConfig(102002, "夏侯惇", 1.0f, "车", "3:魏", "3:魏", "3:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "夏侯惇", "", "", "xiahoudun");
            config[102003] = new HeroConfig(102003, "荀彧", 1.0f, "相", "4:魏", "4:魏", "4:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "荀彧", "郭嘉", "#9FE8D0", "xunyu");
            config[102004] = new HeroConfig(102004, "张辽", 1.0f, "枪", "", "4:董", "4:魏", "4:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "张辽", "", "#8E6BFF", "zhangliao");
            config[102005] = new HeroConfig(102005, "许褚", 1.0f, "锤", "", "4:魏", "4:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "许褚", "", "#D98A3E", "xuchu");
            config[102006] = new HeroConfig(102006, "夏侯渊", 1.0f, "弓", "3:魏", "3:魏", "3:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "夏侯渊", "", "", "xiahouyuan");
            config[102007] = new HeroConfig(102007, "典韦", 1.0f, "戟", "4:魏", "4:魏", "4:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "典韦", "", "#A63F2B", "dianwei");
            config[102008] = new HeroConfig(102008, "张郃", 1.0f, "炮", "", "3:董", "3:魏", "4:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "张郃", "", "#C0A040", "zhanghe");
            config[102009] = new HeroConfig(102009, "徐晃", 1.0f, "弩", "3:魏", "3:魏", "3:魏", "3:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "徐晃", "", "", "xuhuang");
            config[102010] = new HeroConfig(102010, "荀攸", 1.0f, "棋", "3:汉", "3:魏", "3:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "荀攸", "", "", "xunyou");
            config[102011] = new HeroConfig(102011, "于禁", 1.0f, "盾", "2:魏", "2:魏", "2:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "于禁", "", "", "yujin");
            config[102012] = new HeroConfig(102012, "曹仁", 1.0f, "盾", "", "3:魏", "3:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "曹仁", "", "", "caoren");
            config[102013] = new HeroConfig(102013, "曹洪", 1.0f, "锤", "", "2:魏", "2:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "曹洪", "", "", "caohong");
            config[102014] = new HeroConfig(102014, "庞德", 1.0f, "士", "", "3:马", "3:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "庞德", "", "", "pangde");
            config[102015] = new HeroConfig(102015, "乐进", 1.0f, "车", "2:魏", "1:魏", "1:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "乐进", "", "", "lejin");
            config[102016] = new HeroConfig(102016, "司马懿", 1.0f, "扇", "", "", "5:魏", "5:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "司马懿", "", "#7A3E9D", "simayi");
            config[102017] = new HeroConfig(102017, "程昱", 1.0f, "扇", "2:魏", "2:魏", "3:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "程昱", "", "", "chengyu");
            config[102018] = new HeroConfig(102018, "文鸯", 1.0f, "弩", "", "", "3:魏", "4:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "文鸯", "", "#BDD7FF", "wenyuan");
            config[102019] = new HeroConfig(102019, "曹真", 1.0f, "戟", "", "", "3:魏", "3:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "曹真", "", "", "caozhen");
            config[102020] = new HeroConfig(102020, "陈群", 1.0f, "工", "", "1:魏", "1:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "陈群", "", "", "chenqun");
            config[102021] = new HeroConfig(102021, "李典", 1.0f, "士", "", "2:魏", "2:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "李典", "", "", "lidian");
            config[102022] = new HeroConfig(102022, "刘晔", 1.0f, "工", "", "2:魏", "2:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "刘晔", "", "", "liuye");
            config[102023] = new HeroConfig(102023, "曹彰", 1.0f, "马", "", "", "3:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "曹彰", "", "", "caozhang");
            config[102024] = new HeroConfig(102024, "蔡文姬", 1.0f, "琴", "", "", "2:魏", "3:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "蔡文姬", "", "", "caiyan");
            config[102025] = new HeroConfig(102025, "甄宓", 1.0f, "琴", "", "", "1:魏", "1:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "甄宓", "", "", "zhenshi");
            config[102026] = new HeroConfig(102026, "郭淮", 1.1f, "盾", "", "", "", "4:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "郭淮", "张辽", "#9E9E9E", "guohuai");
            config[102027] = new HeroConfig(102027, "蒋济", 1.1f, "扇", "", "", "", "1:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "蒋济", "", "", "jiangji");
            config[102028] = new HeroConfig(102028, "王凌", 1.1f, "锤", "", "", "", "2:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "王凌", "", "", "wangling");
            config[102029] = new HeroConfig(102029, "毌丘俭", 1.1f, "弓", "", "", "", "3:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "毌丘俭", "", "", "guanqiujian");
            config[102030] = new HeroConfig(102030, "王昶", 1.1f, "车", "", "", "", "2:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "王昶", "", "", "wangchang");
            config[102031] = new HeroConfig(102031, "文钦", 1.1f, "锤", "", "", "", "1:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "文钦", "", "", "wenqin");
            config[102032] = new HeroConfig(102032, "诸葛诞", 1.1f, "戟", "", "", "", "2:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "诸葛诞", "", "", "zhugedan");
            config[102033] = new HeroConfig(102033, "王基", 1.1f, "炮", "", "", "", "3:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "王基", "", "", "wangji");
            config[102034] = new HeroConfig(102034, "诸葛绪", 1.1f, "马", "", "", "", "1:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "才干", "", "", "zhugexu");
            config[102036] = new HeroConfig(102036, "郭太后", 1.1f, "盾", "", "", "", "3:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "郭太后", "", "", "guoshi");
            config[102037] = new HeroConfig(102037, "嵇康", 1.1f, "琴", "", "", "", "2:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "嵇康", "", "", "jikang");
            config[102038] = new HeroConfig(102038, "娄圭", 1.1f, "工", "", "1:魏", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "娄圭", "", "", "lougui");
            config[102039] = new HeroConfig(102039, "崔琰", 1.2f, "士", "1:魏", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "cuiyan");
            config[102040] = new HeroConfig(102040, "满宠", 1.2f, "盾", "1:魏", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "manchong");
            config[103001] = new HeroConfig(103001, "孙策", 1.0f, "王", "", "5:吴", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "孙策", "", "#FF4D3D", "sunce");
            config[103003] = new HeroConfig(103003, "甘宁", 1.0f, "弩", "", "4:野", "4:吴", "4:吴", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "甘宁", "", "#2FA8E0", "ganning");
            config[103004] = new HeroConfig(103004, "太史慈", 1.0f, "弓", "", "4:吴", "4:吴", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "太史慈", "", "#FF9F2E", "taishici");
            config[103005] = new HeroConfig(103005, "黄盖", 1.0f, "炮", "3:吴", "2:吴", "2:吴", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "黄盖", "", "", "huanggai");
            config[103006] = new HeroConfig(103006, "周泰", 1.0f, "锤", "", "3:吴", "3:吴", "3:吴", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "周泰", "", "", "zhoutai");
            config[103007] = new HeroConfig(103007, "鲁肃", 1.0f, "鼓", "", "", "4:吴", "4:吴", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "鲁肃", "吕蒙", "#5FD3A8", "lusu");
            config[103008] = new HeroConfig(103008, "周瑜", 1.0f, "扇", "", "5:吴", "5:吴", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "周瑜", "陆逊", "", "zhouyu");
            config[103009] = new HeroConfig(103009, "蒋钦", 1.0f, "戟", "", "2:吴", "2:吴", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "蒋钦", "", "", "jiangqing");
            config[103010] = new HeroConfig(103010, "吕蒙", 1.0f, "盾", "", "", "4:吴", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "吕蒙", "", "#4DB6AC", "lvmeng");
            config[103011] = new HeroConfig(103011, "陆逊", 1.0f, "炮", "", "", "5:吴", "5:吴", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "陆逊", "周瑜", "", "luxun");
            config[103012] = new HeroConfig(103012, "张昭", 1.0f, "相", "3:吴", "3:吴", "3:吴", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "张昭", "", "", "zhangzhao");
            config[103013] = new HeroConfig(103013, "诸葛瑾", 1.0f, "鼓", "", "3:吴", "3:吴", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "诸葛瑾", "", "", "zhugejin");
            config[103014] = new HeroConfig(103014, "孙尚香", 1.0f, "弩", "", "", "3:吴", "3:吴", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "孙尚香", "", "", "sunshangxiang");
            config[103015] = new HeroConfig(103015, "朱桓", 1.0f, "马", "", "", "2:吴", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "朱桓", "", "", "zhuhuan");
            config[103016] = new HeroConfig(103016, "大乔", 1.0f, "琴", "", "2:吴", "2:吴", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "大乔", "", "", "daqiao");
            config[103017] = new HeroConfig(103017, "小乔", 1.0f, "琴", "", "2:吴", "2:吴", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "小乔", "", "", "xiaoqiao");
            config[103018] = new HeroConfig(103018, "丁奉", 1.0f, "炮", "", "", "1:吴", "1:吴", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "丁奉", "", "", "dingfeng");
            config[103019] = new HeroConfig(103019, "凌统", 1.0f, "弓", "", "", "1:吴", "2:吴", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "凌统", "", "", "lingtong");
            config[103020] = new HeroConfig(103020, "潘璋", 1.0f, "锤", "", "1:吴", "1:吴", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "潘璋", "", "", "panzhang");
            config[103021] = new HeroConfig(103021, "徐盛", 1.0f, "弓", "", "", "1:吴", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "才干", "", "", "xusheng");
            config[103022] = new HeroConfig(103022, "程普", 1.0f, "车", "3:吴", "2:吴", "2:吴", "2:吴", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "程普", "", "", "chengpu");
            config[103023] = new HeroConfig(103023, "韩当", 1.0f, "马", "2:吴", "2:吴", "2:吴", "2:吴", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "韩当", "", "", "handang");
            config[103024] = new HeroConfig(103024, "诸葛恪", 1.1f, "扇", "", "", "2:吴", "3:吴", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "诸葛恪", "", "", "zhugege");
            config[103025] = new HeroConfig(103025, "陆抗", 1.1f, "盾", "", "", "", "5:吴", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "陆抗", "陆逊", "#6FA8B8", "lukang");
            config[103026] = new HeroConfig(103026, "张悌", 1.1f, "士", "", "", "", "1:吴", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "张悌", "", "", "zhangdi");
            config[103029] = new HeroConfig(103029, "步骘", 1.1f, "相", "", "", "2:吴", "2:吴", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "步骘", "", "", "buzhi");
            config[103030] = new HeroConfig(103030, "朱然", 1.1f, "士", "", "", "2:吴", "2:吴", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "朱然", "", "", "zhuran");
            config[103031] = new HeroConfig(103031, "张纮", 1.2f, "棋", "3:吴", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "zhanghong");
            config[103032] = new HeroConfig(103032, "朱治", 1.2f, "枪", "2:吴", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "zhuzhi");
            config[103033] = new HeroConfig(103033, "祖茂", 1.2f, "弩", "2:吴", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "zumao");
            config[103034] = new HeroConfig(103034, "吕范", 1.2f, "棋", "1:吴", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "lvfan");
            config[104001] = new HeroConfig(104001, "吕布", 1.0f, "马", "5:董", "5:董", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "吕布", "", "#B070E0", "lvbu");
            config[104002] = new HeroConfig(104002, "华雄", 1.0f, "戟", "4:董", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "华雄", "", "", "huaxiong");
            config[104003] = new HeroConfig(104003, "贾诩", 1.0f, "相", "", "3:董", "3:魏", "4:魏", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "贾诩", "", "#4E7A5A", "jiaxu");
            config[104004] = new HeroConfig(104004, "貂蝉", 1.0f, "琴", "1:董", "3:董", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "貂蝉", "", "", "diaochan");
            config[104006] = new HeroConfig(104006, "高顺", 1.0f, "炮", "2:董", "2:董", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "高顺", "", "", "gaoshun");
            config[104007] = new HeroConfig(104007, "李儒", 1.0f, "扇", "4:董", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "李儒", "", "", "liru");
            config[104008] = new HeroConfig(104008, "陈宫", 1.0f, "棋", "", "3:董", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "陈宫", "", "", "chengong");
            config[104009] = new HeroConfig(104009, "张绣", 1.0f, "枪", "", "3:董", "3:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "张绣", "", "", "zhangxiu");
            config[104010] = new HeroConfig(104010, "李傕", 1.2f, "马", "3:董", "3:董", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "lijue");
            config[104011] = new HeroConfig(104011, "郭汜", 1.2f, "马", "2:董", "2:董", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "guosi");
            config[104013] = new HeroConfig(104013, "董旻", 1.2f, "士", "1:董", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "dongmin");
            config[105001] = new HeroConfig(105001, "邓艾", 1.0f, "盾", "", "", "", "5:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "邓艾", "", "#B08D57", "dengai");
            config[105002] = new HeroConfig(105002, "司马师", 1.0f, "鼓", "", "", "", "4:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "司马师", "杜预", "#3A6FB0", "simashi");
            config[105003] = new HeroConfig(105003, "司马昭", 1.0f, "扇", "", "", "", "2:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "司马昭", "", "", "simazhao");
            config[105005] = new HeroConfig(105005, "钟会", 1.0f, "棋", "", "", "", "4:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "钟会", "", "#3E9E8E", "zhonghui");
            config[105006] = new HeroConfig(105006, "陈泰", 1.0f, "马", "", "", "", "3:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "陈泰", "", "", "chentai");
            config[105007] = new HeroConfig(105007, "杜预", 1.0f, "工", "", "", "", "5:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "杜预", "", "#4C9ED9", "duyu");
            config[105008] = new HeroConfig(105008, "王濬", 1.0f, "炮", "", "", "", "2:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "王濬", "", "", "wangrui");
            config[105009] = new HeroConfig(105009, "王双", 1.0f, "锤", "", "", "", "2:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "王双", "", "", "wangshuang");
            config[105010] = new HeroConfig(105010, "羊祜", 1.1f, "相", "", "", "", "4:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "羊祜", "", "#7FD6C2", "yangku");
            config[105011] = new HeroConfig(105011, "贾充", 1.1f, "相", "", "", "", "3:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "贾充", "", "", "jiachong");
            config[105012] = new HeroConfig(105012, "王浑", 1.1f, "弓", "", "", "", "1:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "王浑", "", "", "wanghun");
            config[105013] = new HeroConfig(105013, "张华", 1.1f, "棋", "", "", "", "2:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "张华", "", "", "zhanghua");
            config[105014] = new HeroConfig(105014, "裴秀", 1.1f, "工", "", "", "", "3:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "裴秀", "", "", "peixiu");
            config[105015] = new HeroConfig(105015, "司马攸", 1.1f, "扇", "", "", "", "1:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "司马攸", "", "", "simayou");
            config[105017] = new HeroConfig(105017, "司马孚", 1.1f, "士", "", "", "", "4:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "司马孚", "", "#7E57C2", "simafu");
            config[105018] = new HeroConfig(105018, "司马伦", 1.1f, "车", "", "", "", "2:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "司马伦", "", "", "simalun");
            config[105019] = new HeroConfig(105019, "荀顗", 1.1f, "鼓", "", "", "", "2:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "荀顗", "", "", "xunyi");
            config[105020] = new HeroConfig(105020, "辛宪英", 1.1f, "棋", "", "", "", "2:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "辛宪英", "", "", "xinxianying");
            config[105021] = new HeroConfig(105021, "张春华", 1.1f, "琴", "", "", "", "3:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "张春华", "", "", "zhangchunhua");
            config[105022] = new HeroConfig(105022, "阮籍", 1.1f, "琴", "", "", "", "1:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "阮籍", "", "", "ruanji");
            config[105023] = new HeroConfig(105023, "王元姬", 1.1f, "琴", "", "", "", "2:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "王元姬", "", "", "wangyuanji");
            config[105024] = new HeroConfig(105024, "石苞", 1.3f, "枪", "", "", "", "3:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "石苞", "", "", "shibao");
            config[105025] = new HeroConfig(105025, "陈骞", 1.3f, "戟", "", "", "", "3:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "陈骞", "", "", "chenqian");
            config[105026] = new HeroConfig(105026, "荀勖", 1.3f, "棋", "", "", "", "2:晋", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "荀勖", "", "", "xunxu");
            config[106001] = new HeroConfig(106001, "颜良", 1.0f, "车", "3:袁", "3:袁", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "颜良", "", "", "yanliang");
            config[106002] = new HeroConfig(106002, "文丑", 1.0f, "戟", "3:袁", "3:袁", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "文丑", "", "", "wenchou");
            config[106003] = new HeroConfig(106003, "田丰", 1.0f, "鼓", "2:袁", "3:袁", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "田丰", "", "", "tianfeng");
            config[106004] = new HeroConfig(106004, "鞠义", 1.0f, "弩", "3:袁", "2:袁", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "鞠义", "", "", "juyi");
            config[106005] = new HeroConfig(106005, "许攸", 1.0f, "扇", "2:袁", "2:袁", "2:魏", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "许攸", "", "", "xuyou");
            config[106006] = new HeroConfig(106006, "高览", 1.0f, "弓", "", "1:袁", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "高览", "", "", "gaolan");
            config[106007] = new HeroConfig(106007, "沮授", 1.0f, "相", "", "2:袁", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "沮授", "", "", "jushou");
            config[106008] = new HeroConfig(106008, "郭图", 1.0f, "琴", "", "1:袁", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "郭图", "", "", "guotu");
            config[106009] = new HeroConfig(106009, "袁术", 1.2f, "弩", "3:袁", "4:野", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "yuanshu");
            config[106010] = new HeroConfig(106010, "淳于琼", 1.2f, "锤", "2:袁", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "chunyuqiong");
            config[106011] = new HeroConfig(106011, "审配", 1.2f, "盾", "2:袁", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "shengpei");
            config[106012] = new HeroConfig(106012, "陈琳", 1.2f, "鼓", "1:袁", "1:袁", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "chenlin");
            config[107001] = new HeroConfig(107001, "皇甫嵩", 1.2f, "炮", "5:汉", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "huangpusong");
            config[107002] = new HeroConfig(107002, "卢植", 1.2f, "相", "4:汉", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "luzhi");
            config[107003] = new HeroConfig(107003, "朱儁", 1.2f, "弓", "4:汉", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "zhujun");
            config[107004] = new HeroConfig(107004, "何进", 1.2f, "锤", "3:汉", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "hejin");
            config[107005] = new HeroConfig(107005, "王允", 1.2f, "相", "3:汉", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "wangyun");
            config[107006] = new HeroConfig(107006, "华歆", 1.2f, "相", "3:汉", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "huaxin");
            config[107007] = new HeroConfig(107007, "钟繇", 1.2f, "棋", "3:汉", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "zhongyao");
            config[107008] = new HeroConfig(107008, "孔融", 1.2f, "琴", "2:汉", "3:野", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "kongrong");
            config[107009] = new HeroConfig(107009, "蔡邕", 1.2f, "琴", "2:汉", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "caiyong");
            config[107010] = new HeroConfig(107010, "董昭", 1.2f, "扇", "2:汉", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "dongzhao");
            config[108004] = new HeroConfig(108004, "波才", 1.2f, "戟", "3:黄", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "bocai");
            config[108005] = new HeroConfig(108005, "管亥", 1.2f, "枪", "3:黄", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "guanhai");
            config[108006] = new HeroConfig(108006, "赵弘", 1.2f, "戟", "3:黄", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "zhaohong");
            config[108007] = new HeroConfig(108007, "韩忠", 1.2f, "锤", "3:黄", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "hanzhong");
            config[108008] = new HeroConfig(108008, "龚都", 1.2f, "枪", "3:黄", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "gongdu");
            config[108009] = new HeroConfig(108009, "张燕", 1.2f, "马", "2:黄", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "zhangyan");
            config[108010] = new HeroConfig(108010, "张曼成", 1.2f, "琴", "2:黄", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "zhangmancheng");
            config[108011] = new HeroConfig(108011, "程远志", 1.2f, "炮", "2:黄", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "chengyuanzhi");
            config[108012] = new HeroConfig(108012, "刘辟", 1.2f, "枪", "1:黄", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "liupi");
            config[108013] = new HeroConfig(108013, "裴元绍", 1.2f, "锤", "1:黄", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "peiyuanshao");
            config[110002] = new HeroConfig(110002, "张任", 1.0f, "弓", "", "2:璋", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "张任", "", "", "zhangren");
            config[110003] = new HeroConfig(110003, "华佗", 1.0f, "医", "2:野", "2:野", "2:野", "2:野", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "华佗", "", "", "huatuo");
            config[110006] = new HeroConfig(110006, "于吉", 1.0f, "医", "4:野", "2:野", "2:野", "3:野", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "于吉", "", "", "yuji");
            config[108001] = new HeroConfig(108001, "张角", 1.0f, "王", "5:黄", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "张角", "", "#B39DDB", "zhangjiao");
            config[108002] = new HeroConfig(108002, "张宝", 1.0f, "医", "4:黄", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "张宝", "", "", "zhangbao2");
            config[108003] = new HeroConfig(108003, "张梁", 1.0f, "士", "3:黄", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "张梁", "", "", "zhangliang");
            config[110011] = new HeroConfig(110011, "左慈", 1.0f, "医", "2:野", "3:野", "3:野", "3:野", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "左慈", "", "", "zuoci");
            config[110012] = new HeroConfig(110012, "黄祖", 1.2f, "弓", "3:野", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "huangzu");
            config[110013] = new HeroConfig(110013, "蔡瑁", 1.2f, "弓", "2:野", "", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "caimao");
            config[110014] = new HeroConfig(110014, "公孙瓒", 1.2f, "马", "", "4:野", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "gongsunzan");
            config[110016] = new HeroConfig(110016, "张鲁", 1.2f, "医", "", "3:野", "", "", 0, 0, 0f, 0, 100, 100, 0, 0, 0, 0, 0, 0, 0, "", "", "", "zhanglu");

            RebuildIndex();

        }

        private static void RebuildIndex()
        {
            foreach (var kv in config)
            {
            }
        }

        public static HeroConfig GetConfig(int id)
        {
            HeroConfig data;
            if (config.TryGetValue(id, out data))
            {
                return data;
            }
            throw new NullReferenceException(string.Format("配置表HeroConfig不存在id={0}", id));
        }


        public static bool HasConfig(int id)
        {
            if (config.ContainsKey(id))
            {
                return true;
            }
            return false;
        }

        public static void Assign(int id, HeroConfig configData)
        {
            config[id] = configData; 
        }

        public static void Add(int id, HeroConfig configData)
        {
            if (!config.ContainsKey(id))
            {
                config.Add(id, configData);
            }
        }

        public static void Remove(int id)
        {
            if (config.ContainsKey(id))
            {
                config.Remove(id);
            }
        }
    }
}
