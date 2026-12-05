using System.Collections;
using System.Collections.Generic;
using HomeAlone.Enemy;
using UnityEngine;

namespace HomeAlone.Combat
{
    /// <summary>
    /// Health, hit-boxes and ragdoll for a thief. Alive: kinematic hit-boxes follow the animated skeleton.
    /// Dead: the skeleton becomes a physics ragdoll, wounds bleed, blood pools, and headshots blow the head apart.
    /// </summary>
    [RequireComponent(typeof(Thief))]
    public class ThiefBody : MonoBehaviour
    {
        public float health = 100f;
        public float headMultiplier = 99f;
        public float limbMultiplier = 0.6f;

        public bool IsDead { get; private set; }

        struct Part
        {
            public Transform bone;
            public Rigidbody rb;
            public Collider col;
            public float multiplier;
        }

        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        readonly List<Part> parts = new List<Part>();
        readonly Dictionary<Collider, int> partByCollider = new Dictionary<Collider, int>();
        Thief thief;
        Transform head;
        int headIndex = -1;

        void Awake()
        {
            thief = GetComponent<Thief>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                string key = Key(t.name);
                if (!string.IsNullOrEmpty(key) && !bones.ContainsKey(key)) bones[key] = t;
            }
            BuildRagdoll();
        }

        static string Key(string n)
        {
            int c = n.IndexOf(':');
            if (c < 0) return null;
            n = n.Substring(c + 1);
            int u = n.LastIndexOf('_');
            if (u > 0 && u < n.Length - 1 && char.IsDigit(n[u + 1])) n = n.Substring(0, u);
            return n;
        }

        Transform B(string key)
        {
            bones.TryGetValue(key, out Transform t);
            return t;
        }

        // ---------- ragdoll construction ----------

        void BuildRagdoll()
        {
            int layer = LayerMask.NameToLayer("Thief");
            var hips = B("Hips");
            if (hips == null) return;

            //            bone        toward         parent       radius mass mult  twist swing
            Add("Hips", "Spine", null, 0.14f, 12f, 1f, 0, 0);
            Add("Spine", "Spine2", "Hips", 0.13f, 8f, 1f, 20, 25);
            Add("Spine2", "Neck", "Spine", 0.15f, 14f, 1f, 20, 25);
            AddHead();
            foreach (string side in new[] { "Left", "Right" })
            {
                Add(side + "Arm", side + "ForeArm", "Spine2", 0.055f, 2f, limbMultiplier, 40, 70);
                Add(side + "ForeArm", side + "Hand", side + "Arm", 0.045f, 1.5f, limbMultiplier, 10, 80);
                Add(side + "Hand", null, side + "ForeArm", 0.05f, 0.5f, limbMultiplier, 20, 30);
                Add(side + "UpLeg", side + "Leg", "Hips", 0.085f, 6f, limbMultiplier, 20, 60);
                Add(side + "Leg", side + "Foot", side + "UpLeg", 0.065f, 4f, limbMultiplier, 5, 70);
                Add(side + "Foot", side + "ToeBase", side + "Leg", 0.055f, 1f, limbMultiplier, 10, 30);
            }

            foreach (var p in parts) p.bone.gameObject.layer = layer;
        }

        void AddHead()
        {
            head = B("Head");
            var spine2 = B("Spine2");
            if (head == null || spine2 == null) return;
            var sc = head.gameObject.AddComponent<SphereCollider>();
            float s = AvgScale(head);
            sc.radius = 0.12f / s;
            sc.center = head.InverseTransformPoint(head.position + Vector3.up * 0.1f);
            var rb = head.gameObject.AddComponent<Rigidbody>();
            rb.mass = 5f;
            rb.isKinematic = true;
            var part = new Part { bone = head, rb = rb, col = sc, multiplier = headMultiplier };
            parts.Add(part);
            partByCollider[sc] = parts.Count - 1;
            headIndex = parts.Count - 1;
            AddJoint(rb, B("Spine2").GetComponent<Rigidbody>(), 30, 40);
        }

        void Add(string boneKey, string towardKey, string parentKey, float radius, float mass, float mult, float twist, float swing)
        {
            var bone = B(boneKey);
            if (bone == null) return;
            float s = AvgScale(bone);
            Collider col;
            var toward = towardKey != null ? B(towardKey) : null;
            if (toward != null)
            {
                Vector3 local = bone.InverseTransformPoint(toward.position);
                var cap = bone.gameObject.AddComponent<CapsuleCollider>();
                cap.radius = radius / s;
                cap.center = local * 0.5f;
                cap.height = Mathf.Max(local.magnitude + cap.radius * 0.6f, cap.radius * 2.05f);
                int axis = 0;
                float ax = Mathf.Abs(local.x), ay = Mathf.Abs(local.y), az = Mathf.Abs(local.z);
                if (ay >= ax && ay >= az) axis = 1; else if (az >= ax && az >= ay) axis = 2;
                cap.direction = axis;
                col = cap;
            }
            else
            {
                var sph = bone.gameObject.AddComponent<SphereCollider>();
                sph.radius = radius / s;
                col = sph;
            }

            var rb = bone.gameObject.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.isKinematic = true;
            rb.linearDamping = 0.2f;
            rb.angularDamping = 1.5f;
            rb.interpolation = RigidbodyInterpolation.None;
            rb.collisionDetectionMode = CollisionDetectionMode.Discrete;

            parts.Add(new Part { bone = bone, rb = rb, col = col, multiplier = mult });
            partByCollider[col] = parts.Count - 1;

            if (parentKey != null)
            {
                var parent = B(parentKey);
                var prb = parent != null ? parent.GetComponent<Rigidbody>() : null;
                if (prb != null) AddJoint(rb, prb, twist, swing);
            }
        }

        static void AddJoint(Rigidbody rb, Rigidbody parent, float twist, float swing)
        {
            var j = rb.gameObject.AddComponent<CharacterJoint>();
            j.connectedBody = parent;
            j.enablePreprocessing = false;
            j.enableProjection = true;
            j.lowTwistLimit = new SoftJointLimit { limit = -twist };
            j.highTwistLimit = new SoftJointLimit { limit = twist };
            j.swing1Limit = new SoftJointLimit { limit = swing };
            j.swing2Limit = new SoftJointLimit { limit = swing };
        }

        static float AvgScale(Transform t)
        {
            var s = t.lossyScale;
            return Mathf.Max(0.0001f, (Mathf.Abs(s.x) + Mathf.Abs(s.y) + Mathf.Abs(s.z)) / 3f);
        }

        // ---------- damage ----------

        /// <summary>Apply a bullet hit. Returns true if this hit killed the thief.</summary>
        public bool Hit(float damage, RaycastHit hit, Vector3 dir)
        {
            int idx = -1;
            if (hit.collider == null || !partByCollider.TryGetValue(hit.collider, out idx)) idx = -1;
            bool headshot = IsDead ? false : idx == headIndex && headIndex >= 0 && head != null;
            float mult = idx >= 0 ? parts[idx].multiplier : 1f;
            var blood = BloodSystem.Instance;

            if (IsDead)
            {
                if (idx >= 0 && parts[idx].rb != null && head != null)
                    parts[idx].rb.AddForceAtPosition(dir.normalized * 4f, hit.point, ForceMode.Impulse);
                blood.Spurt(hit.point, -dir + Vector3.up * 0.3f, 18, 3f, 40f, 1f);
                GunAudio.PlayAt(GunAudio.Splat, hit.point, 0.8f, Random.Range(0.85f, 1.1f), 0.8f);
                return false;
            }

            health -= damage * mult;
            Vector3 hp = hit.point;

            if (health <= 0f)
            {
                Die(dir, hit, idx, headshot);
                return true;
            }

            blood.Spurt(hp, -dir + Vector3.up * 0.4f, 28, 3.5f, 35f, 1.1f);
            blood.ExitSpray(hp, dir, 4.5f);
            GunAudio.PlayAt(GunAudio.Splat, hp, 0.9f, Random.Range(0.85f, 1.15f), 0.8f);
            thief.Stun(0.35f);
            thief.OnShot(transform.position);
            return false;
        }

        void Die(Vector3 dir, RaycastHit hit, int partIdx, bool headshot)
        {
            IsDead = true;
            var blood = BloodSystem.Instance;
            thief.Die();

            foreach (var p in parts)
            {
                if (p.rb == null) continue;
                p.rb.isKinematic = false;
                p.rb.linearVelocity = Vector3.zero;
            }

            Vector3 impulseDir = dir.normalized;
            if (headshot && head != null)
            {
                Vector3 headPos = head.position + Vector3.up * 0.08f;
                // destroy the head
                var hr = parts[headIndex];
                if (hr.col != null) Destroy(hr.col);
                var joint = head.GetComponent<CharacterJoint>();
                if (joint != null) Destroy(joint);
                if (hr.rb != null) Destroy(hr.rb);
                head.localScale = Vector3.zero;

                blood.HeadExplosion(headPos, impulseDir);
                var neck = B("Neck") != null ? B("Neck") : transform;
                BloodSystem.CloseGoreFlash(headPos);
                blood.Wound(neck, Vector3.zero, 3.5f, 140f);
                StartCoroutine(DelayedWound(neck, 3.5f, 5.5f, 45f));
                B("Spine2")?.GetComponent<Rigidbody>()?.AddForce(impulseDir * 2.5f + Vector3.up * 0.8f, ForceMode.VelocityChange);
            }
            else
            {
                Vector3 hp = hit.point;
                blood.Spurt(hp, -impulseDir + Vector3.up * 0.3f, 50, 4.5f, 30f, 1.3f);
                blood.ExitSpray(hp, impulseDir, 5f);
                var tr = partIdx >= 0 ? parts[partIdx].bone : B("Spine2");
                if (tr != null) blood.Wound(tr, tr.InverseTransformPoint(hp), 7f, 35f);
                if (partIdx >= 0 && parts[partIdx].rb != null)
                    parts[partIdx].rb.AddForceAtPosition(impulseDir * 3.5f, hp, ForceMode.VelocityChange);
                B("Hips")?.GetComponent<Rigidbody>()?.AddForce(impulseDir * 1.2f, ForceMode.VelocityChange);
            }

            GunAudio.PlayAt(GunAudio.Splat, transform.position + Vector3.up, 1f, 0.8f, 0.8f);
            StartCoroutine(FallSound());
            var hipsT = B("Hips") != null ? B("Hips") : transform;
            blood.Pool(hipsT, Random.Range(0.8f, 1.2f), 28f);
            StartCoroutine(Freeze());
        }

        IEnumerator DelayedWound(Transform neck, float delay, float seconds, float rate)
        {
            yield return new WaitForSeconds(delay);
            if (neck != null) BloodSystem.Instance.Wound(neck, Vector3.zero, seconds, rate);
        }

        IEnumerator FallSound()
        {
            yield return new WaitForSeconds(0.55f);
            var h = B("Hips");
            GunAudio.PlayAt(GunAudio.Thud, h != null ? h.position : transform.position, 1f, Random.Range(0.85f, 1f), 0.9f);
        }

        IEnumerator Freeze()
        {
            // let it settle, then stop simulating to save CPU and stop jitter
            yield return new WaitForSeconds(14f);
            foreach (var p in parts)
                if (p.rb != null) p.rb.isKinematic = true;
        }
    }
}
