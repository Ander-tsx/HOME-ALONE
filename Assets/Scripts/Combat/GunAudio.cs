using UnityEngine;

namespace HomeAlone.Combat
{
    /// <summary>
    /// Procedurally synthesised weapon and gore sounds (no audio assets needed).
    /// The gunshot layers a supersonic crack, a low boom, a noisy body and a long reverberant tail, then soft-clips it hard so it is loud and punchy.
    /// </summary>
    public static class GunAudio
    {
        const int Rate = 44100;
        static AudioClip[] shots;
        static AudioClip click, reload, thud, splat, crunch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { shots = null; click = reload = thud = splat = crunch = null; }

        public static AudioClip Shot(int i)
        {
            if (shots == null)
            {
                shots = new AudioClip[3];
                for (int k = 0; k < shots.Length; k++) shots[k] = BuildShot(100 + k * 17);
            }
            return shots[Mathf.Abs(i) % shots.Length];
        }

        public static AudioClip Click => click != null ? click : click = BuildClick();
        public static AudioClip Reload => reload != null ? reload : reload = BuildReload();
        public static AudioClip Thud => thud != null ? thud : thud = BuildThud();
        public static AudioClip Splat => splat != null ? splat : splat = BuildSplat();
        public static AudioClip Crunch => crunch != null ? crunch : crunch = BuildCrunch();

        static AudioClip Make(string name, float[] data)
        {
            var c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        static float SoftClip(float x) { return (float)System.Math.Tanh(x); }

        static AudioClip BuildShot(int seed)
        {
            var rng = new System.Random(seed);
            int n = (int)(Rate * 1.8f);
            var dry = new float[n];
            float lp = 0f, lp2 = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // crack: bright noise, very short
                float crack = white * Mathf.Exp(-t * 220f) * 1.4f;
                // body: low-passed noise, medium decay
                lp += (white - lp) * 0.25f;
                float body = lp * Mathf.Exp(-t * 22f) * 2.2f;
                // boom: pitch-dropping sine
                float f = Mathf.Lerp(38f, 150f, Mathf.Exp(-t * 28f));
                phase += 2f * Mathf.PI * f / Rate;
                float boom = Mathf.Sin(phase) * Mathf.Exp(-t * 9f) * 2.6f;
                // rumble tail
                lp2 += (white - lp2) * 0.04f;
                float rumble = lp2 * Mathf.Exp(-t * 4.5f) * 1.6f;
                dry[i] = crack + body + boom + rumble;
            }

            // Room reverb: comb echoes with progressive low-pass
            var wet = new float[n];
            int[] delays = { (int)(0.019f * Rate), (int)(0.037f * Rate), (int)(0.061f * Rate), (int)(0.097f * Rate), (int)(0.151f * Rate), (int)(0.233f * Rate) };
            float[] gains = { 0.55f, 0.45f, 0.38f, 0.3f, 0.22f, 0.16f };
            for (int d = 0; d < delays.Length; d++)
            {
                float lpf = 0f;
                for (int i = delays[d]; i < n; i++)
                {
                    lpf += (dry[i - delays[d]] - lpf) * (0.35f / (1 + d * 0.5f));
                    wet[i] += lpf * gains[d];
                }
            }

            var outp = new float[n];
            float peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float fadeOut = Mathf.Clamp01((1.8f - t) / 0.4f);
                float s = SoftClip((dry[i] + wet[i]) * 1.6f) * fadeOut;
                outp[i] = s;
                peak = Mathf.Max(peak, Mathf.Abs(s));
            }
            float norm = peak > 0.001f ? 0.98f / peak : 1f;
            for (int i = 0; i < n; i++) outp[i] *= norm;
            return Make("Gunshot", outp);
        }

        static AudioClip BuildClick()
        {
            int n = (int)(Rate * 0.12f);
            var d = new float[n];
            var rng = new System.Random(7);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float tick = (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-t * 400f);
                float tone = Mathf.Sin(2 * Mathf.PI * 1800f * t) * Mathf.Exp(-t * 300f);
                d[i] = (tick * 0.6f + tone * 0.5f) * 0.8f;
            }
            return Make("DryClick", d);
        }

        static AudioClip BuildReload()
        {
            int n = (int)(Rate * 1.3f);
            var d = new float[n];
            var rng = new System.Random(11);
            float[] hits = { 0.05f, 0.5f, 0.95f };
            float[] freq = { 900f, 500f, 1400f };
            for (int h = 0; h < hits.Length; h++)
            {
                int s0 = (int)(hits[h] * Rate);
                for (int i = 0; i < Rate / 6 && s0 + i < n; i++)
                {
                    float t = i / (float)Rate;
                    float noise = (float)(rng.NextDouble() * 2 - 1);
                    d[s0 + i] += (noise * 0.5f + Mathf.Sin(2 * Mathf.PI * freq[h] * t) * 0.6f) * Mathf.Exp(-t * 55f) * 0.9f;
                }
            }
            return Make("Reload", d);
        }

        static AudioClip BuildThud()
        {
            int n = (int)(Rate * 0.5f);
            var d = new float[n];
            var rng = new System.Random(21);
            float lp = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float w = (float)(rng.NextDouble() * 2 - 1);
                lp += (w - lp) * 0.08f;
                phase += 2 * Mathf.PI * Mathf.Lerp(45f, 90f, Mathf.Exp(-t * 20f)) / Rate;
                d[i] = SoftClip((Mathf.Sin(phase) * 1.6f + lp * 1.2f) * Mathf.Exp(-t * 11f));
            }
            return Make("BodyThud", d);
        }

        static AudioClip BuildSplat()
        {
            int n = (int)(Rate * 0.35f);
            var d = new float[n];
            var rng = new System.Random(31);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float w = (float)(rng.NextDouble() * 2 - 1);
                lp += (w - lp) * 0.3f;
                float burble = Mathf.Sin(2 * Mathf.PI * (180f + 90f * Mathf.Sin(t * 40f)) * t);
                d[i] = SoftClip((lp * 1.6f + burble * 0.4f) * Mathf.Exp(-t * 14f));
            }
            return Make("Splat", d);
        }

        static AudioClip BuildCrunch()
        {
            int n = (int)(Rate * 0.55f);
            var d = new float[n];
            var rng = new System.Random(41);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float w = (float)(rng.NextDouble() * 2 - 1);
                lp += (w - lp) * 0.2f;
                // sparse crackles + wet burst
                float crack = (rng.NextDouble() < 0.004 ? (float)(rng.NextDouble() * 2 - 1) * 2f : 0f) * Mathf.Exp(-t * 6f);
                float burst = lp * Mathf.Exp(-t * 9f) * 2.2f;
                float boom = Mathf.Sin(2 * Mathf.PI * Mathf.Lerp(40f, 110f, Mathf.Exp(-t * 25f)) * t) * Mathf.Exp(-t * 12f) * 1.8f;
                d[i] = SoftClip(crack + burst + boom);
            }
            return Make("HeadBurst", d);
        }

        /// <summary>Fire-and-forget positional one-shot.</summary>
        public static void PlayAt(AudioClip clip, Vector3 pos, float volume = 1f, float pitch = 1f, float spatial = 1f)
        {
            if (clip == null) return;
            var go = new GameObject("SFX_" + clip.name);
            go.transform.position = pos;
            var a = go.AddComponent<AudioSource>();
            a.clip = clip;
            a.volume = Mathf.Clamp01(volume);
            a.pitch = pitch;
            a.spatialBlend = spatial;
            a.minDistance = 4f;
            a.maxDistance = 60f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.Play();
            Object.Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
        }
    }
}
