using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Phosphor94
{
    /// <summary>
    /// Controls the standalone Bot Rush MainMenu CRT scene:
    /// Main Menu, Level Select (with unlocked/cleared/locked states), and Settings panels.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class MainMenuController : MonoBehaviour
    {
        [System.Serializable]
        public class LevelRowWidgets
        {
            public Button RowButton;
            public Image BorderImage;
            public Image FillImage;
            public Image IconImage;
            public Text TitleText;
            public Image[] StarIcons;
            public Text StatusText;
        }

        [Header("Root Panels")]
        [SerializeField] private GameObject _mainMenuPanel;
        [SerializeField] private GameObject _levelSelectPanel;
        [SerializeField] private GameObject _settingsPanel;

        [Header("Main Menu Elements")]
        [SerializeField] private Image _mascotImage;
        [SerializeField] private Sprite _mascotIdle0;
        [SerializeField] private Sprite _mascotIdle1;
        [SerializeField] private Button _startButton;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _quitButton;
        [SerializeField] private Text _progressFooterText;

        [Header("Level Select Elements")]
        [SerializeField] private Text _levelSelectHeaderText;
        [SerializeField] private Text _levelFeedbackText;
        [SerializeField] private Button _levelBackButton;
        [SerializeField] private LevelRowWidgets[] _levelRows;
        [SerializeField] private Sprite _playIconSprite;
        [SerializeField] private Sprite _checkIconSprite;
        [SerializeField] private Sprite _lockIconSprite;
        [SerializeField] private Sprite _starFilledSprite;
        [SerializeField] private Sprite _starEmptySprite;

        [Header("Settings Elements")]
        [SerializeField] private CrtSlider _musicSlider;
        [SerializeField] private Text _musicValueText;
        [SerializeField] private CrtSlider _sfxSlider;
        [SerializeField] private Text _sfxValueText;
        [SerializeField] private Button _crtToggleButton;
        [SerializeField] private Text _crtToggleLabel;
        [SerializeField] private Button _shakeToggleButton;
        [SerializeField] private Text _shakeToggleLabel;
        [SerializeField] private Button _resetProgressButton;
        [SerializeField] private Text _resetProgressLabel;
        [SerializeField] private Button _settingsBackButton;

        [Header("Overlay & Bezel")]
        [SerializeField] private Image _fadeOverlay;
        [SerializeField] private MonitorBezelController _bezel;

        private bool _isTransitioning;
        private bool _resetConfirmPending;
        private bool _resetCompletedNotice;
        private Vector2 _mascotBasePos;
        private Vector2[] _rowBasePositions;
        private Coroutine[] _rowShakeCoroutines;

        private static readonly Color LockedFillColor = new Color(0.031f, 0.071f, 0.031f, 1f);       // #081208
        private static readonly Color LockedHighlightColor = new Color(0.095f, 0.068f, 0.031f, 1f);
        private static readonly Color LockedPressedColor = new Color(0.165f, 0.065f, 0.045f, 1f);
        private static readonly Color LockedStatusColor = new Color(1.0f, 0.34f, 0.28f, 0.90f);

        private void Awake()
        {
            if (_mascotImage != null)
                _mascotBasePos = _mascotImage.rectTransform.anchoredPosition;

            if (_levelRows != null)
            {
                _rowBasePositions = new Vector2[_levelRows.Length];
                _rowShakeCoroutines = new Coroutine[_levelRows.Length];
                for (int i = 0; i < _levelRows.Length; i++)
                {
                    RectTransform rt = GetRowRootRect(i);
                    if (rt != null)
                        _rowBasePositions[i] = rt.anchoredPosition;
                }
            }

            if (_fadeOverlay != null)
                _fadeOverlay.color = RetroPalette.WithAlpha(RetroPalette.ScreenBg, 0f);

            WireListeners();
        }

        private void Start()
        {
            Time.timeScale = 1f;
            RetroAudioManager.Instance?.SetPausedDuck(false);
            _bezel?.SetPowerLedState(GameState.Title);
            _bezel?.PlayBootAnimation();
            SyncSettingsUi();
            ShowMainMenu();
        }

        private void WireListeners()
        {
            if (_startButton != null)
                _startButton.onClick.AddListener(() =>
                {
                    if (_isTransitioning) return;
                    RetroAudioManager.Instance?.PlayUiClick();
                    ShowLevelSelect();
                });

            if (_settingsButton != null)
                _settingsButton.onClick.AddListener(() =>
                {
                    if (_isTransitioning) return;
                    RetroAudioManager.Instance?.PlayUiClick();
                    ShowSettings();
                });

            if (_quitButton != null)
                _quitButton.onClick.AddListener(OnQuitClicked);

            if (_levelBackButton != null)
                _levelBackButton.onClick.AddListener(() =>
                {
                    if (_isTransitioning) return;
                    RetroAudioManager.Instance?.PlayUiClick();
                    ShowMainMenu();
                });

            if (_levelRows != null)
            {
                for (int i = 0; i < _levelRows.Length; i++)
                {
                    int captured = i;
                    if (_levelRows[i] != null && _levelRows[i].RowButton != null)
                    {
                        _levelRows[i].RowButton.onClick.AddListener(() => OnLevelRowClicked(captured));
                    }
                }
            }

            if (_musicSlider != null)
            {
                _musicSlider.onValueChanged.AddListener(val =>
                {
                    GameSettings.MusicVolume = val;
                    if (_musicValueText != null)
                        _musicValueText.text = $"{Mathf.RoundToInt(val * 100f)}%";
                });
            }

            if (_sfxSlider != null)
            {
                _sfxSlider.onValueChanged.AddListener(val =>
                {
                    GameSettings.SfxVolume = val;
                    if (_sfxValueText != null)
                        _sfxValueText.text = $"{Mathf.RoundToInt(val * 100f)}%";
                });
            }

            if (_crtToggleButton != null)
            {
                _crtToggleButton.onClick.AddListener(() =>
                {
                    GameSettings.CrtEffectEnabled = !GameSettings.CrtEffectEnabled;
                    RetroAudioManager.Instance?.PlayUiClick();
                    SyncSettingsUi();
                });
            }

            if (_shakeToggleButton != null)
            {
                _shakeToggleButton.onClick.AddListener(() =>
                {
                    GameSettings.ScreenShakeEnabled = !GameSettings.ScreenShakeEnabled;
                    RetroAudioManager.Instance?.PlayUiClick();
                    SyncSettingsUi();
                });
            }

            if (_resetProgressButton != null)
                _resetProgressButton.onClick.AddListener(OnResetProgressClicked);

            if (_settingsBackButton != null)
                _settingsBackButton.onClick.AddListener(() =>
                {
                    if (_isTransitioning) return;
                    RetroAudioManager.Instance?.PlayUiClick();
                    ShowMainMenu();
                });
        }

        private void Update()
        {
            AnimateMascot();

            if (_isTransitioning) return;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                bool inSubPanel =
                    (_levelSelectPanel != null && _levelSelectPanel.activeSelf) ||
                    (_settingsPanel != null && _settingsPanel.activeSelf);
                if (inSubPanel)
                {
                    RetroAudioManager.Instance?.PlayUiClick();
                    ShowMainMenu();
                }
            }
        }

        private void AnimateMascot()
        {
            if (_mascotImage == null || !_mascotImage.gameObject.activeInHierarchy) return;
            float t = Time.unscaledTime;
            bool frame1 = (Mathf.FloorToInt(t * 2.2f) % 2) == 1;
            if (_mascotIdle0 != null && _mascotIdle1 != null)
            {
                _mascotImage.sprite = frame1 ? _mascotIdle1 : _mascotIdle0;
            }
            float bobY = Mathf.Sin(t * 3.1f) * 3f;
            _mascotImage.rectTransform.anchoredPosition = _mascotBasePos + new Vector2(0f, bobY);
        }

        public void ShowMainMenu()
        {
            _resetConfirmPending = false;
            _resetCompletedNotice = false;
            StopAllRowShakes();

            SetActive(_mainMenuPanel, true);
            SetActive(_levelSelectPanel, false);
            SetActive(_settingsPanel, false);

            RefreshProgressFooter();
            SelectButton(_startButton);
        }

        public void ShowLevelSelect()
        {
            _resetConfirmPending = false;
            _resetCompletedNotice = false;
            StopAllRowShakes();

            SetActive(_mainMenuPanel, false);
            SetActive(_levelSelectPanel, true);
            SetActive(_settingsPanel, false);

            RefreshLevelRows();
            if (_levelFeedbackText != null)
            {
                _levelFeedbackText.text = "SELECT AN UNLOCKED SECTOR";
                _levelFeedbackText.color = RetroPalette.PhosphorMain;
            }

            if (_levelRows != null && _levelRows.Length > 0 && _levelRows[0] != null)
                SelectButton(_levelRows[0].RowButton);
        }

        public void ShowSettings()
        {
            _resetConfirmPending = false;
            _resetCompletedNotice = false;
            StopAllRowShakes();

            SetActive(_mainMenuPanel, false);
            SetActive(_levelSelectPanel, false);
            SetActive(_settingsPanel, true);

            SyncSettingsUi();
            SelectButton(_settingsBackButton);
        }

        private void RefreshProgressFooter()
        {
            if (_progressFooterText == null) return;
            float best = LevelProgressManager.GetBestRunTime();
            string bestStr = best >= 0f ? GameManager.FormatTime(best) : "--:--.--";
            _progressFooterText.text =
                $"CLR:{LevelProgressManager.ClearedCount}/{LevelProgressManager.TotalSectors}  *{LevelProgressManager.TotalCollectedStars}/{LevelProgressManager.TotalPossibleStars}  BEST:{bestStr}";
        }

        private void RefreshLevelRows()
        {
            if (_levelSelectHeaderText != null)
            {
                _levelSelectHeaderText.text =
                    $"SELECT SECTOR [{LevelProgressManager.UnlockedCount}/{LevelProgressManager.TotalSectors}]";
            }

            if (_levelRows == null) return;
            for (int i = 0; i < _levelRows.Length; i++)
            {
                LevelRowWidgets row = _levelRows[i];
                if (row == null) continue;

                bool unlocked = LevelProgressManager.IsSectorUnlocked(i);
                bool cleared = LevelProgressManager.IsSectorCleared(i);
                int sectorStars = LevelProgressManager.GetSectorStars(i);
                string shortName = SectorBuilder.GetStaticSectorShortName(i);

                if (row.StarIcons != null)
                {
                    for (int s = 0; s < row.StarIcons.Length; s++)
                    {
                        Image starImg = row.StarIcons[s];
                        if (starImg == null) continue;
                        bool filled = unlocked && s < sectorStars;
                        starImg.sprite = filled ? _starFilledSprite : _starEmptySprite;
                        if (filled)
                            starImg.color = RetroPalette.AmberBright;
                        else
                            starImg.color = unlocked ? RetroPalette.PhosphorMain : RetroPalette.WithAlpha(RetroPalette.PhosphorDark, 0.55f);
                    }
                }

                if (row.RowButton != null)
                {
                    row.RowButton.interactable = true;
                    ColorBlock cb = row.RowButton.colors;
                    if (unlocked)
                    {
                        cb.normalColor = RetroPalette.BgCodeDim;
                        cb.highlightedColor = RetroPalette.PhosphorDark;
                        cb.selectedColor = RetroPalette.PhosphorDark;
                        cb.pressedColor = RetroPalette.PhosphorMain;
                    }
                    else
                    {
                        cb.normalColor = LockedFillColor;
                        cb.highlightedColor = LockedHighlightColor;
                        cb.selectedColor = LockedHighlightColor;
                        cb.pressedColor = LockedPressedColor;
                    }
                    cb.fadeDuration = 0.06f;
                    row.RowButton.colors = cb;
                }

                if (unlocked)
                {
                    if (row.BorderImage != null)
                        row.BorderImage.color = RetroPalette.PhosphorMain;
                    if (row.FillImage != null)
                        row.FillImage.color = Color.white;
                    if (row.IconImage != null)
                    {
                        row.IconImage.sprite = cleared ? _checkIconSprite : _playIconSprite;
                        row.IconImage.color = RetroPalette.PhosphorBright;
                    }
                    if (row.TitleText != null)
                    {
                        row.TitleText.text = $"{(i + 1):00} {shortName}";
                        row.TitleText.color = RetroPalette.PhosphorBright;
                    }
                    if (row.StatusText != null)
                    {
                        row.StatusText.text = cleared ? "[CLEAR]" : "[PLAY]";
                        row.StatusText.color = cleared ? RetroPalette.AmberBright : RetroPalette.PhosphorBright;
                    }
                }
                else
                {
                    if (row.BorderImage != null)
                        row.BorderImage.color = RetroPalette.PhosphorDark;
                    if (row.FillImage != null)
                        row.FillImage.color = Color.white;
                    if (row.IconImage != null)
                    {
                        row.IconImage.sprite = _lockIconSprite;
                        row.IconImage.color = RetroPalette.AmberAccent;
                    }
                    if (row.TitleText != null)
                    {
                        row.TitleText.text = $"{(i + 1):00} {shortName}";
                        row.TitleText.color = RetroPalette.PhosphorDark;
                    }
                    if (row.StatusText != null)
                    {
                        row.StatusText.text = "[LOCKED]";
                        row.StatusText.color = LockedStatusColor;
                    }
                }
            }
        }

        private void OnLevelRowClicked(int index)
        {
            if (_isTransitioning) return;

            if (!LevelProgressManager.IsSectorUnlocked(index))
            {
                RetroAudioManager.Instance?.PlayLocked();
                TriggerRowShake(index);
                if (_levelFeedbackText != null)
                {
                    _levelFeedbackText.text = "LOCKED // CLEAR PREVIOUS SECTOR";
                    _levelFeedbackText.color = RetroPalette.CrimsonHazard;
                }
                return;
            }

            StartCoroutine(LaunchSectorRoutine(index));
        }

        private IEnumerator LaunchSectorRoutine(int sectorIndex)
        {
            _isTransitioning = true;
            RetroAudioManager.Instance?.PlayBoot();
            LevelProgressManager.PendingStartSector = sectorIndex;

            if (_fadeOverlay != null)
            {
                Color c = RetroPalette.ScreenBg;
                yield return Ease.Tween(0.24f, t =>
                {
                    _fadeOverlay.color = RetroPalette.WithAlpha(c, t);
                }, Ease.InOutQuad, true);
            }

            SceneManager.LoadScene("SampleScene");
        }

        private void SyncSettingsUi()
        {
            if (_musicSlider != null)
            {
                float mv = GameSettings.MusicVolume;
                _musicSlider.SetValueWithoutNotify(mv);
                if (_musicValueText != null) _musicValueText.text = $"{Mathf.RoundToInt(mv * 100f)}%";
            }

            if (_sfxSlider != null)
            {
                float sv = GameSettings.SfxVolume;
                _sfxSlider.SetValueWithoutNotify(sv);
                if (_sfxValueText != null) _sfxValueText.text = $"{Mathf.RoundToInt(sv * 100f)}%";
            }

            if (_crtToggleLabel != null)
            {
                bool on = GameSettings.CrtEffectEnabled;
                _crtToggleLabel.text = on ? "CRT FX: ON" : "CRT FX: OFF";
                _crtToggleLabel.color = on ? RetroPalette.PhosphorBright : RetroPalette.AmberAccent;
            }

            if (_shakeToggleLabel != null)
            {
                bool on = GameSettings.ScreenShakeEnabled;
                _shakeToggleLabel.text = on ? "SHAKE: ON" : "SHAKE: OFF";
                _shakeToggleLabel.color = on ? RetroPalette.PhosphorBright : RetroPalette.AmberAccent;
            }

            if (_resetProgressLabel != null)
            {
                if (_resetCompletedNotice)
                {
                    _resetProgressLabel.text = "PROGRESS RESET!";
                    _resetProgressLabel.color = RetroPalette.AmberBright;
                }
                else if (_resetConfirmPending)
                {
                    _resetProgressLabel.text = "CONFIRM RESET?";
                    _resetProgressLabel.color = RetroPalette.CrimsonHazard;
                }
                else
                {
                    _resetProgressLabel.text = "RESET PROGRESS";
                    _resetProgressLabel.color = RetroPalette.AmberAccent;
                }
            }
        }

        private void OnResetProgressClicked()
        {
            if (!_resetConfirmPending)
            {
                _resetConfirmPending = true;
                _resetCompletedNotice = false;
                RetroAudioManager.Instance?.PlayUiClick();
                SyncSettingsUi();
                return;
            }

            _resetConfirmPending = false;
            _resetCompletedNotice = true;
            LevelProgressManager.ResetProgress();
            RetroAudioManager.Instance?.PlayUiClick();
            SyncSettingsUi();
            RefreshProgressFooter();
        }

        private void OnQuitClicked()
        {
            if (_isTransitioning) return;
            RetroAudioManager.Instance?.PlayUiClick();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private RectTransform GetRowRootRect(int index)
        {
            if (_levelRows == null || index < 0 || index >= _levelRows.Length) return null;
            LevelRowWidgets row = _levelRows[index];
            if (row == null) return null;
            if (row.BorderImage != null) return row.BorderImage.rectTransform;
            if (row.RowButton != null) return row.RowButton.GetComponent<RectTransform>();
            return null;
        }

        private void TriggerRowShake(int index)
        {
            RectTransform rt = GetRowRootRect(index);
            if (rt == null || _rowShakeCoroutines == null || _rowBasePositions == null) return;

            if (_rowShakeCoroutines[index] != null)
            {
                StopCoroutine(_rowShakeCoroutines[index]);
                rt.anchoredPosition = _rowBasePositions[index];
            }
            _rowShakeCoroutines[index] = StartCoroutine(RowShakeRoutine(index, rt));
        }

        private IEnumerator RowShakeRoutine(int index, RectTransform rt)
        {
            Vector2 basePos = _rowBasePositions[index];
            float duration = 0.28f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float norm = Mathf.Clamp01(elapsed / duration);
                float decay = 1f - norm;
                float offsetX = Mathf.Sin(norm * Mathf.PI * 6f) * 6f * decay;
                rt.anchoredPosition = basePos + new Vector2(offsetX, 0f);
                yield return null;
            }
            rt.anchoredPosition = basePos;
            _rowShakeCoroutines[index] = null;
        }

        private void StopAllRowShakes()
        {
            if (_rowShakeCoroutines == null || _rowBasePositions == null) return;
            for (int i = 0; i < _rowShakeCoroutines.Length; i++)
            {
                if (_rowShakeCoroutines[i] != null)
                {
                    StopCoroutine(_rowShakeCoroutines[i]);
                    _rowShakeCoroutines[i] = null;
                }
                RectTransform rt = GetRowRootRect(i);
                if (rt != null) rt.anchoredPosition = _rowBasePositions[i];
            }
        }

        private static void SetActive(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active)
                go.SetActive(active);
        }

        private static void SelectButton(Button btn)
        {
            if (btn == null || EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(btn.gameObject);
        }
    }
}
