using HomeAlone.Core;
using HomeAlone.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HomeAlone.Combat
{
    /// <summary>
    /// The hidden submachine gun. Once found it appears low and to the right of the view (hip fire):
    /// full-auto hitscan, loud procedural gunshot, muzzle flash, recoil, ejected brass, reload.
    /// </summary>
    [RequireComponent(typeof(FirstPersonPlayer))]
    public class PlayerGun : MonoBehaviour
    {
        [Header("Weapon")]
        public int magSize = 30;
        public int reserve = 120;
        public float fireInterval = 0.12f;
        public float damage = 34f;
        public float spreadDegrees = 1.6f;
        public float range = 70f;
        public float reloadSeconds = 1.5f;

        [Header("Hip-fire view model")]
        public Vector3 hipPosition = new Vector3(0.2f, -0.2f, 0.5f);
        public Vector3 hipEuler = new Vector3(0f, -4f, 0f);
        public Vector3 modelEuler = new Vector3(-90f, 0f, 0f);

        public void AddAmmo(int rounds) { reserve += rounds; }

        public bool Has { get; private set; }
        public int Mag { get; private set; }
        public int Reserve => reserve;
        public bool Reloading => reloadT > 0f;
        public int ShotsFired { get; private set; }

        static Material shellMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { shellMat = null; }

        FirstPersonPlayer player;
        Transform cam;
        Transform viewRoot, model, muzzle;
        Light flashLight;
        GameObject flashQuad;
        Material flashMat;
        AudioSource audioSrc;

        float nextShot, flashT, reloadT, kick, kickVel;
        Vector3 muzzleLocal;
        Mesh quadMesh;
        int shotIndex;
        int mask;

        void Awake()
        {
            player = GetComponent<FirstPersonPlayer>();
            cam = player.cameraRoot;
            mask = BloodSystem.SurfaceMask;
            audioSrc = gameObject.AddComponent<AudioSource>();
            audioSrc.spatialBlend = 0f;
            audioSrc.playOnAwake = false;
            audioSrc.volume = 1f;
        }

        AnimatedViewModel animated;
        [Header("Animated arms model (optional)")]
        public Vector3 animatedOffset = new Vector3(0.24f, -0.23f, 0.02f);
        public Vector3 animatedEuler = new Vector3(1f, -4f, 0f);
        public float animatedScale = 0.42f;

        public void Acquire(GameObject modelPrefab, AnimationClip viewClip = null)
        {
            if (Has || modelPrefab == null || cam == null) return;
            Has = true;
            Mag = magSize;

            viewRoot = new GameObject("GunView").transform;
            viewRoot.SetParent(cam, false);
            viewRoot.localPosition = hipPosition;
            viewRoot.localRotation = Quaternion.Euler(hipEuler);

            model = Instantiate(modelPrefab).transform;
            model.name = "MP5_View";
            model.SetParent(viewRoot, false);
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.Euler(modelEuler);
            foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
            bool isAnimated = viewClip != null && model.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
            if (!isAnimated) FixMaterials(model.gameObject);
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            if (isAnimated)
            {
                viewRoot.localPosition = Vector3.zero;
                model.localPosition = animatedOffset;
                model.localRotation = Quaternion.Euler(animatedEuler);
                model.localScale = Vector3.one * animatedScale;
                animated = model.gameObject.AddComponent<AnimatedViewModel>();
                animated.Init(viewClip);
                FindMuzzle();
            }
            else OrientModel();
            BuildFlash();
        }

        /// <summary>The gun's glTF has a white emissive factor with a non-emissive map, which renders it glowing cyan.</summary>
        public static void FixMaterials(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
                foreach (var m in r.materials)
                {
                    if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", Color.black);
                    if (m.HasProperty("emissiveTexture")) m.SetTexture("emissiveTexture", null);
                }
        }

        void FindMuzzle()
        {
            // furthest point along the gun's forward axis, measured in the view root's space, using each mesh's own (oriented) bounds
            float maxZ = float.MinValue; Vector3 acc = Vector3.zero; int cnt = 0; float yAcc = 0f;
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.name.StartsWith("base")) continue;
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var lb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 v = viewRoot.InverseTransformPoint(r.transform.TransformPoint(c));
                    if (v.z > maxZ) maxZ = v.z;
                    acc.x += v.x; yAcc += v.y; cnt++;
                }
            }
            if (cnt == 0) { muzzleLocal = new Vector3(0.12f, -0.12f, 0.75f); return; }
            muzzleLocal = new Vector3(acc.x / cnt, yAcc / cnt + 0.025f, maxZ + 0.03f);
        }

        /// <summary>Make the muzzle point forward and find where it is.</summary>
        void OrientModel()
        {
            var rs = model.GetComponentsInChildren<Renderer>();
            Bounds all = new Bounds(); bool f = true;
            foreach (var r in rs) { if (f) { all = r.bounds; f = false; } else all.Encapsulate(r.bounds); }
            Bounds barrel = all; bool hasBarrel = false;
            foreach (var r in rs) if (r.name.StartsWith("Barrel")) { barrel = r.bounds; hasBarrel = true; }

            // Along the view's forward axis, the barrel centre sits on the muzzle side of the whole gun.
            Vector3 fwd = viewRoot.forward;
            float side = hasBarrel ? Vector3.Dot(barrel.center - all.center, fwd) : 1f;
            if (side < 0f) model.Rotate(0f, 180f, 0f, Space.Self);

            // Recompute after the flip and centre the gun so the grip area sits at the view anchor.
            f = true;
            foreach (var r in rs) { if (f) { all = r.bounds; f = false; } else all.Encapsulate(r.bounds); }
            model.position += viewRoot.position - all.center + viewRoot.forward * 0.02f;

            f = true;
            foreach (var r in rs) { if (f) { all = r.bounds; f = false; } else all.Encapsulate(r.bounds); }
            Vector3 tip = all.center + viewRoot.forward * (Vector3.Dot(all.extents, new Vector3(Mathf.Abs(viewRoot.forward.x), Mathf.Abs(viewRoot.forward.y), Mathf.Abs(viewRoot.forward.z))));
            muzzleLocal = viewRoot.InverseTransformPoint(tip);
        }

        Light flashlight;
        public bool FlashlightOn => flashlight != null && flashlight.enabled;

        void BuildFlashlight()
        {
            var go = new GameObject("Flashlight");
            go.transform.SetParent(viewRoot, false);
            go.transform.localPosition = muzzleLocal + new Vector3(0.0f, 0.06f, -0.15f);
            go.transform.localRotation = Quaternion.identity;
            flashlight = go.AddComponent<Light>();
            flashlight.type = LightType.Spot;
            flashlight.color = new Color(1f, 0.96f, 0.86f);
            flashlight.intensity = 38f;
            flashlight.range = 32f;
            flashlight.spotAngle = 72f;
            flashlight.innerSpotAngle = 30f;
            flashlight.shadows = Application.platform == RuntimePlatform.WebGLPlayer ? LightShadows.None : LightShadows.Soft;
            flashlight.shadowStrength = 0.9f;
        }

        void BuildFlash()
        {
            BuildFlashlight();
            // soft fill so the (dark) weapon never disappears into a dark room
            var fillGo = new GameObject("GunFill");
            fillGo.transform.SetParent(viewRoot, false);
            fillGo.transform.localPosition = new Vector3(-0.1f, 0.25f, -0.25f);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.color = new Color(1f, 0.95f, 0.88f);
            fill.intensity = 0.9f;
            fill.range = 1.8f;
            fill.shadows = LightShadows.None;

            var lightGo = new GameObject("MuzzleLight");
            lightGo.transform.SetParent(viewRoot, false);
            lightGo.transform.localPosition = muzzleLocal + new Vector3(0f, 0.02f, 0.15f);
            flashLight = lightGo.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = new Color(1f, 0.72f, 0.38f);
            flashLight.intensity = 9f;
            flashLight.range = 12f;
            flashLight.shadows = LightShadows.None;
            flashLight.enabled = false;

            var tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quadMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);

            flashMat = BloodSystem.Template("UnlitTransparent", "Universal Render Pipeline/Unlit");
            flashMat.SetFloat("_Surface", 1f);
            flashMat.SetFloat("_Blend", 0f);
            flashMat.SetFloat("_SrcBlend", 5f);
            flashMat.SetFloat("_DstBlend", 10f);
            flashMat.SetFloat("_ZWrite", 0f);
            flashMat.SetFloat("_Cull", 0f);
            flashMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            flashMat.renderQueue = 3500;
            flashMat.SetTexture("_BaseMap", MakeFlashTexture());
            flashMat.SetColor("_BaseColor", Color.white);

            flashQuad = new GameObject("MuzzleFlash");
            flashQuad.transform.SetParent(viewRoot, false);
            flashQuad.transform.localPosition = muzzleLocal + new Vector3(0f, 0f, 0.07f);
            flashQuad.transform.localScale = Vector3.one * 0.32f;
            flashQuad.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            var mr = flashQuad.AddComponent<MeshRenderer>();
            mr.sharedMaterial = flashMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flashQuad.SetActive(false);
        }

        static Texture2D MakeFlashTexture()
        {
            const int N = 128;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Atan2(v, u);
                    float star = 0.35f + 0.65f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 2.5f)), 3f);
                    float k = Mathf.Clamp01(1f - d / star);
                    float core = Mathf.Clamp01(1f - d / 0.28f);
                    px[y * N + x] = new Color(1f, Mathf.Lerp(0.65f, 1f, core), Mathf.Lerp(0.25f, 0.9f, core), Mathf.Clamp01(k * 1.6f));
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        void Update()
        {
            if (!Has) return;
            var gm = GameManager.Instance;
            bool playing = gm != null && (gm.State == GameState.Prep || gm.State == GameState.Raid);
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            // spring recoil
            kickVel += (-kick * 220f - kickVel * 18f) * Time.deltaTime;
            kick += kickVel * Time.deltaTime;

            bool visible = playing && !player.IsHidden;
            if (viewRoot != null) viewRoot.gameObject.SetActive(visible || gm == null);

            if (flashT > 0f)
            {
                flashT -= Time.deltaTime;
                if (flashT <= 0f)
                {
                    if (flashLight != null) flashLight.enabled = false;
                    if (flashQuad != null) flashQuad.SetActive(false);
                }
            }

            if (reloadT > 0f)
            {
                reloadT -= Time.deltaTime;
                if (reloadT <= 0f) FinishReload();
            }

            UpdateViewPose();

            if (!visible || kb == null || mouse == null) return;
            if (kb.rKey.wasPressedThisFrame) StartReload();
            if (kb.fKey.wasPressedThisFrame && flashlight != null) flashlight.enabled = !flashlight.enabled;

            if (mouse.leftButton.isPressed && Cursor.lockState == CursorLockMode.Locked && Time.time >= nextShot && reloadT <= 0f)
            {
                if (Mag > 0) Fire();
                else if (mouse.leftButton.wasPressedThisFrame)
                {
                    GunAudio.PlayAt(GunAudio.Click, transform.position, 0.8f, 1f, 0f);
                    nextShot = Time.time + 0.25f;
                    StartReload();
                }
            }
        }

        float pullSmooth, pullVel;

        void UpdateViewPose()
        {
            if (viewRoot == null) return;
            // retract near walls
            float pullTarget = 0f;
            if (Physics.SphereCast(cam.position, 0.12f, cam.forward, out RaycastHit wall, 0.9f, mask, QueryTriggerInteraction.Ignore))
                pullTarget = Mathf.Clamp(0.9f - wall.distance, 0f, 0.35f);
            pullSmooth = Mathf.SmoothDamp(pullSmooth, pullTarget, ref pullVel, 0.18f);
            float pull = pullSmooth;

            float t = Time.time;
            Vector3 bob = new Vector3(Mathf.Sin(t * 1.3f) * 0.002f, Mathf.Sin(t * 2.1f) * 0.003f, 0f);
            Vector3 basePos = animated != null ? Vector3.zero : hipPosition;
            Vector3 pos = basePos + bob + new Vector3(0f, 0f, -kick * 0.08f - pull) + new Vector3(0f, pull * 0.2f, 0f);
            Quaternion rot = Quaternion.Euler((animated != null ? Vector3.zero : hipEuler) + new Vector3(-kick * 7f - pull * 40f, 0f, kick * 2f));

            if (reloadT > 0f && animated == null)
            {
                float k = 1f - reloadT / reloadSeconds;
                float dip = Mathf.Sin(k * Mathf.PI);
                pos += new Vector3(-0.05f * dip, -0.22f * dip, 0f);
                rot *= Quaternion.Euler(35f * dip, 0f, -25f * dip);
            }

            viewRoot.localPosition = Vector3.Lerp(viewRoot.localPosition, pos, Time.deltaTime * 30f);
            viewRoot.localRotation = Quaternion.Slerp(viewRoot.localRotation, rot, Time.deltaTime * 30f);
        }

        void StartReload()
        {
            if (reloadT > 0f || Mag >= magSize || reserve <= 0) return;
            reloadT = reloadSeconds;
            if (animated != null) animated.PlayReload(reloadSeconds);
        }

        void FinishReload()
        {
            int take = Mathf.Min(magSize - Mag, reserve);
            Mag += take;
            reserve -= take;
        }

        void Fire()
        {
            nextShot = Time.time + fireInterval;
            Mag--;
            ShotsFired++;

            var clip = GunAudio.Shot(shotIndex++);
            audioSrc.pitch = Random.Range(0.96f, 1.04f);
            audioSrc.PlayOneShot(clip, 1f);
            NoiseSystem.Emit(transform.position, 70f);

            kickVel += 3.2f;
            BodycamCamera.Kick(0.55f);
            flashT = 0.045f;
            if (flashLight != null) flashLight.enabled = true;
            if (flashQuad != null)
            {
                flashQuad.SetActive(true);
                flashQuad.transform.localRotation = Quaternion.Euler(0f, 0f, Random.value * 360f);
                flashQuad.transform.localScale = Vector3.one * Random.Range(0.26f, 0.4f);
            }
            EjectShell();

            Vector3 dir = cam.forward;
            dir = Quaternion.AngleAxis(Random.Range(0f, 360f), cam.forward) * Quaternion.AngleAxis(Random.Range(0f, spreadDegrees), cam.right) * dir;
            if (Physics.Raycast(cam.position, dir, out RaycastHit hit, range, ~((1 << 2) | NavProxyMask()), QueryTriggerInteraction.Ignore))
            {
                var body = hit.collider.GetComponentInParent<IShootable>();
                if (body != null) body.Hit(damage, hit, dir);
                else
                {
                    if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                        hit.rigidbody.AddForceAtPosition(dir * 6f, hit.point, ForceMode.Impulse);
                    BulletImpact(hit);
                }
            }
        }

        static int NavProxyMask()
        {
            int l = LayerMask.NameToLayer("NavProxy");
            return l >= 0 ? 1 << l : 0;
        }

        void BulletImpact(RaycastHit hit)
        {
            BloodSystem.Instance.Impact(hit.point, hit.normal, BloodSystem.MovingParent(hit.collider));
        }

        void EjectShell()
        {
            if (viewRoot == null) return;
            var s = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            s.name = "Shell";
            s.transform.position = viewRoot.TransformPoint(muzzleLocal * 0.35f + new Vector3(0.02f, 0.03f, 0f));
            s.transform.rotation = viewRoot.rotation * Quaternion.Euler(90f, 0f, 0f);
            s.transform.localScale = new Vector3(0.009f, 0.0095f, 0.009f);
            var rend = s.GetComponent<Renderer>();
            if (shellMat == null)
            {
                shellMat = BloodSystem.Template("LitOpaque", "Universal Render Pipeline/Lit");
                shellMat.SetColor("_BaseColor", new Color(0.85f, 0.65f, 0.2f));
                shellMat.SetFloat("_Metallic", 0.9f);
                shellMat.SetFloat("_Smoothness", 0.7f);
            }
            var m = shellMat;
            rend.sharedMaterial = m;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            int thief = LayerMask.NameToLayer("Thief");
            var rb = s.AddComponent<Rigidbody>();
            rb.mass = 0.01f;
            rb.AddForce(cam.right * Random.Range(1.5f, 2.5f) + cam.up * Random.Range(1f, 2f) + cam.forward * Random.Range(-0.3f, 0.3f), ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * 30f);
            Destroy(s, 6f);
        }
    }
}
