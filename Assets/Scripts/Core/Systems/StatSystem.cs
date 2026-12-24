using System;

namespace XingXian.Core
{
    // ============ 属性模块：六维种族值 + 个体天赋(0~31) + 加点(每项≤20) ============

    public class StatBlock
    {
        public readonly float[] V = new float[6];
        public StatBlock(float hp, float atk, float def, float spd, float crit, float focus)
        {
            V[0] = hp; V[1] = atk; V[2] = def; V[3] = spd; V[4] = crit; V[5] = focus;
        }
        public float this[StatId s] => V[(int)s];

        public static StatBlock ForBody(BodyType b) => b switch
        {
            BodyType.Claw => new StatBlock(0.95f, 1.12f, 0.95f, 1.05f, 1.10f, 1.00f),
            BodyType.Feather => new StatBlock(0.90f, 1.00f, 0.90f, 1.15f, 1.12f, 1.05f),
            BodyType.Boulder => new StatBlock(1.20f, 0.90f, 1.20f, 0.85f, 0.90f, 0.95f),
            BodyType.Aurora => new StatBlock(0.95f, 1.05f, 1.00f, 1.00f, 1.00f, 1.15f),
            BodyType.Phantom => new StatBlock(0.90f, 1.10f, 0.90f, 1.10f, 1.15f, 1.00f),
            BodyType.Behemoth => new StatBlock(1.15f, 1.08f, 1.10f, 0.90f, 0.95f, 0.95f),
            _ => new StatBlock(1, 1, 1, 1, 1, 1),
        };
    }

    // 装备随机词缀：同一件装备每个实例都不一样
    public class EquipAffix
    {
        public StatId Stat;
        public float Pct;
    }

    public static class StatSystem
    {
        public const int Count = 6;
        public const int TalentMax = 31;
        public const int TrainCapPerStat = 20;
        public static readonly string[] Names = { "生命", "攻击", "防御", "速度", "暴击", "专注" };

        public static string Name(StatId s) => Names[(int)s];
        public static float TalentMul(int t) => 1f + Math.Clamp(t, 0, TalentMax) / (float)TalentMax * 0.18f;
        public static float TrainMul(int pts) => 1f + Math.Clamp(pts, 0, TrainCapPerStat) * 0.012f;

        // 天赋星级 1~5（捕捉时一眼看出极品）
        public static int TalentStars(int[] talent)
        {
            float avg = 0; foreach (var t in talent) avg += t;
            avg /= talent.Length;
            return avg >= 25 ? 5 : avg >= 20 ? 4 : avg >= 15 ? 3 : avg >= 10 ? 2 : 1;
        }

        public static int[] RollTalent(Random rng, bool shiny)
        {
            var t = new int[Count];
            for (int i = 0; i < Count; i++)
            {
                int v = rng.Next(0, TalentMax + 1);
                t[i] = shiny ? Math.Max(v, 14) : v; // 异色保底
            }
            return t;
        }

        public static EquipAffix RollAffix(Random rng, bool high)
        {
            float lo = high ? 0.06f : 0.03f, hi = high ? 0.11f : 0.06f;
            return new EquipAffix
            {
                Stat = (StatId)rng.Next(Count),
                Pct = (float)Math.Round(lo + rng.NextDouble() * (hi - lo), 3),
            };
        }
    }
}
