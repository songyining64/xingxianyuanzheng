using System.Collections.Generic;
using UnityEngine;
using XingXian.Core;

namespace XingXian.Game
{
    // ============ 星灵立绘工厂 v5：支持三阶进化形态立绘 + 稀有异种血脉换肤 + ★异色闪光 + 觉醒气场 ============
    public static class SpriteFactory
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Color[]> RawPixelsCache = new Dictionary<string, Color[]>();
        static readonly Dictionary<string, Vector2Int> RawSizeCache = new Dictionary<string, Vector2Int>();
        static readonly Dictionary<char, Sprite> DigitCache = new Dictionary<char, Sprite>();

        static readonly Dictionary<char, string> GlyphRows = new Dictionary<char, string>
        {
            ['0'] = "01110|10001|10011|10101|11001|10001|01110",
            ['1'] = "00100|01100|00100|00100|00100|00100|01110",
            ['2'] = "01110|10001|00001|00010|00100|01000|11111",
            ['3'] = "11110|00001|00001|01110|00001|00001|11110",
            ['4'] = "00010|00110|01010|10010|11111|00010|00010",
            ['5'] = "11111|10000|11110|00001|00001|10001|01110",
            ['6'] = "00110|01000|10000|11110|10001|10001|01110",
            ['7'] = "11111|00001|00010|00100|01000|01000|01000",
            ['8'] = "01110|10001|10001|01110|10001|10001|01110",
            ['9'] = "01110|10001|10001|01111|00001|00010|01100",
            ['!'] = "00100|01110|01110|00100|00100|00000|00100",
            ['+'] = "00000|00100|00100|11111|00100|00100|00000",
        };

        public static Sprite Digit(char c)
        {
            if (DigitCache.TryGetValue(c, out var s)) return s;
            int w = 7, h = 9;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var buf = new Color[w * h];
            for (int i = 0; i < buf.Length; i++) buf[i] = Color.clear;

            if (GlyphRows.TryGetValue(c, out var spec))
            {
                var rows = spec.Split('|');
                for (int y = 0; y < 7; y++)
                    for (int x = 0; x < 5; x++)
                    {
                        bool on = y < rows.Length && x < rows[y].Length && rows[y][x] == '1';
                        if (!on) continue;
                        int px = x + 1, py = (6 - y) + 1;
                        for (int oy = -1; oy <= 1; oy++)
                            for (int ox = -1; ox <= 1; ox++)
                            {
                                int nx = px + ox, ny = py + oy;
                                if (nx >= 0 && nx < w && ny >= 0 && ny < h)
                                    buf[ny * w + nx] = new Color(0.05f, 0.05f, 0.14f, 0.92f);
                            }
                    }
                for (int y = 0; y < 7; y++)
                    for (int x = 0; x < 5; x++)
                    {
                        bool on = y < rows.Length && x < rows[y].Length && rows[y][x] == '1';
                        if (!on) continue;
                        int px = x + 1, py = (6 - y) + 1;
                        buf[py * w + px] = Color.white;
                    }
            }
            tex.SetPixels(buf);
            tex.filterMode = FilterMode.Point;
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 8f);
            DigitCache[c] = s;
            return s;
        }

        public static Color ElementColor(ElementType e) => e switch
        {
            ElementType.Fire => new Color(1.00f, 0.42f, 0.12f),
            ElementType.Nature => new Color(0.24f, 0.94f, 0.48f),
            ElementType.Ice => new Color(0.34f, 0.84f, 1.00f),
            ElementType.Thunder => new Color(0.38f, 0.88f, 1.00f),
            ElementType.Light => new Color(1.00f, 0.92f, 0.55f),
            ElementType.Shadow => new Color(0.74f, 0.36f, 1.00f),
            _ => new Color(0.72f, 0.78f, 0.92f),
        };

        static string BaseBodyKey(BodyType b) => b switch
        {
            BodyType.Feather => "body_feather",
            BodyType.Boulder => "body_boulder",
            BodyType.Claw => "body_claw",
            BodyType.Aurora => "body_aurora",
            BodyType.Phantom => "body_phantom",
            BodyType.Behemoth => "body_behemoth",
            _ => "body_claw",
        };

        // 优先加载专属进化阶立绘（如 body_claw_s1 修烁 / body_claw_s2 炽爪狼卫 / body_claw 休罗炎狼）
        static string ResolveResourcePath(BodyType b, int evoStage, out bool usedFallbackStageArt)
        {
            string baseKey = BaseBodyKey(b);
            if (evoStage == 1)
            {
                string s1 = "Art/Spirits/" + baseKey + "_s1";
                if (Resources.Load<Texture2D>(s1) != null) { usedFallbackStageArt = false; return s1; }
            }
            else if (evoStage == 2)
            {
                string s2 = "Art/Spirits/" + baseKey + "_s2";
                if (Resources.Load<Texture2D>(s2) != null) { usedFallbackStageArt = false; return s2; }
            }
            usedFallbackStageArt = evoStage < 3;
            return "Art/Spirits/" + baseKey;
        }

        static ElementType NativeElement(BodyType b) => b switch
        {
            BodyType.Feather => ElementType.Thunder,
            BodyType.Boulder => ElementType.Ice,
            BodyType.Claw => ElementType.Fire,
            BodyType.Aurora => ElementType.Light,
            BodyType.Phantom => ElementType.Shadow,
            BodyType.Behemoth => ElementType.Nature,
            _ => ElementType.Fire,
        };

        static float NativeHue(BodyType b) => b switch
        {
            BodyType.Feather => 0.55f,
            BodyType.Boulder => 0.55f,
            BodyType.Claw => 0.05f,
            BodyType.Aurora => 0.13f,
            BodyType.Phantom => 0.78f,
            BodyType.Behemoth => 0.47f,
            _ => 0.05f,
        };

        static void TargetHueSat(ElementType e, out float hue, out float satMul, out float valMul)
        {
            switch (e)
            {
                case ElementType.Fire:    hue = 0.04f; satMul = 1.12f; valMul = 1.00f; break;
                case ElementType.Nature:  hue = 0.36f; satMul = 1.05f; valMul = 1.00f; break;
                case ElementType.Ice:     hue = 0.55f; satMul = 1.05f; valMul = 1.02f; break;
                case ElementType.Thunder: hue = 0.53f; satMul = 1.06f; valMul = 1.02f; break;
                case ElementType.Light:   hue = 0.12f; satMul = 0.75f; valMul = 1.05f; break;
                case ElementType.Shadow:  hue = 0.77f; satMul = 1.08f; valMul = 0.95f; break;
                default:                  hue = 0.55f; satMul = 0.50f; valMul = 1.00f; break;
            }
        }

        public static Sprite Get(SavedSpirit s)
        {
            if (s == null) return UIStyle.Glow();
            return GetBySpec(s.SpeciesId, s.EvoStage, s.IsShiny);
        }

        public static Sprite GetBySpec(int speciesId, int evoStage, bool isShiny = false)
        {
            var sp = GameDB.GetSpecies(speciesId);
            string key = $"{speciesId}_{evoStage}_{isShiny}";
            if (Cache.TryGetValue(key, out var cached)) return cached;

            // 反派魔物 / 拥有独立定制原画的单位：直接原尺寸高清加载，不混用玩家精灵母版换色！
            if (!string.IsNullOrEmpty(sp.CustomArtPath))
            {
                if (TryGetRawPixels(sp.CustomArtPath, out var monPix, out int mw, out int mh))
                {
                    var mTex = new Texture2D(mw, mh, TextureFormat.RGBA32, false);
                    mTex.SetPixels(monPix);
                    mTex.filterMode = FilterMode.Bilinear;
                    mTex.wrapMode = TextureWrapMode.Clamp;
                    mTex.Apply();
                    float mPpu = mw * (sp.IsBossSpecies ? 0.90f : 1.0f);
                    var mSprite = Sprite.Create(mTex, new Rect(0, 0, mw, mh), new Vector2(0.5f, 0.46f), mPpu);
                    Cache[key] = mSprite;
                    return mSprite;
                }
            }

            string resPath = ResolveResourcePath(sp.Body, evoStage, out bool fallbackStage);
            if (!TryGetRawPixels(resPath, out var srcPixels, out int w, out int h))
            {
                var fb = UIStyle.Glow();
                Cache[key] = fb;
                return fb;
            }

            int len = w * h;
            var outPixels = new Color[len];
            bool needRecolor = sp.Element != NativeElement(sp.Body) || isShiny || fallbackStage;
            float baseH = NativeHue(sp.Body);
            TargetHueSat(sp.Element, out float targetH, out float satMul, out float valMul);

            // ★异色闪光个体：色相偏移呈现稀有璀璨幻彩！
            if (isShiny)
            {
                targetH = Mathf.Repeat(targetH + 0.14f, 1f);
                satMul *= 1.12f;
                valMul *= 1.06f;
            }
            // 若共用母版表示 1阶/2阶，通过清爽度与明度区分幼年/成长/完全体质感
            else if (fallbackStage && sp.Element == NativeElement(sp.Body))
            {
                targetH = baseH;
                satMul = evoStage == 1 ? 0.86f : 0.96f;
                valMul = evoStage == 1 ? 1.06f : 1.02f;
            }

            for (int i = 0; i < len; i++)
            {
                Color c = srcPixels[i];
                if (c.a <= 0.005f || !needRecolor)
                {
                    outPixels[i] = c;
                    continue;
                }

                Color.RGBToHSV(c, out float ch, out float cs, out float cv);
                float weight = Mathf.Clamp01((cs - 0.17f) / 0.22f) * Mathf.Clamp01((cv - 0.12f) / 0.15f);
                if (weight <= 0.001f)
                {
                    outPixels[i] = c;
                    continue;
                }

                float dh = Mathf.Repeat(ch - baseH + 0.5f, 1f) - 0.5f;
                float nh = Mathf.Repeat(targetH + dh * 0.35f, 1f);
                float ns = Mathf.Clamp01(cs * satMul);
                float nv = Mathf.Clamp01(cv * valMul);
                Color recol = Color.HSVToRGB(nh, ns, nv);
                recol.a = c.a;
                outPixels[i] = Color.Lerp(c, recol, weight);
            }

            // 2阶成长体 / 3阶完全体 / ★闪光：在剪影背后生成华丽觉醒气场辉光！
            if (evoStage >= 2 || isShiny)
            {
                Color auraCol = isShiny ? new Color(1f, 0.90f, 0.32f) : ElementColor(sp.Element);
                if (evoStage >= 3)
                    auraCol = Color.Lerp(auraCol, new Color(1f, 0.88f, 0.32f), 0.52f);
                int rad = evoStage >= 3 ? 16 : 9;
                float inten = evoStage >= 3 ? 0.92f : 0.56f;
                ApplySilhouetteBackAura(outPixels, w, h, auraCol, rad, inten);
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(outPixels);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();

            // 若共用母版展示1阶/2阶，适当提高 PPU 让1阶更小巧灵动、3阶更威猛霸气
            float ppu = w * (fallbackStage ? (evoStage == 1 ? 1.24f : 1.10f) : 1.0f);
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.46f), ppu);
            Cache[key] = sprite;
            return sprite;
        }

        static bool TryGetRawPixels(string resPath, out Color[] pixels, out int w, out int h)
        {
            if (RawPixelsCache.TryGetValue(resPath, out pixels))
            {
                var sz = RawSizeCache[resPath];
                w = sz.x; h = sz.y;
                return true;
            }

            var tex = Resources.Load<Texture2D>(resPath);
            if (tex == null)
            {
                pixels = null; w = 0; h = 0;
                return false;
            }

            w = tex.width;
            h = tex.height;
            if (tex.isReadable)
            {
                pixels = tex.GetPixels();
            }
            else
            {
                var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(tex, rt);
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                copy.Apply();
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                pixels = copy.GetPixels();
                Object.Destroy(copy);
            }

            RawPixelsCache[resPath] = pixels;
            RawSizeCache[resPath] = new Vector2Int(w, h);
            return true;
        }

        static void ApplySilhouetteBackAura(Color[] pix, int w, int h, Color auraCol, int radius, float intensity)
        {
            int len = w * h;
            var aBuf = new float[len];
            var tmp = new float[len];
            for (int i = 0; i < len; i++) aBuf[i] = pix[i].a > 0.2f ? 1f : pix[i].a;

            for (int pass = 0; pass < 2; pass++)
            {
                float inv = 1f / (radius * 2 + 1);
                for (int y = 0; y < h; y++)
                {
                    int row = y * w;
                    float sum = 0f;
                    for (int k = -radius; k <= radius; k++)
                        sum += aBuf[row + Mathf.Clamp(k, 0, w - 1)];
                    for (int x = 0; x < w; x++)
                    {
                        tmp[row + x] = sum * inv;
                        int xOut = Mathf.Clamp(x - radius, 0, w - 1);
                        int xIn = Mathf.Clamp(x + radius + 1, 0, w - 1);
                        sum += aBuf[row + xIn] - aBuf[row + xOut];
                    }
                }
                for (int x = 0; x < w; x++)
                {
                    float sum = 0f;
                    for (int k = -radius; k <= radius; k++)
                        sum += tmp[Mathf.Clamp(k, 0, h - 1) * w + x];
                    for (int y = 0; y < h; y++)
                    {
                        aBuf[y * w + x] = sum * inv;
                        int yOut = Mathf.Clamp(y - radius, 0, h - 1);
                        int yIn = Mathf.Clamp(y + radius + 1, 0, h - 1);
                        sum += tmp[yIn * w + x] - tmp[yOut * w + x];
                    }
                }
            }

            for (int i = 0; i < len; i++)
            {
                Color fg = pix[i];
                float ga = Mathf.Clamp01(aBuf[i] * 1.45f * intensity);
                if (ga <= 0.004f) continue;
                float outA = fg.a + ga * (1f - fg.a);
                if (outA <= 0.0001f) continue;
                float bgWeight = ga * (1f - fg.a);
                pix[i] = new Color(
                    (fg.r * fg.a + auraCol.r * bgWeight) / outA,
                    (fg.g * fg.a + auraCol.g * bgWeight) / outA,
                    (fg.b * fg.a + auraCol.b * bgWeight) / outA,
                    outA);
            }
        }
    }
}
