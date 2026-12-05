using System;
using HomeAlone.Combat;
using HomeAlone.Core;
using HomeAlone.Player;
using UnityEngine;

namespace HomeAlone.UI
{
    /// <summary>
    /// Body-camera overlay: REC indicator, burned-in timestamp, device id, battery, scanlines, noise,
    /// ammo counter, boot-up sequence and the "signal lost" end screen. No wave information is ever shown.
    /// </summary>
    public class HudOverlay : MonoBehaviour
    {
        public FirstPersonPlayer player;
        public string unitName = "SWAT-04";
        public string deviceId = "X81-A04271";

        Texture2D noise, scan, disc, ring;
        Font mono;
        GUIStyle small, big, huge;
        float fade = 1f, endFade;
        DateTime startTime;
        float glitchUntil, nextGlitch;
        float hurtFlash;

        struct Marker { public Vector2 screen; public float dist; public bool reach; public IInteractable it; }
        readonly System.Collections.Generic.List<Marker> markers = new System.Collections.Generic.List<Marker>();
        readonly System.Collections.Generic.Dictionary<IInteractable, float> fills = new System.Collections.Generic.Dictionary<IInteractable, float>();
        Camera cam;

        void RebuildMarkers(GameManager gm)
        {
            markers.Clear();
            if (gm.State != GameState.Raid || player == null) return;
            if (cam == null && player.cameraRoot != null) cam = player.cameraRoot.GetComponent<Camera>();
            if (cam == null) return;
            Vector3 eye = cam.transform.position;
            foreach (var it in InteractableRegistry.All)
            {
                if (!it.CanInteract(player)) continue;
                Vector3 wp = it.MarkerPosition;
                float d = Vector3.Distance(eye, wp);
                if (d > player.markerDistance) continue;
                Vector3 sp = cam.WorldToScreenPoint(wp);
                if (sp.z <= 0.1f) continue;
                if (Physics.Linecast(eye, wp, out RaycastHit hit, BloodSystem.SurfaceMask, QueryTriggerInteraction.Ignore) && hit.distance < d - 0.5f) continue;
                markers.Add(new Marker { screen = new Vector2(sp.x, Screen.height - sp.y), dist = d, reach = ReferenceEquals(it, player.Focus), it = it });
            }
        }

        void Awake()
        {
            noise = new Texture2D(128, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            var px = new Color32[128 * 128];
            var rng = new System.Random(5);
            for (int i = 0; i < px.Length; i++) { byte v = (byte)rng.Next(0, 256); px[i] = new Color32(v, v, v, (byte)rng.Next(0, 90)); }
            noise.SetPixels32(px); noise.Apply();

            scan = new Texture2D(1, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            scan.SetPixels(new[] { new Color(0, 0, 0, 0.18f), new Color(0, 0, 0, 0f), new Color(0, 0, 0, 0f), new Color(0, 0, 0, 0f) });
            scan.Apply();

            disc = new Texture2D(32, 32, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(16f, 16f));
                    disc.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(15f - d)));
                }
            disc.Apply();

            ring = new Texture2D(64, 64, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f));
                    float r = 31f, th = 4.5f;
                    ring.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1f - Mathf.Abs(d - (r - th * 0.5f)) / (th * 0.6f))));
                }
            ring.Apply();

            if (Application.platform != RuntimePlatform.WebGLPlayer)
            {
                try { mono = Font.CreateDynamicFontFromOSFont(new[] { "Menlo", "Courier New", "Courier" }, 18); } catch { mono = null; }
            }
            startTime = DateTime.Now;
            nextGlitch = Time.time + 9f;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (player == null) player = FindAnyObjectByType<FirstPersonPlayer>();
            bool intro = gm.State == GameState.Intro;
            float target = intro ? 1f : 0f;
            fade = Mathf.MoveTowards(fade, target, Time.deltaTime / (intro ? 0.6f : 1.4f));
            bool ended = gm.State == GameState.Lost || gm.State == GameState.Won;
            endFade = Mathf.MoveTowards(endFade, ended ? 1f : 0f, Time.deltaTime / 1.2f);
            RebuildMarkers(gm);
            if (Time.time >= nextGlitch) { glitchUntil = Time.time + 0.15f; nextGlitch = Time.time + UnityEngine.Random.Range(8f, 20f); }
        }

        void Styles()
        {
            int s = Mathf.Max(13, Screen.height / 44);
            if (small == null)
            {
                small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
                big = new GUIStyle(small) { wordWrap = false, clipping = TextClipping.Overflow };
                huge = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
                if (mono != null) { small.font = mono; big.font = mono; huge.font = mono; }
            }
            small.fontSize = s;
            big.fontSize = Mathf.RoundToInt(s * 1.5f);
            huge.fontSize = s * 3;
        }

        static void Tex(Rect r, Texture t, Color c)
        {
            var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true); GUI.color = old;
        }

        void Text(Rect r, string s, GUIStyle st, Color c, TextAnchor a = TextAnchor.UpperLeft)
        {
            st.alignment = a;
            var shadow = st.normal.textColor;
            st.normal.textColor = new Color(0, 0, 0, c.a * 0.85f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, st);
            st.normal.textColor = c;
            GUI.Label(r, s, st);
            st.normal.textColor = shadow;
        }

        void OnGUI()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            Styles();
            float w = Screen.width, h = Screen.height;
            float pad = Mathf.Max(h * 0.05f, 28f);
            bool glitch = Time.time < glitchUntil;

            // ---- scanlines + sensor noise (always) ----
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, w, h), scan, new Rect(0, 0, 1, h / 3f), true);
            float nx = UnityEngine.Random.value, ny = UnityEngine.Random.value;
            var old = GUI.color; GUI.color = new Color(1, 1, 1, glitch ? 0.35f : 0.07f);
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, w, h), noise, new Rect(nx, ny, w / 128f / 1.5f, h / 128f / 1.5f), false);
            GUI.color = old;
            if (glitch)
            {
                float by = UnityEngine.Random.value * h * 0.8f;
                Tex(new Rect(0, by, w, h * 0.03f), Texture2D.whiteTexture, new Color(1, 1, 1, 0.12f));
                Tex(new Rect(w * 0.0f, by + h * 0.05f, w, h * 0.012f), Texture2D.whiteTexture, new Color(1f, 0.1f, 0.1f, 0.18f));
            }

            bool live = gm.State == GameState.Raid || gm.State == GameState.Intro;

            // ---- body camera chrome ----
            if (live)
            {
                float wob = glitch ? UnityEngine.Random.Range(-6f, 6f) : 0f;
                bool blink = ((int)(Time.time * 1.6f)) % 2 == 0;
                if (blink) Tex(new Rect(pad + wob, pad + h * 0.012f, h * 0.026f, h * 0.026f), disc, new Color(1f, 0.1f, 0.1f, 0.95f));
                Text(new Rect(pad + h * 0.04f + wob, pad - 4f, 400, 70), "REC", big, new Color(1f, 1f, 1f, 0.92f));
                DateTime now = DateTime.Now;
                Text(new Rect(w - pad - 640, pad - 4f, 640, 60), now.ToString("yyyy-MM-dd HH:mm:ss") + "  UTC" + (TimeZoneInfo.Local.BaseUtcOffset < TimeSpan.Zero ? "-" : "+") + Math.Abs(TimeZoneInfo.Local.BaseUtcOffset.Hours),
                     small, new Color(1, 1, 1, 0.9f), TextAnchor.UpperRight);
                Text(new Rect(pad, h - pad - h * 0.05f, 700, 40), "AXON BODY 3  " + deviceId, small, new Color(1, 1, 1, 0.75f));
                Text(new Rect(pad, h - pad - h * 0.025f, 700, 40), unitName, small, new Color(1, 1, 1, 0.75f));
                // battery
                float bw = h * 0.045f, bh = h * 0.02f; float bx = w - pad - bw - 6, by2 = h - pad - bh;
                Tex(new Rect(bx - 1, by2 - 1, bw + 2, bh + 2), Texture2D.whiteTexture, new Color(1, 1, 1, 0.8f));
                Tex(new Rect(bx, by2, bw, bh), Texture2D.whiteTexture, new Color(0, 0, 0, 0.8f));
                float frac = Mathf.Clamp01(0.82f - (float)(DateTime.Now - startTime).TotalMinutes * 0.01f);
                Tex(new Rect(bx + 2, by2 + 2, (bw - 4) * frac, bh - 4), Texture2D.whiteTexture, new Color(0.7f, 1f, 0.7f, 0.9f));
                Tex(new Rect(bx + bw + 1, by2 + bh * 0.3f, 4, bh * 0.4f), Texture2D.whiteTexture, new Color(1, 1, 1, 0.8f));
            }

            // ---- interaction markers: small ring when near, filled with the key when in reach ----
            foreach (var m in markers)
            {
                float f; fills.TryGetValue(m.it, out f);
                f = Mathf.MoveTowards(f, m.reach ? 1f : 0f, Time.unscaledDeltaTime * 7f);
                fills[m.it] = f;
                float fadeM = Mathf.Clamp01((player.markerDistance - m.dist) / 1.5f);
                float baseSize = Mathf.Max(16f, h * 0.024f);
                float size = Mathf.Lerp(baseSize, baseSize * 2.1f, f);
                var rect = new Rect(m.screen.x - size * 0.5f, m.screen.y - size * 0.5f, size, size);
                Tex(rect, ring, new Color(1f, 1f, 1f, 0.85f * fadeM * (1f - f * 0.6f)));
                if (f > 0.01f)
                {
                    Tex(rect, disc, new Color(1f, 1f, 1f, 0.95f * f));
                    var st = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(size * 0.5f) };
                    st.normal.textColor = new Color(0.05f, 0.05f, 0.07f, f);
                    GUI.Label(rect, "E", st);
                }
            }

            // ---- ammo + tiny reticle ----
            if (gm.State == GameState.Raid && player != null)
            {
                float c = 3f;
                Tex(new Rect(w * 0.5f - c * 0.5f, h * 0.5f - c * 0.5f, c, c), Texture2D.whiteTexture, new Color(1f, 1f, 1f, 0.45f));
                var gun = player.GetComponent<PlayerGun>();
                if (gun != null && gun.Has)
                {
                    bool low = gun.Mag <= 5;
                    string mag = gun.Reloading ? "--" : gun.Mag.ToString("00");
                    Text(new Rect(w - pad - 300, h - pad - h * 0.13f, 300, 60), mag, huge.fontSize > 0 ? big : big, low ? new Color(1f, 0.35f, 0.3f, 0.95f) : new Color(1, 1, 1, 0.92f), TextAnchor.UpperRight);
                    Text(new Rect(w - pad - 300, h - pad - h * 0.085f, 300, 40), "/ " + gun.Reserve.ToString("000"), small, new Color(1, 1, 1, 0.6f), TextAnchor.UpperRight);
                }
            }

            // ---- blood on the lens ----
            if (false && BloodSystem.ScreenBlood > 0.01f)
            {
                float a = BloodSystem.ScreenBlood;
                Tex(new Rect(0, 0, w, h), Texture2D.whiteTexture, new Color(0.35f, 0.01f, 0.02f, a * 0.55f));
                Tex(new Rect(0, 0, w, h * 0.12f * a), Texture2D.whiteTexture, new Color(0.25f, 0f, 0.01f, a * 0.8f));
            }

            // ---- boot sequence ----
            if (fade > 0.001f)
            {
                Tex(new Rect(0, 0, w, h), Texture2D.whiteTexture, new Color(0, 0, 0, fade));
                if (gm.State == GameState.Intro)
                {
                    float t = 1f - Mathf.Clamp01(gm.TimeLeft / Mathf.Max(0.01f, gm.introSeconds));
                    string[] lines = { "AXON BODY 3", "SELF TEST ........ OK", "GPS ............... LOCK", "STORAGE ........... 94%", "RECORDING" };
                    int n = Mathf.Clamp(Mathf.CeilToInt(t * (lines.Length + 1)), 0, lines.Length);
                    for (int i = 0; i < n; i++)
                        Text(new Rect(pad * 2, h * 0.35f + i * h * 0.04f, 800, 40), lines[i], small, new Color(0.7f, 1f, 0.75f, 0.95f));
                }
            }

            // ---- signal lost ----
            if (endFade > 0.001f)
            {
                Tex(new Rect(0, 0, w, h), Texture2D.whiteTexture, new Color(0, 0, 0, 0.82f * endFade));
                GUI.color = new Color(1, 1, 1, 0.5f * endFade);
                GUI.DrawTextureWithTexCoords(new Rect(0, 0, w, h), noise, new Rect(UnityEngine.Random.value, UnityEngine.Random.value, w / 128f, h / 128f), false);
                GUI.color = Color.white;
                Text(new Rect(0, h * 0.30f, w, h * 0.14f), gm.State == GameState.Won ? "EXTRACTED" : "SIGNAL LOST", huge, gm.State == GameState.Won ? new Color(0.55f, 1f, 0.6f, endFade) : new Color(1f, 0.25f, 0.2f, endFade), TextAnchor.MiddleCenter);
                int secs = Mathf.FloorToInt(gm.SurvivedSeconds);
                string stats = string.Format("{0:00}:{1:00}   KILLS {2}", secs / 60, secs % 60, gm.Kills);
                Text(new Rect(0, h * 0.47f, w, h * 0.06f), stats, big, new Color(1, 1, 1, 0.9f * endFade), TextAnchor.MiddleCenter);
                Text(new Rect(0, h * 0.58f, w, h * 0.05f), "[R]", small, new Color(1, 1, 1, 0.6f * endFade), TextAnchor.MiddleCenter);
            }
        }
    }
}
