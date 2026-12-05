using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HomeAlone.Combat
{
    /// <summary>
    /// Blood and gore effects: surface splatter decals (lit quads), droplet particles that stain what they hit,
    /// radial explosion splatter, flying gibs and expanding pools under corpses.
    /// </summary>
    public class BloodSystem : MonoBehaviour
    {
        static BloodSystem instance;
        public static BloodSystem Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("BloodSystem");
                    instance = go.AddComponent<BloodSystem>();
                }
                return instance;
            }
        }

        const int MaxDecals = 420;

        readonly Queue<GameObject> decals = new Queue<GameObject>();
        Material[] splatMats;
        Material poolMat;
        Material dropMat;
        Material fleshMat, boneMat;
        Mesh quad;
        int rayMask;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        public static int SurfaceMask
        {
            get
            {
                int m = ~0;
                int proxy = LayerMask.NameToLayer("NavProxy");
                if (proxy >= 0) m &= ~(1 << proxy);
                int thief = LayerMask.NameToLayer("Thief");
                if (thief >= 0) m &= ~(1 << thief);
                m &= ~(1 << 2); // Ignore Raycast
                return m;
            }
        }

        void Awake()
        {
            instance = this;
            rayMask = SurfaceMask;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
            BuildMaterials();
        }

        /// <summary>0..1 red flash on the player's screen after gore close to the camera.</summary>
        public static float ScreenBlood;

        public static void CloseGoreFlash(Vector3 at)
        {
            var cam = Camera.main;
            if (cam == null) return;
            float d = Vector3.Distance(cam.transform.position, at);
            // blood never lands on the player's lens (the screen overlay was removed on purpose)
        }

        void Update()
        {
            if (ScreenBlood > 0f) ScreenBlood = Mathf.MoveTowards(ScreenBlood, 0f, Time.deltaTime * 0.25f);
        }

        // ---------- materials / textures ----------

        /// <summary>Runtime materials are cloned from assets in Resources so their shader variants survive build stripping.</summary>
        public static Material Template(string name, string fallbackShader)
        {
            var m = Resources.Load<Material>("Runtime/" + name);
            if (m != null) return new Material(m);
            return new Material(Shader.Find(fallbackShader));
        }

        static Material NewTransparent(Texture2D tex, float smoothness, Color? emission = null)
        {
            var m = Template("LitTransparent", "Universal Render Pipeline/Lit");
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", 5f);
            m.SetFloat("_DstBlend", 10f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            m.SetColor("_EmissionColor", emission ?? Color.black);
            return m;
        }

        void BuildMaterials()
        {
            splatMats = new Material[5];
            for (int i = 0; i < splatMats.Length; i++)
                splatMats[i] = NewTransparent(MakeSplatTexture(1000 + i * 31, i), 0.3f, new Color(0.10f, 0f, 0.003f));
            poolMat = NewTransparent(MakeBlobTexture(77), 0.45f, new Color(0.06f, 0f, 0.002f));

            dropMat = Template("ParticleUnlitTransparent", "Universal Render Pipeline/Particles/Unlit");
            dropMat.SetFloat("_Surface", 1f);
            dropMat.SetFloat("_Blend", 0f);
            dropMat.SetFloat("_SrcBlend", 5f);
            dropMat.SetFloat("_DstBlend", 10f);
            dropMat.SetFloat("_ZWrite", 0f);
            dropMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            dropMat.renderQueue = 3000;
            dropMat.SetTexture("_BaseMap", MakeBlobTexture(5, 0.9f, true));
            dropMat.SetColor("_BaseColor", new Color(0.75f, 0.03f, 0.05f, 1f));

            fleshMat = Template("LitOpaque", "Universal Render Pipeline/Lit"); fleshMat.SetColor("_BaseColor", new Color(0.55f, 0.08f, 0.1f)); fleshMat.SetFloat("_Smoothness", 0.8f);
            boneMat = Template("LitOpaque", "Universal Render Pipeline/Lit"); boneMat.SetColor("_BaseColor", new Color(0.82f, 0.78f, 0.66f)); boneMat.SetFloat("_Smoothness", 0.3f);
        }

        static Texture2D MakeBlobTexture(int seed, float hardness = 0.55f, bool white = false)
        {
            const int N = 64;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((1f - d) / (1f - hardness));
                    float shade = Mathf.Lerp(0.55f, 1f, d);
                    px[y * N + x] = white ? new Color(1f, 1f, 1f, a) : new Color(0.55f * shade, 0.012f * shade, 0.02f * shade, a * 0.95f);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>Irregular splat: noisy main blob, satellite droplets, and (for some variants) a drip streak.</summary>
        static Texture2D MakeSplatTexture(int seed, int variant)
        {
            const int N = 128;
            var rng = new System.Random(seed);
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            float[] lobeAmp = new float[7], lobePhase = new float[7];
            for (int i = 0; i < 7; i++) { lobeAmp[i] = (float)rng.NextDouble() * 0.12f; lobePhase[i] = (float)rng.NextDouble() * 6.28f; }
            int drops = 9 + variant * 2;
            var dp = new Vector3[drops];
            for (int i = 0; i < drops; i++)
            {
                float ang = (float)rng.NextDouble() * 6.28f;
                float dist = 0.35f + (float)rng.NextDouble() * 0.55f;
                dp[i] = new Vector3(Mathf.Cos(ang) * dist, Mathf.Sin(ang) * dist, 0.02f + (float)rng.NextDouble() * 0.06f);
            }
            float mainR = 0.3f + variant * 0.03f;
            bool streak = variant % 2 == 1;
            float streakX = ((float)rng.NextDouble() - 0.5f) * 0.3f;
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float ang = Mathf.Atan2(v, u);
                    float r = mainR;
                    for (int k = 0; k < 7; k++) r += lobeAmp[k] * Mathf.Sin(ang * (k + 2) + lobePhase[k]) * 0.5f;
                    float a = Mathf.Clamp01((r - d) / 0.05f);
                    for (int k = 0; k < drops; k++)
                    {
                        float dd = Mathf.Sqrt((u - dp[k].x) * (u - dp[k].x) + (v - dp[k].y) * (v - dp[k].y));
                        a = Mathf.Max(a, Mathf.Clamp01((dp[k].z - dd) / 0.015f));
                    }
                    if (streak)
                    {
                        float sx = Mathf.Abs(u - streakX);
                        float width = Mathf.Lerp(0.07f, 0.02f, Mathf.Clamp01((-v + 0.2f) / 1.1f));
                        if (v < 0.1f) a = Mathf.Max(a, Mathf.Clamp01((width - sx) / 0.02f) * Mathf.Clamp01((v + 0.95f) / 0.1f));
                    }
                    float shade = Mathf.Lerp(0.7f, 1.25f, Mathf.Clamp01(d * 1.4f));
                    px[y * N + x] = new Color(0.62f * shade, 0.015f * shade, 0.02f * shade, a * 0.96f);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        // ---------- decals ----------

        public GameObject Splat(Vector3 point, Vector3 normal, float size, Transform parent = null)
        {
            if (splatMats == null || TooCloseToPlayer(point)) return null;
            var go = new GameObject("BloodDecal");
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = splatMats[Random.Range(0, splatMats.Length)];
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.transform.position = point + normal * (0.006f + Random.value * 0.006f);
            go.transform.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.value * 360f);
            go.transform.localScale = new Vector3(size, size, 1f);
            if (parent != null) go.transform.SetParent(parent, true);
            decals.Enqueue(go);
            while (decals.Count > MaxDecals)
            {
                var old = decals.Dequeue();
                if (old != null) Destroy(old);
            }
            return go;
        }

        /// <summary>Decals on things that can move must follow them, or they float in mid-air.</summary>
        static Transform camT;
        static bool TooCloseToPlayer(Vector3 p)
        {
            if (camT == null) { var c = Camera.main; if (c != null) camT = c.transform; }
            if (camT == null) return false;
            return (p - camT.position).sqrMagnitude < 1.6f * 1.6f;
        }

        public static Transform MovingParent(Collider c)
        {
            if (c == null) return null;
            if (c.attachedRigidbody != null) return c.transform;
            return c.gameObject.isStatic ? null : c.transform;
        }

        /// <summary>Flying chunks of flesh that splatter and stain what they land on.</summary>
        public void Chunks(Vector3 pos, Vector3 dir, int count)
        {
            Spurt(pos, dir.sqrMagnitude > 0.001f ? dir : Vector3.up, count * 9, 3.2f, 55f, 1.2f);
        }

        /// <summary>Stain the surface hit by a ray, if any.</summary>
        public bool SplatRay(Vector3 origin, Vector3 dir, float maxDist, float size)
        {
            if (Physics.Raycast(origin, dir, out RaycastHit hit, maxDist, rayMask, QueryTriggerInteraction.Ignore))
            {
                Splat(hit.point, hit.normal, size, MovingParent(hit.collider));
                return true;
            }
            return false;
        }

        /// <summary>Spray of blood along a direction (exit wound): decals on whatever is behind.</summary>
        public void ExitSpray(Vector3 origin, Vector3 dir, float range = 5f)
        {
            SplatRay(origin, dir, range, Random.Range(0.55f, 1.0f));
            for (int i = 0; i < 4; i++)
            {
                Vector3 d = (dir + Random.insideUnitSphere * 0.35f).normalized;
                SplatRay(origin, d, range, Random.Range(0.2f, 0.45f));
            }
        }

        // ---------- particles ----------

        public void Spurt(Vector3 pos, Vector3 dir, int count, float speed, float cone = 25f, float life = 1.4f)
        {
            var go = new GameObject("BloodSpurt");
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(dir.sqrMagnitude > 0.001f ? dir : Vector3.up);
            var ps = go.AddComponent<ParticleSystem>();
            ConfigureDroplets(ps, speed, cone, life);
            var em = ps.emission; em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            go.AddComponent<BloodParticleHandler>().Init(ps, this);
            ps.Play();
            Destroy(go, life + 1f);
        }

        /// <summary>Continuous dribble from a wound that stains the floor and walls.</summary>
        public ParticleSystem Wound(Transform parent, Vector3 localPos, float seconds, float rate)
        {
            var go = new GameObject("BloodWound");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.rotation = Quaternion.LookRotation(Vector3.up);
            var ps = go.AddComponent<ParticleSystem>();
            ConfigureDroplets(ps, 1.6f, 38f, 1.2f);
            var em = ps.emission; em.rateOverTime = rate;
            var main = ps.main; main.duration = seconds; main.loop = false;
            go.AddComponent<BloodParticleHandler>().Init(ps, this);
            ps.Play();
            Destroy(go, seconds + 2f);
            return ps;
        }

        void ConfigureDroplets(ParticleSystem ps, float speed, float cone, float life)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = life;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.045f);
            main.gravityModifier = 2.4f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            main.startColor = new Color(1f, 1f, 1f, 1f);

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = cone;
            shape.radius = 0.03f;

            var col = ps.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.mode = ParticleSystemCollisionMode.Collision3D;
            col.bounce = 0f;
            col.dampen = 0.8f;
            col.lifetimeLoss = 1f;
            col.sendCollisionMessages = true;
            col.collidesWith = rayMask;
            col.quality = ParticleSystemCollisionQuality.High;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = dropMat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // liquid look: small round beads that leave a ribbon trail, so a spray reads as streams of fluid
            var tr = ps.trails;
            tr.enabled = true;
            tr.mode = ParticleSystemTrailMode.PerParticle;
            tr.ratio = 1f;
            tr.lifetime = 0.22f;
            tr.minVertexDistance = 0.02f;
            tr.dieWithParticles = true;
            tr.textureMode = ParticleSystemTrailTextureMode.Stretch;
            tr.inheritParticleColor = true;
            tr.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.05f));
            r.trailMaterial = dropMat;
            r.maxParticleSize = 0.02f; // droplets passing close to the lens never fill the screen
        }

        // ---------- head explosion ----------

        public void HeadExplosion(Vector3 center, Vector3 shotDir)
        {
            // droplets everywhere
            Spurt(center, Vector3.up, 120, 7f, 80f, 1.8f);
            Spurt(center, shotDir, 80, 9f, 30f, 1.8f);
            Spurt(center, -shotDir, 60, 6f, 45f, 1.6f);

            // instant radial splatter on every nearby surface
            for (int i = 0; i < 90; i++)
            {
                Vector3 d = Random.onUnitSphere;
                if (Physics.Raycast(center, d, out RaycastHit hit, 5.5f, rayMask, QueryTriggerInteraction.Ignore))
                {
                    float k = 1f - hit.distance / 5.5f;
                    Splat(hit.point, hit.normal, Mathf.Lerp(0.25f, 1.2f, k) * Random.Range(0.7f, 1.2f));
                }
            }

            // gibs
            for (int i = 0; i < 9; i++) SpawnGib(center, shotDir, i < 4);
            GunAudio.PlayAt(GunAudio.Crunch, center, 1f, Random.Range(0.9f, 1.05f), 0.6f);
        }

        void SpawnGib(Vector3 pos, Vector3 shotDir, bool bone)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = bone ? "BoneChunk" : "FleshChunk";
            g.transform.position = pos + Random.insideUnitSphere * 0.12f;
            g.transform.rotation = Random.rotation;
            g.transform.localScale = new Vector3(Random.Range(0.03f, 0.09f), Random.Range(0.02f, 0.06f), Random.Range(0.03f, 0.08f)) * (bone ? 1f : 1.4f);
            g.GetComponent<Renderer>().sharedMaterial = bone ? boneMat : fleshMat;
            int thief = LayerMask.NameToLayer("Thief");
            var rb = g.AddComponent<Rigidbody>();
            rb.mass = 0.05f;
            rb.linearDamping = 0.9f;
            rb.angularDamping = 6f;
            rb.AddForce((shotDir * Random.Range(1f, 4f) + Random.insideUnitSphere * 3f + Vector3.up * Random.Range(1f, 3f)), ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * 8f, ForceMode.VelocityChange);
            var pc = FindAnyObjectByType<HomeAlone.Player.FirstPersonPlayer>();
            if (pc != null) { var cc = pc.GetComponent<CharacterController>(); var gc = g.GetComponent<Collider>(); if (cc != null && gc != null) Physics.IgnoreCollision(gc, cc); }
            g.AddComponent<GibSettle>().Init(this);
        }

        public void StainFromGib(Vector3 point, Vector3 normal)
        {
            Splat(point, normal, Random.Range(0.15f, 0.4f));
        }

        // ---------- pool ----------

        public void Pool(Transform body, float radius, float seconds)
        {
            StartCoroutine(PoolRoutine(body, radius, seconds));
        }

        IEnumerator PoolRoutine(Transform body, float radius, float seconds)
        {
            // wait until the corpse has actually come to rest, so the pool forms under it and never where it used to stand
            var rb = body != null ? body.GetComponent<Rigidbody>() : null;
            yield return new WaitForSeconds(0.8f);
            for (int i = 0; i < 12 && body != null && rb != null && rb.linearVelocity.sqrMagnitude > 0.15f; i++) yield return new WaitForSeconds(0.4f);
            if (body == null) yield break;
            Vector3 origin = body.position + Vector3.up * 0.5f;
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 3f, rayMask, QueryTriggerInteraction.Ignore)) yield break;

            var go = new GameObject("BloodPool");
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = poolMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.transform.position = hit.point + hit.normal * 0.012f;
            go.transform.rotation = Quaternion.LookRotation(-hit.normal) * Quaternion.Euler(0f, 0f, Random.value * 360f);
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / seconds), 2f);
                float s = Mathf.Lerp(0.15f, radius * 2f, k);
                go.transform.localScale = new Vector3(s, s * 0.85f, 1f);
                yield return null;
            }
        }

        // ---------- bullet impacts ----------

        Material holeMat, puffMat;

        /// <summary>Bullet hole + a little dust puff on a non-flesh surface.</summary>
        public void Impact(Vector3 point, Vector3 normal, Transform parent = null)
        {
            if (TooCloseToPlayer(point) && (point - (camT != null ? camT.position : point)).sqrMagnitude < 0.3f) return;
            if (holeMat == null)
            {
                var t = new Texture2D(64, 64, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f)) / 32f;
                        float core = Mathf.Clamp01((0.28f - d) / 0.08f);
                        float halo = Mathf.Clamp01((1f - d) * 1.4f) * 0.35f;
                        float a = Mathf.Max(core, halo);
                        t.SetPixel(x, y, new Color(0.02f, 0.02f, 0.02f, a));
                    }
                t.Apply();
                holeMat = NewTransparent(t, 0.1f, Color.black);
                puffMat = new Material(dropMat);
                puffMat.SetColor("_BaseColor", new Color(0.8f, 0.8f, 0.78f, 0.55f));
            }
            var go = new GameObject("BulletHole");
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = holeMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.transform.position = point + normal * 0.007f;
            go.transform.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.value * 360f);
            go.transform.localScale = Vector3.one * Random.Range(0.07f, 0.11f);
            if (parent != null) go.transform.SetParent(parent, true);
            decals.Enqueue(go);
            while (decals.Count > MaxDecals) { var old = decals.Dequeue(); if (old != null) Destroy(old); }

            var p = new GameObject("ImpactPuff");
            p.transform.position = point + normal * 0.02f;
            p.transform.rotation = Quaternion.LookRotation(normal);
            var ps = p.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = false; main.duration = 0.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.gravityModifier = 0.05f;
            main.startColor = Color.white;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)7) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35f; sh.radius = 0.01f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0.6f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = puffMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            Destroy(p, 1.5f);
        }

        // ---------- helpers ----------

        class GibSettle : MonoBehaviour
        {
            BloodSystem owner;
            float life = 9f;
            int stains;
            public void Init(BloodSystem o) { owner = o; }
            void OnCollisionEnter(Collision c)
            {
                if (owner == null || stains >= 2 || c.contactCount == 0) return;
                stains++;
                var cp = c.GetContact(0);
                owner.StainFromGib(cp.point, cp.normal);
            }
            void Update()
            {
                if (TooCloseToPlayer(transform.position)) { Destroy(gameObject); return; }
                life -= Time.deltaTime;
                if (life <= 0f)
                {
                    var rb = GetComponent<Rigidbody>();
                    if (rb != null) Destroy(rb);
                    var col = GetComponent<Collider>();
                    if (col != null) Destroy(col);
                    Destroy(this);
                }
            }
        }
    }

    /// <summary>Turns droplet particle collisions into blood stains on walls, floors and objects.</summary>
    public class BloodParticleHandler : MonoBehaviour
    {
        ParticleSystem ps;
        BloodSystem owner;
        readonly List<ParticleCollisionEvent> events = new List<ParticleCollisionEvent>();
        static int frameBudgetFrame, frameBudget;

        public void Init(ParticleSystem p, BloodSystem o) { ps = p; owner = o; }

        void OnParticleCollision(GameObject other)
        {
            if (ps == null || owner == null) return;
            if (frameBudgetFrame != Time.frameCount) { frameBudgetFrame = Time.frameCount; frameBudget = 12; }
            int n = ps.GetCollisionEvents(other, events);
            for (int i = 0; i < n && frameBudget > 0; i++)
            {
                if (Random.value > 0.55f) continue;
                frameBudget--;
                var e = events[i];
                owner.Splat(e.intersection, e.normal, Random.Range(0.12f, 0.5f), BloodSystem.MovingParent(e.colliderComponent as Collider));
            }
        }
    }
}
