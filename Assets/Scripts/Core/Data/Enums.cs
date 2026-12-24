namespace XingXian.Core
{
    public enum ElementType
    {
        None = 0,
        Fire = 1,     // 烈焰
        Nature = 2,   // 森龙
        Ice = 3,      // 极寒
        Thunder = 4,  // 疾风·雷霆
        Light = 5,    // 圣灵
        Shadow = 6,   // 暗影
    }

    public static class ElementRules
    {
        public static string Name(ElementType e) => e switch
        {
            ElementType.None => "无",
            ElementType.Fire => "烈焰",
            ElementType.Nature => "森龙",
            ElementType.Ice => "极寒",
            ElementType.Thunder => "雷风",
            ElementType.Light => "圣灵",
            ElementType.Shadow => "暗影",
            _ => "无"
        };

        // 克制环: 烈焰 > 森龙 > 极寒 > 雷风 > 烈焰, 圣灵 <> 暗影 互克
        public static bool Counters(ElementType attacker, ElementType defender)
        {
            return (attacker, defender) switch
            {
                (ElementType.Fire, ElementType.Nature) => true,
                (ElementType.Nature, ElementType.Ice) => true,
                (ElementType.Ice, ElementType.Thunder) => true,
                (ElementType.Thunder, ElementType.Fire) => true,
                (ElementType.Light, ElementType.Shadow) => true,
                (ElementType.Shadow, ElementType.Light) => true,
                _ => false
            };
        }

        public static float DamageMultiplier(ElementType attacker, ElementType defender)
        {
            if (attacker == ElementType.None || defender == ElementType.None) return 1f;
            if (attacker == defender) return 0.92f;
            if (Counters(attacker, defender)) return 1.22f;
            if (Counters(defender, attacker)) return 0.85f;
            return 1f;
        }
    }

    // 六大核心精灵血脉（每个血脉均拥有 1阶幼年 → 2阶成长 → 3阶完全体 三套独立进化立绘！）
    public enum BodyType
    {
        Feather = 0,   // 飞翼氏族：风羽雏 → 疾风战隼 → 苍穹圣鹰
        Boulder = 1,   // 冰沁氏族：晶石仔 → 寒岩守卫 → 永冻泰坦
        Claw = 2,      // 火幻氏族：修烁 → 炽爪狼卫 → 休罗炎狼
        Aurora = 3,    // 圣灵氏族：星芒灵 → 圣辉骑士 → 约瑟星王
        Phantom = 4,   // 萨伦暗影：夜影灵 → 噬魂镰使 → 冥夜魔镰
        Behemoth = 5   // 龙脉氏族：翠鳞幼龙 → 苍岚飞龙 → 星穹龙皇
    }

    // 6×4 战术自走棋棋盘地形格（每关随机组合生成）
    public enum TerrainType
    {
        Normal = 0,       // 普通星砖
        EnergySpring = 1, // ⚡怒气星泉：开战直得+45怒气，每秒额外回4怒
        Magma = 2,        // 🔥熔岩裂隙：火系站上攻击+25%；非火系开战受灼烧但攻击附带火伤
        Bastion = 3,      // 🛡️远古圣台：开战获得35%最大生命护盾，减伤12%
        MistBrush = 4,    // 🌿迷雾晶林：闪避+22%，暴击率+20%
        RelicChest = 5    // 🎁星陨秘宝格：派精灵踩上并获胜，额外必掉稀有装备或进化晶核！
    }

    // 每局战斗必随机触发 1 个的【战场奇遇】（共 8 种）
    public enum EncounterType
    {
        WildRookieIntrusion = 0,  // 🐾 稀有野生幼灵乱入（战中可控血丢胶囊捕捉！）
        FallenSpiritReunion = 1,  // 👻 深渊重逢·旧宠救赎（若有阵亡旧宠则魔化乱入可救赎抓回，否则乱入闪光异种！）
        RageStorm = 2,            // ⚡ 怒焰风暴潮（全场怒气获取翻倍 200%，必杀技无限狂轰）
        MeteorTreasure = 3,       // 💎 星陨秘宝箱（敌阵刷出秘宝晶柱，击碎获胜额外掉神装+进化核）
        BloodMoon = 4,            // 🩸 血月狂热（全场攻击+35%，普攻附带22%吸血）
        ThunderJudgment = 5,      // 🌩️ 天罚落雷阵（每3.5秒天降星雷劈击随机敌军造成真伤与麻痹）
        EvolutionAltar = 6,       // 🗿 远古进化祭坛（获胜双倍星尘经验，并额外奖励2颗进化晶核）
        TwinResonance = 7         // ✨ 双生星魂共鸣（我方每次释放必杀技，为另一名友军回血15%并充能28怒气）
    }

    // 精灵个体性格（抓宠刷极品的养成点）
    public enum NatureType
    {
        Brave = 0,    // 勇猛：攻击+15%，移速-8%
        Hasty = 1,    // 急躁：开战+30怒气，生命-8%
        Adamant = 2,  // 刚毅：防御减伤+12%，暴击+15%
        Calm = 3,     // 沉着：最大生命+18%，开战获15%护盾
        Fierce = 4,   // 狂傲：专属技能伤害+24%
        Miracle = 5   // 天选：全属性+12%，开战+15怒气（稀有极品性格！）
    }

    // 六维属性（精灵种族值 × 个体天赋 × 加点 × 亲密度 × 装备词缀）
    public enum StatId { Hp = 0, Atk = 1, Def = 2, Spd = 3, Crit = 4, Focus = 5 }

    // 获取方式：野外捕捉 / 活动奖励 / 付费直购最终形态（只跳过养成，不额外加数值）
    public enum AcquireType { Wild = 0, Event = 1, Premium = 2 }

    public enum EquipSlot
    {
        Weapon = 0,   // 武装槽
        Emblem = 1    // 纹章槽（含战死伙伴留下的【英灵传承纹章】）
    }

    public enum EquipRarity
    {
        Common = 0,   // 精良（蓝）
        Rare = 1,     // 史诗（紫）
        Legend = 2,   // 传说 / 英灵遗物（金）
    }
}
