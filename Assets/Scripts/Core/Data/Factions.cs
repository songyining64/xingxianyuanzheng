using System;
using System.Collections.Generic;

namespace XingXian.Core
{
    // ============ 远征局内肉鸽三选一星魂祝福（每次过关三选一，单次5关远征内叠加！） ============

    public class ExpeditionBoon
    {
        public string Id;
        public string Name;
        public string Desc;

        public ExpeditionBoon(string id, string name, string desc)
        {
            Id = id; Name = name; Desc = desc;
        }
    }

    public static class BoonDB
    {
        public static readonly ExpeditionBoon[] All =
        {
            new ExpeditionBoon("rage_start", "怒火先机", "本趟远征我方全体开战额外 +35 怒气"),
            new ExpeditionBoon("partner_bolt", "双灵羁绊强化", "相邻站位搭档协同率翻倍，释放必杀时发射2枚合击追击弹"),
            new ExpeditionBoon("kill_heal", "凯旋嗜血", "我方任意精灵完成击杀时，立即回复30%生命并+35怒气"),
            new ExpeditionBoon("shield_fort", "星晶护甲", "我方全体开战获得30%最大生命护盾，受到伤害-12%"),
            new ExpeditionBoon("ult_echo", "必杀回响", "释放携带技能后有45%概率立即返还50点怒气！"),
            new ExpeditionBoon("arc_storm", "星弦雷暴", "我方全体普攻35%概率弹射一道星弦闪电链"),
            new ExpeditionBoon("exec_edge", "处决锋芒", "对生命低于35%的敌军造成的伤害提升45%"),
            new ExpeditionBoon("rich_loot", "星际寻宝猎人", "后续每关获得的星尘经验、星币与晶核提升 +45%，立刻获赠1枚捕捉胶囊！"),
        };

        public static List<ExpeditionBoon> RollChoices(Random rng, List<ExpeditionBoon> owned, int count = 3)
        {
            var pool = new List<ExpeditionBoon>();
            foreach (var b in All)
                if (owned == null || !owned.Exists(x => x.Id == b.Id))
                    pool.Add(b);
            if (pool.Count == 0) pool.AddRange(All);
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }
            return pool.GetRange(0, Math.Min(count, pool.Count));
        }

        // 计算场上小队的属性氏族羁绊描述
        public static string DescribeTeamSynergy(List<SavedSpirit> deployed, out int pairCount, out ElementType dominantElem, out int elemCount)
        {
            pairCount = 0;
            dominantElem = ElementType.None;
            elemCount = 0;
            if (deployed == null || deployed.Count == 0) return "未部署出战精灵";

            // 统计相邻“双灵协战搭档”对数（曼哈顿距离==1）
            for (int i = 0; i < deployed.Count; i++)
                for (int j = i + 1; j < deployed.Count; j++)
                    if (Math.Abs(deployed[i].GridX - deployed[j].GridX) + Math.Abs(deployed[i].GridY - deployed[j].GridY) == 1)
                        pairCount++;

            var counts = new Dictionary<ElementType, int>();
            foreach (var s in deployed)
            {
                var el = s.Species.Element;
                counts.TryGetValue(el, out int c);
                counts[el] = c + 1;
                if (counts[el] > elemCount) { elemCount = counts[el]; dominantElem = el; }
            }

            string syn = pairCount > 0 ? $"✦双灵协战×{pairCount}对(回怒+22%·合击追弹)  " : "提示：相邻摆棋可激活【双灵协战】  ";
            if (elemCount >= 2)
                syn += $"✦{ElementRules.Name(dominantElem)}共鸣×{elemCount}(全队攻血+{elemCount * 8}%)";
            return syn;
        }
    }
}
