using System;
using System.Collections;
using System.Collections.Generic;
using HomeAlone.Enemy;
using HomeAlone.Player;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace HomeAlone.Core
{
    // Prep/Won are kept so older scripts still compile; the survival game only uses Intro, Raid and Lost.
    public enum GameState { Intro, Prep, Raid, Won, Lost }

    /// <summary>
    /// Survival loop: bodycam boot-up (Intro) -> endless waves of enemies (Raid) -> Lost.
    /// Nothing about waves is shown on screen. Ammo crates appear around the map over time.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Intro")]
        public float introSeconds = 3.5f;

        [Header("Waves")]
        public Thief enemyPrefab;
        public int firstWaveSize = 1;
        public int maxWaveSize = 5;
        public float firstWaveDelay = 5f;
        public float spawnInterval = 1.3f;
        public float betweenWaves = 8f;
        public float waveTimeout = 50f;
        public float minSpawnDistance = 18f;

        [Header("Supplies")]
        public GameObject ammoCratePrefab;
        public float crateInterval = 22f;
        public int maxCrates = 4;

        public GameState State { get; private set; }
        public float TimeLeft { get; private set; }
        public float SurvivedSeconds { get; private set; }
        public int Kills { get; private set; }
        public int WaveIndex { get; private set; }
        public string EndReason { get; private set; } = "";
        public IReadOnlyList<Thief> Thieves => enemies;

        public event Action<GameState> OnStateChanged;

        readonly List<Thief> enemies = new List<Thief>();
        Vector3[] navPoints;
        FirstPersonPlayer player;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
        }

        void OnEnable() { Thief.OnDied += HandleDied; }
        void OnDisable() { Thief.OnDied -= HandleDied; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void HandleDied(Thief t) { Kills++; }

        void Start()
        {
            player = FindAnyObjectByType<FirstPersonPlayer>();
            SetState(GameState.Intro);
        }

        void Update()
        {
            switch (State)
            {
                case GameState.Intro:
                    TimeLeft -= Time.deltaTime;
                    if (TimeLeft <= 0f) SetState(GameState.Raid);
                    break;
                case GameState.Raid:
                    SurvivedSeconds += Time.deltaTime;
                    break;
                case GameState.Won:
                case GameState.Lost:
                    if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                    break;
            }
        }

        public void StartRaidNow() { if (State == GameState.Intro) SetState(GameState.Raid); }

        public void Lose(string reason)
        {
            if (State == GameState.Lost) return;
            EndReason = reason;
            SetState(GameState.Lost);
        }

        public void Win(string reason)
        {
            if (State == GameState.Lost || State == GameState.Won) return;
            EndReason = reason;
            SetState(GameState.Won);
        }

        [Header("Ammo drops")]
        public GameObject ammoDropPrefab;
        [Range(0f, 1f)] public float dropChance = 0.4f;

        /// <summary>Some enemies drop a few rounds when they die (box of bullets, random amount).</summary>
        public void TryDropAmmo(Vector3 where)
        {
            if (ammoDropPrefab == null || UnityEngine.Random.value > dropChance) return;
            Vector3 p = where + Vector3.up * 0.5f;
            if (Physics.Raycast(p, Vector3.down, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore)) p = hit.point + Vector3.up * 0.02f;
            AmmoCrate.Spawn(ammoDropPrefab, p, UnityEngine.Random.Range(6, 27), false);
        }

        void SetState(GameState next)
        {
            State = next;
            switch (next)
            {
                case GameState.Intro:
                    TimeLeft = introSeconds;
                    break;
                case GameState.Raid:
                    StartCoroutine(Waves());
                    StartCoroutine(Crates());
                    break;
                case GameState.Won:
                case GameState.Lost:
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    break;
            }
            OnStateChanged?.Invoke(next);
        }

        int Alive()
        {
            int n = 0;
            foreach (var t in enemies) if (t != null && !t.IsDead) n++;
            return n;
        }

        // ---------- waves ----------

        IEnumerator Waves()
        {
            yield return new WaitForSeconds(firstWaveDelay);
            while (State == GameState.Raid)
            {
                WaveIndex++;
                int count = Mathf.Min(maxWaveSize, firstWaveSize + WaveIndex - 1);
                float speedBoost = 1f + Mathf.Min(0.6f, 0.05f * WaveIndex);
                float started = Time.time;
                for (int i = 0; i < count && State == GameState.Raid; i++)
                {
                    Vector3 p;
                    if (TryFindSpawn(out p))
                    {
                        Thief t = Thief.Spawn(p, enemyPrefab, i);
                        if (t != null)
                        {
                            t.ScaleSpeed(speedBoost);
                            enemies.Add(t);
                        }
                    }
                    yield return new WaitForSeconds(spawnInterval);
                }
                while (State == GameState.Raid && Alive() > 1 && Time.time - started < waveTimeout)
                    yield return new WaitForSeconds(0.5f);
                yield return new WaitForSeconds(betweenWaves);
            }
        }

        bool TryFindSpawn(out Vector3 pos)
        {
            pos = Vector3.zero;
            if (player == null) return false;
            if (navPoints == null || navPoints.Length == 0)
            {
                var tri = NavMesh.CalculateTriangulation();
                navPoints = tri.vertices;
                if (navPoints.Length == 0) return false;
            }
            Vector3 eye = player.EyePosition;
            for (int i = 0; i < 40; i++)
            {
                Vector3 c = navPoints[UnityEngine.Random.Range(0, navPoints.Length)];
                if ((c - player.transform.position).magnitude < minSpawnDistance) continue;
                if (NavMesh.SamplePosition(c, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
                {
                    // prefer places the player cannot see
                    if (i < 30 && !Physics.Linecast(eye, hit.position + Vector3.up, ~0, QueryTriggerInteraction.Ignore)) continue;
                    pos = hit.position;
                    return true;
                }
            }
            return false;
        }

        // ---------- supplies ----------

        IEnumerator Crates()
        {
            yield return new WaitForSeconds(8f);
            while (State == GameState.Raid)
            {
                if (ammoCratePrefab != null && AmmoCrate.Active < maxCrates)
                {
                    Vector3 p;
                    if (TryFindSpawn(out p)) AmmoCrate.Spawn(ammoCratePrefab, p);
                }
                yield return new WaitForSeconds(crateInterval);
            }
        }
    }
}
