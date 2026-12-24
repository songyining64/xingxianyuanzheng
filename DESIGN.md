# 星弦远征 · 系统化模块设计（v2）

## 模块总览（每个模块独立、数据驱动）

| 模块 | 代码位置 | 职责 | 赛季扩充方式 |
|---|---|---|---|
| 属性 | `Core/Systems/StatSystem.cs` | 六维属性（生命/攻击/防御/速度/暴击/专注）、天赋0~31、加点每项≤20 | 新增属性或调整系数 |
| 亲密度 | `Core/Systems/AffinitySystem.cs` | 0~5级，只能陪伴获得，不可购买，满级约+8%全属性，另有非数值奖励 | 追加等级奖励、互动方式 |
| 精灵 | `Core/Data/Templates.cs` | 种族、进化阶数可变（2阶或3阶）、3个专属技能、获取方式 | 内容包新增 `SpeciesTemplate` |
| 养成 | `Core/Generator/RunState.cs` | 升级得点数、进化、洗点、互动、招募 | 新增养成消耗项 |
| 装备 | `Core/Data/Templates.cs` | 武装/纹章双槽，每件随机词缀，限定装备带 `FxTag` 联动特效标签 | 内容包新增 `EquipTemplate` |
| 战斗 | `Core/Battle/BattleSimulator.cs` | 6×4地形棋盘、怒气大招、实时捕捉、战败遗失 | 新增技能id与奇遇 |
| 关卡 | `Core/Generator/EnemyComposer.cs` | 无大地图，随机地形×敌方编组×必出奇遇 | 新增地形/奇遇/敌方池 |
| 剧情 | `Core/Systems/StorySystem.cs` | 章节有前置、通关、精灵亲密度等解锁条件 | 内容包追加 `StoryChapter` |
| 内容包 | `Core/Systems/ContentRegistry.cs` | 统一注册精灵/装备/章节 | 每季一个 `ContentPack` |

## 差异化养成：同种精灵为什么不一样
天赋（捕捉时随机，异色保底）× 加点（玩家分配）× 性格 × 亲密度 × 装备随机词缀。

## 商业化边界（已在测试中验证）
- 付费精灵 = **直接以终阶形态入库**，跳过养成时间；天赋仅有保底，不额外加数值。
- 实测付费终阶与同级养成终阶攻击比 0.96。
- 亲密度不可购买；限定武器靠活动/剧情获取，主要差异在联动特效，不做数值碾压。

## 每季更新清单
1. 新建 `SeasonNPack.Build()`，填入精灵、装备、章节。
2. 启动时 `ContentRegistry.Register(...)`。
3. 美术放入 `Resources/Art/Spirits/`，限定武器特效按 `FxTag` 在表现层挂载。
4. 跑 `Test/` 下的系统测试确认不破坏平衡。

## 已落地的完整闭环（v2 全量完成）
- **Unity 表现层 UI 已全部重写**（`Game/UIController.cs`）：主标题存档概览、星港养成基地（三大子页签：3选1技能与双槽装备 / 六维天赋与自由加点洗点 / 亲密度喂食梳理互动与传记）、剧情章节阅读器、赛季扩充与终阶精灵直领中心、全精灵图鉴、6×4 地形棋盘战前摆阵与临场切招、实时抓宠与紧急撤退战斗 HUD。
- **战斗引擎与实时视图已全部补全**（`Core/Battle/BattleSimulator.cs`, `Game/BattleView.cs`）：已完整接入防御减伤曲线、专注（回怒与大招威力）、暴击修正、亲密度 3 级“默契先手”与 4 级“不愿倒下”锁 1 血、限定联动武器 `FxTag`（如【霜月见证者】月白星芒环绕/拖尾与击杀霜月回怒领域）及实时抛物线胶囊捕捉演出。
- **本地磁盘原子存档已落地**（`Core/Systems/SaveSystem.cs`, `Game/SaveStorage.cs`）：`JsonUtility` 兼容 DTO + `.tmp` 临时文件写入 + `.bak` 备份回退，支持内容包下架容错读取不坏档。
