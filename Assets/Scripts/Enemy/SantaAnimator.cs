using HomeAlone.Combat;
using UnityEngine;

namespace HomeAlone.Enemy
{
    /// <summary>
    /// Procedural motion for a static mesh: waddling roll, vertical bob, forward lean while chasing,
    /// a looping music-box jingle you can hear coming, and a menacing idle sway.
    /// Animates the first child ("Model") so the NavMeshAgent root stays untouched.
    /// </summary>
    [RequireComponent(typeof(Thief))]
    public class SantaAnimator : MonoBehaviour
    {
        public Transform model;
        public float waddleDegrees = 7f;
        public float bobHeight = 0.05f;
        public float leanDegrees = 12f;

        Thief thief;
        Vector3 baseLocalPos;
        Quaternion baseLocalRot;
        float phase;
        float speed;
        AudioSource music;
        float seed;

        void Awake()
        {
            thief = GetComponent<Thief>();
            if (model == null && transform.childCount > 0) model = transform.GetChild(0);
            if (model != null) { baseLocalPos = model.localPosition; baseLocalRot = model.localRotation; }
            seed = Random.value * 10f;

            music = gameObject.AddComponent<AudioSource>();
            music.clip = GunAudio.Jingle;
            music.loop = true;
            music.spatialBlend = 1f;
            music.minDistance = 2f;
            music.maxDistance = 30f;
            music.rolloffMode = AudioRolloffMode.Linear;
            music.volume = 0.7f;
            music.pitch = Random.Range(0.9f, 1.12f);
            music.time = Random.value * music.clip.length * 0.9f;
        }

        void OnEnable() { if (music != null && !music.isPlaying) music.Play(); }

        void Start() { music.Play(); }

        void LateUpdate()
        {
            if (model == null) return;
            if (thief != null && thief.IsDead)
            {
                if (music != null) music.Stop();
                enabled = false;
                return;
            }
            float target = thief != null ? thief.Velocity.magnitude : 0f;
            speed = Mathf.Lerp(speed, target, Time.deltaTime * 8f);
            phase += (1.2f + speed * 1.7f) * Time.deltaTime * Mathf.PI;
            float moving = Mathf.Clamp01(speed / 1.2f);
            float chase = thief != null && thief.IsChasing ? 1f : 0f;

            float roll = Mathf.Sin(phase) * waddleDegrees * moving + Mathf.Sin(Time.time * 0.8f + seed) * 1.2f;
            float lean = leanDegrees * Mathf.Clamp01(speed / 4f) + chase * 4f;
            float yaw = Mathf.Sin(phase * 0.5f) * 3f * moving;
            float bob = Mathf.Abs(Mathf.Sin(phase)) * bobHeight * moving + Mathf.Sin(Time.time * 1.3f + seed) * 0.01f;

            model.localPosition = baseLocalPos + new Vector3(Mathf.Sin(phase) * 0.03f * moving, bob, 0f);
            model.localRotation = baseLocalRot * Quaternion.Euler(lean, yaw, roll);
            if (music != null) music.pitch = Mathf.Lerp(music.pitch, 1f + chase * 0.18f + Mathf.Sin(seed) * 0.05f, Time.deltaTime);
        }
    }
}
