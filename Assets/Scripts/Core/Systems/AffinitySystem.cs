using System;

namespace XingXian.Core
{
    // ============ 亲密度模块：只能靠陪伴获得，不可购买，封顶 +8% 全属性 ============

    public static class AffinitySystem
    {
        public const int MaxLevel = 5;
        static readonly int[] Thresholds = { 0, 40, 120, 260, 480, 800 }; // 0..5 级所需累计经验

        public static int LevelOf(int xp)
        {
            int lv = 0;
            for (int i = 0; i < Thresholds.Length; i++) if (xp >= Thresholds[i]) lv = i;
            return Math.Min(lv, MaxLevel);
        }

        public static float StatMul(int level) => 1f + Math.Clamp(level, 0, MaxLevel) * 0.016f;

        public static int XpToNext(int xp)
        {
            int lv = LevelOf(xp);
            return lv >= MaxLevel ? 0 : Thresholds[lv + 1] - xp;
        }

        public static string Title(int level) => level switch
        {
            0 => "初识", 1 => "熟悉", 2 => "信赖", 3 => "默契", 4 => "羁绊", _ => "生死之交",
        };

        // 各等级解锁的非数值奖励，避免亲密度只是“数值膨胀”
        public static string Perk(int level) => level switch
        {
            1 => "解锁互动：喂食与梳理",
            2 => "解锁精灵个人小传章节",
            3 => "开战时 10% 概率“默契先手”：自带 25 怒气",
            4 => "濒死时 1 次“不愿倒下”：保留 1 点生命",
            5 => "解锁专属羁绊皮肤与终章对话",
            _ => "",
        };

        public enum Source { BattleTogether, Feed, Groom, StoryBeat, Victory }

        public static int Gain(Source s) => s switch
        {
            Source.BattleTogether => 4,
            Source.Victory => 3,
            Source.Feed => 6,
            Source.Groom => 3,
            Source.StoryBeat => 12,
            _ => 0,
        };

        // 同一精灵每天互动收益递减，防止刷
        public static int GainWithDailyCap(Source s, int doneToday)
        {
            int baseGain = Gain(s);
            if (s != Source.Feed && s != Source.Groom) return baseGain;
            return doneToday >= 3 ? 0 : baseGain;
        }
    }
}
