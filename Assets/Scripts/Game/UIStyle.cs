using UnityEngine;

namespace XingXian.Game
{
    // ============ UI 设计系统：程序化生成面板/按钮/星空/光晕贴图 ============
    public static class UIStyle
    {
        // 配色：深空主题
        public static readonly Color BgTop = new Color(0.05f, 0.07f, 0.22f);
        public static readonly Color BgBottom = new Color(0.10f, 0.06f, 0.16f);
        public static readonly Color PanelFill = new Color(0.10f, 0.14f, 0.34f, 0.92f);
        public static readonly Color PanelFillLight = new Color(0.16f, 0.22f, 0.48f, 0.95f);
        public static readonly Color PanelBorder = new Color(0.35f, 0.62f, 1f, 0.9f);
        public static readonly Color Gold = new Color(1f, 0.78f, 0.3f);
        public static readonly Color GoldDark = new Color(0.62f, 0.40f, 0.08f);
        public static readonly Color TextMain = new Color(0.95f, 0.97f, 1f);
        public static readonly Color TextSub = new Color(0.62f, 0.72f, 0.95f);
        public static readonly Color Danger = new Color(0.95f, 0.35f, 0.35f);
        public static readonly Color HpGreen = new Color(0.3f, 0.95f, 0.45f);
        public static readonly Color HpRed = new Color(0.95f, 0.3f, 0.3f);
        public static readonly Color EnemyRed = new Color(0.85f, 0.25f, 0.3f);
        public static readonly Color AllyBlue = new Color(0.25f, 0.55f, 0.95f);

        static Sprite panelSprite, panelLightSprite, goldBtnSprite, blueBtnSprite, dangerBtnSprite,
            cardSprite, cardBoardSprite, starfieldSprite, glowSprite, ringSprite, shadowSprite, whiteSprite;

        // ============ 九宫格面板（圆角+边框+渐变） ============

        static Texture2D MakePanelTex(Color fill, Color border, int size = 64, int radius = 18, int borderW = 2)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // 圆角距离
                    float d = RoundedDist(x, y, size, radius);
                    Color c;
                    if (d < -borderW)
                    {
                        // 内部渐变
                        float t = (float)y / size;
                        c = Color.Lerp(Color.Lerp(fill, Color.white, 0.10f), Color.Lerp(fill, Color.black, 0.12f), t);
                        // 顶部高光线
                        if (y > size - 6) c = Color.Lerp(c, Color.white, 0.12f);
                    }
                    else if (d <= 0) c = border;
                    else c = Color.clear;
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
            float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;
            return d;
        }

        public static Sprite Panel(bool light = false)
        {
            if (light)
            {
                if (panelLightSprite == null)
                    panelLightSprite = MakeSliced(MakePanelTex(PanelFillLight, PanelBorder));
                return panelLightSprite;
            }
            if (panelSprite == null)
                panelSprite = MakeSliced(MakePanelTex(PanelFill, PanelBorder));
            return panelSprite;
        }

        public static Sprite Card(bool onBoard = false)
        {
            if (onBoard)
            {
                if (cardBoardSprite == null)
                    cardBoardSprite = MakeSliced(MakePanelTex(new Color(0.10f, 0.30f, 0.22f, 0.95f), new Color(0.35f, 0.95f, 0.55f, 0.9f), radius: 14));
                return cardBoardSprite;
            }
            if (cardSprite == null)
                cardSprite = MakeSliced(MakePanelTex(new Color(0.14f, 0.16f, 0.36f, 0.96f), new Color(0.30f, 0.45f, 0.85f, 0.9f), radius: 14));
            return cardSprite;
        }

        static Sprite MakeSliced(Texture2D tex)
        {
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(20, 20, 20, 20));
        }

        public static Sprite GoldButton()
        {
            if (goldBtnSprite == null)
            {
                var tex = MakePanelTex(new Color(0.42f, 0.30f, 0.08f, 1f), new Color(1f, 0.85f, 0.45f), borderW: 3);
                goldBtnSprite = MakeSliced(tex);
            }
            return goldBtnSprite;
        }

        public static Sprite BlueButton()
        {
            if (blueBtnSprite == null)
            {
                var tex = MakePanelTex(new Color(0.13f, 0.26f, 0.52f, 1f), new Color(0.45f, 0.70f, 1f), borderW: 2);
                blueBtnSprite = MakeSliced(tex);
            }
            return blueBtnSprite;
        }

        public static Sprite DangerButton()
        {
            if (dangerBtnSprite == null)
            {
                var tex = MakePanelTex(new Color(0.45f, 0.16f, 0.14f, 1f), new Color(1f, 0.5f, 0.45f), borderW: 2);
                dangerBtnSprite = MakeSliced(tex);
            }
            return dangerBtnSprite;
        }

        // ============ 星空背景（可平铺） ============

        public static Sprite Starfield(int seed = 7)
        {
            if (starfieldSprite == null)
            {
                int size = 512;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var rng = new System.Random(seed);
                // 垂直渐变底色
                for (int y = 0; y < size; y++)
                {
                    float t = (float)y / size;
                    var baseColor = Color.Lerp(BgTop, BgBottom, t);
                    for (int x = 0; x < size; x++) tex.SetPixel(x, y, baseColor);
                }
                // 星云
                for (int i = 0; i < 6; i++)
                {
                    float cx = rng.Next(size), cy = rng.Next(size), r = 60 + rng.Next(140);
                    var nebula = new Color(0.25f + (float)rng.NextDouble() * 0.3f, 0.20f + (float)rng.NextDouble() * 0.25f, 0.45f + (float)rng.NextDouble() * 0.4f, 0.10f);
                    for (int y = 0; y < size; y++)
                        for (int x = 0; x < size; x++)
                        {
                            float dx = x - cx, dy = y - cy;
                            float d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                            if (d < 1f)
                            {
                                float a = (1f - d) * (1f - d) * 0.12f;
                                var cur = tex.GetPixel(x, y);
                                tex.SetPixel(x, y, Color.Lerp(cur, nebula, a));
                            }
                        }
                }
                // 星星
                for (int i = 0; i < 260; i++)
                {
                    int x = rng.Next(size), y = rng.Next(size);
                    float b = 0.4f + (float)rng.NextDouble() * 0.6f;
                    var c = new Color(b, b, b * (0.85f + (float)rng.NextDouble() * 0.3f), 1);
                    int s = rng.NextDouble() < 0.15 ? 2 : 1;
                    for (int yy = -s; yy <= s; yy++)
                        for (int xx = -s; xx <= s; xx++)
                            if (x + xx >= 0 && x + xx < size && y + yy >= 0 && y + yy < size && Mathf.Abs(xx) + Mathf.Abs(yy) <= s + 1)
                                tex.SetPixel(x + xx, y + yy, c);
                }
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.Apply();
                starfieldSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            }
            return starfieldSprite;
        }

        // ============ 光晕（径向渐变） ============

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
                        float dy = (y - size / 2f) / (size / 2f) * 0.4f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - d);
                        tex.SetPixel(x, y, new Color(0, 0, 0, a * 0.55f));
                    }
                tex.Apply();
                shadowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            }
            return shadowSprite;
        }

        // 1x1 纯白纹理（地图连线 / 任意细条）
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

        // 可调色圆角纯色面板（阵营条/标签底色）
        static Sprite solidSprite;
        public static Sprite Solid()
        {
            if (solidSprite == null)
            {
                int size = 32, radius = 9;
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
                solidSprite = MakeSliced(tex);
            }
            return solidSprite;
        }

        // 程序化星球：径向渐变 + 环形岩层 + 高光（战场背景装饰）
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
                    // 球面明暗：左上受光
                    float light = Mathf.Clamp01((dx + dy) * 1.4f + 0.5f);
                    var col = Color.Lerp(darks, c, 0.35f + 0.65f * light);
                    // 环形岩层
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
