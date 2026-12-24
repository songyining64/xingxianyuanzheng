using System.Collections.Generic;
using UnityEngine;

namespace XingXian.Game
{
    // ============ UI 与美术资源样式系统 v6：融合 Kenney CC0 奇幻雕花九宫格边框 + 实景手绘战场地图 + CC0 刀光法阵粒子库 ============
    public static class UIStyle
    {
        public static readonly Color BgTop = new Color(0.05f, 0.07f, 0.20f);
        public static readonly Color BgBottom = new Color(0.09f, 0.05f, 0.15f);
        public static readonly Color PanelFill = new Color(0.08f, 0.12f, 0.28f, 0.94f);
        public static readonly Color PanelFillLight = new Color(0.13f, 0.19f, 0.42f, 0.96f);
        public static readonly Color PanelBorder = new Color(0.42f, 0.70f, 1.00f, 0.95f);
        public static readonly Color Gold = new Color(1.00f, 0.80f, 0.32f);
        public static readonly Color GoldDark = new Color(0.62f, 0.40f, 0.08f);
        public static readonly Color TextMain = new Color(0.96f, 0.97f, 1.00f);
        public static readonly Color TextSub = new Color(0.64f, 0.75f, 0.96f);
        public static readonly Color Danger = new Color(0.98f, 0.36f, 0.36f);
        public static readonly Color HpGreen = new Color(0.30f, 0.95f, 0.48f);
        public static readonly Color HpRed = new Color(0.95f, 0.30f, 0.32f);
        public static readonly Color EnemyRed = new Color(0.88f, 0.26f, 0.32f);
        public static readonly Color AllyBlue = new Color(0.26f, 0.58f, 0.98f);

        static Sprite panelSprite, panelLightSprite, goldBtnSprite, blueBtnSprite, dangerBtnSprite,
            cardSprite, cardBoardSprite, starfieldSprite, glowSprite, ringSprite, shadowSprite, whiteSprite, solidSprite;
        static Sprite cellBorderSprite, ornateBorderSprite, doubleBorderSprite, dividerSprite;

        static readonly Dictionary<string, Sprite> mapCache = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Sprite> vfxCache = new Dictionary<string, Sprite>();

        // ============ 加载 CC0 实景手绘战场地图（1024×768） ============
        public static Sprite BattleMap(string mapKey)
        {
            if (string.IsNullOrEmpty(mapKey)) mapKey = "map_forest";
            if (mapCache.TryGetValue(mapKey, out var cached) && cached != null) return cached;

            var tex = Resources.Load<Texture2D>("Art/Maps/" + mapKey);
            if (tex == null) tex = Resources.Load<Texture2D>("Art/Maps/map_forest");
            if (tex == null) return Starfield(3);

            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            mapCache[mapKey] = sp;
            return sp;
        }

        // ============ 加载 Kenney CC0 刀光/法阵/雷电/冲击波 VFX 贴图 ============
        public static Sprite Vfx(string vfxName)
        {
            if (string.IsNullOrEmpty(vfxName)) return Glow();
            if (vfxCache.TryGetValue(vfxName, out var cached) && cached != null) return cached;

            var tex = Resources.Load<Texture2D>("Art/VFX/" + vfxName);
            if (tex == null)
                return vfxName.Contains("ring") || vfxName.Contains("shock") ? Ring() : Glow();

            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            vfxCache[vfxName] = sp;
            return sp;
        }

        // ============ Kenney CC0 奇幻战术九宫格雕花框 ============
        static Sprite LoadSlicedUIBorder(string resName, int slice = 24)
        {
            var tex = Resources.Load<Texture2D>("Art/UI/" + resName);
            if (tex == null) return null;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f,
                0, SpriteMeshType.FullRect, new Vector4(slice, slice, slice, slice));
        }

        public static Sprite CellRuneBorder()
        {
            if (cellBorderSprite == null)
                cellBorderSprite = LoadSlicedUIBorder("ui_border_cell", 24) ?? OrnateBorder();
            return cellBorderSprite;
        }

        public static Sprite OrnateBorder()
        {
            if (ornateBorderSprite == null)
                ornateBorderSprite = LoadSlicedUIBorder("ui_border_ornate", 24) ?? Panel(true);
            return ornateBorderSprite;
        }

        public static Sprite DoubleBorder()
        {
            if (doubleBorderSprite == null)
                doubleBorderSprite = LoadSlicedUIBorder("ui_border_double", 24) ?? Panel(true);
            return doubleBorderSprite;
        }

        public static Sprite Divider()
        {
            if (dividerSprite == null)
            {
                var tex = Resources.Load<Texture2D>("Art/UI/ui_divider");
                if (tex != null)
                    dividerSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                else
                    dividerSprite = WhiteTex();
            }
            return dividerSprite;
        }

        // ============ 九宫格面板（融合 Kenney CC0 雕花边角纹理 + 星海玻璃渐变底板） ============
        static Color[] GetKenneyBorderPixels(string resName, out int bw, out int bh)
        {
            var tex = Resources.Load<Texture2D>("Art/UI/" + resName);
            if (tex != null && tex.isReadable)
            {
                bw = tex.width; bh = tex.height;
                return tex.GetPixels();
            }
            bw = 0; bh = 0;
            return null;
        }

        static Texture2D MakePanelTex(Color fill, Color border, int size = 96, int radius = 14, int borderW = 2, string kenneyOverlay = "ui_border_ornate", float overlayAlpha = 0.72f)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] kPix = !string.IsNullOrEmpty(kenneyOverlay) ? GetKenneyBorderPixels(kenneyOverlay, out int kw, out int kh) : null;
            int kSize = kPix != null && kPix.Length == size * size ? size : 0;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = RoundedDist(x, y, size, radius);
                    Color c;
                    if (d < -borderW)
                    {
                        float t = (float)y / size;
                        c = Color.Lerp(Color.Lerp(fill, Color.black, 0.16f), Color.Lerp(fill, Color.white, 0.12f), t);
                        if (y > size - 7) c = Color.Lerp(c, Color.white, 0.14f);
                        // 内层暗金/冰蓝微光细线
                        if (d >= -borderW - 2f)
                            c = Color.Lerp(c, new Color(border.r, border.g, border.b, c.a), 0.25f);
                    }
                    else if (d <= 0.6f)
                    {
                        float edgeA = Mathf.Clamp01(0.8f - d);
                        c = new Color(border.r, border.g, border.b, border.a * edgeA);
                    }
                    else
                    {
                        c = Color.clear;
                    }

                    // 叠加 Kenney CC0 奇幻雕花角纹（仅在面板内部与边缘生效）
                    if (kSize == size && c.a > 0.05f)
                    {
                        Color kp = kPix[y * size + x];
                        if (kp.a > 0.04f)
                        {
                            float ka = kp.a * overlayAlpha;
                            c = Color.Lerp(c, new Color(border.r, border.g, border.b, Mathf.Max(c.a, kp.a)), ka);
                        }
                    }

                    tex.SetPixel(x, y, c);
                }
            }
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            return tex;
        }

        static float RoundedDist(float x, float y, int size, int radius)
        {
            float cx = Mathf.Clamp(x, radius, size - radius);
            float cy = Mathf.Clamp(y, radius, size - radius);
            float dx = x - cx, dy = y - cy;
            return Mathf.Sqrt(dx * dx + dy * dy) - radius;
        }

        static Sprite MakeSliced(Texture2D tex, int slice = 26)
        {
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(slice, slice, slice, slice));
        }

        public static Sprite Panel(bool light = false)
        {
            if (light)
            {
                if (panelLightSprite == null)
                    panelLightSprite = MakeSliced(MakePanelTex(PanelFillLight, new Color(0.55f, 0.80f, 1f, 0.96f), kenneyOverlay: "ui_border_double", overlayAlpha: 0.78f));
                return panelLightSprite;
            }
            if (panelSprite == null)
                panelSprite = MakeSliced(MakePanelTex(PanelFill, PanelBorder, kenneyOverlay: "ui_border_ornate", overlayAlpha: 0.65f));
            return panelSprite;
        }

        public static Sprite Card(bool onBoard = false)
        {
            if (onBoard)
            {
                if (cardBoardSprite == null)
                    cardBoardSprite = MakeSliced(MakePanelTex(new Color(0.10f, 0.30f, 0.22f, 0.95f), new Color(0.35f, 0.95f, 0.55f, 0.92f), radius: 12, kenneyOverlay: "ui_border_cell"));
                return cardBoardSprite;
            }
            if (cardSprite == null)
                cardSprite = MakeSliced(MakePanelTex(new Color(0.13f, 0.16f, 0.36f, 0.96f), new Color(0.35f, 0.52f, 0.92f, 0.92f), radius: 12, kenneyOverlay: "ui_border_cell"));
            return cardSprite;
        }

        public static Sprite GoldButton()
        {
            if (goldBtnSprite == null)
            {
                var tex = MakePanelTex(new Color(0.85f, 0.62f, 0.16f, 1f), new Color(1f, 0.94f, 0.62f, 1f), radius: 12, borderW: 3, kenneyOverlay: "ui_border_cell", overlayAlpha: 0.55f);
                goldBtnSprite = MakeSliced(tex);
            }
            return goldBtnSprite;
        }

        public static Sprite BlueButton()
        {
            if (blueBtnSprite == null)
            {
                var tex = MakePanelTex(new Color(0.14f, 0.27f, 0.54f, 1f), new Color(0.50f, 0.76f, 1f, 1f), radius: 12, borderW: 2, kenneyOverlay: "ui_border_cell", overlayAlpha: 0.50f);
                blueBtnSprite = MakeSliced(tex);
            }
            return blueBtnSprite;
        }

        public static Sprite DangerButton()
        {
            if (dangerBtnSprite == null)
            {
                var tex = MakePanelTex(new Color(0.52f, 0.16f, 0.16f, 1f), new Color(1f, 0.55f, 0.48f, 1f), radius: 12, borderW: 2, kenneyOverlay: "ui_border_cell", overlayAlpha: 0.50f);
                dangerBtnSprite = MakeSliced(tex);
            }
            return dangerBtnSprite;
        }

        // ============ 深邃星云底图（降低噪点星斑亮度，让 UI 面板层次更干净高级） ============
        public static Sprite Starfield(int seed = 7)
        {
            if (starfieldSprite == null)
            {
                int size = 512;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var rng = new System.Random(seed);
                for (int y = 0; y < size; y++)
                {
                    float t = (float)y / size;
                    var baseColor = Color.Lerp(BgBottom, BgTop, t);
                    for (int x = 0; x < size; x++) tex.SetPixel(x, y, baseColor);
                }
                for (int i = 0; i < 7; i++)
                {
                    float cx = rng.Next(size), cy = rng.Next(size), r = 80 + rng.Next(150);
                    var nebula = new Color(0.20f + (float)rng.NextDouble() * 0.25f, 0.18f + (float)rng.NextDouble() * 0.22f, 0.42f + (float)rng.NextDouble() * 0.35f, 0.12f);
                    for (int y = 0; y < size; y++)
                        for (int x = 0; x < size; x++)
                        {
                            float dx = x - cx, dy = y - cy;
                            float d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                            if (d < 1f)
                            {
                                float a = (1f - d) * (1f - d) * 0.14f;
                                var cur = tex.GetPixel(x, y);
                                tex.SetPixel(x, y, Color.Lerp(cur, nebula, a));
                            }
                        }
                }
                for (int i = 0; i < 150; i++)
                {
                    int x = rng.Next(size), y = rng.Next(size);
                    float b = 0.22f + (float)rng.NextDouble() * 0.42f;
                    var c = new Color(b * 0.9f, b * 0.95f, b * 1.1f, 1f);
                    tex.SetPixel(x, y, c);
                    if (rng.NextDouble() < 0.18 && x + 1 < size)
                        tex.SetPixel(x + 1, y, c * 0.7f);
                }
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.Apply();
                starfieldSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            }
            return starfieldSprite;
        }

        public static Sprite Glow()
        {
            if (glowSprite == null)
            {
                int size = 128;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x - size / 2f) / (size / 2f);
                        float dy = (y - size / 2f) / (size / 2f);
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - d);
                        tex.SetPixel(x, y, new Color(1, 1, 1, a * a * 0.85f));
                    }
                tex.Apply();
                glowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            }
            return glowSprite;
        }

        public static Sprite Ring()
        {
            if (ringSprite == null)
            {
                int r = 64;
                var tex = new Texture2D(r * 2, r * 2, TextureFormat.RGBA32, false);
                for (int y = 0; y < r * 2; y++)
                    for (int x = 0; x < r * 2; x++)
                    {
                        float d = Mathf.Sqrt((x - r) * (x - r) + (y - r) * (y - r));
                        float w = Mathf.Clamp01(1f - Mathf.Abs(d - r + 4) / 4f);
                        tex.SetPixel(x, y, new Color(1, 1, 1, w * 0.9f));
                    }
                tex.Apply();
                ringSprite = Sprite.Create(tex, new Rect(0, 0, r * 2, r * 2), new Vector2(0.5f, 0.5f), 100f);
            }
            return ringSprite;
        }

        public static Sprite Shadow()
        {
            if (shadowSprite == null)
            {
                int size = 64;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x - size / 2f) / (size / 2f);
                        float dy = (y - size / 2f) / (size / 2f) * 0.42f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - d);
                        tex.SetPixel(x, y, new Color(0, 0, 0, a * 0.62f));
                    }
                tex.Apply();
                shadowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            }
            return shadowSprite;
        }

        public static Sprite WhiteTex()
        {
            if (whiteSprite == null)
            {
                var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                whiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            }
            return whiteSprite;
        }

        public static Sprite Solid()
        {
            if (solidSprite == null)
            {
                int size = 48, radius = 10;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float d = RoundedDist(x, y, size, radius);
                        float a = Mathf.Clamp01(0.5f - d);
                        tex.SetPixel(x, y, new Color(1, 1, 1, a));
                    }
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.Apply();
                solidSprite = MakeSliced(tex, 14);
            }
            return solidSprite;
        }

        public static Sprite Planet(Color c, int seed)
        {
            int size = 200;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var rng = new System.Random(seed);
            float cx = size / 2f, cy = size / 2f, R = size / 2f - 4;
            var darks = Color.Lerp(c, Color.black, 0.45f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - cx) / R, dy = (y - cy) / R;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > 1f) { tex.SetPixel(x, y, Color.clear); continue; }
                    float light = Mathf.Clamp01((dx + dy) * 1.4f + 0.5f);
                    var col = Color.Lerp(darks, c, 0.35f + 0.65f * light);
                    float band = Mathf.Abs(Mathf.Sin(dy * 12f + rng.Next(6)));
                    col = Color.Lerp(col, Color.Lerp(c, Color.black, 0.3f), band * 0.15f);
                    tex.SetPixel(x, y, col);
                }
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
