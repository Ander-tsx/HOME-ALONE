using System.Collections;
using System.Collections.Generic;
using HomeAlone.Enemy;
using UnityEngine;

namespace HomeAlone.Combat
{
    /// <summary>
    /// Health, hit-boxes and death for a static-mesh enemy (Santa). A body capsule and a head sphere are built
    /// from the model's bounds. On death the body topples as a rigid body, bleeds and leaves a pool.
    /// A headshot destroys the head: renderers whose names look like head parts are hidden and the head bursts.
    /// </summary>
    [RequireComponent(typeof(Thief))]
    public class SantaBody : MonoBehaviour, IShootable
    {
        public float health = 160f;
        public float bodyDamageScale = 1f;
        [Tooltip("Head centre as a fraction of total height.")]
        public float headHeight01 = 0.87f;
        public float headRadius = 0.17f;
        public string[] headPartKeywords = { "head", "hat", "hair", "beard", "face", "eye", "mustache", "moustache", "nose", "brow", "cap" };

        public bool IsDead { get; private set; }

        Thief thief;
        CapsuleCollider bodyCol;
        SphereCollider headCol;
        Rigidbody rb;
        float height;
        readonly List<Renderer> headRenderers = new List<Renderer>();

        void Awake()
        {
            thief = GetComponent<Thief>();
            int layer = LayerMask.NameToLayer("Thief");

            // measure the model in the enemy's local space
            Bounds b = new Bounds(); bool first = true;
            var rends = GetComponentsInChildren<Renderer>();
            foreach (var r in rends)
            {
                var wb = r.bounds;
                Vector3 min = transform.InverseTransformPoint(wb.min), max = transform.InverseTransformPoint(wb.max);
                var lb = new Bounds((min + max) * 0.5f, new Vector3(Mathf.Abs(max.x - min.x), Mathf.Abs(max.y - min.y), Mathf.Abs(max.z - min.z)));
                if (first) { b = lb; first = false; } else b.Encapsulate(lb);
            }
            height = Mathf.Max(0.5f, b.size.y);
            float radius = Mathf.Clamp(Mathf.Min(b.size.x, b.size.z) * 0.35f, 0.25f, 0.5f);

            var bodyGo = new GameObject("Hitbox_Body");
            bodyGo.layer = layer;
            bodyGo.transform.SetParent(transform, false);
            bodyCol = bodyGo.AddComponent<CapsuleCollider>();
            bodyCol.direction = 1;
            bodyCol.radius = radius;
            bodyCol.height = Mathf.Max(radius * 2.1f, height * 0.78f);
            bodyCol.center = new Vector3(0f, b.min.y + height * 0.42f, 0f);

            var headGo = new GameObject("Hitbox_Head");
            headGo.layer = layer;
            headGo.transform.SetParent(transform, false);
            headCol = headGo.AddComponent<SphereCollider>();
            headCol.radius = headRadius;
            headCol.center = new Vector3(0f, b.min.y + height * headHeight01, 0f);

            // find renderers that look like head parts (Santa's hat/beard/face may be separate meshes)
            foreach (var r in rends)
            {
                string n = (r.name + " " + (r.sharedMaterial != null ? r.sharedMaterial.name : "")).ToLowerInvariant();
                foreach (var k in headPartKeywords)
                    if (n.Contains(k)) { headRenderers.Add(r); break; }
            }

            rb = gameObject.GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.mass = 90f;
        }

        public bool Hit(float damage, RaycastHit hit, Vector3 dir)
        {
            var blood = BloodSystem.Instance;
            if (IsDead)
            {
                if (rb != null && !rb.isKinematic) rb.AddForceAtPosition(dir.normalized * 220f, hit.point, ForceMode.Impulse);
                blood.Spurt(hit.point, -dir + Vector3.up * 0.3f, 16, 3f, 40f, 1f);
                GunAudio.PlayAt(GunAudio.Splat, hit.point, 0.8f, Random.Range(0.85f, 1.1f), 0.8f);
                return false;
            }

            bool headshot = hit.collider == headCol;
            health -= headshot ? 9999f : damage * bodyDamageScale;
            Vector3 hp = hit.point;

            if (health <= 0f)
            {
                Die(dir, hit, headshot);
                return true;
            }

            blood.Spurt(hp, -dir + Vector3.up * 0.4f, 26, 3.5f, 35f, 1.1f);
            blood.ExitSpray(hp, dir, 4.5f);
            GunAudio.PlayAt(GunAudio.Splat, hp, 0.9f, Random.Range(0.8f, 1.1f), 0.8f);
            thief.Stun(0.18f);
            thief.OnShot(transform.position);
            return false;
        }

        void Die(Vector3 dir, RaycastHit hit, bool headshot)
        {
            IsDead = true;
            var blood = BloodSystem.Instance;
            thief.Die();
            var agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null) agent.enabled = false;

            // the body becomes a toppling rigid body
            if (bodyCol != null) bodyCol.gameObject.layer = 0;
            if (headCol != null) headCol.gameObject.layer = 0;
            rb.isKinematic = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.AddForceAtPosition(dir.normalized * 260f + Vector3.up * 40f, hit.point, ForceMode.Impulse);
            rb.AddTorque(Vector3.Cross(Vector3.up, dir.normalized) * 120f, ForceMode.Impulse);

            Vector3 headPos = transform.TransformPoint(headCol.center);
            if (headshot)
            {
                foreach (var r in headRenderers) if (r != null) r.enabled = false;
                if (headCol != null) headCol.enabled = false;
                blood.HeadExplosion(headPos, dir.normalized);
                BloodSystem.CloseGoreFlash(headPos);
                blood.Wound(transform, transform.InverseTransformPoint(headPos - Vector3.up * 0.1f), 3.5f, 140f);
                StartCoroutine(DelayedWound(headPos, 3.5f, 5.5f, 45f));
            }
            else
            {
                blood.Spurt(hit.point, -dir + Vector3.up * 0.3f, 50, 4.5f, 30f, 1.3f);
                blood.ExitSpray(hit.point, dir, 5f);
                blood.Wound(transform, transform.InverseTransformPoint(hit.point), 7f, 35f);
            }

            GunAudio.PlayAt(GunAudio.Splat, transform.position + Vector3.up, 1f, 0.8f, 0.8f);
            StartCoroutine(FallSound());
            blood.Pool(transform, Random.Range(0.9f, 1.3f), 28f);
            StartCoroutine(Freeze());
        }

        IEnumerator DelayedWound(Vector3 world, float delay, float seconds, float rate)
        {
            yield return new WaitForSeconds(delay);
            BloodSystem.Instance.Wound(transform, transform.InverseTransformPoint(world), seconds, rate);
        }

        IEnumerator FallSound()
        {
            yield return new WaitForSeconds(0.5f);
            GunAudio.PlayAt(GunAudio.Thud, transform.position, 1f, Random.Range(0.8f, 0.95f), 0.9f);
        }

        IEnumerator Freeze()
        {
            yield return new WaitForSeconds(12f);
            if (rb != null) rb.isKinematic = true;
        }
    }
}
