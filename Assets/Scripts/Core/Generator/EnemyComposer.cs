using System;
using System.Collections.Generic;

namespace XingXian.Core
{
    // ============ 无大地图 · 纯随机组合关卡生成器（随机 6×4 地形棋盘 × 随机敌方小队 × 随机必触发战场奇遇） ============

    public class EnemySpawn
    {
        public SavedSpirit Spirit;
        public int GridX;          // 敌方部署在右半棋盘 GridX: 3..5, GridY: 0..3
        public int GridY;
        public bool IsBoss;
        public bool IsCapturable;  // 🐾 奇遇乱入野生精灵 / 👻 待救赎旧宠：可在战斗中丢胶囊捕捉！
        public bool IsRedemption;  // 是否为曾战败失落的旧宠重逢
        public bool IsCrystalBox;  // 💎 星陨秘宝晶柱
    }

    public class StageConfig
    {
        public int StageIndex;     // 1 ~ 5（一次远征共 5 关随机组合，第 5 关为星域领主 Boss）
        public int TierDifficulty; // 远征难度阶数（1=初探荒星, 2=精英裂隙, 3=神话深渊）
        public string StageTitle;
        public TerrainType[,] Grid = new TerrainType[6, 4]; // 6列×4行 战术地形棋盘
        public EncounterType Encounter;
        public List<EnemySpawn> Enemies = new List<EnemySpawn>();

        // 本关探索基础产出（胜利后存入远征战利品袋）
        public int RewardStardust;
        public int RewardGold;
        public int RewardEvoCores;
    }

    public class StageComposer
    {
        readonly Random rng;
        public StageComposer(int seed) => rng = new Random(seed);

        static readonly string[] ZoneThemes =
        {
            "炽炎熔谷", "极光冰渊", "风暴浮岛", "翡翠龙巢", "圣辉遗迹", "暗夜星墟"
        };

        static readonly string[] SquadThemes =
        {
            "狂爪突袭群", "棱晶重装阵", "苍穹轰炸队", "暗影猎杀团", "古龙咆哮卫", "王庭裁决军"
        };

        public StageConfig ComposeStage(int stageIndex, int difficultyTier, List<SavedSpirit> fallenPool)
        {
            bool isBossStage = stageIndex >= 5;
            var cfg = new StageConfig
            {
                StageIndex = stageIndex,
                TierDifficulty = Math.Max(1, difficultyTier),
            };

            string zone = ZoneThemes[rng.Next(ZoneThemes.Length)];
            string squad = isBossStage ? "星域霸主禁卫" : SquadThemes[rng.Next(SquadThemes.Length)];
            cfg.StageTitle = $"第 {stageIndex}/5 关 · {zone}【{squad}】";

            // 1. 随机组合 6×4 战术地形棋盘（左 0..2 我方布阵区保证有丰富战术地形格！）
            RollTerrainGrid(cfg.Grid);

            // 2. 每局战斗必随机触发 1 个战场奇遇！
            cfg.Encounter = RollEncounter(stageIndex, fallenPool);
            if (cfg.Encounter == EncounterType.MeteorTreasure)
            {
                // 玩家棋盘也刷一个秘宝格互动
                cfg.Grid[rng.Next(1, 3), rng.Next(0, 4)] = TerrainType.RelicChest;
            }

            // 3. 随机组合敌方阵容与站位（右半区 GridX: 3..5, GridY: 0..3）
            ComposeEnemies(cfg, isBossStage, fallenPool);

            // 4. 探索培养资源奖励计算
            int mult = cfg.TierDifficulty;
            cfg.RewardStardust = (28 + stageIndex * 14) * mult;
            cfg.RewardGold = (18 + stageIndex * 9) * mult;
            cfg.RewardEvoCores = (isBossStage ? 2 : (stageIndex >= 3 && rng.NextDouble() < 0.6 ? 1 : 0));

            if (cfg.Encounter == EncounterType.EvolutionAltar)
            {
                cfg.RewardStardust *= 2;
                cfg.RewardEvoCores += 2;
            }
            else if (cfg.Encounter == EncounterType.BloodMoon)
            {
                cfg.RewardGold = (int)(cfg.RewardGold * 1.5f);
            }
            else if (cfg.Encounter == EncounterType.RageStorm)
            {
                cfg.RewardStardust = (int)(cfg.RewardStardust * 1.35f);
            }

            return cfg;
        }

        void RollTerrainGrid(TerrainType[,] grid)
        {
            var specials = new[]
            {
                TerrainType.EnergySpring,
                TerrainType.Bastion,
                TerrainType.MistBrush,
                TerrainType.Magma,
                TerrainType.RelicChest
            };

            // 我方左半 3×4 随机放置 3~4 个战术特殊地形格，让战前摆棋充满策略抉择！
            int playerSpecialCount = 3 + rng.Next(2);
            var usedLeft = new HashSet<int>();
            for (int i = 0; i < playerSpecialCount; i++)
            {
                int gx = rng.Next(0, 3), gy = rng.Next(0, 4);
                if (!usedLeft.Add(gx * 10 + gy)) continue;
                TerrainType pick = i == 0 ? TerrainType.EnergySpring : (i == 1 ? TerrainType.Bastion : specials[rng.Next(specials.Length)]);
                grid[gx, gy] = pick;
            }

            // 敌方右半 3×4 随机放置 2~3 个地形格
            int enemySpecialCount = 2 + rng.Next(2);
            for (int i = 0; i < enemySpecialCount; i++)
            {
                int gx = rng.Next(3, 6), gy = rng.Next(0, 4);
                grid[gx, gy] = specials[rng.Next(4)];
            }
        }

        EncounterType RollEncounter(int stageIndex, List<SavedSpirit> fallenPool)
        {
            // 若玩家有曾经战败失去的旧宠，有较高概率刷出【深渊重逢】让玩家救赎爱宠！
            if (fallenPool != null && fallenPool.Count > 0 && rng.NextDouble() < 0.28)
                return EncounterType.FallenSpiritReunion;

            // 前中期高频出现【稀有野生幼灵乱入】，满足抓宠收集欲望！
            if (rng.NextDouble() < 0.30)
                return EncounterType.WildRookieIntrusion;

            var all = (EncounterType[])Enum.GetValues(typeof(EncounterType));
            return all[rng.Next(all.Length)];
        }

        void ComposeEnemies(StageConfig cfg, bool isBoss, List<SavedSpirit> fallenPool)
        {
            var occupied = new HashSet<int>();
            int baseLv = (cfg.TierDifficulty - 1) * 5 + cfg.StageIndex * 2 - 1;
            baseLv = Math.Max(1, baseLv);

            int enemyCount = isBoss ? 3 : (cfg.StageIndex <= 2 ? 2 + rng.Next(2) : 3 + rng.Next(2));
            enemyCount = Math.Min(5, enemyCount);

            if (isBoss)
            {
                // 镇守神兽 Boss（3阶完全体！）
                int bossSp = 1 + rng.Next(GameDB.AllSpecies.Length);
                var boss = SpiritFactory.CreateSpirit(rng, bossSp, baseLv + 3, evoStage: 3);
                boss.SelectedSkillIndex = 2; // 携带3阶终极必杀！
                PlaceEnemy(cfg, occupied, boss, preferredX: 4, isBoss: true, capturable: false);
            }

            for (int i = 0; i < enemyCount; i++)
            {
                int spId = 1 + rng.Next(6); // 常规氏族
                if (cfg.TierDifficulty >= 2 || cfg.StageIndex >= 3)
                    spId = 1 + rng.Next(GameDB.AllSpecies.Length);
                int lv = Math.Max(1, baseLv + rng.Next(-1, 2));
                int evo = lv >= 10 ? 3 : (lv >= 5 ? 2 : 1);
                var enemy = SpiritFactory.CreateSpirit(rng, spId, lv, evo);
                enemy.SelectedSkillIndex = rng.Next(evo); // 随机携带已解锁的3选1技能之一
                PlaceEnemy(cfg, occupied, enemy, preferredX: enemy.Species.Range > 80 ? 5 : 3, isBoss: false, capturable: false);
            }

            // 奇遇附加特殊战场单位！
            if (cfg.Encounter == EncounterType.WildRookieIntrusion)
            {
                // 优先刷出稀有异种幼灵(7..12)或常规幼灵(1..6)供玩家丢胶囊捕捉！
                int wildId = rng.NextDouble() < 0.60 ? (7 + rng.Next(6)) : (1 + rng.Next(6));
                var wild = SpiritFactory.CreateSpirit(rng, wildId, Math.Max(1, baseLv), evoStage: 1, forceShiny: rng.NextDouble() < 0.25);
                PlaceEnemy(cfg, occupied, wild, preferredX: 4, isBoss: false, capturable: true);
            }
            else if (cfg.Encounter == EncounterType.FallenSpiritReunion)
            {
                if (fallenPool != null && fallenPool.Count > 0)
                {
                    var lost = fallenPool[0].Clone();
                    lost.HpPct = 1f;
                    var sp = PlaceEnemy(cfg, occupied, lost, preferredX: 4, isBoss: true, capturable: true);
                    if (sp != null) sp.IsRedemption = true;
                }
                else
                {
                    // 无阵亡旧宠时：刷出一只必定★异色闪光的稀有异种供捕捉！
                    int shinyId = 7 + rng.Next(6);
                    var shinyWild = SpiritFactory.CreateSpirit(rng, shinyId, Math.Max(2, baseLv + 1), evoStage: baseLv >= 5 ? 2 : 1, forceShiny: true);
                    PlaceEnemy(cfg, occupied, shinyWild, preferredX: 4, isBoss: false, capturable: true);
                }
            }
        }

        EnemySpawn PlaceEnemy(StageConfig cfg, HashSet<int> occupied, SavedSpirit sp, int preferredX, bool isBoss, bool capturable)
        {
            for (int attempt = 0; attempt < 24; attempt++)
            {
                int gx = attempt < 6 ? preferredX : rng.Next(3, 6);
                int gy = rng.Next(0, 4);
                if (occupied.Add(gx * 10 + gy))
                {
                    sp.GridX = gx; sp.GridY = gy;
                    var es = new EnemySpawn
                    {
                        Spirit = sp, GridX = gx, GridY = gy,
                        IsBoss = isBoss, IsCapturable = capturable
                    };
                    cfg.Enemies.Add(es);
                    return es;
                }
            }
            return null;
        }
    }
}
