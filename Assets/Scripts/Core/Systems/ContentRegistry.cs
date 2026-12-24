using System;
using System.Collections.Generic;

namespace XingXian.Core
{
    // ============ 内容包注册表：每个赛季只需新增一个 ContentPack，不改引擎 ============

    public class StoryBeat
    {
        public string Speaker;
        public string Text;
        public StoryBeat(string speaker, string text) { Speaker = speaker; Text = text; }
    }

    public class StoryChapter
    {
        public string Id;
        public string Title;
        public string PackId = "base";
        public string RequiresChapterId;      // 前置章节
        public int RequiresTierCleared;       // 需通关的远征难度
        public int RequiresSpeciesId;         // 需拥有某精灵（0=无要求）
        public int RequiresAffinityLevel;     // 该精灵亲密度要求
        public int RewardStardust, RewardCores, RewardGold;
        public string RewardEquipId;          // 可为空
        public List<StoryBeat> Beats = new List<StoryBeat>();
    }

    public class ContentPack
    {
        public string Id;
        public string Name;
        public int Season;                    // 0=基础版
        public List<SpeciesTemplate> Species = new List<SpeciesTemplate>();
        public List<EquipTemplate> Equips = new List<EquipTemplate>();
        public List<StoryChapter> Chapters = new List<StoryChapter>();
    }

    public static class ContentRegistry
    {
        static readonly List<ContentPack> packs = new List<ContentPack>();
        static readonly Dictionary<int, SpeciesTemplate> speciesIdx = new Dictionary<int, SpeciesTemplate>();
        static readonly Dictionary<string, EquipTemplate> equipIdx = new Dictionary<string, EquipTemplate>();

        public static IReadOnlyList<ContentPack> Packs => packs;

        public static void Register(ContentPack p)
        {
            if (packs.Exists(x => x.Id == p.Id)) return;
            packs.Add(p);
            foreach (var s in p.Species) { s.PackId = p.Id; speciesIdx[s.SpeciesId] = s; }
            foreach (var e in p.Equips) { e.PackId = p.Id; equipIdx[e.Id] = e; }
        }

        public static void Reset()
        {
            packs.Clear(); speciesIdx.Clear(); equipIdx.Clear();
        }

        public static SpeciesTemplate FindSpecies(int id) => speciesIdx.TryGetValue(id, out var s) ? s : null;

        public static EquipTemplate FindEquip(string id)
        {
            if (equipIdx.TryGetValue(id, out var e)) return e;
            foreach (var b in GameDB.AllEquips) if (b.Id == id) return b;
            return null;
        }

        public static List<StoryChapter> AllChapters()
        {
            var l = new List<StoryChapter>();
            foreach (var p in packs) l.AddRange(p.Chapters);
            return l;
        }

        public static List<SpeciesTemplate> AllSpeciesIncludingPacks()
        {
            var l = new List<SpeciesTemplate>(GameDB.AllSpecies);
            l.AddRange(speciesIdx.Values);
            return l;
        }
    }
}
