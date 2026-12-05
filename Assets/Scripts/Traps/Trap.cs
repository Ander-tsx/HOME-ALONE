using HomeAlone.Core;
using HomeAlone.Enemy;
using UnityEngine;
using UnityEngine.Rendering;

namespace HomeAlone.Traps
{
    public enum TrapKind { Marbles = 0, Glue = 1, Alarm = 2, PaintBucket = 3 }

    /// <summary>A trap with a trigger volume. Fires when a Thief walks in. Use Trap.Create to build one at runtime.</summary>
    public class Trap : MonoBehaviour
    {
        public TrapKind kind;
        public bool armed = true;
        public float stunSeconds;
        public float slowSeconds;
        [Range(0.1f, 1f)] public float slowFactor = 1f;
        public float noiseRadius;

        public static string DisplayName(TrapKind k)
        {
            switch (k)
            {
                case TrapKind.Marbles: return "Canicas";
                case TrapKind.Glue: return "Pegamento";
                case TrapKind.Alarm: return "Alarma";
                case TrapKind.PaintBucket: return "Cubeta de pintura";
                default: return k.ToString();
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (!armed) return;
            var thief = other.GetComponentInParent<Thief>();
            if (thief == null) return;
            Fire(thief);
        }

        void Fire(Thief thief)
        {
            armed = false;
            if (stunSeconds > 0f) thief.Stun(stunSeconds);
            if (slowSeconds > 0f) thief.Slow(slowSeconds, slowFactor);
            if (noiseRadius > 0f) NoiseSystem.Emit(transform.position, noiseRadius);
            if (kind == TrapKind.Alarm || kind == TrapKind.PaintBucket) Destroy(gameObject, 1.5f);
        }

        // ---------- Runtime factory (placeholder primitives until real models are assigned) ----------

        public static Trap Create(TrapKind kind, Vector3 position)
        {
            var root = new GameObject("Trap_" + kind);
            root.transform.position = position;
            var trap = root.AddComponent<Trap>();
            trap.kind = kind;

            var trigger = root.AddComponent<SphereCollider>();
            trigger.isTrigger = true;

            switch (kind)
            {
                case TrapKind.Marbles:
                    trap.stunSeconds = 3f; trap.noiseRadius = 6f; trigger.radius = 0.7f;
                    for (int i = 0; i < 14; i++)
                    {
                        Vector2 p = Random.insideUnitCircle * 0.5f;
                        Part(root, PrimitiveType.Sphere, new Vector3(p.x, 0.02f, p.y), Vector3.one * 0.04f,
                            Color.HSVToRGB(Random.value, 0.7f, 0.9f));
                    }
                    break;
                case TrapKind.Glue:
                    trap.slowSeconds = 8f; trap.slowFactor = 0.25f; trigger.radius = 0.8f;
                    Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0.005f, 0f), new Vector3(1.4f, 0.005f, 1.4f),
                        new Color(0.9f, 0.85f, 0.4f));
                    break;
                case TrapKind.Alarm:
                    trap.noiseRadius = 25f; trigger.radius = 1.0f;
                    Part(root, PrimitiveType.Cube, new Vector3(0f, 0.05f, 0f), new Vector3(0.25f, 0.1f, 0.25f),
                        new Color(0.9f, 0.1f, 0.1f));
                    break;
                case TrapKind.PaintBucket:
                    trap.stunSeconds = 4f; trap.noiseRadius = 10f; trigger.radius = 0.9f;
                    Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0.15f, 0f), new Vector3(0.3f, 0.15f, 0.3f),
                        new Color(0.2f, 0.35f, 0.9f));
                    break;
            }
            return trap;
        }

        static void Part(GameObject parent, PrimitiveType type, Vector3 localPos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            var rp = GraphicsSettings.currentRenderPipeline;
            var rend = go.GetComponent<Renderer>();
            if (rend != null && rp != null && rp.defaultMaterial != null)
            {
                var m = new Material(rp.defaultMaterial);
                m.color = color;
                rend.sharedMaterial = m;
            }
        }
    }
}
