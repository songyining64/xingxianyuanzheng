using System.Collections.Generic;
using UnityEngine;
using XingXian.Core;

namespace XingXian.Game
{
    // ============ 实时战术自走棋视图 v5：6×4地形棋盘 + 怒气/护盾条 + 实时胶囊捕捉光束 + 限定联动武器特效 ============
    public class BattleView : MonoBehaviour
    {
        const int BattleLayer = 31;
        const float COORD_SCALE = 1.15f;

        class UnitView
        {
            public GameObject Go;
            public SpriteRenderer Body;
            public Transform HpFill;
            public SpriteRenderer HpFillSr;
            public Transform ShieldFill;
            public Transform RageFill;
            public Transform CastRing;
            public SpriteRenderer RingSr;
            public SpriteRenderer Flash;
            public TextMesh CaptureTag;
            public Transform CaptureRing;
            public float CastTimer;
            public float FlashTimer;
            public float LungeTimer;
            public float RecoilTimer;
            public float TrailTimer;
            public float FacingDir = 1f;
            public int UnitId;
            public float Scale = 1f;
            public ElementType Elem = ElementType.Fire;
            public string FxTag;
            public SpriteRenderer StatusBurn, StatusStun, StatusSilence, StatusSlow;
        }

        class Spark
        {
            public Vector3 Pos, Vel;
            public float Life, MaxLife, Size;
            public SpriteRenderer Sr;
            public Color Color;
        }

        class Projectile
        {
            public GameObject Go;
            public SpriteRenderer Sr;
            public Vector3 From, To;
            public float T, Dur, TrailTimer;
            public Color Color;
            public bool IsCapsule;
            public bool CapsuleSuccess;
            public string FxTag;
        }

        class LightningBolt
        {
            public GameObject Go;
            public SpriteRenderer[] Segs;
            public float Life, MaxLife;
            public Color Color;
        }

        class ShockwaveRing
        {
            public GameObject Go;
            public SpriteRenderer Sr;
            public float Life, MaxLife, MaxRadius;
            public Color Color;
        }

        class SkillText
        {
            public GameObject Go;
            public TextMesh Tm;
            public float Life, MaxLife, BaseScale;
            public Vector3 BasePos;
        }

        class DmgNum
        {
            public GameObject Go;
            public SpriteRenderer[] Digits;
            public float Life, MaxLife, BaseScale;
            public Vector3 BasePos;
        }

        readonly Dictionary<int, UnitView> views = new Dictionary<int, UnitView>();
        readonly List<GameObject> arenaProps = new List<GameObject>();
        readonly List<Spark> sparks = new List<Spark>();
        readonly List<DmgNum> dmgNums = new List<DmgNum>();
        readonly List<Projectile> projectiles = new List<Projectile>();
        readonly List<LightningBolt> bolts = new List<LightningBolt>();
        readonly List<ShockwaveRing> shockwaves = new List<ShockwaveRing>();
        readonly List<SkillText> skillTexts = new List<SkillText>();

        static Font cnFont;
        Camera battleCam;
        RenderTexture renderTexture;
        float frameTimer;
        float timeScale = 1.25f;
        bool finished;
        float finishTimer;
        float shakeTimer, shakeAmp;

        public static BattleView Active;
        public float Speed { get; private set; } = 1f;
        public RenderTexture Texture => renderTexture;

        static Font CnFont()
        {
            if (cnFont == null)
                cnFont = Font.CreateDynamicFontFromOSFont(new[] { "PingFang SC", "Microsoft YaHei", "Arial Unicode MS", "Helvetica" }, 48);
            return cnFont;
        }

        static readonly Color[] HpGradient = new Color[8];
        static bool hpGradientInit;

        static void InitHpGradient()
        {
            if (hpGradientInit) return;
            hpGradientInit = true;
            for (int i = 0; i < 8; i++)
                HpGradient[i] = Color.Lerp(new Color(0.95f, 0.30f, 0.32f), new Color(0.28f, 0.96f, 0.48f), i / 7f);
        }

        public static Vector3 SimToWorld(float sx, float sy)
        {
            return new Vector3((sx - BattleSimulator.WIDTH / 2f) * COORD_SCALE, (sy - BattleSimulator.HEIGHT / 2f) * COORD_SCALE, 0f);
        }

        public void Init()
        {
            Active = this;
            InitHpGradient();

            renderTexture = new RenderTexture(960, 560, 16);
            var camGo = new GameObject("BattleCamera");
            battleCam = camGo.AddComponent<Camera>();
            battleCam.orthographic = true;
            battleCam.orthographicSize = 176;
            battleCam.cullingMask = 1 << BattleLayer;
            battleCam.clearFlags = CameraClearFlags.SolidColor;
            battleCam.backgroundColor = new Color(0.02f, 0.03f, 0.11f);
            battleCam.targetTexture = renderTexture;
            battleCam.transform.position = new Vector3(0, 0, -10);

            var arena = MakeProp("Arena", Vector3.zero, new Vector3(640f / 5.12f, 390f / 5.12f, 1f), UIStyle.Starfield(3), new Color(0.85f, 0.88f, 1f, 0.95f), -25);
            MakeProp("MidLine", Vector3.zero, new Vector3(2.2f, 250f, 1f), UIStyle.Glow(), new Color(0.45f, 0.72f, 1f, 0.30f), -22);
            MakeProp("PlanetL", new Vector3(-290, -115, 0), Vector3.one * 58f, UIStyle.Planet(new Color(0.35f, 0.58f, 1f), 0), new Color(1, 1, 1, 0.38f), -24);
            MakeProp("PlanetR", new Vector3(300, 95, 0), Vector3.one * 56f, UIStyle.Planet(new Color(1f, 0.58f, 0.28f), 11), new Color(1, 1, 1, 0.38f), -24);

            BuildTacticalGridVisuals();

            finished = false;
            finishTimer = 0f;
            var sim = GameController.I.ActiveSim;
            if (sim?.CurrentFrame != null)
                ApplyFrame(sim.CurrentFrame);
        }

        GameObject MakeProp(string name, Vector3 pos, Vector3 scale, Sprite sp, Color col, int order)
        {
            var go = new GameObject(name);
            go.layer = BattleLayer;
            go.transform.position = pos;
            go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.color = col;
            sr.sortingOrder = order;
            arenaProps.Add(go);
            return go;
        }

        // 在战场上清晰绘制 6×4 战术地形棋盘格！
        void BuildTacticalGridVisuals()
        {
            var stage = GameController.I.ActiveSim?.Stage;
            if (stage == null) return;

            for (int gx = 0; gx < BattleSimulator.GRID_COLS; gx++)
            {
                for (int gy = 0; gy < BattleSimulator.GRID_ROWS; gy++)
                {
                    BattleSimulator.GridToWorld(gx, gy, out float sx, out float sy);
                    Vector3 wp = SimToWorld(sx, sy);
                    TerrainType tile = stage.Grid[gx, gy];

                    bool playerSide = gx < 3;
                    Color baseCol = playerSide ? new Color(0.16f, 0.35f, 0.72f, 0.16f) : new Color(0.72f, 0.20f, 0.28f, 0.14f);
                    MakeProp($"Cell_{gx}_{gy}", wp, new Vector3(74f, 56f, 1f), UIStyle.WhiteTex(), baseCol, -21);

                    if (tile != TerrainType.Normal)
                    {
                        Color tc = TerrainVisualColor(tile);
                        MakeProp($"TileGlow_{gx}_{gy}", wp, new Vector3(62f / 1.28f, 48f / 1.28f, 1f), UIStyle.Glow(), new Color(tc.r, tc.g, tc.b, 0.52f), -20);

                        var lbl = new GameObject("TileLbl");
                        lbl.layer = BattleLayer;
                        lbl.transform.position = wp + new Vector3(0, -18f, 0);
                        lbl.transform.localScale = Vector3.one * 7.5f;
                        var tm = lbl.AddComponent<TextMesh>();
                        tm.font = CnFont();
                        tm.text = TerrainRules.Name(tile);
                        tm.fontSize = 32;
                        tm.characterSize = 0.25f;
                        tm.anchor = TextAnchor.MiddleCenter;
                        tm.color = new Color(tc.r, tc.g, tc.b, 0.88f);
                        var mr = lbl.GetComponent<MeshRenderer>();
                        if (tm.font != null) mr.material = tm.font.material;
                        mr.sortingOrder = -19;
                        arenaProps.Add(lbl);
                    }
                }
            }
        }

        public static Color TerrainVisualColor(TerrainType t) => t switch
        {
            TerrainType.EnergySpring => new Color(0.32f, 0.88f, 1.00f),
            TerrainType.Magma => new Color(1.00f, 0.42f, 0.14f),
            TerrainType.Bastion => new Color(0.95f, 0.82f, 0.35f),
            TerrainType.MistBrush => new Color(0.32f, 0.95f, 0.58f),
            TerrainType.RelicChest => new Color(1.00f, 0.72f, 0.18f),
            _ => new Color(0.5f, 0.6f, 0.8f)
        };

        public void ToggleSpeed()
        {
            Speed = Speed < 1.5f ? 2f : (Speed < 2.5f ? 3f : 1f);
        }

        public void PlayCapsuleThrowEffect(Vector3 targetPos, bool success)
        {
            Vector3 start = new Vector3(-250f, -20f, 0f);
            var go = new GameObject("CaptureCapsule");
            go.layer = BattleLayer;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = UIStyle.Glow();
            sr.color = new Color(1f, 0.92f, 0.30f, 1f);
            sr.sortingOrder = 18;
            sr.transform.localScale = Vector3.one * 15f;
            go.transform.position = start;
            projectiles.Add(new Projectile
            {
                Go = go, Sr = sr, From = start, To = targetPos,
                T = 0f, Dur = 0.28f, Color = new Color(1f, 0.88f, 0.25f),
                IsCapsule = true, CapsuleSuccess = success
            });
        }

        void TriggerShake(float amp, float dur)
        {
            shakeAmp = Mathf.Max(shakeAmp, amp);
            shakeTimer = Mathf.Max(shakeTimer, dur);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            UpdateCameraShake(dt);
            UpdateSparks(dt);
            UpdateDamageNumbers(dt);
            UpdateProjectiles(dt);
            UpdateBolts(dt);
            UpdateShockwaves(dt);
            UpdateSkillTexts(dt);

            if (finished)
            {
                finishTimer += dt;
                if (finishTimer > 1.25f)
                {
                    CleanupObjects();
                    GameController.I.OnLiveBattleFinished();
                    enabled = false;
                }
                return;
            }

            var sim = GameController.I.ActiveSim;
            if (sim == null) { finished = true; return; }

            frameTimer += dt * timeScale * Speed;
            const float tickDur = 0.1f;
            while (frameTimer >= tickDur && !sim.IsFinished)
            {
                frameTimer -= tickDur;
                var frame = sim.StepTick();
                ApplyFrame(frame);
            }
            if (sim.IsFinished) finished = true;

            AnimateViewsContinuous(dt);
        }

        void UpdateCameraShake(float dt)
        {
            if (battleCam == null) return;
            if (shakeTimer > 0)
            {
                shakeTimer -= dt;
                float k = Mathf.Clamp01(shakeTimer / 0.18f);
                battleCam.transform.position = new Vector3(
                    (Random.value - 0.5f) * 2f * shakeAmp * k,
                    (Random.value - 0.5f) * 2f * shakeAmp * k,
                    -10f);
                if (shakeTimer <= 0) shakeAmp = 0;
            }
            else battleCam.transform.position = new Vector3(0, 0, -10f);
        }

        void AnimateViewsContinuous(float dt)
        {
            foreach (var v in views.Values)
            {
                if (v.Go == null || !v.Go.activeSelf) continue;
                v.FlashTimer = Mathf.Max(0, v.FlashTimer - dt);
                v.LungeTimer = Mathf.Max(0, v.LungeTimer - dt);
                v.RecoilTimer = Mathf.Max(0, v.RecoilTimer - dt);
                v.CastTimer = Mathf.Max(0, v.CastTimer - dt);

                float flashP = v.FlashTimer / 0.14f;
                v.Flash.color = new Color(1f, 1f, 1f, flashP * 0.72f);
                v.Flash.gameObject.SetActive(v.FlashTimer > 0);

                float lungeK = Mathf.Sin(Mathf.Clamp01(v.LungeTimer / 0.15f) * Mathf.PI);
                float recoilK = Mathf.Sin(Mathf.Clamp01(v.RecoilTimer / 0.12f) * Mathf.PI);
                float sx = v.Scale * (1f + lungeK * 0.22f - recoilK * 0.12f);
                float sy = v.Scale * (1f - lungeK * 0.10f + recoilK * 0.14f);
                v.Go.transform.localScale = new Vector3(sx, sy, 1f);

                bool ringOn = v.CastTimer > 0;
                v.CastRing.gameObject.SetActive(ringOn);
                if (ringOn)
                {
                    float p = 1f - v.CastTimer / 0.45f;
                    float worldSize = 32f + p * 82f;
                    v.CastRing.localScale = Vector3.one * (worldSize / 1.28f / v.Scale);
                    var c = SpriteFactory.ElementColor(v.Elem);
                    v.RingSr.color = new Color(c.r, c.g, c.b, (1f - p) * 0.92f);
                }

                // 限定联动武器特效（如 fx_frostmoon_trail 霜月见证者）：环绕月白星芒粒子！
                if (!string.IsNullOrEmpty(v.FxTag))
                {
                    v.TrailTimer += dt;
                    if (v.TrailTimer >= 0.09f)
                    {
                        v.TrailTimer = 0f;
                        float ang = Time.time * 4.2f + v.UnitId;
                        Vector3 orbit = v.Go.transform.position + new Vector3(Mathf.Cos(ang) * 24f, Mathf.Sin(ang) * 16f, 0);
                        MakeSpark(orbit, new Vector3(0, 18f, 0), 0.34f, 4.2f, new Color(0.78f, 0.95f, 1f, 0.95f));
                    }
                }

                if (v.CaptureRing != null && v.CaptureRing.gameObject.activeSelf)
                {
                    float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.14f;
                    v.CaptureRing.localScale = Vector3.one * (68f / 1.28f / v.Scale * pulse);
                }
            }
        }

        void ApplyFrame(BattleFrame frame)
        {
            if (frame == null) return;
            var activeIds = new HashSet<int>();
            foreach (var uf in frame.Units)
            {
                activeIds.Add(uf.UnitId);
                var view = GetOrCreateView(uf);
                if (uf.Dead)
                {
                    if (view.Go.activeSelf)
                    {
                        Color ec = uf.IsCaptured ? new Color(1f, 0.90f, 0.25f) : SpriteFactory.ElementColor(view.Elem);
                        SpawnDeathParticles(view.Go.transform.position, ec);
                        SpawnShockwave(view.Go.transform.position, uf.IsCaptured ? 78f : 56f, ec, 0.32f);
                        TriggerShake(4.2f, 0.12f);
                    }
                    view.Go.SetActive(false);
                    continue;
                }
                view.Go.SetActive(true);

                Vector3 wp = SimToWorld(uf.X, uf.Y);
                wp.y += Mathf.Sin(Time.time * 2.5f + uf.UnitId * 1.7f) * 2.6f;

                view.FacingDir = uf.Team == 0 ? 1f : -1f;
                view.Body.flipX = view.FacingDir < 0;

                if (uf.Attacking)
                {
                    view.LungeTimer = 0.15f;
                    Color sc = view.FxTag == "fx_frostmoon_trail" ? new Color(0.82f, 0.96f, 1f) : SpriteFactory.ElementColor(view.Elem);
                    SpawnHitSparks(wp + new Vector3(view.FacingDir * 14f, 0, 0), view.FacingDir, sc);
                }
                if (uf.Casting)
                {
                    view.CastTimer = 0.45f;
                    GameAudio.Play(GameAudio.Cast);
                }

                float lungeShift = Mathf.Sin(Mathf.Clamp01(view.LungeTimer / 0.15f) * Mathf.PI) * 13f * view.FacingDir;
                float recoilShift = -Mathf.Sin(Mathf.Clamp01(view.RecoilTimer / 0.12f) * Mathf.PI) * 7f * view.FacingDir;
                view.Go.transform.position = wp + new Vector3(lungeShift + recoilShift, 0, 0);

                // 血条
                float pct = Mathf.Clamp01(uf.Hp / Mathf.Max(1f, uf.MaxHp));
                view.HpFill.localScale = new Vector3(pct, 1, 1);
                view.HpFill.localPosition = new Vector3(-(1 - pct) * 0.6875f, 0, 0);
                view.HpFillSr.color = HpGradient[Mathf.Clamp((int)(pct * 7), 0, 7)];

                // 护盾条
                float spct = Mathf.Clamp01(uf.Shield / Mathf.Max(1f, uf.MaxHp));
                view.ShieldFill.gameObject.SetActive(spct > 0.01f);
                if (spct > 0.01f)
                {
                    view.ShieldFill.localScale = new Vector3(spct, 1, 1);
                    view.ShieldFill.localPosition = new Vector3(-(1 - spct) * 0.6875f, 0, 0);
                }

                // 怒气条（满100释放携带专属技，橙金色醒目显示！）
                float rpct = Mathf.Clamp01(uf.Rage / 100f);
                view.RageFill.localScale = new Vector3(rpct, 1, 1);
                view.RageFill.localPosition = new Vector3(-(1 - rpct) * 0.6875f, 0, 0);

                // 野生奇遇可捕捉标记
                if (view.CaptureTag != null)
                {
                    bool showCap = uf.IsCapturable && !uf.IsCaptured;
                    view.CaptureTag.gameObject.SetActive(showCap);
                    view.CaptureRing.gameObject.SetActive(showCap);
                    if (showCap)
                    {
                        view.CaptureTag.text = uf.CaptureDazed ? "★濒死快抓(96%)!" : "●可捕捉";
                        view.CaptureTag.color = uf.CaptureDazed ? new Color(1f, 0.92f, 0.22f) : new Color(0.45f, 1f, 0.72f);
                    }
                }

                int idx = 0;
                void SetSt(SpriteRenderer s, bool on, float offX)
                {
                    s.gameObject.SetActive(on);
                    if (on) { s.transform.localPosition = new Vector3((offX * idx - 12f) / view.Scale, 52f / view.Scale, 0); idx++; }
                }
                SetSt(view.StatusBurn, uf.Burning, 15);
                SetSt(view.StatusStun, uf.StunTimer > 0, 15);
                SetSt(view.StatusSilence, uf.SilenceTimer > 0, 15);
                SetSt(view.StatusSlow, uf.SlowTimer > 0, 15);
            }

            var toRemove = new List<int>();
            foreach (var kv in views)
                if (!activeIds.Contains(kv.Key)) toRemove.Add(kv.Key);
            foreach (var id in toRemove)
            {
                Destroy(views[id].Go);
                views.Remove(id);
            }

            foreach (var ev in frame.Events)
            {
                var parts = ev.Split(':');
                if (parts.Length < 2) continue;
                string kind = parts[0];

                if ((kind == "H" || kind == "D" || kind == "C") && parts.Length >= 3)
                {
                    bool isDot = kind == "D";
                    bool isCrit = kind == "C";
                    if (!int.TryParse(parts[1], out var uid) || !views.TryGetValue(uid, out var v)) continue;
                    if (!int.TryParse(parts[2], out var amt) || amt <= 0) continue;

                    if (!isDot) { v.FlashTimer = 0.13f; v.RecoilTimer = 0.12f; }
                    if (isCrit) { TriggerShake(6.0f, 0.14f); GameAudio.Play(GameAudio.Crit); }

                    Color c = isCrit ? new Color(1f, 0.86f, 0.22f)
                        : isDot ? new Color(0.55f, 1f, 0.65f)
                        : amt >= 900 ? new Color(1f, 0.50f, 0.35f)
                        : Color.white;
                    SpawnDamageNumber(v.Go.transform.position + new Vector3((Random.value - 0.5f) * 14f, 48, 0), amt, c, isCrit);
                }
                else if (kind == "S" && parts.Length >= 3)
                {
                    if (int.TryParse(parts[1], out var sid) && views.TryGetValue(sid, out var sv))
                    {
                        string desc = ev.Substring(3 + parts[1].Length);
                        SpawnSkillText(sv.Go.transform.position + new Vector3(0, 70, 0), desc, Color.Lerp(SpriteFactory.ElementColor(sv.Elem), Color.white, 0.32f), 12.5f);
                    }
                }
                else if (kind == "B" && parts.Length >= 3)
                {
                    if (int.TryParse(parts[1], out var bid) && views.TryGetValue(bid, out var bv))
                    {
                        string desc = ev.Substring(3 + parts[1].Length);
                        SpawnSkillText(bv.Go.transform.position + new Vector3(0, 58, 0), desc, new Color(1f, 0.92f, 0.38f), 10.5f);
                    }
                }
                else if (kind == "A" && parts.Length >= 3)
                {
                    if (int.TryParse(parts[1], out var aid) && int.TryParse(parts[2], out var tid)
                        && views.TryGetValue(aid, out var av) && views.TryGetValue(tid, out var tv))
                    {
                        Color pc = av.FxTag == "fx_frostmoon_trail" ? new Color(0.82f, 0.96f, 1f) : SpriteFactory.ElementColor(av.Elem);
                        SpawnProjectile(av.Go.transform.position, tv.Go.transform.position, pc, av.FxTag);
                    }
                }
                else if (kind == "L" && parts.Length >= 3)
                {
                    if (int.TryParse(parts[1], out var fid) && int.TryParse(parts[2], out var tid)
                        && views.TryGetValue(fid, out var fv) && views.TryGetValue(tid, out var tv))
                    {
                        SpawnLightningBolt(fv.Go.transform.position, tv.Go.transform.position, Color.Lerp(SpriteFactory.ElementColor(fv.Elem), new Color(0.55f, 0.95f, 1f), 0.5f));
                        GameAudio.Play(GameAudio.Zap);
                    }
                }
                else if (kind == "N" && parts.Length >= 3)
                {
                    if (int.TryParse(parts[1], out var nid) && float.TryParse(parts[2], out var rad) && views.TryGetValue(nid, out var nv))
                    {
                        var ec = nv.FxTag == "fx_frostmoon_trail" ? new Color(0.80f, 0.95f, 1f) : SpriteFactory.ElementColor(nv.Elem);
                        SpawnShockwave(nv.Go.transform.position, rad * 1.12f, ec, 0.38f);
                        if (rad >= 80f) TriggerShake(7.5f, 0.18f);
                    }
                }
            }
        }

        void SpawnDamageNumber(Vector3 pos, int amount, Color c, bool isCrit)
        {
            var go = new GameObject("DmgNum");
            go.layer = BattleLayer;
            string str = isCrit ? amount + "!" : amount.ToString();
            var digits = new SpriteRenderer[str.Length];
            float w = 13.5f;
            for (int i = 0; i < str.Length; i++)
            {
                var d = new GameObject("d");
                d.layer = BattleLayer;
                d.transform.SetParent(go.transform, false);
                d.transform.localPosition = new Vector3((i - (str.Length - 1) / 2f) * w, 0, 0);
                var sr = d.AddComponent<SpriteRenderer>();
                sr.sprite = SpriteFactory.Digit(str[i]);
                sr.color = c;
                sr.sortingOrder = isCrit ? 15 : 12;
                d.transform.localScale = Vector3.one * 10.5f;
                digits[i] = sr;
            }
            go.transform.position = pos;
            float baseScale = isCrit ? 1.45f : 0.95f;
            float life = isCrit ? 0.85f : 0.66f;
            dmgNums.Add(new DmgNum { Go = go, Digits = digits, Life = life, MaxLife = life, BaseScale = baseScale, BasePos = pos });
        }

        void UpdateDamageNumbers(float dt)
        {
            for (int i = dmgNums.Count - 1; i >= 0; i--)
            {
                var n = dmgNums[i];
                n.Life -= dt;
                if (n.Life <= 0) { Destroy(n.Go); dmgNums.RemoveAt(i); continue; }
                float a = Mathf.Clamp01(n.Life / n.MaxLife);
                n.Go.transform.position = n.BasePos + new Vector3(0, (1f - a) * 16f, 0);
                float pop = Mathf.Sin(Mathf.Clamp01((1f - a) * 4.5f) * Mathf.PI);
                n.Go.transform.localScale = Vector3.one * (n.BaseScale + pop * 0.45f);
                foreach (var sr in n.Digits)
                {
                    var cc = sr.color;
                    sr.color = new Color(cc.r, cc.g, cc.b, Mathf.Min(1f, a * 1.7f));
                }
            }
        }

        void SpawnSkillText(Vector3 pos, string text, Color c, float baseScale)
        {
            var go = new GameObject("SkillText");
            go.layer = BattleLayer;
            var tm = go.AddComponent<TextMesh>();
            tm.font = CnFont();
            tm.text = text;
            tm.fontSize = 42;
            tm.fontStyle = FontStyle.Bold;
            tm.characterSize = 0.27f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            var mr = go.GetComponent<MeshRenderer>();
            if (tm.font != null) mr.material = tm.font.material;
            mr.sortingOrder = 16;
            tm.color = new Color(c.r, c.g, c.b, 1f);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * baseScale;
            skillTexts.Add(new SkillText { Go = go, Tm = tm, Life = 1.05f, MaxLife = 1.05f, BaseScale = baseScale, BasePos = pos });
        }

        void UpdateSkillTexts(float dt)
        {
            for (int i = skillTexts.Count - 1; i >= 0; i--)
            {
                var s = skillTexts[i];
                s.Life -= dt;
                if (s.Life <= 0 || s.Tm == null) { Destroy(s.Go); skillTexts.RemoveAt(i); continue; }
                float a = Mathf.Clamp01(s.Life / s.MaxLife);
                s.Go.transform.position = s.BasePos + new Vector3(0, (1f - a) * 15f, 0);
                float pop = Mathf.Sin(Mathf.Clamp01((1f - a) * 4f) * Mathf.PI);
                s.Go.transform.localScale = Vector3.one * s.BaseScale * (1f + pop * 0.32f);
                var cc = s.Tm.color;
                s.Tm.color = new Color(cc.r, cc.g, cc.b, Mathf.Min(1f, a * 1.8f));
            }
        }

        void SpawnProjectile(Vector3 from, Vector3 to, Color c, string fxTag)
        {
            var go = new GameObject("Projectile");
            go.layer = BattleLayer;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = UIStyle.Glow();
            sr.color = Color.Lerp(c, Color.white, 0.38f);
            sr.sortingOrder = 9;
            sr.transform.localScale = Vector3.one * (fxTag == "fx_frostmoon_trail" ? 11.5f : 8.5f);
            go.transform.position = from;
            projectiles.Add(new Projectile { Go = go, Sr = sr, From = from, To = to, T = 0, Dur = 0.15f, Color = c, FxTag = fxTag });
        }

        void UpdateProjectiles(float dt)
        {
            for (int i = projectiles.Count - 1; i >= 0; i--)
            {
                var p = projectiles[i];
                p.T += dt;
                p.TrailTimer += dt;
                float k = Mathf.Clamp01(p.T / p.Dur);
                Vector3 pos = Vector3.Lerp(p.From, p.To, k);
                if (p.IsCapsule) pos.y += Mathf.Sin(k * Mathf.PI) * 52f; // 捕捉胶囊抛物线高弧投掷！
                p.Go.transform.position = pos;

                float interval = p.FxTag == "fx_frostmoon_trail" || p.IsCapsule ? 0.018f : 0.032f;
                if (p.TrailTimer >= interval)
                {
                    p.TrailTimer = 0f;
                    MakeSpark(pos, Vector3.zero, p.IsCapsule ? 0.25f : 0.16f, p.IsCapsule ? 5.5f : 4.2f, p.Color);
                }
                if (k >= 1f)
                {
                    if (p.IsCapsule)
                    {
                        SpawnShockwave(p.To, p.CapsuleSuccess ? 95f : 45f, p.CapsuleSuccess ? new Color(1f, 0.90f, 0.25f) : new Color(0.6f, 0.8f, 1f), 0.42f);
                        TriggerShake(p.CapsuleSuccess ? 7.5f : 3.5f, 0.16f);
                    }
                    else
                    {
                        SpawnHitSparks(p.To, 0, p.Color);
                    }
                    Destroy(p.Go);
                    projectiles.RemoveAt(i);
                }
            }
        }

        void SpawnLightningBolt(Vector3 from, Vector3 to, Color c)
        {
            var root = new GameObject("Lightning");
            root.layer = BattleLayer;
            int segCount = 5;
            var pts = new Vector3[segCount + 1];
            pts[0] = from;
            pts[segCount] = to;
            Vector3 dir = to - from;
            Vector3 perp = new Vector3(-dir.y, dir.x, 0).normalized;
            for (int i = 1; i < segCount; i++)
            {
                float t = i / (float)segCount;
                pts[i] = Vector3.Lerp(from, to, t) + perp * ((Random.value - 0.5f) * 26f);
            }

            var segs = new SpriteRenderer[segCount];
            for (int i = 0; i < segCount; i++)
            {
                var seg = new GameObject("seg");
                seg.layer = BattleLayer;
                seg.transform.SetParent(root.transform, false);
                var sr = seg.AddComponent<SpriteRenderer>();
                sr.sprite = UIStyle.WhiteTex();
                sr.color = Color.Lerp(c, Color.white, 0.5f);
                sr.sortingOrder = 11;
                Vector3 mid = (pts[i] + pts[i + 1]) * 0.5f;
                Vector3 d = pts[i + 1] - pts[i];
                seg.transform.position = mid;
                seg.transform.localScale = new Vector3(d.magnitude, 3.2f, 1f);
                seg.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                segs[i] = sr;
            }
            SpawnHitSparks(to, 0, c);
            bolts.Add(new LightningBolt { Go = root, Segs = segs, Life = 0.22f, MaxLife = 0.22f, Color = c });
        }

        void UpdateBolts(float dt)
        {
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                var b = bolts[i];
                b.Life -= dt;
                if (b.Life <= 0) { Destroy(b.Go); bolts.RemoveAt(i); continue; }
                float a = Mathf.Clamp01(b.Life / b.MaxLife);
                foreach (var sr in b.Segs)
                {
                    sr.color = new Color(b.Color.r, b.Color.g, b.Color.b, a);
                    var sc = sr.transform.localScale;
                    sr.transform.localScale = new Vector3(sc.x, 1.2f + a * 2.8f, 1f);
                }
            }
        }

        void SpawnShockwave(Vector3 pos, float maxRadius, Color c, float dur)
        {
            var go = new GameObject("Shockwave");
            go.layer = BattleLayer;
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = UIStyle.Ring();
            sr.color = Color.Lerp(c, Color.white, 0.35f);
            sr.sortingOrder = 10;
            shockwaves.Add(new ShockwaveRing { Go = go, Sr = sr, Life = dur, MaxLife = dur, MaxRadius = maxRadius, Color = c });

            int sparkN = maxRadius >= 80f ? 14 : 7;
            for (int i = 0; i < sparkN; i++)
            {
                float ang = (i / (float)sparkN) * Mathf.PI * 2f + Random.value * 0.4f;
                float spd = maxRadius * (2.2f + Random.value * 1.2f);
                MakeSpark(pos, new Vector3(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd, 0), dur * 0.95f, 4.2f, Color.Lerp(c, Color.white, 0.4f));
            }
        }

        void UpdateShockwaves(float dt)
        {
            for (int i = shockwaves.Count - 1; i >= 0; i--)
            {
                var sw = shockwaves[i];
                sw.Life -= dt;
                if (sw.Life <= 0) { Destroy(sw.Go); shockwaves.RemoveAt(i); continue; }
                float p = 1f - sw.Life / sw.MaxLife;
                float r = Mathf.Lerp(16f, sw.MaxRadius * 2f, 1f - (1f - p) * (1f - p));
                sw.Go.transform.localScale = Vector3.one * (r / 1.28f);
                sw.Sr.color = new Color(sw.Color.r, sw.Color.g, sw.Color.b, (1f - p) * 0.92f);
            }
        }

        UnitView GetOrCreateView(UnitFrame uf)
        {
            if (views.TryGetValue(uf.UnitId, out var v)) return v;

            var go = new GameObject("Unit_" + uf.UnitId);
            go.layer = BattleLayer;

            var sp = uf.SpiritRef;
            float S = sp != null ? (54f + 7f * sp.EvoStage + (uf.IsBoss ? 12f : 0f)) : 46f;
            if (uf.IsClone) S *= 0.82f;
            ElementType elem = sp != null ? sp.Species.Element : ElementType.Light;

            string fxTag = null;
            if (sp?.Equips != null)
                foreach (var eq in sp.Equips)
                    if (!string.IsNullOrEmpty(eq.Template.FxTag)) { fxTag = eq.Template.FxTag; break; }

            var shadow = new GameObject("Shadow");
            shadow.layer = BattleLayer;
            shadow.transform.SetParent(go.transform, false);
            shadow.transform.localPosition = new Vector3(0, -0.40f, 0);
            shadow.transform.localScale = new Vector3(64f / 0.64f / S, 18f / 0.64f / S, 1f);
            var sh = shadow.AddComponent<SpriteRenderer>();
            sh.sprite = UIStyle.Shadow();
            sh.sortingOrder = 0;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 2;
            sr.sprite = sp != null ? SpriteFactory.Get(sp) : UIStyle.Glow();
            if (uf.IsClone) sr.color = new Color(0.8f, 0.7f, 1f, 0.72f);
            go.transform.localScale = Vector3.one * S;

            var flash = new GameObject("Flash");
            flash.layer = BattleLayer;
            flash.transform.SetParent(go.transform, false);
            var fr = flash.AddComponent<SpriteRenderer>();
            fr.sprite = UIStyle.Glow();
            fr.sortingOrder = 5;
            flash.transform.localScale = Vector3.one * (64f / 1.28f / S);
            flash.SetActive(false);

            // 血条
            var hpBg = new GameObject("HpBg");
            hpBg.layer = BattleLayer;
            hpBg.transform.SetParent(go.transform, false);
            hpBg.transform.localPosition = new Vector3(0, 41f / S, 0);
            hpBg.transform.localScale = new Vector3(38f / 1.375f / S, 7f / 0.3125f / S, 1f);
            var hb = hpBg.AddComponent<SpriteRenderer>();
            hb.sprite = MakeBarSprite(44, 10, new Color(0.04f, 0.05f, 0.12f, 0.92f));
            hb.sortingOrder = 3;

            var hpFill = new GameObject("HpFill");
            hpFill.layer = BattleLayer;
            hpFill.transform.SetParent(hpBg.transform, false);
            var hf = hpFill.AddComponent<SpriteRenderer>();
            hf.sprite = MakeBarSprite(40, 6, UIStyle.HpGreen);
            hf.sortingOrder = 4;

            var shieldFill = new GameObject("ShieldFill");
            shieldFill.layer = BattleLayer;
            shieldFill.transform.SetParent(hpBg.transform, false);
            var sf = shieldFill.AddComponent<SpriteRenderer>();
            sf.sprite = MakeBarSprite(40, 6, new Color(0.45f, 0.95f, 1f, 0.85f));
            sf.sortingOrder = 5;
            shieldFill.SetActive(false);

            // 怒气必杀条（橙金色）
            var rageBg = new GameObject("RageBg");
            rageBg.layer = BattleLayer;
            rageBg.transform.SetParent(go.transform, false);
            rageBg.transform.localPosition = new Vector3(0, 34.5f / S, 0);
            rageBg.transform.localScale = new Vector3(38f / 1.375f / S, 4f / 0.3125f / S, 1f);
            var rb = rageBg.AddComponent<SpriteRenderer>();
            rb.sprite = MakeBarSprite(44, 8, new Color(0.04f, 0.05f, 0.14f, 0.88f));
            rb.sortingOrder = 3;

            var rageFill = new GameObject("RageFill");
            rageFill.layer = BattleLayer;
            rageFill.transform.SetParent(rageBg.transform, false);
            var rf = rageFill.AddComponent<SpriteRenderer>();
            rf.sprite = MakeBarSprite(40, 5, new Color(1.0f, 0.72f, 0.18f, 1f));
            rf.sortingOrder = 4;

            var ring = new GameObject("Ring");
            ring.layer = BattleLayer;
            ring.transform.SetParent(go.transform, false);
            var rr = ring.AddComponent<SpriteRenderer>();
            rr.sprite = UIStyle.Ring();
            rr.sortingOrder = 1;
            ring.SetActive(false);

            // 野生奇遇可抓光圈与提示字
            var capRingGo = new GameObject("CapRing");
            capRingGo.layer = BattleLayer;
            capRingGo.transform.SetParent(go.transform, false);
            var crSr = capRingGo.AddComponent<SpriteRenderer>();
            crSr.sprite = UIStyle.Ring();
            crSr.color = new Color(1f, 0.90f, 0.25f, 0.85f);
            crSr.sortingOrder = 1;
            capRingGo.SetActive(false);

            var capLblGo = new GameObject("CapTag");
            capLblGo.layer = BattleLayer;
            capLblGo.transform.SetParent(go.transform, false);
            capLblGo.transform.localPosition = new Vector3(0, 54f / S, 0);
            capLblGo.transform.localScale = Vector3.one * (8.5f / S);
            var capTm = capLblGo.AddComponent<TextMesh>();
            capTm.font = CnFont();
            capTm.fontSize = 36;
            capTm.fontStyle = FontStyle.Bold;
            capTm.characterSize = 0.28f;
            capTm.anchor = TextAnchor.MiddleCenter;
            var capMr = capLblGo.GetComponent<MeshRenderer>();
            if (capTm.font != null) capMr.material = capTm.font.material;
            capMr.sortingOrder = 14;
            capLblGo.SetActive(false);

            var st = new SpriteRenderer[4];
            MakeStatusIcon(go.transform, "Burn", new Color(1f, 0.42f, 0.12f), S, out st[0]);
            MakeStatusIcon(go.transform, "Stun", new Color(1f, 0.9f, 0.2f), S, out st[1]);
            MakeStatusIcon(go.transform, "Silence", new Color(0.7f, 0.5f, 1f), S, out st[2]);
            MakeStatusIcon(go.transform, "Slow", new Color(0.4f, 0.8f, 1f), S, out st[3]);
            for (int k = 0; k < 4; k++) st[k].gameObject.SetActive(false);

            v = new UnitView
            {
                Go = go, Body = sr,
                HpFill = hpFill.transform, HpFillSr = hf,
                ShieldFill = shieldFill.transform,
                RageFill = rageFill.transform,
                CastRing = ring.transform, RingSr = rr, Flash = fr,
                CaptureTag = capTm, CaptureRing = capRingGo.transform,
                UnitId = uf.UnitId, Scale = S, Elem = elem, FxTag = fxTag,
                StatusBurn = st[0], StatusStun = st[1], StatusSilence = st[2], StatusSlow = st[3]
            };
            views[uf.UnitId] = v;
            return v;
        }

        void MakeStatusIcon(Transform parent, string name, Color c, float S, out SpriteRenderer sr)
        {
            var go = new GameObject(name);
            go.layer = BattleLayer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0, 52f / S, 0);
            go.transform.localScale = Vector3.one * (12f / 1.28f / S);
            sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = UIStyle.Glow();
            sr.color = c;
            sr.sortingOrder = 6;
        }

        static readonly Dictionary<Color, Sprite> barCache = new Dictionary<Color, Sprite>();
        Sprite MakeBarSprite(int w, int h, Color c)
        {
            if (barCache.TryGetValue(c, out var cached)) return cached;
            var tex = new Texture2D(w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float border = Mathf.Min(x, y, w - 1 - x, h - 1 - y);
                    tex.SetPixel(x, y, border < 1 ? new Color(c.r, c.g, c.b, 1f) : c);
                }
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 32f);
            barCache[c] = sp;
            return sp;
        }

        Spark MakeSpark(Vector3 pos, Vector3 vel, float life, float size, Color c)
        {
            var go = new GameObject("Spark");
            go.layer = BattleLayer;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = UIStyle.Glow();
            sr.color = c;
            sr.sortingOrder = 8;
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * size;
            var sp = new Spark { Pos = pos, Vel = vel, Life = life, MaxLife = life, Size = size, Sr = sr, Color = c };
            sparks.Add(sp);
            return sp;
        }

        void SpawnHitSparks(Vector3 pos, float dirX, Color c)
        {
            for (int i = 0; i < 5; i++)
            {
                float vx = dirX != 0 ? dirX * (65 + Random.value * 110) : (Random.value - 0.5f) * 180;
                var vel = new Vector3(vx, (Random.value - 0.5f) * 95, 0);
                MakeSpark(pos + new Vector3(0, 12, 0), vel, 0.20f + Random.value * 0.16f,
                    2.8f + Random.value * 3.4f, Color.Lerp(c, Color.white, 0.3f));
            }
        }

        void SpawnDeathParticles(Vector3 pos, Color c)
        {
            for (int i = 0; i < 10; i++)
            {
                var vel = new Vector3((Random.value - 0.5f) * 210, (Random.value - 0.5f) * 210, 0);
                MakeSpark(pos, vel, 0.40f + Random.value * 0.32f,
                    3.5f + Random.value * 4.5f, Color.Lerp(c, Color.white, 0.42f));
            }
        }

        void UpdateSparks(float dt)
        {
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i];
                s.Life -= dt;
                if (s.Life <= 0) { Destroy(s.Sr.gameObject); sparks.RemoveAt(i); continue; }
                s.Pos += s.Vel * dt;
                s.Vel *= 0.90f;
                s.Sr.transform.position = s.Pos;
                float a = Mathf.Clamp01(s.Life / s.MaxLife);
                var c = s.Color;
                s.Sr.color = new Color(c.r, c.g, c.b, a);
                s.Sr.transform.localScale = Vector3.one * s.Size * (0.45f + a * 0.55f);
            }
        }

        void CleanupObjects()
        {
            if (battleCam != null) Destroy(battleCam.gameObject);
            foreach (var p in arenaProps) if (p != null) Destroy(p);
            foreach (var v in views.Values) if (v.Go != null) Destroy(v.Go);
            foreach (var s in sparks) if (s.Sr != null) Destroy(s.Sr.gameObject);
            foreach (var n in dmgNums) if (n.Go != null) Destroy(n.Go);
            foreach (var p in projectiles) if (p.Go != null) Destroy(p.Go);
            foreach (var b in bolts) if (b.Go != null) Destroy(b.Go);
            foreach (var sw in shockwaves) if (sw.Go != null) Destroy(sw.Go);
            foreach (var s in skillTexts) if (s.Go != null) Destroy(s.Go);
            arenaProps.Clear();
            views.Clear();
            sparks.Clear();
            dmgNums.Clear();
            projectiles.Clear();
            bolts.Clear();
            shockwaves.Clear();
            skillTexts.Clear();
        }

        void OnDestroy()
        {
            CleanupObjects();
            if (renderTexture != null) { renderTexture.Release(); Destroy(renderTexture); }
        }
    }
}
