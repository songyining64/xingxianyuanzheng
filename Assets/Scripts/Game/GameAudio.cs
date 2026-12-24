using UnityEngine;

namespace XingXian.Game
{
    // ============ 程序化音效 v2：运行时合成，新增暴击与闪电链音色 ============
    public static class GameAudio
    {
        static AudioSource src;
        static bool inited;

        public static AudioClip Click, Buy, Error, Star, Attack, Cast, Crit, Zap, Win, Lose;

        public static void Init()
        {
            if (inited) return;
            inited = true;

            var go = new GameObject("Audio");
            go.AddComponent<AudioListener>();
            src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.volume = 0.7f;

            Click = Tone(680, 0.045f, 0.28f, 0, 820);
            Buy = Tone(523, 0.11f, 0.35f, 0, 1046);
            Error = Tone(196, 0.15f, 0.28f, 1, 150);
            Star = ChordArp(new[] { 523f, 659f, 784f, 1046f, 1318f }, 0.36f, 0.38f); // 升星清脆五音琶音
            Attack = Tone(210, 0.06f, 0.24f, 1, 120);
            Cast = Tone(440, 0.20f, 0.32f, 0, 880);
            Crit = Tone(880, 0.14f, 0.34f, 1, 320);     // 暴击重音冲击
            Zap = Tone(1320, 0.09f, 0.24f, 0, 620);     // 闪电链清脆电弧
            Win = ChordArp(new[] { 523f, 659f, 784f, 1046f }, 0.52f, 0.38f);
            Lose = Tone(330, 0.5f, 0.34f, 0, 165);
        }

        static AudioClip Tone(float f0, float dur, float vol, int wave, float f1 = 0)
        {
            int sr = 44100;
            int n = Mathf.Max(1, (int)(sr * dur));
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float f = f1 > 0 ? Mathf.Lerp(f0, f1, t / dur) : f0;
                float env = 1f - t / dur;
                env *= env;
                float phase = 2f * Mathf.PI * f * t;
                float v = wave == 0 ? Mathf.Sin(phase) : Mathf.Sign(Mathf.Sin(phase)) * 0.65f;
                data[i] = v * env * vol;
            }
            var clip = AudioClip.Create("tone", n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip ChordArp(float[] notes, float dur, float vol)
        {
            int sr = 44100;
            int n = Mathf.Max(1, (int)(sr * dur));
            var data = new float[n];
            int seg = Mathf.Max(1, n / notes.Length);
            for (int i = 0; i < n; i++)
            {
                int idx = Mathf.Min(notes.Length - 1, i / seg);
                float localT = (i % seg) / (float)seg;
                float t = i / (float)sr;
                float env = (1f - localT * 0.55f) * (1f - t / dur * 0.45f);
                float f = notes[idx];
                data[i] = (Mathf.Sin(2f * Mathf.PI * f * t) * 0.75f + Mathf.Sin(4f * Mathf.PI * f * t) * 0.25f) * env * vol;
            }
            var clip = AudioClip.Create("arp", n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static void Play(AudioClip c)
        {
            if (c != null && src != null) src.PlayOneShot(c);
        }
    }
}
