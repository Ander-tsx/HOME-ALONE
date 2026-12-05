using HomeAlone.Combat;
using UnityEngine;

namespace HomeAlone.Enemy
{
    /// <summary>
    /// Slow, heavy, procedural walk for the articulated Santa. Drives the pivots of Pelvis/Torso/Head/ArmL/ArmR/LegL/LegR:
    /// leg swing, counter-swinging arms, torso twist and sag, a lolling head, reaching arms while chasing, hit flinch.
    /// Also plays a looping music-box jingle so you can hear them coming.
    /// </summary>
    [RequireComponent(typeof(Thief))]
    public class SantaAnimator : MonoBehaviour
    {
        Transform pelvis, torso, head, armL, armR, legL, legR;
        Quaternion qTorso, qHead, qArmL, qArmR, qLegL, qLegR;
        Vector3 pelvisBase;
        Thief thief;
        AudioSource music;
        float phase, speed, chase, seed;
        float flinch; Vector3 flinchDir;
        Vector3 lastPos; float yawLag;

        void Awake()
        {
            thief = GetComponent<Thief>();
            pelvis = transform.Find("Pelvis");
            torso = pelvis != null ? pelvis.Find("Torso") : null;
            head = torso != null ? torso.Find("Head") : null;
            armL = torso != null ? torso.Find("ArmL") : null;
            armR = torso != null ? torso.Find("ArmR") : null;
            legL = pelvis != null ? pelvis.Find("LegL") : null;
            legR = pelvis != null ? pelvis.Find("LegR") : null;
            if (torso != null) qTorso = torso.localRotation;
            if (head != null) qHead = head.localRotation;
            if (armL != null) qArmL = armL.localRotation;
            if (armR != null) qArmR = armR.localRotation;
            if (legL != null) qLegL = legL.localRotation;
            if (legR != null) qLegR = legR.localRotation;
            if (pelvis != null) pelvisBase = pelvis.localPosition;
            seed = Random.value * 20f;
            phase = Random.value * 6.28f;
            lastPos = transform.position;

            music = gameObject.AddComponent<AudioSource>();
            music.clip = GunAudio.Jingle;
            music.loop = true;
            music.spatialBlend = 1f;
            music.minDistance = 2f;
            music.maxDistance = 28f;
            music.rolloffMode = AudioRolloffMode.Linear;
            music.volume = 0.65f;
            music.pitch = Random.Range(0.86f, 1.02f);
        }

        void Start() { music.time = Random.value * music.clip.length * 0.9f; music.Play(); }

        public void Flinch(Vector3 dir) { flinch = 1f; flinchDir = dir; }

        void LateUpdate()
        {
            if (thief != null && thief.IsDead) { if (music != null) music.Stop(); enabled = false; return; }
            if (pelvis == null) return;
            float dt = Time.deltaTime;
            float target = thief != null ? thief.Velocity.magnitude : 0f;
            speed = Mathf.Lerp(speed, target, dt * 2.5f);
            float s01 = Mathf.Clamp01(speed / 2.4f);
            chase = Mathf.Lerp(chase, thief != null && thief.IsChasing ? 1f : 0f, dt * 1.5f);
            flinch = Mathf.MoveTowards(flinch, 0f, dt * 1.4f);
            phase += (0.9f + speed * 1.15f) * dt * Mathf.PI;     // slow cadence
            float t = Time.time;

            float legA = Mathf.Lerp(3f, 24f, s01);
            float s = Mathf.Sin(phase);
            if (legL != null) legL.localRotation = qLegL * Quaternion.Euler(-s * legA, 0f, 0f);
            if (legR != null) legR.localRotation = qLegR * Quaternion.Euler(s * legA, 0f, 0f);

            // arms: heavy counter-swing, drifting forward into a reach while chasing
            float armSwing = Mathf.Lerp(2f, 16f, s01);
            float reach = chase * 62f;
            float sag = Mathf.Sin(t * 0.8f + seed) * 2.5f;
            if (armL != null) armL.localRotation = qArmL * Quaternion.Euler(-(reach + s * armSwing * (1f - chase * 0.6f)) + sag, 0f, -3f - chase * 6f);
            if (armR != null) armR.localRotation = qArmR * Quaternion.Euler(-(reach - s * armSwing * (1f - chase * 0.6f)) - sag, 0f, 3f + chase * 6f);

            // torso: sag forward, twist with the stride, sway with each heavy step, hit flinch
            float lean = 5f + 9f * s01 + chase * 6f;
            float twist = Mathf.Sin(phase) * 6f * s01;
            float roll = Mathf.Sin(phase * 1f + 1.2f) * 3.5f * s01;
            Vector3 fl = Vector3.zero;
            if (flinch > 0f)
            {
                Vector3 local = transform.InverseTransformDirection(flinchDir);
                fl = new Vector3(Mathf.Clamp(local.z, -1f, 1f) * 18f * flinch, 0f, -Mathf.Clamp(local.x, -1f, 1f) * 14f * flinch);
            }
            if (torso != null) torso.localRotation = qTorso * Quaternion.Euler(lean + fl.x, twist, roll + fl.z);

            // head: lolls and slowly looks around, snaps toward the player when chasing
            float look = Mathf.Sin(t * 0.55f + seed) * 28f * (1f - chase) ;
            float nod = Mathf.Sin(t * 0.9f + seed * 2f) * 5f + 8f * chase;
            float tilt = Mathf.Sin(t * 0.7f + seed * 3f) * 9f;
            if (head != null) head.localRotation = qHead * Quaternion.Euler(nod - lean * 0.6f, look - twist * 0.6f, tilt);

            // body bob: lowers on each step, never springy
            float bob = -Mathf.Abs(Mathf.Sin(phase)) * 0.045f * s01;
            pelvis.localPosition = pelvisBase + new Vector3(Mathf.Sin(phase) * 0.025f * s01, bob + Mathf.Sin(t * 1.1f + seed) * 0.006f, 0f);
            music.pitch = Mathf.Lerp(music.pitch, 0.92f + chase * 0.12f, dt);
        }
    }
}
