using System;
using System.Collections.Generic;

namespace XingXian.Core
{
    // ============ 6×4 地形棋盘战术自走棋引擎（怒气必杀 / 18专属技能 / 8大实时奇遇 / 战中丢胶囊抓宠） ============

    public class DotEffect
    {
        public float HpPctPerTick;
        public int TicksLeft;
        public ElementType Elem;
    }

    public class BattleUnit
    {
        public int UnitId;
        public SavedSpirit Source;
        public int Team;               // 0=我方, 1=敌方/乱入野生
        public float X, Y;
        public float Hp, MaxHp, Shield;
        public float Atk, AtkSpeed, MoveSpeed, Range;
        public float Rage;             // 《约瑟传说》灵魂：满 100 怒气释放本场携带的 3选1 专属大招！
        public float RageGainMul = 1f;
        public float SkillDmgMul = 1f;
        public float DmgTakenMul = 1f;
        public float CritChance = 0.08f;
        public float DodgeChance;
        public float LifestealPct;
        public float ReflectPct;

        public float AtkCooldown;
        public int BasicCount;
        public bool PartnerLinked;     // 相邻站位触发【双灵协战】
        public bool IsBoss;
        public bool IsCapturable;      // 🐾可丢胶囊捕捉！
        public bool IsRedemption;      // 👻曾失去的旧宠
        public bool IsCaptured;
        public bool CaptureDazed;      // 首次被打空血时进入3秒“💫濒死易抓！”保护窗口，防误秒闪光怪！
        public float CaptureDazeTimer;
        public bool IsClone;

        // 技能/纹章一次性保命与临时Buff
        public bool UndyingWolfUsed;
        public bool UndyingEmblemUsed;
        public bool AffinityResolveUsed;   // 亲密度4级“不愿倒下”每场一次
        public float DefValue;             // 防御值：减伤 = Def/(Def+200)，上限55%
        public float DefReduction => Math.Min(0.55f, DefValue / (DefValue + 200f));
        public float InvulnTimer;
        public float TailwindTimer;
        public float HolyFollowupTimer;
        public float TauntTimer;
        public float StunTimer, SlowTimer, SilenceTimer, DefBreakTimer, AntiHealTimer;
        public List<DotEffect> Dots = new List<DotEffect>();

        public float TotalDamage;
        public int Kills;
        public bool AttackedThisTick;
        public bool CastThisTick;
        public bool DeathHandled;
        public bool Dead => Hp <= 0f || IsCaptured;

        public bool HasEquipSpecial(string tag)
        {
            if (Source?.Equips == null) return false;
            foreach (var e in Source.Equips)
                if (e.Template.SpecialEffect == tag) return true;
            return false;
        }

        public string PrimaryFxTag
        {
            get
            {
                if (Source?.Equips == null) return null;
                foreach (var e in Source.Equips)
                    if (!string.IsNullOrEmpty(e.Template.FxTag)) return e.Template.FxTag;
                return null;
            }
        }
    }

    public class BattleOutcome
    {
        public int WinnerTeam; // 0=我方胜, 1=敌方胜(团灭遗失!), -1=紧急撤退
        public bool StoodOnRelicTile;
        public SavedSpirit CapturedSpirit;
        public List<BattleUnit> Roster = new List<BattleUnit>();
        public bool PlayerWin => WinnerTeam == 0;
    }

    public class BattleSimulator
    {
        public const float WIDTH = 480f;
        public const float HEIGHT = 260f;
        public const int GRID_COLS = 6;
        public const int GRID_ROWS = 4;
        const float DT = 0.1f;
        const int MAX_TICKS = 600;

        readonly Random rng;
        public StageConfig Stage { get; private set; }
        public List<ExpeditionBoon> Boons { get; private set; }
        public List<BattleUnit> ActiveUnits { get; } = new List<BattleUnit>();
        public List<BattleUnit> AllSpawned { get; } = new List<BattleUnit>();
        public BattleFrame CurrentFrame { get; private set; }
        public bool IsFinished { get; private set; }
        public bool StoodOnRelicTile { get; private set; }
        public SavedSpirit CapturedSpirit { get; private set; }

        int nextId;
        int tick;
        readonly List<string> frameEvents = new List<string>();

        public BattleSimulator(int seed) => rng = new Random(seed);

        public static void GridToWorld(int gx, int gy, out float wx, out float wy)
        {
            float cellW = (WIDTH - 60f) / GRID_COLS;  // 70
            float cellH = (HEIGHT - 44f) / GRID_ROWS; // 54
            wx = 30f + (gx + 0.5f) * cellW;
            wy = 22f + (gy + 0.5f) * cellH;
        }

        public static void WorldToGrid(float wx, float wy, out int gx, out int gy)
        {
            float cellW = (WIDTH - 60f) / GRID_COLS;
            float cellH = (HEIGHT - 44f) / GRID_ROWS;
            gx = Math.Clamp((int)((wx - 30f) / cellW), 0, GRID_COLS - 1);
            gy = Math.Clamp((int)((wy - 22f) / cellH), 0, GRID_ROWS - 1);
        }

        bool HasBoon(string id) => Boons != null && Boons.Exists(b => b.Id == id);

        // 初始化一场 6×4 地形棋盘战斗（支持实时逐帧 StepTick，也支持一次性 SimulateFull）
        public void SetupBattle(List<SavedSpirit> playerDeployed, StageConfig stage, List<ExpeditionBoon> boons = null)
        {
            Stage = stage;
            Boons = boons ?? new List<ExpeditionBoon>();
            ActiveUnits.Clear();
            AllSpawned.Clear();
            nextId = 0;
            tick = 0;
            IsFinished = false;
            StoodOnRelicTile = false;
            CapturedSpirit = null;

            // 计算我方属性共鸣与相邻【双灵协战】
            BoonDB.DescribeTeamSynergy(playerDeployed, out _, out ElementType domElem, out int domCnt);
            float elemTeamMul = domCnt >= 2 ? (1f + domCnt * 0.08f) : 1f;

            foreach (var sp in playerDeployed)
            {
                int gx = Math.Clamp(sp.GridX, 0, 2);
                int gy = Math.Clamp(sp.GridY, 0, 3);
                bool hasPartner = false;
                foreach (var other in playerDeployed)
                    if (other != sp && Math.Abs(other.GridX - gx) + Math.Abs(other.GridY - gy) == 1)
                        hasPartner = true;

                var u = CreateBattleUnit(sp, 0, gx, gy, elemTeamMul, hasPartner, false, false, false);
                ActiveUnits.Add(u);
                AllSpawned.Add(u);
            }

            foreach (var es in stage.Enemies)
            {
                int gx = Math.Clamp(es.GridX, 3, 5);
                int gy = Math.Clamp(es.GridY, 0, 3);
                var u = CreateBattleUnit(es.Spirit, 1, gx, gy, es.IsBoss ? 1.25f : 1.0f, false, es.IsBoss, es.IsCapturable, es.IsRedemption);
                ActiveUnits.Add(u);
                AllSpawned.Add(u);
            }

            frameEvents.Clear();
            CurrentFrame = BuildSnapshot();
        }

        BattleUnit CreateBattleUnit(SavedSpirit s, int team, int gx, int gy, float teamStatMul, bool partnerLinked, bool isBoss, bool capturable, bool redemption)
        {
            GridToWorld(gx, gy, out float wx, out float wy);
            float maxHp = s.CalcMaxHp() * teamStatMul;
            float atk = s.CalcAtk() * teamStatMul;
            float spd = s.CalcAtkSpeed();
            float move = s.Species.MoveSpeed * (s.Nature == NatureType.Brave ? 0.92f : 1f);

            var u = new BattleUnit
            {
                UnitId = nextId++,
                Source = s,
                Team = team,
                X = wx, Y = wy,
                MaxHp = maxHp,
                Hp = Math.Max(1f, maxHp * Math.Clamp(s.HpPct, 0.1f, 1f)),
                Atk = atk,
                AtkSpeed = spd,
                MoveSpeed = move,
                Range = s.Species.Range,
                PartnerLinked = partnerLinked,
                IsBoss = isBoss,
                IsCapturable = capturable,
                IsRedemption = redemption,
            };

            // 六维属性接入战斗：防御(减伤) / 暴击 / 专注(回怒与技能威力)
            u.DefValue = 40f * s.CalcStat(StatId.Def);
            u.CritChance += Math.Clamp((s.CalcStat(StatId.Crit) - 1f) * 0.10f, -0.05f, 0.30f);
            float focus = s.CalcStat(StatId.Focus);
            u.RageGainMul *= Math.Clamp(0.85f + 0.15f * focus, 0.8f, 1.8f);
            u.SkillDmgMul *= Math.Clamp(0.90f + 0.10f * focus, 0.85f, 1.8f);

            // 亲密度3级“默契先手”：10%概率开战自带25怒气
            if (s.AffinityLevel >= 3 && rng.NextDouble() < 0.10)
            {
                u.Rage += 25f;
                frameEvents.Add($"B:{u.UnitId}:默契先手!");
            }

            // 性格加成
            if (s.Nature == NatureType.Hasty) u.Rage += 30f;
            if (s.Nature == NatureType.Adamant) { u.DmgTakenMul *= 0.88f; u.CritChance += 0.15f; }
            if (s.Nature == NatureType.Calm) u.Shield += u.MaxHp * 0.15f;
            if (s.Nature == NatureType.Fierce) u.SkillDmgMul += 0.24f;
            if (s.Nature == NatureType.Miracle) u.Rage += 15f;

            // 穿戴装备加成
            foreach (var eq in s.Equips)
            {
                u.Rage += eq.Template.StartRage;
                u.LifestealPct += eq.Template.LifestealPct;
                u.CritChance += eq.Template.CritChance;
                if (eq.Template.SpecialEffect == "thorns_rage") u.ReflectPct += 0.18f;
            }

            // 双灵协战搭档：回怒速度 +22%（若有双灵祝福则+44%）
            if (partnerLinked)
                u.RageGainMul *= HasBoon("partner_bolt") ? 1.44f : 1.22f;

            // 6×4 战术棋盘开局地形加成！
            TerrainType tile = Stage.Grid[gx, gy];
            switch (tile)
            {
                case TerrainType.EnergySpring:
                    u.Rage += 45f;
                    break;
                case TerrainType.Bastion:
                    u.Shield += u.MaxHp * 0.35f;
                    u.DmgTakenMul *= 0.88f;
                    break;
                case TerrainType.MistBrush:
                    u.DodgeChance += 0.22f;
                    u.CritChance += 0.20f;
                    break;
                case TerrainType.Magma:
                    if (s.Species.Element == ElementType.Fire) u.Atk *= 1.25f;
                    else { u.Atk *= 1.12f; u.Dots.Add(new DotEffect { HpPctPerTick = 0.002f, TicksLeft = 40, Elem = ElementType.Fire }); }
                    break;
                case TerrainType.RelicChest:
                    if (team == 0) StoodOnRelicTile = true;
                    u.Rage += 20f;
                    break;
            }

            // 本场随机战场奇遇全局修正！
            if (Stage.Encounter == EncounterType.RageStorm) u.RageGainMul *= 2.0f;
            if (Stage.Encounter == EncounterType.BloodMoon) { u.Atk *= 1.35f; u.LifestealPct += 0.22f; }

            // 远征局内祝福（仅我方）
            if (team == 0)
            {
                if (HasBoon("rage_start")) u.Rage += 35f;
                if (HasBoon("shield_fort")) { u.Shield += u.MaxHp * 0.30f; u.DmgTakenMul *= 0.88f; }
            }

            u.Rage = Math.Min(100f, u.Rage);
            return u;
        }

        // 查询当前场上可捕捉的奇遇精灵及其实时捕捉成功率（血量越低成功率越高，眩晕期高达 95%！）
        public BattleUnit FindCapturableTarget(out float catchChance)
        {
            catchChance = 0f;
            foreach (var u in ActiveUnits)
            {
                if (u.IsCapturable && !u.IsCaptured && u.Hp > 0f)
                {
                    float hpRatio = u.Hp / Math.Max(1f, u.MaxHp);
                    catchChance = u.CaptureDazed ? 0.96f : Math.Clamp(1.02f - hpRatio * 0.78f, 0.26f, 0.95f);
                    return u;
                }
            }
            return null;
        }

        // 战中玩家实时点击【投掷捕捉胶囊】！
        public bool TryThrowCapsule(out string feedback, out BattleUnit targetUnit)
        {
            targetUnit = FindCapturableTarget(out float chance);
            if (targetUnit == null)
            {
                feedback = "当前战场没有可捕捉的野生精灵！";
                return false;
            }

            bool ok = rng.NextDouble() <= chance;
            if (ok)
            {
                targetUnit.IsCaptured = true;
                CapturedSpirit = targetUnit.Source.Clone();
                CapturedSpirit.HpPct = 1f;
                frameEvents.Add($"N:{targetUnit.UnitId}:75");
                frameEvents.Add($"B:{targetUnit.UnitId}:✦收服成功!");
                feedback = $"★ 成功收服【{CapturedSpirit.DisplayName}】（性格：{NatureRules.Name(CapturedSpirit.Nature)}）！安全撤离或通关即可带回基地！";
                return true;
            }
            else
            {
                targetUnit.StunTimer = Math.Max(targetUnit.StunTimer, 0.8f);
                frameEvents.Add($"B:{targetUnit.UnitId}:挣脱了!(再压低血量)");
                feedback = $"差一点！【{targetUnit.Source.DisplayName}】挣脱了胶囊，继续削弱血量可提高成功率！";
                return false;
            }
        }

        // 单步推演 0.1 秒（供 Unity 实时战斗与一键模拟共用）
        public BattleFrame StepTick()
        {
            if (IsFinished) return CurrentFrame;
            tick++;
            // 注意：不在此处清空 frameEvents，让两帧之间玩家操作(扔胶囊)产生的事件不丢失

            // 奇遇：【天罚落雷阵】每 3.5 秒劈击随机敌军
            if (Stage.Encounter == EncounterType.ThunderJudgment && tick % 35 == 15)
            {
                var enemies = ActiveUnits.FindAll(e => e.Team == 1 && !e.Dead);
                if (enemies.Count > 0)
                {
                    var pick = enemies[rng.Next(enemies.Count)];
                    frameEvents.Add($"N:{pick.UnitId}:65");
                    frameEvents.Add($"B:{pick.UnitId}:⚡天罚星雷!");
                    ApplyDamage(null, pick, pick.MaxHp * 0.16f + 45f, isTrue: true, isCrit: true);
                    pick.StunTimer = Math.Max(pick.StunTimer, 0.9f);
                }
            }

            var order = new List<BattleUnit>(ActiveUnits);
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }

            foreach (var u in order)
            {
                if (u.Dead) continue;
                TickSingleUnit(u);
            }

            CurrentFrame = BuildSnapshot();
            frameEvents.Clear();
            ActiveUnits.RemoveAll(u => u.Dead);

            bool alive0 = ActiveUnits.Exists(u => u.Team == 0 && !u.Dead);
            bool alive1 = ActiveUnits.Exists(u => u.Team == 1 && !u.Dead);
            if (!alive0 || !alive1 || tick >= MAX_TICKS)
                IsFinished = true;

            return CurrentFrame;
        }

        public BattleOutcome BuildOutcome(bool retreated = false)
        {
            var res = new BattleOutcome
            {
                StoodOnRelicTile = StoodOnRelicTile,
                CapturedSpirit = CapturedSpirit,
                Roster = new List<BattleUnit>(AllSpawned),
            };

            if (retreated)
            {
                res.WinnerTeam = -1;
                SyncSurvivorHp();
                return res;
            }

            bool alive0 = ActiveUnits.Exists(u => u.Team == 0 && !u.Dead);
            bool alive1 = ActiveUnits.Exists(u => u.Team == 1 && !u.Dead);
            if (alive0 && !alive1) res.WinnerTeam = 0;
            else if (!alive0) res.WinnerTeam = 1;
            else
            {
                // 超时按剩余血量百分比总和判定
                float sum0 = 0, sum1 = 0;
                foreach (var u in ActiveUnits)
                    if (u.Team == 0) sum0 += u.Hp / u.MaxHp; else sum1 += u.Hp / u.MaxHp;
                res.WinnerTeam = sum0 >= sum1 ? 0 : 1;
            }

            if (res.WinnerTeam == 0) SyncSurvivorHp();
            return res;
        }

        void SyncSurvivorHp()
        {
            foreach (var u in AllSpawned)
            {
                if (u.Team == 0 && !u.IsClone && u.Source != null)
                {
                    // 只要本关赢了，哪怕中途倒下的队友也以15%虚弱血量抬回替补（只有整队战败团灭才会永久死亡遗失！）
                    u.Source.HpPct = u.Dead ? 0.20f : Math.Clamp(u.Hp / u.MaxHp, 0.20f, 1f);
                    u.Source.TotalKills += u.Kills;
                }
            }
        }

        public BattleOutcome SimulateFull(List<SavedSpirit> playerDeployed, StageConfig stage, List<ExpeditionBoon> boons = null, List<BattleFrame> outReplay = null)
        {
            SetupBattle(playerDeployed, stage, boons);
            outReplay?.Add(CurrentFrame);
            while (!IsFinished)
            {
                var fr = StepTick();
                outReplay?.Add(fr);
            }
            return BuildOutcome(false);
        }

        BattleFrame BuildSnapshot()
        {
            var f = new BattleFrame { Tick = tick };
            f.Events.AddRange(frameEvents);
            foreach (var u in ActiveUnits)
            {
                f.Units.Add(new UnitFrame
                {
                    UnitId = u.UnitId, Team = u.Team, SpiritRef = u.Source,
                    X = u.X, Y = u.Y, Hp = Math.Max(0, u.Hp), MaxHp = u.MaxHp, Shield = u.Shield, Rage = u.Rage,
                    Dead = u.Dead, Attacking = u.AttackedThisTick, Casting = u.CastThisTick,
                    IsBoss = u.IsBoss, IsCapturable = u.IsCapturable, IsCaptured = u.IsCaptured,
                    CaptureDazed = u.CaptureDazed, IsClone = u.IsClone,
                    StunTimer = u.StunTimer, SlowTimer = u.SlowTimer, SilenceTimer = u.SilenceTimer,
                    Burning = u.Dots.Exists(d => d.Elem == ElementType.Fire),
                });
                u.AttackedThisTick = false;
                u.CastThisTick = false;
            }
            return f;
        }

        void TickSingleUnit(BattleUnit u)
        {
            if (u.CaptureDazed)
            {
                u.CaptureDazeTimer -= DT;
                if (u.CaptureDazeTimer <= 0f)
                {
                    u.CaptureDazed = false;
                    u.Hp = 0f;
                    HandleDeath(null, u);
                }
                return;
            }

            u.InvulnTimer = Math.Max(0, u.InvulnTimer - DT);
            u.TailwindTimer = Math.Max(0, u.TailwindTimer - DT);
            u.HolyFollowupTimer = Math.Max(0, u.HolyFollowupTimer - DT);
            u.TauntTimer = Math.Max(0, u.TauntTimer - DT);
            u.SlowTimer = Math.Max(0, u.SlowTimer - DT);
            u.SilenceTimer = Math.Max(0, u.SilenceTimer - DT);
            u.DefBreakTimer = Math.Max(0, u.DefBreakTimer - DT);
            u.AntiHealTimer = Math.Max(0, u.AntiHealTimer - DT);

            // 站在星泉格每秒持续回怒
            WorldToGrid(u.X, u.Y, out int gx, out int gy);
            if (Stage.Grid[gx, gy] == TerrainType.EnergySpring)
                GainRage(u, 0.45f);

            // 持续伤害结算
            for (int i = u.Dots.Count - 1; i >= 0; i--)
            {
                var d = u.Dots[i];
                ApplyDamage(null, u, u.MaxHp * d.HpPctPerTick, isTrue: false, isCrit: false, isDot: true);
                d.TicksLeft--;
                if (d.TicksLeft <= 0) u.Dots.RemoveAt(i);
                if (u.Dead || u.CaptureDazed) return;
            }

            if (u.StunTimer > 0) { u.StunTimer -= DT; return; }

            var target = SelectTarget(u);
            if (target == null) return;

            // 移动走位
            float dist = Dist(u, target);
            if (dist > u.Range - 4f)
            {
                float dx = (target.X - u.X) / Math.Max(1f, dist);
                float dy = (target.Y - u.Y) / Math.Max(1f, dist);
                float mSpd = u.MoveSpeed * (u.SlowTimer > 0 ? 0.68f : 1f);
                u.X = Math.Clamp(u.X + dx * mSpd * DT, 24f, WIDTH - 24f);
                u.Y = Math.Clamp(u.Y + dy * mSpd * DT, 22f, HEIGHT - 22f);
                dist = Dist(u, target);
            }

            // 普攻与积攒怒气
            float spdMul = (u.TailwindTimer > 0 ? 1.40f : 1f) * (u.SlowTimer > 0 ? 0.72f : 1f);
            u.AtkCooldown -= DT * spdMul;
            if (u.AtkCooldown <= 0f && dist <= u.Range + 14f)
            {
                u.AtkCooldown = 1f / Math.Max(0.15f, u.AtkSpeed);
                PerformBasicAttack(u, target);
            }

            // 怒气蓄满 100 → 释放本场携带的专属技能！
            if (!u.Dead && !u.CaptureDazed && u.Rage >= 100f && u.SilenceTimer <= 0f)
            {
                u.Rage = 0f;
                CastCarriedSignatureSkill(u, target);
            }
        }

        void GainRage(BattleUnit u, float baseAmt)
        {
            u.Rage = Math.Min(100f, u.Rage + baseAmt * u.RageGainMul);
        }

        BattleUnit SelectTarget(BattleUnit u)
        {
            // 优先攻击开启【嘲讽盾】的近处敌人
            BattleUnit best = null;
            float bestScore = float.MaxValue;
            foreach (var e in ActiveUnits)
            {
                if (e.Team == u.Team || e.Dead || e.CaptureDazed) continue;
                float d = Dist(u, e);
                if (e.TauntTimer > 0 && d < 160f) d -= 200f;
                if (d < bestScore) { bestScore = d; best = e; }
            }
            // 若只剩濒死眩晕的可抓怪，停止鞭尸留给玩家点胶囊，直到眩晕结束！
            return best;
        }

        void PerformBasicAttack(BattleUnit u, BattleUnit target)
        {
            u.AttackedThisTick = true;
            u.BasicCount++;

            float dodge = target.DodgeChance + (target.TailwindTimer > 0 ? 0.20f : 0f);
            if (rng.NextDouble() < Math.Min(0.55f, dodge))
            {
                frameEvents.Add($"B:{target.UnitId}:闪避");
                return;
            }

            bool isCrit = rng.NextDouble() < u.CritChance;
            float dmg = u.Atk * (isCrit ? 1.65f : 1f);
            dmg *= ElementRules.DamageMultiplier(u.Source.Species.Element, target.Source.Species.Element);

            if (u.HasEquipSpecial("armor_break")) target.DefBreakTimer = Math.Max(target.DefBreakTimer, 3.5f);

            frameEvents.Add($"A:{u.UnitId}:{target.UnitId}");
            float dealt = ApplyDamage(u, target, dmg, isTrue: false, isCrit: isCrit);

            GainRage(u, 15f);
            GainRage(target, 8f);

            // 装备：【疾风连击刃】每第3击连击一次！
            if (!target.Dead && u.HasEquipSpecial("double_hit") && u.BasicCount % 3 == 0)
            {
                frameEvents.Add($"B:{u.UnitId}:⚡二连斩!");
                ApplyDamage(u, target, dmg * 0.75f, isTrue: false, isCrit: isCrit);
                GainRage(u, 8f);
            }

            // 装备【雷鸣电弧炮】或远征祝福【星弦雷暴】：弹射闪电链！
            if ((u.HasEquipSpecial("chain_arc") && rng.NextDouble() < 0.45) || (u.Team == 0 && HasBoon("arc_storm") && rng.NextDouble() < 0.35))
            {
                var other = FindOtherEnemy(u.Team, target);
                if (other != null)
                {
                    frameEvents.Add($"L:{target.UnitId}:{other.UnitId}");
                    ApplyDamage(u, other, u.Atk * 0.65f, isTrue: false, isCrit: false);
                }
            }

            // 【六翼天启阵】圣光追击弹Buff
            if (u.HolyFollowupTimer > 0 && !target.Dead)
            {
                frameEvents.Add($"L:{u.UnitId}:{target.UnitId}");
                ApplyDamage(u, target, u.Atk * 0.50f, isTrue: true, isCrit: false);
            }

            // 受击方【磐石重甲纹章】：反伤并回怒
            if (target.ReflectPct > 0 && !u.Dead)
            {
                ApplyDamage(target, u, dmg * target.ReflectPct, isTrue: false, isCrit: false);
                if (target.HasEquipSpecial("thorns_rage")) GainRage(target, 8f);
            }

            // 吸血
            if (u.LifestealPct > 0 && dealt > 0 && !u.Dead)
                HealUnit(u, dealt * u.LifestealPct);
        }

        // ============ 18 大独特专属技能独立机制实现（每场携带其中 1 个，玩法截然不同！） ============
        void CastCarriedSignatureSkill(BattleUnit u, BattleUnit primaryTarget)
        {
            u.CastThisTick = true;
            var sk = u.Source.ActiveSkill;
            float basePower = u.Atk * sk.PowerMul * u.SkillDmgMul;
            frameEvents.Add($"S:{u.UnitId}:★{sk.Name}");

            switch (sk.Id)
            {
                case "claw_leap": // ① 裂空扑杀：瞬间跳到敌方攻击最高后排身后双爪破甲重创！
                {
                    var vip = FindHighestAtkEnemy(u.Team) ?? primaryTarget;
                    float behindX = vip.X + (u.Team == 0 ? 22f : -22f);
                    u.X = Math.Clamp(behindX, 24f, WIDTH - 24f);
                    u.Y = vip.Y;
                    vip.DefBreakTimer = 4.0f;
                    frameEvents.Add($"N:{u.UnitId}:48");
                    ApplyDamage(u, vip, basePower * ElementRules.DamageMultiplier(u.Source.Species.Element, vip.Source.Species.Element), false, true);
                    break;
                }
                case "claw_whirl": // ② 狂炎回旋：横扫周围敌人+灼烧，每命中1人回血16%！
                {
                    frameEvents.Add($"N:{u.UnitId}:95");
                    int hits = 0;
                    foreach (var e in new List<BattleUnit>(ActiveUnits))
                    {
                        if (e.Team != u.Team && !e.Dead && Dist(u, e) <= 95f)
                        {
                            hits++;
                            e.Dots.Add(new DotEffect { HpPctPerTick = 0.005f, TicksLeft = 30, Elem = ElementType.Fire });
                            ApplyDamage(u, e, basePower * ElementRules.DamageMultiplier(u.Source.Species.Element, e.Source.Species.Element), false, false);
                        }
                    }
                    if (hits > 0) HealUnit(u, u.MaxHp * 0.16f * hits);
                    break;
                }
                case "claw_undying": // ③ 浴火孤狼：附加已损生命150%毁灭斩杀！
                {
                    float missingBonus = (u.MaxHp - u.Hp) * 1.5f;
                    frameEvents.Add($"N:{primaryTarget.UnitId}:70");
                    float dealt = ApplyDamage(u, primaryTarget, (basePower + missingBonus) * ElementRules.DamageMultiplier(u.Source.Species.Element, primaryTarget.Source.Species.Element), false, true);
                    HealUnit(u, dealt * 0.25f);
                    break;
                }
                case "feather_pierce": // ① 贯风羽刃：穿透整排击退+减速
                {
                    foreach (var e in new List<BattleUnit>(ActiveUnits))
                    {
                        if (e.Team != u.Team && !e.Dead && Math.Abs(e.Y - primaryTarget.Y) <= 48f)
                        {
                            frameEvents.Add($"L:{u.UnitId}:{e.UnitId}");
                            e.X = Math.Clamp(e.X + (u.Team == 0 ? 45f : -45f), 24f, WIDTH - 24f);
                            e.SlowTimer = 3.0f;
                            ApplyDamage(u, e, basePower * ElementRules.DamageMultiplier(u.Source.Species.Element, e.Source.Species.Element), false, false);
                        }
                    }
                    break;
                }
                case "feather_tailwind": // ② 顺风号令：全队攻速+40%、闪避+20%并全体+30怒气！
                {
                    frameEvents.Add($"N:{u.UnitId}:130");
                    foreach (var ally in ActiveUnits)
                    {
                        if (ally.Team == u.Team && !ally.Dead)
                        {
                            ally.TailwindTimer = 4.0f;
                            if (ally != u) GainRage(ally, 30f);
                            frameEvents.Add($"B:{ally.UnitId}:⚡顺风加速!");
                        }
                    }
                    break;
                }
                case "feather_dive": // ③ 天穹雷暴坠：大范围轰炸+沉默，击杀立刻返还65怒！
                {
                    frameEvents.Add($"N:{primaryTarget.UnitId}:105");
                    int killsBefore = u.Kills;
                    foreach (var e in new List<BattleUnit>(ActiveUnits))
                    {
                        if (e.Team != u.Team && !e.Dead && Dist(primaryTarget, e) <= 105f)
                        {
                            e.SilenceTimer = 2.0f;
                            ApplyDamage(u, e, basePower * ElementRules.DamageMultiplier(u.Source.Species.Element, e.Source.Species.Element), false, true);
                        }
                    }
                    if (u.Kills > killsBefore) { u.Rage = Math.Min(100f, u.Rage + 65f); frameEvents.Add($"B:{u.UnitId}:⚡雷暴刷新!"); }
                    break;
                }
                case "boulder_shield": // ① 棱晶嘲讽盾：45%大护盾+强制嘲讽+冰霜冲击
                {
                    u.Shield += u.MaxHp * 0.45f;
                    u.TauntTimer = 4.5f;
                    frameEvents.Add($"N:{u.UnitId}:90");
                    frameEvents.Add($"B:{u.UnitId}:🛡️棱晶壁垒!");
                    foreach (var e in new List<BattleUnit>(ActiveUnits))
                        if (e.Team != u.Team && !e.Dead && Dist(u, e) <= 95f)
                        {
                            e.SlowTimer = 3.0f;
                            ApplyDamage(u, e, basePower * 0.75f, false, false);
                        }
                    break;
                }
                case "boulder_pull": // ② 地脉冰刺：强行聚怪拉向自身+全体冰冻眩晕1.5秒！
                {
                    frameEvents.Add($"N:{u.UnitId}:140");
                    foreach (var e in new List<BattleUnit>(ActiveUnits))
                    {
                        if (e.Team != u.Team && !e.Dead && Dist(u, e) <= 150f)
                        {
                            e.X = Math.Clamp(u.X + (u.Team == 0 ? 32f : -32f), 24f, WIDTH - 24f);
                            e.Y = Math.Clamp(u.Y + (e.Y - u.Y) * 0.35f, 22f, HEIGHT - 22f);
                            e.StunTimer = Math.Max(e.StunTimer, 1.5f);
                            ApplyDamage(u, e, basePower * ElementRules.DamageMultiplier(u.Source.Species.Element, e.Source.Species.Element), false, false);
                        }
                    }
                    break;
                }
                case "boulder_nuke": // ③ 绝对零度爆：护盾值转全场核弹 + 全队套盾！
                {
                    float bonus = u.Shield * 1.8f;
                    frameEvents.Add($"N:{u.UnitId}:180");
                    foreach (var e in new List<BattleUnit>(ActiveUnits))
                        if (e.Team != u.Team && !e.Dead)
                            ApplyDamage(u, e, (basePower + bonus) * ElementRules.DamageMultiplier(u.Source.Species.Element, e.Source.Species.Element), false, true);
                    foreach (var ally in ActiveUnits)
                        if (ally.Team == u.Team && !ally.Dead) ally.Shield += ally.MaxHp * 0.18f;
                    break;
                }
                case "aurora_sword": // ① 圣光裁决剑：锁定最低血敌人天降真实伤害！
                {
                    var low = FindLowestHpEnemy(u.Team) ?? primaryTarget;
                    frameEvents.Add($"L:{u.UnitId}:{low.UnitId}");
                    frameEvents.Add($"N:{low.UnitId}:55");
                    ApplyDamage(u, low, basePower, isTrue: true, isCrit: true);
                    break;
                }
                case "aurora_hymn": // ② 星辉圣咏：全队群奶30% + 20%圣盾 + 净化负面！
                {
                    frameEvents.Add($"N:{u.UnitId}:150");
                    foreach (var ally in ActiveUnits)
                    {
                        if (ally.Team == u.Team && !ally.Dead)
                        {
                            ally.Dots.Clear();
                            ally.SlowTimer = 0; ally.DefBreakTimer = 0; ally.AntiHealTimer = 0;
                            HealUnit(ally, ally.MaxHp * 0.30f);
                            ally.Shield += ally.MaxHp * 0.20f;
                        }
                    }
                    break;
                }
                case "aurora_wings": // ③ 六翼天启阵：六翼轰炸全场 + 全队普攻圣光追击！
                {
                    frameEvents.Add($"N:{u.UnitId}:180");
                    foreach (var e in new List<BattleUnit>(ActiveUnits))
                    {
                        if (e.Team != u.Team && !e.Dead)
                        {
                            frameEvents.Add($"L:{u.UnitId}:{e.UnitId}");
                            ApplyDamage(u, e, basePower * ElementRules.DamageMultiplier(u.Source.Species.Element, e.Source.Species.Element), false, true);
                        }
                    }
                    foreach (var ally in ActiveUnits)
                        if (ally.Team == u.Team && !ally.Dead) ally.HolyFollowupTimer = 4.0f;
                    break;
                }
                case "phantom_reap": // ① 暗影夺魂镰：高伤 + 60%吸血 + 禁疗
                {
                    primaryTarget.AntiHealTimer = 4.0f;
                    frameEvents.Add($"N:{primaryTarget.UnitId}:52");
                    float dealt = ApplyDamage(u, primaryTarget, basePower * ElementRules.DamageMultiplier(u.Source.Species.Element, primaryTarget.Source.Species.Element), false, true);
                    HealUnit(u, dealt * 0.60f);
                    break;
                }
                case "phantom_clone": // ② 虚空幻象身：召唤60%属性冥夜分身并后撤闪现！
                {
                    if (ActiveUnits.Count < 14)
                    {
                        var cloneSp = u.Source.Clone();
                        var clone = CreateBattleUnit(cloneSp, u.Team, 1, 1, 0.60f, false, false, false, false);
                        clone.IsClone = true;
                        clone.X = Math.Clamp(primaryTarget.X + (u.Team == 0 ? -24f : 24f), 24f, WIDTH - 24f);
                        clone.Y = primaryTarget.Y;
                        clone.MaxHp = u.MaxHp * 0.55f; clone.Hp = clone.MaxHp; clone.Atk = u.Atk * 0.60f;
                        ActiveUnits.Add(clone);
                        AllSpawned.Add(clone);
                        frameEvents.Add($"N:{clone.UnitId}:45");
                    }
                    u.X = Math.Clamp(u.X + (u.Team == 0 ? -55f : 55f), 24f, WIDTH - 24f);
                    ApplyDamage(u, primaryTarget, basePower * 0.85f, false, false);
                    break;
                }
                case "phantom_harvest": // ③ 死神连环割：<35%血双倍暴击斩杀，击杀立刻回满100怒无限收割！
                {
                    var low = FindLowestHpEnemy(u.Team) ?? primaryTarget;
                    int killsBefore = u.Kills;
                    float execMul = (low.Hp / low.MaxHp) < 0.35f ? 2.0f : 1.0f;
                    frameEvents.Add($"N:{low.UnitId}:68");
                    ApplyDamage(u, low, basePower * execMul * ElementRules.DamageMultiplier(u.Source.Species.Element, low.Source.Species.Element), false, true);
                    if (u.Kills > killsBefore || low.CaptureDazed)
                    {
                        u.Rage = 100f;
                        HealUnit(u, u.MaxHp * 0.18f);
                        frameEvents.Add($"B:{u.UnitId}:💀死神连斩!");
                    }
                    break;
                }
                case "dragon_venom": // ① 龙息蚀骨弹：范围毒焰爆炸
                {
                    frameEvents.Add($"N:{primaryTarget.UnitId}:85");
                    foreach (var e in new List<BattleUnit>(ActiveUnits))
                    {
                        if (e.Team != u.Team && !e.Dead && Dist(primaryTarget, e) <= 85f)
                        {
                            e.Dots.Add(new DotEffect { HpPctPerTick = 0.0045f, TicksLeft = 45, Elem = u.Source.Species.Element });
                            ApplyDamage(u, e, basePower * ElementRules.DamageMultiplier(u.Source.Species.Element, e.Source.Species.Element), false, false);
                        }
                    }
                    break;
                }
                case "dragon_awake": // ② 古龙血觉醒：永久叠攻+32%、生命上限+22%并大回血！
                {
                    u.Atk *= 1.32f;
                    float gainHp = u.MaxHp * 0.22f;
                    u.MaxHp += gainHp;
                    HealUnit(u, gainHp + u.MaxHp * 0.22f);
                    frameEvents.Add($"N:{u.UnitId}:75");
                    frameEvents.Add($"B:{u.UnitId}:🐉龙血觉醒!");
                    break;
                }
                // ============ 反派魔物军团与关底首领专属技能 ============
                case "mon_laser_sweep": // 帝国斥候飞碟：脉冲贯穿射束（直线激光 + 禁疗减速）
                {
                    foreach (var e in new List<BattleUnit>(ActiveUnits))
                    {
                        if (e.Team != u.Team && !e.Dead && Math.Abs(e.Y - primaryTarget.Y) <= 44f)
                        {
                            frameEvents.Add($"L:{u.UnitId}:{e.UnitId}");
                            e.AntiHealTimer = 3.5f;
                            e.SlowTimer = 2.5f;
                            ApplyDamage(u, e, basePower * ElementRules.DamageMultiplier(u.Source.Species.Element, e.Source.Species.Element), false, false);
                        }
                    }
                    break;
                }
                case "mon_plasma_barrage": // 暗星突击机兵：过载等离子炮（护盾 + 区域等离子轰炸）
                {
                    u.Shield += u.MaxHp * 0.22f;
                    frameEvents.Add($"A:{u.UnitId}:{primaryTarget.UnitId}");
                    frameEvents.Add($"N:{primaryTarget.UnitId}:78");
                    foreach (var e in new List<BattleUnit>(ActiveUnits))
                        if (e.Team != u.Team && !e.Dead && Dist(primaryTarget, e) <= 78f)
                            ApplyDamage(u, e, basePower * ElementRules.DamageMultiplier(u.Source.Species.Element, e.Source.Species.Element), false, false);
                    break;
                }
                case "mon_orbital_strike": // ★BOSS 棱晶歼灭主脑：轨道歼灭齐射（主脑护盾 + 全场轨道激光）
                {
                    u.Shield += u.MaxHp * 0.30f;
                    frameEvents.Add($"N:{u.UnitId}:165");
                    foreach (var e in new List<BattleUnit>(ActiveUnits))
                    {
                        if (e.Team != u.Team && !e.Dead)
                        {
                            frameEvents.Add($"L:{u.UnitId}:{e.UnitId}");
                            e.SlowTimer = 2.5f;
                            ApplyDamage(u, e, basePower * ElementRules.DamageMultiplier(u.Source.Species.Element, e.Source.Species.Element), false, true);
                        }
                    }
                    break;
                }
                case "mon_acid_carapace": // 蚀星镰甲虫：腐蚀毒囊爆（硬化护盾 + 周围强酸毒雾）
                {
                    u.Shield += u.MaxHp * 0.28f;
                    frameEvents.Add($"N:{u.UnitId}:86");
                    foreach (var e in new List<BattleUnit>(ActiveUnits))
                    {
                        if (e.Team != u.Team && !e.Dead && Dist(u, e) <= 88f)
                        {
                            e.Dots.Add(new DotEffect { HpPctPerTick = 0.004f, TicksLeft = 35, Elem = ElementType.Nature });
                            ApplyDamage(u, e, basePower * ElementRules.DamageMultiplier(u.Source.Species.Element, e.Source.Species.Element), false, false);
                        }
                    }
                    break;
                }
                case "mon_frenzy_bite": // 赤鳞恐颚兽：狂暴撕咬冲锋（破甲 + 噬血）
                {
                    primaryTarget.DefBreakTimer = 4.0f;
                    frameEvents.Add($"N:{primaryTarget.UnitId}:52");
                    float dealt = ApplyDamage(u, primaryTarget, basePower * ElementRules.DamageMultiplier(u.Source.Species.Element, primaryTarget.Source.Species.Element), false, true);
                    HealUnit(u, dealt * 0.45f);
                    break;
                }
                case "mon_hive_spore": // ★BOSS 蚀星母巢主宰：母巢蚀星毒潮（全场毒潮 + 虫群治疗）
                {
                    frameEvents.Add($"N:{u.UnitId}:170");
                    foreach (var e in new List<BattleUnit>(ActiveUnits))
                    {
                        if (e.Team != u.Team && !e.Dead)
                        {
                            e.Dots.Add(new DotEffect { HpPctPerTick = 0.0045f, TicksLeft = 40, Elem = ElementType.Nature });
                            ApplyDamage(u, e, basePower * ElementRules.DamageMultiplier(u.Source.Species.Element, e.Source.Species.Element), false, false);
                        }
                    }
                    foreach (var ally in ActiveUnits)
                        if (ally.Team == u.Team && !ally.Dead) HealUnit(ally, ally.MaxHp * 0.15f);
                    break;
                }
                case "mon_void_drain": // 虚空噬魂魔：虚空窃怒闪（闪现切后 + 抽取26怒气）
                {
                    var vip = FindHighestAtkEnemy(u.Team) ?? primaryTarget;
                    u.X = Math.Clamp(vip.X + (u.Team == 0 ? 22f : -22f), 24f, WIDTH - 24f);
                    u.Y = vip.Y;
                    float stolen = Math.Min(26f, vip.Rage);
                    vip.Rage -= stolen;
                    u.Rage = Math.Min(100f, u.Rage + stolen);
                    frameEvents.Add($"N:{vip.UnitId}:48");
                    ApplyDamage(u, vip, basePower * ElementRules.DamageMultiplier(u.Source.Species.Element, vip.Source.Species.Element), false, false);
                    break;
                }
                case "mon_abyss_bulwark": // 暗渊黑甲禁卫：黑铁震地斩（38%重盾嘲讽 + 震地眩晕）
                {
                    u.Shield += u.MaxHp * 0.38f;
                    u.TauntTimer = 4.0f;
                    frameEvents.Add($"N:{u.UnitId}:92");
                    foreach (var e in new List<BattleUnit>(ActiveUnits))
                    {
                        if (e.Team != u.Team && !e.Dead && Dist(u, e) <= 95f)
                        {
                            e.StunTimer = Math.Max(e.StunTimer, 1.2f);
                            ApplyDamage(u, e, basePower * ElementRules.DamageMultiplier(u.Source.Species.Element, e.Source.Species.Element), false, false);
                        }
                    }
                    break;
                }
                case "mon_wyrm_cataclysm": // ★BOSS 裂渊棘甲魔龙：裂渊魔龙灭世息（全场暗焰破甲灼烧）
                {
                    frameEvents.Add($"N:{u.UnitId}:175");
                    foreach (var e in new List<BattleUnit>(ActiveUnits))
                    {
                        if (e.Team != u.Team && !e.Dead)
                        {
                            frameEvents.Add($"L:{u.UnitId}:{e.UnitId}");
                            e.DefBreakTimer = 4.0f;
                            e.Dots.Add(new DotEffect { HpPctPerTick = 0.005f, TicksLeft = 35, Elem = ElementType.Fire });
                            ApplyDamage(u, e, basePower * ElementRules.DamageMultiplier(u.Source.Species.Element, e.Source.Species.Element), false, true);
                        }
                    }
                    break;
                }
                default: // "dragon_roar" ③ 星穹龙皇炮：全屏巨龙吐息，存活友军越多伤害越高！
                {
                    int allies = ActiveUnits.FindAll(a => a.Team == u.Team && !a.Dead).Count;
                    float allyMul = 1f + allies * 0.15f;
                    frameEvents.Add($"N:{u.UnitId}:165");
                    foreach (var e in new List<BattleUnit>(ActiveUnits))
                    {
                        if (e.Team != u.Team && !e.Dead)
                        {
                            frameEvents.Add($"L:{u.UnitId}:{e.UnitId}");
                            e.DefBreakTimer = 4.0f;
                            e.X = Math.Clamp(e.X + (u.Team == 0 ? 35f : -35f), 24f, WIDTH - 24f);
                            ApplyDamage(u, e, basePower * allyMul * ElementRules.DamageMultiplier(u.Source.Species.Element, e.Source.Species.Element), false, true);
                        }
                    }
                    break;
                }
            }

            // 双灵协战搭档追击弹！
            if (u.PartnerLinked)
            {
                int bolts = (u.Team == 0 && HasBoon("partner_bolt")) ? 2 : 1;
                for (int b = 0; b < bolts; b++)
                {
                    var t = FindLowestHpEnemy(u.Team) ?? primaryTarget;
                    if (t != null && !t.Dead)
                    {
                        frameEvents.Add($"A:{u.UnitId}:{t.UnitId}");
                        ApplyDamage(u, t, u.Atk * 0.65f, false, false);
                    }
                }
            }

            // 奇遇：【双生星魂共鸣】我方放必杀时给另一友军回血回怒！
            if (u.Team == 0 && Stage.Encounter == EncounterType.TwinResonance)
            {
                var others = ActiveUnits.FindAll(a => a.Team == 0 && !a.Dead && a != u);
                if (others.Count > 0)
                {
                    var mate = others[rng.Next(others.Count)];
                    HealUnit(mate, mate.MaxHp * 0.15f);
                    GainRage(mate, 28f);
                    frameEvents.Add($"B:{mate.UnitId}:✨星魂共鸣!");
                }
            }

            // 远征祝福：【必杀回响】45%概率返还50怒气
            if (u.Team == 0 && HasBoon("ult_echo") && rng.NextDouble() < 0.45)
            {
                u.Rage = Math.Min(100f, u.Rage + 50f);
                frameEvents.Add($"B:{u.UnitId}:✦必杀回响!");
            }
        }

        void HealUnit(BattleUnit u, float amt)
        {
            if (u.Dead || amt <= 0) return;
            float real = amt * (u.AntiHealTimer > 0 ? 0.45f : 1f);
            u.Hp = Math.Min(u.MaxHp, u.Hp + real);
            if (real >= 15f) frameEvents.Add($"B:{u.UnitId}:+{(int)real}");
        }

        float ApplyDamage(BattleUnit attacker, BattleUnit target, float rawDmg, bool isTrue, bool isCrit, bool isDot = false)
        {
            if (target.Dead || target.CaptureDazed || rawDmg <= 0f) return 0f;
            if (target.InvulnTimer > 0f && !isDot)
            {
                frameEvents.Add($"B:{target.UnitId}:锁血无敌!");
                return 0f;
            }

            float dmg = rawDmg;
            if (!isTrue)
            {
                dmg *= target.DmgTakenMul;
                float red = target.DefReduction * (target.DefBreakTimer > 0 ? 0.6f : 1f);
                dmg *= 1f - red;
                if (target.DefBreakTimer > 0) dmg *= 1.15f;
            }

            if (attacker != null && !isDot)
            {
                if (attacker.HasEquipSpecial("execute") && (target.Hp / target.MaxHp) < 0.30f)
                {
                    dmg *= 1.75f; isCrit = true;
                }
                if (attacker.Team == 0 && HasBoon("exec_edge") && (target.Hp / target.MaxHp) < 0.35f)
                    dmg *= 1.45f;
            }

            float remain = dmg;
            if (target.Shield > 0 && !isTrue)
            {
                float abs = Math.Min(target.Shield, remain);
                target.Shield -= abs;
                remain -= abs;
            }

            target.Hp -= remain;
            if (attacker != null) attacker.TotalDamage += dmg;

            if (dmg > 1f)
            {
                string tag = isDot ? "D" : (isCrit ? "C" : "H");
                frameEvents.Add($"{tag}:{target.UnitId}:{(int)Math.Round(dmg)}");
            }

            // 濒死保命检测 1：休罗炎狼3阶技能【浴火孤狼】锁血2.5秒+瞬间满怒！
            if (target.Hp <= 0f && !target.UndyingWolfUsed && target.Source.ActiveSkill.Id == "claw_undying")
            {
                target.UndyingWolfUsed = true;
                target.Hp = Math.Max(1f, target.MaxHp * 0.08f);
                target.InvulnTimer = 2.5f;
                target.Rage = 100f;
                frameEvents.Add($"N:{target.UnitId}:65");
                frameEvents.Add($"B:{target.UnitId}:🔥浴火锁血!");
                return dmg;
            }

            // 濒死保命检测 2：传说装备【不灭凤凰纹章】
            if (target.Hp <= 0f && !target.UndyingEmblemUsed && target.HasEquipSpecial("undying_shield"))
            {
                target.UndyingEmblemUsed = true;
                target.Hp = target.MaxHp * 0.15f;
                target.Shield += target.MaxHp * 0.35f;
                GainRage(target, 40f);
                frameEvents.Add($"B:{target.UnitId}:✦凤凰涅槃!");
                return dmg;
            }

            // 亲密度4级“不愿倒下”：每场一次，残留 1 点生命并短暂无敌
            if (target.Hp <= 0f && !target.AffinityResolveUsed && target.Source != null && target.Source.AffinityLevel >= 4)
            {
                target.AffinityResolveUsed = true;
                target.Hp = 1f;
                target.InvulnTimer = 1.2f;
                frameEvents.Add($"B:{target.UnitId}:不愿倒下!");
                return dmg;
            }

            // 濒死保护 3：🐾可捕捉野生奇遇精灵首次归零时，进入3.5秒“💫濒死易抓(成功率96%)”保护窗口，防止玩家输出太猛一刀秒死来不及丢胶囊！
            if (target.Hp <= 0f && target.IsCapturable && !target.IsCaptured)
            {
                target.Hp = 1f;
                target.CaptureDazed = true;
                target.CaptureDazeTimer = 3.8f;
                frameEvents.Add($"B:{target.UnitId}:💫濒死快抓!");
                return dmg;
            }

            if (target.Hp <= 0f)
                HandleDeath(attacker, target);

            return dmg;
        }

        void HandleDeath(BattleUnit killer, BattleUnit victim)
        {
            if (victim == null || victim.DeathHandled) return;
            victim.DeathHandled = true;
            victim.Hp = 0f;

            if (killer != null && !killer.Dead)
            {
                killer.Kills++;
                GainRage(killer, 22f);
                if (killer.Team == 0 && HasBoon("kill_heal"))
                {
                    HealUnit(killer, killer.MaxHp * 0.30f);
                    GainRage(killer, 35f);
                }
                // 限定联动武器【霜月见证者】专属机制：击杀时展开霜月领域，周围友军回怒+回血！
                if (killer.PrimaryFxTag == "fx_frostmoon_trail")
                {
                    frameEvents.Add($"N:{victim.UnitId}:85");
                    frameEvents.Add($"B:{killer.UnitId}:霜月领域!");
                    foreach (var ally in ActiveUnits)
                        if (ally.Team == killer.Team && !ally.Dead && Dist(victim, ally) <= 120f)
                        {
                            GainRage(ally, 22f);
                            HealUnit(ally, ally.MaxHp * 0.10f);
                        }
                }
            }
        }

        BattleUnit FindHighestAtkEnemy(int myTeam)
        {
            BattleUnit best = null; float maxA = -1f;
            foreach (var e in ActiveUnits)
                if (e.Team != myTeam && !e.Dead && !e.CaptureDazed && e.Atk > maxA) { maxA = e.Atk; best = e; }
            return best;
        }

        BattleUnit FindLowestHpEnemy(int myTeam)
        {
            BattleUnit best = null; float minH = float.MaxValue;
            foreach (var e in ActiveUnits)
                if (e.Team != myTeam && !e.Dead && !e.CaptureDazed && e.Hp < minH) { minH = e.Hp; best = e; }
            return best;
        }

        BattleUnit FindOtherEnemy(int myTeam, BattleUnit exclude)
        {
            BattleUnit best = null; float minD = 180f;
            foreach (var e in ActiveUnits)
            {
                if (e.Team == myTeam || e.Dead || e.CaptureDazed || e == exclude) continue;
                float d = Dist(exclude, e);
                if (d < minD) { minD = d; best = e; }
            }
            return best;
        }

        static float Dist(BattleUnit a, BattleUnit b)
        {
            float dx = a.X - b.X, dy = a.Y - b.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }
    }
}
