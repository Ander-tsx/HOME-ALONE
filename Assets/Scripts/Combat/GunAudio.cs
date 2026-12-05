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
        static AudioClip click, reload, thud, splat, crunch, jingle, hum;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { shots = null; click = reload = thud = splat = crunch = jingle = hum = null; }

        /// <summary>Synthesise every clip over several frames at boot so the first shot/kill never hitches (matters on WebGL).</summary>
        public static System.Collections.IEnumerator Warmup()
        {
            var a = Hum; yield return null;
            a = Jingle; yield return null;
            a = Shot(0); yield return null; a = Shot(1); yield return null; a = Shot(2); yield return null;
            a = Thud; a = Splat; yield return null;
            a = Crunch; a = Click; yield return null;
        }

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
        public static AudioClip Jingle => jingle != null ? jingle : jingle = BuildJingle();
        public static AudioClip Hum => hum != null ? hum : hum = BuildHum();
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

        // Detuned music-box "Jingle Bells" with sleigh-bell ticks. Slightly flat and slow: unsettling.
        static AudioClip BuildJingle()
        {
            // semitones above C4 and length in beats
            int[] notes = { 4, 4, 4, 4, 4, 4, 4, 7, 0, 2, 4, 5, 5, 5, 5, 5, 4, 4, 4, 4, 2, 2, 4, 2, 7 };
            float[] beats = { 1, 1, 2, 1, 1, 2, 1, 1, 1.5f, 0.5f, 4, 1, 1, 1, 1, 1, 1, 1, 0.5f, 0.5f, 1, 1, 1, 1, 2 };
            float beat = 0.46f;
            float total = 0f; foreach (float b in beats) total += b;
            int n = (int)((total * beat + 1.2f) * Rate);
            var d = new float[n];
            var rng = new System.Random(77);
            float t0 = 0f;
            for (int k = 0; k < notes.Length; k++)
            {
                float f = 261.63f * Mathf.Pow(2f, (notes[k] - 0.35f) / 12f) * 2f; // a touch flat
                int s0 = (int)(t0 * Rate);
                int len = (int)(Mathf.Min(1.4f, beats[k] * beat + 0.7f) * Rate);
                for (int i = 0; i < len && s0 + i < n; i++)
                {
                    float t = i / (float)Rate;
                    float env = Mathf.Exp(-t * 3.6f);
                    float v = Mathf.Sin(2 * Mathf.PI * f * t) + 0.45f * Mathf.Sin(2 * Mathf.PI * f * 2.76f * t) * Mathf.Exp(-t * 7f) + 0.2f * Mathf.Sin(2 * Mathf.PI * f * 5.4f * t) * Mathf.Exp(-t * 12f);
                    d[s0 + i] += v * env * 0.28f;
                }
                // sleigh-bell tick on every beat
                int sb = (int)(t0 * Rate);
                for (int i = 0; i < Rate / 12 && sb + i < n; i++)
                {
                    float t = i / (float)Rate;
                    d[sb + i] += (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-t * 90f) * 0.06f * Mathf.Sin(2 * Mathf.PI * 7000f * t);
                }
                t0 += beats[k] * beat;
            }
            // gentle wobble (worn music box)
            for (int i = 0; i < n; i++) d[i] = SoftClip(d[i] * 1.4f) * 0.9f;
            int fade = Rate / 20;
            for (int i = 0; i < fade; i++) { d[n - 1 - i] *= i / (float)fade; }
            return Make("Jingle", d);
        }

        static AudioClip BuildHum()
        {
            int n = Rate * 2;
            var d = new float[n];
            var rng = new System.Random(3);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float w = (float)(rng.NextDouble() * 2 - 1);
                lp += (w - lp) * 0.03f;
                // 2 s loop: whole number of cycles for every tone
                float v = 0.5f * Mathf.Sin(2 * Mathf.PI * 120f * t) + 0.25f * Mathf.Sin(2 * Mathf.PI * 240f * t) + 0.12f * Mathf.Sin(2 * Mathf.PI * 360f * t) + lp * 0.5f;
                d[i] = v * 0.22f;
            }
            return Make("FluorescentHum", d);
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
