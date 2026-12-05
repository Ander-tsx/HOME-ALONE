using HomeAlone.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HomeAlone.Player
{
    /// <summary>
    /// Makes the player camera behave like a chest-mounted body camera:
    /// wide fisheye lens, torso-lag when turning, footstep bob and roll, breathing, recoil kicks,
    /// and small auto-exposure / signal glitches. Runs after the player's own camera code.
    /// </summary>
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(FirstPersonPlayer))]
    public class BodycamCamera : MonoBehaviour
    {
        public float fieldOfView = 96f;
        [Tooltip("How quickly the 'chest' catches up with where the player looks. Lower = more lag.")]
        public float followSpeed = 11f;
        public float chestDrop = 0.16f;
        public float bobAmount = 1f;

        static float kick;
        static float kickTime;

        /// <summary>Camera shake (gunfire, impacts). amplitude is roughly in degrees.</summary>
        public static void Kick(float amplitude)
        {
            kick = Mathf.Max(kick, amplitude);
            kickTime = Time.time;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { kick = 0f; }

        FirstPersonPlayer player;
        CharacterController cc;
        Camera cam;
        Transform root;
        Quaternion smooth;
        bool init;
        float bobT;
        float speedSmooth;
        float strafeRoll;
        Vector3 lastPos;
        Quaternion lastAim;
        float turnRate;

        // exposure / glitch
        ColorAdjustments colorAdj;
        LensDistortion lens;
        ChromaticAberration chroma;
        float nextGlitch;
        float glitchUntil;
        float baseExposure;

        void Awake()
        {
            player = GetComponent<FirstPersonPlayer>();
            cc = GetComponent<CharacterController>();
        }

        void Start()
        {
            root = player.cameraRoot;
            if (root != null) cam = root.GetComponent<Camera>();
            if (cam != null) cam.fieldOfView = fieldOfView;
            var vol = FindAnyObjectByType<Volume>();
            if (vol != null && vol.sharedProfile != null)
            {
                // clone so play mode never edits the asset
                vol.profile.TryGet(out colorAdj);
                vol.profile.TryGet(out lens);
                vol.profile.TryGet(out chroma);
                if (colorAdj != null) baseExposure = colorAdj.postExposure.value;
            }
            nextGlitch = Time.time + Random.Range(6f, 14f);
        }

        void LateUpdate()
        {
            if (root == null) return;

            // undo last frame's positional offsets (the player only rewrites Y)
            var lp = root.localPosition;
            lp.x = 0f; lp.z = 0f;
            root.localPosition = lp;

            Quaternion aim = root.rotation;
            if (!init) { smooth = aim; init = true; lastAim = aim; }
            float dt = Mathf.Max(0.0001f, Time.deltaTime);

            // torso lag
            smooth = Quaternion.Slerp(smooth, aim, 1f - Mathf.Exp(-followSpeed * dt));
            float turn = Quaternion.Angle(lastAim, aim) / dt;
            turnRate = Mathf.Lerp(turnRate, Mathf.Clamp(turn / 180f, 0f, 1f), dt * 6f);
            lastAim = aim;

            // movement
            Vector3 vel = cc != null ? cc.velocity : Vector3.zero;
            Vector3 flat = new Vector3(vel.x, 0f, vel.z);
            float speed = flat.magnitude;
            speedSmooth = Mathf.Lerp(speedSmooth, speed, dt * 8f);
            float stepRate = Mathf.Lerp(1.6f, 2.6f, Mathf.Clamp01(speedSmooth / 4.5f));
            bobT += speedSmooth * stepRate * dt * 2.2f;
            float sp = Mathf.Clamp01(speedSmooth / 2.5f);
            float sprint = Mathf.Clamp01((speedSmooth - 2.8f) / 2f);

            float bobY = Mathf.Abs(Mathf.Sin(bobT)) * 0.035f * (1f + sprint) * sp * bobAmount;
            float bobX = Mathf.Sin(bobT) * 0.018f * (1f + sprint) * sp * bobAmount;
            float breathe = Mathf.Sin(Time.time * 1.6f) * 0.004f + Mathf.Sin(Time.time * 0.7f) * 0.003f;

            float side = Vector3.Dot(flat, transform.right);
            strafeRoll = Mathf.Lerp(strafeRoll, -side * 0.9f, dt * 6f);

            Quaternion sway = Quaternion.Euler(
                Mathf.Sin(bobT * 2f) * 0.9f * sp * bobAmount * (1f + sprint) + Mathf.Sin(Time.time * 1.6f) * 0.15f,
                Mathf.Sin(bobT) * 0.7f * sp * bobAmount * (1f + sprint),
                Mathf.Sin(bobT) * 1.3f * sp * bobAmount + strafeRoll);

            // recoil / hit kicks
            float k = kick * Mathf.Clamp01(1f - (Time.time - kickTime) * 6f);
            kick = Mathf.MoveTowards(kick, 0f, dt * 12f);
            Quaternion shake = Quaternion.identity;
            if (k > 0.001f) shake = Quaternion.Euler(-k * Random.Range(0.4f, 1f), Random.Range(-k, k) * 0.5f, Random.Range(-k, k) * 0.7f);

            root.rotation = smooth * sway * shake;
            root.position += root.right * bobX + Vector3.up * (bobY - chestDrop * 0.15f + breathe);

            UpdateLens(dt, k);
        }

        void UpdateLens(float dt, float k)
        {
            if (cam != null) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fieldOfView + turnRate * 2f - k * 4f, dt * 6f);
            if (colorAdj == null || lens == null || chroma == null) return;

            // auto-exposure "hunting": slow drift + small random flicker
            float flick = (Mathf.PerlinNoise(Time.time * 0.9f, 3.1f) - 0.5f) * 0.35f;
            colorAdj.postExposure.value = baseExposure + flick;

            // signal glitch
            if (Time.time >= nextGlitch)
            {
                glitchUntil = Time.time + Random.Range(0.08f, 0.22f);
                nextGlitch = Time.time + Random.Range(7f, 18f);
            }
            bool glitch = Time.time < glitchUntil;
            if (chroma != null) chroma.intensity.value = glitch ? 0.9f : 0.28f + turnRate * 0.25f;
            if (lens != null) lens.intensity.value = glitch ? -0.6f : -0.34f - turnRate * 0.06f;
        }

        public static bool GlitchActive => false;
    }
}
