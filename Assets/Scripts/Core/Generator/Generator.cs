using System;
using System.Collections.Generic;

namespace XingXian.Core
{
    // ============ 玩家收集与培养的独立精灵实例 + 精灵/装备生成器 ============

    public class SavedSpirit
    {
        public string Uid;
        public int SpeciesId;           // 1~12
        public int EvoStage = 1;        // 1=幼年体, 2=成长体(Lv.5解锁第2技能), 3=完全体(Lv.10解锁第3技能)
        public int Level = 1;           // 1~30
        public bool IsShiny;            // ★异色闪光个体（全属性+12% 且独特异色外观）
        public NatureType Nature;       // 个体性格
        public int SelectedSkillIndex;  // 本场携带的专属技能索引（每场战前可随时切换）

        // ===== 差异化养成：个体天赋 / 加点 / 亲密度 =====
        public int[] Talent = new int[StatSystem.Count];  // 0~31，捕捉时随机，决定“极品”
        public int[] Train = new int[StatSystem.Count];   // 玩家加点，每项上限20
        public int FreePoints;                             // 升级获得的未分配点数
        public int AffinityXp;                             // 亲密度经验（只能靠陪伴获得，不可购买）

        // 每只精灵可穿戴最多 2 件装备（战败时随精灵一并永久失去！）
        public List<EquipInstance> Equips = new List<EquipInstance>();

        // 战前 6×4 棋盘布阵信息（我方部署在左半棋盘 GridX: 0..2, GridY: 0..3）
        public bool Deployed = true;
        public int GridX;               // 0..2
        public int GridY;               // 0..3

        // 远征途中状态与生涯战绩（若战败牺牲，战绩将铭刻在遗留的【英灵纹章】上）
        public float HpPct = 1f;
        public int TotalKills;
        public int BattlesWon;

        public SpeciesTemplate Species => GameDB.GetSpecies(SpeciesId);
        public string DisplayName => (!Species.IsMonster && IsShiny ? "★" : "") + Species.GetName(EvoStage);

        public SignatureSkill ActiveSkill
        {
            get
            {
                int idx = Math.Clamp(SelectedSkillIndex, 0, Species.Skills.Length - 1);
                if (Species.Skills[idx].UnlockStage > EvoStage)
                    idx = 0;
                return Species.Skills[idx];
            }
        }

        // 升级与进化消耗计算
        public int UpgradeStardustCost => 20 + Level * 12;
        public bool CanEvolve => EvoStage < Species.MaxStage && Level >= NextEvoLevelReq;
        public int EvolveCoreCost => EvoStage == 1 ? 2 : 4;
        public int NextEvoLevelReq => EvoStage >= Species.MaxStage ? 99 : (EvoStage == 1 ? 5 : 10);
        public int AffinityLevel => AffinitySystem.LevelOf(AffinityXp);
        public int TalentStars => StatSystem.TalentStars(Talent);

        // 六维统一计算：种族 × 阶段 × 等级 × 天赋 × 加点 × 亲密度 × 装备(基础+词缀)
        public float CalcStat(StatId st)
        {
            var sp = Species;
            float stageMul = sp.IsMonster
                ? (Level >= 10 ? 1.85f : (Level >= 5 ? 1.40f : 1.0f))
                : (1f + (EvoStage - 1) * (sp.MaxStage == 2 ? 0.75f : 0.55f));
            float lvMul = 1f + (Level - 1) * 0.10f;
            float race = StatBlock.ForBody(sp.Body)[st];
            float shiny = (!sp.IsMonster && IsShiny) ? 1.06f : 1f;
            float aff = AffinitySystem.StatMul(AffinityLevel);
            float equip = 1f;
            foreach (var eq in Equips) equip += eq.AffixPct(st);
            return race * stageMul * lvMul * shiny * aff * equip
                   * StatSystem.TalentMul(Talent[(int)st]) * StatSystem.TrainMul(Train[(int)st]);
        }

        public bool SpendPoint(StatId st)
        {
            if (FreePoints <= 0 || Train[(int)st] >= StatSystem.TrainCapPerStat) return false;
            Train[(int)st]++; FreePoints--; return true;
        }

        public void ResetPoints()
        {
            for (int i = 0; i < Train.Length; i++) { FreePoints += Train[i]; Train[i] = 0; }
        }

        // 综合面板属性计算（基础 × 等级成长 × 进化阶蜕变 × 闪光 × 性格 × 穿戴装备）
        public float CalcMaxHp()
        {
            var sp = Species;
            float natureMul = Nature == NatureType.Calm ? 1.18f : (Nature == NatureType.Hasty ? 0.92f : (Nature == NatureType.Miracle ? 1.12f : 1f));
            float equipPct = 0f;
            foreach (var eq in Equips) equipPct += eq.Template.HpPct;
            return sp.BaseHp * CalcStat(StatId.Hp) * natureMul * (1f + equipPct);
        }

        public float CalcAtk()
        {
            var sp = Species;
            float natureMul = Nature == NatureType.Brave ? 1.15f : (Nature == NatureType.Miracle ? 1.12f : 1f);
            float equipPct = 0f;
            foreach (var eq in Equips) equipPct += eq.Template.AtkPct;
            return sp.BaseAtk * CalcStat(StatId.Atk) * natureMul * (1f + equipPct);
        }

        public float CalcAtkSpeed()
        {
            float equipPct = 0f;
            foreach (var eq in Equips) equipPct += eq.Template.SpdPct;
            return Species.AtkSpeed * (0.85f + 0.15f * CalcStat(StatId.Spd)) * (1f + equipPct);
        }

        public SavedSpirit Clone()
        {
            var c = (SavedSpirit)MemberwiseClone();
            c.Talent = (int[])Talent.Clone();
            c.Train = (int[])Train.Clone();
            c.Equips = new List<EquipInstance>();
            foreach (var e in Equips) c.Equips.Add(e.Clone());
            return c;
        }
    }

    public static class SpiritFactory
    {
        public static SavedSpirit CreateSpirit(Random rng, int speciesId, int level = 1, int evoStage = 1, bool forceShiny = false)
        {
            var natures = (NatureType[])Enum.GetValues(typeof(NatureType));
            // 天选性格稀有概率 10%
            NatureType nat = rng.NextDouble() < 0.10
                ? NatureType.Miracle
                : natures[rng.Next(natures.Length - 1)];

            bool shiny = forceShiny || rng.NextDouble() < 0.12;

            var created = new SavedSpirit
            {
                Uid = "SP_" + Guid.NewGuid().ToString("N").Substring(0, 12),
                SpeciesId = speciesId,
                Level = level,
                EvoStage = evoStage,
                IsShiny = shiny,
                Nature = nat,
                SelectedSkillIndex = Math.Clamp(evoStage - 1, 0, 2),
                HpPct = 1f,
                Talent = StatSystem.RollTalent(rng, shiny),
                FreePoints = Math.Max(0, (level - 1) * 2),
            };
            return created;
        }

        // 生成关卡反派魔物 / 帝国机甲 / 星域首领 Boss（不可捕捉、无闪光词条）
        public static SavedSpirit CreateMonster(Random rng, int monsterSpeciesId, int level = 1, bool isBoss = false)
        {
            var natures = new[] { NatureType.Brave, NatureType.Adamant, NatureType.Calm, NatureType.Fierce };
            var tal = new int[StatSystem.Count];
            int minT = isBoss ? 14 : 6;
            int maxT = isBoss ? 25 : 18;
            for (int i = 0; i < StatSystem.Count; i++) tal[i] = rng.Next(minT, maxT + 1);

            return new SavedSpirit
            {
                Uid = "MON_" + Guid.NewGuid().ToString("N").Substring(0, 12),
                SpeciesId = monsterSpeciesId,
                Level = Math.Max(1, level),
                EvoStage = 1,
                IsShiny = false,
                Nature = natures[rng.Next(natures.Length)],
                SelectedSkillIndex = 0,
                HpPct = 1f,
                Talent = tal,
                FreePoints = 0,
            };
        }

        // 付费/活动直购精灵：直接以最终形态入库，天赋有保底但不高于正常上限
        public static SavedSpirit CreateFinalForm(Random rng, int speciesId)
        {
            var sp = GameDB.GetSpecies(speciesId);
            var s = CreateSpirit(rng, speciesId, level: 10, evoStage: sp.MaxStage);
            for (int i = 0; i < s.Talent.Length; i++) s.Talent[i] = Math.Max(s.Talent[i], 16);
            return s;
        }

        public static EquipInstance CreateEquip(Random rng, EquipTemplate tpl)
        {
            var inst = new EquipInstance
            {
                Uid = "EQ_" + Guid.NewGuid().ToString("N").Substring(0, 12),
                Template = tpl,
            };
            int n = tpl.Rarity == EquipRarity.Legend ? 3 : (tpl.Rarity == EquipRarity.Rare ? 2 : 1);
            for (int i = 0; i < n; i++) inst.Affixes.Add(StatSystem.RollAffix(rng, tpl.Rarity != EquipRarity.Common));
            return inst;
        }

        public static EquipInstance RollRandomEquip(Random rng, bool highTier = false)
        {
            var pool = new List<EquipTemplate>();
            foreach (var e in GameDB.AllEquips)
            {
                if (highTier && e.Rarity == EquipRarity.Common) continue;
                pool.Add(e);
            }
            if (pool.Count == 0) pool.AddRange(GameDB.AllEquips);
            return CreateEquip(rng, pool[rng.Next(pool.Count)]);
        }

        // 战败阵亡精灵化作专属传家宝【英灵纹章】：让牺牲有悲壮纪念与东山再起的价值！
        public static EquipInstance CreateLegacyEmblem(SavedSpirit fallen)
        {
            float bonus = 0.12f + fallen.Level * 0.015f + (fallen.EvoStage - 1) * 0.06f;
            var tpl = new EquipTemplate
            {
                Id = "legacy_" + fallen.Uid,
                Name = $"英灵纹章·{fallen.DisplayName}",
                Slot = EquipSlot.Emblem,
                Rarity = EquipRarity.Legend,
                Desc = $"铭刻着阵亡伙伴[{fallen.DisplayName} Lv.{fallen.Level}]的遗志：攻/血+{(int)(bonus * 100)}%，开战+35怒气",
                AtkPct = bonus,
                HpPct = bonus,
                StartRage = 35f,
                SpecialEffect = "legacy",
                PriceGold = 60,
            };
            return new EquipInstance
            {
                Uid = "LEG_" + Guid.NewGuid().ToString("N").Substring(0, 12),
                Template = tpl,
                IsLegacy = true,
                FallenOwner = fallen.DisplayName,
            };
        }
    }
}
