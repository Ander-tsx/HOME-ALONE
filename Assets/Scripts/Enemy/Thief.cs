using HomeAlone.Core;
using HomeAlone.Hiding;
using HomeAlone.Player;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace HomeAlone.Enemy
{
    /// <summary>
    /// Burglar AI: patrols, hears noise, sees the kid in a vision cone, chases, can be stunned/slowed by traps,
    /// and searches hiding spots when it reaches a destination.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class Thief : MonoBehaviour
    {
        enum Mode { Patrol, Investigate, Chase, Stunned }

        [Header("Speeds")]
        public float patrolSpeed = 1.8f;
        public float investigateSpeed = 2.6f;
        public float chaseSpeed = 4.2f;

        [Header("Senses")]
        public float sightRange = 14f;
        public float fieldOfView = 110f;
        public float eyeHeight = 1.6f;
        public float hiddenSightRange = 1.5f;
        public float crouchSightFactor = 0.6f;
        public float loseSightSeconds = 4f;
        public float catchDistance = 1.1f;

        [Header("Searching")]
        public float searchSeconds = 2.5f;
        public float spotSearchRadius = 2.2f;

        NavMeshAgent agent;
        FirstPersonPlayer player;
        Mode mode = Mode.Patrol;
        Vector3 lastSeenPos;
        bool hasLastSeen;
        float lastSeenTime;
        float stunUntil;
        float slowUntil;
        float slowFactor = 1f;
        float waitUntil;
        float pauseUntil;
        bool arrived;

        /// <summary>Spawns a thief from a prefab, or a placeholder capsule if none is assigned.</summary>
        public static Thief Spawn(Vector3 position, Thief prefab, int index)
        {
            if (NavMesh.SamplePosition(position, out NavMeshHit hit, 3f, NavMesh.AllAreas)) position = hit.position;

            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab.gameObject, position, Quaternion.identity);
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.name = "Thief_" + (index + 1);
                go.transform.position = position + Vector3.up * 0.9f;
                go.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
                var rend = go.GetComponent<Renderer>();
                var rp = GraphicsSettings.currentRenderPipeline;
                if (rend != null && rp != null && rp.defaultMaterial != null)
                {
                    var m = new Material(rp.defaultMaterial);
                    m.color = index % 2 == 0 ? new Color(0.08f, 0.08f, 0.1f) : new Color(0.25f, 0.1f, 0.1f);
                    rend.sharedMaterial = m;
                }
                var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
                nose.transform.SetParent(go.transform, false);
                nose.transform.localPosition = new Vector3(0f, 0.55f, 0.5f);
                nose.transform.localScale = new Vector3(0.3f, 0.2f, 0.3f);
                Destroy(nose.GetComponent<Collider>());
                go.AddComponent<NavMeshAgent>();
                go.AddComponent<Thief>();
            }
            return go.GetComponent<Thief>();
        }

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            agent.radius = 0.4f;
            agent.height = 1.8f;
            agent.acceleration = 12f;
            agent.angularSpeed = 360f;
            agent.stoppingDistance = 0.3f;

            // Trigger events (traps) need at least one Rigidbody involved.
            var rb = GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
        }

        void Start()
        {
            player = FindAnyObjectByType<FirstPersonPlayer>();
            if (mode == Mode.Patrol && !(agent.isOnNavMesh && agent.hasPath)) PickPatrolDestination();
        }

        void OnEnable() { NoiseSystem.OnNoise += HearNoise; }
        void OnDisable() { NoiseSystem.OnNoise -= HearNoise; }

        void HearNoise(Vector3 pos, float radius)
        {
            if (IsDead || mode == Mode.Stunned || mode == Mode.Chase) return;
            if ((transform.position - pos).sqrMagnitude <= radius * radius) Investigate(pos);
        }

        /// <summary>Interior bounds (XZ) the thieves patrol once inside.</summary>
        // floorY, xMin, xMax, zMin  (+ RoomDepth for zMax)
        static readonly Vector4[] Rooms =
        {
            new Vector4(0f, -9.6f, -4.2f, -7.4f),   // living
            new Vector4(0f, -3.4f, -0.5f, -7.4f),   // kitchen
            new Vector4(0f, -9.6f, -2.4f, 1.0f),    // hall
            new Vector4(3f, -9.6f, -2.4f, -2.6f),   // upstairs corridor
            new Vector4(3f, -9.6f, -7.7f, 0.5f),    // upstairs landing
            new Vector4(3f, -6.2f, -2.4f, -5.6f),   // bedroom
            new Vector4(3f, -9.5f, -7.0f, -5.6f)    // bathroom
        };
        static readonly float[] RoomDepth = { 7.4f, 7.4f, 2.6f, 2.6f, 3.0f, 2.3f, 2.3f };

        [Tooltip("Survival mode: they always know where the player is and walk straight at them.")]
        public bool omniscient = true;
        float nextRepath;

        public bool IsDead { get; private set; }
        public Vector3 Velocity => agent != null && agent.enabled ? agent.velocity : Vector3.zero;
        public bool IsChasing => mode == Mode.Chase;

        public static event System.Action<Thief> OnDied;

        /// <summary>Turn the AI off for good (the ragdoll takes over).</summary>
        public void Die()
        {
            if (IsDead) return;
            IsDead = true;
            if (agent != null)
            {
                if (agent.isOnNavMesh) agent.ResetPath();
                agent.enabled = false;
            }
            OnDied?.Invoke(this);
        }

        /// <summary>Called when this thief is shot but survives: it knows where the kid is.</summary>
        public void OnShot(Vector3 from)
        {
            if (IsDead || player == null) return;
            lastSeenPos = player.transform.position;
            hasLastSeen = true;
            lastSeenTime = Time.time;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { OnDied = null; }

        /// <summary>Freeze in place (opening / breaking a door).</summary>
        public void Pause(float seconds)
        {
            pauseUntil = Mathf.Max(pauseUntil, Time.time + seconds);
            if (agent != null && agent.isOnNavMesh) agent.isStopped = true;
        }

        /// <summary>Order the thief to walk to a point (used for the break-in at the start of a raid).</summary>
        public void GoTo(Vector3 point)
        {
            Investigate(point);
        }

        public void Stun(float seconds)
        {
            if (IsDead) return;
            stunUntil = Mathf.Max(stunUntil, Time.time + seconds);
            mode = Mode.Stunned;
            if (agent.isOnNavMesh) agent.ResetPath();
        }

        public void Slow(float seconds, float factor)
        {
            slowUntil = Mathf.Max(slowUntil, Time.time + seconds);
            slowFactor = Mathf.Clamp(factor, 0.1f, 1f);
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (IsDead || !agent.enabled || !agent.isOnNavMesh) return;
            if (gm == null || gm.State != GameState.Raid)
            {
                agent.isStopped = true;
                return;
            }

            if (Time.time < pauseUntil)
            {
                agent.isStopped = true;
                return;
            }

            if (mode == Mode.Stunned)
            {
                if (Time.time < stunUntil)
                {
                    agent.isStopped = true;
                    return;
                }
                agent.isStopped = false;
                if (hasLastSeen) Investigate(lastSeenPos);
                else PickPatrolDestination();
            }
            agent.isStopped = false;

            bool sees = CanSeePlayer();
            if (omniscient && player != null && !IsDead)
            {
                if (Time.time >= nextRepath) { nextRepath = Time.time + 0.45f; lastSeenPos = player.transform.position; hasLastSeen = true; lastSeenTime = Time.time; mode = Mode.Chase; agent.SetDestination(player.transform.position); }
                if (mode != Mode.Stunned) mode = Mode.Chase;
            }
            if (sees)
            {
                lastSeenPos = player.transform.position;
                hasLastSeen = true;
                lastSeenTime = Time.time;
                mode = Mode.Chase;
            }
            else if (player != null && !player.IsHidden && player.NoiseRadius > 0f &&
                     (transform.position - player.transform.position).sqrMagnitude <= player.NoiseRadius * player.NoiseRadius &&
                     mode != Mode.Chase)
            {
                Investigate(player.transform.position);
            }

            float speedMul = Time.time < slowUntil ? slowFactor : 1f;

            switch (mode)
            {
                case Mode.Chase:
                    agent.speed = chaseSpeed * speedMul;
                    if (sees) agent.SetDestination(player.transform.position);
                    else if (Time.time - lastSeenTime > loseSightSeconds) Investigate(lastSeenPos);
                    else agent.SetDestination(lastSeenPos);
                    TryCatch(sees);
                    break;

                case Mode.Investigate:
                    agent.speed = investigateSpeed * speedMul;
                    UpdateArrival(() => PickPatrolDestination());
                    break;

                default:
                    agent.speed = patrolSpeed * speedMul;
                    UpdateArrival(() => PickPatrolDestination());
                    break;
            }
        }

        void UpdateArrival(System.Action whenDone)
        {
            if (agent.pathPending) return;
            if (agent.remainingDistance > agent.stoppingDistance + 0.4f) return;

            if (!arrived)
            {
                arrived = true;
                waitUntil = Time.time + searchSeconds;
                if (SearchNearbySpots()) return;
            }
            if (Time.time >= waitUntil) whenDone();
        }

        bool SearchNearbySpots()
        {
            foreach (var spot in HidingSpot.All)
            {
                if ((spot.transform.position - transform.position).sqrMagnitude > spotSearchRadius * spotSearchRadius) continue;
                if (spot.Search())
                {
                    GameManager.Instance?.Lose("Un ladrón te encontró escondido.");
                    return true;
                }
            }
            return false;
        }

        bool CanSeePlayer()
        {
            if (player == null) return false;
            Vector3 eye = transform.position + Vector3.up * eyeHeight;
            Vector3 target = player.transform.position + Vector3.up * (player.IsCrouching ? 0.4f : 0.7f);
            Vector3 to = target - eye;
            float dist = to.magnitude;

            float range = player.IsHidden ? hiddenSightRange : sightRange * (player.IsCrouching ? crouchSightFactor : 1f);
            if (dist > range) return false;
            if (Vector3.Angle(transform.forward, to) > fieldOfView * 0.5f && dist > 2f) return false;

            if (Physics.Linecast(eye, target, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
                return hit.collider.GetComponentInParent<FirstPersonPlayer>() != null;
            return true;
        }

        void TryCatch(bool sees)
        {
            if (player == null || player.IsHidden) return;
            float d = Vector3.Distance(transform.position, player.transform.position);
            if (sees && d <= catchDistance)
                GameManager.Instance?.Lose("Los ladrones te atraparon.");
        }

        void Investigate(Vector3 point)
        {
            mode = Mode.Investigate;
            arrived = false;
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, 4f, NavMesh.AllAreas)) point = hit.position;
            if (agent.isOnNavMesh) agent.SetDestination(point);
        }

        void PickPatrolDestination()
        {
            mode = Mode.Patrol;
            arrived = false;
            hasLastSeen = hasLastSeen && Time.time - lastSeenTime < 30f;

            // Survival mode: they relentlessly hunt the player, with some wandering mixed in.
            if (player != null && Random.value < 0.8f)
            {
                Vector3 target = player.transform.position + Random.insideUnitSphere * 5f;
                if (NavMesh.SamplePosition(target, out NavMeshHit hp, 6f, NavMesh.AllAreas))
                {
                    agent.SetDestination(hp.position);
                    return;
                }
            }
            for (int i = 0; i < 10; i++)
            {
                Vector3 random = transform.position + Random.insideUnitSphere * 22f;
                if (NavMesh.SamplePosition(random, out NavMeshHit h2, 8f, NavMesh.AllAreas))
                {
                    agent.SetDestination(h2.position);
                    return;
                }
            }
        }

        public void ScaleSpeed(float k)
        {
            patrolSpeed *= k;
            investigateSpeed *= k;
            chaseSpeed *= k;
        }
    }
}
