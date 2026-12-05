using HomeAlone.Player;
using UnityEngine;

namespace HomeAlone.Core
{
    /// <summary>
    /// Takes over the player camera during the intro so the van's arrival is shown, not told:
    /// a settled look out the window, a smooth pan that tracks the van, a slow push-in, then a blend back to player control.
    /// Also provides a global screen shake.
    /// </summary>
    public class CameraDirector : MonoBehaviour
    {
        public FirstPersonPlayer player;
        public Camera cam;
        public Transform vanTarget;
        public float blendBackSeconds = 1.4f;
        public float pushInFov = 18f;

        static float shakeAmp;
        static float shakeTime;

        [Tooltip("World position the camera leans out to during the intro (just outside the window).")]
        public Vector3 peekPoint = new Vector3(-4.34f, 4.5f, -6.55f);

        Vector3 baseLocalPos;
        float peekWeight;
        float baseFov;
        float weight;
        Quaternion lastCinematic;
        Quaternion startLook;
        bool started;

        public static void Shake(float amplitude, float seconds)
        {
            HomeAlone.Player.BodycamCamera.Kick(amplitude * 8f);
            shakeAmp = Mathf.Max(shakeAmp, amplitude);
            shakeTime = Mathf.Max(shakeTime, seconds);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { shakeAmp = 0f; shakeTime = 0f; }

        void Start()
        {
            if (cam != null) baseFov = cam.fieldOfView;
        }

        /// <summary>0 = player control, 1 = fully cinematic.</summary>
        public float Weight => weight;

        void LateUpdate()
        {
            if (cam == null || player == null) return;
            var gm = GameManager.Instance;
            if (gm == null) return;

            Quaternion playerLook = player.transform.rotation * Quaternion.Euler(player.Pitch, 0f, 0f);
            Quaternion result = playerLook;

            if (gm.State == GameState.Intro)
            {
                if (!started)
                {
                    started = true;
                    startLook = playerLook;
                }
                float t = 1f - Mathf.Clamp01(gm.TimeLeft / Mathf.Max(0.01f, gm.introSeconds));

                // Lean out of the window so the van is actually visible, then pull back in.
                float peek = Smooth(0.08f, 0.3f, t) * (1f - Smooth(0.88f, 1f, t));
                if (peek <= 0.0001f) baseLocalPos = cam.transform.localPosition;
                else cam.transform.position = Vector3.Lerp(cam.transform.parent != null ? cam.transform.parent.TransformPoint(baseLocalPos) : baseLocalPos, peekPoint, peek);
                peekWeight = peek;

                Quaternion cine = playerLook;
                if (vanTarget != null)
                {
                    Vector3 to = (vanTarget.position + Vector3.up * 0.9f) - cam.transform.position;
                    Quaternion onVan = Quaternion.LookRotation(to);
                    float follow = Smooth(0.12f, 0.4f, t);
                    cine = Quaternion.Slerp(startLook, onVan, follow);
                }
                // subtle handheld sway
                float n1 = (Mathf.PerlinNoise(Time.time * 0.6f, 0.3f) - 0.5f) * 0.9f;
                float n2 = (Mathf.PerlinNoise(0.7f, Time.time * 0.5f) - 0.5f) * 0.9f;
                cine *= Quaternion.Euler(n1, n2, 0f);
                cam.fieldOfView = Mathf.Lerp(baseFov, baseFov - pushInFov, Smooth(0.5f, 1f, t));
                weight = 1f;
                lastCinematic = cine;
                result = cine;
            }
            else if (peekWeight > 0f)
            {
                peekWeight = 0f;
                cam.transform.localPosition = baseLocalPos;
            }

            if (gm.State == GameState.Intro) { }
            else if (weight > 0f)
            {
                weight = Mathf.MoveTowards(weight, 0f, Time.deltaTime / blendBackSeconds);
                float k = Smooth(0f, 1f, weight);
                result = Quaternion.Slerp(playerLook, lastCinematic, k);
                cam.fieldOfView = Mathf.Lerp(baseFov, baseFov - pushInFov, k);
            }
            else
            {
                cam.fieldOfView = baseFov;
            }

            if (shakeTime > 0f)
            {
                shakeTime -= Time.deltaTime;
                float a = shakeAmp * Mathf.Clamp01(shakeTime * 2f) * 6f;
                result *= Quaternion.Euler(Random.Range(-a, a), Random.Range(-a, a), Random.Range(-a, a) * 0.5f);
                if (shakeTime <= 0f) shakeAmp = 0f;
            }

            cam.transform.rotation = result;
        }

        static float Smooth(float a, float b, float t)
        {
            float x = Mathf.Clamp01((t - a) / Mathf.Max(0.0001f, b - a));
            return x * x * (3f - 2f * x);
        }
    }
}
