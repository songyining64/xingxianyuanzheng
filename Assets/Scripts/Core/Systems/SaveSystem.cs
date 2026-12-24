using System;
using System.Collections.Generic;

namespace XingXian.Core
{
    // ============ 存档模型：全部为公开字段 + List，可被 JsonUtility 与 System.Text.Json 同时序列化 ============

    [Serializable] public class AffixDto { public int Stat; public float Pct; }

    [Serializable]
    public class EquipDto
    {
        public string Uid;
        public string TemplateId;
        public bool IsLegacy;
        public string FallenOwner;
        public List<AffixDto> Affixes = new List<AffixDto>();
        // 英灵纹章的模板由阵亡精灵动态生成，需单独保存
        public string LegacyName, LegacyDesc;
        public float LegacyBonus, LegacyRage;
    }

    [Serializable]
    public class SpiritDto
    {
        public string Uid;
        public int SpeciesId, EvoStage, Level, Nature, SelectedSkillIndex;
        public bool IsShiny;
        public List<int> Talent = new List<int>();
        public List<int> Train = new List<int>();
        public int FreePoints, AffinityXp, TotalKills, BattlesWon;
        public float HpPct = 1f;
        public List<EquipDto> Equips = new List<EquipDto>();
    }

    [Serializable]
    public class SaveData
    {
        public int Version = 1;
        public int Stardust, EvoCores, Gold, Capsules, HighestTierCleared, TotalExpeditions;
        public List<SpiritDto> Roster = new List<SpiritDto>();
        public List<SpiritDto> Fallen = new List<SpiritDto>();
        public List<EquipDto> Armory = new List<EquipDto>();
        public List<int> Dex = new List<int>();
        public List<string> Chapters = new List<string>();
        public List<string> Packs = new List<string>();
        public string InteractDay = "";
        public List<string> InteractUids = new List<string>();
        public List<int> InteractCounts = new List<int>();
        public string Notice = "";
    }

    public static class SaveSystem
    {
        public static SaveData ToData(ProfileState p)
        {
            var d = new SaveData
            {
                Stardust = p.Stardust, EvoCores = p.EvoCores, Gold = p.Gold, Capsules = p.Capsules,
                HighestTierCleared = p.HighestTierCleared, TotalExpeditions = p.TotalExpeditions,
                InteractDay = p.InteractDay, Notice = p.LastNotice ?? "",
            };
            foreach (var s in p.Roster) d.Roster.Add(ToDto(s));
            foreach (var s in p.FallenMemorial) d.Fallen.Add(ToDto(s));
            foreach (var e in p.Armory) d.Armory.Add(ToDto(e));
            d.Dex.AddRange(p.UnlockedDex);
            d.Chapters.AddRange(p.CompletedChapters);
            d.Packs.AddRange(p.OwnedPacks);
            foreach (var kv in p.InteractToday) { d.InteractUids.Add(kv.Key); d.InteractCounts.Add(kv.Value); }
            return d;
        }

        // 存档中引用了已不存在的内容（如下架的赛季包）时跳过并记录，避免整档损坏
        public static ProfileState FromData(SaveData d, int seed, List<string> warnings = null)
        {
            var p = new ProfileState(seed, initStarter: false)
            {
                Stardust = d.Stardust, EvoCores = d.EvoCores, Gold = d.Gold, Capsules = d.Capsules,
                HighestTierCleared = d.HighestTierCleared, TotalExpeditions = d.TotalExpeditions,
                InteractDay = d.InteractDay ?? "", LastNotice = d.Notice ?? "",
            };
            foreach (var s in d.Roster) { var x = FromDto(s, warnings); if (x != null) p.Roster.Add(x); }
            foreach (var s in d.Fallen) { var x = FromDto(s, warnings); if (x != null) p.FallenMemorial.Add(x); }
            foreach (var e in d.Armory) { var x = FromDto(e, warnings); if (x != null) p.Armory.Add(x); }
            foreach (var id in d.Dex) p.UnlockedDex.Add(id);
            foreach (var c in d.Chapters) p.CompletedChapters.Add(c);
            p.OwnedPacks.Clear();
            foreach (var k in d.Packs) p.OwnedPacks.Add(k);
            p.OwnedPacks.Add("base");
            for (int i = 0; i < d.InteractUids.Count && i < d.InteractCounts.Count; i++)
                p.InteractToday[d.InteractUids[i]] = d.InteractCounts[i];
            return p;
        }

        static SpiritDto ToDto(SavedSpirit s)
        {
            var d = new SpiritDto
            {
                Uid = s.Uid, SpeciesId = s.SpeciesId, EvoStage = s.EvoStage, Level = s.Level, Nature = (int)s.Nature,
                SelectedSkillIndex = s.SelectedSkillIndex, IsShiny = s.IsShiny, FreePoints = s.FreePoints,
                AffinityXp = s.AffinityXp, TotalKills = s.TotalKills, BattlesWon = s.BattlesWon, HpPct = s.HpPct,
            };
            d.Talent.AddRange(s.Talent);
            d.Train.AddRange(s.Train);
            foreach (var e in s.Equips) d.Equips.Add(ToDto(e));
            return d;
        }

        static SavedSpirit FromDto(SpiritDto d, List<string> warn)
        {
            if (ContentRegistry.FindSpecies(d.SpeciesId) == null && !Array.Exists(GameDB.AllSpecies, x => x.SpeciesId == d.SpeciesId))
            {
                warn?.Add($"精灵 {d.Uid} 所属内容缺失(种类{d.SpeciesId})，已跳过");
                return null;
            }
            var sp = GameDB.GetSpecies(d.SpeciesId);
            var s = new SavedSpirit
            {
                Uid = d.Uid, SpeciesId = d.SpeciesId, EvoStage = Math.Clamp(d.EvoStage, 1, sp.MaxStage),
                Level = Math.Clamp(d.Level, 1, 30), Nature = (NatureType)d.Nature,
                SelectedSkillIndex = d.SelectedSkillIndex, IsShiny = d.IsShiny, FreePoints = d.FreePoints,
                AffinityXp = d.AffinityXp, TotalKills = d.TotalKills, BattlesWon = d.BattlesWon, HpPct = d.HpPct,
            };
            for (int i = 0; i < StatSystem.Count; i++)
            {
                s.Talent[i] = i < d.Talent.Count ? Math.Clamp(d.Talent[i], 0, StatSystem.TalentMax) : 0;
                s.Train[i] = i < d.Train.Count ? Math.Clamp(d.Train[i], 0, StatSystem.TrainCapPerStat) : 0;
            }
            foreach (var e in d.Equips) { var x = FromDto(e, warn); if (x != null) s.Equips.Add(x); }
            return s;
        }

        static EquipDto ToDto(EquipInstance e)
        {
            var d = new EquipDto
            {
                Uid = e.Uid, TemplateId = e.Template.Id, IsLegacy = e.IsLegacy, FallenOwner = e.FallenOwner,
            };
            foreach (var a in e.Affixes) d.Affixes.Add(new AffixDto { Stat = (int)a.Stat, Pct = a.Pct });
            if (e.IsLegacy)
            {
                d.LegacyName = e.Template.Name; d.LegacyDesc = e.Template.Desc;
                d.LegacyBonus = e.Template.AtkPct; d.LegacyRage = e.Template.StartRage;
            }
            return d;
        }

        static EquipInstance FromDto(EquipDto d, List<string> warn)
        {
            EquipTemplate tpl;
            if (d.IsLegacy)
            {
                tpl = new EquipTemplate
                {
                    Id = d.TemplateId, Name = d.LegacyName, Desc = d.LegacyDesc, Slot = EquipSlot.Emblem,
                    Rarity = EquipRarity.Legend, AtkPct = d.LegacyBonus, HpPct = d.LegacyBonus,
                    StartRage = d.LegacyRage, SpecialEffect = "legacy",
                };
            }
            else
            {
                tpl = ContentRegistry.FindEquip(d.TemplateId);
                if (tpl == null) { warn?.Add($"装备 {d.TemplateId} 内容缺失，已跳过"); return null; }
            }
            var e = new EquipInstance { Uid = d.Uid, Template = tpl, IsLegacy = d.IsLegacy, FallenOwner = d.FallenOwner };
            foreach (var a in d.Affixes) e.Affixes.Add(new EquipAffix { Stat = (StatId)a.Stat, Pct = a.Pct });
            return e;
        }
    }
}
