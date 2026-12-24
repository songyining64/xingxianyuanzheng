using System;
using System.Collections.Generic;

namespace XingXian.Core
{
    // ============ 独特精灵三阶进化图鉴 + 每只精灵3个独特专属技能 + 战术装备库 + 8大随机奇遇 ============

    public class SignatureSkill
    {
        public string Id;
        public string Name;
        public int UnlockStage;    // 1=1阶自带, 2=2阶进化解锁, 3=3阶完全体解锁
        public string StyleTag;    // 战术定位标签（如“刺客切后”、“群伤吸血”、“锁血反杀”）
        public string Desc;
        public float PowerMul;

        public SignatureSkill(string id, string name, int stage, string style, string desc, float power)
        {
            Id = id; Name = name; UnlockStage = stage; StyleTag = style; Desc = desc; PowerMul = power;
        }
    }

    public class SpeciesTemplate
    {
        public int SpeciesId;           // 1~12（可收集精灵）, 101+（赛季精灵）, 201+（反派魔物与帝国机甲）
        public BodyType Body;
        public ElementType Element;
        public bool IsVariant;          // true = 稀有异种血脉（奇遇乱入可抓！）
        public bool IsMonster;          // true = 反派魔物/帝国机甲/关底巨兽（不可捕捉，拥有独立原画与魔物技能）
        public bool IsBossSpecies;      // true = 镇守星域的巨型首领 Boss
        public string CustomArtPath;    // 指定独立立绘资源路径（如 "Art/Monsters/mon_201_ufo"）
        public string[] StageNames;     // 进化阶数可变：2阶或3阶均可（魔物固定为1阶）
        public AcquireType Acquire = AcquireType.Wild;
        public int StartStage = 1;      // 付费直购精灵直接以最终形态入库（只跳过养成，不额外加数值）
        public string PackId = "base";  // 所属内容包
        public int MaxStage => StageNames.Length;
        public string ClanName;         // 所属氏族
        public string Lore;
        public float BaseHp;
        public float BaseAtk;
        public float AtkSpeed;
        public float MoveSpeed;
        public float Range;             // 攻击距离（近战~38，中程~85，远程~145）
        public SignatureSkill[] Skills; // 独特的 3 个专属技能（每场携带其中 1 个！）

        public string GetName(int evoStage)
        {
            int idx = Math.Clamp(evoStage - 1, 0, StageNames.Length - 1);
            return StageNames[idx];
        }
    }

    public class EquipTemplate
    {
        public string Id;
        public string Name;
        public EquipSlot Slot;
        public EquipRarity Rarity;
        public string Desc;
        public float AtkPct;
        public float HpPct;
        public float SpdPct;
        public float StartRage;
        public float LifestealPct;
        public float CritChance;
        public string SpecialEffect; // "thorns_rage" / "armor_break" / "double_hit" / "undying_shield" / "chain_arc" / "execute" / "legacy"
        public int PriceGold;
        public string PackId = "base";
        public bool Limited;          // 赛季限定 / 联动武器
        public string FxTag;          // 联动特效标签：战斗表现层按标签挂载拖尾、击杀特效等
    }

    public class EquipInstance
    {
        public string Uid;
        public EquipTemplate Template;
        public List<EquipAffix> Affixes = new List<EquipAffix>(); // 每件装备随机词缀，实例之间有差异
        public bool IsLegacy;        // 是否为阵亡精灵留下的【英灵传承纹章】
        public string FallenOwner;   // 铭刻的阵亡伙伴名字

        public EquipInstance Clone()
        {
            var c = (EquipInstance)MemberwiseClone();
            c.Affixes = new List<EquipAffix>(Affixes);
            return c;
        }

        public float AffixPct(StatId s)
        {
            float t = 0; foreach (var a in Affixes) if (a.Stat == s) t += a.Pct; return t;
        }
    }

    public class EncounterInfo
    {
        public EncounterType Type;
        public string Title;
        public string RuleDesc;
        public string RewardHint;
    }

    public static class NatureRules
    {
        public static string Name(NatureType n) => n switch
        {
            NatureType.Brave => "勇猛",
            NatureType.Hasty => "急躁",
            NatureType.Adamant => "刚毅",
            NatureType.Calm => "沉着",
            NatureType.Fierce => "狂傲",
            NatureType.Miracle => "★天选",
            _ => "平衡"
        };

        public static string Desc(NatureType n) => n switch
        {
            NatureType.Brave => "攻击+15% / 移速-8%",
            NatureType.Hasty => "开战+30怒气 / 生命-8%",
            NatureType.Adamant => "减伤+12% / 暴击+15%",
            NatureType.Calm => "生命+18% / 开战15%护盾",
            NatureType.Fierce => "携带大招伤害+24%",
            NatureType.Miracle => "全属性+12% / 开战+15怒气",
            _ => ""
        };
    }

    public static class TerrainRules
    {
        public static string Name(TerrainType t) => t switch
        {
            TerrainType.EnergySpring => "⚡星泉",
            TerrainType.Magma => "🔥熔岩",
            TerrainType.Bastion => "🛡️圣台",
            TerrainType.MistBrush => "🌿迷林",
            TerrainType.RelicChest => "🎁秘宝",
            _ => "星砖"
        };

        public static string Tip(TerrainType t) => t switch
        {
            TerrainType.EnergySpring => "星泉格：开战直得+45怒气，每秒额外回怒",
            TerrainType.Magma => "熔岩格：火系攻击+25%，非火系附带火伤但微烧血",
            TerrainType.Bastion => "圣台格：开战获得35%最大生命护盾，减伤12%",
            TerrainType.MistBrush => "迷林格：闪避+22%，暴击率+20%",
            TerrainType.RelicChest => "秘宝格：派精灵站此格获胜，额外必掉装备或进化晶核！",
            _ => "普通格：标准战术星砖"
        };
    }

    public static class GameDB
    {
        // ============ 12 大可收集精灵进化链（36 种进化形态 × 36 个专属技能入口） ============
        public static readonly SpeciesTemplate[] AllSpecies =
        {
            // 1. 火幻氏族 · 炎狼系（致敬休罗斯）
            new SpeciesTemplate
            {
                SpeciesId = 1, Body = BodyType.Claw, Element = ElementType.Fire, IsVariant = false,
                StageNames = new[] { "燧爪仔", "炽爪狼卫", "焚岳狼王" },
                ClanName = "火幻氏族", Lore = "阿卡迪亚火山深处的狂傲战兽，怒火越盛双爪越锋利。",
                BaseHp = 620f, BaseAtk = 68f, AtkSpeed = 1.12f, MoveSpeed = 96f, Range = 36f,
                Skills = new[]
                {
                    new SignatureSkill("claw_leap", "裂空扑杀", 1, "切后刺杀", "满怒瞬间闪现至敌方攻击最高后排身后，发动双爪撕裂(225%物攻+破甲4秒)", 2.25f),
                    new SignatureSkill("claw_whirl", "狂炎回旋", 2, "群伤吸血", "化作烈焰旋风横扫周围所有敌人(170%火伤+灼烧)，每命中1人回复16%最大生命", 1.70f),
                    new SignatureSkill("claw_undying", "浴火孤狼", 3, "锁血反杀", "首次濒死锁血无敌2.5秒并瞬间满怒；主动释放打出(260%+已损生命150%)毁灭斩杀！", 2.60f),
                }
            },
            // 2. 飞翼氏族 · 苍鹰系
            new SpeciesTemplate
            {
                SpeciesId = 2, Body = BodyType.Feather, Element = ElementType.Thunder, IsVariant = false,
                StageNames = new[] { "风羽雏", "疾风战隼", "苍穹圣鹰" },
                ClanName = "飞翼氏族", Lore = "翱翔于云海雷暴之巅的极速神禽，双翼可掀起撕裂战线的风暴。",
                BaseHp = 520f, BaseAtk = 64f, AtkSpeed = 1.38f, MoveSpeed = 112f, Range = 105f,
                Skills = new[]
                {
                    new SignatureSkill("feather_pierce", "贯风羽刃", 1, "直线贯穿", "射出穿透整排的风暴刃羽(180%伤害)，击退路径敌人并减速3秒", 1.80f),
                    new SignatureSkill("feather_tailwind", "顺风号令", 2, "全队提速", "掀起苍穹顺风：全队攻速+40%、闪避+20%持续4秒，并为全体友军+30怒气！", 1.20f),
                    new SignatureSkill("feather_dive", "天穹雷暴坠", 3, "轰炸收割", "高空俯冲轰炸敌群(范围215%雷伤+沉默2秒)，若完成击杀立即返还65怒气！", 2.15f),
                }
            },
            // 3. 冰沁氏族 · 棱晶系
            new SpeciesTemplate
            {
                SpeciesId = 3, Body = BodyType.Boulder, Element = ElementType.Ice, IsVariant = false,
                StageNames = new[] { "晶石仔", "寒岩守卫", "永冻泰坦" },
                ClanName = "冰沁氏族", Lore = "由万年极寒棱晶与黑曜古岩凝聚的守护巨神，双拳可冻结时空。",
                BaseHp = 920f, BaseAtk = 50f, AtkSpeed = 0.75f, MoveSpeed = 54f, Range = 38f,
                Skills = new[]
                {
                    new SignatureSkill("boulder_shield", "棱晶嘲讽盾", 1, "护盾前排", "展开45%最大生命护盾，嘲讽周围敌人集火自己并冰霜减速攻击者", 1.30f),
                    new SignatureSkill("boulder_pull", "地脉冰刺", 2, "聚怪冰封", "震碎大地将大范围敌人强行拉向自身，造成155%冰伤并冰冻眩晕1.5秒", 1.55f),
                    new SignatureSkill("boulder_nuke", "绝对零度爆", 3, "盾转核弹", "引爆寒霜核心对全场造成(150%攻击+180%当前护盾)巨额伤害，并为全队套盾！", 1.65f),
                }
            },
            // 4. 圣灵氏族 · 星王系（致敬精灵王约瑟）
            new SpeciesTemplate
            {
                SpeciesId = 4, Body = BodyType.Aurora, Element = ElementType.Light, IsVariant = false,
                StageNames = new[] { "星芒灵", "圣辉骑士", "曜阙天君" },
                ClanName = "圣灵王庭", Lore = "背负阿卡迪亚星辉圣翼的王者血脉，既能降下神罚亦能庇佑苍生。",
                BaseHp = 590f, BaseAtk = 72f, AtkSpeed = 1.05f, MoveSpeed = 78f, Range = 135f,
                Skills = new[]
                {
                    new SignatureSkill("aurora_sword", "圣光裁决剑", 1, "真伤点杀", "召唤天降圣剑轰击残血敌人，造成225%无视护甲与减伤的真实伤害！", 2.25f),
                    new SignatureSkill("aurora_hymn", "星辉圣咏", 2, "群奶净盾", "全体友军回复30%最大生命+附加20%圣盾，并净化一切负面状态！", 1.40f),
                    new SignatureSkill("aurora_wings", "六翼天启阵", 3, "神王齐射", "六片圣翼齐射全场(全体190%圣光伤害)，并使全队4秒内普攻附带圣光追击弹！", 1.90f),
                }
            },
            // 5. 萨伦暗影 · 幻镰系（致敬奎尔斯/暗影系）
            new SpeciesTemplate
            {
                SpeciesId = 5, Body = BodyType.Phantom, Element = ElementType.Shadow, IsVariant = false,
                StageNames = new[] { "夜影灵", "噬魂镰使", "冥夜魔镰" },
                ClanName = "暗夜帝国", Lore = "游荡在星渊裂隙的死神使徒，双弯月魔镰专收割垂死之魂。",
                BaseHp = 560f, BaseAtk = 74f, AtkSpeed = 1.15f, MoveSpeed = 118f, Range = 44f,
                Skills = new[]
                {
                    new SignatureSkill("phantom_reap", "暗影夺魂镰", 1, "高吸禁疗", "挥镰重创目标(205%暗影伤)，将伤害的60%转为自身生命并施加4秒重伤禁疗", 2.05f),
                    new SignatureSkill("phantom_clone", "虚空幻象身", 2, "分身诱敌", "在敌阵分裂出一具继承60%属性的冥夜幻象参战，本体闪现撤至安全位", 1.45f),
                    new SignatureSkill("phantom_harvest", "死神连环割", 3, "无限收割", "挥出冥界巨镰(210%伤害，低于35%血直接双倍斩杀；若击杀立即回满100怒气连斩！)", 2.10f),
                }
            },
            // 6. 龙脉氏族 · 圣龙系
            new SpeciesTemplate
            {
                SpeciesId = 6, Body = BodyType.Behemoth, Element = ElementType.Nature, IsVariant = false,
                StageNames = new[] { "翠鳞幼龙", "苍岚飞龙", "星穹龙皇" },
                ClanName = "上古龙脉", Lore = "统御翡翠星域的古老龙族，体内奔涌着生生不息的星辰龙血。",
                BaseHp = 840f, BaseAtk = 70f, AtkSpeed = 0.85f, MoveSpeed = 68f, Range = 52f,
                Skills = new[]
                {
                    new SignatureSkill("dragon_venom", "龙息蚀骨弹", 1, "范围剧毒", "喷吐龙脉毒息侵蚀目标及周围敌人(155%伤害+每秒4%最大生命剧毒5秒)", 1.55f),
                    new SignatureSkill("dragon_awake", "古龙血觉醒", 2, "叠攻巨化", "激发龙皇血脉：永久叠加+32%攻击与+22%生命上限，并立即回复28%生命！", 1.50f),
                    new SignatureSkill("dragon_roar", "星穹龙皇炮", 3, "毁天灭地", "喷射贯穿战场的星穹吐息(大范围240%伤害+震退破甲，每名存活友军再增伤15%！)", 2.40f),
                }
            },

            // ============ 6 大奇遇稀有异种血脉（可在随机奇遇乱入中用胶囊捕捉！） ============
            new SpeciesTemplate
            {
                SpeciesId = 7, Body = BodyType.Claw, Element = ElementType.Shadow, IsVariant = true,
                StageNames = new[] { "冥火幼狼", "暗爪魔狼", "厄夜冥狼王" },
                ClanName = "暗蚀异种", Lore = "吞噬暗影星核变异的稀有魔狼，兼具狼族极速与死神收割之力。",
                BaseHp = 610f, BaseAtk = 76f, AtkSpeed = 1.20f, MoveSpeed = 106f, Range = 36f,
                Skills = new[]
                {
                    new SignatureSkill("claw_leap", "冥影闪袭", 1, "切后破甲", "闪现切入敌方后排主C身后撕裂(230%暗影伤+破甲)", 2.30f),
                    new SignatureSkill("phantom_reap", "噬血魔爪", 2, "高额吸血", "撕碎目标(210%伤害+60%吸血+禁疗)", 2.10f),
                    new SignatureSkill("phantom_harvest", "厄夜连斩", 3, "斩杀刷新", "对残血双倍斩杀，击杀立刻回满100怒气继续扑杀！", 2.15f),
                }
            },
            new SpeciesTemplate
            {
                SpeciesId = 8, Body = BodyType.Feather, Element = ElementType.Fire, IsVariant = true,
                StageNames = new[] { "火羽雏", "炽翼火凤", "红莲不死鸟" },
                ClanName = "火幻异种", Lore = "浴火重生的稀有红莲神鸟，羽翼掠过之处皆化为焦土。",
                BaseHp = 580f, BaseAtk = 73f, AtkSpeed = 1.30f, MoveSpeed = 108f, Range = 110f,
                Skills = new[]
                {
                    new SignatureSkill("feather_pierce", "红莲火羽", 1, "贯穿灼烧", "射出贯穿火羽击退并灼烧整排敌人(185%火伤)", 1.85f),
                    new SignatureSkill("claw_whirl", "凤翼天翔", 2, "群焚回血", "掀起火凤风暴灼烧周围敌人并按命中数回血", 1.75f),
                    new SignatureSkill("claw_undying", "涅槃炎爆", 3, "涅槃锁血", "首次濒死涅槃锁血2.5秒并满怒反轰巨额火伤！", 2.65f),
                }
            },
            new SpeciesTemplate
            {
                SpeciesId = 9, Body = BodyType.Boulder, Element = ElementType.Nature, IsVariant = true,
                StageNames = new[] { "翡玉石仔", "森脉巨像", "翡翠古神卫" },
                ClanName = "森龙异种", Lore = "沉睡于生命古树根系的翡翠巨神，拥有惊人的再生与反震之力。",
                BaseHp = 980f, BaseAtk = 54f, AtkSpeed = 0.78f, MoveSpeed = 54f, Range = 38f,
                Skills = new[]
                {
                    new SignatureSkill("boulder_shield", "古树藤甲盾", 1, "巨盾嘲讽", "获得48%最大生命护盾并嘲讽减速周围敌人", 1.30f),
                    new SignatureSkill("dragon_awake", "森罗复苏", 2, "巨化回血", "永久提升生命与攻击并立即回复30%生命", 1.50f),
                    new SignatureSkill("boulder_nuke", "翡翠星爆", 3, "护盾核爆", "引爆护盾轰击全场并为全队赋予生命护盾！", 1.70f),
                }
            },
            new SpeciesTemplate
            {
                SpeciesId = 10, Body = BodyType.Aurora, Element = ElementType.Shadow, IsVariant = true,
                StageNames = new[] { "堕星灵", "暗翼裁决者", "堕天暗翼王" },
                ClanName = "失落王庭", Lore = "坠入星渊的禁忌精灵王形态，六片紫晶魔翼拥有毁灭性的输出。",
                BaseHp = 610f, BaseAtk = 80f, AtkSpeed = 1.12f, MoveSpeed = 84f, Range = 135f,
                Skills = new[]
                {
                    new SignatureSkill("aurora_sword", "暗渊断罪剑", 1, "真伤轰顶", "降下暗渊魔剑造成235%无视防御真实伤害！", 2.35f),
                    new SignatureSkill("phantom_clone", "暗王镜像", 2, "远程分身", "召唤60%属性的暗翼镜像远程齐射", 1.50f),
                    new SignatureSkill("aurora_wings", "六翼终焉阵", 3, "魔翼洗地", "六翼齐射轰炸全场并赋予全队4秒暗影追击弹！", 2.00f),
                }
            },
            new SpeciesTemplate
            {
                SpeciesId = 11, Body = BodyType.Phantom, Element = ElementType.Ice, IsVariant = true,
                StageNames = new[] { "霜魂灵", "极寒镰魔", "凛冬死神" },
                ClanName = "冰沁异种", Lore = "在极寒深渊诞生的冰霜死神，镰刃所及连灵魂都会冻结。",
                BaseHp = 600f, BaseAtk = 74f, AtkSpeed = 1.15f, MoveSpeed = 112f, Range = 44f,
                Skills = new[]
                {
                    new SignatureSkill("boulder_pull", "冰渊勾魂镰", 1, "聚怪冰冻", "挥镰将敌人拉至身前并冰冻眩晕1.5秒", 1.65f),
                    new SignatureSkill("phantom_reap", "霜噬夺命", 2, "吸血减速", "205%冰霜切割并高额吸血", 2.05f),
                    new SignatureSkill("phantom_harvest", "凛冬终结", 3, "冰斩连收", "残血双倍冰暴斩杀，击杀立刻满怒连收！", 2.15f),
                }
            },
            new SpeciesTemplate
            {
                SpeciesId = 12, Body = BodyType.Behemoth, Element = ElementType.Fire, IsVariant = true,
                StageNames = new[] { "熔火幼龙", "赤炎暴龙", "红莲炎龙皇" },
                ClanName = "熔核龙脉", Lore = "栖息于恒星日冕的霸主炎龙，一口龙息足以融化整支舰队。",
                BaseHp = 880f, BaseAtk = 78f, AtkSpeed = 0.88f, MoveSpeed = 70f, Range = 54f,
                Skills = new[]
                {
                    new SignatureSkill("dragon_venom", "熔核龙炎弹", 1, "爆燃火海", "喷射熔岩火球灼烧目标及周围敌人", 1.65f),
                    new SignatureSkill("dragon_awake", "炎龙皇怒", 2, "狂暴叠攻", "永久提升35%攻击力与体型并大幅回血", 1.55f),
                    new SignatureSkill("dragon_roar", "红莲灭世炮", 3, "全屏龙息", "贯穿全场的红莲龙皇咆哮(250%巨额火伤+破甲)！", 2.50f),
                }
            },
        };

        // ============ 三大反派魔物势力与星域首领图鉴（9种独立反派单位，区别于玩家可收集精灵！） ============
        public static readonly SpeciesTemplate[] AllMonsters =
        {
            // 【势力一：暗星机械帝国】
            new SpeciesTemplate
            {
                SpeciesId = 201, Body = BodyType.Feather, Element = ElementType.Thunder, IsMonster = true,
                CustomArtPath = "Art/Monsters/mon_201_ufo",
                StageNames = new[] { "帝国斥候飞碟" },
                ClanName = "暗星机械帝国", Lore = "暗星帝国量产的高机动侦察浮游炮，搭载高频脉冲激光阵列与干扰力场。",
                BaseHp = 470f, BaseAtk = 58f, AtkSpeed = 1.25f, MoveSpeed = 105f, Range = 128f,
                Skills = new[]
                {
                    new SignatureSkill("mon_laser_sweep", "脉冲贯穿射束", 1, "激光禁疗", "发射高压脉冲激光贯穿目标直线(175%雷伤)，施加3.5秒重伤禁疗与减速", 1.75f),
                }
            },
            new SpeciesTemplate
            {
                SpeciesId = 202, Body = BodyType.Aurora, Element = ElementType.Shadow, IsMonster = true,
                CustomArtPath = "Art/Monsters/mon_202_mech",
                StageNames = new[] { "暗星突击机兵" },
                ClanName = "暗星机械帝国", Lore = "装备紫晶反应堆与臂载等离子重炮的帝国制式战斗机甲，火力凶猛且自带能量屏障。",
                BaseHp = 580f, BaseAtk = 64f, AtkSpeed = 1.08f, MoveSpeed = 84f, Range = 110f,
                Skills = new[]
                {
                    new SignatureSkill("mon_plasma_barrage", "过载等离子炮", 1, "护盾轰炸", "展开22%能量护盾，向目标区域倾泻过载等离子重弹(范围180%暗影爆炸伤害)", 1.80f),
                }
            },
            new SpeciesTemplate
            {
                SpeciesId = 203, Body = BodyType.Boulder, Element = ElementType.Thunder, IsMonster = true, IsBossSpecies = true,
                CustomArtPath = "Art/Monsters/mon_203_mech_boss",
                StageNames = new[] { "棱晶歼灭主脑" },
                ClanName = "暗星机械帝国·统帅", Lore = "镇守暗星前哨的巨型蛛型歼灭母舰，赤红棱晶主脑可引导毁灭性的轨道激光齐射。",
                BaseHp = 980f, BaseAtk = 72f, AtkSpeed = 0.95f, MoveSpeed = 62f, Range = 125f,
                Skills = new[]
                {
                    new SignatureSkill("mon_orbital_strike", "轨道歼灭齐射", 1, "全屏激光", "充能展开30%主脑护盾，引导轨道激光齐射全场我方精灵(全体185%雷暴伤害+麻痹减速)！", 1.85f),
                }
            },

            // 【势力二：荒星裂殖虫群】
            new SpeciesTemplate
            {
                SpeciesId = 204, Body = BodyType.Boulder, Element = ElementType.Nature, IsMonster = true,
                CustomArtPath = "Art/Monsters/mon_204_crawler",
                StageNames = new[] { "蚀星镰甲虫" },
                ClanName = "荒星裂殖虫群", Lore = "成群啃食星脉矿石的甲壳异虫，双镰分泌能够溶解护甲的强酸毒液。",
                BaseHp = 660f, BaseAtk = 54f, AtkSpeed = 0.96f, MoveSpeed = 82f, Range = 38f,
                Skills = new[]
                {
                    new SignatureSkill("mon_acid_carapace", "腐蚀毒囊爆", 1, "甲壳毒雾", "硬化甲壳获得28%生命护盾，并向周围喷溅强酸毒雾(145%伤害+持续蚀血剧毒)", 1.45f),
                }
            },
            new SpeciesTemplate
            {
                SpeciesId = 205, Body = BodyType.Claw, Element = ElementType.Fire, IsMonster = true,
                CustomArtPath = "Art/Monsters/mon_205_raptor",
                StageNames = new[] { "赤鳞恐颚兽" },
                ClanName = "荒星裂殖虫群", Lore = "荒星熔岩地带顶端的掠食凶兽，嗜血狂暴，巨颚一击便可咬碎重甲。",
                BaseHp = 590f, BaseAtk = 66f, AtkSpeed = 1.12f, MoveSpeed = 102f, Range = 40f,
                Skills = new[]
                {
                    new SignatureSkill("mon_frenzy_bite", "狂暴撕咬冲锋", 1, "破甲噬血", "凶猛扑咬撕裂目标护甲4秒(205%火属性物伤)，并汲取伤害45%回复自身生命", 2.05f),
                }
            },
            new SpeciesTemplate
            {
                SpeciesId = 206, Body = BodyType.Behemoth, Element = ElementType.Nature, IsMonster = true, IsBossSpecies = true,
                CustomArtPath = "Art/Monsters/mon_206_hive_boss",
                StageNames = new[] { "蚀星母巢主宰" },
                ClanName = "荒星裂殖虫群·母皇", Lore = "统御亿万裂殖异虫的巨型活体母巢，每一次脉动都会释放遮天蔽日的蚀星毒潮。",
                BaseHp = 1040f, BaseAtk = 68f, AtkSpeed = 0.90f, MoveSpeed = 58f, Range = 92f,
                Skills = new[]
                {
                    new SignatureSkill("mon_hive_spore", "母巢蚀星毒潮", 1, "全场毒潮", "喷发席卷全场的剧毒孢子狂潮(全体165%森系伤害+剧毒蚀血)，并为所有敌军回复15%生命！", 1.65f),
                }
            },

            // 【势力三：星渊暗蚀军团】
            new SpeciesTemplate
            {
                SpeciesId = 207, Body = BodyType.Phantom, Element = ElementType.Shadow, IsMonster = true,
                CustomArtPath = "Art/Monsters/mon_207_wraith",
                StageNames = new[] { "虚空噬魂魔" },
                ClanName = "星渊暗蚀军团", Lore = "从星渊裂缝渗出的纯粹暗影魔物，专以生灵的战意与怒气为食。",
                BaseHp = 500f, BaseAtk = 65f, AtkSpeed = 1.18f, MoveSpeed = 114f, Range = 42f,
                Skills = new[]
                {
                    new SignatureSkill("mon_void_drain", "虚空窃怒闪", 1, "闪现吸怒", "闪现突袭敌方后排造成190%暗影伤害，并强行抽取目标26点怒气充入自身！", 1.90f),
                }
            },
            new SpeciesTemplate
            {
                SpeciesId = 208, Body = BodyType.Boulder, Element = ElementType.Ice, IsMonster = true,
                CustomArtPath = "Art/Monsters/mon_208_darkguard",
                StageNames = new[] { "暗渊黑甲禁卫" },
                ClanName = "星渊暗蚀军团", Lore = "被深渊意志侵蚀的古代重甲铁卫，手持黑曜塔盾与寒渊断剑死守防线。",
                BaseHp = 760f, BaseAtk = 56f, AtkSpeed = 0.84f, MoveSpeed = 64f, Range = 40f,
                Skills = new[]
                {
                    new SignatureSkill("mon_abyss_bulwark", "黑铁震地斩", 1, "重盾震晕", "高举暗渊重盾获得38%护盾并嘲讽周围，挥剑震地造成150%冰暗伤害并眩晕1.2秒", 1.50f),
                }
            },
            new SpeciesTemplate
            {
                SpeciesId = 209, Body = BodyType.Behemoth, Element = ElementType.Fire, IsMonster = true, IsBossSpecies = true,
                CustomArtPath = "Art/Monsters/mon_209_wyrm_boss",
                StageNames = new[] { "裂渊棘甲魔龙" },
                ClanName = "星渊暗蚀军团·古魔", Lore = "盘踞在星渊最深处的棘甲古魔龙，浑身流淌着毁灭星辰的深渊暗焰。",
                BaseHp = 1080f, BaseAtk = 76f, AtkSpeed = 0.92f, MoveSpeed = 68f, Range = 64f,
                Skills = new[]
                {
                    new SignatureSkill("mon_wyrm_cataclysm", "裂渊魔龙灭世息", 1, "毁天暗焰", "咆哮喷吐横扫整片战场的深渊龙焰(全体205%烈焰重创+全体破甲4秒+灼烧)！", 2.05f),
                }
            },
        };

        public static SpeciesTemplate GetSpecies(int speciesId)
        {
            var extra = ContentRegistry.FindSpecies(speciesId);
            if (extra != null) return extra;
            foreach (var s in AllSpecies)
                if (s.SpeciesId == speciesId) return s;
            foreach (var m in AllMonsters)
                if (m.SpeciesId == speciesId) return m;
            return AllSpecies[0];
        }

        // ============ 战术装备库（每只精灵可携带 2 件装备，战败随精灵一并遗失！） ============
        public static readonly EquipTemplate[] AllEquips =
        {
            new EquipTemplate{ Id="wp_blade", Name="破军裂甲爪", Slot=EquipSlot.Weapon, Rarity=EquipRarity.Common, Desc="攻击+20%，普攻附带破甲25%", AtkPct=0.20f, SpecialEffect="armor_break", PriceGold=25 },
            new EquipTemplate{ Id="wp_vamp", Name="嗜血狂战刃", Slot=EquipSlot.Weapon, Rarity=EquipRarity.Common, Desc="攻击+15%，全能吸血+18%", AtkPct=0.15f, LifestealPct=0.18f, PriceGold=25 },
            new EquipTemplate{ Id="wp_haste", Name="疾风连击刃", Slot=EquipSlot.Weapon, Rarity=EquipRarity.Rare, Desc="攻速+26%，每第3次普攻额外连击1次！", SpdPct=0.26f, SpecialEffect="double_hit", PriceGold=45 },
            new EquipTemplate{ Id="wp_arc", Name="雷鸣电弧炮", Slot=EquipSlot.Weapon, Rarity=EquipRarity.Rare, Desc="攻击+18%，普攻45%概率弹射星弦闪电链！", AtkPct=0.18f, SpecialEffect="chain_arc", PriceGold=45 },
            new EquipTemplate{ Id="wp_exec", Name="死神断罪镰", Slot=EquipSlot.Weapon, Rarity=EquipRarity.Legend, Desc="攻击+25% 暴击+20%，对<30%血敌人造成1.75倍斩杀！", AtkPct=0.25f, CritChance=0.20f, SpecialEffect="execute", PriceGold=75 },

            new EquipTemplate{ Id="em_rage", Name="先驱怒火纹章", Slot=EquipSlot.Emblem, Rarity=EquipRarity.Common, Desc="开战直接获得+60怒气（抢先手必杀技神器！）", StartRage=60f, PriceGold=28 },
            new EquipTemplate{ Id="em_guard", Name="磐石重甲纹章", Slot=EquipSlot.Emblem, Rarity=EquipRarity.Common, Desc="生命+28%，受击反弹18%伤害并额外回8怒气！", HpPct=0.28f, SpecialEffect="thorns_rage", PriceGold=25 },
            new EquipTemplate{ Id="em_crit", Name="鹰眼狙击纹章", Slot=EquipSlot.Emblem, Rarity=EquipRarity.Rare, Desc="暴击率+28%，攻击+15%", AtkPct=0.15f, CritChance=0.28f, PriceGold=42 },
            new EquipTemplate{ Id="em_undying", Name="不灭凤凰纹章", Slot=EquipSlot.Emblem, Rarity=EquipRarity.Legend, Desc="生命+22%，首次濒死触发35%最大生命护盾并回40怒！", HpPct=0.22f, SpecialEffect="undying_shield", PriceGold=75 },
        };

        // ============ 8 大战场随机奇遇（每场战斗必随机触发 1 个！） ============
        public static readonly EncounterInfo[] AllEncounters =
        {
            new EncounterInfo{ Type=EncounterType.WildRookieIntrusion, Title="🐾 奇遇：稀有野生幼灵乱入！", RuleDesc="战场中闯入1只受惊的稀有野生幼灵！将其打至残血后点击【投掷捕捉胶囊】即可收服带回家培养！", RewardHint="可捕捉新精灵" },
            new EncounterInfo{ Type=EncounterType.FallenSpiritReunion, Title="👻 奇遇：深渊裂隙·宿命重逢！", RuleDesc="星渊裂隙开启！曾战败失落的旧宠（或闪光异种精英）现身战场，用胶囊净化即可将其收归麾下！", RewardHint="救赎旧宠 / 闪光异种" },
            new EncounterInfo{ Type=EncounterType.RageStorm, Title="⚡ 奇遇：怒焰风暴潮！", RuleDesc="阿卡迪亚元素风暴席卷棋盘——本场所有精灵怒气获取速度翻倍(200%)，必杀技满屏对轰！", RewardHint="星尘经验 +35%" },
            new EncounterInfo{ Type=EncounterType.MeteorTreasure, Title="💎 奇遇：星陨秘宝晶簇！", RuleDesc="敌阵中坠落一颗高价值星陨秘宝晶！获胜即可直接搜刮1件随机装备与额外进化晶核！", RewardHint="必掉装备 + 进化晶核" },
            new EncounterInfo{ Type=EncounterType.BloodMoon, Title="🩸 奇遇：血月死斗场！", RuleDesc="血月当空，全场所有精灵攻击力+35%且普攻附带22%吸血，极致暴力的快节奏搏杀！", RewardHint="星币掉落 +50%" },
            new EncounterInfo{ Type=EncounterType.ThunderJudgment, Title="🌩️ 奇遇：天罚落雷阵！", RuleDesc="雷云笼罩敌阵，每3.5秒降下天罚星雷随机劈击1名敌人，造成真伤并麻痹！", RewardHint="额外星尘与星币" },
            new EncounterInfo{ Type=EncounterType.EvolutionAltar, Title="🗿 奇遇：远古进化祭坛！", RuleDesc="战场坐落着远古氏族祭坛，本场获胜全队获得双倍经验星尘并额外+2颗进化晶核！", RewardHint="双倍星尘 + 2进化晶核" },
            new EncounterInfo{ Type=EncounterType.TwinResonance, Title="✨ 奇遇：双生星魂共鸣！", RuleDesc="双星交汇，我方任意精灵释放必杀技时，自动为另一名友军回复15%生命并充能28怒气！", RewardHint="全队战后回血 +25%" },
        };

        public static EncounterInfo GetEncounter(EncounterType t)
        {
            foreach (var e in AllEncounters)
                if (e.Type == t) return e;
            return AllEncounters[0];
        }
    }
}
