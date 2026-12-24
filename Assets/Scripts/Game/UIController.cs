using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using XingXian.Core;

namespace XingXian.Game
{
    // ============ 模块化全功能 UI 控制器 v4：星港养成/六维加点/亲密度/剧情/赛季/6×4战棋布阵/实时抓宠 ============
    public class UIController : MonoBehaviour
    {
        public static UIController I;
        public Font CnFont;

        Canvas canvas;
        CanvasScaler scaler;
        GameObject currentScreen;
        int lastScreenW, lastScreenH;
        int rosterPage;
        bool dexShowMonsters;

        // 实时战斗界面动态刷新的控件引用
        class LiveUnitHudRefs
        {
            public int UnitId;
            public SavedSpirit Source;
            public RectTransform HpFill;
            public Image HpFillImg;
            public Text HpText;
            public RectTransform RageFill;
            public Text SubText;
            public Image CardBg;
            public float BarMaxW;
            public bool IsEnemy;
            public bool IsCapturable;
            public bool IsBoss;
        }

        Text liveToastText;
        Text liveCapsuleBtnText;
        Image liveCapsuleBtnImg;
        readonly List<LiveUnitHudRefs> liveHudCards = new List<LiveUnitHudRefs>();

        float RH => scaler != null ? scaler.referenceResolution.y : 1280f;

        // 自动巡游（--autotour 命令行参数）：自动化冒烟验证，逛完全部界面并截图
        bool tourMode;
        int tourStep;
        float tourTimer;

        void Awake()
        {
            I = this;
            CnFont = Font.CreateDynamicFontFromOSFont(new[] { "PingFang SC", "Microsoft YaHei", "Arial Unicode MS", "Helvetica" }, 32);
            tourMode = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--autotour") >= 0;
            if (tourMode) System.IO.Directory.CreateDirectory("/tmp/xingxian_shots");
        }

        void Start()
        {
            BuildCanvas();
            GameController.I.OnStateChanged += Render;
            Render();
        }

        void Update()
        {
            if (Screen.width != lastScreenW || Screen.height != lastScreenH)
            {
                lastScreenW = Screen.width;
                lastScreenH = Screen.height;
                UpdateCanvasScale();
                Render();
            }

            // 战斗中实时刷新野生奇遇精灵的捕捉成功率与战况播报！
            if (GameController.I.State == GameState.Battle)
                UpdateLiveBattleHUD();

            UpdateTour();
        }

        // ============ 自动巡游（--autotour，仅调试/自动化冒烟用） ============
        void UpdateTour()
        {
            if (!tourMode || tourStep >= 13) return;
            tourTimer += Time.deltaTime;
            switch (tourStep)
            {
                case 0: if (tourTimer > 2.5f) { Shot("01_title"); NextTour(1); } break;
                case 1: if (tourTimer > 1.0f) { GameController.I.EnterHub(); NextTour(2); } break;
                case 2: if (tourTimer > 1.6f) { Shot("02_hub_loadout"); NextTour(3); } break;
                case 3: if (tourTimer > 0.8f) { GameController.I.SetHubTab(HubTab.Stats); NextTour(4); } break;
                case 4: if (tourTimer > 1.2f) { Shot("03_hub_stats"); NextTour(5); } break;
                case 5: if (tourTimer > 0.8f) { GameController.I.SetHubTab(HubTab.Affinity); NextTour(6); } break;
                case 6: if (tourTimer > 1.2f) { Shot("04_hub_affinity"); NextTour(7); } break;
                case 7: if (tourTimer > 0.8f) { GameController.I.LaunchExpedition(); NextTour(8); } break;
                case 8: if (tourTimer > 1.8f) { Shot("05_tactical_prep"); NextTour(9); } break;
                case 9: if (tourTimer > 0.8f) { GameController.I.StartStageBattle(); NextTour(10); } break;
                case 10: if (tourTimer > 2.5f) { Shot("06_battle"); NextTour(11); } break;
                case 11: if (tourTimer > 4.0f) { Shot("06b_battle_late"); DumpCanvas(); NextTour(12); } break;
                case 12: if (tourTimer > 1.2f) { Application.Quit(); NextTour(13); } break;
            }
        }

        void NextTour(int step)
        {
            tourStep = step;
            tourTimer = 0;
        }

        void Shot(string name)
        {
            UnityEngine.ScreenCapture.CaptureScreenshot($"/tmp/xingxian_shots/{name}.png");
        }

        // 诊断：打印 Canvas 层级（排查界面残留）
        void DumpCanvas()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append($"[UI-DUMP] State={GameController.I.State} currentScreen={(currentScreen ? currentScreen.name : "null")} canvasChildren=");
            for (int i = 0; i < canvas.transform.childCount; i++)
            {
                var ch = canvas.transform.GetChild(i);
                sb.Append($" [{i}]{ch.name}(k={ch.childCount})");
                if (ch.childCount > 0)
                {
                    sb.Append("(first:");
                    for (int j = 0; j < Mathf.Min(4, ch.childCount); j++)
                        sb.Append(ch.GetChild(j).name + ",");
                    sb.Append(")");
                }
            }
            Debug.Log(sb.ToString());
        }

        void BuildCanvas()
        {
            var go = new GameObject("Canvas");
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.matchWidthOrHeight = 0f;
            go.AddComponent<GraphicRaycaster>();
            if (FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<UnityEngine.EventSystems.EventSystem>();
                es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }
            var bg = NewUIObject("Starfield", go.transform);
            var img = bg.AddComponent<Image>();
            img.sprite = UIStyle.Starfield();
            img.type = Image.Type.Tiled;
            Stretch(bg);
            UpdateCanvasScale();
        }

        void UpdateCanvasScale()
        {
            float h = Screen.height > 0 ? Screen.height : 1280;
            float w = Screen.width > 0 ? Screen.width : 720;
            scaler.referenceResolution = new Vector2(720, Mathf.Max(1120f, Mathf.Round(720f * h / w)));
        }

        void Render()
        {
            liveToastText = null;
            liveCapsuleBtnText = null;
            liveCapsuleBtnImg = null;
            liveHudCards.Clear();

            if (currentScreen != null)
            {
                currentScreen.SetActive(false);
                Destroy(currentScreen);
            }
            // 防御性清理：Canvas 下除星空背景外的残留旧界面根（立即隐藏并销毁，杜绝切屏残影）
            if (canvas != null)
            {
                for (int i = canvas.transform.childCount - 1; i >= 0; i--)
                {
                    var ch = canvas.transform.GetChild(i).gameObject;
                    if (ch.name == "Starfield") continue;
                    ch.SetActive(false);
                    Destroy(ch);
                }
            }
            switch (GameController.I.State)
            {
                case GameState.Title: BuildTitle(); break;
                case GameState.Hub: BuildHub(); break;
                case GameState.TacticalPrep: BuildTacticalPrep(); break;
                case GameState.Battle: BuildBattle(); break;
                case GameState.StageVictory: BuildStageVictory(); break;
                case GameState.ExpeditionEnd: BuildExpeditionEnd(); break;
            }
            if (currentScreen != null && GameController.I.State != GameState.Battle)
                currentScreen.AddComponent<FadeIn>();
        }

        // ============ UI 基础图元工具 ============

        GameObject NewUIObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            if (parent == canvas.transform) Stretch(go);
            return go;
        }

        void SetRect(GameObject go, float x, float y, float w, float h)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0, 0);
            rt.pivot = new Vector2(0, 0);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        void Stretch(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        Text MakeText(string str, Transform parent, float x, float y, float w, float h, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            var go = NewUIObject("Text", parent);
            SetRect(go, x, y, w, h);
            var t = go.AddComponent<Text>();
            t.font = CnFont;
            t.text = str;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        Image MakePanel(Transform parent, float x, float y, float w, float h, bool light = false)
        {
            var go = NewUIObject("Panel", parent);
            SetRect(go, x, y, w, h);
            var img = go.AddComponent<Image>();
            img.sprite = UIStyle.Panel(light);
            img.type = Image.Type.Sliced;
            return img;
        }

        Image MakeSolidBox(Transform parent, float x, float y, float w, float h, Color c)
        {
            var go = NewUIObject("Box", parent);
            SetRect(go, x, y, w, h);
            var img = go.AddComponent<Image>();
            img.sprite = UIStyle.Solid();
            img.type = Image.Type.Sliced;
            img.color = c;
            return img;
        }

        Button MakeButton(string label, Transform parent, float x, float y, float w, float h, System.Action onClick, bool gold = false, bool danger = false, int fontSize = 20)
        {
            var go = NewUIObject("Btn", parent);
            SetRect(go, x, y, w, h);
            var img = go.AddComponent<Image>();
            img.sprite = gold ? UIStyle.GoldButton() : danger ? UIStyle.DangerButton() : UIStyle.BlueButton();
            img.type = Image.Type.Sliced;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.highlightedColor = new Color(1.22f, 1.22f, 1.22f, 1f);
            colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
            btn.colors = colors;
            btn.onClick.AddListener(() => { GameAudio.Play(GameAudio.Click); onClick?.Invoke(); });

            var labelColor = gold ? new Color(0.20f, 0.13f, 0.02f) : Color.white;
            MakeText(label, go.transform, 4, 2, w - 8, h - 4, fontSize, labelColor, TextAnchor.MiddleCenter, true);
            return btn;
        }

        Color ElemTextColor(ElementType e) => e switch
        {
            ElementType.Fire => new Color(1f, 0.56f, 0.28f),
            ElementType.Nature => new Color(0.40f, 0.95f, 0.55f),
            ElementType.Ice => new Color(0.48f, 0.86f, 1f),
            ElementType.Thunder => new Color(0.52f, 0.92f, 1f),
            ElementType.Light => new Color(1f, 0.94f, 0.62f),
            ElementType.Shadow => new Color(0.80f, 0.56f, 1f),
            _ => Color.white,
        };

        Color RarityColor(EquipRarity r) => r switch
        {
            EquipRarity.Legend => new Color(1f, 0.82f, 0.28f),
            EquipRarity.Rare => new Color(0.78f, 0.55f, 1f),
            _ => new Color(0.48f, 0.82f, 1f),
        };

        // ============ 1. 主标题界面 ============

        void BuildTitle()
        {
            currentScreen = NewUIObject("Title", canvas.transform);
            var gc = GameController.I;
            var pf = gc.Profile;
            float cy = RH * 0.56f;

            var glow = NewUIObject("Glow", currentScreen.transform);
            SetRect(glow, 140, cy + 90, 440, 280);
            var gi = glow.AddComponent<Image>();
            gi.sprite = UIStyle.Glow();
            gi.color = new Color(0.38f, 0.72f, 1f, 0.48f);
            glow.AddComponent<PulseScale>().Amp = 0.06f;

            if (pf.Roster.Count > 0)
            {
                var hero = NewUIObject("HeroPreview", currentScreen.transform);
                SetRect(hero, 250, cy - 20, 220, 220);
                var hi = hero.AddComponent<Image>();
                hi.sprite = SpriteFactory.Get(pf.Roster[0]);
                hi.preserveAspect = true;
                hi.raycastTarget = false;
                var hfa = hero.AddComponent<FloatAnim>(); hfa.Amp = 6f; hfa.SwayDeg = 2.6f;
            }

            MakeText("星 弦 远 征", currentScreen.transform, 0, cy + 250, 720, 90, 68, UIStyle.Gold, TextAnchor.MiddleCenter, true);
            MakeText("— 精灵养成 · 6×4战术自走棋 · 随机奇遇搜打撤 —", currentScreen.transform, 0, cy + 190, 720, 40, 22, UIStyle.TextMain, TextAnchor.MiddleCenter);

            int totalSpecies = ContentRegistry.AllSpeciesIncludingPacks().Count;
            MakePanel(currentScreen.transform, 80, cy - 115, 560, 82, true);
            MakeText($"本地存档：拥有精灵 {pf.Roster.Count} 只  |  图鉴 {pf.UnlockedDex.Count}/{totalSpecies}  |  剧情 {pf.CompletedChapters.Count} 章",
                currentScreen.transform, 90, cy - 75, 540, 34, 18, UIStyle.Gold, TextAnchor.MiddleCenter, true);
            MakeText($"资源：星尘 {pf.Stardust} · 晶核 {pf.EvoCores} · 星币 {pf.Gold} · 最高通关 星域{pf.HighestTierCleared}",
                currentScreen.transform, 90, cy - 108, 540, 30, 16, UIStyle.TextSub, TextAnchor.MiddleCenter);

            MakeButton(gc.LoadedFromDisk ? "继续星港存档" : "进入星港基地", currentScreen.transform, 180, cy - 230, 360, 84, () => gc.EnterHub(), gold: true, fontSize: 26);
            MakeButton("模块与玩法说明", currentScreen.transform, 180, cy - 315, 172, 62, () => ShowGuideModal(), fontSize: 18);
            MakeButton("重置新开存档", currentScreen.transform, 368, cy - 315, 172, 62, () => ShowConfirmResetModal(), danger: true, fontSize: 18);

            MakeText("每只精灵拥有六维天赋、加点、亲密度与 3 选 1 独特技能\n带队闯荡 5 关随机地形与奇遇：捕捉异色幼灵，或战败痛失爱宠！",
                currentScreen.transform, 60, 36, 600, 70, 18, UIStyle.TextSub, TextAnchor.MiddleCenter);
        }

        void ShowConfirmResetModal()
        {
            var modal = MakeModalBox("重置本地存档", 560, 320, out var box);
            MakeText("确定要删除当前本地存档并重新领取初始御三家幼灵吗？\n（已培养的精灵、装备与剧情进度将清空）",
                box.transform, 30, 110, 500, 110, 20, UIStyle.TextMain, TextAnchor.MiddleCenter);
            MakeButton("取消", box.transform, 60, 26, 200, 62, () => Destroy(modal));
            MakeButton("确认重置", box.transform, 300, 26, 200, 62, () => { Destroy(modal); GameController.I.StartFreshNewGame(); }, danger: true);
        }

        void ShowGuideModal()
        {
            var modal = MakeModalBox("星弦远征 · 核心系统指南", 640, 760, out var box);
            string guide =
                "【1. 差异化精灵养成】\n" +
                "· 六维属性：生命/攻击/防御/速度/暴击/专注。捕捉时随机生成 0~31 先天天赋（★异色精灵有高保底），升级获得自由训练点（单项上限20，随时免费洗点）。\n" +
                "· 可变进化：支持 2 阶或 3 阶进化，进化蜕变形态并解锁全新专属技能；付费/赛季终阶精灵仅跳过养成时间，绝不碾压手养精灵。\n\n" +
                "【2. 亲密度陪伴系统】\n" +
                "· 不可花钱购买！通过喂食、梳理、并肩作战与阅读剧情提升（0~5级），最高+8%全属性，3级解锁开战默契回怒，4级解锁每场1次濒死锁1血“不愿倒下”！\n\n" +
                "【3. 3选1配招 × 随机词缀/联动特效装备】\n" +
                "· 每只精灵有 3 个截然不同的专属技能，每场战前可针对关卡随时切换携带其中 1 个；穿戴双槽装备（每件带随机词缀，限定联动武器拥有专属战场拖尾与领域特效）。\n\n" +
                "【4. 6×4地形自走棋 × 每战随机奇遇 × 战败永久遗失】\n" +
                "· 无跑图大地图，5关由随机地形棋盘×敌阵×8大奇遇动态组合；战中可实时丢胶囊抓野生/旧宠，局势危急可紧急撤退保命；一旦贪心团灭，带入精灵与装备将永久遗失并化为【英灵纹章】！";
            MakeText(guide, box.transform, 28, 96, 584, 590, 17, UIStyle.TextMain, TextAnchor.UpperLeft);
            MakeButton("明 白 了", box.transform, 180, 22, 280, 60, () => Destroy(modal), gold: true, fontSize: 22);
        }

        // ============ 2. 星港养成整备基地（Hub） ============

        void BuildHub()
        {
            currentScreen = NewUIObject("Hub", canvas.transform);
            var gc = GameController.I;
            var pf = gc.Profile;

            if (gc.TriggerEvolveFlash)
            {
                gc.TriggerEvolveFlash = false;
                var fx = NewUIObject("EvoFlash", currentScreen.transform);
                Stretch(fx);
                var fi = fx.AddComponent<Image>();
                fi.sprite = UIStyle.Glow();
                fi.color = UIStyle.Gold;
                fi.raycastTarget = false;
                fx.AddComponent<FlashOut>().Speed = 2.6f;
            }

            // ---- 顶部资源与快捷模块入口 ----
            float topY = RH - 68;
            MakePanel(currentScreen.transform, 10, topY, 700, 60, true);
            MakeText($"✦星尘 {pf.Stardust}   ◈晶核 {pf.EvoCores}   ●星币 {pf.Gold}   ◉胶囊 {pf.Capsules}",
                currentScreen.transform, 22, topY + 6, 420, 48, 17, UIStyle.Gold, TextAnchor.MiddleLeft, true);

            int unreadChapters = StorySystem.Available(pf).Count;
            MakeButton("图鉴", currentScreen.transform, 444, topY + 8, 80, 44, () => ShowDexModal(), fontSize: 16);
            MakeButton(unreadChapters > 0 ? $"剧情({unreadChapters})" : "剧情", currentScreen.transform, 528, topY + 8, 88, 44, () => ShowStoryModal(), gold: unreadChapters > 0, fontSize: 16);
            MakeButton("赛季", currentScreen.transform, 620, topY + 8, 82, 44, () => ShowSeasonModal(), fontSize: 16);

            // ---- 动态消息播报条 ----
            float noticeY = topY - 36;
            string notice = string.IsNullOrEmpty(pf.LastNotice)
                ? "欢迎回到阿卡迪亚星港！勾选最多5只精灵组建远征队，点击精灵培养属性与亲密度。"
                : pf.LastNotice;
            MakeSolidBox(currentScreen.transform, 12, noticeY, 696, 32, new Color(0.08f, 0.14f, 0.32f, 0.92f));
            MakeText(notice, currentScreen.transform, 20, noticeY + 2, 680, 28, 15, new Color(0.68f, 0.94f, 1f), TextAnchor.MiddleCenter);

            // ---- 精灵仓库横栏（支持翻页，点击选中培养，点角标勾选出战） ----
            float rosterY = noticeY - 118;
            MakePanel(currentScreen.transform, 12, rosterY, 696, 112, false);
            int perPage = 5;
            int maxPage = Mathf.Max(0, (pf.Roster.Count - 1) / perPage);
            rosterPage = Mathf.Clamp(rosterPage, 0, maxPage);

            if (maxPage > 0)
            {
                MakeButton("◀", currentScreen.transform, 16, rosterY + 28, 34, 56, () => { rosterPage = Mathf.Max(0, rosterPage - 1); Render(); }, fontSize: 16);
                MakeButton("▶", currentScreen.transform, 670, rosterY + 28, 34, 56, () => { rosterPage = Mathf.Min(maxPage, rosterPage + 1); Render(); }, fontSize: 16);
            }

            float startX = maxPage > 0 ? 56f : 24f;
            float cardStep = maxPage > 0 ? 122f : 134f;
            for (int i = 0; i < perPage; i++)
            {
                int rIdx = rosterPage * perPage + i;
                if (rIdx >= pf.Roster.Count) break;
                var sp = pf.Roster[rIdx];
                bool isSel = sp == gc.SelectedHubSpirit;
                bool inSquad = gc.SelectedForExpedition.Contains(sp.Uid);
                float cx = startX + i * cardStep;

                var cBox = MakeSolidBox(currentScreen.transform, cx, rosterY + 6, 116, 100,
                    isSel ? new Color(0.24f, 0.38f, 0.72f, 0.98f) : new Color(0.11f, 0.15f, 0.32f, 0.95f));
                var cBtn = cBox.gameObject.AddComponent<Button>();
                cBtn.targetGraphic = cBox;
                cBtn.onClick.AddListener(() => gc.SelectHubSpirit(sp));

                var av = NewUIObject("Av", cBox.transform);
                SetRect(av, 6, 26, 56, 56);
                var avi = av.AddComponent<Image>();
                avi.sprite = SpriteFactory.Get(sp);
                avi.preserveAspect = true;
                avi.raycastTarget = false;

                MakeText($"Lv.{sp.Level}\n{sp.EvoStage}/{sp.Species.MaxStage}阶", cBox.transform, 62, 34, 52, 46, 14, UIStyle.TextMain, TextAnchor.MiddleLeft, true);
                MakeText(sp.DisplayName, cBox.transform, 4, 3, 108, 22, 14, sp.IsShiny ? UIStyle.Gold : ElemTextColor(sp.Species.Element), TextAnchor.MiddleCenter, true);

                // 出战勾选小按钮
                MakeButton(inSquad ? "✓出战" : "+备战", cBox.transform, 56, 76, 56, 21, () => gc.ToggleExpeditionMember(sp), gold: inSquad, fontSize: 12);
            }

            // ---- 当前选中精灵主展示卡（立绘 + 综合面板 + 升级/突破进化） ----
            float heroY = rosterY - 196;
            MakePanel(currentScreen.transform, 12, heroY, 696, 190, true);
            var cur = gc.SelectedHubSpirit;
            if (cur != null)
            {
                var portraitBg = MakeSolidBox(currentScreen.transform, 24, heroY + 14, 162, 162, new Color(0.06f, 0.09f, 0.22f, 0.92f));
                var pGo = NewUIObject("BigSprite", portraitBg.transform);
                SetRect(pGo, 8, 8, 146, 146);
                var pImg = pGo.AddComponent<Image>();
                pImg.sprite = SpriteFactory.Get(cur);
                pImg.preserveAspect = true;
                pImg.raycastTarget = false;
                var hfa2 = pGo.AddComponent<FloatAnim>(); hfa2.Amp = 3.5f; hfa2.SwayDeg = 2.2f;

                string stars = new string('★', cur.TalentStars) + new string('☆', 5 - cur.TalentStars);
                MakeText($"{cur.DisplayName}  Lv.{cur.Level}", currentScreen.transform, 200, heroY + 148, 320, 34, 24, cur.IsShiny ? UIStyle.Gold : UIStyle.TextMain, TextAnchor.MiddleLeft, true);
                MakeText($"{cur.Species.ClanName} · {ElementRules.Name(cur.Species.Element)}  |  形态 {cur.EvoStage}/{cur.Species.MaxStage}阶",
                    currentScreen.transform, 200, heroY + 121, 340, 26, 15, ElemTextColor(cur.Species.Element), TextAnchor.MiddleLeft, true);
                MakeText($"性格：{NatureRules.Name(cur.Nature)}({NatureRules.Desc(cur.Nature)})",
                    currentScreen.transform, 200, heroY + 95, 480, 24, 14, UIStyle.TextSub, TextAnchor.MiddleLeft);
                MakeText($"天赋评级：{stars}   ♥亲密度：Lv.{cur.AffinityLevel}【{AffinitySystem.Title(cur.AffinityLevel)}】",
                    currentScreen.transform, 200, heroY + 68, 480, 24, 14, new Color(1f, 0.82f, 0.55f), TextAnchor.MiddleLeft, true);

                float defVal = 40f * cur.CalcStat(StatId.Def);
                int defPct = Mathf.RoundToInt(Mathf.Min(0.55f, defVal / (defVal + 200f)) * 100f);
                MakeText($"生命 {cur.CalcMaxHp():F0}   攻击 {cur.CalcAtk():F0}   减伤 {defPct}%   攻速 {cur.CalcAtkSpeed():F2}/s",
                    currentScreen.transform, 200, heroY + 42, 490, 26, 15, UIStyle.HpGreen, TextAnchor.MiddleLeft, true);

                string evoHint = cur.EvoStage >= cur.Species.MaxStage
                    ? "★ 已达最终形态"
                    : (cur.CanEvolve ? $"★ 可突破至 {cur.EvoStage + 1}阶！" : $"Lv.{cur.NextEvoLevelReq} 解锁下一阶进化");
                MakeText($"携带技：《{cur.ActiveSkill.Name}》  |  {evoHint}",
                    currentScreen.transform, 200, heroY + 16, 330, 26, 14, UIStyle.Gold, TextAnchor.MiddleLeft);

                // 升级 & 进化按钮（右侧）
                MakeButton($"升级 ({cur.UpgradeStardustCost}尘)", currentScreen.transform, 536, heroY + 124, 158, 52, () => gc.DoLevelUp(),
                    gold: pf.Stardust >= cur.UpgradeStardustCost, fontSize: 16);

                if (cur.CanEvolve)
                {
                    var evoBtn = MakeButton($"✦进化 ({cur.EvolveCoreCost}核)", currentScreen.transform, 536, heroY + 62, 158, 54, () => gc.DoEvolve(),
                        gold: true, fontSize: 17);
                    evoBtn.gameObject.AddComponent<PulseScale>().Amp = 0.05f;
                }
                else if (cur.EvoStage < cur.Species.MaxStage)
                {
                    MakeButton($"需Lv.{cur.NextEvoLevelReq} ({cur.EvolveCoreCost}核)", currentScreen.transform, 536, heroY + 62, 158, 48, () => GameAudio.Play(GameAudio.Error), fontSize: 14);
                }
            }

            // ---- 三大模块化养成页签切换栏 ----
            float tabY = heroY - 50;
            string pBadge = cur != null && cur.FreePoints > 0 ? $"({cur.FreePoints})" : "";
            MakeButton("① 技能(3选1) & 装备", currentScreen.transform, 12, tabY, 226, 44, () => gc.SetHubTab(HubTab.Loadout), gold: gc.CurrentHubTab == HubTab.Loadout, fontSize: 16);
            MakeButton($"② 六维天赋 & 加点{pBadge}", currentScreen.transform, 247, tabY, 226, 44, () => gc.SetHubTab(HubTab.Stats), gold: gc.CurrentHubTab == HubTab.Stats, fontSize: 16);
            MakeButton("③ ♥亲密度互动 & 传记", currentScreen.transform, 482, tabY, 226, 44, () => gc.SetHubTab(HubTab.Affinity), gold: gc.CurrentHubTab == HubTab.Affinity, fontSize: 16);

            // ---- 模块化子面板内容区（底部留 108px 给固定出征栏） ----
            float contentBottom = 114f;
            float contentH = Mathf.Max(260f, tabY - 6f - contentBottom);
            var subPanel = MakePanel(currentScreen.transform, 12, contentBottom, 696, contentH, false);

            if (cur != null)
            {
                switch (gc.CurrentHubTab)
                {
                    case HubTab.Loadout: BuildHubLoadoutTab(subPanel.transform, cur, contentH); break;
                    case HubTab.Stats: BuildHubStatsTab(subPanel.transform, cur, contentH); break;
                    case HubTab.Affinity: BuildHubAffinityTab(subPanel.transform, cur, contentH); break;
                }
            }

            // ---- 底部固定出征栏 ----
            MakePanel(currentScreen.transform, 12, 10, 696, 98, true);
            for (int t = 1; t <= 3; t++)
            {
                int tier = t;
                string tName = t == 1 ? "星域I·初探" : (t == 2 ? "星域II·裂隙" : "星域III·深渊");
                MakeButton(tName, currentScreen.transform, 24 + (t - 1) * 116, 58, 110, 40, () =>
                {
                    gc.SelectedDifficultyTier = tier;
                    Render();
                }, gold: gc.SelectedDifficultyTier == tier, fontSize: 14);
            }
            MakeText("⚠️ 战败团灭将永久失去带入的精灵与装备！", currentScreen.transform, 24, 17, 356, 34, 14, new Color(1f, 0.66f, 0.48f), TextAnchor.MiddleLeft);

            int squadCnt = gc.SelectedForExpedition.Count;
            MakeButton($"开启5关探索 (带入{squadCnt}只)", currentScreen.transform, 384, 18, 310, 80, () => gc.LaunchExpedition(), gold: true, fontSize: 22);
        }

        void BuildHubLoadoutTab(Transform parent, SavedSpirit cur, float h)
        {
            var gc = GameController.I;
            var pf = gc.Profile;

            // 1. 独特的 3 个专属技能（每场携带 1 个）
            MakeText("— 独特专属技能（点击切换本场携带，随进化解锁新流派）—", parent, 12, h - 30, 672, 24, 15, UIStyle.Gold, TextAnchor.MiddleLeft, true);
            float skH = Mathf.Min(126f, h * 0.34f);
            float skY = h - 34 - skH;
            for (int i = 0; i < cur.Species.Skills.Length && i < 3; i++)
            {
                int idx = i;
                var sk = cur.Species.Skills[i];
                bool unlocked = cur.EvoStage >= sk.UnlockStage;
                bool active = unlocked && cur.ActiveSkill == sk;
                float sx = 12 + i * 226;

                var box = MakeSolidBox(parent, sx, skY, 218, skH,
                    active ? new Color(0.32f, 0.26f, 0.08f, 0.96f) :
                    unlocked ? new Color(0.13f, 0.19f, 0.40f, 0.95f) : new Color(0.08f, 0.09f, 0.18f, 0.85f));
                if (unlocked)
                {
                    var b = box.gameObject.AddComponent<Button>();
                    b.targetGraphic = box;
                    b.onClick.AddListener(() => gc.DoSelectSkill(cur, idx));
                }

                string badge = active ? "★已携带" : (unlocked ? "点击携带" : $"需{sk.UnlockStage}阶解锁");
                MakeText($"[{sk.StyleTag}] {badge}", box.transform, 8, skH - 26, 202, 22, 13, active ? UIStyle.Gold : (unlocked ? UIStyle.HpGreen : UIStyle.Danger), TextAnchor.MiddleLeft, true);
                MakeText(sk.Name, box.transform, 8, skH - 52, 202, 26, 17, unlocked ? UIStyle.TextMain : UIStyle.TextSub, TextAnchor.MiddleLeft, true);
                MakeText(sk.Desc, box.transform, 8, 4, 202, skH - 58, 13, UIStyle.TextSub, TextAnchor.UpperLeft);
            }

            // 2. 双槽穿戴装备 + 军械库
            float eqTop = skY - 8;
            MakeText($"— 已穿戴装备 ({cur.Equips.Count}/2，点击卸下) & 基地军械库 (点击穿戴) —", parent, 12, eqTop - 24, 672, 22, 15, UIStyle.TextMain, TextAnchor.MiddleLeft, true);

            float slotY = eqTop - 84;
            for (int i = 0; i < 2; i++)
            {
                int sIdx = i;
                float sx = 12 + i * 340;
                if (i < cur.Equips.Count)
                {
                    var eq = cur.Equips[i];
                    var eb = MakeSolidBox(parent, sx, slotY, 332, 56, new Color(0.16f, 0.24f, 0.46f, 0.96f));
                    var btn = eb.gameObject.AddComponent<Button>();
                    btn.targetGraphic = eb;
                    btn.onClick.AddListener(() => gc.DoUnequip(cur, sIdx));
                    MakeText(FormatEquipTitle(eq), eb.transform, 10, 28, 312, 24, 15, RarityColor(eq.Template.Rarity), TextAnchor.MiddleLeft, true);
                    MakeText(FormatEquipSub(eq), eb.transform, 10, 4, 312, 22, 13, UIStyle.TextSub, TextAnchor.MiddleLeft);
                }
                else
                {
                    MakeSolidBox(parent, sx, slotY, 332, 56, new Color(0.08f, 0.10f, 0.22f, 0.80f));
                    MakeText(i == 0 ? "[空装备槽 ① · 点击下方装备穿戴]" : "[空装备槽 ② · 点击下方装备穿戴]", parent, sx, slotY, 332, 56, 14, UIStyle.TextSub, TextAnchor.MiddleCenter);
                }
            }

            // 军械库前 4 件快捷穿戴
            float armY = slotY - 62;
            if (pf.Armory.Count == 0)
            {
                MakeText("军械库暂无空闲装备（可通过下方锻造、推进剧情或远征搜刮获得）", parent, 12, armY + 12, 672, 36, 14, UIStyle.TextSub, TextAnchor.MiddleCenter);
            }
            else
            {
                for (int i = 0; i < pf.Armory.Count && i < 4; i++)
                {
                    var item = pf.Armory[i];
                    float ax = 12 + i * 170;
                    var ab = MakeSolidBox(parent, ax, armY, 164, 56, new Color(0.12f, 0.16f, 0.34f, 0.94f));
                    var btn = ab.gameObject.AddComponent<Button>();
                    btn.targetGraphic = ab;
                    btn.onClick.AddListener(() => gc.DoEquip(item));
                    MakeText(item.Template.Name, ab.transform, 6, 28, 152, 24, 14, RarityColor(item.Template.Rarity), TextAnchor.MiddleCenter, true);
                    MakeText(FormatAffixShort(item), ab.transform, 4, 4, 156, 22, 12, UIStyle.TextSub, TextAnchor.MiddleCenter);
                }
            }

            // 底部基地补给行
            MakeButton("买捕捉胶囊 (15币)", parent, 12, 10, 216, 42, () => gc.DoBuyCapsule(), fontSize: 15);
            MakeButton("锻造随机装备 (35币)", parent, 240, 10, 216, 42, () => gc.DoForgeEquip(), fontSize: 15);
            MakeButton("招募新幼灵 (45币)", parent, 468, 10, 216, 42, () => gc.DoRecruitRookie(), fontSize: 15);
        }

        string FormatEquipTitle(EquipInstance eq)
        {
            string tag = eq.IsLegacy ? "[英灵] " : (eq.Template.Limited ? "[限定联动] " : "");
            return tag + eq.Template.Name + " (点击卸下)";
        }

        string FormatEquipSub(EquipInstance eq)
        {
            string af = FormatAffixShort(eq);
            return string.IsNullOrEmpty(af) ? eq.Template.Desc : $"{af} | {eq.Template.Desc}";
        }

        string FormatAffixShort(EquipInstance eq)
        {
            if (eq.Affixes == null || eq.Affixes.Count == 0) return eq.Template.Desc;
            string s = "词缀:";
            foreach (var a in eq.Affixes)
                s += $"{StatSystem.Name(a.Stat)}+{(a.Pct * 100f):F1}% ";
            return s;
        }

        void BuildHubStatsTab(Transform parent, SavedSpirit cur, float h)
        {
            var gc = GameController.I;
            MakeText($"可用自由训练点：{cur.FreePoints} 点（每升1级获2点，单项上限 {StatSystem.TrainCapPerStat}）",
                parent, 16, h - 42, 480, 32, 16, cur.FreePoints > 0 ? UIStyle.Gold : UIStyle.TextMain, TextAnchor.MiddleLeft, true);
            MakeButton("免费洗点重置", parent, 520, h - 46, 160, 38, () => gc.DoResetStatPoints(), fontSize: 14);

            float rowH = Mathf.Min(46f, (h - 66f) / 6f);
            for (int i = 0; i < StatSystem.Count; i++)
            {
                StatId st = (StatId)i;
                float ry = h - 58f - (i + 1) * rowH;
                int tal = cur.Talent[i];
                int trn = cur.Train[i];

                MakeSolidBox(parent, 14, ry + 2, 668, rowH - 4, new Color(0.10f, 0.14f, 0.30f, 0.90f));
                MakeText(StatSystem.Name(st), parent, 26, ry, 76, rowH, 17, UIStyle.TextMain, TextAnchor.MiddleLeft, true);

                Color talCol = tal >= 26 ? UIStyle.Gold : (tal >= 18 ? UIStyle.HpGreen : UIStyle.TextSub);
                MakeText($"先天天赋 {tal}/31", parent, 106, ry, 145, rowH, 15, talCol, TextAnchor.MiddleLeft, tal >= 25);

                // 训练加点进度条
                MakeSolidBox(parent, 255, ry + rowH * 0.5f - 7, 160, 14, new Color(0.05f, 0.07f, 0.16f, 1f));
                float fillW = 160f * (trn / (float)StatSystem.TrainCapPerStat);
                if (fillW > 1f)
                    MakeSolidBox(parent, 255, ry + rowH * 0.5f - 7, fillW, 14, UIStyle.HpGreen);

                MakeText($"训练 +{trn}/{StatSystem.TrainCapPerStat}  (×{cur.CalcStat(st):F2})",
                    parent, 426, ry, 172, rowH, 14, UIStyle.TextMain, TextAnchor.MiddleLeft);

                bool canAdd = cur.FreePoints > 0 && trn < StatSystem.TrainCapPerStat;
                MakeButton("+1", parent, 608, ry + 5, 66, rowH - 10, () => gc.DoSpendStatPoint(st), gold: canAdd, fontSize: 15);
            }
        }

        void BuildHubAffinityTab(Transform parent, SavedSpirit cur, float h)
        {
            var gc = GameController.I;
            var pf = gc.Profile;
            int lv = cur.AffinityLevel;
            int toNext = AffinitySystem.XpToNext(cur.AffinityXp);

            MakeText($"♥ 亲密度等级：Lv.{lv} / 5 【{AffinitySystem.Title(lv)}】   全属性加成 +{(AffinitySystem.StatMul(lv) - 1f) * 100f:F1}%",
                parent, 18, h - 40, 660, 30, 18, new Color(1f, 0.78f, 0.86f), TextAnchor.MiddleLeft, true);
            MakeText(lv >= AffinitySystem.MaxLevel ? $"累计亲密经验 {cur.AffinityXp}（已满级·生死之交！）" : $"当前经验 {cur.AffinityXp}  |  距离下一级还需 {toNext} 点（不可购买，仅靠陪伴与并肩作战提升）",
                parent, 18, h - 66, 660, 24, 13, UIStyle.TextSub, TextAnchor.MiddleLeft);

            // 各等级特权一览
            float py = h - 96;
            for (int k = 1; k <= 5; k++)
            {
                bool on = lv >= k;
                MakeText($"{(on ? "★" : "☆")} Lv.{k}【{AffinitySystem.Title(k)}】：{AffinitySystem.Perk(k)}",
                    parent, 22, py, 650, 24, 14, on ? UIStyle.Gold : UIStyle.TextSub, TextAnchor.MiddleLeft, on);
                py -= 26f;
            }

            // 氏族传记
            MakeSolidBox(parent, 16, 66, 664, Mathf.Max(46f, py - 68f), new Color(0.08f, 0.11f, 0.24f, 0.90f));
            MakeText($"【精灵传记】{cur.Species.Lore}   (生涯胜场 {cur.BattlesWon} · 累计击败 {cur.TotalKills})",
                parent, 26, 70, 644, Mathf.Max(38f, py - 74f), 13, UIStyle.TextSub, TextAnchor.MiddleLeft);

            pf.InteractToday.TryGetValue(cur.Uid, out int doneToday);
            int left = Mathf.Max(0, 3 - doneToday);
            MakeButton($"喂食星果 (+6亲密 · 余{left}/3)", parent, 20, 12, 316, 46, () => gc.DoInteractAffinity(AffinitySystem.Source.Feed), gold: left > 0, fontSize: 16);
            MakeButton($"梳理陪伴 (+3亲密 · 余{left}/3)", parent, 360, 12, 316, 46, () => gc.DoInteractAffinity(AffinitySystem.Source.Groom), gold: left > 0, fontSize: 16);
        }

        // ============ 3. 剧情阅读 / 赛季内容包 / 全图鉴弹窗 ============

        GameObject MakeModalBox(string title, float w, float h, out Image box)
        {
            var modal = NewUIObject("Modal", canvas.transform);
            Stretch(modal);
            modal.AddComponent<Image>().color = new Color(0.02f, 0.03f, 0.09f, 0.88f);
            var boxGo = NewUIObject("Box", modal.transform);
            var rt = boxGo.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(-w / 2f, -h / 2f);
            rt.offsetMax = new Vector2(w / 2f, h / 2f);
            box = boxGo.AddComponent<Image>();
            box.sprite = UIStyle.Panel(true);
            box.type = Image.Type.Sliced;
            MakeText(title, box.transform, 20, h - 56, w - 40, 44, 26, UIStyle.Gold, TextAnchor.MiddleCenter, true);
            return modal;
        }

        void ShowStoryModal()
        {
            var gc = GameController.I;
            var pf = gc.Profile;
            var chapters = ContentRegistry.AllChapters();
            var modal = MakeModalBox("长线星弦纪事 · 剧情章节", 660, 820, out var box);

            float y = 650f;
            foreach (var ch in chapters)
            {
                bool done = pf.CompletedChapters.Contains(ch.Id);
                bool unlocked = StorySystem.IsUnlocked(pf, ch);

                var row = MakeSolidBox(box.transform, 22, y, 616, 102,
                    unlocked ? new Color(0.18f, 0.28f, 0.56f, 0.96f) : new Color(0.09f, 0.12f, 0.26f, 0.92f));
                MakeText($"[{ch.PackId}] {ch.Title}", row.transform, 14, 64, 430, 30, 18, done ? UIStyle.HpGreen : (unlocked ? UIStyle.Gold : UIStyle.TextSub), TextAnchor.MiddleLeft, true);

                string req = $"奖励：星尘+{ch.RewardStardust} 晶核+{ch.RewardCores} 星币+{ch.RewardGold}" + (!string.IsNullOrEmpty(ch.RewardEquipId) ? " + ★限定联动武器！" : "");
                if (!done && !unlocked)
                {
                    req = "解锁条件：";
                    if (!string.IsNullOrEmpty(ch.RequiresChapterId)) req += $"完成前置章节 ";
                    if (ch.RequiresTierCleared > 0) req += $"通关星域{ch.RequiresTierCleared} ";
                    if (ch.RequiresSpeciesId > 0) req += $"拥有[{GameDB.GetSpecies(ch.RequiresSpeciesId).GetName(2)}]且亲密度≥Lv.{ch.RequiresAffinityLevel}";
                }
                MakeText(req, row.transform, 14, 12, 440, 48, 14, UIStyle.TextSub, TextAnchor.MiddleLeft);

                if (done)
                    MakeButton("已完成", row.transform, 466, 26, 134, 50, () => OpenChapterReader(ch, modal, replayOnly: true), fontSize: 15);
                else if (unlocked)
                    MakeButton("阅读领奖", row.transform, 466, 26, 134, 50, () => OpenChapterReader(ch, modal, replayOnly: false), gold: true, fontSize: 16);
                else
                    MakeText("未解锁", row.transform, 466, 26, 134, 50, 15, UIStyle.TextSub, TextAnchor.MiddleCenter);

                y -= 114f;
                if (y < 90f) break;
            }

            MakeButton("关  闭", box.transform, 190, 20, 280, 56, () => Destroy(modal), gold: true);
        }

        void OpenChapterReader(StoryChapter ch, GameObject parentModal, bool replayOnly)
        {
            if (parentModal != null) Destroy(parentModal);
            var modal = MakeModalBox(ch.Title, 650, 640, out var box);

            string lines = "";
            foreach (var b in ch.Beats)
                lines += $"【{b.Speaker}】\n“{b.Text}”\n\n";

            MakeText(lines, box.transform, 34, 110, 582, 450, 19, UIStyle.TextMain, TextAnchor.UpperLeft);
            MakeButton(replayOnly ? "返回" : "完成章节并领取奖励", box.transform, 155, 24, 340, 64, () =>
            {
                Destroy(modal);
                if (!replayOnly) GameController.I.DoCompleteStory(ch);
            }, gold: true, fontSize: 20);
        }

        void ShowSeasonModal()
        {
            var gc = GameController.I;
            var pf = gc.Profile;
            var modal = MakeModalBox("赛季扩充包 & 终阶直购中心", 660, 760, out var box);

            MakeText("模块化架构支持每季热插拔新精灵、限定联动武器与新剧情章节。\n付费直购精灵仅跳过前期养成直接以终阶入库，与手养精灵同级公平对抗！",
                box.transform, 26, 620, 608, 68, 15, new Color(0.68f, 0.92f, 1f), TextAnchor.MiddleCenter);

            float y = 430f;
            foreach (var sp in ContentRegistry.AllSpeciesIncludingPacks())
            {
                if (sp.PackId == "base") continue;
                var card = MakeSolidBox(box.transform, 24, y, 612, 168, new Color(0.14f, 0.20f, 0.44f, 0.96f));
                var av = NewUIObject("Sp", card.transform);
                SetRect(av, 14, 16, 136, 136);
                var avi = av.AddComponent<Image>();
                avi.sprite = SpriteFactory.GetBySpec(sp.SpeciesId, sp.MaxStage);
                avi.preserveAspect = true;

                string tag = sp.Acquire == AcquireType.Premium ? "【直购终阶精灵 · 直接满阶入队】" : "【赛季活动精灵 · 3阶成长】";
                MakeText($"{sp.GetName(sp.MaxStage)}  {tag}", card.transform, 162, 122, 434, 32, 18, UIStyle.Gold, TextAnchor.MiddleLeft, true);
                MakeText($"{sp.ClanName} · {ElementRules.Name(sp.Element)} · 共{sp.MaxStage}阶形态 ({string.Join(" → ", sp.StageNames)})",
                    card.transform, 162, 92, 434, 26, 14, ElemTextColor(sp.Element), TextAnchor.MiddleLeft);
                MakeText(sp.Lore, card.transform, 162, 54, 434, 36, 14, UIStyle.TextSub, TextAnchor.MiddleLeft);

                MakeButton(sp.Acquire == AcquireType.Premium ? "免费体验直领终阶" : "领取活动幼灵",
                    card.transform, 396, 10, 198, 42, () => { Destroy(modal); gc.DoClaimPackSpecies(sp.SpeciesId); }, gold: true, fontSize: 15);
                y -= 184f;
            }

            MakeText("提示：通关【星域I】并在剧情中推进赛季一《霜月之约》，可免费获得限定联动武器【霜月见证者（带战场月白星芒拖尾与击杀领域）】！",
                box.transform, 28, 92, 604, 58, 14, UIStyle.Gold, TextAnchor.MiddleCenter);
            MakeButton("关  闭", box.transform, 190, 20, 280, 56, () => Destroy(modal), gold: true);
        }

        void ShowDexModal()
        {
            var pf = GameController.I.Profile;
            var allSpirits = ContentRegistry.AllSpeciesIncludingPacks();
            var allMonsters = GameDB.AllMonsters;
            string modalTitle = dexShowMonsters
                ? $"星域反派魔物与首领档案 ({allMonsters.Length}种)"
                : $"阿卡迪亚精灵图鉴 ({pf.UnlockedDex.Count}/{allSpirits.Count})";
            var modal = MakeModalBox(modalTitle, 676, 910, out var box);

            MakeButton($"✦ 可收集精灵图鉴 ({pf.UnlockedDex.Count}/{allSpirits.Count})", box.transform, 24, 796, 306, 44, () =>
            {
                dexShowMonsters = false;
                Destroy(modal);
                ShowDexModal();
            }, gold: !dexShowMonsters, fontSize: 16);

            MakeButton($"☠ 反派魔物与首领 ({allMonsters.Length})", box.transform, 346, 796, 306, 44, () =>
            {
                dexShowMonsters = true;
                Destroy(modal);
                ShowDexModal();
            }, gold: dexShowMonsters, danger: dexShowMonsters, fontSize: 16);

            if (!dexShowMonsters)
            {
                for (int i = 0; i < allSpirits.Count && i < 15; i++)
                {
                    var sp = allSpirits[i];
                    bool owned = pf.UnlockedDex.Contains(sp.SpeciesId);
                    int col = i % 3, row = i / 3;
                    float cx = 20 + col * 214;
                    float cy = 646 - row * 144;

                    var cell = MakeSolidBox(box.transform, cx, cy, 204, 134,
                        owned ? new Color(0.14f, 0.22f, 0.46f, 0.96f) : new Color(0.07f, 0.09f, 0.20f, 0.90f));
                    var av = NewUIObject("Av", cell.transform);
                    SetRect(av, 8, 34, 74, 74);
                    var avi = av.AddComponent<Image>();
                    avi.sprite = SpriteFactory.GetBySpec(sp.SpeciesId, sp.MaxStage);
                    avi.preserveAspect = true;
                    if (!owned) avi.color = new Color(0.15f, 0.18f, 0.28f, 0.85f);

                    MakeText($"#{sp.SpeciesId} {sp.GetName(sp.MaxStage)}", cell.transform, 84, 82, 114, 38, 15, owned ? UIStyle.Gold : UIStyle.TextSub, TextAnchor.MiddleLeft, true);
                    MakeText($"{ElementRules.Name(sp.Element)} · {sp.MaxStage}阶\n{(sp.IsVariant ? "奇遇异种" : (sp.PackId != "base" ? "赛季限定" : "原生氏族"))}",
                        cell.transform, 84, 38, 114, 42, 12, ElemTextColor(sp.Element), TextAnchor.MiddleLeft);
                    MakeText(string.Join("→", sp.StageNames), cell.transform, 6, 4, 192, 26, 12, UIStyle.TextSub, TextAnchor.MiddleCenter);
                }
            }
            else
            {
                for (int i = 0; i < allMonsters.Length && i < 9; i++)
                {
                    var mon = allMonsters[i];
                    int col = i % 3, row = i / 3;
                    float cx = 20 + col * 214;
                    float cy = 576 - row * 226;

                    var cell = MakeSolidBox(box.transform, cx, cy, 204, 214,
                        mon.IsBossSpecies ? new Color(0.32f, 0.12f, 0.18f, 0.96f) : new Color(0.12f, 0.15f, 0.30f, 0.95f));
                    var av = NewUIObject("MonAv", cell.transform);
                    SetRect(av, 52, 110, 100, 94);
                    var avi = av.AddComponent<Image>();
                    avi.sprite = SpriteFactory.GetBySpec(mon.SpeciesId, 1);
                    avi.preserveAspect = true;

                    string bBadge = mon.IsBossSpecies ? "☠首领 " : "👾魔物 ";
                    MakeText(bBadge + mon.GetName(1), cell.transform, 8, 84, 188, 24, 16, mon.IsBossSpecies ? UIStyle.Danger : UIStyle.Gold, TextAnchor.MiddleCenter, true);
                    MakeText($"{mon.ClanName} · {ElementRules.Name(mon.Element)}", cell.transform, 8, 62, 188, 20, 13, ElemTextColor(mon.Element), TextAnchor.MiddleCenter, true);
                    var sk = mon.Skills[0];
                    MakeText($"特技《{sk.Name}》：{sk.Desc}", cell.transform, 8, 6, 188, 54, 12, UIStyle.TextSub, TextAnchor.UpperLeft);
                }
            }

            MakeButton("关  闭", box.transform, 198, 16, 280, 54, () => Destroy(modal), gold: true);
        }

        // ============ 4. 战前 6×4 战术地形棋盘排阵与临场切招页（TacticalPrep） ============

        void BuildTacticalPrep()
        {
            currentScreen = NewUIObject("TacticalPrep", canvas.transform);
            var gc = GameController.I;
            var exp = gc.Profile.ActiveExpedition;
            if (exp == null) { gc.EnterHub(); return; }
            var stg = exp.CurrentStage;
            var enc = GameDB.GetEncounter(stg.Encounter);

            // 顶部关卡与战利品袋信息
            float topY = RH - 66;
            MakePanel(currentScreen.transform, 12, topY, 696, 58, true);
            MakeText(stg.StageTitle, currentScreen.transform, 24, topY + 26, 460, 26, 19, UIStyle.Gold, TextAnchor.MiddleLeft, true);
            MakeText($"暂存战利品：✦{exp.LootStardust}  ◈{exp.LootEvoCores}  ●{exp.LootGold}  新抓宠:{exp.CapturedSpirits.Count}只",
                currentScreen.transform, 24, topY + 4, 520, 22, 13, UIStyle.HpGreen, TextAnchor.MiddleLeft);
            MakeText($"胶囊:{gc.Profile.Capsules}", currentScreen.transform, 580, topY + 14, 116, 30, 16, UIStyle.Gold, TextAnchor.MiddleRight, true);

            // 本场必触发随机奇遇醒目横幅！
            float encY = topY - 84;
            MakeSolidBox(currentScreen.transform, 12, encY, 696, 78, new Color(0.24f, 0.15f, 0.42f, 0.96f));
            MakeText($"{enc.Title}   [{enc.RewardHint}]", currentScreen.transform, 24, encY + 46, 672, 26, 18, new Color(1f, 0.88f, 0.35f), TextAnchor.MiddleLeft, true);
            MakeText(enc.RuleDesc, currentScreen.transform, 24, encY + 6, 672, 38, 14, UIStyle.TextMain, TextAnchor.MiddleLeft);

            // ---- 6×4 战术地形棋盘（铺设实景战场底图，左 0..2 我方摆棋区 | 右 3..5 反派魔物与乱入精灵明牌预告区） ----
            float boardH = 384f;
            float boardY = encY - 12 - boardH;
            var boardPanel = MakePanel(currentScreen.transform, 12, boardY, 696, boardH, false);

            var mapPreviewGo = NewUIObject("PrepMapBg", boardPanel.transform);
            SetRect(mapPreviewGo, 6, 6, 684, boardH - 36);
            var mapPreviewImg = mapPreviewGo.AddComponent<Image>();
            mapPreviewImg.sprite = UIStyle.BattleMap(stg.MapKey);
            mapPreviewImg.color = new Color(0.75f, 0.80f, 0.92f, 0.42f);
            mapPreviewImg.raycastTarget = false;

            MakeText($"◀ 我方布阵区 (点精灵再点格子换位)     |     敌阵：{stg.FactionName} ▶",
                currentScreen.transform, 20, boardY + boardH - 28, 680, 24, 13, UIStyle.TextSub, TextAnchor.MiddleCenter, true);

            float cellW = 108f, cellH = 82f;
            for (int gx = 0; gx < 6; gx++)
            {
                for (int gy = 0; gy < 4; gy++)
                {
                    int cxIdx = gx, cyIdx = gy;
                    float px = 22f + gx * (cellW + 4f) + (gx >= 3 ? 10f : 0f);
                    float py = boardY + 10f + gy * (cellH + 5f);
                    TerrainType tile = stg.Grid[gx, gy];
                    bool isLeft = gx < 3;

                    Color baseCol = isLeft ? new Color(0.09f, 0.19f, 0.42f, 0.78f) : new Color(0.28f, 0.10f, 0.16f, 0.76f);
                    if (tile != TerrainType.Normal)
                        baseCol = Color.Lerp(baseCol, BattleView.TerrainVisualColor(tile), 0.32f);

                    SavedSpirit mySp = isLeft ? exp.Squad.Find(s => s.Deployed && s.GridX == gx && s.GridY == gy) : null;
                    EnemySpawn foeSp = !isLeft ? stg.Enemies.Find(e => e.GridX == gx && e.GridY == gy) : null;

                    if (mySp != null && mySp == gc.SelectedPrepSpirit)
                        baseCol = new Color(0.32f, 0.46f, 0.16f, 0.92f);

                    var cellImg = MakeSolidBox(currentScreen.transform, px, py, cellW, cellH, baseCol);
                    var runeFrame = NewUIObject("RuneFrame", cellImg.transform);
                    Stretch(runeFrame);
                    var rfImg = runeFrame.AddComponent<Image>();
                    rfImg.sprite = UIStyle.CellRuneBorder();
                    rfImg.type = Image.Type.Sliced;
                    rfImg.color = tile != TerrainType.Normal
                        ? BattleView.TerrainVisualColor(tile)
                        : (isLeft ? new Color(0.45f, 0.76f, 1f, 0.45f) : new Color(1f, 0.48f, 0.54f, 0.42f));
                    rfImg.raycastTarget = false;

                    // 选中格金色脉动高亮 / 空位蓝色「可站位」呼吸提示
                    if (mySp != null && mySp == gc.SelectedPrepSpirit)
                    {
                        var selGlow = NewUIObject("SelGlow", runeFrame.transform);
                        Stretch(selGlow);
                        var sg = selGlow.AddComponent<Image>();
                        sg.sprite = UIStyle.Glow();
                        sg.color = new Color(1f, 0.88f, 0.35f, 0.50f);
                        sg.raycastTarget = false;
                        selGlow.AddComponent<PulseScale>().Amp = 0.07f;
                    }
                    else if (isLeft && mySp == null && gc.SelectedPrepSpirit != null)
                    {
                        var hint = NewUIObject("PlaceHint", runeFrame.transform);
                        Stretch(hint);
                        var hi = hint.AddComponent<Image>();
                        hi.sprite = UIStyle.Glow();
                        hi.color = new Color(0.42f, 0.80f, 1f, 0.26f);
                        hi.raycastTarget = false;
                        hint.AddComponent<PulseScale>().Amp = 0.05f;
                    }

                    if (isLeft)
                    {
                        var btn = cellImg.gameObject.AddComponent<Button>();
                        btn.targetGraphic = cellImg;
                        btn.onClick.AddListener(() => gc.ClickPlayerGridCell(cxIdx, cyIdx));
                    }

                    if (tile != TerrainType.Normal)
                        MakeText(TerrainRules.Name(tile), cellImg.transform, 4, cellH - 19, cellW - 8, 17, 12, BattleView.TerrainVisualColor(tile), TextAnchor.MiddleLeft, true);

                    if (mySp != null)
                    {
                        DrawCellUnit(cellImg.transform, mySp, cellW, cellH, flip: false, tag: mySp.ActiveSkill.Name, tagCol: UIStyle.Gold);
                    }
                    else if (foeSp != null)
                    {
                        string fTag = foeSp.IsCapturable
                            ? (foeSp.IsRedemption ? "★旧宠救赎!" : "🐾野生可抓!")
                            : (foeSp.IsBoss ? "☠星域首领" : $"👾魔物Lv.{foeSp.Spirit.Level}");
                        Color fCol = foeSp.IsCapturable ? UIStyle.HpGreen : (foeSp.IsBoss ? UIStyle.Danger : new Color(1f, 0.72f, 0.58f));
                        DrawCellUnit(cellImg.transform, foeSp.Spirit, cellW, cellH, flip: true, tag: fTag, tagCol: fCol);
                    }
                }
            }

            // 羁绊与地形提示行
            string synStr = BoonDB.DescribeTeamSynergy(exp.GetDeployed(), out _, out _, out _);
            MakeText(synStr, currentScreen.transform, 18, boardY - 26, 684, 24, 15, UIStyle.Gold, TextAnchor.MiddleCenter, true);

            // ---- 随队小队切换 & 临场 3选1 切招面板 ----
            float prepPanelY = 108f;
            float prepPanelH = Mathf.Max(180f, boardY - 30f - prepPanelY);
            var prepBox = MakePanel(currentScreen.transform, 12, prepPanelY, 696, prepPanelH, true);

            // 小队成员横条（可点击切换选中，或点击上/下阵把残血主力换下休息！）
            float sqY = prepPanelH - 64f;
            for (int i = 0; i < exp.Squad.Count; i++)
            {
                var m = exp.Squad[i];
                bool sel = m == gc.SelectedPrepSpirit;
                float mx = 12 + i * 136;
                var mb = MakeSolidBox(prepBox.transform, mx, sqY, 130, 56,
                    sel ? new Color(0.28f, 0.42f, 0.74f, 0.98f) : new Color(0.10f, 0.14f, 0.30f, 0.94f));
                var mBtn = mb.gameObject.AddComponent<Button>();
                mBtn.targetGraphic = mb;
                mBtn.onClick.AddListener(() => gc.SelectPrepSquadMember(m));

                MakeText($"{m.DisplayName}", mb.transform, 6, 30, 118, 22, 14, sel ? UIStyle.Gold : UIStyle.TextMain, TextAnchor.MiddleLeft, true);
                MakeText($"HP {(m.HpPct * 100):F0}%", mb.transform, 6, 6, 62, 20, 13, m.HpPct < 0.4f ? UIStyle.Danger : UIStyle.HpGreen, TextAnchor.MiddleLeft, true);
                MakeButton(m.Deployed ? "场上" : "替补", mb.transform, 70, 6, 54, 22, () => gc.TogglePrepDeploy(m), gold: m.Deployed, fontSize: 11);
            }

            // 选中精灵临场 3 选 1 技能快切
            var pCur = gc.SelectedPrepSpirit ?? (exp.Squad.Count > 0 ? exp.Squad[0] : null);
            if (pCur != null)
            {
                TerrainType curTile = pCur.Deployed ? stg.Grid[Mathf.Clamp(pCur.GridX, 0, 2), Mathf.Clamp(pCur.GridY, 0, 3)] : TerrainType.Normal;
                MakeText($"当前调整：【{pCur.DisplayName}】({(pCur.Deployed ? TerrainRules.Tip(curTile) : "替补席休整中")}) —— 点击下方临场切换携带技能：",
                    prepBox.transform, 14, sqY - 26, 668, 22, 13, new Color(0.68f, 0.92f, 1f), TextAnchor.MiddleLeft);

                float skH = Mathf.Max(68f, sqY - 36f);
                for (int i = 0; i < pCur.Species.Skills.Length && i < 3; i++)
                {
                    int idx = i;
                    var sk = pCur.Species.Skills[i];
                    bool unlocked = pCur.EvoStage >= sk.UnlockStage;
                    bool active = unlocked && pCur.ActiveSkill == sk;
                    var sb = MakeSolidBox(prepBox.transform, 12 + i * 226, 8, 218, skH,
                        active ? new Color(0.35f, 0.28f, 0.08f, 0.96f) :
                        unlocked ? new Color(0.12f, 0.18f, 0.38f, 0.94f) : new Color(0.07f, 0.08f, 0.16f, 0.82f));
                    if (unlocked)
                    {
                        var b = sb.gameObject.AddComponent<Button>();
                        b.targetGraphic = sb;
                        b.onClick.AddListener(() => gc.DoSelectSkill(pCur, idx));
                    }
                    MakeText($"{(active ? "★携带：" : "")}{sk.Name} [{sk.StyleTag}]", sb.transform, 8, skH - 26, 202, 22, 15,
                        active ? UIStyle.Gold : (unlocked ? UIStyle.TextMain : UIStyle.TextSub), TextAnchor.MiddleLeft, true);
                    MakeText(unlocked ? sk.Desc : $"需进化至 {sk.UnlockStage} 阶解锁", sb.transform, 8, 4, 202, skH - 30, 12, UIStyle.TextSub, TextAnchor.UpperLeft);
                }
            }

            // 底部撤离 / 开战按钮
            MakeButton("安全撤离回港\n(带回已得战利品)", currentScreen.transform, 16, 14, 230, 82, () => gc.ExtractNowFromExpedition(), fontSize: 16);
            MakeButton("开 始 战 斗 ！", currentScreen.transform, 262, 14, 442, 82, () => gc.StartStageBattle(), gold: true, fontSize: 26);
        }

        void DrawCellUnit(Transform cell, SavedSpirit sp, float w, float h, bool flip, string tag, Color tagCol)
        {
            var av = NewUIObject("UnitImg", cell);
            SetRect(av, w / 2f - 31f, 16f, 62f, 58f);
            if (flip) av.transform.localScale = new Vector3(-1, 1, 1);
            var img = av.AddComponent<Image>();
            img.sprite = SpriteFactory.Get(sp);
            img.preserveAspect = true;
            img.raycastTarget = false;

            // 迷你血条
            MakeSolidBox(cell, 14, 13, w - 28, 4, new Color(0, 0, 0, 0.7f));
            MakeSolidBox(cell, 14, 13, (w - 28) * Mathf.Clamp01(sp.HpPct), 4, sp.HpPct < 0.4f ? UIStyle.Danger : UIStyle.HpGreen);

            MakeText(sp.DisplayName, cell, 2, h - 18, w - 4, 16, 11, UIStyle.TextMain, TextAnchor.MiddleRight, true);
            MakeText(tag, cell, 2, 0, w - 4, 14, 10, tagCol, TextAnchor.MiddleCenter, true);
        }

        // ============ 5. 全屏沉浸式实时战斗界面（顶部关卡奇遇横幅 + 敌方魔物威胁栏 + 4:3实景手绘战场 + 我方小队实时血怒监控 + 胶囊/撤退） ============

        void BuildBattle()
        {
            currentScreen = NewUIObject("Battle", canvas.transform);
            var gc = GameController.I;
            var sim = gc.ActiveSim;
            var stg = sim?.Stage;
            var enc = stg != null ? GameDB.GetEncounter(stg.Encounter) : null;
            liveHudCards.Clear();

            // 1. 顶部关卡与奇遇播报双层横幅（消除顶部空白，清晰展示战场主题与奇遇效果）
            float topH = 98f;
            float topY = RH - topH - 8f;
            MakePanel(currentScreen.transform, 10, topY, 700, topH, true);

            string stgTitle = stg != null ? stg.StageTitle : "星域遭遇战";
            MakeText(stgTitle, currentScreen.transform, 24, topY + 54, 524, 34, 18, UIStyle.Gold, TextAnchor.MiddleLeft, true);

            Text speedText = null;
            var spdBtn = MakeButton("1x 倍速", currentScreen.transform, 558, topY + 48, 140, 42, () =>
            {
                BattleView.Active?.ToggleSpeed();
                float spd = BattleView.Active?.Speed ?? 1f;
                if (speedText != null) speedText.text = spd >= 2.9f ? "3x 倍速" : (spd >= 1.9f ? "2x 倍速" : "1x 倍速");
            }, fontSize: 17);
            speedText = spdBtn.GetComponentInChildren<Text>();

            MakeSolidBox(currentScreen.transform, 20, topY + 8, 680, 34, new Color(0.06f, 0.10f, 0.24f, 0.90f));
            string initToast = !string.IsNullOrEmpty(gc.LiveBattleToast)
                ? gc.LiveBattleToast
                : (enc != null ? $"{enc.Title} — {enc.RuleDesc}" : "战斗进行中！");
            liveToastText = MakeText(initToast, currentScreen.transform, 28, topY + 10, 664, 30, 14, new Color(0.75f, 0.95f, 1f), TextAnchor.MiddleLeft, true);

            // 2. 底部实时交互决策栏：投掷捕捉胶囊 & 紧急撤退保命
            float botY = 10f;
            float botH = 88f;
            MakePanel(currentScreen.transform, 10, botY, 700, botH, true);
            var capBtn = MakeButton("投掷捕捉胶囊", currentScreen.transform, 22, botY + 10, 434, 68, () =>
            {
                bool ok = gc.TryThrowCapsuleInBattle(out Vector3 targetPos);
                if (targetPos != Vector3.zero)
                    BattleView.Active?.PlayCapsuleThrowEffect(targetPos, ok);
            }, gold: true, fontSize: 19);
            liveCapsuleBtnImg = capBtn.GetComponent<Image>();
            liveCapsuleBtnText = capBtn.GetComponentInChildren<Text>();

            MakeButton("紧急撤退保命\n(防团灭遗失!)", currentScreen.transform, 468, botY + 10, 230, 68, () => gc.EmergencyRetreatFromBattle(), danger: true, fontSize: 15);

            // 3. 动态分配中部黄金空间：敌方魔物威胁栏 + 4:3 高清实景战场 + 我方出战精灵实时血怒战术栏（彻底告别上下大片留白！）
            float midBottom = botY + botH + 8f;
            float midTop = topY - 8f;
            float availH = Mathf.Max(640f, midTop - midBottom);

            float areaW = 696f;
            float areaH = areaW * (810f / 1080f); // 522px 4:3 黄金比例实景视口（比旧版 406px 视野大 30%！）
            float enemyBarH = Mathf.Clamp((availH - areaH - 18f) * 0.34f, 76f, 118f);
            float allyBarH = Mathf.Max(112f, availH - areaH - enemyBarH - 18f);

            float enemyY = midTop - enemyBarH;
            float areaY = enemyY - 9f - areaH;
            float allyY = midBottom;
            allyBarH = Mathf.Max(108f, areaY - 9f - allyY);

            // ---- 3A. 敌方反派军团 & 奇遇野生精灵威胁监控栏 ----
            var foePanel = MakePanel(currentScreen.transform, 10, enemyY, 700, enemyBarH, false);
            MakeText($"☠ 敌方阵线 · {(stg != null ? stg.FactionName : "荒星魔物")}（魔物不可捕捉，带🐾奇遇野生精灵可丢胶囊收服）",
                foePanel.transform, 14, enemyBarH - 24, 672, 20, 12, new Color(1f, 0.72f, 0.68f), TextAnchor.MiddleLeft, true);

            if (sim != null)
            {
                var foes = sim.AllSpawned.FindAll(u => u.Team == 1 && !u.IsClone);
                int fCnt = Mathf.Min(5, foes.Count);
                if (fCnt > 0)
                {
                    float gap = 6f;
                    float cw = (676f - gap * (fCnt - 1)) / fCnt;
                    float ch = enemyBarH - 30f;
                    for (int i = 0; i < fCnt; i++)
                    {
                        var fu = foes[i];
                        float cx = 12f + i * (cw + gap);
                        Color cardCol = fu.IsCapturable
                            ? new Color(0.10f, 0.30f, 0.22f, 0.96f)
                            : (fu.IsBoss ? new Color(0.36f, 0.11f, 0.16f, 0.96f) : new Color(0.16f, 0.12f, 0.24f, 0.94f));
                        var card = MakeSolidBox(foePanel.transform, cx, 4f, cw, ch, cardCol);

                        float iconSz = Mathf.Min(ch - 8f, 46f);
                        var av = NewUIObject("FoeIcon", card.transform);
                        SetRect(av, 4f, (ch - iconSz) * 0.5f, iconSz, iconSz);
                        av.transform.localScale = new Vector3(-1, 1, 1);
                        var avi = av.AddComponent<Image>();
                        avi.sprite = SpriteFactory.Get(fu.Source);
                        avi.preserveAspect = true;

                        float tx = iconSz + 8f;
                        float tw = Mathf.Max(40f, cw - tx - 6f);
                        string badge = fu.IsCapturable ? "🐾野生" : (fu.IsBoss ? "☠首领" : "👾");
                        Color nameCol = fu.IsCapturable ? UIStyle.HpGreen : (fu.IsBoss ? UIStyle.Gold : UIStyle.TextMain);
                        MakeText($"{badge}{fu.Source.DisplayName}", card.transform, tx, ch - 22f, tw, 18f, 12, nameCol, TextAnchor.MiddleLeft, true);

                        var subTxt = MakeText($"Lv.{fu.Source.Level}", card.transform, tx, ch - 38f, tw, 15f, 11, UIStyle.TextSub, TextAnchor.MiddleLeft);

                        MakeSolidBox(card.transform, tx, 6f, tw, 7f, new Color(0.03f, 0.04f, 0.10f, 0.95f));
                        var hpFill = MakeSolidBox(card.transform, tx, 6f, tw, 7f, fu.IsCapturable ? UIStyle.HpGreen : UIStyle.EnemyRed);

                        liveHudCards.Add(new LiveUnitHudRefs
                        {
                            UnitId = fu.UnitId, Source = fu.Source,
                            HpFill = hpFill.GetComponent<RectTransform>(), HpFillImg = hpFill,
                            SubText = subTxt, CardBg = card, BarMaxW = tw,
                            IsEnemy = true, IsCapturable = fu.IsCapturable, IsBoss = fu.IsBoss
                        });
                    }
                }
            }

            // ---- 3B. 中央 4:3 实景手绘战术自走棋视口（带奇幻雕花金属外框） ----
            var frame = MakePanel(currentScreen.transform, 6, areaY - 5, 708, areaH + 10, true);
            frame.color = new Color(1f, 0.94f, 0.78f, 0.96f);

            var area = NewUIObject("BattleArea", currentScreen.transform);
            SetRect(area, 12, areaY, areaW, areaH);
            var raw = area.AddComponent<RawImage>();
            raw.color = Color.white;

            var view = area.AddComponent<BattleView>();
            view.Init();
            raw.texture = view.Texture;

            // ---- 3C. 我方出战精灵小队实时战术状态栏（实时血量、护盾、0~100 必杀怒气槽、携带技能） ----
            var allyPanel = MakePanel(currentScreen.transform, 10, allyY, 700, allyBarH, false);
            MakeText("✦ 我方远征战队 · 实时生命与必杀怒气监控（满100怒自动释放携带专属技）",
                allyPanel.transform, 14, allyBarH - 24, 672, 20, 12, UIStyle.Gold, TextAnchor.MiddleLeft, true);

            if (sim != null)
            {
                var allies = sim.AllSpawned.FindAll(u => u.Team == 0 && !u.IsClone);
                int aCnt = Mathf.Clamp(allies.Count, 1, 4);
                float gap = 8f;
                float cw = (676f - gap * (aCnt - 1)) / aCnt;
                float ch = allyBarH - 30f;

                for (int i = 0; i < allies.Count && i < 4; i++)
                {
                    var au = allies[i];
                    float cx = 12f + i * (cw + gap);
                    var card = MakeSolidBox(allyPanel.transform, cx, 4f, cw, ch, new Color(0.11f, 0.18f, 0.38f, 0.96f));

                    float iconSz = Mathf.Clamp(ch - 26f, 44f, 68f);
                    var av = NewUIObject("AllyIcon", card.transform);
                    SetRect(av, 6f, ch - iconSz - 4f, iconSz, iconSz);
                    var avi = av.AddComponent<Image>();
                    avi.sprite = SpriteFactory.Get(au.Source);
                    avi.preserveAspect = true;

                    float tx = iconSz + 10f;
                    float tw = Mathf.Max(52f, cw - tx - 8f);
                    MakeText($"{au.Source.DisplayName} Lv.{au.Source.Level}", card.transform, tx, ch - 23f, tw, 19f, 12,
                        au.Source.IsShiny ? UIStyle.Gold : UIStyle.TextMain, TextAnchor.MiddleLeft, true);
                    var skTxt = MakeText($"技《{au.Source.ActiveSkill.Name}》", card.transform, tx, ch - 42f, tw, 17f, 11,
                        ElemTextColor(au.Source.Species.Element), TextAnchor.MiddleLeft, true);

                    float barW = cw - 16f;
                    // 实时血条 + 数值
                    var hpTxt = MakeText($"HP {au.Hp:F0}/{au.MaxHp:F0}", card.transform, 8f, 25f, barW, 15f, 11, UIStyle.HpGreen, TextAnchor.MiddleLeft, true);
                    MakeSolidBox(card.transform, 8f, 16f, barW, 8f, new Color(0.03f, 0.05f, 0.12f, 0.96f));
                    var hpFill = MakeSolidBox(card.transform, 8f, 16f, barW, 8f, UIStyle.HpGreen);

                    // 实时怒气条
                    MakeSolidBox(card.transform, 8f, 5f, barW, 7f, new Color(0.03f, 0.05f, 0.12f, 0.96f));
                    var rageFill = MakeSolidBox(card.transform, 8f, 5f, 1f, 7f, new Color(1f, 0.76f, 0.20f, 1f));

                    liveHudCards.Add(new LiveUnitHudRefs
                    {
                        UnitId = au.UnitId, Source = au.Source,
                        HpFill = hpFill.GetComponent<RectTransform>(), HpFillImg = hpFill,
                        HpText = hpTxt, RageFill = rageFill.GetComponent<RectTransform>(),
                        SubText = skTxt, CardBg = card, BarMaxW = barW,
                        IsEnemy = false
                    });
                }
            }

            UpdateLiveBattleHUD();
        }

        void UpdateLiveBattleHUD()
        {
            var gc = GameController.I;
            var sim = gc.ActiveSim;
            if (liveToastText != null && !string.IsNullOrEmpty(gc.LiveBattleToast))
                liveToastText.text = gc.LiveBattleToast;

            // 实时同步敌我双方所有出战精灵/反派魔物的血条、怒气槽与存活/收服状态！
            if (sim != null && liveHudCards.Count > 0)
            {
                foreach (var hud in liveHudCards)
                {
                    BattleUnit u = null;
                    for (int i = 0; i < sim.AllSpawned.Count; i++)
                        if (sim.AllSpawned[i].UnitId == hud.UnitId) { u = sim.AllSpawned[i]; break; }
                    if (u == null) continue;

                    float hpPct = u.Dead ? 0f : Mathf.Clamp01(u.Hp / Mathf.Max(1f, u.MaxHp));
                    if (hud.HpFill != null)
                        hud.HpFill.sizeDelta = new Vector2(Mathf.Max(0f, hud.BarMaxW * hpPct), hud.HpFill.sizeDelta.y);

                    if (hud.IsEnemy)
                    {
                        if (hud.SubText != null)
                        {
                            if (u.IsCaptured)
                            {
                                hud.SubText.text = "✓已胶囊收服!";
                                hud.SubText.color = UIStyle.Gold;
                            }
                            else if (u.Dead)
                            {
                                hud.SubText.text = "✕已击溃";
                                hud.SubText.color = UIStyle.TextSub;
                            }
                            else if (u.CaptureDazed)
                            {
                                hud.SubText.text = "★濒死快抓(96%)!";
                                hud.SubText.color = UIStyle.Gold;
                            }
                            else
                            {
                                hud.SubText.text = $"HP {(hpPct * 100f):F0}%";
                                hud.SubText.color = hud.IsCapturable ? UIStyle.HpGreen : UIStyle.TextSub;
                            }
                        }
                        if (hud.CardBg != null && u.Dead)
                            hud.CardBg.color = new Color(0.07f, 0.08f, 0.14f, 0.72f);
                    }
                    else
                    {
                        float ragePct = u.Dead ? 0f : Mathf.Clamp01(u.Rage / 100f);
                        if (hud.RageFill != null)
                            hud.RageFill.sizeDelta = new Vector2(Mathf.Max(0f, hud.BarMaxW * ragePct), hud.RageFill.sizeDelta.y);
                        if (hud.HpFillImg != null)
                            hud.HpFillImg.color = hpPct < 0.35f ? UIStyle.Danger : UIStyle.HpGreen;
                        if (hud.HpText != null)
                        {
                            string shStr = u.Shield > 5f ? $" +盾{u.Shield:F0}" : "";
                            hud.HpText.text = u.Dead
                                ? "✕ 已重伤退场"
                                : $"HP {u.Hp:F0}/{u.MaxHp:F0}{shStr}  |  怒 {u.Rage:F0}%";
                            hud.HpText.color = u.Dead ? UIStyle.Danger : (hpPct < 0.35f ? new Color(1f, 0.65f, 0.40f) : UIStyle.HpGreen);
                        }
                        if (hud.CardBg != null && u.Dead)
                            hud.CardBg.color = new Color(0.14f, 0.08f, 0.12f, 0.75f);
                    }
                }
            }

            if (liveCapsuleBtnText != null && sim != null)
            {
                var target = sim.FindCapturableTarget(out float chance);
                int caps = gc.Profile.Capsules;
                if (target != null)
                {
                    int pct = Mathf.RoundToInt(chance * 100f);
                    liveCapsuleBtnText.text = target.CaptureDazed
                        ? $"★ 濒死快抓【{target.Source.DisplayName}】({pct}% · 余{caps})！"
                        : $"◉ 投掷胶囊抓【{target.Source.DisplayName}】(成功率{pct}% · 余{caps})";
                    if (liveCapsuleBtnImg != null) liveCapsuleBtnImg.sprite = UIStyle.GoldButton();
                    liveCapsuleBtnText.color = new Color(0.20f, 0.12f, 0.02f);
                }
                else
                {
                    liveCapsuleBtnText.text = sim.CapturedSpirit != null
                        ? $"✓ 已成功收服【{sim.CapturedSpirit.DisplayName}】！"
                        : $"当前无野生精灵可抓 (反派魔物不可抓 · 胶囊余{caps})";
                    if (liveCapsuleBtnImg != null) liveCapsuleBtnImg.sprite = UIStyle.BlueButton();
                    liveCapsuleBtnText.color = new Color(0.75f, 0.85f, 1f);
                }
            }
        }

        // ============ 6. 单关胜利 & 三选一星魂祝福 & 继续/撤离抉择 ============

        void BuildStageVictory()
        {
            currentScreen = NewUIObject("StageVictory", canvas.transform);
            var gc = GameController.I;
            var exp = gc.Profile.ActiveExpedition;
            float cy = RH * 0.54f;

            MakeText($"第 {exp?.CurrentStageIndex ?? 1} 关 · 战 斗 胜 利 ！", currentScreen.transform, 0, RH - 110, 720, 64, 42, UIStyle.Gold, TextAnchor.MiddleCenter, true);

            if (gc.LastOutcome?.CapturedSpirit != null)
                MakeText($"★ 本场成功收服新精灵：【{gc.LastOutcome.CapturedSpirit.DisplayName}】！安全撤离或通关即可带回星港！",
                    currentScreen.transform, 30, RH - 160, 660, 40, 18, UIStyle.HpGreen, TextAnchor.MiddleCenter, true);

            // 伤害战报
            if (gc.LastOutcome?.Roster != null)
            {
                string rep = "本场战报：";
                foreach (var u in gc.LastOutcome.Roster)
                    if (u.Team == 0 && !u.IsClone && u.Source != null)
                        rep += $"{u.Source.DisplayName}({u.TotalDamage:F0}伤/{u.Kills}杀/余血{(u.Source.HpPct * 100):F0}%)  ";
                MakeText(rep, currentScreen.transform, 24, RH - 204, 672, 36, 15, UIStyle.TextSub, TextAnchor.MiddleCenter);
            }

            MakeText("选择一项【远征星魂祝福】继续深入下一关（或直接见好就收安全撤离）：",
                currentScreen.transform, 30, cy + 165, 660, 36, 18, UIStyle.TextMain, TextAnchor.MiddleCenter, true);

            if (gc.PendingBoons != null)
            {
                for (int i = 0; i < gc.PendingBoons.Count; i++)
                {
                    int idx = i;
                    var b = gc.PendingBoons[i];
                    float x = 32 + i * 224;
                    var card = MakePanel(currentScreen.transform, x, cy - 120, 208, 265, true);
                    var btn = card.gameObject.AddComponent<Button>();
                    btn.targetGraphic = card;
                    btn.onClick.AddListener(() => gc.PickBoonAndAdvance(idx));

                    MakeText("✦", card.transform, 0, 185, 208, 54, 42, UIStyle.Gold, TextAnchor.MiddleCenter, true);
                    MakeText(b.Name, card.transform, 10, 128, 188, 44, 21, UIStyle.Gold, TextAnchor.MiddleCenter, true);
                    MakeText(b.Desc, card.transform, 12, 24, 184, 96, 15, UIStyle.TextMain, TextAnchor.UpperCenter);
                }
            }

            MakePanel(currentScreen.transform, 40, 36, 640, 118, false);
            MakeText($"当前战利品袋：✦星尘 {exp?.LootStardust ?? 0}   ◈晶核 {exp?.LootEvoCores ?? 0}   ●星币 {exp?.LootGold ?? 0}   装备 {exp?.LootEquips.Count ?? 0} 件",
                currentScreen.transform, 50, 112, 620, 32, 16, UIStyle.Gold, TextAnchor.MiddleCenter, true);
            MakeButton("见好就收 · 安全撤离回星港（100%落袋为安）", currentScreen.transform, 110, 48, 500, 56, () => gc.ExtractNowFromExpedition(), fontSize: 18);
        }

        // ============ 7. 远征结算（凯旋归港 / ⚠️战败永久遗失与英灵纹章纪念） ============

        void BuildExpeditionEnd()
        {
            currentScreen = NewUIObject("ExpeditionEnd", canvas.transform);
            var gc = GameController.I;
            bool win = gc.LastEndWasVictory;
            float cy = RH * 0.54f;

            var glow = NewUIObject("Glow", currentScreen.transform);
            SetRect(glow, 180, cy + 90, 360, 220);
            var gi = glow.AddComponent<Image>();
            gi.sprite = UIStyle.Glow();
            gi.color = (win ? UIStyle.Gold : UIStyle.Danger) * new Color(1, 1, 1, 0.48f);

            MakeText(win ? "凯 旋 归 港 ！" : "远 征 陨 落 ……", currentScreen.transform, 0, cy + 190, 720, 84, 54, win ? UIStyle.Gold : UIStyle.Danger, TextAnchor.MiddleCenter, true);

            MakePanel(currentScreen.transform, 50, cy - 120, 620, 280, true);
            MakeText(gc.EndSummaryText, currentScreen.transform, 76, cy - 100, 568, 240, 20, UIStyle.TextMain, TextAnchor.MiddleCenter);

            MakeButton("返回阿卡迪亚星港（已自动存档）", currentScreen.transform, 160, cy - 240, 400, 84, () => gc.EnterHub(), gold: true, fontSize: 22);
        }
    }
}
