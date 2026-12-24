# 星弦远征 (XingXian Expedition)

Unity 2022.3.62f2 LTS · 模块化精灵养成 × 6×4 地形战术自走棋 × 随机关卡奇遇搜打撤

## 快速运行

1. 打开 **Unity Hub** → 打开本项目 `XingXianStorm`
2. 打开 `Assets/Scenes/Main.unity`（或任意空场景），点击 **▶ Play** 即可游玩（全代码自适应 UI + 自动本地磁盘存档）

## 核心系统与模块架构

详见 [DESIGN.md](./DESIGN.md)：

- **精灵与差异化养成系统** (`Core/Systems/StatSystem.cs`, `Core/Generator/Generator.cs`)
  - 六维属性：**生命 / 攻击 / 防御 / 速度 / 暴击 / 专注**
  - 先天个体天赋（`0~31`，异色精灵高保底）+ 升级自由训练加点（单项上限 `20`，支持免费洗点）+ 性格词条
  - **可变进化阶数**：支持 2 阶或 3 阶进化蜕变，解锁精灵独特的 **3 个专属技能（每场战斗前自由切换携带其中 1 个）**
- **亲密度陪伴系统** (`Core/Systems/AffinitySystem.cs`)
  - `0~5` 级（初识 → 生死之交），仅可通过喂食、梳理、并肩作战与阅读剧情获得（不可购买，每日互动 3 次封顶）
  - 提供最高 `+8%` 全属性加成，Lv.3 解锁开战默契回怒，Lv.4 解锁每场 1 次濒死锁 1 血“不愿倒下”
- **双槽装备与限定联动特效** (`Core/Data/Templates.cs`, `Game/BattleView.cs`)
  - 武装 + 纹章双槽，每件装备生成独立随机词缀
  - 限定联动武器带 `FxTag`（如《霜月之约》限定武器【霜月见证者】拥有战场月白星芒环绕/弹道拖尾与击杀霜月回怒领域）
- **6×4 地形战术自走棋 × 8 大随机战场奇遇 × 搜打撤生死赌注** (`Core/Battle/BattleSimulator.cs`, `Core/Generator/EnemyComposer.cs`)
  - 无跑图大地图：5 关由随机 6×4 战术地形格（星泉/熔岩/圣台/迷林/秘宝）× 敌方编组 × 每局必触发随机奇遇组合而成
  - 战中支持**实时投掷捕捉胶囊**收服乱入异色幼灵或救赎旧宠（含 3.8 秒濒死眩晕保护防误秒），危急时可**紧急撤退保命**
  - **战败永久遗失**：团灭将永久失去带入的精灵与装备，阵亡伙伴将凝结为橙色传家宝【英灵纹章】并进入深渊重逢可救赎池
- **赛季内容包与长线剧情** (`Core/Systems/ContentRegistry.cs`, `Core/Systems/StorySystem.cs`)
  - 热插拔 `ContentPack`：内置基础包「星弦序章」与第 1 赛季「霜月之约」（含直购终阶 2 阶精灵【霜月神狐】、活动精灵【拂晓灵】、限定联动武器与个人小传章节）
- **本地原子存档** (`Core/Systems/SaveSystem.cs`, `Game/SaveStorage.cs`)
  - `.tmp` 临时文件写入 + `.bak` 备份回退，自动保存所有养成、词缀、英灵纹章与剧情进度，内容包下架时自动容错跳过不坏档

## 自动化无头系统测试（无需启动 Unity）

```bash
cd Test && ~/.dotnet/dotnet run -c Release
```
