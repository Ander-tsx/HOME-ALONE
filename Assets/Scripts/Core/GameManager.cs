using System;
using System.Collections;
using System.Collections.Generic;
using HomeAlone.Enemy;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace HomeAlone.Core
{
    public enum GameState { Intro, Prep, Raid, Won, Lost }

    /// <summary>
    /// Match flow: Intro (van arrives) -> Prep (set traps) -> Raid (thieves inside, survive) -> Won / Lost.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Timing (seconds)")]
        public float introSeconds = 9f;
        public float prepSeconds = 90f;
        public float surviveSeconds = 240f;

        [Header("Raid")]
        public Transform thiefSpawn;
        [Tooltip("Where thieves first walk to (outside the front door). They break in from there.")]
        public Transform breakInPoint;
        public int thiefCount = 3;
        public float thiefSpawnDelay = 5f;
        public Thief thiefPrefab;
        public VanArrival van;

        public GameState State { get; private set; }
        public float TimeLeft { get; private set; }
        public string EndReason { get; private set; } = "";
        public IReadOnlyList<Thief> Thieves => thieves;

        public event Action<GameState> OnStateChanged;

        readonly List<Thief> thieves = new List<Thief>();

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
        }

        void OnEnable() { Thief.OnDied += HandleThiefDied; }
        void OnDisable() { Thief.OnDied -= HandleThiefDied; }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        int spawned;
        Coroutine spawnRoutine;
        public int ThievesTotal => thiefCount;
        public int ThievesAlive
        {
            get
            {
                int n = 0;
                foreach (var t in thieves) if (t != null && !t.IsDead) n++;
                return n + Mathf.Max(0, thiefCount - spawned);
            }
        }

        void HandleThiefDied(Thief t)
        {
            // Waves decide when the game is won (see SpawnThieves).
        }

        IEnumerator WinAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            Win("Los ladrones están muertos.");
        }

        void Start()
        {
            SetState(GameState.Intro);
        }

        void Update()
        {
            switch (State)
            {
                case GameState.Intro:
                    TimeLeft -= Time.deltaTime;
                    if (TimeLeft <= 0f) SetState(GameState.Prep);
                    break;
                case GameState.Prep:
                    TimeLeft -= Time.deltaTime;
                    if (TimeLeft <= 0f) SetState(GameState.Raid);
                    break;
                case GameState.Raid:
                    // No police, no timer: the only way out is to kill every thief.
                    break;
                case GameState.Won:
                case GameState.Lost:
                    if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                    break;
            }
        }

        /// <summary>Skip the preparation phase early (key: Enter).</summary>
        public void StartRaidNow()
        {
            if (State == GameState.Prep) SetState(GameState.Raid);
        }

        public void Lose(string reason)
        {
            if (State == GameState.Won || State == GameState.Lost) return;
            EndReason = reason;
            SetState(GameState.Lost);
        }

        public void Win(string reason)
        {
            if (State == GameState.Won || State == GameState.Lost) return;
            EndReason = reason;
            SetState(GameState.Won);
        }

        void SetState(GameState next)
        {
            State = next;
            switch (next)
            {
                case GameState.Intro:
                    TimeLeft = introSeconds;
                    if (van != null)
                    {
                        van.duration = introSeconds;
                        van.Begin();
                    }
                    break;
                case GameState.Prep:
                    TimeLeft = prepSeconds;
                    break;
                case GameState.Raid:
                    TimeLeft = surviveSeconds;
                    if (spawnRoutine == null) spawnRoutine = StartCoroutine(SpawnThieves());
                    CameraDirector.Shake(0.08f, 0.6f);
                    break;
                case GameState.Won:
                case GameState.Lost:
                    TimeLeft = 0f;
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    break;
            }
            OnStateChanged?.Invoke(next);
        }

        [Header("Waves (never shown on screen)")]
        [Tooltip("Waves to clear to win. 0 = endless.")]
        public int winAfterWaves = 5;
        public int firstWaveSize = 2;
        public int maxWaveSize = 6;
        public float betweenWaves = 9f;
        public float waveTimeout = 80f;
        public int WaveIndex { get; private set; }

        IEnumerator SpawnThieves()
        {
            while (State == GameState.Raid)
            {
                WaveIndex++;
                int count = Mathf.Min(maxWaveSize, firstWaveSize + WaveIndex - 1);
                thiefCount = count;
                spawned = 0;
                float started = Time.time;
                for (int i = 0; i < count; i++)
                {
                    if (State != GameState.Raid) yield break;
                    Vector3 pos = thiefSpawn != null ? thiefSpawn.position : Vector3.zero;
                    pos += new Vector3(UnityEngine.Random.Range(-1.5f, 1.5f), 0f, UnityEngine.Random.Range(-0.5f, 0.5f));
                    Thief t = Thief.Spawn(pos, thiefPrefab, i);
                    if (t != null)
                    {
                        thieves.Add(t);
                        spawned++;
                        if (breakInPoint != null) t.GoTo(breakInPoint.position);
                    }
                    yield return new WaitForSeconds(thiefSpawnDelay);
                }

                // wait until the wave is dead, or until it has overstayed (then the next one piles on)
                while (State == GameState.Raid && ThievesAlive > 0 && Time.time - started < waveTimeout)
                    yield return new WaitForSeconds(0.5f);

                if (State != GameState.Raid) yield break;
                if (winAfterWaves > 0 && WaveIndex >= winAfterWaves && ThievesAlive == 0)
                {
                    yield return new WaitForSeconds(3f);
                    Win("Sobreviviste a la noche.");
                    yield break;
                }
                yield return new WaitForSeconds(betweenWaves);
            }
        }
    }
}
