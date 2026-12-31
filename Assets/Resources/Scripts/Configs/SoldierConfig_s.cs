﻿﻿﻿﻿﻿using System;
using System.Collections;
using System.Collections.Generic;

namespace CommonConfig
{
    public class SoldierConfig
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
            {"Lv", new FieldMetaInfo("等级", "int", 60)},
            {"EntitySize", new FieldMetaInfo("实体尺寸（水平占位尺寸，米；英雄默认10，小兵默认5=UnitBing/UnitBing2/UnitSpell 的水平缩放；与模型预制体缩放不一致时按比例缩放 x/z，y 不变）", "float", 60)},
            {"Atk", new FieldMetaInfo("攻击力", "int", 60)},
            {"Hp", new FieldMetaInfo("生命", "int", 60)},
            {"AtkP", new FieldMetaInfo("每级攻击成长（士兵等级每级提升的攻击）", "float", 60)},
            {"HpP", new FieldMetaInfo("每级生命成长（士兵等级每级提升的生命）", "float", 60)},
            {"AtkSpeed", new FieldMetaInfo("攻速（30=每秒攻击1次，攻速20=1.5秒/次，15=2秒/次）", "int", 60)},
            {"Armor", new FieldMetaInfo("护甲", "int", 60)},
            {"MagicRes", new FieldMetaInfo("魔抗", "int", 60)},
            {"MoveSpeed", new FieldMetaInfo("移动速度", "int", 60)},
            {"Range", new FieldMetaInfo("攻击距离", "int", 60)},
            {"MissileSpeed", new FieldMetaInfo("导弹速度", "int", 60)},
            {"MissileHight", new FieldMetaInfo("导弹高度", "float", 60)},
            {"IsShadow", new FieldMetaInfo("是否隐藏", "bool", 0)},
            {"Skill", new FieldMetaInfo("技能（技能缩写Sname，与英雄 Skill1 同口径）", "string", 0)},
            {"Model", new FieldMetaInfo("模型", "string", 0)},
            {"HitEffect", new FieldMetaInfo("hit", "string", 284, "effect")},
            {"IsDrop", new FieldMetaInfo("是否掉落（死亡时从 ItemConfig 掉落池按回合与权重随机一个道具）", "bool", 0)},
            {"Img", new FieldMetaInfo("贴图/头像路径（PVE怪物代替玩家头像）", "string", 182)},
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
        ///等级
        /// </summary>
        public int Lv;
        public float EntitySize;
        /// <summary>
        ///攻击力
        /// </summary>
        public int Atk;
        /// <summary>
        ///生命
        /// </summary>
        public int Hp;
        /// <summary>
        ///每级攻击成长（士兵等级每级提升的攻击，float）
        /// </summary>
        public float AtkP;
        /// <summary>
        ///每级生命成长（士兵等级每级提升的生命，float）
        /// </summary>
        public float HpP;
        /// <summary>
        ///攻速（20=每秒攻击1次，40=每秒2次）
        /// </summary>
        public int AtkSpeed;
        /// <summary>
        ///护甲
        /// </summary>
        public int Armor;
        /// <summary>
        ///魔抗
        /// </summary>
        public int MagicRes;
        /// <summary>
        ///移动速度
        /// </summary>
        public int MoveSpeed;
        /// <summary>
        ///攻击距离
        /// </summary>
        public int Range;
        /// <summary>
        ///导弹速度
        /// </summary>
        public int MissileSpeed;
        /// <summary>
        ///导弹高度
        /// </summary>
        public float MissileHight;
        /// <summary>
        ///是否隐藏
        /// </summary>
        public bool IsShadow;
        /// <summary>
        ///技能
        /// </summary>
        public string Skill;
        /// <summary>
        ///模型
        /// </summary>
        public string Model;
        /// <summary>
        ///hit
        /// </summary>
        public string HitEffect;
        /// <summary>
        ///是否掉落（死亡时从 ItemConfig 掉落池按当前回合与权重随机掉落一个道具）
        /// </summary>
        public bool IsDrop;
        /// <summary>
        ///贴图/头像路径（如PlayerPic/monster；PVE怪物用其代替玩家头像显示在模型上，为空用默认材质）
        /// </summary>
        public string Img;


        public SoldierConfig(int Id, string Name, int Lv, float EntitySize, int Atk, int Hp, float AtkP, float HpP, int AtkSpeed, int Armor, int MagicRes, int MoveSpeed, int Range, int MissileSpeed, float MissileHight, bool IsShadow, string Skill, string Model, string HitEffect, bool IsDrop, string Img)
        {
            this.Id = Id;
            this.Name = Name;
            this.Lv = Lv;
            this.EntitySize = EntitySize;
            this.Atk = Atk;
            this.Hp = Hp;
            this.AtkP = AtkP;
            this.HpP = HpP;
            this.AtkSpeed = AtkSpeed;
            this.Armor = Armor;
            this.MagicRes = MagicRes;
            this.MoveSpeed = MoveSpeed;
            this.Range = Range;
            this.MissileSpeed = MissileSpeed;
            this.MissileHight = MissileHight;
            this.IsShadow = IsShadow;
            this.Skill = Skill;
            this.Model = Model;
            this.HitEffect = HitEffect;
            this.IsDrop = IsDrop;
            this.Img = Img;
        }

        public SoldierConfig() { }

        private static Dictionary<int, SoldierConfig> config = new Dictionary<int, SoldierConfig>();
        public static Dictionary<int, SoldierConfig>.ValueCollection ConfigList
        {
            get { return config.Values; }
        }

        public static void Refresh(Dictionary<int, SoldierConfig> dict)
        {
            config.Clear();
            config = dict;
            RebuildIndex();
        }

        public static void Load()
        {
            config.Clear();
            config[500001] = new SoldierConfig(500001, "小兵", 1, 5f, 18, 240, 5.5f, 70f, 15, 0, 0, 10, 6, 0, 0f, false, "", "UnitBing", "SwordHitBlue", false, "");
            config[500002] = new SoldierConfig(500002, "远程小兵", 1, 5f, 24, 140, 7f, 50f, 15, 0, 0, 7, 29, 15, 1.5f, false, "", "UnitBing2", "BulletExplosionBlue", false, "");
            config[500003] = new SoldierConfig(500003, "精锐步兵", 1, 5f, 36, 480, 0f, 0f, 16, 20, 10, 10, 6, 0, 0f, false, "", "UnitBing", "SwordHitBlue", false, "Textures/UnitPic/sod1_elite");
            config[500004] = new SoldierConfig(500004, "精锐弓兵", 1, 5f, 48, 300, 0f, 0f, 16, 5, 5, 7, 35, 16, 1.5f, false, "", "UnitBing2", "BulletExplosionBlue", false, "Textures/UnitPic/sod2_elite");
            config[501001] = new SoldierConfig(501001, "法术场", 1, 5f, 0, 9999, 0f, 0f, 15, 0, 0, 0, 0, 0, 0f, true, "", "UnitSpell", "", false, "");
            config[501002] = new SoldierConfig(501002, "关羽影子", 1, 10f, 2, 2, 0f, 0f, 15, 0, 0, 10, 11, 0, 0f, false, "", "UnitHero", "SwordHitYellowCritical", false, "");
            config[502001] = new SoldierConfig(502001, "木牛流马lv1", 1, 5f, 12, 420, 0f, 0f, 12, 10, 8, 6, 3, 0, 0f, false, "", "UnitBing", "SwordHitBlue", false, "Textures/UnitPic/MuNiuLiMa");
            config[502002] = new SoldierConfig(502002, "木牛流马lv2", 2, 5f, 16, 620, 0f, 0f, 12, 14, 12, 6, 3, 0, 0f, false, "", "UnitBing", "SwordHitBlue", false, "Textures/UnitPic/MuNiuLiMa");
            config[502003] = new SoldierConfig(502003, "喷火兽lv1", 1, 5f, 22, 160, 0f, 0f, 15, 2, 0, 9, 32, 15, 1.5f, false, "喷火", "UnitBing2", "ExplosionFireballFire", false, "Textures/UnitPic/SpitFireBeast");
            config[502004] = new SoldierConfig(502004, "机巧辅助lv1", 1, 5f, 8, 240, 0f, 0f, 14, 4, 6, 8, 6, 0, 0f, false, "机巧疗", "UnitBing", "SwordHitYellowCritical", false, "Textures/UnitPic/GongAux");
            config[502005] = new SoldierConfig(502005, "喷火兽lv2", 2, 5f, 30, 220, 0f, 0f, 16, 3, 0, 9, 34, 16, 1.5f, false, "喷火", "UnitBing2", "ExplosionFireballFire", false, "Textures/UnitPic/SpitFireBeast");
            config[502006] = new SoldierConfig(502006, "哮天犬", 1, 5f, 45, 800, 0f, 0f, 15, 20, 10, 10, 8, 0, 0f, false, "", "UnitBing", "SwordHitYellowCritical", false, "Textures/UnitPic/XiaotianQuan");
            config[590001] = new SoldierConfig(590001, "狼", 1, 5f, 40, 400, 0f, 0f, 15, 10, 5, 9, 8, 0, 0f, false, "", "UnitBing", "SwordHitYellowCritical", true, "Textures/UnitPic/wolf");
            config[590002] = new SoldierConfig(590002, "猿猴", 1, 5f, 30, 300, 0f, 0f, 12, 4, 0, 9, 35, 15, 1.5f, false, "", "UnitBing2", "CartoonRollingStone", true, "Textures/UnitPic/Monkey");
            config[590003] = new SoldierConfig(590003, "猪怪", 1, 9f, 55, 1400, 0f, 0f, 10, 40, 25, 6, 12, 0, 0f, false, "", "UnitBing", "SwordHitYellowCritical", true, "Textures/UnitPic/Boar");
            config[590004] = new SoldierConfig(590004, "蛇怪", 1, 6f, 42, 520, 0f, 0f, 14, 6, 8, 9, 40, 16, 1.5f, false, "蛇毒", "UnitBing2", "BulletExplosionGreen", true, "Textures/UnitPic/Snake");
            config[590005] = new SoldierConfig(590005, "老虎怪", 1, 10f, 95, 2400, 0f, 0f, 10, 60, 40, 7, 12, 0, 0f, false, "", "UnitBing", "SwordHitYellowCritical", true, "Textures/UnitPic/Tiger");
            config[590099] = new SoldierConfig(590099, "木桩", 1, 9f, 0, 100000, 0f, 0f, 15, 0, 0, 0, 0, 0, 0f, false, "", "UnitBing", "", false, "Textures/UnitPic/MuNiuLiMa");

            RebuildIndex();

        }

        private static void RebuildIndex()
        {
            foreach (var kv in config)
            {
            }
        }

        public static SoldierConfig GetConfig(int id)
        {
            SoldierConfig data;
            if (config.TryGetValue(id, out data))
            {
                return data;
            }
            throw new NullReferenceException(string.Format("配置表SoldierConfig不存在id={0}", id));
        }


        public static bool HasConfig(int id)
        {
            if (config.ContainsKey(id))
            {
                return true;
            }
            return false;
        }

        public static void Assign(int id, SoldierConfig configData)
        {
            config[id] = configData; 
        }

        public static void Add(int id, SoldierConfig configData)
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
