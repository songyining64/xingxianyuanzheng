using System;
using System.Collections.Generic;

namespace XingXian.Core
{
    // ============ 剧情模块 + 基础包 / 赛季1示例包（全部为原创设定，可无限追加章节） ============

    public static class StorySystem
    {
        public static bool IsUnlocked(ProfileState p, StoryChapter c)
        {
            if (p.CompletedChapters.Contains(c.Id)) return false; // 已完成不重复
            if (!string.IsNullOrEmpty(c.RequiresChapterId) && !p.CompletedChapters.Contains(c.RequiresChapterId)) return false;
            if (p.HighestTierCleared < c.RequiresTierCleared) return false;
            if (c.RequiresSpeciesId > 0)
            {
                bool ok = p.Roster.Exists(s => s.SpeciesId == c.RequiresSpeciesId && s.AffinityLevel >= c.RequiresAffinityLevel);
                if (!ok) return false;
            }
            return true;
        }

        public static List<StoryChapter> Available(ProfileState p)
        {
            var l = new List<StoryChapter>();
            foreach (var c in ContentRegistry.AllChapters()) if (IsUnlocked(p, c)) l.Add(c);
            return l;
        }

        // 读完章节：发奖励，并给出场伙伴增加亲密度
        public static string Complete(ProfileState p, StoryChapter c)
        {
            if (!IsUnlocked(p, c)) return "";
            p.CompletedChapters.Add(c.Id);
            p.Stardust += c.RewardStardust; p.EvoCores += c.RewardCores; p.Gold += c.RewardGold;
            if (!string.IsNullOrEmpty(c.RewardEquipId))
            {
                var tpl = ContentRegistry.FindEquip(c.RewardEquipId);
                if (tpl != null) p.Armory.Add(SpiritFactory.CreateEquip(new Random(c.Id.GetHashCode()), tpl));
            }
            if (c.RequiresSpeciesId > 0)
            {
                var s = p.Roster.Find(x => x.SpeciesId == c.RequiresSpeciesId);
                if (s != null) s.AffinityXp += AffinitySystem.Gain(AffinitySystem.Source.StoryBeat);
            }
            return $"章节《{c.Title}》完成！星尘+{c.RewardStardust} 晶核+{c.RewardCores} 星币+{c.RewardGold}";
        }
    }

    public static class BasePack
    {
        public static ContentPack Build()
        {
            var p = new ContentPack { Id = "base", Name = "星弦序章", Season = 0 };
            p.Chapters.Add(new StoryChapter
            {
                Id = "s0_c1", Title = "第一章·断弦之夜", RewardStardust = 80, RewardCores = 1, RewardGold = 40,
                Beats =
                {
                    new StoryBeat("旁白", "千年一次的星弦风暴提前降临，贯穿星域的琴弦被撕出裂口。"),
                    new StoryBeat("星港长", "新人，裂口里涌出的暗影在抓走精灵。带上你的伙伴，去看看。"),
                    new StoryBeat("你", "（幼灵在脚边蹭了蹭你的手。）走吧，我们一起。"),
                }
            });
            p.Chapters.Add(new StoryChapter
            {
                Id = "s0_c2", Title = "第二章·裂隙回声", RequiresChapterId = "s0_c1", RequiresTierCleared = 1,
                RewardStardust = 140, RewardCores = 2, RewardGold = 60,
                Beats =
                {
                    new StoryBeat("旁白", "你带回的暗影碎片发出低语，像是被抓走的精灵在呼唤。"),
                    new StoryBeat("研究员", "它们没有消失，只是被困在裂隙另一侧。找到‘锚点’就能带回来。"),
                }
            });
            return p;
        }
    }

    public static class Season1Pack
    {
        // 赛季1「霜月之约」：演示付费最终形态精灵 + 限定联动武器 + 精灵个人小传
        public static ContentPack Build()
        {
            var p = new ContentPack { Id = "s1_frostmoon", Name = "霜月之约", Season = 1 };

            p.Species.Add(new SpeciesTemplate
            {
                SpeciesId = 101, Body = BodyType.Phantom, Element = ElementType.Ice, IsVariant = false,
                Acquire = AcquireType.Premium, StageNames = new[] { "霜月幼狐", "霜月神狐" }, // 两阶段
                ClanName = "霜月使徒", Lore = "守护裂隙锚点的月下神狐，可直接以终阶形态加入队伍。",
                BaseHp = 640f, BaseAtk = 78f, AtkSpeed = 1.12f, MoveSpeed = 112f, Range = 46f,
                Skills = new[]
                {
                    new SignatureSkill("phantom_reap", "月刃噬魂", 1, "吸血禁疗", "挥出月刃重创目标并吸血、禁疗", 2.05f),
                    new SignatureSkill("phantom_clone", "镜月分身", 2, "分身诱敌", "召唤镜月分身协战，本体后撤", 1.45f),
                    new SignatureSkill("phantom_harvest", "霜月终幕", 2, "斩杀收割", "对残血目标双倍斩杀，击杀回满怒气", 2.15f),
                }
            });
            p.Species[0].StartStage = 2;

            p.Species.Add(new SpeciesTemplate
            {
                SpeciesId = 102, Body = BodyType.Aurora, Element = ElementType.Light, IsVariant = false,
                Acquire = AcquireType.Event, StageNames = new[] { "拂晓灵", "拂晓圣使", "晨曦执政官" },
                ClanName = "拂晓议庭", Lore = "赛季活动精灵，剧情章节解锁亲密度后可获得专属羁绊皮肤。",
                BaseHp = 600f, BaseAtk = 70f, AtkSpeed = 1.05f, MoveSpeed = 80f, Range = 130f,
                Skills = new[]
                {
                    new SignatureSkill("aurora_sword", "晨光裁断", 1, "真伤点杀", "对残血敌人造成真实伤害", 2.2f),
                    new SignatureSkill("aurora_hymn", "拂晓颂歌", 2, "群疗净化", "全队治疗并净化负面", 1.4f),
                    new SignatureSkill("aurora_wings", "曙光天阵", 3, "全场齐射", "全场轰炸并赋予全队追击", 1.9f),
                }
            });

            p.Equips.Add(new EquipTemplate
            {
                Id = "ltd_frostmoon_blade", Name = "霜月见证者（限定联动）", Slot = EquipSlot.Weapon, Rarity = EquipRarity.Legend,
                Desc = "攻击+22%，暴击+18%；击杀时在原地留下霜月领域，周围友军回怒。联动特效：月白拖尾",
                AtkPct = 0.22f, CritChance = 0.18f, SpecialEffect = "execute", PriceGold = 0,
                Limited = true, FxTag = "fx_frostmoon_trail",
            });

            p.Chapters.Add(new StoryChapter
            {
                Id = "s1_c1", Title = "赛季一·霜月之约", RequiresChapterId = "s0_c2", RequiresTierCleared = 1,
                RewardStardust = 200, RewardCores = 2, RewardGold = 80, RewardEquipId = "ltd_frostmoon_blade",
                Beats =
                {
                    new StoryBeat("旁白", "月色映在断裂的琴弦上，一只白狐从裂隙边缘走来。"),
                    new StoryBeat("霜月神狐", "你身上有星弦的气息……愿意与我立下约定吗？"),
                }
            });
            p.Chapters.Add(new StoryChapter
            {
                Id = "s1_bond_fox", Title = "霜月神狐·个人小传", RequiresChapterId = "s1_c1",
                RequiresSpeciesId = 101, RequiresAffinityLevel = 2, RewardStardust = 120, RewardCores = 1, RewardGold = 50,
                Beats =
                {
                    new StoryBeat("霜月神狐", "我守了这道裂隙一千年，第一次有人陪我看完整夜的月亮。"),
                }
            });
            return p;
        }
    }
}
