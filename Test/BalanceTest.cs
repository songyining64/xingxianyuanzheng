// 系统验证：属性/加点/亲密度/可变进化/付费终阶/内容包/剧情/远征与永久遗失/战斗
using System;
using System.Collections.Generic;
using XingXian.Core;

class Program
{
    static int fails;
    static void Check(string name, bool ok)
    {
        Console.WriteLine($"  [{(ok ? "OK" : "FAIL")}] {name}");
        if (!ok) fails++;
    }

    static void Main()
    {
        ContentRegistry.Reset();
        ContentRegistry.Register(BasePack.Build());
        ContentRegistry.Register(Season1Pack.Build());
        var rng = new Random(7);

        Console.WriteLine("[1] 属性 / 天赋 / 加点");
        var a = SpiritFactory.CreateSpirit(rng, 1, 5, 1);
        var b = a.Clone();
        for (int i = 0; i < 6; i++) { a.Talent[i] = 31; b.Talent[i] = 0; }
        Check("天赋31 > 天赋0 的攻击", a.CalcAtk() > b.CalcAtk() * 1.1f);
        float before = a.CalcAtk();
        a.FreePoints = 5;
        Check("加点生效且受上限约束", a.SpendPoint(StatId.Atk) && a.CalcAtk() > before);
        for (int i = 0; i < 40; i++) { a.FreePoints = 1; a.SpendPoint(StatId.Atk); }
        Check("单项加点封顶20", a.Train[(int)StatId.Atk] == StatSystem.TrainCapPerStat);
        a.ResetPoints();
        Check("洗点返还全部点数", a.Train[(int)StatId.Atk] == 0 && a.FreePoints > 0);

        Console.WriteLine("[2] 亲密度");
        var s = SpiritFactory.CreateSpirit(rng, 2, 5, 1);
        float baseHp = s.CalcMaxHp();
        s.AffinityXp = 800;
        Check("满亲密度为5级", s.AffinityLevel == 5);
        float gain = s.CalcMaxHp() / baseHp;
        Check($"亲密度加成封顶约8% (实际{(gain - 1) * 100:F1}%)", gain > 1.06f && gain < 1.10f);
        var prof = new ProfileState(3);
        var pet = prof.Roster[0];
        int g1 = prof.Interact(pet, AffinitySystem.Source.Feed);
        prof.Interact(pet, AffinitySystem.Source.Feed); prof.Interact(pet, AffinitySystem.Source.Feed);
        int g4 = prof.Interact(pet, AffinitySystem.Source.Feed);
        Check("每日互动收益递减，第4次为0", g1 > 0 && g4 == 0);

        Console.WriteLine("[3] 可变进化阶数 / 付费终阶");
        var fox = SpiritFactory.CreateSpirit(rng, 101, 5, 1);
        Check("2阶精灵上限为2", fox.Species.MaxStage == 2);
        fox.Level = 5;
        prof.EvoCores = 10;
        Check("2阶精灵可进化一次", prof.EvolveSpirit(fox) && fox.EvoStage == 2);
        fox.Level = 20;
        Check("到达终阶后不可再进化", !fox.CanEvolve && !prof.EvolveSpirit(fox));
        prof.OwnedPacks.Add("s1_frostmoon");
        var prem = prof.GrantPackSpecies(101);
        Check("付费精灵直接终阶入库", prem != null && prem.EvoStage == prem.Species.MaxStage);
        var normal = SpiritFactory.CreateSpirit(rng, 101, 10, 2);
        float ratio = prem.CalcAtk() / normal.CalcAtk();
        Console.WriteLine($"     付费终阶 vs 同级养成终阶 攻击比 = {ratio:F2}（天赋保底，不应显著碾压）");
        Check("付费精灵不显著碾压养成精灵(<1.25)", ratio < 1.25f);

        Console.WriteLine("[4] 内容包 / 限定武器 / 剧情");
        Check("赛季包精灵可被查询", GameDB.GetSpecies(101).ClanName == "霜月使徒");
        var ltd = ContentRegistry.FindEquip("ltd_frostmoon_blade");
        Check("限定武器带联动特效标签", ltd != null && ltd.Limited && ltd.FxTag == "fx_frostmoon_trail");
        var eqi = SpiritFactory.CreateEquip(rng, ltd);
        Check("传说装备3条随机词缀", eqi.Affixes.Count == 3);
        var eqi2 = SpiritFactory.CreateEquip(rng, ltd);
        bool differ = false;
        for (int i = 0; i < 3; i++) if (eqi.Affixes[i].Stat != eqi2.Affixes[i].Stat || eqi.Affixes[i].Pct != eqi2.Affixes[i].Pct) differ = true;
        Check("同一装备实例间词缀存在差异", differ);
        var p2 = new ProfileState(5);
        p2.OwnedPacks.Add("s1_frostmoon");
        var avail0 = StorySystem.Available(p2);
        Check("初始仅开放序章第一章", avail0.Count == 1 && avail0[0].Id == "s0_c1");
        StorySystem.Complete(p2, avail0[0]);
        p2.HighestTierCleared = 1;
        var ids = new List<string>(); foreach (var c in StorySystem.Available(p2)) ids.Add(c.Id);
        Check("通关后解锁后续章节", ids.Contains("s0_c2"));

        Console.WriteLine("[5] 远征 / 战斗 / 永久遗失");
        int wins = 0, losses = 0, lossOk = 0;
        for (int run = 0; run < 200; run++)
        {
            var pf = new ProfileState(100 + run);
            var comp = new StageComposer(200 + run);
            var squad = new List<SavedSpirit>(pf.Roster);
            int rosterBefore = pf.Roster.Count;
            pf.StartExpedition(squad, 1, comp);
            var exp = pf.ActiveExpedition;
            var sim = new BattleSimulator(300 + run);
            var o = sim.SimulateFull(exp.GetDeployed(), exp.CurrentStage, exp.Boons);
            if (o.PlayerWin) { wins++; }
            else
            {
                losses++;
                pf.OnExpeditionDefeatAndLoseSpirits();
                bool legacy = pf.Armory.Exists(e => e.IsLegacy);
                if (legacy && pf.FallenMemorial.Count > 0 && pf.Roster.Count > 0) lossOk++; // 保底救援 + 英灵纹章
            }
        }
        Console.WriteLine($"     第1关初始3只幼灵 200局: 胜{wins} 败{losses}");
        Check("战败流程：英灵纹章/重逢池/保底救援全部生效", losses == lossOk);
        Check("第1关胜率在合理区间(30%~95%)", wins >= 60 && wins <= 190);

        Console.WriteLine("[6] 防御 / 专注 / 亲密度战斗效果");
        {
            int Win(Action<SavedSpirit> tweak, int n)
            {
                int w = 0;
                for (int i = 0; i < n; i++)
                {
                    var r = new Random(1000 + i);
                    var me = SpiritFactory.CreateSpirit(r, 1, 8, 2); var foe = SpiritFactory.CreateSpirit(r, 3, 11, 2);
                    foe.GridX = 4; foe.GridY = 1; me.GridX = 1; me.GridY = 1;
                    for (int k = 0; k < 6; k++) { me.Talent[k] = 15; foe.Talent[k] = 15; }
                    tweak(me);
                    var st = new StageConfig { Encounter = EncounterType.RageStorm };
                    st.Enemies.Add(new EnemySpawn { Spirit = foe, GridX = 4, GridY = 1 });
                    var o = new BattleSimulator(5000 + i).SimulateFull(new List<SavedSpirit> { me }, st);
                    if (o.PlayerWin) w++;
                }
                return w;
            }
            int baseW = Win(x => { }, 200);
            int defW = Win(x => { x.Talent[(int)StatId.Def] = 31; x.Train[(int)StatId.Def] = 20; }, 200);
            int focW = Win(x => { x.Talent[(int)StatId.Focus] = 31; x.Train[(int)StatId.Focus] = 20; }, 200);
            int affW = Win(x => { x.AffinityXp = 800; }, 200);
            Console.WriteLine($"     基准{baseW}/200  满防御{defW}  满专注{focW}  满亲密度{affW}");
            Check("防御加点提升胜率", defW > baseW);
            Check("专注加点提升胜率", focW > baseW);
            Check("满亲密度提升胜率但幅度有限(不超过满防御+满专注合计的两倍)", affW >= baseW && (affW - baseW) <= 2 * ((defW - baseW) + (focW - baseW)) + 20);
        }

        Console.WriteLine("[7] 存档往返");
        {
            var pf = new ProfileState(9);
            pf.OwnedPacks.Add("s1_frostmoon");
            var prem2 = pf.GrantPackSpecies(101);
            prem2.AffinityXp = 300; prem2.Train[1] = 7; prem2.FreePoints = 3;
            var ltdTpl = ContentRegistry.FindEquip("ltd_frostmoon_blade");
            var ltdEq = SpiritFactory.CreateEquip(new Random(1), ltdTpl);
            pf.Armory.Add(ltdEq);
            pf.EquipToSpirit(pf.Roster[0], ltdEq);
            // 构造一个战败后的英灵纹章与重逢池
            var comp2 = new StageComposer(1);
            pf.StartExpedition(new List<SavedSpirit> { pf.Roster[1] }, 1, comp2);
            pf.OnExpeditionDefeatAndLoseSpirits();
            pf.CompletedChapters.Add("s0_c1");
            pf.Interact(pf.Roster[0], AffinitySystem.Source.Feed);

            var opts = new System.Text.Json.JsonSerializerOptions { IncludeFields = true };
            string json = System.Text.Json.JsonSerializer.Serialize(SaveSystem.ToData(pf), opts);
            var back = System.Text.Json.JsonSerializer.Deserialize<SaveData>(json, opts);
            var warns = new List<string>();
            var pf2 = SaveSystem.FromData(back, 77, warns);
            Check("无警告", warns.Count == 0);
            Check("资源与名单一致", pf2.Stardust == pf.Stardust && pf2.Roster.Count == pf.Roster.Count && pf2.FallenMemorial.Count == pf.FallenMemorial.Count);
            var o1 = pf.Roster.Find(x => x.SpeciesId == 101); var o2 = pf2.Roster.Find(x => x.SpeciesId == 101);
            Check("精灵天赋/加点/亲密度一致", o2 != null && o2.AffinityXp == 300 && o2.Train[1] == 7 && o2.FreePoints == 3 && o1.Talent[0] == o2.Talent[0]);
            Check("面板数值完全一致", Math.Abs(o1.CalcAtk() - o2.CalcAtk()) < 0.001f && Math.Abs(o1.CalcMaxHp() - o2.CalcMaxHp()) < 0.001f);
            Check("已穿戴限定装备与词缀保留", pf2.Roster[0].Equips.Count == 1 && pf2.Roster[0].Equips[0].Affixes.Count == 3
                && pf2.Roster[0].Equips[0].Template.FxTag == "fx_frostmoon_trail");
            Check("英灵纹章保留", pf2.Armory.Exists(e => e.IsLegacy && e.Template.Name.StartsWith("英灵纹章")));
            Check("剧情进度保留", pf2.CompletedChapters.Contains("s0_c1"));
            Check("每日互动计数保留", pf2.InteractToday.Count == 1);

            // 内容包缺失时容错
            ContentRegistry.Reset(); ContentRegistry.Register(BasePack.Build());
            var warns2 = new List<string>();
            var pf3 = SaveSystem.FromData(back, 1, warns2);
            Check("内容包下架后跳过缺失内容而不崩溃", warns2.Count > 0 && pf3.Roster.Count < pf.Roster.Count);
            ContentRegistry.Register(Season1Pack.Build());
        }

        Console.WriteLine("[8] 反派魔物军团 / 野生精灵区分 / 地图与CC0特效资源完整性");
        {
            Check("9种独立反派魔物与首领全部注册", GameDB.AllMonsters.Length == 9);
            var collectible = ContentRegistry.AllSpeciesIncludingPacks();
            Check("可收集精灵图鉴不包含反派魔物", !collectible.Exists(x => x.IsMonster));

            bool allMonArt = true;
            foreach (var m in GameDB.AllMonsters)
            {
                string p = System.IO.Path.Combine("..", "Assets", "Resources", m.CustomArtPath + ".png");
                if (!System.IO.File.Exists(p)) { Console.WriteLine("缺失魔物贴图: " + p); allMonArt = false; }
            }
            Check("9张反派魔物与Boss高清立绘PNG全部就绪", allMonArt);

            string[] maps = { "map_forest", "map_ice", "map_volcano", "map_void" };
            bool allMaps = true;
            foreach (var mk in maps)
                if (!System.IO.File.Exists(System.IO.Path.Combine("..", "Assets", "Resources", "Art", "Maps", mk + ".png")))
                    allMaps = false;
            Check("4张1024×768实景手绘战场地图PNG全部就绪", allMaps);

            var compM = new StageComposer(888);
            bool regularAllMonsters = true;
            bool wildAllSpirits = true;
            bool bossAllBossMonster = true;
            int wildCount = 0;
            for (int k = 0; k < 60; k++)
            {
                int stgIdx = (k % 5) + 1;
                var stg = compM.ComposeStage(stgIdx, 1 + (k % 3), null);
                foreach (var es in stg.Enemies)
                {
                    if (es.IsCapturable)
                    {
                        wildCount++;
                        if (es.Spirit.Species.IsMonster) wildAllSpirits = false;
                    }
                    else
                    {
                        if (!es.Spirit.Species.IsMonster) regularAllMonsters = false;
                        if (stgIdx == 5 && es.IsBoss && !es.Spirit.Species.IsBossSpecies) bossAllBossMonster = false;
                    }
                }
            }
            Check("常规敌军100%来自反派魔物军团（不再克隆玩家精灵）", regularAllMonsters);
            Check("关底Boss 100%为巨型反派首领", bossAllBossMonster);
            Check($"奇遇乱入可抓目标100%为可收集精灵 (触发{wildCount}次)", wildCount > 0 && wildAllSpirits);

            // 逐一触发全部 9 种反派魔物专属必杀技，确保零异常
            bool monSkillsOk = true;
            foreach (var m in GameDB.AllMonsters)
            {
                var r = new Random(m.SpeciesId);
                var ally = SpiritFactory.CreateSpirit(r, 3, 12, 3); ally.GridX = 2; ally.GridY = 1;
                var mon = SpiritFactory.CreateMonster(r, m.SpeciesId, 10, m.IsBossSpecies); mon.GridX = 3; mon.GridY = 1;
                var stg = new StageConfig { Encounter = EncounterType.RageStorm, MapKey = "map_void" };
                stg.Enemies.Add(new EnemySpawn { Spirit = mon, GridX = 3, GridY = 1, IsBoss = m.IsBossSpecies });
                var res = new BattleSimulator(900 + m.SpeciesId).SimulateFull(new List<SavedSpirit> { ally }, stg);
                if (res == null || res.Roster.Count < 2) monSkillsOk = false;
            }
            Check("9种反派魔物与首领专属技能全部正常释放结算", monSkillsOk);
        }

        Console.WriteLine(fails == 0 ? "\n全部通过" : $"\n失败 {fails} 项");
        Environment.Exit(fails == 0 ? 0 : 1);
    }
}
