using System.Collections;
using System.Collections.Generic;
using HomeAlone.Core;
using HomeAlone.Enemy;
using UnityEngine;

namespace HomeAlone.Combat
{
    /// <summary>
    /// Health, per-segment hit-boxes and rag-doll death for the articulated Santa (pelvis/torso/head/arms/legs).
    /// Alive: segments are kinematic and animated by <see cref="SantaAnimator"/>.
    /// Dead: every segment becomes a dynamic body held by character joints, so the corpse collapses like a rag doll.
    /// Wounds drip chunks of blood that stain surfaces. A headshot blows the head apart.
    /// </summary>
    [RequireComponent(typeof(Thief))]
    public class SantaBody : MonoBehaviour, IShootable
    {
        public float health = 150f;
        public float headMultiplier = 99f;
        public float limbMultiplier = 0.55f;

        public bool IsDead { get; private set; }

        Thief thief;
        Transform head;
        Rigidbody[] bodies;
        Collider headCol;
        readonly Dictionary<Collider, Rigidbody> colToBody = new Dictionary<Collider, Rigidbody>();

        void Awake()
        {
            thief = GetComponent<Thief>();
            bodies = GetComponentsInChildren<Rigidbody>(true);
            foreach (var rb in bodies)
            {
                if (rb.gameObject == gameObject) continue;
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.None;
                foreach (var c in rb.GetComponents<Collider>()) colToBody[c] = rb;
                if (rb.name == "Head") { head = rb.transform; headCol = rb.GetComponent<Collider>(); }
            }
        }

        public bool Hit(float damage, RaycastHit hit, Vector3 dir)
        {
            var blood = BloodSystem.Instance;
            Rigidbody seg = null;
            if (hit.collider != null) colToBody.TryGetValue(hit.collider, out seg);
            bool headshot = !IsDead && hit.collider == headCol && headCol != null;

            if (IsDead)
            {
                if (seg != null && !seg.isKinematic) seg.AddForceAtPosition(dir.normalized * 6f, hit.point, ForceMode.Impulse);
                blood.Spurt(hit.point, -dir + Vector3.up * 0.3f, 16, 3f, 40f, 1f);
                blood.Chunks(hit.point, dir, 2);
                GunAudio.PlayAt(GunAudio.Splat, hit.point, 0.8f, Random.Range(0.85f, 1.1f), 0.8f);
                return false;
            }

            float mult = headshot ? headMultiplier : (seg != null && seg.name != "Torso" ? limbMultiplier : 1f);
            health -= damage * mult;

            if (health <= 0f)
            {
                Die(dir, hit, seg, headshot);
                return true;
            }

            // wounded: blood spray, flying chunks, and a wound that keeps dripping onto the floor
            blood.Spurt(hit.point, -dir + Vector3.up * 0.4f, 30, 3.5f, 35f, 1.2f);
            blood.Chunks(hit.point, dir, 3);
            blood.ExitSpray(hit.point, dir, 4.5f);
            var parent = seg != null ? seg.transform : transform;
            blood.Wound(parent, parent.InverseTransformPoint(hit.point), 6f, 22f);
            GunAudio.PlayAt(GunAudio.Splat, hit.point, 0.9f, Random.Range(0.8f, 1.1f), 0.8f);
            thief.Stun(0.55f);
            thief.OnShot(transform.position);
            var anim = GetComponent<SantaAnimator>();
            if (anim != null) anim.Flinch(dir);
            return false;
        }

        void Die(Vector3 dir, RaycastHit hit, Rigidbody seg, bool headshot)
        {
            IsDead = true;
            var blood = BloodSystem.Instance;
            thief.Die();
            var agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null) agent.enabled = false;
            var anim = GetComponent<SantaAnimator>();
            if (anim != null) anim.enabled = false;

            foreach (var rb in bodies)
            {
                if (rb.gameObject == gameObject) continue;
                rb.isKinematic = false;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.linearDamping = 0.15f;
                rb.angularDamping = 0.6f;
                rb.maxAngularVelocity = 12f;
            }
            var pelvis = transform.Find("Pelvis");
            Vector3 d = dir.normalized;
            if (pelvis != null)
            {
                var prb = pelvis.GetComponent<Rigidbody>();
                prb.AddForce(d * 3.2f + Vector3.up * 1.2f, ForceMode.VelocityChange);
                prb.AddTorque(Random.insideUnitSphere * 2.5f, ForceMode.VelocityChange);
            }
            if (seg != null) seg.AddForceAtPosition(d * 5f, hit.point, ForceMode.VelocityChange);

            if (headshot && head != null)
            {
                Vector3 hp = head.position + Vector3.up * 0.08f;
                var hj = head.GetComponent<CharacterJoint>(); if (hj != null) Destroy(hj);
                foreach (var c in head.GetComponents<Collider>()) Destroy(c);
                var hrb = head.GetComponent<Rigidbody>(); if (hrb != null) Destroy(hrb);
                foreach (var r in head.GetComponentsInChildren<Renderer>()) r.enabled = false;
                blood.HeadExplosion(hp, d);
                BloodSystem.CloseGoreFlash(hp);
                var torso = transform.Find("Pelvis/Torso");
                if (torso != null)
                {
                    Vector3 neck = head.position;
                    blood.Wound(torso, torso.InverseTransformPoint(neck), 3.5f, 140f);
                    StartCoroutine(DelayedWound(torso, torso.InverseTransformPoint(neck), 3.5f, 6f, 45f));
                }
            }
            else
            {
                blood.Spurt(hit.point, -dir + Vector3.up * 0.3f, 55, 4.5f, 30f, 1.4f);
                blood.Chunks(hit.point, dir, 6);
                blood.ExitSpray(hit.point, dir, 5f);
                var parent = seg != null ? seg.transform : transform;
                blood.Wound(parent, parent.InverseTransformPoint(hit.point), 9f, 40f);
            }

            GunAudio.PlayAt(GunAudio.Splat, transform.position + Vector3.up, 1f, 0.8f, 0.8f);
            StartCoroutine(FallSound());
            blood.Pool(pelvis != null ? pelvis : transform, Random.Range(0.9f, 1.4f), 30f);
            GameManager.Instance?.TryDropAmmo(transform.position);
            StartCoroutine(Freeze());
        }

        IEnumerator DelayedWound(Transform t, Vector3 local, float delay, float seconds, float rate)
        {
            yield return new WaitForSeconds(delay);
            if (t != null) BloodSystem.Instance.Wound(t, local, seconds, rate);
        }

        IEnumerator FallSound()
        {
            yield return new WaitForSeconds(0.6f);
            GunAudio.PlayAt(GunAudio.Thud, transform.position, 1f, Random.Range(0.75f, 0.95f), 0.9f);
        }

        IEnumerator Freeze()
        {
            yield return new WaitForSeconds(16f);
            foreach (var rb in bodies) if (rb != null && rb.gameObject != gameObject) rb.isKinematic = true;
        }
    }
}
