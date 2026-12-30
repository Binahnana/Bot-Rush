using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Phosphor94
{
    public enum GameState
    {
        Title,
        Playing,
        Paused,
        Ended,
        Editing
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
        [SerializeField] private LevelEditorController _levelEditor;

        public GameState State { get; private set; } = GameState.Title;
        public bool IsEditorPlaytest { get; private set; }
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
        private Coroutine _respawnCoroutine;
        private Coroutine _transitionCoroutine;
        private float _hitstopRemaining;
        private bool _hitstopActive;
        private bool _startedFromFirstSector;
        private int _runStartSector;
        private int _sectorsClearedInRun;
        private SectorDefinition _editorTestDraft;
        private int _playtestToggleFrame = -1;
        private bool _editorTestCleared;

        private const string PlayKeyHintText = "A/D:移动  空格:跳跃  S+空格:下落\nW/S+SHIFT/K:八向冲刺  R:重试  ESC:暂停";
        private const string PlaytestKeyHintText = "A/D:移动  空格:跳跃  S+空格:下落\nW/S+SHIFT/K:八向冲刺  R:重试  TAB/ESC:编辑";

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
            CancelPendingRespawn();
            _editorTestCleared = false;
            RetroVfxManager.Instance?.ClearAll();

            bool launchEditor = LevelProgressManager.LaunchInEditorMode;
            int pendingStartSector = LevelProgressManager.PendingStartSector;
            LevelProgressManager.LaunchInEditorMode = false;
            LevelProgressManager.PendingStartSector = 0;

            if (launchEditor)
            {
                State = GameState.Editing;
                IsEditorPlaytest = false;
                Time.timeScale = 1f;
                EventSystem.current?.SetSelectedGameObject(null);
                _hitstopActive = false;
                _hitstopRemaining = 0f;
                _isRespawning = false;
                _isTransitioning = false;
                _player.ClearDebugInput();
                _player.SetControlEnabled(false);
                _player.SetDeadVisual();
                _ui?.HideAllForEditor();
                _cameraRig?.ClearCinematicMode(false);
                _levelEditor?.OpenEditor();
                _bezel?.SetPowerLedState(GameState.Editing);
                _bezel?.PlayBootAnimation();
                RetroAudioManager.Instance?.SetPausedDuck(false);
                return;
            }

            IsEditorPlaytest = false;
            int startSector = Mathf.Clamp(pendingStartSector, 0, Mathf.Max(0, _sectorBuilder.SectorCount - 1));
            if (!LevelProgressManager.IsSectorUnlocked(startSector))
            {
                startSector = Mathf.Max(0, LevelProgressManager.HighestUnlockedSector);
            }
            CurrentSectorIndex = startSector;
            _runStartSector = startSector;
            _startedFromFirstSector = (startSector == 0);
            Time.timeScale = 1f;
            EventSystem.current?.SetSelectedGameObject(null);
            _hitstopActive = false;
            _hitstopRemaining = 0f;
            _isRespawning = false;
            _isTransitioning = false;
            RunTime = 0f;
            CrashCount = 0;
            IsNewBest = false;
            BestTime = LevelProgressManager.GetBestRunTime();
            RunStarsCollected = 0;
            RunStarsTotal = 0;
            _sectorsClearedInRun = 0;

            _sectorBuilder.LoadSector(startSector);
            BeginSectorStarTracking();
            _checkpointPos = _sectorBuilder.SpawnPosition;
            _player.ClearDebugInput();
            _player.ResetForSpawn(_checkpointPos);
            _player.SetControlEnabled(true);

            _cameraRig.SetEditorMode(false);
            _cameraRig.ClearCinematicMode(false);
            _cameraRig.SetTarget(_player.transform);
            _cameraRig.SetLevelBounds(_sectorBuilder.CurrentBounds);
            _cameraRig.SetTitleMode(false);
            _cameraRig.SnapToTarget();

            State = GameState.Playing;
            _ui?.ShowHud();
            ShowSectorEntryBanner(startSector);
            _bezel?.SetPowerLedState(GameState.Playing);
            _bezel?.SetKeyHintText(PlayKeyHintText);
            _bezel?.PlayBootAnimation();
            RetroAudioManager.Instance?.SetPausedDuck(false);
        }

        public void StartEditorPlaytest(SectorDefinition draft)
        {
            CancelPendingRespawn();
            CancelPendingTransition();

            IsEditorPlaytest = true;
            _editorTestCleared = false;
            _playtestToggleFrame = Time.frameCount;
            _editorTestDraft = draft;
            CurrentSectorIndex = 0;
            Time.timeScale = 1f;
            EventSystem.current?.SetSelectedGameObject(null);
            _hitstopActive = false;
            _hitstopRemaining = 0f;
            _isRespawning = false;
            _isTransitioning = false;
            RunTime = 0f;
            CrashCount = 0;
            RunStarsCollected = 0;
            RunStarsTotal = 0;
            RetroVfxManager.Instance?.ClearAll();

            _cameraRig.SetEditorMode(false);
            _cameraRig.ClearCinematicMode(false);
            _sectorBuilder.LoadSector(draft, 0);
            BeginSectorStarTracking();
            _checkpointPos = _sectorBuilder.SpawnPosition;
            _player.ClearDebugInput();
            _player.ResetForSpawn(_checkpointPos);
            _player.SetControlEnabled(true);

            _cameraRig.SetTarget(_player.transform);
            _cameraRig.SetLevelBounds(_sectorBuilder.CurrentBounds);
            _cameraRig.SetTitleMode(false);
            _cameraRig.SnapToTarget();

            State = GameState.Playing;
            RetroAudioManager.Instance?.SetPausedDuck(false);
            RetroAudioManager.Instance?.PlayBoot();
            _ui?.StopTutorialTip(true);
            _ui?.ShowHud();
            _ui?.ShowBanner($"游玩 {draft.CodeName} // TAB或ESC返回编辑", RetroPalette.AmberBright, 1.8f);
            _bezel?.SetPowerLedState(GameState.Playing);
            _bezel?.SetKeyHintText(PlaytestKeyHintText);
        }

        public void StopEditorPlaytest()
        {
            CancelPendingRespawn();
            CancelPendingTransition();

            IsEditorPlaytest = false;
            _editorTestCleared = false;
            Time.timeScale = 1f;
            _hitstopActive = false;
            _hitstopRemaining = 0f;
            _isTransitioning = false;
            RetroVfxManager.Instance?.ClearAll();
            _player.ClearDebugInput();
            _player.SetControlEnabled(false);
            _player.SetDeadVisual();
            _sectorBuilder.ClearLevel();
            _ui?.HideAllForEditor();
            State = GameState.Editing;
            _cameraRig?.ClearCinematicMode(false);
            RetroAudioManager.Instance?.SetPausedDuck(false);
            RetroAudioManager.Instance?.PlayUiClick();
            _bezel?.SetPowerLedState(GameState.Editing);
            _levelEditor?.ReturnFromPlaytest();
        }

        private void Update()
        {
            if (!_hitstopActive && State == GameState.Playing && !_isTransitioning && Time.timeScale < 0.99f)
            {
                Time.timeScale = 1f;
            }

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

            if (State == GameState.Playing && !_isTransitioning && !_isRespawning && !_editorTestCleared)
            {
                if (_player != null && _sectorBuilder != null &&
                    _player.transform.position.y < _sectorBuilder.CurrentBounds.min.y - 4f)
                {
                    OnPlayerDeath();
                }
                else
                {
                    RunTime += Time.deltaTime;
                    _ui?.UpdateHud(
                        CurrentSectorIndex + 1,
                        _sectorBuilder.SectorCount,
                        SectorStarsCollected,
                        SectorStarsTotal,
                        RunTime,
                        CrashCount,
                        _player.CanDash,
                        IsEditorPlaytest ? "自定义" : null);
                    UpdateMechanicTutorials();
                }
            }

            HandleGlobalHotkeys();
        }

        private void HandleGlobalHotkeys()
        {
            if (State == GameState.Editing) return;

            Keyboard kb = Keyboard.current ?? InputSystem.GetDevice<Keyboard>();
            if (kb == null || _isTransitioning) return;

            if (State == GameState.Title)
            {
                if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                {
                    if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null) return;
                    StartNewGame();
                }
            }
            else if (State == GameState.Playing)
            {
                if (IsEditorPlaytest)
                {
                    if (Time.frameCount > _playtestToggleFrame &&
                        (kb.tabKey.wasPressedThisFrame || kb.f5Key.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                    {
                        StopEditorPlaytest();
                        return;
                    }
                    if (kb.rKey.wasPressedThisFrame && !_isRespawning)
                    {
                        RestartCurrentSector();
                        return;
                    }
                    return;
                }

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
                    if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null) return;
                    RetryRun();
                }
                else if (kb.escapeKey.wasPressedThisFrame)
                {
                    ReturnToTitle();
                }
            }
        }

        public void TriggerHitstop(float duration)
        {
            if (State != GameState.Playing || _editorTestCleared || duration <= 0.001f) return;
            _hitstopActive = true;
            _hitstopRemaining = Mathf.Max(_hitstopRemaining, duration);
            Time.timeScale = 0f;
        }

        public void StartNewGame()
        {
            StartRunFromSector(0);
        }

        public void RetryRun()
        {
            StartRunFromSector(_runStartSector);
        }

        private void StartRunFromSector(int sectorIndex)
        {
            if (_isTransitioning) return;
            sectorIndex = Mathf.Clamp(sectorIndex, 0, Mathf.Max(0, _sectorBuilder.SectorCount - 1));
            CancelPendingRespawn();
            CancelPendingTransition();
            _editorTestCleared = false;
            RetroAudioManager.Instance?.PlayBoot();
            _transitionCoroutine = StartCoroutine(TransitionRoutine(() =>
            {
                Time.timeScale = 1f;
                _hitstopActive = false;
                _hitstopRemaining = 0f;
                _isRespawning = false;
                _editorTestCleared = false;
                RunTime = 0f;
                CrashCount = 0;
                IsNewBest = false;
                BestTime = LevelProgressManager.GetBestRunTime();
                CurrentSectorIndex = sectorIndex;
                _runStartSector = sectorIndex;
                _startedFromFirstSector = (sectorIndex == 0);
                RunStarsCollected = 0;
                RunStarsTotal = 0;
                _sectorsClearedInRun = 0;

                RetroVfxManager.Instance?.ClearAll();
                _sectorBuilder.LoadSector(sectorIndex);
                BeginSectorStarTracking();
                _checkpointPos = _sectorBuilder.SpawnPosition;
                _player.SetCutsceneFreeze(false);
                _player.ClearDebugInput();
                _player.ResetForSpawn(_checkpointPos);
                Time.timeScale = 1f;
                EventSystem.current?.SetSelectedGameObject(null);
                _player.SetControlEnabled(true);

                _cameraRig.SetEditorMode(false);
                _cameraRig.ClearCinematicMode(false);
                _cameraRig.SetTarget(_player.transform);
                _cameraRig.SetLevelBounds(_sectorBuilder.CurrentBounds);
                _cameraRig.SetTitleMode(false);
                _cameraRig.SnapToTarget();

                State = GameState.Playing;
                RetroAudioManager.Instance?.SetPausedDuck(false);
                _ui?.StopTutorialTip(true);
                _ui?.ShowHud();
                ShowSectorEntryBanner(sectorIndex);
                _bezel?.SetPowerLedState(GameState.Playing);
                _bezel?.SetKeyHintText(PlayKeyHintText);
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
            if (State != GameState.Playing || _isRespawning || _isTransitioning) return;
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
            EventSystem.current?.SetSelectedGameObject(null);
            _player.SetControlEnabled(true);
            RetroAudioManager.Instance?.PlayUiClick();
            RetroAudioManager.Instance?.SetPausedDuck(false);
            _ui?.HidePause();
            _bezel?.SetPowerLedState(GameState.Playing);
        }

        public void RestartCurrentSector()
        {
            if (_isTransitioning) return;
            CancelPendingRespawn();
            _editorTestCleared = false;

            if (IsEditorPlaytest)
            {
                Time.timeScale = 1f;
                _hitstopActive = false;
                _hitstopRemaining = 0f;
                _isRespawning = false;
                RunTime = 0f;
                CrashCount = 0;
                RunStarsCollected = 0;
                RunStarsTotal = 0;
                State = GameState.Playing;
                EventSystem.current?.SetSelectedGameObject(null);
                RetroAudioManager.Instance?.PlayUiClick();
                RetroAudioManager.Instance?.SetPausedDuck(false);
                _ui?.HidePause();

                RetroVfxManager.Instance?.ClearAll();
                _sectorBuilder.LoadSector(_editorTestDraft, CurrentSectorIndex);
                BeginSectorStarTracking();
                _checkpointPos = _sectorBuilder.SpawnPosition;
                _player.SetCutsceneFreeze(false);
                _player.ClearDebugInput();
                _player.ResetForSpawn(_checkpointPos);
                _player.SetControlEnabled(true);
                _cameraRig.ClearCinematicMode(false);
                _cameraRig.SetLevelBounds(_sectorBuilder.CurrentBounds);
                _cameraRig.SnapToTarget();
                _bezel?.SetPowerLedState(GameState.Playing);
                _ui?.ShowBanner($"重试 // {_editorTestDraft.CodeName}", RetroPalette.AmberAccent, 1.0f);
                return;
            }

            Time.timeScale = 1f;
            _hitstopActive = false;
            _hitstopRemaining = 0f;
            _isRespawning = false;
            State = GameState.Playing;
            EventSystem.current?.SetSelectedGameObject(null);
            RetroAudioManager.Instance?.PlayUiClick();
            RetroAudioManager.Instance?.SetPausedDuck(false);
            _ui?.HidePause();

            RetroVfxManager.Instance?.ClearAll();
            _cameraRig?.ClearCinematicMode(false);
            _sectorBuilder.ResetDynamicObjects(_checkpointPos);
            _player.SetCutsceneFreeze(false);
            _player.ClearDebugInput();
            _player.ResetForSpawn(_checkpointPos);
            _player.SetControlEnabled(true);
            _cameraRig.SnapToTarget();
            _bezel?.SetPowerLedState(GameState.Playing);
            _ui?.ShowBanner($"重试 // 第{CurrentSectorIndex + 1:00}关 {SectorBuilder.GetStaticSectorShortName(CurrentSectorIndex)}", RetroPalette.AmberAccent, 1.0f);
        }

        public void ReturnToTitle()
        {
            ReturnToMainMenu();
        }

        public void ReturnToMainMenu()
        {
            if (_isTransitioning) return;
            LevelProgressManager.LaunchInEditorMode = false;
            CancelPendingRespawn();
            CancelPendingTransition();
            RetroAudioManager.Instance?.PlayUiClick();
            _transitionCoroutine = StartCoroutine(ReturnToMainMenuRoutine());
        }

        private void CancelPendingRespawn()
        {
            if (_respawnCoroutine != null)
            {
                StopCoroutine(_respawnCoroutine);
                _respawnCoroutine = null;
            }
            _isRespawning = false;
        }

        private void CancelPendingTransition()
        {
            if (_transitionCoroutine != null)
            {
                StopCoroutine(_transitionCoroutine);
                _transitionCoroutine = null;
            }
            _isTransitioning = false;
            _cameraRig?.ClearCinematicMode(false);
            _player?.SetCutsceneFreeze(false);
            RetroAudioManager.Instance?.SetPausedDuck(false);
        }

        private IEnumerator ReturnToMainMenuRoutine()
        {
            _isTransitioning = true;
            _hitstopActive = false;
            _hitstopRemaining = 0f;
            _isRespawning = false;
            _player?.SetControlEnabled(false);
            RetroAudioManager.Instance?.SetPausedDuck(false);

            try
            {
                if (_ui != null)
                    yield return _ui.FadeRoutine(0f, 1f, 0.22f);

                Time.timeScale = 1f;
                SceneManager.LoadScene("MainMenu");
            }
            finally
            {
                Time.timeScale = 1f;
                _isTransitioning = false;
                _transitionCoroutine = null;
            }
        }

        public void SetCheckpoint(Vector3 pos)
        {
            _checkpointPos = pos;
            _ui?.ShowBanner("已保存检查点", RetroPalette.AmberAccent, 0.9f);
        }

        public bool OnStarCollected(int starIndex, Vector3 pos)
        {
            if (State != GameState.Playing || _isTransitioning || _isRespawning || _editorTestCleared) return false;
            if (!_collectedStarIndices.Add(starIndex)) return false;

            SectorStarsCollected++;
            RunStarsCollected++;

            string msg = (SectorStarsTotal > 0 && SectorStarsCollected >= SectorStarsTotal)
                ? $"集齐全部星星 {SectorStarsCollected}/{SectorStarsTotal}!"
                : $"获得星星 {SectorStarsCollected}/{SectorStarsTotal}";
            _ui?.ShowBanner(msg, RetroPalette.AmberBright, 0.95f);
            return true;
        }

        private void UpdateMechanicTutorials()
        {
            if (!LevelProgressManager.HasSeenDashResetTutorial && _sectorBuilder != null && _player != null)
            {
                IReadOnlyList<DashRefreshNode> nodes = _sectorBuilder.DashNodes;
                Vector3 playerPos = _player.transform.position;
                for (int i = 0; i < nodes.Count; i++)
                {
                    DashRefreshNode node = nodes[i];
                    if (node == null || !node.IsAvailable) continue;
                    Vector3 nodePos = node.transform.position;
                    if (Mathf.Abs(nodePos.x - playerPos.x) <= 6.8f &&
                        Mathf.Abs(nodePos.y - playerPos.y) <= 4.5f)
                    {
                        NotifyDashResetEncountered();
                        break;
                    }
                }
            }

            if (!LevelProgressManager.HasSeenDropThroughTutorial &&
                _player != null &&
                _player.HasSafeDropBelowOneWay())
            {
                TriggerDropThroughTutorial();
            }
        }

        public void NotifyDashResetEncountered()
        {
            if (State != GameState.Playing || _isTransitioning || _isRespawning || _editorTestCleared) return;
            if (LevelProgressManager.HasSeenDashResetTutorial) return;

            LevelProgressManager.MarkDashResetTutorialSeen();
            Sprite icon = null;
            if (_sectorBuilder != null)
                _sectorBuilder.TryGetTileVisual('D', out icon, out _, out _);

            _ui?.ShowTutorialTip("[提示] 冲刺重置: 空中触碰晶核可立即刷新冲刺", icon, RetroPalette.AmberBright, 4.2f);
            RetroAudioManager.Instance?.PlayUiClick();
        }

        public void OnOneWayDropThroughPerformed()
        {
            TriggerDropThroughTutorial();
        }

        private void TriggerDropThroughTutorial()
        {
            if (State != GameState.Playing || _isTransitioning || _isRespawning || _editorTestCleared) return;
            if (LevelProgressManager.HasSeenDropThroughTutorial) return;

            LevelProgressManager.MarkDropThroughTutorialSeen();
            Sprite icon = null;
            if (_sectorBuilder != null)
                _sectorBuilder.TryGetTileVisual('-', out icon, out _, out _);

            _ui?.ShowTutorialTip("[提示] 单向平台: 按 S/↓ + 空格 可向下穿过下落", icon, RetroPalette.PhosphorBright, 4.0f, -6f);
            RetroAudioManager.Instance?.PlayUiClick();
        }

        public void OnDoorUnlocked(int channel, Vector3 pos)
        {
            if (State != GameState.Playing || _isTransitioning || _isRespawning || _editorTestCleared || _sectorBuilder == null) return;
            bool opened = _sectorBuilder.UnlockDoorChannel(channel);
            if (opened)
            {
                RetroCameraRig.Instance?.Shake(0.14f, 0.14f);
                _ui?.ShowBanner($"通道{channel}权限已开启 // 闸门打开", RetroPalette.PhosphorBright, 1.0f);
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
            if (State != GameState.Playing || _isRespawning || _isTransitioning || _editorTestCleared) return;
            _respawnCoroutine = StartCoroutine(DeathRespawnRoutine());
        }

        private IEnumerator DeathRespawnRoutine()
        {
            _isRespawning = true;
            try
            {
                _hitstopActive = false;
                _hitstopRemaining = 0f;
                if (State == GameState.Playing)
                    Time.timeScale = 1f;
                CrashCount++;
                _player.SetControlEnabled(false);
                _player.SetDeadVisual();

                RetroVfxManager.Instance?.PlayDeathExplosion(_player.transform.position);
                RetroAudioManager.Instance?.PlayDeath();
                RetroCameraRig.Instance?.Shake(0.32f, 0.28f);
                _bezel?.TriggerCrashGlitch(0.35f);
                _ui?.ShowBanner("程序崩溃! 正在重启...", RetroPalette.CrimsonHazard, 0.45f);

                float t = 0f;
                while (t < 0.35f)
                {
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }

                _hitstopActive = false;
                _hitstopRemaining = 0f;
                if (State == GameState.Playing)
                    Time.timeScale = 1f;
                _sectorBuilder.ResetDynamicObjects(_checkpointPos);
                _player.ResetForSpawn(_checkpointPos);
                _player.SetControlEnabled(true);
                _cameraRig.SnapToTarget();
                _bezel?.SetPowerLedState(GameState.Playing);
            }
            finally
            {
                _isRespawning = false;
                _respawnCoroutine = null;
            }
        }

        public bool OnSectorCleared(Vector3? exitWorldPos = null)
        {
            if (State != GameState.Playing || _isTransitioning || _isRespawning || _editorTestCleared || _sectorBuilder == null) return false;

            if (_sectorBuilder.ActiveBoss != null)
            {
                float exitX = exitWorldPos.HasValue ? exitWorldPos.Value.x : _player.transform.position.x;
                _transitionCoroutine = StartCoroutine(BossPowerDownClearRoutine(_sectorBuilder.ActiveBoss, exitX));
                return true;
            }

            if (IsEditorPlaytest)
            {
                _editorTestCleared = true;
                RetroAudioManager.Instance?.PlaySectorClear();
                _player.HaltForCutscene(0);
                _player.SetCutsceneFreeze(true);
                _ui?.FlashColor(RetroPalette.WithAlpha(RetroPalette.PhosphorBright, 0.42f), 0.28f);
                _ui?.ShowBanner("通关成功! [TAB/ESC]返回编辑  [R]重试", RetroPalette.AmberBright, 4.0f);
                RetroVfxManager.Instance?.PlaySectorClearBurst(_player.transform.position + Vector3.up * 0.5f);
                return true;
            }

            LevelProgressManager.MarkSectorCleared(CurrentSectorIndex);
            LevelProgressManager.RecordSectorStars(CurrentSectorIndex, SectorStarsCollected);
            _sectorsClearedInRun++;

            RetroAudioManager.Instance?.PlaySectorClear();
            _player.SetControlEnabled(false);
            _ui?.FlashColor(RetroPalette.WithAlpha(RetroPalette.PhosphorBright, 0.42f), 0.28f);

            if (CurrentSectorIndex + 1 < _sectorBuilder.SectorCount)
            {
                _player.HaltForCutscene(0);
                _player.SetCutsceneFreeze(true);
                _transitionCoroutine = StartCoroutine(NextSectorRoutine());
            }
            else
            {
                FinishGame();
            }
            return true;
        }

        private IEnumerator NextSectorRoutine()
        {
            _isTransitioning = true;
            try
            {
                _player.SetCutsceneFreeze(true);
                _ui?.ShowBanner("关卡通过! 下一关已解锁", RetroPalette.PhosphorBright, 0.85f);
                yield return new WaitForSecondsRealtime(0.55f);

                yield return _ui?.FadeRoutine(0f, 1f, 0.22f);

                CurrentSectorIndex++;
                _sectorBuilder.LoadSector(CurrentSectorIndex);
                RetroVfxManager.Instance?.ClearAll();
                BeginSectorStarTracking();
                _checkpointPos = _sectorBuilder.SpawnPosition;
                _player.ResetForSpawn(_checkpointPos);
                _player.SetCutsceneFreeze(true);
                _cameraRig.SetLevelBounds(_sectorBuilder.CurrentBounds);
                _cameraRig.SnapToTarget();

                yield return _ui?.FadeRoutine(1f, 0f, 0.22f);

                Time.timeScale = 1f;
                EventSystem.current?.SetSelectedGameObject(null);
                _player.SetCutsceneFreeze(false);
                _player.ClearDebugInput();
                _player.SetControlEnabled(true);
                _bezel?.SetKeyHintText(PlayKeyHintText);
                ShowSectorEntryBanner(CurrentSectorIndex);
            }
            finally
            {
                _isTransitioning = false;
                _transitionCoroutine = null;
            }
        }

        private void FinishGame()
        {
            State = GameState.Ended;
            Time.timeScale = 1f;
            _hitstopActive = false;
            EventSystem.current?.SetSelectedGameObject(null);

            bool isFullRun = _startedFromFirstSector && _sectorsClearedInRun >= _sectorBuilder.SectorCount;
            IsNewBest = isFullRun && LevelProgressManager.TryRecordBestRunTime(RunTime);
            BestTime = LevelProgressManager.GetBestRunTime();

            string rank = isFullRun ? ComputeRank(RunTime, CrashCount, _sectorsClearedInRun) : string.Empty;
            _ui?.ShowEnded(RunTime, CrashCount, RunStarsCollected, RunStarsTotal, BestTime, rank, IsNewBest, isFullRun, _runStartSector, _sectorBuilder.SectorCount);
            _bezel?.SetPowerLedState(GameState.Ended);
            RetroVfxManager.Instance?.PlaySectorClearBurst(_player.transform.position + Vector3.up * 0.5f);
        }

        private IEnumerator BossPowerDownClearRoutine(MainframeChaseBoss boss, float exitX)
        {
            _isTransitioning = true;
            _player.HaltForCutscene(-1);
            _player.SetCutsceneFreeze(true);

            try
            {
                if (!IsEditorPlaytest)
                {
                    LevelProgressManager.MarkSectorCleared(CurrentSectorIndex);
                    LevelProgressManager.RecordSectorStars(CurrentSectorIndex, SectorStarsCollected);
                    _sectorsClearedInRun++;
                }

                RetroAudioManager.Instance?.PlayPowerBreaker();
                _ui?.FlashColor(RetroPalette.WithAlpha(RetroPalette.AmberBright, 0.55f), 0.30f);
                _cameraRig.Shake(0.22f, 0.18f);
                _ui?.ShowBanner("拉下断路器 // 正在切断电源", RetroPalette.AmberBright, 1.2f);

                boss.BeginPowerDownFraming(exitX);
                yield return StartCoroutine(boss.MoveToFramingSpotRoutine(0.32f));
                yield return StartCoroutine(_cameraRig.PanAndZoomToTarget(boss.transform, 6.20f, 0.72f, new Vector2(1.8f, 3.3f)));

                RetroAudioManager.Instance?.SetPausedDuck(true);
                _bezel?.TriggerDegauss();
                _ui?.ShowBanner("首领电量: 0% // 强制关机中", RetroPalette.CrimsonHazard, 1.55f);
                yield return StartCoroutine(boss.PlayPowerDownCutsceneRoutine());

                RetroAudioManager.Instance?.PlaySectorClear();
                _ui?.FlashColor(RetroPalette.WithAlpha(RetroPalette.PhosphorBright, 0.42f), 0.30f);
                _ui?.ShowBanner("警卫已离线 // 核心已安全", RetroPalette.PhosphorBright, 1.35f);
                RetroVfxManager.Instance?.PlaySectorClearBurst(boss.transform.position + Vector3.up * 0.4f);
                yield return new WaitForSecondsRealtime(1.15f);
            }
            finally
            {
                RetroAudioManager.Instance?.SetPausedDuck(false);
                _isTransitioning = false;
                _transitionCoroutine = null;
            }

            if (IsEditorPlaytest)
            {
                _editorTestCleared = true;
                // Keep player safely frozen in editor playtest so residual hazards cannot kill & revive Boss; press [R] or [TAB/ESC]
                _cameraRig.ClearCinematicMode(false);
                _ui?.ShowBanner("通关成功! [TAB/ESC]返回编辑  [R]重试", RetroPalette.AmberBright, 4.0f);
            }
            else if (CurrentSectorIndex + 1 < _sectorBuilder.SectorCount)
            {
                _player.SetControlEnabled(false);
                _cameraRig.ClearCinematicMode(false);
                _transitionCoroutine = StartCoroutine(NextSectorRoutine());
            }
            else
            {
                // Keep wrecked boss framing as dramatic background during Ending overlay
                FinishGame();
            }
        }

        private void ShowSectorEntryBanner(int sectorIndex)
        {
            if (_sectorBuilder == null) return;
            if (_sectorBuilder.ActiveBoss != null)
            {
                _ui?.ShowBanner($"第{(sectorIndex + 1):00}关 // 检测到主机警卫 // 快逃!", RetroPalette.CrimsonHazard, 1.8f);
                return;
            }
            Color accent = RetroPalette.PhosphorMain;
            switch (_sectorBuilder.GetSectorTheme(sectorIndex))
            {
                case SectorTheme.AmberTerminal:
                    accent = RetroPalette.AmberBright;
                    break;
                case SectorTheme.CrimsonAlert:
                    accent = RetroPalette.CrimsonHazard;
                    break;
            }
            string title = $"第{(sectorIndex + 1):00}关 // {SectorBuilder.GetStaticSectorShortName(sectorIndex)} [{_sectorBuilder.GetSectorTag(sectorIndex)}]";
            _ui?.ShowBanner(title, accent, 1.5f);
        }

        private static string ComputeRank(float time, int crashes, int sectorsCleared)
        {
            int s = Mathf.Max(1, sectorsCleared);
            if (crashes == 0 && time <= s * 21f) return "S+";
            if (crashes <= s && time <= s * 33f) return "S";
            if (crashes <= s * 2 + 1 && time <= s * 50f) return "A";
            return "B";
        }

        private IEnumerator TransitionRoutine(System.Action onMid)
        {
            _isTransitioning = true;
            try
            {
                if (_ui != null)
                    yield return _ui.FadeRoutine(0f, 1f, 0.22f);
                else
                    yield return null;

                onMid?.Invoke();

                if (_ui != null)
                    yield return _ui.FadeRoutine(1f, 0f, 0.25f);
            }
            finally
            {
                _isTransitioning = false;
                _transitionCoroutine = null;
            }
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
