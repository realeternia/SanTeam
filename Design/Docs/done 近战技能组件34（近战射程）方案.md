# 近战技能组件 34（近战射程）方案

> 状态：**已落地** —— 组件 34 已加入 `SkillTemplateComponentConfig_s.cs`；28 名近战英雄、140 行 `SkillConfig` 已改为 `Range=10` 并追加 `近战射程` 组件。
> 相关配置：[SkillTemplateComponentConfig_s.cs](../../Assets/Resources/Scripts/Configs/SkillTemplateComponentConfig_s.cs)、[SkillConfig_s.cs](../../Assets/Resources/Scripts/Configs/SkillConfig_s.cs)、[HeroConfig_s.cs](../../Assets/Resources/Scripts/Configs/HeroConfig_s.cs)、[JobConfig_s.cs](../../Assets/Resources/Scripts/Configs/JobConfig_s.cs)。
> 规则依据：[combat-rules](../../.trae/skills/combat-rules/SKILL.md)、[新武将技能设计方案（模板+组件）](新武将技能设计方案（模板+组件）.md)。

## 一、目标

1. 新增技能组件 `34 近战射程`：把技能射程固定为 `10`，只比近战职业普攻射程 `7` 多一点点；作为负向组件，评分 `-2`。
2. 用该组件收口现有近战职业的伤害技能射程：Q1/Q2 尽量给（Q2 个别保留原射程），Q3 个别给，Q4/Q5 暂不动。
3. 改为近战射程的技能同步去掉 `弹道` 及其衍生表现组件（`弹道放大/残影/空气扰动/左右扭动/双生/三生/旋转`）和 `TargetType` 里的 `missile*` 标记。

> 口径说明：需求原文「比近战 job 伤害多一点点」按「比近战职业普攻射程 7 多一点点」理解，即 `Range = 10`。

## 二、组件 34 定义（已加入）

在 [SkillTemplateComponentConfig_s.cs](../../Assets/Resources/Scripts/Configs/SkillTemplateComponentConfig_s.cs) 的 `Load()` 中新增：

```csharp
config[34] = new SkillTemplateComponentConfig(34, "近战射程", "射程", new string[]{"Damage"}, "Range=10", 1, -2f,
    "技能射程固定为 10（略高于近战职业普攻射程 7），近战伤害技能只能贴近目标施放",
    "负向项：射程从模板默认 40 缩短到 10，按可触达目标与触发成功率折价", false);
```

| 字段 | 取值 | 说明 |
|---|---|---|
| Id | 34 | 紧接现有射程组件 30~33 |
| Name | 近战射程 | 组件名，写入技能 `Modules` |
| Category | 射程 | 与 30~33 同类别 |
| Templates | `["Damage"]` | 仅适用于伤害类模板 |
| Effect | `Range=10` | **绝对覆盖**模板 Range（区别于现有 `Range+=20` 叠加） |
| Quality | 1 | 负向限制组件 |
| Score | -2 | 负向项，技能总分同步 -2 |
| IsSpecial | false | 非特殊机制 |

### 生效口径

- 运行时以 `SkillConfig.Range` 为准，组件本身不参与运行时计算；已把目标技能 5 个等级行的 `Range` 全部改为 `10`，并在 `Modules` 中追加 `"近战射程"`。
- 技能射程判定走 [WorldManager.CheckInRange](../../Assets/Resources/Scripts/WorldManager.cs)：中心距 ≤ `Range + 攻方半径 + 守方半径`。
  - 近战普攻：`7 + 5 + 5 = 17m`（[Chess.cs](../../Assets/Resources/Scripts/Combat/Chess.cs) 普攻射程 7）。
  - 带本组件技能：`10 + 5 + 5 = 20m`，比普攻多 3m。
  - 远程技能（Range 25/35/50）：中心距 35/45/60m。

## 三、筛选规则

1. 英雄职业为近战：`王/马/车/士/盾/锤/枪/戟`（[JobConfig_s.cs](../../Assets/Resources/Scripts/Configs/JobConfig_s.cs) 射程 7）。
2. 技能实际造成伤害：`SkillConfig.DamageStrength > 0`。
3. 技能索敌需要射程校验：`TargetType` 不含 `self`、模板不是「群体伤害自身中心」类。
4. 品质档位：Q1/Q2 尽量给（Q2 个别保留原射程）；Q3 个别给；Q4/Q5 不动。
5. 改为近战射程的技能：移除 `Modules` 中的弹道类组件，移除 `TargetType` 中的 `missile/missileAfterimage/missileDistort/missileWiggle/missileTwin/missileTriple/missileOrbit`，移除 `Strength2` 中的 `missileScaleRate`。

> 品质按剧本列解析（`Scenario1~4` 的「品质:阵营」）。同一英雄跨剧本品质不同时（如关平剧本 3 为 Q2、剧本 4 为 Q3），技能行跨剧本共用，只要任一剧本为 Q1/Q2 就按低档处理。

## 四、Q1/Q2 已改清单（22 名，110 行）

| 英雄 (Id) | 职业 | 剧本品质 | 技能名 | 技能类型 | 改后 Range | 改后 Modules |
|---|---|---|---|---|---:|---|
| 刘表 (100008) | 王 | 2:Q2 | 乱政 | 单控 | 10 | 混乱、近战射程 |
| 马腾 (100009) | 王 | 2:Q2 | 腾驾 | 单伤 | 10 | 减防、减攻、效果提升30、近战射程 |
| 曹叡 (100012) | 王 | 4:Q2 | 压制 | 单控 | 10 | 法力转移、近战射程 |
| 孙皓 (100013) | 王 | 4:Q1 | 暴敛 | 群伤 | 10 | 增伤、近战射程 |
| 马谡 (101018) | 枪 | 3:Q1,4:Q2 | 突刺 | 单伤 | 10 | 近战射程 |
| 夏侯霸 (101025) | 马 | 4:Q2 | 归汉 | 单伤 | 10 | 减防、效果提升50、近战射程 |
| 廖化 (101026) | 马 | 3:Q1,4:Q1 | 先锋斩 | 单伤 | 10 | 减防、近战射程 |
| 关平 (101033) | 枪 | 3:Q2,4:Q3 | 承志 | 群伤 | 10 | 近战射程 |
| 曹洪 (102013) | 锤 | 2:Q2,3:Q2 | 裂盾 | 单伤 | 10 | 按护盾加成伤害、近战射程 |
| 乐进 (102015) | 车 | 1:Q1,2:Q1,3:Q1 | 御斩 | 单伤 | 10 | 随机增伤、近战射程 |
| 文钦 (102031) | 锤 | 4:Q1 | 奋锤 | 单伤 | 10 | 近战射程（已去掉弹道/missile） |
| 蒋钦 (103009) | 戟 | 2:Q2,3:Q2 | 断流 | 单伤 | 10 | 持续伤害、效果提升30、近战射程 |
| 朱桓 (103015) | 马 | 3:Q2 | 标记 | 单伤 | 10 | 增伤、近战射程 |
| 潘璋 (103020) | 锤 | 2:Q1,3:Q1 | 偷刃 | 单伤 | 10 | 减防、近战射程（已去掉弹道/missile） |
| 程普 (103022) | 车 | 1:Q2,2:Q2,3:Q2,4:Q2 | 横扫 | 单伤 | 10 | 护盾、有盾增伤、近战射程 |
| 朱治 (103032) | 枪 | 1:Q2 | 锐枪 | 单控 | 10 | 增伤、近战射程 |
| 郭汜 (104011) | 马 | 1:Q2,2:Q2 | 掠阵 | 单伤 | 10 | 减防、效果提升30、近战射程 |
| 董旻 (104013) | 士 | 1:Q1 | 护身 | 单伤 | 10 | 护盾、加护甲、近战射程 |
| 王双 (105009) | 锤 | 4:Q2 | 崩山 | 单伤 | 10 | 减防、兵种克制、近战射程 |
| 淳于琼 (106010) | 锤 | 1:Q2 | 猛击 | 单伤 | 10 | 减防、近战射程（已去掉弹道/missile） |
| 刘辟 (108012) | 枪 | 1:Q1 | 劫掠 | 单伤 | 10 | 减防、效果提升30、随机增伤、近战射程 |
| 裴元绍 (108013) | 锤 | 1:Q1 | 伏击 | 单伤 | 10 | 近战射程 |

### Q2 保留原射程例外（2 名，未改）

| 英雄 (Id) | 职业 | 剧本品质 | 技能名 | Range | 保留原因 |
|---|---|---|---|---:|---|
| 韩当 (103023) | 马 | 1~4:Q2 | 双射 | 40 | 「双射」为弹道双发，保留弹道与远程射程 |
| 王昶 (102030) | 车 | 4:Q2 | 屯田 | 40 | 远程落点雷电阵 + 持续场移动，保留原射程 |

## 五、Q3 已改（6 名，30 行）

| 英雄 (Id) | 职业 | 剧本品质 | 技能名 | 技能类型 | 改后 Range | 改后 Modules |
|---|---|---|---|---|---:|---|
| 曹仁 (102012) | 盾 | 2:Q3,3:Q3 | 天人守城 | 单控（嘲讽） | 10 | 嘲讽、近战射程 |
| 曹真 (102019) | 戟 | 3:Q3,4:Q3 | 虎豹 | 单伤（大） | 10 | 近战射程 |
| 曹彰 (102023) | 马 | 3:Q3 | 突阵 | 单伤 | 10 | 加护甲、近战射程 |
| 李傕 (104010) | 马 | 1:Q3,2:Q3 | 奔袭 | 单伤（冲锋） | 10 | 残血增伤、向前冲锋、近战射程 |
| 石苞 (105024) | 枪 | 4:Q3 | 镇军 | 单伤（眩晕） | 10 | 眩晕、近战射程 |
| 龚都 (108008) | 枪 | 1:Q3 | 合流 | 群伤 | 10 | 近战射程 |

### Q3 备选（暂未加）

袁绍 (100006)、孟获 (101024)、张苞 (101035)、夏侯惇 (102002)、陈泰 (105006)、张梁 (108003)、波才 (108004)、管亥 (108005)、赵弘 (108006)、颜良 (106001)、文丑 (106002)。

## 六、明确不给的清单

### 1. 自身中心技能（Range 不参与索敌）

魏延 (101007)、李严 (101013)、诸葛诞 (102032)、司马伦 (105018)、张绣 (104009)、韩忠 (108007)、陈骞 (105025)。

### 2. 无伤害技能（DamageStrength = 0）

近战 93 名英雄中有 25 名技能为纯增益/防御/召唤/治疗（刘备、孙权、糜竺、崔琰、满宠、于禁、李典、周泰、张辽、王凌、何进、张燕等），不在本次范围。

### 3. Q4/Q5 技能

全部不动，包括陆抗·远略（Q5，依赖远距离）、曹操、董卓、孙策、张角、赵云、张飞、马超、关羽、姜维、关兴、许褚、典韦、吕蒙、邓艾、皇甫嵩、吕布等。

## 七、落地记录

1. [SkillTemplateComponentConfig_s.cs](../../Assets/Resources/Scripts/Configs/SkillTemplateComponentConfig_s.cs)：新增 `config[34]`。
2. [SkillConfig_s.cs](../../Assets/Resources/Scripts/Configs/SkillConfig_s.cs)：28 个技能（22 名 Q1/Q2 + 6 名 Q3）× Lv1~Lv5 共 140 行，`Range` 40→10、`Modules` 追加 `近战射程`；其中文钦、潘璋、淳于琼去掉 `弹道` 组件与 `TargetType:missile`。
3. 未改代码：运行时只读 `SkillConfig.Range`。
4. 未改 `Descript`：技能描述未写射程数值；文钦、潘璋、淳于琼的 `HitEffect` 保持不变。

## 八、验证点

- 编译通过，`SkillTemplateComponentConfig.GetConfig(34)` 可读取。
- 28 个技能 5 个等级行 `Range` 均为 `10`、`Modules` 均含 `近战射程`；无残留 `弹道`/`missile` 标记。
- 韩当、王昶保持 `Range=40`、组件未变。
- 战斗中近战技能在中心距约 20m 内触发，普攻仍需约 17m；远程技能射程不变。
- 弹道移除后的文钦、潘璋、淳于琼走直接伤害结算，伤害与 Buff（减防等）正常生效。

## 九、补充：远程单体技能补弹道（2026-12-26）

代码中只有 `SkillComDamageSingle` 与 `SkillComDamageJumpChain` 读取 `missile` 标记，其余范围/持续场/冲击波/弹射脚本自带表现、不依赖该标记。排查所有 `Range≥20` 的单体/跳跃弹射技能，发现 5 个远程但缺 `missile` 的技能（实际会远程瞬间命中、无飞弹）：

| 英雄 (Id) | 职业 | 剧本品质 | 技能名 | 脚本 | Range | 处理 |
|---|---|---|---|---|---:|---|
| 陈泰 (技能 2020111~2020115) | 马 | 4:Q3 | 扬鞭 | SkillComDamageSingle | 40 | `Modules` 追加 `弹道`，`TargetType` 追加 `missile`，`SummonSpeed=20` |
| 张梁 (108003 技能 2020621~2020625) | 士 | 1:Q3 | 黄天 | SkillComDamageSingle | 40 | 同上 |
| 孟获 (101024 技能 2021406~2021410) | 锤 | 4:Q3 | 蛮勇 | SkillComDamageSingle | 40 | 同上（保留 `missingHp`） |
| 王允 (技能 2021931~2021935) | 相 | 1:Q3 | 连环 | SkillComDamageSingle | 40 | 同上（保留 `morale`） |
| 法正 (技能 2021006~2021010) | 棋 | 2:Q2,3:Q3 | 明断 | SkillComDamageJumpChain | 30 | `TargetType` 追加 `missile`（与钟繇·飞白、管亥·围城一致） |

说明：

- `Missile.ResolveMissilePath` 优先取 `EffectConfig.MissilePath`，缺失回退 `EffPath`。补 `missile` 后排查发现只有孟获（`CartoonToolExplosion`）、王允（`FlashExplosionPurple`）的 HitEffect 本身带 `MissilePath`；陈泰、张梁、法正的原特效无 `MissilePath`，已按方案 1 换成带弹道资源的特效：
  - 陈泰·扬鞭：`SwordHitWhiteCritical` → `SwordSlashMiniWhite`（MissilePath `Missile/Par_RedSwordBeam`，同丁奉·奋威）
  - 张梁·黄天：`SwordHitRedCritical` → `LightningExplosionYellow`（MissilePath `Missile/LightningExplosionYellow`）
  - 法正·明断：`top_down_lightning_dot_blue` → `LightningExplosionBlue`（MissilePath `Missile/LightningExplosionBlue`）
- 复查全表：已无「带 `missile` 但 HitEffect 无 `MissilePath`」的技能。
- 魏延·奇袭（戟 Q2，`TargetType=self,randomAmp`）虽 `Range=40`，但索敌取自身当前目标、不走射程校验，无需 `missile`。
- 新英雄张牛角（锤 Q2，撼山 `SkillComDamageShockWave`，Range 60，已有 `missile`/`弹道`）为近战后加英雄，本次未纳入 `近战射程`，待确认是否同步收口。

## 十、模板伤害调档（补偿 -2 分）

近战射程组件 -2 分后，对当前总分 ≤ 8.5 且非大档的 21 个技能升一档模板（模板分 +2、`DamageStrength` 换新档标准曲线），其余 7 个不调。已改 `SkillConfig_s.cs` 共 24 技能 × 5 行 = 120 行。

| 调档 | 英雄 | 变更 |
|---|---|---|
| 小 → 中（6→8） | 曹洪、郭汜、刘表、王双、蒋钦、夏侯霸、程普、董旻、马腾 | DS 60/90/150/240/360 → 80/120/200/320/480；CD 1.5→2.0 |
| 小 → 中（特例） | 曹叡 | DS 42/63/105/168/252 → 56/84/140/224/336（保持原 0.7 比例）；MP90/CD4 不变 |
| 中 → 大（8→10） | 文钦、马谡、曹彰、廖化、潘璋、淳于琼、朱桓、朱治、乐进 | DS 80/120/200/320/480 → 100/150/250/400/600 |
| 群近中 → 大（8→10） | 龚都、孙皓 | DS 56/84/140/224/336 → 70/105/175/280/420 |
| 已大档补组件 | 曹真、关平、裴元绍 | `Modules` 追加 `MP小节省`（+2 分，`MpCost-=2`）；MP 曹真 70→50、关平 100→80、裴元绍 70→50；CD 保持 2.0 |

不调：曹仁·天人守城（9.0）、石苞·镇军（9.0）、刘辟·劫掠（9.0）、李傕·奔袭（10.0）。调档后 28 个技能总分 8.0~10.5，其中曹真/关平/裴元绍恢复 10.0。

## 十一、补充命中表现组件（纯表现，0 分）

28 个近战射程技能中 17 个原本没有任何 `命中*` 表现组件（`HitEffectPresentation` 不会生效）。已按技能主题与全表复用频次补充 `Modules` 及对应 `TargetType` 标记（每技能 5 行，共 85 行）：

| 英雄·技能 | HitEffect | 新增命中表现 |
|---|---|---|
| 马腾·腾驾 | GasShootFire | 命中分裂 |
| 孙皓·暴敛 | StormExplosionRed | 命中冲击波、命中闪光 |
| 曹叡·压制 | top_down_lightning_dot_blue | 命中闪光 |
| 刘表·乱政 | top_down_ice_dot | 命中旋转 |
| 曹彰·突阵 | ExplosionFireballYellow | 命中双生、命中震动 |
| 廖化·先锋斩 | BulletExplosionSlash | 命中旋转、命中分裂 |
| 夏侯霸·归汉 | BulletExplosionWhite | 命中闪光、命中垂直双生 |
| 乐进·御斩 | LaserImpactSpark | 命中分裂、命中闪光 |
| 王双·崩山 | BulletExplosionRock | 命中震动、命中冲击波 |
| 曹洪·裂盾 | BulletExplosionGreen | 命中分裂、命中震动 |
| 潘璋·偷刃 | CartoonThrowingKnife | 命中双生、命中旋转 |
| 曹真·虎豹 | ShadowExplosionGreen | 命中冲击波、命中垂直双生 |
| 蒋钦·断流 | LightningExplosionRed | 命中闪光 |
| 朱治·锐枪 | top_down_ice_dot | 命中垂直双生 |
| 董旻·护身 | StormExplosion | 命中冲击波 |
| 龚都·合流 | BulletExplosionSlash | 命中冲击波、命中旋转 |
| 裴元绍·伏击 | CartoonToolExplosion | 命中震动、命中闪光 |

校验：28 个近战射程技能均有命中表现组件；全表「命中模块 ↔ TargetType 标记」一一对应无错配。
