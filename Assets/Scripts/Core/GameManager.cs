using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Phosphor94
{
    public enum GameState
    {
        Title,
        Playing,
        Paused,
        Ended
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Core References")]
        [SerializeField] private SectorBuilder _sectorBuilder;
        [SerializeField] private RetroPlayerController _player;
        [SerializeField] private RetroCameraRig _cameraRig;
        [SerializeField] private TerminalUIController _ui;
        [SerializeField] private MonitorBezelController _bezel;

        public GameState State { get; private set; } = GameState.Title;
        public int CurrentSectorIndex { get; private set; }
        public float RunTime { get; private set; }
        public int CrashCount { get; private set; }
        public float BestTime { get; private set; }
        public bool IsNewBest { get; private set; }
        public int SectorStarsCollected { get; private set; }
        public int SectorStarsTotal { get; private set; }
        public int RunStarsCollected { get; private set; }
        public int RunStarsTotal { get; private set; }

        private Vector3 _checkpointPos;
        private readonly HashSet<int> _collectedStarIndices = new HashSet<int>();
        private bool _isTransitioning;
        private bool _isRespawning;
        private float _hitstopRemaining;
        private bool _hitstopActive;
        private bool _startedFromFirstSector;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Time.fixedDeltaTime = 1f / 60f;
            BestTime = LevelProgressManager.GetBestRunTime();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                Time.timeScale = 1f;
            }
        }

        private void Start()
        {
            int startSector = Mathf.Clamp(LevelProgressManager.PendingStartSector, 0, Mathf.Max(0, _sectorBuilder.SectorCount - 1));
            CurrentSectorIndex = startSector;
            _startedFromFirstSector = (startSector == 0);
            Time.timeScale = 1f;
            _hitstopActive = false;
            _isRespawning = false;
            _isTransitioning = false;
            RunTime = 0f;
            CrashCount = 0;
            IsNewBest = false;
            BestTime = LevelProgressManager.GetBestRunTime();
            RunStarsCollected = 0;
            RunStarsTotal = 0;

            _sectorBuilder.LoadSector(startSector);
            BeginSectorStarTracking();
            _checkpointPos = _sectorBuilder.SpawnPosition;
            _player.ResetForSpawn(_checkpointPos);
            _player.SetControlEnabled(true);

            _cameraRig.SetTarget(_player.transform);
            _cameraRig.SetLevelBounds(_sectorBuilder.CurrentBounds);
            _cameraRig.SetTitleMode(false);
            _cameraRig.SnapToTarget();

            State = GameState.Playing;
            _ui?.ShowHud();
            _ui?.ShowBanner(_sectorBuilder.GetSectorTitle(startSector), RetroPalette.PhosphorMain, 1.5f);
            _bezel?.SetPowerLedState(GameState.Playing);
            _bezel?.PlayBootAnimation();
            RetroAudioManager.Instance?.SetPausedDuck(false);
        }

        private void Update()
        {
            // Centralized hitstop manager (never conflicts with Pause)
            if (_hitstopActive)
            {
                _hitstopRemaining -= Time.unscaledDeltaTime;
                if (_hitstopRemaining <= 0f)
                {
                    _hitstopActive = false;
                    if (State == GameState.Playing)
                        Time.timeScale = 1f;
                }
            }

            if (State == GameState.Playing && !_isTransitioning && !_isRespawning)
            {
                RunTime += Time.deltaTime;
                _ui?.UpdateHud(CurrentSectorIndex + 1, _sectorBuilder.SectorCount, SectorStarsCollected, SectorStarsTotal, RunTime, CrashCount, _player.CanDash);
            }

            HandleGlobalHotkeys();
        }

        private void HandleGlobalHotkeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || _isTransitioning) return;

            if (State == GameState.Title)
            {
                if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                {
                    StartNewGame();
                }
            }
            else if (State == GameState.Playing)
            {
                if (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)
                {
                    PauseGame();
                }
                else if (kb.rKey.wasPressedThisFrame && !_isRespawning)
                {
                    RestartCurrentSector();
                }
            }
            else if (State == GameState.Paused)
            {
                if (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)
                {
                    ResumeGame();
                }
            }
            else if (State == GameState.Ended)
            {
                if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                {
                    StartNewGame();
                }
                else if (kb.escapeKey.wasPressedThisFrame)
                {
                    ReturnToTitle();
                }
            }
        }

        public void TriggerHitstop(float duration)
        {
            if (State != GameState.Playing || duration <= 0.001f) return;
            _hitstopActive = true;
            _hitstopRemaining = Mathf.Max(_hitstopRemaining, duration);
            Time.timeScale = 0f;
        }

        public void StartNewGame()
        {
            if (_isTransitioning) return;
            RetroAudioManager.Instance?.PlayBoot();
            StartCoroutine(TransitionRoutine(() =>
            {
                Time.timeScale = 1f;
                _hitstopActive = false;
                _isRespawning = false;
                RunTime = 0f;
                CrashCount = 0;
                IsNewBest = false;
                CurrentSectorIndex = 0;
                _startedFromFirstSector = true;
                RunStarsCollected = 0;
                RunStarsTotal = 0;

                _sectorBuilder.LoadSector(0);
                BeginSectorStarTracking();
                _checkpointPos = _sectorBuilder.SpawnPosition;
                _player.ResetForSpawn(_checkpointPos);
                _player.SetControlEnabled(true);

                _cameraRig.SetLevelBounds(_sectorBuilder.CurrentBounds);
                _cameraRig.SetTitleMode(false);
                _cameraRig.SnapToTarget();

                State = GameState.Playing;
                RetroAudioManager.Instance?.SetPausedDuck(false);
                _ui?.ShowHud();
                _ui?.ShowBanner(_sectorBuilder.GetSectorTitle(0), RetroPalette.PhosphorMain, 1.5f);
                _bezel?.SetPowerLedState(GameState.Playing);
            }));
        }

        public void TogglePause()
        {
            if (State == GameState.Playing)
                PauseGame();
            else if (State == GameState.Paused)
                ResumeGame();
        }

        public void PauseGame()
        {
            if (State != GameState.Playing) return;
            State = GameState.Paused;
            _hitstopActive = false;
            Time.timeScale = 0f;
            _player.SetControlEnabled(false);
            RetroAudioManager.Instance?.PlayUiClick();
            RetroAudioManager.Instance?.SetPausedDuck(true);
            _ui?.ShowPause();
            _bezel?.SetPowerLedState(GameState.Paused);
        }

        public void ResumeGame()
        {
            if (State != GameState.Paused) return;
            State = GameState.Playing;
            Time.timeScale = 1f;
            _player.SetControlEnabled(true);
            RetroAudioManager.Instance?.PlayUiClick();
            RetroAudioManager.Instance?.SetPausedDuck(false);
            _ui?.HidePause();
            _bezel?.SetPowerLedState(GameState.Playing);
        }

        public void RestartCurrentSector()
        {
            if (_isTransitioning) return;
            Time.timeScale = 1f;
            _hitstopActive = false;
            _isRespawning = false;
            State = GameState.Playing;
            RetroAudioManager.Instance?.PlayUiClick();
            RetroAudioManager.Instance?.SetPausedDuck(false);
            _ui?.HidePause();

            _sectorBuilder.ResetDynamicObjects();
            _player.ResetForSpawn(_checkpointPos);
            _player.SetControlEnabled(true);
            _cameraRig.SnapToTarget();
            _bezel?.SetPowerLedState(GameState.Playing);
            _ui?.ShowBanner($"RETRY // {_sectorBuilder.GetSectorCode(CurrentSectorIndex)}", RetroPalette.AmberAccent, 1.0f);
        }

        public void ReturnToTitle()
        {
            ReturnToMainMenu();
        }

        public void ReturnToMainMenu()
        {
            if (_isTransitioning) return;
            RetroAudioManager.Instance?.PlayUiClick();
            StartCoroutine(ReturnToMainMenuRoutine());
        }

        private IEnumerator ReturnToMainMenuRoutine()
        {
            _isTransitioning = true;
            _hitstopActive = false;
            _isRespawning = false;
            RetroAudioManager.Instance?.SetPausedDuck(false);

            if (_ui != null)
                yield return _ui.FadeRoutine(0f, 1f, 0.22f);

            Time.timeScale = 1f;
            SceneManager.LoadScene("MainMenu");
        }

        public void SetCheckpoint(Vector3 pos)
        {
            _checkpointPos = pos;
            _ui?.ShowBanner("CHECKPOINT SAVED", RetroPalette.AmberAccent, 0.9f);
        }

        public void OnStarCollected(int starIndex, Vector3 pos)
        {
            if (State != GameState.Playing) return;
            if (!_collectedStarIndices.Add(starIndex)) return;

            SectorStarsCollected++;
            RunStarsCollected++;

            string msg = (SectorStarsTotal > 0 && SectorStarsCollected >= SectorStarsTotal)
                ? $"ALL STARS {SectorStarsCollected}/{SectorStarsTotal}!"
                : $"STAR {SectorStarsCollected}/{SectorStarsTotal}";
            _ui?.ShowBanner(msg, RetroPalette.AmberBright, 0.95f);
        }

        public void OnDoorUnlocked(int channel, Vector3 pos)
        {
            if (_sectorBuilder == null) return;
            bool opened = _sectorBuilder.UnlockDoorChannel(channel);
            if (opened)
            {
                RetroCameraRig.Instance?.Shake(0.14f, 0.14f);
                _ui?.ShowBanner("ACCESS GRANTED // GATE OPEN", RetroPalette.PhosphorBright, 1.0f);
            }
        }

        private void BeginSectorStarTracking()
        {
            _collectedStarIndices.Clear();
            SectorStarsCollected = 0;
            SectorStarsTotal = _sectorBuilder != null ? _sectorBuilder.SectorStarCount : 0;
            RunStarsTotal += SectorStarsTotal;
        }

        public void OnPlayerDeath()
        {
            if (State != GameState.Playing || _isRespawning || _isTransitioning) return;
            StartCoroutine(DeathRespawnRoutine());
        }

        private IEnumerator DeathRespawnRoutine()
        {
            _isRespawning = true;
            CrashCount++;
            _player.SetControlEnabled(false);
            _player.SetDeadVisual();

            RetroVfxManager.Instance?.PlayDeathExplosion(_player.transform.position);
            RetroAudioManager.Instance?.PlayDeath();
            RetroCameraRig.Instance?.Shake(0.32f, 0.28f);
            _bezel?.TriggerCrashGlitch(0.35f);
            _ui?.ShowBanner("SEGFAULT! REBOOTING...", RetroPalette.CrimsonHazard, 0.45f);

            float t = 0f;
            while (t < 0.35f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            _sectorBuilder.ResetDynamicObjects();
            _player.ResetForSpawn(_checkpointPos);
            _player.SetControlEnabled(true);
            _cameraRig.SnapToTarget();
            _bezel?.SetPowerLedState(GameState.Playing);
            _isRespawning = false;
        }

        public void OnSectorCleared()
        {
            if (State != GameState.Playing || _isTransitioning || _isRespawning) return;

            LevelProgressManager.MarkSectorCleared(CurrentSectorIndex);
            LevelProgressManager.RecordSectorStars(CurrentSectorIndex, SectorStarsCollected);

            RetroAudioManager.Instance?.PlaySectorClear();
            _player.SetControlEnabled(false);
            _ui?.FlashColor(RetroPalette.WithAlpha(RetroPalette.PhosphorBright, 0.42f), 0.28f);

            if (CurrentSectorIndex + 1 < _sectorBuilder.SectorCount)
            {
                StartCoroutine(NextSectorRoutine());
            }
            else
            {
                FinishGame();
            }
        }

        private IEnumerator NextSectorRoutine()
        {
            _isTransitioning = true;
            _ui?.ShowBanner("SECTOR CLEARED! NEXT UNLOCKED", RetroPalette.PhosphorBright, 0.85f);
            yield return new WaitForSecondsRealtime(0.55f);

            yield return _ui?.FadeRoutine(0f, 1f, 0.22f);

            CurrentSectorIndex++;
            _sectorBuilder.LoadSector(CurrentSectorIndex);
            BeginSectorStarTracking();
            _checkpointPos = _sectorBuilder.SpawnPosition;
            _player.ResetForSpawn(_checkpointPos);
            _cameraRig.SetLevelBounds(_sectorBuilder.CurrentBounds);
            _cameraRig.SnapToTarget();

            yield return _ui?.FadeRoutine(1f, 0f, 0.22f);

            _player.SetControlEnabled(true);
            _ui?.ShowBanner(_sectorBuilder.GetSectorTitle(CurrentSectorIndex), RetroPalette.PhosphorMain, 1.5f);
            _isTransitioning = false;
        }

        private void FinishGame()
        {
            State = GameState.Ended;
            Time.timeScale = 1f;
            _hitstopActive = false;

            IsNewBest = _startedFromFirstSector && LevelProgressManager.TryRecordBestRunTime(RunTime);
            BestTime = LevelProgressManager.GetBestRunTime();
            if (BestTime < 0f) BestTime = RunTime;

            string rank = ComputeRank(RunTime, CrashCount);
            _ui?.ShowEnded(RunTime, CrashCount, RunStarsCollected, RunStarsTotal, BestTime, rank, IsNewBest);
            _bezel?.SetPowerLedState(GameState.Ended);
            RetroVfxManager.Instance?.PlaySectorClearBurst(_player.transform.position + Vector3.up * 0.5f);
        }

        private static string ComputeRank(float time, int crashes)
        {
            if (crashes == 0 && time <= 35f) return "S+";
            if (crashes <= 2 && time <= 48f) return "S";
            if (crashes <= 6 && time <= 75f) return "A";
            return "B";
        }

        private IEnumerator TransitionRoutine(System.Action onMid)
        {
            _isTransitioning = true;
            if (_ui != null)
                yield return _ui.FadeRoutine(0f, 1f, 0.22f);
            else
                yield return null;

            onMid?.Invoke();

            if (_ui != null)
                yield return _ui.FadeRoutine(1f, 0f, 0.25f);
            _isTransitioning = false;
        }

        public static string FormatTime(float seconds)
        {
            seconds = Mathf.Max(0f, seconds);
            int mins = Mathf.FloorToInt(seconds / 60f);
            int secs = Mathf.FloorToInt(seconds % 60f);
            int centis = Mathf.FloorToInt((seconds * 100f) % 100f);
            return $"{mins:00}:{secs:00}.{centis:00}";
        }
    }
}
