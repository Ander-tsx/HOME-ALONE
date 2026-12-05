using System.Collections.Generic;
using HomeAlone.Combat;
using HomeAlone.Core;
using HomeAlone.Player;
using HomeAlone.Traps;
using UnityEngine;

namespace HomeAlone.UI
{
    /// <summary>
    /// Minimal HUD. Only what matters: a small timer, the trap slots, a stamina line when tired,
    /// and interaction markers drawn on the interactable itself (outline ring when near, filled with the key when in reach).
    /// </summary>
    public class HudOverlay : MonoBehaviour
    {
        public FirstPersonPlayer player;
        public TrapKit kit;
        public Camera cam;
        [Tooltip("Key shown inside the filled marker.")]
        public string interactKey = "E";

        struct Marker
        {
            public Vector2 screen;
            public float dist;
            public bool reach;
            public IInteractable it;
        }

        static readonly Color[] TrapColors =
        {
            new Color(0.95f, 0.55f, 0.25f), // marbles
            new Color(0.95f, 0.9f, 0.45f),  // glue
            new Color(0.95f, 0.3f, 0.3f),   // alarm
            new Color(0.4f, 0.6f, 1f)       // paint
        };

        readonly List<Marker> markers = new List<Marker>();
        readonly Dictionary<IInteractable, float> fills = new Dictionary<IInteractable, float>();
        Texture2D ring, disc;
        GUIStyle small, keyStyle, count, endTitle, endHint;
        float staminaAlpha, fadeIn = 1f, endFade, bars = 1f;

        void Awake()
        {
            ring = MakeCircle(64, true);
            disc = MakeCircle(64, false);
        }

        static Texture2D MakeCircle(int n, bool outline)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float r = n * 0.5f - 1f;
            float thick = n * 0.075f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                    float a;
                    if (outline) a = Mathf.Clamp01(1f - Mathf.Abs(d - (r - thick * 0.5f)) / (thick * 0.6f));
                    else a = Mathf.Clamp01(r - d);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            t.Apply();
            return t;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (cam == null && player != null && player.cameraRoot != null) cam = player.cameraRoot.GetComponent<Camera>();

            fadeIn = Mathf.MoveTowards(fadeIn, 0f, Time.deltaTime / 1.6f);
            bool intro = gm.State == GameState.Intro;
            bars = Mathf.MoveTowards(bars, intro ? 1f : 0f, Time.deltaTime / 1.2f);
            bool ended = gm.State == GameState.Won || gm.State == GameState.Lost;
            endFade = Mathf.MoveTowards(endFade, ended ? 1f : 0f, Time.deltaTime / 1.0f);

            if (player != null)
            {
                float want = (player.Stamina < player.maxStamina - 0.05f) ? 1f : 0f;
                staminaAlpha = Mathf.MoveTowards(staminaAlpha, want, Time.deltaTime * 3f);
            }

            RebuildMarkers(gm);
        }

        void RebuildMarkers(GameManager gm)
        {
            markers.Clear();
            if (cam == null || player == null || player.IsHidden) return;
            if (gm.State == GameState.Intro || gm.State == GameState.Won || gm.State == GameState.Lost) return;

            Vector3 eye = cam.transform.position;
            foreach (var it in InteractableRegistry.All)
            {
                if (!it.CanInteract(player)) continue;
                Vector3 wp = it.MarkerPosition;
                float d = Vector3.Distance(eye, wp);
                if (d > player.markerDistance) continue;
                Vector3 sp = cam.WorldToScreenPoint(wp);
                if (sp.z <= 0.1f) continue;
                if (Physics.Linecast(eye, wp, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) && hit.distance < d - 0.7f) continue;
                markers.Add(new Marker
                {
                    screen = new Vector2(sp.x, Screen.height - sp.y),
                    dist = d,
                    reach = ReferenceEquals(it, player.Focus),
                    it = it
                });
            }
        }

        void EnsureStyles()
        {
            int s = Mathf.Max(12, Screen.height / 46);
            if (small == null)
            {
                small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
                keyStyle = new GUIStyle(small) { fontStyle = FontStyle.Bold };
                count = new GUIStyle(small);
                endTitle = new GUIStyle(small) { fontStyle = FontStyle.Bold };
                endHint = new GUIStyle(small);
            }
            small.fontSize = s;
            keyStyle.fontSize = Mathf.RoundToInt(s * 0.95f);
            count.fontSize = Mathf.RoundToInt(s * 0.8f);
            endTitle.fontSize = s * 3;
            endHint.fontSize = s;
        }

        static void Tex(Rect r, Texture t, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        void OnGUI()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            EnsureStyles();
            float w = Screen.width, h = Screen.height;
            bool playing = gm.State == GameState.Prep || gm.State == GameState.Raid;

            // Interaction markers on the objects themselves
            foreach (var m in markers)
            {
                float f;
                fills.TryGetValue(m.it, out f);
                f = Mathf.MoveTowards(f, m.reach ? 1f : 0f, Time.unscaledDeltaTime * 8f);
                fills[m.it] = f;

                float fade = Mathf.Clamp01((player.markerDistance - m.dist) / 1.5f);
                float baseSize = Mathf.Max(14f, h * 0.022f);
                float size = Mathf.Lerp(baseSize, baseSize * 2.1f, f);
                var rect = new Rect(m.screen.x - size * 0.5f, m.screen.y - size * 0.5f, size, size);
                Tex(rect, ring, new Color(1f, 1f, 1f, 0.85f * fade * (1f - f * 0.6f)));
                if (f > 0.01f)
                {
                    Tex(rect, disc, new Color(1f, 1f, 1f, 0.95f * f));
                    var prev = keyStyle.normal.textColor;
                    keyStyle.normal.textColor = new Color(0.08f, 0.09f, 0.12f, f);
                    GUI.Label(rect, interactKey, keyStyle);
                    keyStyle.normal.textColor = prev;
                }
            }

            if (playing && player != null)
            {
                // Tiny crosshair
                float c = 3f;
                Tex(new Rect(w * 0.5f - c * 0.5f, h * 0.5f - c * 0.5f, c, c), Texture2D.whiteTexture, new Color(1f, 1f, 1f, 0.6f));

                // Timer, top center — only while preparing
                if (gm.State == GameState.Prep)
                {
                    int secs = Mathf.CeilToInt(gm.TimeLeft);
                    small.normal.textColor = new Color(1f, 0.82f, 0.5f, 0.9f);
                    GUI.Label(new Rect(w * 0.5f - 60f, h * 0.03f, 120f, 30f), $"{secs / 60}:{secs % 60:00}", small);
                }

                // Ammo, bottom right — only once the gun is found
                var gun = player.GetComponent<PlayerGun>();
                if (gun != null && gun.Has && !player.IsHidden)
                {
                    small.alignment = TextAnchor.MiddleRight;
                    small.fontSize = Mathf.RoundToInt(small.fontSize * 1.5f);
                    small.normal.textColor = gun.Mag == 0 ? new Color(1f, 0.4f, 0.35f, 0.95f) : new Color(1f, 1f, 1f, 0.85f);
                    GUI.Label(new Rect(w - 220f, h - h * 0.09f, 190f, 40f), gun.Reloading ? "···" : gun.Mag.ToString(), small);
                    small.fontSize = Mathf.RoundToInt(small.fontSize / 1.5f * 0.6f);
                    small.normal.textColor = new Color(1f, 1f, 1f, 0.5f);
                    GUI.Label(new Rect(w - 220f, h - h * 0.045f, 190f, 30f), gun.Reserve.ToString(), small);
                    small.alignment = TextAnchor.MiddleCenter;
                    EnsureStyles();
                }

                // Trap slots, bottom center
                if (kit != null && !player.IsHidden)
                {
                    float slot = h * 0.05f, gap = slot * 0.35f;
                    int visible = 0;
                    for (int i = 0; i < 4; i++) if (kit.CountOf((TrapKind)i) > 0 || kit.Selected == i) visible++;
                    float x = w * 0.5f - (visible * slot + (visible - 1) * gap) * 0.5f;
                    float y = h - slot * 1.9f;
                    for (int i = 0; i < 4; i++)
                    {
                        int n = kit.CountOf((TrapKind)i);
                        bool sel = kit.Selected == i;
                        if (n <= 0 && !sel) continue;
                        float sc = sel ? 1f : 0.8f;
                        float sz = slot * sc;
                        var r = new Rect(x + (slot - sz) * 0.5f, y + (slot - sz) * 0.5f, sz, sz);
                        Color col = TrapColors[i];
                        float a = n > 0 ? 1f : 0.3f;
                        Tex(r, disc, new Color(col.r, col.g, col.b, (sel ? 0.9f : 0.45f) * a));
                        if (sel) Tex(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), ring, new Color(1f, 1f, 1f, 0.9f));
                        count.normal.textColor = new Color(0.07f, 0.07f, 0.1f, 1f);
                        GUI.Label(r, n.ToString(), count);
                        x += slot + gap;
                    }
                }

                // Stamina line, only when tired
                if (staminaAlpha > 0.01f)
                {
                    float bw = w * 0.1f;
                    float frac = player.Stamina / Mathf.Max(0.01f, player.maxStamina);
                    float by = h - h * 0.028f;
                    Tex(new Rect(w * 0.5f - bw * 0.5f, by, bw, 2f), Texture2D.whiteTexture, new Color(1f, 1f, 1f, 0.15f * staminaAlpha));
                    Tex(new Rect(w * 0.5f - bw * 0.5f, by, bw * frac, 2f), Texture2D.whiteTexture,
                        frac > 0.3f ? new Color(1f, 1f, 1f, 0.8f * staminaAlpha) : new Color(1f, 0.45f, 0.35f, 0.9f * staminaAlpha));
                }

                // Hidden: darken the edges and show the exit key
                if (player.IsHidden)
                {
                    Tex(new Rect(0, 0, w, h), Texture2D.whiteTexture, new Color(0f, 0f, 0f, 0.45f));
                    float sz = h * 0.05f;
                    var r = new Rect(w * 0.5f - sz * 0.5f, h * 0.78f, sz, sz);
                    Tex(r, disc, new Color(1f, 1f, 1f, 0.95f));
                    keyStyle.normal.textColor = new Color(0.08f, 0.09f, 0.12f, 1f);
                    GUI.Label(r, interactKey, keyStyle);
                }
            }

            // Blood on the lens after close-range gore
            if (BloodSystem.ScreenBlood > 0.01f)
            {
                float a = BloodSystem.ScreenBlood;
                Tex(new Rect(0, 0, w, h), Texture2D.whiteTexture, new Color(0.35f, 0.01f, 0.02f, a * 0.55f));
                Tex(new Rect(0, 0, w, h * 0.12f * a), Texture2D.whiteTexture, new Color(0.25f, 0f, 0.01f, a * 0.8f));
            }

            // Cinematic letterbox during the intro
            if (bars > 0.001f)
            {
                float bh = h * 0.1f * bars;
                Tex(new Rect(0, 0, w, bh), Texture2D.whiteTexture, Color.black);
                Tex(new Rect(0, h - bh, w, bh), Texture2D.whiteTexture, Color.black);
            }

            // Fade in from black at the start
            if (fadeIn > 0.001f) Tex(new Rect(0, 0, w, h), Texture2D.whiteTexture, new Color(0f, 0f, 0f, fadeIn));

            // End screen: one word and one hint
            if (endFade > 0.001f)
            {
                Tex(new Rect(0, 0, w, h), Texture2D.whiteTexture, new Color(0f, 0f, 0f, 0.7f * endFade));
                endTitle.normal.textColor = new Color(1f, 1f, 1f, endFade);
                endHint.normal.textColor = new Color(1f, 1f, 1f, 0.6f * endFade);
                GUI.Label(new Rect(0, h * 0.38f, w, h * 0.14f), gm.State == GameState.Won ? "A salvo" : "Atrapado", endTitle);
                GUI.Label(new Rect(0, h * 0.54f, w, h * 0.05f), "R", endHint);
            }
        }
    }
}
