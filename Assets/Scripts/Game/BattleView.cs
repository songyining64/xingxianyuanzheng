using System.Collections.Generic;
using UnityEngine;
using XingXian.Core;

namespace XingXian.Game
{
    // ============ 实时战术自走棋视图 v6：实景手绘战场地图 + 奇幻符文棋盘格 + Kenney CC0 刀光法阵粒子 + 高清防重叠描边跳字 ============
    public class BattleView : MonoBehaviour
    {
        const int BattleLayer = 31;
        const float COORD_SCALE = 0.92f;
        const float GRID_Y_OFFSET = -14f; // 让 6×4 战术棋盘稳稳落在手绘场景的中央林间/冰原/荒谷地面上，上方露出远景森林雪山！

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
            public Transform CastBurst;
            public SpriteRenderer BurstSr;
            public SpriteRenderer Flash;
            public TextMesh CaptureTag;
            public Transform CaptureRing;
            public TextMesh BossTag;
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
            public bool IsMonster;
            public int PopupSlot;          // 轮换伤害跳字槽位(0/1/2)，彻底杜绝数字与技能名堆叠！
            public float LastSkillPopTime; // 最近一次释放技能喊招时间，自动错开跳字高度
            public SpriteRenderer StatusBurn, StatusStun, StatusSilence, StatusSlow;
        }

        class Spark
        {
            public Vector3 Pos, Vel;
            public float Life, MaxLife, Size, RotSpeed;
            public SpriteRenderer Sr;
            public Color Color;
        }

        class SlashArc
        {
            public GameObject Go;
            public SpriteRenderer Sr;
            public float Life, MaxLife, StartAngle, SweepAngle, BaseScale;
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
            public float Life, MaxLife, MaxRadius, RotSpeed;
            public Color Color;
        }

        class FloatingPopup
        {
            public GameObject Go;
            public TextMesh MainTm;
            public TextMesh ShadowTm;
            public float Life, MaxLife, BaseScale;
            public Vector3 BasePos;
            public Vector3 DriftVel;
            public Color BaseColor;
        }

        class DmgAgg
        {
            public float Amount;
            public bool Crit, Hit, Dot;
        }

        class ScreenFlash
        {
            public GameObject Go;
            public SpriteRenderer Sr;
            public float Life, MaxLife, Alpha;
            public Color Color;
        }

        readonly Dictionary<int, UnitView> views = new Dictionary<int, UnitView>();
        readonly List<GameObject> arenaProps = new List<GameObject>();
        readonly List<Spark> sparks = new List<Spark>();
        readonly List<SlashArc> slashes = new List<SlashArc>();
        readonly List<FloatingPopup> popups = new List<FloatingPopup>();
        readonly List<Projectile> projectiles = new List<Projectile>();
        readonly List<LightningBolt> bolts = new List<LightningBolt>();
        readonly List<ShockwaveRing> shockwaves = new List<ShockwaveRing>();
        readonly List<ScreenFlash> screenFlashes = new List<ScreenFlash>();

        static Font cnFont;
        Camera battleCam;
        RenderTexture renderTexture;
        float frameTimer;
        float timeScale = 1.25f;
        bool finished;
        float finishTimer;
        float shakeTimer, shakeAmp;
        float hitstopTimer; // 顿帧：命中瞬间冻结战场 0.05s，制造打击感
        int slashToggle;

        public static BattleView Active;
        public float Speed { get; private set; } = 1f;
        public RenderTexture Texture => renderTexture;

        static Font CnFont()
        {
            if (cnFont == null)
                cnFont = Font.CreateDynamicFontFromOSFont(new[] { "PingFang SC", "Microsoft YaHei", "Arial Unicode MS", "Helvetica" }, 52);
            return cnFont;
        }

        static readonly Color[] HpGradient = new Color[8];
        static bool hpGradientInit;

        static void InitHpGradient()
        {
            if (hpGradientInit) return;
            hpGradientInit = true;
            for (int i = 0; i < 8; i++)
                HpGradient[i] = Color.Lerp(new Color(0.96f, 0.28f, 0.30f), new Color(0.28f, 0.96f, 0.48f), i / 7f);
        }

        public static Vector3 SimToWorld(float sx, float sy)
        {
            return new Vector3(
                (sx - BattleSimulator.WIDTH / 2f) * COORD_SCALE,
                (sy - BattleSimulator.HEIGHT / 2f) * COORD_SCALE + GRID_Y_OFFSET,
                0f);
        }

        public void Init()
        {
            Active = this;
            InitHpGradient();

            // 4:3 高清实景宽阔视口（1080×810），镜头拉近让精灵与怪物尺寸提升约 38%！
            renderTexture = new RenderTexture(1080, 810, 16);
            var camGo = new GameObject("BattleCamera");
            battleCam = camGo.AddComponent<Camera>();
            battleCam.orthographic = true;
            battleCam.orthographicSize = 146f;
            battleCam.cullingMask = 1 << BattleLayer;
            battleCam.clearFlags = CameraClearFlags.SolidColor;
            battleCam.backgroundColor = new Color(0.03f, 0.04f, 0.10f);
            battleCam.targetTexture = renderTexture;
            battleCam.transform.position = new Vector3(0, 0, -10);

            var sim = GameController.I.ActiveSim;
            string mapKey = sim?.Stage?.MapKey ?? "map_forest";
            var mapSprite = UIStyle.BattleMap(mapKey);

            // 铺满 4:3 视口的实景手绘战场原画（1024×768 -> PPU 100 即 10.24×7.68，放大至覆盖 392×294 世界坐标）
            float viewH = battleCam.orthographicSize * 2f;       // 292
            float viewW = viewH * (1080f / 810f);                // 389.3
            float spW = mapSprite.rect.width / mapSprite.pixelsPerUnit;
            float spH = mapSprite.rect.height / mapSprite.pixelsPerUnit;
            float bgScale = Mathf.Max((viewW + 16f) / spW, (viewH + 16f) / spH);
            MakeProp("ArenaMapBg", Vector3.zero, new Vector3(bgScale, bgScale, 1f), mapSprite, Color.white, -30);

            // 战场中央阵营交锋灵能分界线
            MakeProp("FrontlineGlow", new Vector3(0, GRID_Y_OFFSET, 0), new Vector3(3.2f, 175f, 1f), UIStyle.Glow(), new Color(0.55f, 0.85f, 1f, 0.32f), -22);

            BuildTacticalGridVisuals();

            finished = false;
            finishTimer = 0f;
            if (sim?.CurrentFrame != null)
                ApplyFrame(sim.CurrentFrame);
        }

        GameObject MakeProp(string name, Vector3 pos, Vector3 scale, Sprite sp, Color col, int order, SpriteDrawMode drawMode = SpriteDrawMode.Simple, Vector2 slicedSize = default)
        {
            var go = new GameObject(name);
            go.layer = BattleLayer;
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.color = col;
            sr.sortingOrder = order;
            if (drawMode == SpriteDrawMode.Sliced && sp != null && sp.border.sqrMagnitude > 0f)
            {
                sr.drawMode = SpriteDrawMode.Sliced;
                sr.size = slicedSize;
                go.transform.localScale = scale;
            }
            else
            {
                go.transform.localScale = scale;
            }
            arenaProps.Add(go);
            return go;
        }

        // 在手绘地面上绘制通透精致的 6×4 奇幻符文战术棋盘格！
        void BuildTacticalGridVisuals()
        {
            var stage = GameController.I.ActiveSim?.Stage;
            if (stage == null) return;

            var runeBorder = UIStyle.CellRuneBorder();
            bool canSlice = runeBorder != null && runeBorder.border.sqrMagnitude > 0f;

            for (int gx = 0; gx < BattleSimulator.GRID_COLS; gx++)
            {
                for (int gy = 0; gy < BattleSimulator.GRID_ROWS; gy++)
                {
                    BattleSimulator.GridToWorld(gx, gy, out float sx, out float sy);
                    Vector3 wp = SimToWorld(sx, sy);
                    TerrainType tile = stage.Grid[gx, gy];
                    bool playerSide = gx < 3;

                    // 1. 极度通透的地面阵营柔光底衬（绝不遮挡手绘草地/雪原/岩层笔触！）
                    Color fillCol = playerSide
                        ? new Color(0.14f, 0.45f, 0.92f, tile == TerrainType.Normal ? 0.11f : 0.20f)
                        : new Color(0.92f, 0.22f, 0.32f, tile == TerrainType.Normal ? 0.10f : 0.19f);
                    MakeProp($"CellFill_{gx}_{gy}", wp, new Vector3(60f, 45f, 1f), UIStyle.WhiteTex(), fillCol, -24);

                    // 2. Kenney CC0 奇幻边角符文线框
                    Color borderCol = tile != TerrainType.Normal
                        ? Color.Lerp(TerrainVisualColor(tile), Color.white, 0.22f)
                        : (playerSide ? new Color(0.45f, 0.78f, 1f, 0.36f) : new Color(1f, 0.46f, 0.52f, 0.34f));
                    if (tile != TerrainType.Normal) borderCol.a = 0.86f;

                    if (canSlice)
                        MakeProp($"CellRune_{gx}_{gy}", wp, Vector3.one * 22f, runeBorder, borderCol, -21, SpriteDrawMode.Sliced, new Vector2(61f / 22f, 46f / 22f));
                    else
                        MakeProp($"CellRune_{gx}_{gy}", wp, new Vector3(61f / 0.96f, 46f / 0.96f, 1f), runeBorder, borderCol, -21);

                    // 3. 特殊地形格：叠加 Kenney CC0 魔法阵光环 + 带黑色描边的高清地形铭文！
                    if (tile != TerrainType.Normal)
                    {
                        Color tc = TerrainVisualColor(tile);
                        MakeProp($"TileMagic_{gx}_{gy}", wp, Vector3.one * 18f, UIStyle.Vfx("vfx_magic_ring"), new Color(tc.r, tc.g, tc.b, 0.48f), -20);
                        MakeProp($"TileGlow_{gx}_{gy}", wp, new Vector3(44f / 1.28f, 34f / 1.28f, 1f), UIStyle.Glow(), new Color(tc.r, tc.g, tc.b, 0.38f), -20);

                        var lbl = MakeOutlinedWorldText("TileLbl", wp + new Vector3(0, -15.5f, 0), TerrainRules.Name(tile),
                            34, 6.2f, Color.Lerp(tc, Color.white, 0.28f), -18, out _, out _);
                        arenaProps.Add(lbl);
                    }
                }
            }
        }

        static GameObject MakeOutlinedWorldText(string name, Vector3 pos, string text, int fontSize, float worldScale, Color col, int sortOrder, out TextMesh mainTm, out TextMesh shadowTm)
        {
            var go = new GameObject(name);
            go.layer = BattleLayer;
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * worldScale;

            mainTm = go.AddComponent<TextMesh>();
            mainTm.font = CnFont();
            mainTm.text = text;
            mainTm.fontSize = fontSize;
            mainTm.fontStyle = FontStyle.Bold;
            mainTm.characterSize = 0.24f;
            mainTm.anchor = TextAnchor.MiddleCenter;
            mainTm.alignment = TextAlignment.Center;
            mainTm.color = col;
            var mr = go.GetComponent<MeshRenderer>();
            if (mainTm.font != null) mr.material = mainTm.font.material;
            mr.sortingOrder = sortOrder;

            var shGo = new GameObject("Shadow");
            shGo.layer = BattleLayer;
            shGo.transform.SetParent(go.transform, false);
            shGo.transform.localPosition = new Vector3(0.038f, -0.042f, 0f);
            shadowTm = shGo.AddComponent<TextMesh>();
            shadowTm.font = CnFont();
            shadowTm.text = text;
            shadowTm.fontSize = fontSize;
            shadowTm.fontStyle = FontStyle.Bold;
            shadowTm.characterSize = 0.24f;
            shadowTm.anchor = TextAnchor.MiddleCenter;
            shadowTm.alignment = TextAlignment.Center;
            shadowTm.color = new Color(0.02f, 0.03f, 0.08f, 0.94f);
            var smr = shGo.GetComponent<MeshRenderer>();
            if (shadowTm.font != null) smr.material = shadowTm.font.material;
            smr.sortingOrder = sortOrder - 1;

            return go;
        }

        public static Color TerrainVisualColor(TerrainType t) => t switch
        {
            TerrainType.EnergySpring => new Color(0.32f, 0.90f, 1.00f),
            TerrainType.Magma => new Color(1.00f, 0.44f, 0.16f),
            TerrainType.Bastion => new Color(1.00f, 0.84f, 0.34f),
            TerrainType.MistBrush => new Color(0.34f, 0.96f, 0.58f),
            TerrainType.RelicChest => new Color(1.00f, 0.74f, 0.20f),
            _ => new Color(0.55f, 0.68f, 0.90f)
        };

        public void ToggleSpeed()
        {
            Speed = Speed < 1.5f ? 2f : (Speed < 2.5f ? 3f : 1f);
        }

        public void PlayCapsuleThrowEffect(Vector3 targetPos, bool success)
        {
            Vector3 start = new Vector3(-210f, -20f, 0f);
            var go = new GameObject("CaptureCapsule");
            go.layer = BattleLayer;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = UIStyle.Vfx("vfx_star");
            sr.color = new Color(1f, 0.94f, 0.35f, 1f);
            sr.sortingOrder = 22;
            sr.transform.localScale = Vector3.one * 18f;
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

        void TriggerHitstop(float seconds)
        {
            hitstopTimer = Mathf.Max(hitstopTimer, seconds);
        }

        // 大招全屏元素闪光（顿帧 + 震屏 + 全屏闪光 = 必杀三件套）
        void SpawnScreenFlash(Color c, float alpha, float dur = 0.30f)
        {
            var go = new GameObject("ScreenFlash");
            go.layer = BattleLayer;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = UIStyle.Glow();
            sr.color = new Color(c.r, c.g, c.b, 0f);
            sr.sortingOrder = 28;
            go.transform.position = new Vector3(0, 0, 0);
            go.transform.localScale = new Vector3(640f, 400f, 1f);
            screenFlashes.Add(new ScreenFlash { Go = go, Sr = sr, Life = dur, MaxLife = dur, Alpha = alpha, Color = c });
        }

        void UpdateScreenFlashes(float dt)
        {
            for (int i = screenFlashes.Count - 1; i >= 0; i--)
            {
                var f = screenFlashes[i];
                f.Life -= dt;
                if (f.Life <= 0 || f.Go == null)
                {
                    if (f.Go != null) Destroy(f.Go);
                    screenFlashes.RemoveAt(i);
                    continue;
                }
                float t = 1f - f.Life / f.MaxLife;
                float a = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                f.Sr.color = new Color(f.Color.r, f.Color.g, f.Color.b, a * f.Alpha);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            UpdateCameraShake(dt);
            UpdateSparks(dt);
            UpdateSlashes(dt);
            UpdatePopups(dt);
            UpdateProjectiles(dt);
            UpdateBolts(dt);
            UpdateShockwaves(dt);
            UpdateScreenFlashes(dt);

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

            // 顿帧：命中/大招瞬间冻结战场推进，但特效、跳字继续播
            if (hitstopTimer > 0f)
            {
                hitstopTimer -= dt;
                AnimateViewsContinuous(dt);
                return;
            }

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
                // 受击红闪（橙红），不再是白闪
                v.Flash.color = new Color(1f, 0.22f, 0.16f, flashP * 0.85f);
                v.Flash.gameObject.SetActive(v.FlashTimer > 0);

                float lungeK = Mathf.Sin(Mathf.Clamp01(v.LungeTimer / 0.15f) * Mathf.PI);
                float recoilK = Mathf.Sin(Mathf.Clamp01(v.RecoilTimer / 0.14f) * Mathf.PI);
                float sx = v.Scale * (1f + lungeK * 0.20f - recoilK * 0.13f);
                float sy = v.Scale * (1f - lungeK * 0.09f + recoilK * 0.15f);
                v.Go.transform.localScale = new Vector3(sx, sy, 1f);
                // 待机摆动：轻微左右摇摆（骨骼式呼吸感，静止立绘不再死板）
                v.Go.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 1.9f + v.UnitId * 1.3f) * 1.8f);

                // Kenney CC0 双层旋转必杀魔法阵（vfx_magic_ring + vfx_magic_burst）
                bool ringOn = v.CastTimer > 0;
                v.CastRing.gameObject.SetActive(ringOn);
                v.CastBurst.gameObject.SetActive(ringOn);
                if (ringOn)
                {
                    float p = 1f - v.CastTimer / 0.48f;
                    float worldSize = 44f + p * 78f;
                    v.CastRing.localScale = Vector3.one * (worldSize / 2.56f / v.Scale);
                    v.CastRing.localRotation = Quaternion.Euler(0, 0, Time.time * 160f);
                    v.CastBurst.localScale = Vector3.one * ((worldSize * 0.85f) / 2.56f / v.Scale);
                    v.CastBurst.localRotation = Quaternion.Euler(0, 0, -Time.time * 220f);
                    var c = SpriteFactory.ElementColor(v.Elem);
                    v.RingSr.color = new Color(c.r, c.g, c.b, (1f - p) * 0.96f);
                    v.BurstSr.color = new Color(1f, 0.96f, 0.82f, (1f - p) * 0.85f);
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
                        MakeSpark(orbit, new Vector3(0, 18f, 0), 0.34f, 6.5f, new Color(0.78f, 0.95f, 1f, 0.95f), "vfx_star");
                    }
                }

                if (v.CaptureRing != null && v.CaptureRing.gameObject.activeSelf)
                {
                    float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.12f;
                    v.CaptureRing.localScale = Vector3.one * (76f / 2.56f / v.Scale * pulse);
                    v.CaptureRing.localRotation = Quaternion.Euler(0, 0, Time.time * 48f);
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
                        SpawnShockwave(view.Go.transform.position, uf.IsCaptured ? 82f : 60f, ec, 0.36f);
                        TriggerShake(4.2f, 0.12f);
                        TriggerHitstop(0.035f); // 击杀瞬间微顿帧
                    }
                    view.Go.SetActive(false);
                    continue;
                }
                view.Go.SetActive(true);

                Vector3 wp = SimToWorld(uf.X, uf.Y);
                wp.y += Mathf.Sin(Time.time * 2.6f + uf.UnitId * 1.7f) * 2.4f;

                view.FacingDir = uf.Team == 0 ? 1f : -1f;
                view.Body.flipX = view.FacingDir < 0;
                // 按 Y 坐标动态微调层级，下方单位自然遮挡上方单位，立体感更强！
                view.Body.sortingOrder = 4 + Mathf.Clamp(Mathf.RoundToInt(-wp.y * 0.1f), -2, 3);

                if (uf.Attacking)
                {
                    view.LungeTimer = 0.15f;
                    Color sc = view.FxTag == "fx_frostmoon_trail" ? new Color(0.82f, 0.96f, 1f) : SpriteFactory.ElementColor(view.Elem);
                    Vector3 slashPos = wp + new Vector3(view.FacingDir * 20f, 4f, 0);
                    SpawnSlashArc(slashPos, view.FacingDir, sc, view.Scale >= 72f ? 1.25f : 1.0f);
                    SpawnHitSparks(slashPos, view.FacingDir, sc);
                }
                if (uf.Casting)
                {
                    view.CastTimer = 0.48f;
                    GameAudio.Play(GameAudio.Cast);
                }

                float lungeShift = Mathf.Sin(Mathf.Clamp01(view.LungeTimer / 0.15f) * Mathf.PI) * 14f * view.FacingDir;
                float recoilShift = -Mathf.Sin(Mathf.Clamp01(view.RecoilTimer / 0.14f) * Mathf.PI) * 13f * view.FacingDir;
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

                // 怒气条（满100释放专属技）
                float rpct = Mathf.Clamp01(uf.Rage / 100f);
                view.RageFill.localScale = new Vector3(rpct, 1, 1);
                view.RageFill.localPosition = new Vector3(-(1 - rpct) * 0.6875f, 0, 0);

                // 野生奇遇可捕捉标记（反派怪物绝不显示可抓，乱入野生精灵醒目金色法阵提示！）
                if (view.CaptureTag != null)
                {
                    bool showCap = uf.IsCapturable && !uf.IsCaptured;
                    view.CaptureTag.gameObject.SetActive(showCap);
                    view.CaptureRing.gameObject.SetActive(showCap);
                    if (showCap)
                    {
                        view.CaptureTag.text = uf.CaptureDazed ? "★濒死快抓(96%)!" : "🐾野生可抓";
                        view.CaptureTag.color = uf.CaptureDazed ? new Color(1f, 0.94f, 0.25f) : new Color(0.42f, 1f, 0.72f);
                    }
                }

                int idx = 0;
                void SetSt(SpriteRenderer s, bool on, float offX)
                {
                    s.gameObject.SetActive(on);
                    if (on) { s.transform.localPosition = new Vector3((offX * idx - 12f) / view.Scale, 50f / view.Scale, 0); idx++; }
                }
                SetSt(view.StatusBurn, uf.Burning, 14);
                SetSt(view.StatusStun, uf.StunTimer > 0, 14);
                SetSt(view.StatusSilence, uf.SilenceTimer > 0, 14);
                SetSt(view.StatusSlow, uf.SlowTimer > 0, 14);
            }

            var toRemove = new List<int>();
            foreach (var kv in views)
                if (!activeIds.Contains(kv.Key)) toRemove.Add(kv.Key);
            foreach (var id in toRemove)
            {
                Destroy(views[id].Go);
                views.Remove(id);
            }

            // 同单位同帧伤害合并：一帧内同一目标只弹一个汇总数字（不堆叠），暴击仍放大变色
            Dictionary<int, DmgAgg> dmgAgg = null;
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

                    if (!isDot)
                    {
                        v.FlashTimer = 0.13f;
                        v.RecoilTimer = 0.14f;
                        if (isCrit)
                        {
                            SpawnSlashArc(v.Go.transform.position, -v.FacingDir, new Color(1f, 0.88f, 0.25f), 1.35f);
                            TriggerShake(5.5f, 0.14f);
                            TriggerHitstop(0.05f); // 暴击顿帧
                            GameAudio.Play(GameAudio.Crit);
                        }
                    }

                    if (dmgAgg == null) dmgAgg = new Dictionary<int, DmgAgg>();
                    if (!dmgAgg.TryGetValue(uid, out var agg)) { agg = new DmgAgg(); dmgAgg[uid] = agg; }
                    agg.Amount += amt;
                    agg.Crit |= isCrit;
                    agg.Hit |= !isDot;
                    agg.Dot |= isDot;
                }
                else if (kind == "S" && parts.Length >= 3)
                {
                    if (int.TryParse(parts[1], out var sid) && views.TryGetValue(sid, out var sv))
                    {
                        string desc = ev.Substring(3 + parts[1].Length);
                        sv.LastSkillPopTime = Time.time;
                        Color skCol = Color.Lerp(SpriteFactory.ElementColor(sv.Elem), new Color(1f, 0.96f, 0.78f), 0.42f);
                        SpawnFloatingCallout(sv.Go.transform.position + new Vector3(0, 62f, 0), desc, skCol, 8.8f, 46, 0.95f, new Vector3(0, 18f, 0), 26);
                        // 必杀三件套：全屏元素闪光 + 顿帧 + 震屏
                        SpawnScreenFlash(skCol, 0.30f, 0.32f);
                        TriggerHitstop(0.05f);
                        TriggerShake(4.6f, 0.14f);
                    }
                }
                else if (kind == "B" && parts.Length >= 3)
                {
                    if (int.TryParse(parts[1], out var bid) && views.TryGetValue(bid, out var bv))
                    {
                        string desc = ev.Substring(3 + parts[1].Length);
                        int slot = (bv.PopupSlot++) % 3;
                        float xOff = (slot - 1) * 18f;
                        Color bCol = desc.StartsWith("+") ? new Color(0.38f, 1f, 0.56f) : new Color(1f, 0.92f, 0.40f);
                        SpawnFloatingCallout(bv.Go.transform.position + new Vector3(xOff, 46f, 0), desc, bCol, 7.2f, 40, 0.80f, new Vector3(xOff * 0.4f, 20f, 0), 23);
                    }
                }
                else if (kind == "A" && parts.Length >= 3)
                {
                    if (int.TryParse(parts[1], out var aid) && int.TryParse(parts[2], out var tid)
                        && views.TryGetValue(aid, out var av) && views.TryGetValue(tid, out var tv))
                    {
                        Color pc = av.FxTag == "fx_frostmoon_trail" ? new Color(0.82f, 0.96f, 1f) : SpriteFactory.ElementColor(av.Elem);
                        SpawnProjectile(av.Go.transform.position, tv.Go.transform.position, pc, av.FxTag, av.Elem);
                    }
                }
                else if (kind == "L" && parts.Length >= 3)
                {
                    if (int.TryParse(parts[1], out var fid) && int.TryParse(parts[2], out var tid)
                        && views.TryGetValue(fid, out var fv) && views.TryGetValue(tid, out var tv))
                    {
                        SpawnLightningBolt(fv.Go.transform.position, tv.Go.transform.position, Color.Lerp(SpriteFactory.ElementColor(fv.Elem), new Color(0.65f, 0.96f, 1f), 0.45f));
                        GameAudio.Play(GameAudio.Zap);
                    }
                }
                else if (kind == "N" && parts.Length >= 3)
                {
                    if (int.TryParse(parts[1], out var nid) && float.TryParse(parts[2], out var rad) && views.TryGetValue(nid, out var nv))
                    {
                        var ec = nv.FxTag == "fx_frostmoon_trail" ? new Color(0.80f, 0.95f, 1f) : SpriteFactory.ElementColor(nv.Elem);
                        SpawnShockwave(nv.Go.transform.position, rad * 1.05f, ec, 0.40f);
                        if (rad >= 80f)
                        {
                            SpawnScreenFlash(ec, 0.22f, 0.28f);
                            TriggerHitstop(0.05f);
                            TriggerShake(6.5f, 0.16f);
                        }
                    }
                }
            }

            // 本帧伤害汇总 → 每单位一个数字
            if (dmgAgg != null)
            {
                foreach (var kv in dmgAgg)
                {
                    if (!views.TryGetValue(kv.Key, out var v)) continue;
                    var agg = kv.Value;
                    int amount = Mathf.Max(1, Mathf.RoundToInt(agg.Amount));
                    Color c = agg.Crit ? new Color(1f, 0.88f, 0.22f)
                        : agg.Hit ? (amount >= 800 ? new Color(1f, 0.54f, 0.34f) : Color.white)
                        : new Color(0.52f, 1f, 0.64f);
                    SpawnStaggeredDamageNumber(v, amount, c, agg.Crit, agg.Dot && !agg.Hit);
                }
            }
        }

        // ============ Kenney CC0 半月刀光斩击特效 ============
        void SpawnSlashArc(Vector3 pos, float dirX, Color c, float sizeMul = 1f)
        {
            slashToggle = (slashToggle + 1) & 1;
            var sp = UIStyle.Vfx(slashToggle == 0 ? "vfx_slash1" : "vfx_slash2");
            var go = new GameObject("SlashArc");
            go.layer = BattleLayer;
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.color = Color.Lerp(c, Color.white, 0.35f);
            sr.sortingOrder = 14;
            sr.flipX = dirX < 0;

            float startAng = (dirX >= 0 ? -32f : 32f) + (Random.value - 0.5f) * 24f;
            float sweep = dirX >= 0 ? 70f : -70f;
            float baseSc = 21f * sizeMul;
            go.transform.localScale = Vector3.one * (baseSc * 0.7f);
            go.transform.localRotation = Quaternion.Euler(0, 0, startAng);
            slashes.Add(new SlashArc
            {
                Go = go, Sr = sr, Life = 0.20f, MaxLife = 0.20f,
                StartAngle = startAng, SweepAngle = sweep, BaseScale = baseSc, Color = sr.color
            });
        }

        void UpdateSlashes(float dt)
        {
            for (int i = slashes.Count - 1; i >= 0; i--)
            {
                var s = slashes[i];
                s.Life -= dt;
                if (s.Life <= 0 || s.Go == null) { if (s.Go != null) Destroy(s.Go); slashes.RemoveAt(i); continue; }
                float p = 1f - s.Life / s.MaxLife;
                s.Go.transform.localRotation = Quaternion.Euler(0, 0, s.StartAngle + s.SweepAngle * p);
                float sc = s.BaseScale * (0.85f + Mathf.Sin(p * Mathf.PI) * 0.35f);
                s.Go.transform.localScale = Vector3.one * sc;
                s.Sr.color = new Color(s.Color.r, s.Color.g, s.Color.b, Mathf.Clamp01((1f - p) * 1.45f));
            }
        }

        // ============ 高清描边防重叠伤害数字与技能喊招 ============
        void SpawnStaggeredDamageNumber(UnitView v, int amount, Color c, bool isCrit, bool isDot)
        {
            int slot = (v.PopupSlot++) % 3; // 左弧 / 中直 / 右弧 三轨分流，绝不重叠！
            float xOff = (slot - 1) * 19f;
            float yOff = isDot ? 24f : (34f + (slot == 1 ? 8f : 0f));
            if (Time.time - v.LastSkillPopTime < 0.55f)
                yOff -= 10f; // 若刚喊出必杀技名（在+62y高度），伤害跳字自动压低走侧翼！

            string text = isCrit ? $"✦{amount}!" : amount.ToString();
            float scale = isCrit ? 8.8f : (isDot ? 6.0f : 7.0f);
            int fSize = isCrit ? 48 : 40;
            float life = isCrit ? 0.86f : 0.68f;
            Vector3 drift = new Vector3(xOff * 0.85f, isCrit ? 28f : 22f, 0f);
            SpawnFloatingCallout(v.Go.transform.position + new Vector3(xOff, yOff, 0f), text, c, scale, fSize, life, drift, isCrit ? 24 : 20);
        }

        void SpawnFloatingCallout(Vector3 pos, string text, Color c, float baseScale, int fontSize, float life, Vector3 driftVel, int sortOrder)
        {
            var go = MakeOutlinedWorldText("Popup", pos, text, fontSize, baseScale, c, sortOrder, out var mainTm, out var shadowTm);
            popups.Add(new FloatingPopup
            {
                Go = go, MainTm = mainTm, ShadowTm = shadowTm,
                Life = life, MaxLife = life, BaseScale = baseScale,
                BasePos = pos, DriftVel = driftVel, BaseColor = c
            });
        }

        void UpdatePopups(float dt)
        {
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                var p = popups[i];
                p.Life -= dt;
                if (p.Life <= 0 || p.Go == null)
                {
                    if (p.Go != null) Destroy(p.Go);
                    popups.RemoveAt(i);
                    continue;
                }
                float t = 1f - Mathf.Clamp01(p.Life / p.MaxLife);
                float ease = 1f - (1f - t) * (1f - t);
                p.Go.transform.position = p.BasePos + p.DriftVel * ease;

                float pop = Mathf.Sin(Mathf.Clamp01(t * 4.2f) * Mathf.PI);
                p.Go.transform.localScale = Vector3.one * (p.BaseScale * (1f + pop * 0.28f));

                float alpha = Mathf.Clamp01((1f - t) * 2.1f);
                if (p.MainTm != null) p.MainTm.color = new Color(p.BaseColor.r, p.BaseColor.g, p.BaseColor.b, alpha);
                if (p.ShadowTm != null) p.ShadowTm.color = new Color(0.02f, 0.03f, 0.08f, alpha * 0.94f);
            }
        }

        void SpawnProjectile(Vector3 from, Vector3 to, Color c, string fxTag, ElementType elem)
        {
            var go = new GameObject("Projectile");
            go.layer = BattleLayer;
            var sr = go.AddComponent<SpriteRenderer>();
            string vfxKey = fxTag == "fx_frostmoon_trail" || elem == ElementType.Light ? "vfx_star"
                : (elem == ElementType.Fire ? "vfx_flame" : "vfx_flare");
            sr.sprite = UIStyle.Vfx(vfxKey);
            sr.color = Color.Lerp(c, Color.white, 0.35f);
            sr.sortingOrder = 13;
            Vector3 d = to - from;
            go.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            sr.transform.localScale = Vector3.one * (fxTag == "fx_frostmoon_trail" ? 16f : 13f);
            go.transform.position = from;
            projectiles.Add(new Projectile { Go = go, Sr = sr, From = from, To = to, T = 0, Dur = 0.16f, Color = c, FxTag = fxTag });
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
                if (p.IsCapsule)
                {
                    pos.y += Mathf.Sin(k * Mathf.PI) * 54f;
                    p.Go.transform.Rotate(0, 0, 540f * dt);
                }
                p.Go.transform.position = pos;

                float interval = p.FxTag == "fx_frostmoon_trail" || p.IsCapsule ? 0.018f : 0.030f;
                if (p.TrailTimer >= interval)
                {
                    p.TrailTimer = 0f;
                    MakeSpark(pos, Vector3.zero, p.IsCapsule ? 0.25f : 0.16f, p.IsCapsule ? 8f : 5.5f, p.Color, p.IsCapsule ? "vfx_star" : "vfx_flare");
                }
                if (k >= 1f)
                {
                    if (p.IsCapsule)
                    {
                        SpawnShockwave(p.To, p.CapsuleSuccess ? 96f : 48f, p.CapsuleSuccess ? new Color(1f, 0.90f, 0.25f) : new Color(0.6f, 0.8f, 1f), 0.44f);
                        TriggerShake(p.CapsuleSuccess ? 7.0f : 3.5f, 0.16f);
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
            int segCount = 4;
            var pts = new Vector3[segCount + 1];
            pts[0] = from;
            pts[segCount] = to;
            Vector3 dir = to - from;
            Vector3 perp = new Vector3(-dir.y, dir.x, 0).normalized;
            for (int i = 1; i < segCount; i++)
            {
                float t = i / (float)segCount;
                pts[i] = Vector3.Lerp(from, to, t) + perp * ((Random.value - 0.5f) * 20f);
            }

            var boltSp = UIStyle.Vfx("vfx_lightning");
            bool hasVfx = boltSp != null && boltSp.texture.width > 8;
            var segs = new SpriteRenderer[segCount];
            for (int i = 0; i < segCount; i++)
            {
                var seg = new GameObject("seg");
                seg.layer = BattleLayer;
                seg.transform.SetParent(root.transform, false);
                var sr = seg.AddComponent<SpriteRenderer>();
                sr.sprite = hasVfx ? boltSp : UIStyle.WhiteTex();
                sr.color = Color.Lerp(c, Color.white, 0.45f);
                sr.sortingOrder = 15;
                Vector3 mid = (pts[i] + pts[i + 1]) * 0.5f;
                Vector3 d = pts[i + 1] - pts[i];
                seg.transform.position = mid;
                if (hasVfx)
                {
                    // Kenney spark_06 是纵向电弧贴图，旋转+90度即可沿线段方向铺展！
                    seg.transform.localScale = new Vector3(11f, Mathf.Max(8f, d.magnitude / 2.2f), 1f);
                    seg.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
                }
                else
                {
                    seg.transform.localScale = new Vector3(d.magnitude, 3.4f, 1f);
                    seg.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                }
                segs[i] = sr;
            }
            SpawnHitSparks(to, 0, c);
            bolts.Add(new LightningBolt { Go = root, Segs = segs, Life = 0.24f, MaxLife = 0.24f, Color = c });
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
                    sr.color = new Color(b.Color.r, b.Color.g, b.Color.b, a);
            }
        }

        void SpawnShockwave(Vector3 pos, float maxRadius, Color c, float dur)
        {
            var go = new GameObject("Shockwave");
            go.layer = BattleLayer;
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = UIStyle.Vfx("vfx_shockwave");
            sr.color = Color.Lerp(c, Color.white, 0.32f);
            sr.sortingOrder = 12;
            shockwaves.Add(new ShockwaveRing { Go = go, Sr = sr, Life = dur, MaxLife = dur, MaxRadius = maxRadius, RotSpeed = 90f, Color = c });

            int sparkN = maxRadius >= 80f ? 12 : 6;
            for (int i = 0; i < sparkN; i++)
            {
                float ang = (i / (float)sparkN) * Mathf.PI * 2f + Random.value * 0.4f;
                float spd = maxRadius * (2.0f + Random.value * 1.1f);
                MakeSpark(pos, new Vector3(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd, 0), dur * 0.92f, 6.2f, Color.Lerp(c, Color.white, 0.4f), "vfx_star");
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
                float r = Mathf.Lerp(18f, sw.MaxRadius * 2f, 1f - (1f - p) * (1f - p));
                sw.Go.transform.localScale = Vector3.one * (r / 2.56f);
                sw.Go.transform.Rotate(0, 0, sw.RotSpeed * dt);
                sw.Sr.color = new Color(sw.Color.r, sw.Color.g, sw.Color.b, (1f - p) * 0.94f);
            }
        }

        UnitView GetOrCreateView(UnitFrame uf)
        {
            if (views.TryGetValue(uf.UnitId, out var v)) return v;

            var go = new GameObject("Unit_" + uf.UnitId);
            go.layer = BattleLayer;

            var sp = uf.SpiritRef;
            bool isMonster = sp != null && sp.Species.IsMonster;
            // 精灵与怪物整体放大，Boss 更加震撼威猛！
            float S = sp != null
                ? (isMonster ? (uf.IsBoss ? 92f : 66f) : (60f + 7.5f * sp.EvoStage + (uf.IsBoss ? 16f : 0f)))
                : 56f;
            if (uf.IsClone) S *= 0.82f;
            ElementType elem = sp != null ? sp.Species.Element : ElementType.Light;

            string fxTag = null;
            if (sp?.Equips != null)
                foreach (var eq in sp.Equips)
                    if (!string.IsNullOrEmpty(eq.Template.FxTag)) { fxTag = eq.Template.FxTag; break; }

            var shadow = new GameObject("Shadow");
            shadow.layer = BattleLayer;
            shadow.transform.SetParent(go.transform, false);
            shadow.transform.localPosition = new Vector3(0, -0.38f, 0);
            shadow.transform.localScale = new Vector3(68f / 0.64f / S, 20f / 0.64f / S, 1f);
            var sh = shadow.AddComponent<SpriteRenderer>();
            sh.sprite = UIStyle.Shadow();
            sh.sortingOrder = 1;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 4;
            sr.sprite = sp != null ? SpriteFactory.Get(sp) : UIStyle.Glow();
            if (uf.IsClone) sr.color = new Color(0.8f, 0.7f, 1f, 0.72f);
            go.transform.localScale = Vector3.one * S;

            var flash = new GameObject("Flash");
            flash.layer = BattleLayer;
            flash.transform.SetParent(go.transform, false);
            var fr = flash.AddComponent<SpriteRenderer>();
            fr.sprite = UIStyle.Glow();
            fr.sortingOrder = 8;
            flash.transform.localScale = Vector3.one * (66f / 1.28f / S);
            flash.SetActive(false);

            // 血条（更清晰锐利）
            float barY = uf.IsBoss ? 47f : 42f;
            float barW = uf.IsBoss ? 52f : 42f;
            var hpBg = new GameObject("HpBg");
            hpBg.layer = BattleLayer;
            hpBg.transform.SetParent(go.transform, false);
            hpBg.transform.localPosition = new Vector3(0, barY / S, 0);
            hpBg.transform.localScale = new Vector3(barW / 1.375f / S, 7.5f / 0.3125f / S, 1f);
            var hb = hpBg.AddComponent<SpriteRenderer>();
            hb.sprite = MakeBarSprite(44, 10, new Color(0.03f, 0.04f, 0.11f, 0.94f));
            hb.sortingOrder = 9;

            var hpFill = new GameObject("HpFill");
            hpFill.layer = BattleLayer;
            hpFill.transform.SetParent(hpBg.transform, false);
            var hf = hpFill.AddComponent<SpriteRenderer>();
            hf.sprite = MakeBarSprite(40, 6, UIStyle.HpGreen);
            hf.sortingOrder = 10;

            var shieldFill = new GameObject("ShieldFill");
            shieldFill.layer = BattleLayer;
            shieldFill.transform.SetParent(hpBg.transform, false);
            var sf = shieldFill.AddComponent<SpriteRenderer>();
            sf.sprite = MakeBarSprite(40, 6, new Color(0.45f, 0.95f, 1f, 0.88f));
            sf.sortingOrder = 11;
            shieldFill.SetActive(false);

            // 怒气必杀条
            var rageBg = new GameObject("RageBg");
            rageBg.layer = BattleLayer;
            rageBg.transform.SetParent(go.transform, false);
            rageBg.transform.localPosition = new Vector3(0, (barY - 6.5f) / S, 0);
            rageBg.transform.localScale = new Vector3(barW / 1.375f / S, 4.2f / 0.3125f / S, 1f);
            var rb = rageBg.AddComponent<SpriteRenderer>();
            rb.sprite = MakeBarSprite(44, 8, new Color(0.03f, 0.04f, 0.12f, 0.90f));
            rb.sortingOrder = 9;

            var rageFill = new GameObject("RageFill");
            rageFill.layer = BattleLayer;
            rageFill.transform.SetParent(rageBg.transform, false);
            var rf = rageFill.AddComponent<SpriteRenderer>();
            rf.sprite = MakeBarSprite(40, 5, new Color(1.0f, 0.74f, 0.18f, 1f));
            rageFill.GetComponent<SpriteRenderer>().sortingOrder = 10;

            // 双层 Kenney CC0 必杀魔法阵
            var ring = new GameObject("MagicRing");
            ring.layer = BattleLayer;
            ring.transform.SetParent(go.transform, false);
            ring.transform.localPosition = new Vector3(0, -0.15f, 0);
            var rr = ring.AddComponent<SpriteRenderer>();
            rr.sprite = UIStyle.Vfx("vfx_magic_ring");
            rr.sortingOrder = 2;
            ring.SetActive(false);

            var burst = new GameObject("MagicBurst");
            burst.layer = BattleLayer;
            burst.transform.SetParent(go.transform, false);
            burst.transform.localPosition = new Vector3(0, -0.15f, 0);
            var br = burst.AddComponent<SpriteRenderer>();
            br.sprite = UIStyle.Vfx("vfx_magic_burst");
            br.sortingOrder = 3;
            burst.SetActive(false);

            // 野生奇遇可抓光圈与描边提示字
            var capRingGo = new GameObject("CapRing");
            capRingGo.layer = BattleLayer;
            capRingGo.transform.SetParent(go.transform, false);
            var crSr = capRingGo.AddComponent<SpriteRenderer>();
            crSr.sprite = UIStyle.Vfx("vfx_magic_ring");
            crSr.color = new Color(1f, 0.92f, 0.28f, 0.88f);
            crSr.sortingOrder = 2;
            capRingGo.SetActive(false);

            var capLblGo = MakeOutlinedWorldText("CapTag", Vector3.zero, "🐾野生可抓", 36, 7.2f / S, new Color(0.45f, 1f, 0.72f), 17, out var capTm, out _);
            capLblGo.transform.SetParent(go.transform, false);
            capLblGo.transform.localPosition = new Vector3(0, (barY + 12f) / S, 0);
            capLblGo.transform.localScale = Vector3.one * (7.2f / S);
            capLblGo.SetActive(false);

            // 首领 Boss 专属威压头衔标牌
            TextMesh bossTm = null;
            if (uf.IsBoss && !uf.IsCapturable)
            {
                string bTitle = sp != null ? $"☠首领·{sp.DisplayName}" : "☠星域首领";
                var bossLbl = MakeOutlinedWorldText("BossTag", Vector3.zero, bTitle, 34, 6.8f / S, new Color(1f, 0.45f, 0.45f), 17, out bossTm, out _);
                bossLbl.transform.SetParent(go.transform, false);
                bossLbl.transform.localPosition = new Vector3(0, (barY + 11f) / S, 0);
                bossLbl.transform.localScale = Vector3.one * (6.8f / S);
            }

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
                CastRing = ring.transform, RingSr = rr,
                CastBurst = burst.transform, BurstSr = br,
                Flash = fr,
                CaptureTag = capTm, CaptureRing = capRingGo.transform,
                BossTag = bossTm,
                UnitId = uf.UnitId, Scale = S, Elem = elem, FxTag = fxTag, IsMonster = isMonster,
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
            go.transform.localPosition = new Vector3(0, 50f / S, 0);
            go.transform.localScale = Vector3.one * (12f / 2.56f / S);
            sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = UIStyle.Vfx("vfx_flare");
            sr.color = c;
            sr.sortingOrder = 11;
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

        Spark MakeSpark(Vector3 pos, Vector3 vel, float life, float size, Color c, string vfxName = "vfx_flare")
        {
            var go = new GameObject("Spark");
            go.layer = BattleLayer;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = UIStyle.Vfx(vfxName);
            sr.color = c;
            sr.sortingOrder = 13;
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * size;
            var sp = new Spark
            {
                Pos = pos, Vel = vel, Life = life, MaxLife = life,
                Size = size, RotSpeed = (Random.value - 0.5f) * 320f, Sr = sr, Color = c
            };
            sparks.Add(sp);
            return sp;
        }

        void SpawnHitSparks(Vector3 pos, float dirX, Color c)
        {
            for (int i = 0; i < 5; i++)
            {
                float vx = dirX != 0 ? dirX * (60 + Random.value * 105) : (Random.value - 0.5f) * 170;
                var vel = new Vector3(vx, (Random.value - 0.5f) * 90, 0);
                MakeSpark(pos + new Vector3(0, 8, 0), vel, 0.18f + Random.value * 0.15f,
                    4.5f + Random.value * 4.5f, Color.Lerp(c, Color.white, 0.35f), i % 2 == 0 ? "vfx_star" : "vfx_flare");
            }
        }

        void SpawnDeathParticles(Vector3 pos, Color c)
        {
            for (int i = 0; i < 10; i++)
            {
                var vel = new Vector3((Random.value - 0.5f) * 200, (Random.value - 0.5f) * 200, 0);
                MakeSpark(pos, vel, 0.38f + Random.value * 0.30f,
                    5.5f + Random.value * 6.0f, Color.Lerp(c, Color.white, 0.42f), i % 2 == 0 ? "vfx_star" : "vfx_flame");
            }
        }

        void UpdateSparks(float dt)
        {
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i];
                s.Life -= dt;
                if (s.Life <= 0 || s.Sr == null) { if (s.Sr != null) Destroy(s.Sr.gameObject); sparks.RemoveAt(i); continue; }
                s.Pos += s.Vel * dt;
                s.Vel *= 0.90f;
                s.Sr.transform.position = s.Pos;
                s.Sr.transform.Rotate(0, 0, s.RotSpeed * dt);
                float a = Mathf.Clamp01(s.Life / s.MaxLife);
                var c = s.Color;
                s.Sr.color = new Color(c.r, c.g, c.b, a);
                s.Sr.transform.localScale = Vector3.one * s.Size * (0.42f + a * 0.58f);
            }
        }

        void CleanupObjects()
        {
            if (battleCam != null) Destroy(battleCam.gameObject);
            foreach (var p in arenaProps) if (p != null) Destroy(p);
            foreach (var v in views.Values) if (v.Go != null) Destroy(v.Go);
            foreach (var s in sparks) if (s.Sr != null) Destroy(s.Sr.gameObject);
            foreach (var sl in slashes) if (sl.Go != null) Destroy(sl.Go);
            foreach (var n in popups) if (n.Go != null) Destroy(n.Go);
            foreach (var p in projectiles) if (p.Go != null) Destroy(p.Go);
            foreach (var b in bolts) if (b.Go != null) Destroy(b.Go);
            foreach (var sw in shockwaves) if (sw.Go != null) Destroy(sw.Go);
            foreach (var sf in screenFlashes) if (sf.Go != null) Destroy(sf.Go);
            arenaProps.Clear();
            views.Clear();
            sparks.Clear();
            slashes.Clear();
            popups.Clear();
            projectiles.Clear();
            bolts.Clear();
            shockwaves.Clear();
            screenFlashes.Clear();
        }

        void OnDestroy()
        {
            CleanupObjects();
            if (renderTexture != null) { renderTexture.Release(); Destroy(renderTexture); }
        }
    }
}
