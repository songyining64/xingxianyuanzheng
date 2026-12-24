using System.Collections.Generic;
using UnityEngine;
using XingXian.Core;

namespace XingXian.Game
{
    // ============ 游戏主控制器 v3：内容包注册 + 本地原子存档 + 六维加点/亲密度/剧情/赛季 + 6×4战术自走棋 ============

    public enum GameState
    {
        Title,          // 主标题（继续存档 / 新开存档）
        Hub,            // 星港养成基地（升级/进化/六维加点/亲密度互动/3选1配招/双槽装备/剧情/赛季）
        TacticalPrep,   // 随机关卡战前 6×4 地形棋盘布阵与临场切招
        Battle,         // 实时步进自走棋（支持实时投掷捕捉胶囊、紧急撤退、限定联动武器特效）
        StageVictory,   // 单关胜利 & 远征星魂三选一 & 继续/安全撤离
        ExpeditionEnd   // 远征通关凯旋 / 战败永久遗失与英灵纹章结算
    }

    public enum HubTab
    {
        Loadout = 0,    // 技能(3选1) & 双槽装备 & 基地补给
        Stats = 1,      // 六维天赋 & 自由加点 / 洗点
        Affinity = 2    // 亲密度陪伴互动(喂食/梳理) & 精灵小传
    }

    public class GameController : MonoBehaviour
    {
        public static GameController I;

        public GameState State { get; private set; } = GameState.Title;
        public HubTab CurrentHubTab = HubTab.Loadout;

        public ProfileState Profile;
        public StageComposer Composer;
        public BattleSimulator ActiveSim;
        public BattleOutcome LastOutcome;

        public SavedSpirit SelectedHubSpirit;
        public HashSet<string> SelectedForExpedition = new HashSet<string>();
        public int SelectedDifficultyTier = 1;
        public SavedSpirit SelectedPrepSpirit;

        public List<ExpeditionBoon> PendingBoons;
        public string EndSummaryText = "";
        public bool LastEndWasVictory;
        public bool TriggerEvolveFlash;
        public string LiveBattleToast = "";
        public bool LoadedFromDisk;

        public System.Action OnStateChanged;

        [System.Runtime.InteropServices.DllImport("XingXianWindowCenter")]
        static extern void XingXianCenterWindow();

        float centerTimer;
        int centerCount;

        void Awake()
        {
            I = this;
            Screen.fullScreenMode = FullScreenMode.Windowed;

            // 注册基础内容包与第1赛季内容包（后续每季仅需在此多注册一个 Pack！）
            ContentRegistry.Reset();
            ContentRegistry.Register(BasePack.Build());
            ContentRegistry.Register(Season1Pack.Build());

            int seed = System.Environment.TickCount;
            Composer = new StageComposer(seed);
            GameAudio.Init();

            if (SaveStorage.TryLoad(seed, out var loaded, out var warns))
            {
                Profile = loaded;
                LoadedFromDisk = true;
                if (warns.Count > 0)
                    Profile.LastNotice = string.Join("；", warns);
            }
            else
            {
                Profile = new ProfileState(seed);
                LoadedFromDisk = false;
                SaveNow();
            }

            RefreshDefaultHubSelection();
        }

        void Update()
        {
            if (centerCount < 120)
            {
                centerTimer += Time.deltaTime;
                if (centerTimer >= 0.5f)
                {
                    centerTimer = 0;
                    centerCount++;
                    Screen.fullScreenMode = FullScreenMode.Windowed;
                    try { XingXianCenterWindow(); } catch { }
                }
            }
        }

        void OnApplicationPause(bool pause)
        {
            if (pause && Profile?.ActiveExpedition == null) SaveNow();
        }

        void OnApplicationQuit()
        {
            if (Profile?.ActiveExpedition == null) SaveNow();
        }

        public void SaveNow()
        {
            if (Profile != null && Profile.ActiveExpedition == null)
            {
                SaveStorage.Save(Profile);
                LoadedFromDisk = true;
            }
        }

        public void StartFreshNewGame()
        {
            SaveStorage.DeleteSave();
            int seed = System.Environment.TickCount;
            Profile = new ProfileState(seed);
            Composer = new StageComposer(seed);
            SelectedForExpedition.Clear();
            SelectedHubSpirit = null;
            RefreshDefaultHubSelection();
            SaveNow();
            GameAudio.Play(GameAudio.Star);
            SetState(GameState.Hub);
        }

        public void SetState(GameState s)
        {
            State = s;
            OnStateChanged?.Invoke();
        }

        public void SetHubTab(HubTab tab)
        {
            CurrentHubTab = tab;
            GameAudio.Play(GameAudio.Click);
            OnStateChanged?.Invoke();
        }

        public void EnterHub()
        {
            RefreshDefaultHubSelection();
            SaveNow();
            SetState(GameState.Hub);
        }

        void RefreshDefaultHubSelection()
        {
            if (Profile.Roster.Count > 0 && (SelectedHubSpirit == null || !Profile.Roster.Contains(SelectedHubSpirit)))
                SelectedHubSpirit = Profile.Roster[0];

            SelectedForExpedition.RemoveWhere(uid => !Profile.Roster.Exists(s => s.Uid == uid));
            if (SelectedForExpedition.Count == 0)
            {
                for (int i = 0; i < Profile.Roster.Count && i < 3; i++)
                    SelectedForExpedition.Add(Profile.Roster[i].Uid);
            }
        }

        // ============ 星港养成 / 六维加点 / 亲密度 / 剧情 / 赛季包操作 ============

        public void SelectHubSpirit(SavedSpirit s)
        {
            SelectedHubSpirit = s;
            OnStateChanged?.Invoke();
        }

        public void ToggleExpeditionMember(SavedSpirit s)
        {
            if (s == null) return;
            if (SelectedForExpedition.Contains(s.Uid))
                SelectedForExpedition.Remove(s.Uid);
            else if (SelectedForExpedition.Count < 5)
                SelectedForExpedition.Add(s.Uid);
            OnStateChanged?.Invoke();
        }

        public void DoLevelUp()
        {
            if (Profile.LevelUpSpirit(SelectedHubSpirit))
            {
                SaveNow();
                GameAudio.Play(GameAudio.Buy);
                OnStateChanged?.Invoke();
            }
            else GameAudio.Play(GameAudio.Error);
        }

        public void DoEvolve()
        {
            if (Profile.EvolveSpirit(SelectedHubSpirit))
            {
                TriggerEvolveFlash = true;
                SaveNow();
                GameAudio.Play(GameAudio.Star);
                OnStateChanged?.Invoke();
            }
            else GameAudio.Play(GameAudio.Error);
        }

        public void DoSpendStatPoint(StatId st)
        {
            if (SelectedHubSpirit != null && SelectedHubSpirit.SpendPoint(st))
            {
                Profile.LastNotice = $"{SelectedHubSpirit.DisplayName} 强化了【{StatSystem.Name(st)}】（当前+{SelectedHubSpirit.Train[(int)st]}/{StatSystem.TrainCapPerStat}）！";
                SaveNow();
                GameAudio.Play(GameAudio.Buy);
                OnStateChanged?.Invoke();
            }
            else GameAudio.Play(GameAudio.Error);
        }

        public void DoResetStatPoints()
        {
            if (SelectedHubSpirit == null) return;
            SelectedHubSpirit.ResetPoints();
            Profile.LastNotice = $"{SelectedHubSpirit.DisplayName} 已重置全部训练加点，返还自由点数 {SelectedHubSpirit.FreePoints} 点。";
            SaveNow();
            GameAudio.Play(GameAudio.Click);
            OnStateChanged?.Invoke();
        }

        public void DoInteractAffinity(AffinitySystem.Source src)
        {
            var s = SelectedHubSpirit;
            if (s == null) return;
            int oldLv = s.AffinityLevel;
            int gain = Profile.Interact(s, src);
            if (gain > 0)
            {
                string act = src == AffinitySystem.Source.Feed ? "喂食了星芒灵果" : "轻柔梳理了毛发/羽翼";
                int newLv = s.AffinityLevel;
                Profile.LastNotice = newLv > oldLv
                    ? $"♥ 亲密度升级！{s.DisplayName} 达到 Lv.{newLv}【{AffinitySystem.Title(newLv)}】—— {AffinitySystem.Perk(newLv)}"
                    : $"你为 {s.DisplayName} {act}，它亲昵地蹭了蹭你（亲密度 +{gain}）！";
                SaveNow();
                GameAudio.Play(newLv > oldLv ? GameAudio.Star : GameAudio.Buy);
            }
            else
            {
                Profile.LastNotice = $"今天和 {s.DisplayName} 的日常互动已达上限（3/3），带它并肩出战或推进剧情也能提升亲密度！";
                GameAudio.Play(GameAudio.Error);
            }
            OnStateChanged?.Invoke();
        }

        public string DoCompleteStory(StoryChapter ch)
        {
            string msg = StorySystem.Complete(Profile, ch);
            if (!string.IsNullOrEmpty(msg))
            {
                Profile.LastNotice = msg;
                SaveNow();
                GameAudio.Play(GameAudio.Star);
                OnStateChanged?.Invoke();
            }
            return msg;
        }

        public void DoUnlockSeasonPack(string packId)
        {
            Profile.OwnedPacks.Add(packId);
            Profile.LastNotice = $"已激活赛季通行内容包【{packId}】！现在可领取该赛季限定/终阶精灵与推进赛季剧情。";
            SaveNow();
            GameAudio.Play(GameAudio.Star);
            OnStateChanged?.Invoke();
        }

        public void DoClaimPackSpecies(int speciesId)
        {
            var sp = GameDB.GetSpecies(speciesId);
            if (!Profile.OwnedPacks.Contains(sp.PackId))
                Profile.OwnedPacks.Add(sp.PackId);

            if (Profile.Roster.Count >= 16)
            {
                Profile.LastNotice = "星港精灵舱已满（16/16）！";
                GameAudio.Play(GameAudio.Error);
                OnStateChanged?.Invoke();
                return;
            }

            var created = Profile.GrantPackSpecies(speciesId);
            if (created != null)
            {
                SelectedHubSpirit = created;
                Profile.LastNotice = sp.Acquire == AcquireType.Premium
                    ? $"✦ 直购终阶精灵【{created.DisplayName}】(Lv.{created.Level} · {created.EvoStage}阶最终形态) 已加入你的战队！（跳过养成，公平数值）"
                    : $"✦ 赛季活动精灵【{created.DisplayName}】已加入星港仓库！";
                SaveNow();
                GameAudio.Play(GameAudio.Star);
                OnStateChanged?.Invoke();
            }
        }

        public void DoSelectSkill(SavedSpirit s, int idx)
        {
            if (Profile.SelectSkill(s, idx))
            {
                if (State == GameState.Hub) SaveNow();
                GameAudio.Play(GameAudio.Click);
                OnStateChanged?.Invoke();
            }
            else GameAudio.Play(GameAudio.Error);
        }

        public void DoEquip(EquipInstance eq)
        {
            var target = State == GameState.TacticalPrep ? SelectedPrepSpirit : SelectedHubSpirit;
            if (Profile.EquipToSpirit(target, eq))
            {
                if (State == GameState.Hub) SaveNow();
                GameAudio.Play(GameAudio.Buy);
                OnStateChanged?.Invoke();
            }
            else GameAudio.Play(GameAudio.Error);
        }

        public void DoUnequip(SavedSpirit s, int slotIdx)
        {
            if (Profile.UnequipFromSpirit(s, slotIdx))
            {
                if (State == GameState.Hub) SaveNow();
                GameAudio.Play(GameAudio.Click);
                OnStateChanged?.Invoke();
            }
        }

        public void DoBuyCapsule()
        {
            if (Profile.BuyCapsule()) { SaveNow(); GameAudio.Play(GameAudio.Buy); OnStateChanged?.Invoke(); }
            else GameAudio.Play(GameAudio.Error);
        }

        public void DoForgeEquip()
        {
            if (Profile.ForgeRandomEquip() != null) { SaveNow(); GameAudio.Play(GameAudio.Star); OnStateChanged?.Invoke(); }
            else GameAudio.Play(GameAudio.Error);
        }

        public void DoRecruitRookie()
        {
            var sp = Profile.RecruitRookie();
            if (sp != null)
            {
                SelectedHubSpirit = sp;
                SaveNow();
                GameAudio.Play(GameAudio.Star);
                OnStateChanged?.Invoke();
            }
            else GameAudio.Play(GameAudio.Error);
        }

        // ============ 开启远征 & 6×4 战前排阵配招 ============

        public void LaunchExpedition()
        {
            var chosen = new List<SavedSpirit>();
            foreach (var s in Profile.Roster)
                if (SelectedForExpedition.Contains(s.Uid)) chosen.Add(s);

            if (chosen.Count == 0 && Profile.Roster.Count > 0)
                chosen.Add(Profile.Roster[0]);

            if (!Profile.StartExpedition(chosen, SelectedDifficultyTier, Composer))
            {
                GameAudio.Play(GameAudio.Error);
                return;
            }

            SelectedPrepSpirit = Profile.ActiveExpedition.Squad[0];
            GameAudio.Play(GameAudio.Cast);
            SetState(GameState.TacticalPrep);
        }

        public void ClickPlayerGridCell(int gx, int gy)
        {
            var exp = Profile.ActiveExpedition;
            if (exp == null) return;

            SavedSpirit onCell = exp.Squad.Find(s => s.Deployed && s.GridX == gx && s.GridY == gy);
            if (SelectedPrepSpirit == null && onCell != null)
            {
                SelectedPrepSpirit = onCell;
                OnStateChanged?.Invoke();
                return;
            }
            if (SelectedPrepSpirit != null)
            {
                if (onCell != SelectedPrepSpirit)
                    Profile.MoveSpiritToCell(SelectedPrepSpirit, gx, gy);
                GameAudio.Play(GameAudio.Click);
                OnStateChanged?.Invoke();
            }
        }

        public void SelectPrepSquadMember(SavedSpirit s)
        {
            SelectedPrepSpirit = s;
            OnStateChanged?.Invoke();
        }

        public void TogglePrepDeploy(SavedSpirit s)
        {
            Profile.ToggleBenchSpirit(s);
            SelectedPrepSpirit = s;
            OnStateChanged?.Invoke();
        }

        // ============ 开启实时战斗 / 战中丢胶囊抓宠 / 紧急撤退 ============

        public void StartStageBattle()
        {
            var exp = Profile.ActiveExpedition;
            if (exp == null) return;
            var deployed = exp.GetDeployed();
            if (deployed.Count == 0) { GameAudio.Play(GameAudio.Error); return; }

            LiveBattleToast = GameDB.GetEncounter(exp.CurrentStage.Encounter).Title;
            ActiveSim = new BattleSimulator(System.Environment.TickCount);
            ActiveSim.SetupBattle(deployed, exp.CurrentStage, exp.Boons);
            GameAudio.Play(GameAudio.Attack);
            SetState(GameState.Battle);
        }

        public bool TryThrowCapsuleInBattle(out Vector3 targetWorldPos)
        {
            targetWorldPos = Vector3.zero;
            if (ActiveSim == null || ActiveSim.IsFinished) return false;
            if (Profile.Capsules <= 0)
            {
                LiveBattleToast = "捕捉胶囊不足！可在星港基地购买补给。";
                GameAudio.Play(GameAudio.Error);
                return false;
            }

            var target = ActiveSim.FindCapturableTarget(out _);
            if (target == null)
            {
                LiveBattleToast = "当前战场上没有可捕捉的奇遇野生精灵！";
                GameAudio.Play(GameAudio.Error);
                return false;
            }

            Profile.Capsules--;
            bool caught = ActiveSim.TryThrowCapsule(out string msg, out var hitUnit);
            LiveBattleToast = msg;
            if (hitUnit != null)
                targetWorldPos = new Vector3((hitUnit.X - BattleSimulator.WIDTH / 2f) * 1.15f, (hitUnit.Y - BattleSimulator.HEIGHT / 2f) * 1.15f, 0);

            GameAudio.Play(caught ? GameAudio.Star : GameAudio.Click);
            return caught;
        }

        public void EmergencyRetreatFromBattle()
        {
            var exp = Profile.ActiveExpedition;
            if (exp == null) return;

            exp.LootStardust /= 2;
            exp.LootGold /= 2;
            exp.LootEvoCores = 0;
            exp.LootEquips.Clear();
            LastEndWasVictory = true;
            EndSummaryText = "【紧急战术撤退】虽然放弃了大部分未结算战利品，但你成功保住了所有出战精灵与身上装备！\n" + Profile.ExtractSafely(fullClear: false);
            ActiveSim = null;
            SaveNow();
            GameAudio.Play(GameAudio.Click);
            SetState(GameState.ExpeditionEnd);
        }

        public void OnLiveBattleFinished()
        {
            var exp = Profile.ActiveExpedition;
            if (exp == null || ActiveSim == null) return;

            LastOutcome = ActiveSim.BuildOutcome(retreated: false);
            ActiveSim = null;

            if (LastOutcome.PlayerWin)
            {
                Profile.OnStageVictory(exp.CurrentStage, LastOutcome.StoodOnRelicTile, LastOutcome.CapturedSpirit);
                GameAudio.Play(GameAudio.Win);

                if (exp.CurrentStageIndex >= 5)
                {
                    LastEndWasVictory = true;
                    EndSummaryText = Profile.ExtractSafely(fullClear: true);
                    SaveNow();
                    SetState(GameState.ExpeditionEnd);
                }
                else
                {
                    PendingBoons = BoonDB.RollChoices(new System.Random(System.Environment.TickCount), exp.Boons, 3);
                    SetState(GameState.StageVictory);
                }
            }
            else
            {
                // 战败团灭：永久失去带入精灵与装备，凝结英灵纹章并立即落盘保存！
                GameAudio.Play(GameAudio.Lose);
                LastEndWasVictory = false;
                EndSummaryText = Profile.OnExpeditionDefeatAndLoseSpirits();
                SaveNow();
                SetState(GameState.ExpeditionEnd);
            }
        }

        public void PickBoonAndAdvance(int boonIdx)
        {
            var exp = Profile.ActiveExpedition;
            if (exp == null) return;
            if (PendingBoons != null && boonIdx >= 0 && boonIdx < PendingBoons.Count)
            {
                var boon = PendingBoons[boonIdx];
                exp.Boons.Add(boon);
                if (boon.Id == "rich_loot") Profile.Capsules++;
            }
            PendingBoons = null;
            exp.CurrentStageIndex++;
            exp.CurrentStage = Composer.ComposeStage(exp.CurrentStageIndex, exp.DifficultyTier, Profile.FallenMemorial);
            if (SelectedPrepSpirit == null || !exp.Squad.Contains(SelectedPrepSpirit))
                SelectedPrepSpirit = exp.Squad[0];
            GameAudio.Play(GameAudio.Star);
            SetState(GameState.TacticalPrep);
        }

        public void ExtractNowFromExpedition()
        {
            if (Profile.ActiveExpedition == null) return;
            LastEndWasVictory = true;
            EndSummaryText = Profile.ExtractSafely(fullClear: false);
            SaveNow();
            GameAudio.Play(GameAudio.Win);
            SetState(GameState.ExpeditionEnd);
        }
    }
}
