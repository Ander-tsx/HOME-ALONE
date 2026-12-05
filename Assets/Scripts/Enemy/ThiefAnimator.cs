using UnityEngine;

namespace HomeAlone.Enemy
{
    /// <summary>
    /// Procedural animation for the (T-posed) Mixamo-rigged thief: arms down, a walk/run cycle driven by the agent speed,
    /// idle breathing and a hit flinch. Bone axes were measured on the model (see comments).
    /// </summary>
    [RequireComponent(typeof(Thief))]
    public class ThiefAnimator : MonoBehaviour
    {
        public float strideRate = 2.6f;   // cycles per metre/second of speed
        public float armDrop = 68f;

        class B
        {
            public Transform t;
            public Quaternion rest;
        }

        B hips, spine, spine1, spine2, neck, head;
        B lArm, rArm, lFore, rFore, lUp, rUp, lLeg, rLeg, lFoot, rFoot;
        float phase;
        float flinch;
        float smoothSpeed;
        Thief thief;

        void Awake()
        {
            thief = GetComponent<Thief>();
            Bind();
            var an = GetComponentInChildren<Animator>();
            if (an != null) an.enabled = false;
        }

        void Bind()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                int c = n.IndexOf(':');
                if (c < 0) continue;
                n = n.Substring(c + 1);
                int u = n.LastIndexOf('_');
                if (u > 0 && u < n.Length - 1 && char.IsDigit(n[u + 1])) n = n.Substring(0, u);
                var b = new B { t = t, rest = t.localRotation };
                switch (n)
                {
                    case "Hips": hips = b; break;
                    case "Spine": spine = b; break;
                    case "Spine1": spine1 = b; break;
                    case "Spine2": spine2 = b; break;
                    case "Neck": neck = b; break;
                    case "Head": head = b; break;
                    case "LeftArm": lArm = b; break;
                    case "RightArm": rArm = b; break;
                    case "LeftForeArm": lFore = b; break;
                    case "RightForeArm": rFore = b; break;
                    case "LeftUpLeg": lUp = b; break;
                    case "RightUpLeg": rUp = b; break;
                    case "LeftLeg": lLeg = b; break;
                    case "RightLeg": rLeg = b; break;
                    case "LeftFoot": lFoot = b; break;
                    case "RightFoot": rFoot = b; break;
                }
            }
        }

        public void Flinch() { flinch = 1f; }

        void LateUpdate()
        {
            float speed = thief != null ? thief.Velocity.magnitude : 0f;
            smoothSpeed = Mathf.Lerp(smoothSpeed, speed, Time.deltaTime * 8f);
            phase += smoothSpeed * strideRate * Time.deltaTime * Mathf.PI * 2f * 0.5f;
            if (flinch > 0f) flinch = Mathf.MoveTowards(flinch, 0f, Time.deltaTime * 4f);
            Pose(phase, Mathf.Clamp01(smoothSpeed / 4.2f), thief != null && thief.IsChasing);
        }

        static void Set(B b, Vector3 euler)
        {
            if (b != null && b.t != null) b.t.localRotation = b.rest * Quaternion.Euler(euler);
        }

        /// <summary>Apply a pose. phase in radians, speed01 0 (idle) .. 1 (full run).</summary>
        public void Pose(float ph, float speed01, bool aggressive)
        {
            if (hips == null) return;
            float amp = Mathf.Lerp(18f, 42f, speed01) * Mathf.Clamp01(speed01 * 6f);
            float s = Mathf.Sin(ph);
            float s2 = Mathf.Sin(ph + Mathf.PI);
            float breathe = Mathf.Sin(Time.time * 1.7f) * 1.2f;

            // Legs: local +X swings forward (both legs). Knees bend with -X.
            Set(lUp, new Vector3(s * amp, 0f, 0f));
            Set(rUp, new Vector3(s2 * amp, 0f, 0f));
            float kneeL = Mathf.Max(0f, Mathf.Cos(ph)) * amp * 1.5f;
            float kneeR = Mathf.Max(0f, Mathf.Cos(ph + Mathf.PI)) * amp * 1.5f;
            Set(lLeg, new Vector3(-kneeL, 0f, 0f));
            Set(rLeg, new Vector3(-kneeR, 0f, 0f));
            Set(lFoot, new Vector3(kneeL * 0.3f, 0f, 0f));
            Set(rFoot, new Vector3(kneeR * 0.3f, 0f, 0f));

            // Arms: local +X lowers both arms from the T-pose; local Z swings them (left -Z = forward, right +Z = forward)
            float armSwing = amp * 0.9f;
            float raise = aggressive ? 25f : 0f;
            Set(lArm, new Vector3(armDrop, 0f, -(s2 * armSwing) - raise));
            Set(rArm, new Vector3(armDrop, 0f, (s * armSwing) + raise));
            float elbow = Mathf.Lerp(12f, 55f, speed01) + (aggressive ? 25f : 0f);
            Set(lFore, new Vector3(0f, 0f, -elbow));
            Set(rFore, new Vector3(0f, 0f, elbow));

            // Torso: lean forward with speed, counter-twist, breathing, flinch.
            float lean = Mathf.Lerp(2f, 14f, speed01) + flinch * -18f;
            Set(hips, new Vector3(0f, s * amp * 0.25f, 0f));
            Set(spine, new Vector3(lean * 0.4f + breathe * 0.3f, -s * amp * 0.2f, 0f));
            Set(spine1, new Vector3(lean * 0.3f + breathe * 0.3f, 0f, 0f));
            Set(spine2, new Vector3(lean * 0.3f + breathe * 0.4f, 0f, 0f));
            Set(neck, new Vector3(-lean * 0.3f, 0f, 0f));
            Set(head, new Vector3(-lean * 0.2f + flinch * 12f, 0f, 0f));
        }
    }
}
