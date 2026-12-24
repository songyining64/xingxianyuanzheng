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
        public string MapKey = "map_forest";     // 实景手绘战场地图（map_forest / map_ice / map_volcano / map_void）
        public string FactionName = "荒星裂殖虫群"; // 本关驻守反派势力名称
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

        struct BiomePreset
        {
            public string ZoneName;
            public string MapKey;
            public string FactionName;
            public int[] Minions;
            public int BossId;
        }

        static readonly BiomePreset[] Biomes =
        {
            new BiomePreset { ZoneName = "翡翠古遗迹", MapKey = "map_forest",  FactionName = "荒星裂殖虫群", Minions = new[] { 204, 205, 201 }, BossId = 206 },
            new BiomePreset { ZoneName = "极光霜月渊", MapKey = "map_ice",     FactionName = "星渊暗蚀军团", Minions = new[] { 208, 207, 202 }, BossId = 203 },
            new BiomePreset { ZoneName = "炽炎熔岩谷", MapKey = "map_volcano", FactionName = "熔岩裂殖兽潮", Minions = new[] { 205, 204, 208 }, BossId = 209 },
            new BiomePreset { ZoneName = "暗夜星墟坛", MapKey = "map_void",    FactionName = "暗星机械帝国", Minions = new[] { 201, 202, 207 }, BossId = 203 },
        };

        public StageConfig ComposeStage(int stageIndex, int difficultyTier, List<SavedSpirit> fallenPool)
        {
            bool isBossStage = stageIndex >= 5;
            var biome = Biomes[rng.Next(Biomes.Length)];
            var cfg = new StageConfig
            {
                StageIndex = stageIndex,
                TierDifficulty = Math.Max(1, difficultyTier),
                MapKey = biome.MapKey,
                FactionName = biome.FactionName,
            };

            string squad = isBossStage ? $"{biome.FactionName}·统帅禁卫" : biome.FactionName;
            cfg.StageTitle = $"第 {stageIndex}/5 关 · {biome.ZoneName}【{squad}】";

            // 1. 随机组合 6×4 战术地形棋盘（左 0..2 我方布阵区保证有丰富战术地形格！）
            RollTerrainGrid(cfg.Grid);

            // 2. 每局战斗必随机触发 1 个战场奇遇！
            cfg.Encounter = RollEncounter(stageIndex, fallenPool);
            if (cfg.Encounter == EncounterType.MeteorTreasure)
            {
                // 玩家棋盘也刷一个秘宝格互动
                cfg.Grid[rng.Next(1, 3), rng.Next(0, 4)] = TerrainType.RelicChest;
            }

            // 3. 随机组合反派魔物军团 + 奇遇野生可捕捉精灵（右半区 GridX: 3..5, GridY: 0..3）
            ComposeEnemies(cfg, biome, isBossStage, fallenPool);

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

        void ComposeEnemies(StageConfig cfg, BiomePreset biome, bool isBoss, List<SavedSpirit> fallenPool)
        {
            var occupied = new HashSet<int>();
            int baseLv = (cfg.TierDifficulty - 1) * 5 + cfg.StageIndex * 2 - 1;
            baseLv = Math.Max(1, baseLv);

            int enemyCount = isBoss ? 2 : (cfg.StageIndex <= 2 ? 2 + rng.Next(2) : 3 + rng.Next(2));
            enemyCount = Math.Min(4, enemyCount);

            if (isBoss)
            {
                // 镇守星域的反派巨型首领 Boss（棱晶歼灭主脑 / 蚀星母巢主宰 / 裂渊棘甲魔龙）
                var boss = SpiritFactory.CreateMonster(rng, biome.BossId, baseLv + 3, isBoss: true);
                PlaceEnemy(cfg, occupied, boss, preferredX: 4, isBoss: true, capturable: false);
            }

            int[] allMinionPool = { 201, 202, 204, 205, 207, 208 };
            for (int i = 0; i < enemyCount; i++)
            {
                int monId = (rng.NextDouble() < 0.75)
                    ? biome.Minions[rng.Next(biome.Minions.Length)]
                    : allMinionPool[rng.Next(allMinionPool.Length)];
                int lv = Math.Max(1, baseLv + rng.Next(-1, 2));
                var enemy = SpiritFactory.CreateMonster(rng, monId, lv, isBoss: false);
                PlaceEnemy(cfg, occupied, enemy, preferredX: enemy.Species.Range > 80 ? 5 : 3, isBoss: false, capturable: false);
            }

            // 奇遇附加特殊战场单位：可捕捉的稀有野生精灵 / 失落旧宠！（与反派怪物形成鲜明区分！）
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
