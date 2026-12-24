using System;
using System.Collections.Generic;

namespace XingXian.Core
{
    // ============ 玩家基地长线养成仓库 + 5关随机组合远征状态 + 战败永久遗失带入精灵与装备 ============

    public class ExpeditionState
    {
        public int DifficultyTier = 1;
        public int CurrentStageIndex = 1;  // 1 ~ 5
        public StageConfig CurrentStage;

        // 本次带入远征的精灵小队（最多 6 只带出基地，每关最多上阵 4 只摆上 6×4 棋盘，一旦战败团灭将永久失去本次上阵/带入精灵与装备！）
        public List<SavedSpirit> Squad = new List<SavedSpirit>();
        public List<ExpeditionBoon> Boons = new List<ExpeditionBoon>();

        // 战利品暂存袋（通关或主动安全撤离带回星港；战败团灭则遗失大部分未结算晶核！）
        public int LootStardust;
        public int LootGold;
        public int LootEvoCores;
        public List<EquipInstance> LootEquips = new List<EquipInstance>();
        public List<SavedSpirit> CapturedSpirits = new List<SavedSpirit>();

        public bool HasBoon(string id) => Boons.Exists(b => b.Id == id);

        public List<SavedSpirit> GetDeployed()
        {
            var list = new List<SavedSpirit>();
            foreach (var s in Squad)
                if (s.Deployed && s.HpPct > 0f) list.Add(s);
            return list;
        }
    }

    public class ProfileState
    {
        readonly Random rng;

        // 基地永久养成资源
        public int Stardust = 90;      // 星尘经验（升级精灵）
        public int EvoCores = 3;       // 进化晶核（1阶→2阶→3阶突破进化！）
        public int Gold = 80;          // 星币（锻造装备、购买捕捉胶囊、招募新幼灵）
        public int Capsules = 4;       // 捕捉胶囊（奇遇战中抓稀有精灵！）
        public int HighestTierCleared = 0;
        public int TotalExpeditions = 0;

        // 基地永久精灵图鉴仓库 & 装备军械库
        public List<SavedSpirit> Roster = new List<SavedSpirit>();
        public List<EquipInstance> Armory = new List<EquipInstance>();
        public List<SavedSpirit> FallenMemorial = new List<SavedSpirit>(); // 战败牺牲的伙伴（深渊重逢奇遇可救赎！）
        public HashSet<int> UnlockedDex = new HashSet<int>();              // 已收集过的 SpeciesId 图鉴
        public HashSet<string> CompletedChapters = new HashSet<string>();  // 已完成的剧情章节
        public HashSet<string> OwnedPacks = new HashSet<string> { "base" };  // 已拥有的内容包（赛季通行/商店购买后加入）

        // 购买/领取内容包中的精灵：直接以最终形态入库
        public SavedSpirit GrantPackSpecies(int speciesId)
        {
            var sp = GameDB.GetSpecies(speciesId);
            if (!OwnedPacks.Contains(sp.PackId)) return null;
            var s = sp.Acquire == AcquireType.Premium
                ? SpiritFactory.CreateFinalForm(rng, speciesId)
                : SpiritFactory.CreateSpirit(rng, speciesId, 1, sp.StartStage);
            Roster.Add(s);
            UnlockedDex.Add(speciesId);
            return s;
        }

        // 陪伴互动：喜食 / 梗理，每日有收益上限
        public readonly Dictionary<string, int> InteractToday = new Dictionary<string, int>();
        public string InteractDay = "";
        public int Interact(SavedSpirit s, AffinitySystem.Source src)
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (InteractDay != today) { InteractToday.Clear(); InteractDay = today; }
            InteractToday.TryGetValue(s.Uid, out int done);
            int gain = AffinitySystem.GainWithDailyCap(src, done);
            if (gain > 0) { s.AffinityXp += gain; InteractToday[s.Uid] = done + 1; }
            return gain;
        }

        // 当前正在进行的远征（null 表示在星港基地整备培养）
        public ExpeditionState ActiveExpedition;
        public string LastNotice = "";

        public ProfileState(int seed = 42, bool initStarter = true)
        {
            rng = new Random(seed);
            if (initStarter) InitStarterRoster();
        }

        // 新档初始化：赠送《约瑟传说》式御三家 1阶幼年精灵 + 2件初始装备
        public void InitStarterRoster()
        {
            Roster.Clear();
            Armory.Clear();

            var s1 = SpiritFactory.CreateSpirit(rng, 1, level: 3, evoStage: 1); // 修烁（火狼幼崽）
            var s2 = SpiritFactory.CreateSpirit(rng, 2, level: 3, evoStage: 1); // 风羽雏（苍鹰幼雏）
            var s3 = SpiritFactory.CreateSpirit(rng, 3, level: 3, evoStage: 1); // 晶石仔（棱晶小卫）
            s1.GridX = 1; s1.GridY = 1;
            s2.GridX = 0; s2.GridY = 2;
            s3.GridX = 2; s3.GridY = 1;

            Roster.Add(s1);
            Roster.Add(s2);
            Roster.Add(s3);
            UnlockedDex.Add(1); UnlockedDex.Add(2); UnlockedDex.Add(3);

            // 赠送 2 件初始装备供玩家立刻体验配装
            Armory.Add(SpiritFactory.CreateEquip(rng, GameDB.AllEquips[5])); // 先驱怒火纹章(+60开场怒气)
            Armory.Add(SpiritFactory.CreateEquip(rng, GameDB.AllEquips[0])); // 破军裂甲爪
        }

        // ============ 基地养成操作（升级 / 三阶进化突破 / 3选1切技能 / 穿卸装备 / 锻造与补给） ============

        public bool LevelUpSpirit(SavedSpirit s)
        {
            if (s == null || s.Level >= 30) return false;
            int cost = s.UpgradeStardustCost;
            if (Stardust < cost) return false;
            Stardust -= cost;
            s.Level++;
            s.FreePoints += 2;
            LastNotice = $"{s.DisplayName} 升至 Lv.{s.Level}！{(s.CanEvolve ? "已满足进化条件，可点击【突破进化】！" : "")}";
            return true;
        }

        public bool EvolveSpirit(SavedSpirit s)
        {
            if (s == null || !s.CanEvolve) return false;
            int cost = s.EvolveCoreCost;
            if (EvoCores < cost) return false;
            EvoCores -= cost;
            string oldName = s.DisplayName;
            s.EvoStage++;
            s.SelectedSkillIndex = Math.Min(s.EvoStage - 1, s.Species.Skills.Length - 1);
            var newSkill = s.Species.Skills[s.SelectedSkillIndex];
            LastNotice = $"✦ 进化成功！【{oldName}】蜕变为 {s.EvoStage}阶【{s.DisplayName}】，解锁新专属技能《{newSkill.Name}》！";
            return true;
        }

        public bool SelectSkill(SavedSpirit s, int skillIdx)
        {
            if (s == null || skillIdx < 0 || skillIdx > 2) return false;
            if (skillIdx >= s.Species.Skills.Length) return false;
            if (s.Species.Skills[skillIdx].UnlockStage > s.EvoStage) return false; // 尚未进化到对应阶数
            s.SelectedSkillIndex = skillIdx;
            return true;
        }

        public bool EquipToSpirit(SavedSpirit s, EquipInstance eq)
        {
            if (s == null || eq == null || !Armory.Contains(eq)) return false;
            if (s.Equips.Count >= 2)
            {
                // 若满 2 件，优先替换同槽位装备
                int sameSlot = s.Equips.FindIndex(x => x.Template.Slot == eq.Template.Slot);
                int repIdx = sameSlot >= 0 ? sameSlot : 0;
                Armory.Add(s.Equips[repIdx]);
                s.Equips.RemoveAt(repIdx);
            }
            Armory.Remove(eq);
            s.Equips.Add(eq);
            return true;
        }

        public bool UnequipFromSpirit(SavedSpirit s, int slotIdx = -1)
        {
            if (s == null || s.Equips.Count == 0) return false;
            int idx = slotIdx >= 0 && slotIdx < s.Equips.Count ? slotIdx : s.Equips.Count - 1;
            var eq = s.Equips[idx];
            s.Equips.RemoveAt(idx);
            Armory.Add(eq);
            return true;
        }

        public bool BuyCapsule()
        {
            if (Gold < 15) return false;
            Gold -= 15;
            Capsules++;
            LastNotice = "购买了 1 枚【星能捕捉胶囊】！奇遇战中可将残血野生精灵收服。";
            return true;
        }

        public EquipInstance ForgeRandomEquip()
        {
            if (Gold < 35) return null;
            Gold -= 35;
            var eq = SpiritFactory.RollRandomEquip(rng, highTier: rng.NextDouble() < 0.45);
            Armory.Add(eq);
            LastNotice = $"锻造获得装备：【{eq.Template.Name}】（{eq.Template.Desc}）！";
            return eq;
        }

        public SavedSpirit RecruitRookie()
        {
            if (Gold < 45 || Roster.Count >= 16) return null;
            Gold -= 45;
            int spId = 1 + rng.Next(6); // 基础6大氏族1阶幼灵
            var sp = SpiritFactory.CreateSpirit(rng, spId, level: 1, evoStage: 1);
            Roster.Add(sp);
            UnlockedDex.Add(spId);
            LastNotice = $"招募了新的1阶幼灵：【{sp.DisplayName}】（性格：{NatureRules.Name(sp.Nature)}）！";
            return sp;
        }

        // ============ 开启 5 关随机组合探索 & 棋盘排兵布阵 ============

        public bool StartExpedition(List<SavedSpirit> chosenSquad, int tier, StageComposer composer)
        {
            if (chosenSquad == null || chosenSquad.Count == 0) return false;
            TotalExpeditions++;

            var exp = new ExpeditionState
            {
                DifficultyTier = Math.Max(1, tier),
                CurrentStageIndex = 1,
            };

            // 将带入精灵从基地移入远征小队（生死赌注开启！）
            int idx = 0;
            foreach (var s in chosenSquad)
            {
                if (!Roster.Contains(s)) continue;
                s.HpPct = 1f;
                s.Deployed = idx < 4; // 最多同时上场 4 只，其余为随队替补
                PlaceDefaultGrid(s, idx, exp.Squad);
                exp.Squad.Add(s);
                idx++;
            }
            foreach (var s in exp.Squad) Roster.Remove(s);

            exp.CurrentStage = composer.ComposeStage(1, exp.DifficultyTier, FallenMemorial);
            ActiveExpedition = exp;
            return true;
        }

        void PlaceDefaultGrid(SavedSpirit s, int idx, List<SavedSpirit> existing)
        {
            bool front = s.Species.Range < 70f;
            int prefX = front ? 2 : 0;
            int prefY = idx % 4;
            if (!IsCellOccupied(existing, prefX, prefY)) { s.GridX = prefX; s.GridY = prefY; return; }
            for (int x = 2; x >= 0; x--)
                for (int y = 0; y < 4; y++)
                    if (!IsCellOccupied(existing, x, y)) { s.GridX = x; s.GridY = y; return; }
        }

        bool IsCellOccupied(List<SavedSpirit> squad, int gx, int gy)
        {
            foreach (var o in squad)
                if (o.Deployed && o.GridX == gx && o.GridY == gy) return true;
            return false;
        }

        // 战前棋盘布阵：将选中的小队精灵摆放到左半棋盘 (0..2, 0..3)，若目标格已有友军则互换位置！
        public bool MoveSpiritToCell(SavedSpirit s, int gx, int gy)
        {
            var exp = ActiveExpedition;
            if (exp == null || s == null || gx < 0 || gx > 2 || gy < 0 || gy > 3) return false;

            SavedSpirit occupant = null;
            foreach (var other in exp.Squad)
                if (other != s && other.Deployed && other.GridX == gx && other.GridY == gy)
                {
                    occupant = other;
                    break;
                }

            if (occupant != null)
            {
                if (s.Deployed)
                {
                    occupant.GridX = s.GridX;
                    occupant.GridY = s.GridY;
                }
                else
                {
                    occupant.Deployed = false;
                    s.Deployed = true;
                }
                s.GridX = gx; s.GridY = gy;
                return true;
            }

            if (!s.Deployed)
            {
                if (exp.GetDeployed().Count >= 4) return false; // 场上最多4只
                s.Deployed = true;
            }
            s.GridX = gx; s.GridY = gy;
            return true;
        }

        public void ToggleBenchSpirit(SavedSpirit s)
        {
            var exp = ActiveExpedition;
            if (exp == null || s == null) return;
            if (s.Deployed)
            {
                if (exp.GetDeployed().Count <= 1) return; // 至少留1只在场上
                s.Deployed = false;
            }
            else if (exp.GetDeployed().Count < 4)
            {
                for (int x = 2; x >= 0; x--)
                    for (int y = 0; y < 4; y++)
                        if (!IsCellOccupied(exp.Squad, x, y))
                        {
                            s.GridX = x; s.GridY = y; s.Deployed = true;
                            return;
                        }
            }
        }

        // ============ 战斗结算：胜利搜刮 / 安全撤离 / ⚠️战败永久失去带入精灵与装备！ ============

        public void OnStageVictory(StageConfig stage, bool stoodOnRelicTile, SavedSpirit capturedInBattle)
        {
            var exp = ActiveExpedition;
            if (exp == null) return;

            float lootMul = exp.HasBoon("rich_loot") ? 1.45f : 1.0f;
            exp.LootStardust += (int)Math.Round(stage.RewardStardust * lootMul);
            exp.LootGold += (int)Math.Round(stage.RewardGold * lootMul);
            exp.LootEvoCores += stage.RewardEvoCores;

            foreach (var s in exp.GetDeployed())
            {
                s.BattlesWon++;
                s.AffinityXp += AffinitySystem.Gain(AffinitySystem.Source.BattleTogether) + AffinitySystem.Gain(AffinitySystem.Source.Victory);
            }

            // 奇遇或秘宝地形格额外掉落装备与晶核！
            if (stoodOnRelicTile || stage.Encounter == EncounterType.MeteorTreasure || stage.StageIndex >= 5 || rng.NextDouble() < 0.40)
            {
                exp.LootEquips.Add(SpiritFactory.RollRandomEquip(rng, highTier: stage.StageIndex >= 4));
                if (stoodOnRelicTile) exp.LootEvoCores += 1;
            }

            if (stage.Encounter == EncounterType.TwinResonance)
            {
                foreach (var s in exp.Squad) s.HpPct = Math.Min(1f, s.HpPct + 0.25f);
            }

            if (capturedInBattle != null)
            {
                capturedInBattle.HpPct = 1f;
                capturedInBattle.Deployed = false;
                exp.CapturedSpirits.Add(capturedInBattle);
                UnlockedDex.Add(capturedInBattle.SpeciesId);
                // 若是深渊重逢救赎的旧宠，从失落名单移除！
                FallenMemorial.RemoveAll(f => f.Uid == capturedInBattle.Uid || f.DisplayName == capturedInBattle.DisplayName);
            }
        }

        // 通关或中途见好就收【安全撤离】：带入精灵 + 新抓到的精灵 + 全部培养资源安全入库！
        public string ExtractSafely(bool fullClear)
        {
            var exp = ActiveExpedition;
            if (exp == null) return "";

            if (fullClear)
            {
                exp.LootEvoCores += 2;
                exp.LootStardust += 45 * exp.DifficultyTier;
                HighestTierCleared = Math.Max(HighestTierCleared, exp.DifficultyTier);
            }

            Stardust += exp.LootStardust;
            Gold += exp.LootGold;
            EvoCores += exp.LootEvoCores;
            Armory.AddRange(exp.LootEquips);

            foreach (var s in exp.Squad) { s.HpPct = 1f; Roster.Add(s); }
            foreach (var c in exp.CapturedSpirits) { c.HpPct = 1f; Roster.Add(c); }

            string summary = $"{(fullClear ? "★ 远征完美通关！" : "安全撤离星港！")} 带回：星尘+{exp.LootStardust}  进化晶核+{exp.LootEvoCores}  星币+{exp.LootGold}  装备+{exp.LootEquips.Count}件"
                + (exp.CapturedSpirits.Count > 0 ? $"  新收服精灵+{exp.CapturedSpirits.Count}只！" : "");

            ActiveExpedition = null;
            LastNotice = summary;
            return summary;
        }

        // ⚠️ 战斗失败（团灭）：严格永久失去本次带入出战的精灵及其身上装备！
        // 同时凝结【英灵传承纹章】并记入深渊重逢池；若仓库空了则发放保底救援幼灵防死档。
        public string OnExpeditionDefeatAndLoseSpirits()
        {
            var exp = ActiveExpedition;
            if (exp == null) return "";

            var lostNames = new List<string>();
            int lostEquipCount = 0;

            foreach (var s in exp.Squad)
            {
                lostNames.Add($"{s.DisplayName}(Lv.{s.Level})");
                lostEquipCount += s.Equips.Count;
                s.Equips.Clear(); // 身上携带的装备随战败一并遗失！

                // 化作一枚专属【英灵传承纹章】留给后辈，并进入深渊重逢可救赎池
                Armory.Add(SpiritFactory.CreateLegacyEmblem(s));
                if (FallenMemorial.Count < 8) FallenMemorial.Insert(0, s);
            }

            // 保留已打过关卡30%的基础残余星尘
            int salvageDust = exp.LootStardust / 3;
            Stardust += salvageDust;

            ActiveExpedition = null;

            string rescueMsg = "";
            if (Roster.Count == 0)
            {
                // 保底救援机制：仓库归零时星港紧急支援 2 只新 1 阶幼灵 + 2 枚胶囊，绝不卡死
                var r1 = SpiritFactory.CreateSpirit(rng, 1 + rng.Next(3), level: 2, evoStage: 1);
                var r2 = SpiritFactory.CreateSpirit(rng, 4 + rng.Next(3), level: 2, evoStage: 1);
                Roster.Add(r1);
                Roster.Add(r2);
                Capsules = Math.Max(Capsules, 2);
                rescueMsg = $"\n【星港紧急救援】协会为你支援了新幼灵【{r1.DisplayName}】与【{r2.DisplayName}】！";
            }

            string msg = $"战败团灭！永久失去了带入的精灵：{string.Join("、", lostNames)}"
                + (lostEquipCount > 0 ? $" 及携带的 {lostEquipCount} 件装备" : "")
                + $"。\n它们最后的星魂凝结成了【英灵纹章】存入军械库（未来在【深渊重逢】奇遇中有机会将它们救赎抓回！）。{rescueMsg}";

            LastNotice = msg;
            return msg;
        }
    }
}
