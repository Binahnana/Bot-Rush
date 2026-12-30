using System;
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
    /// Deterministic keyboard navigation (W/S/Arrows, Space/Enter, A/D, Esc) synced seamlessly with mouse hover & clicks.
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

        private sealed class MenuHoverTarget : MonoBehaviour, IPointerEnterHandler
        {
            private Action _onEnter;
            public void Init(Action onEnter) => _onEnter = onEnter;
            public void OnPointerEnter(PointerEventData eventData) => _onEnter?.Invoke();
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
        [SerializeField] private Button _editorButton;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _quitButton;
        [SerializeField] private Text _progressFooterText;

        [Header("Level Select Elements")]
        [SerializeField] private Text _levelSelectHeaderText;
        [SerializeField] private Text _levelFeedbackText;
        [SerializeField] private Button _prevPageButton;
        [SerializeField] private Button _nextPageButton;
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
        [SerializeField] private Button _unlockAllButton;
        [SerializeField] private Text _unlockAllLabel;
        [SerializeField] private Button _resetProgressButton;
        [SerializeField] private Text _resetProgressLabel;
        [SerializeField] private Button _settingsBackButton;

        [Header("Overlay & Bezel")]
        [SerializeField] private Image _fadeOverlay;
        [SerializeField] private MonitorBezelController _bezel;

        private const int RowsPerPage = 4;
        private const string CursorPrefix = "> ";

        private int _currentPage = 0;
        private int _mainMenuIndex = 0;
        private int _levelSelectIndex = 0;
        private int _settingsIndex = 0;
        private int _visibleLevelRowCount = 0;

        private bool _isTransitioning;
        private bool _resetConfirmPending;
        private bool _resetCompletedNotice;
        private bool _unlockCompletedNotice;
        private Vector2 _mascotBasePos;
        private Vector2[] _rowBasePositions;
        private Coroutine[] _rowShakeCoroutines;

        private Button[] _mainButtons;
        private string[] _mainButtonBaseLabels;
        private Color[] _mainButtonBaseBorders;
        private Color[] _mainButtonBaseTextColors;

        private Text _levelBackLabel;
        private string _levelBackBaseLabel = "返回";
        private Text _settingsBackLabel;
        private string _settingsBackBaseLabel = "返回";
        private Text _musicLabel;
        private Image _musicFillImage;
        private Text _sfxLabel;
        private Image _sfxFillImage;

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

            DisableAutoNavigationRecursive();
#if UNITY_WEBGL && !UNITY_EDITOR
            ApplyWebGLMainMenuLayout();
#endif
            CacheUiVisualRefs();
            WireListeners();
            WireHoverSync();
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        private void ApplyWebGLMainMenuLayout()
        {
            if (_quitButton != null)
            {
                if (_quitButton.transform.parent != null && _quitButton.transform.parent.name.Contains("_Border"))
                    _quitButton.transform.parent.gameObject.SetActive(false);
                else
                    _quitButton.gameObject.SetActive(false);
            }

            Button[] remaining = { _startButton, _editorButton, _settingsButton };
            for (int i = 0; i < remaining.Length; i++)
            {
                Button btn = remaining[i];
                if (btn != null && btn.transform.parent is RectTransform borderRt)
                {
                    borderRt.anchoredPosition += new Vector2(0f, -18f);
                }
            }
        }
#endif

        private void Start()
        {
            Time.timeScale = 1f;
            ClearEventFocus();
            RetroAudioManager.Instance?.SetPausedDuck(false);
            _bezel?.SetPowerLedState(GameState.Title);
            _bezel?.PlayBootAnimation();
            SyncSettingsUi();
            ShowMainMenu();
        }

        private void DisableAutoNavigationRecursive()
        {
            var navNone = new Navigation { mode = Navigation.Mode.None };
            foreach (var sel in GetComponentsInChildren<Selectable>(true))
            {
                if (sel != null)
                    sel.navigation = navNone;
            }
        }

        private void CacheUiVisualRefs()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            _mainButtons = new[] { _startButton, _editorButton, _settingsButton };
#else
            _mainButtons = new[] { _startButton, _editorButton, _settingsButton, _quitButton };
#endif
            _mainButtonBaseLabels = new string[_mainButtons.Length];
            _mainButtonBaseBorders = new Color[_mainButtons.Length];
            _mainButtonBaseTextColors = new Color[_mainButtons.Length];

            for (int i = 0; i < _mainButtons.Length; i++)
            {
                Button btn = _mainButtons[i];
                if (btn == null) continue;
                Text lbl = btn.GetComponentInChildren<Text>(true);
                _mainButtonBaseLabels[i] = StripCursor(lbl != null ? lbl.text : string.Empty);
                _mainButtonBaseTextColors[i] = lbl != null ? lbl.color : RetroPalette.PhosphorBright;
                Image border = GetButtonBorder(btn);
                _mainButtonBaseBorders[i] = border != null ? border.color : RetroPalette.PhosphorDark;
            }

            if (_levelBackButton != null)
            {
                _levelBackLabel = _levelBackButton.GetComponentInChildren<Text>(true);
                if (_levelBackLabel != null)
                    _levelBackBaseLabel = StripCursor(_levelBackLabel.text);
            }

            if (_settingsBackButton != null)
            {
                _settingsBackLabel = _settingsBackButton.GetComponentInChildren<Text>(true);
                if (_settingsBackLabel != null)
                    _settingsBackBaseLabel = StripCursor(_settingsBackLabel.text);
            }

            if (_musicSlider != null)
            {
                _musicLabel = FindSliderLabel(_musicSlider);
                if (_musicSlider.fillRect != null)
                    _musicFillImage = _musicSlider.fillRect.GetComponent<Image>();
            }

            if (_sfxSlider != null)
            {
                _sfxLabel = FindSliderLabel(_sfxSlider);
                if (_sfxSlider.fillRect != null)
                    _sfxFillImage = _sfxSlider.fillRect.GetComponent<Image>();
            }
        }

        private void WireHoverSync()
        {
            if (_mainButtons != null)
            {
                for (int i = 0; i < _mainButtons.Length; i++)
                {
                    int idx = i;
                    AttachHover(_mainButtons[i], () =>
                    {
                        if (_mainMenuPanel == null || !_mainMenuPanel.activeSelf || _isTransitioning) return;
                        if (_mainMenuIndex != idx)
                        {
                            _mainMenuIndex = idx;
                            ApplyMainMenuHighlight();
                        }
                    });
                }
            }

            if (_levelRows != null)
            {
                for (int i = 0; i < _levelRows.Length; i++)
                {
                    int slot = i;
                    if (_levelRows[i] != null && _levelRows[i].RowButton != null)
                    {
                        AttachHover(_levelRows[i].RowButton, () =>
                        {
                            if (_levelSelectPanel == null || !_levelSelectPanel.activeSelf || _isTransitioning) return;
                            if (slot < _visibleLevelRowCount && _levelSelectIndex != slot)
                            {
                                _levelSelectIndex = slot;
                                ApplyLevelSelectHighlight();
                            }
                        });
                    }
                }
            }

            AttachHover(_levelBackButton, () =>
            {
                if (_levelSelectPanel == null || !_levelSelectPanel.activeSelf || _isTransitioning) return;
                if (_levelSelectIndex != _visibleLevelRowCount)
                {
                    _levelSelectIndex = _visibleLevelRowCount;
                    ApplyLevelSelectHighlight();
                }
            });

            if (_musicSlider != null && _musicSlider.transform.parent != null)
            {
                AttachHover(_musicSlider.transform.parent.gameObject, () =>
                {
                    if (_settingsPanel == null || !_settingsPanel.activeSelf || _isTransitioning) return;
                    if (_settingsIndex != 0)
                    {
                        _settingsIndex = 0;
                        ClearResetConfirmIfAway(_settingsIndex);
                        ApplySettingsHighlight();
                    }
                });
            }

            if (_sfxSlider != null && _sfxSlider.transform.parent != null)
            {
                AttachHover(_sfxSlider.transform.parent.gameObject, () =>
                {
                    if (_settingsPanel == null || !_settingsPanel.activeSelf || _isTransitioning) return;
                    if (_settingsIndex != 1)
                    {
                        _settingsIndex = 1;
                        ClearResetConfirmIfAway(_settingsIndex);
                        ApplySettingsHighlight();
                    }
                });
            }

            Button[] settingsBtns =
            {
                _crtToggleButton,
                _shakeToggleButton,
                _unlockAllButton,
                _resetProgressButton,
                _settingsBackButton
            };
            for (int i = 0; i < settingsBtns.Length; i++)
            {
                int idx = 2 + i;
                AttachHover(settingsBtns[i], () =>
                {
                    if (_settingsPanel == null || !_settingsPanel.activeSelf || _isTransitioning) return;
                    if (_settingsIndex != idx)
                    {
                        _settingsIndex = idx;
                        ClearResetConfirmIfAway(_settingsIndex);
                        ApplySettingsHighlight();
                    }
                });
            }
        }

        private void WireListeners()
        {
            if (_startButton != null)
                _startButton.onClick.AddListener(() =>
                {
                    if (_isTransitioning)
                    {
                        ClearEventFocus();
                        return;
                    }
                    RetroAudioManager.Instance?.PlayUiClick();
                    ShowLevelSelect();
                    ClearEventFocus();
                });

            if (_editorButton != null)
                _editorButton.onClick.AddListener(() =>
                {
                    if (_isTransitioning)
                    {
                        ClearEventFocus();
                        return;
                    }
                    StartCoroutine(LaunchEditorRoutine());
                    ClearEventFocus();
                });

            if (_settingsButton != null)
                _settingsButton.onClick.AddListener(() =>
                {
                    if (_isTransitioning)
                    {
                        ClearEventFocus();
                        return;
                    }
                    RetroAudioManager.Instance?.PlayUiClick();
                    ShowSettings();
                    ClearEventFocus();
                });

            if (_quitButton != null)
                _quitButton.onClick.AddListener(() =>
                {
                    OnQuitClicked();
                    ClearEventFocus();
                });

            if (_prevPageButton != null)
                _prevPageButton.onClick.AddListener(() =>
                {
                    ChangePage(-1);
                    ClearEventFocus();
                });

            if (_nextPageButton != null)
                _nextPageButton.onClick.AddListener(() =>
                {
                    ChangePage(1);
                    ClearEventFocus();
                });

            if (_levelBackButton != null)
                _levelBackButton.onClick.AddListener(() =>
                {
                    if (_isTransitioning)
                    {
                        ClearEventFocus();
                        return;
                    }
                    RetroAudioManager.Instance?.PlayUiClick();
                    ShowMainMenu();
                    ClearEventFocus();
                });

            if (_levelRows != null)
            {
                for (int i = 0; i < _levelRows.Length; i++)
                {
                    int captured = i;
                    if (_levelRows[i] != null && _levelRows[i].RowButton != null)
                    {
                        _levelRows[i].RowButton.onClick.AddListener(() =>
                        {
                            OnLevelRowClicked(captured);
                            ClearEventFocus();
                        });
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
                    _resetConfirmPending = false;
                    GameSettings.CrtEffectEnabled = !GameSettings.CrtEffectEnabled;
                    RetroAudioManager.Instance?.PlayUiClick();
                    SyncSettingsUi();
                    ClearEventFocus();
                });
            }

            if (_shakeToggleButton != null)
            {
                _shakeToggleButton.onClick.AddListener(() =>
                {
                    _resetConfirmPending = false;
                    GameSettings.ScreenShakeEnabled = !GameSettings.ScreenShakeEnabled;
                    RetroAudioManager.Instance?.PlayUiClick();
                    SyncSettingsUi();
                    ClearEventFocus();
                });
            }

            if (_unlockAllButton != null)
                _unlockAllButton.onClick.AddListener(() =>
                {
                    OnUnlockAllClicked();
                    ClearEventFocus();
                });

            if (_resetProgressButton != null)
                _resetProgressButton.onClick.AddListener(() =>
                {
                    OnResetProgressClicked();
                    ClearEventFocus();
                });

            if (_settingsBackButton != null)
                _settingsBackButton.onClick.AddListener(() =>
                {
                    if (_isTransitioning)
                    {
                        ClearEventFocus();
                        return;
                    }
                    RetroAudioManager.Instance?.PlayUiClick();
                    ShowMainMenu();
                    ClearEventFocus();
                });
        }

        private void Update()
        {
            AnimateMascot();

            if (_isTransitioning) return;
            Keyboard kb = Keyboard.current ?? InputSystem.GetDevice<Keyboard>();
            if (kb == null) return;

            bool up = kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame;
            bool down = kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame;
            bool left = kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame;
            bool right = kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame;
            bool submit = kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
            bool esc = kb.escapeKey.wasPressedThisFrame;

            if (submit && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
            {
                GameObject selectedGo = EventSystem.current.currentSelectedGameObject;
                if (selectedGo.GetComponent<Slider>() == null && selectedGo.GetComponent<Button>() != null)
                {
                    ClearEventFocus();
                }
            }

            if (_levelSelectPanel != null && _levelSelectPanel.activeSelf)
            {
                if (esc)
                {
                    RetroAudioManager.Instance?.PlayUiClick();
                    ShowMainMenu();
                    return;
                }

                int totalItems = Mathf.Max(1, _visibleLevelRowCount + 1);
                if (up)
                {
                    _levelSelectIndex = (_levelSelectIndex - 1 + totalItems) % totalItems;
                    RetroAudioManager.Instance?.PlayUiClick();
                    ApplyLevelSelectHighlight();
                    return;
                }
                if (down)
                {
                    _levelSelectIndex = (_levelSelectIndex + 1) % totalItems;
                    RetroAudioManager.Instance?.PlayUiClick();
                    ApplyLevelSelectHighlight();
                    return;
                }
                if (left)
                {
                    ChangePage(-1);
                    return;
                }
                if (right)
                {
                    ChangePage(1);
                    return;
                }
                if (submit)
                {
                    if (_levelSelectIndex >= 0 && _levelSelectIndex < _visibleLevelRowCount)
                    {
                        OnLevelRowClicked(_levelSelectIndex);
                    }
                    else
                    {
                        RetroAudioManager.Instance?.PlayUiClick();
                        ShowMainMenu();
                    }
                    return;
                }
                return;
            }

            if (_settingsPanel != null && _settingsPanel.activeSelf)
            {
                if (esc)
                {
                    RetroAudioManager.Instance?.PlayUiClick();
                    ShowMainMenu();
                    return;
                }

                const int settingsCount = 7;
                if (up)
                {
                    _settingsIndex = (_settingsIndex - 1 + settingsCount) % settingsCount;
                    ClearResetConfirmIfAway(_settingsIndex);
                    RetroAudioManager.Instance?.PlayUiClick();
                    ApplySettingsHighlight();
                    return;
                }
                if (down)
                {
                    _settingsIndex = (_settingsIndex + 1) % settingsCount;
                    ClearResetConfirmIfAway(_settingsIndex);
                    RetroAudioManager.Instance?.PlayUiClick();
                    ApplySettingsHighlight();
                    return;
                }
                if ((left || right) && (_settingsIndex == 0 || _settingsIndex == 1))
                {
                    float delta = right ? 0.05f : -0.05f;
                    CrtSlider targetSlider = _settingsIndex == 0 ? _musicSlider : _sfxSlider;
                    if (targetSlider != null)
                    {
                        float nextVal = Mathf.Clamp01(Mathf.Round((targetSlider.value + delta) * 20f) / 20f);
                        targetSlider.value = nextVal;
                        RetroAudioManager.Instance?.PlayUiClick();
                    }
                    return;
                }
                if (submit)
                {
                    switch (_settingsIndex)
                    {
                        case 2: _crtToggleButton?.onClick.Invoke(); break;
                        case 3: _shakeToggleButton?.onClick.Invoke(); break;
                        case 4: _unlockAllButton?.onClick.Invoke(); break;
                        case 5: _resetProgressButton?.onClick.Invoke(); break;
                        case 6: _settingsBackButton?.onClick.Invoke(); break;
                    }
                    return;
                }
                return;
            }

            if (_mainMenuPanel != null && _mainMenuPanel.activeSelf)
            {
                int mainCount = _mainButtons != null ? _mainButtons.Length : 0;
                if (mainCount <= 0) return;
                if (up)
                {
                    _mainMenuIndex = (_mainMenuIndex - 1 + mainCount) % mainCount;
                    RetroAudioManager.Instance?.PlayUiClick();
                    ApplyMainMenuHighlight();
                    return;
                }
                if (down)
                {
                    _mainMenuIndex = (_mainMenuIndex + 1) % mainCount;
                    RetroAudioManager.Instance?.PlayUiClick();
                    ApplyMainMenuHighlight();
                    return;
                }
                if (submit)
                {
                    Button target = _mainMenuIndex >= 0 && _mainMenuIndex < mainCount
                        ? _mainButtons[_mainMenuIndex]
                        : null;
                    target?.onClick.Invoke();
                    return;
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
            if (_settingsPanel != null && _settingsPanel.activeSelf)
                PlayerPrefs.Save();

            _resetConfirmPending = false;
            _resetCompletedNotice = false;
            _unlockCompletedNotice = false;
            StopAllRowShakes();

            SetActive(_mainMenuPanel, true);
            SetActive(_levelSelectPanel, false);
            SetActive(_settingsPanel, false);

            ClearEventFocus();

            int maxMainIdx = (_mainButtons != null && _mainButtons.Length > 0) ? _mainButtons.Length - 1 : 0;
            _mainMenuIndex = Mathf.Clamp(_mainMenuIndex, 0, maxMainIdx);
            RefreshProgressFooter();
            ApplyMainMenuHighlight();
        }

        public void ShowLevelSelect()
        {
            _resetConfirmPending = false;
            _resetCompletedNotice = false;
            _unlockCompletedNotice = false;
            StopAllRowShakes();

            SetActive(_mainMenuPanel, false);
            SetActive(_levelSelectPanel, true);
            SetActive(_settingsPanel, false);

            ClearEventFocus();

            int totalPages = GetTotalPages();
            _currentPage = Mathf.Clamp(_currentPage, 0, totalPages - 1);
            _levelSelectIndex = 0;
            RefreshLevelRows();
            ShowPageFeedback(totalPages);
        }

        public void ShowSettings()
        {
            _resetConfirmPending = false;
            _resetCompletedNotice = false;
            _unlockCompletedNotice = false;
            StopAllRowShakes();

            SetActive(_mainMenuPanel, false);
            SetActive(_levelSelectPanel, false);
            SetActive(_settingsPanel, true);

            ClearEventFocus();

            _settingsIndex = 0;
            SyncSettingsUi();
        }

        private void RefreshProgressFooter()
        {
            if (_progressFooterText == null) return;
            float best = LevelProgressManager.GetBestRunTime();
            string bestStr = best >= 0f ? GameManager.FormatTime(best) : "--:--.--";
            _progressFooterText.text =
                $"通关:{LevelProgressManager.ClearedCount}/{LevelProgressManager.TotalSectors}  星:{LevelProgressManager.TotalCollectedStars}/{LevelProgressManager.TotalPossibleStars}  最佳:{bestStr}";
        }

        private int GetTotalPages()
        {
            return Mathf.Max(1, Mathf.CeilToInt(LevelProgressManager.TotalSectors / (float)RowsPerPage));
        }

        private void ChangePage(int delta)
        {
            if (_isTransitioning) return;
            int totalPages = GetTotalPages();
            int target = Mathf.Clamp(_currentPage + delta, 0, totalPages - 1);
            if (target == _currentPage) return;

            StopAllRowShakes();
            _currentPage = target;
            RetroAudioManager.Instance?.PlayUiClick();
            RefreshLevelRows();
            ShowPageFeedback(totalPages);
        }

        private void ShowPageFeedback(int totalPages)
        {
            if (_levelFeedbackText != null)
            {
                _levelFeedbackText.text = $"第 {_currentPage + 1}/{totalPages} 页  W/S:选择  空格:开始  A/D:翻页";
                _levelFeedbackText.color = RetroPalette.PhosphorMain;
            }
        }

        private void RefreshLevelRows()
        {
            int totalSectors = LevelProgressManager.TotalSectors;
            int totalPages = GetTotalPages();
            _currentPage = Mathf.Clamp(_currentPage, 0, totalPages - 1);

            if (_levelSelectHeaderText != null)
            {
                _levelSelectHeaderText.text =
                    $"选择关卡 [{LevelProgressManager.UnlockedCount}/{totalSectors}] 第{_currentPage + 1}/{totalPages}页";
            }

            UpdatePageButtonVisual(_prevPageButton, _currentPage > 0);
            UpdatePageButtonVisual(_nextPageButton, _currentPage < totalPages - 1);

            _visibleLevelRowCount = 0;
            if (_levelRows == null) return;
            int pageStart = _currentPage * RowsPerPage;

            for (int slot = 0; slot < _levelRows.Length; slot++)
            {
                LevelRowWidgets row = _levelRows[slot];
                if (row == null) continue;

                int sectorIdx = pageStart + slot;
                RectTransform rootRt = GetRowRootRect(slot);
                if (sectorIdx >= totalSectors)
                {
                    if (rootRt != null) rootRt.gameObject.SetActive(false);
                    continue;
                }
                if (rootRt != null) rootRt.gameObject.SetActive(true);
                _visibleLevelRowCount++;

                bool unlocked = LevelProgressManager.IsSectorUnlocked(sectorIdx);
                bool cleared = LevelProgressManager.IsSectorCleared(sectorIdx);
                int sectorStars = LevelProgressManager.GetSectorStars(sectorIdx);
                string shortName = SectorBuilder.GetStaticSectorShortName(sectorIdx);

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

                if (row.IconImage != null)
                {
                    row.IconImage.sprite = unlocked ? (cleared ? _checkIconSprite : _playIconSprite) : _lockIconSprite;
                    row.IconImage.color = unlocked ? RetroPalette.PhosphorBright : RetroPalette.AmberAccent;
                }
                if (row.TitleText != null)
                {
                    row.TitleText.text = $"{(sectorIdx + 1):00} {shortName}";
                    row.TitleText.color = unlocked ? RetroPalette.PhosphorBright : RetroPalette.PhosphorDark;
                }
                if (row.StatusText != null)
                {
                    row.StatusText.text = unlocked ? (cleared ? "[已通关]" : "[可游玩]") : "[未解锁]";
                    row.StatusText.color = unlocked
                        ? (cleared ? RetroPalette.AmberBright : RetroPalette.PhosphorBright)
                        : LockedStatusColor;
                }
                if (row.FillImage != null)
                    row.FillImage.color = Color.white;
            }

            _levelSelectIndex = Mathf.Clamp(_levelSelectIndex, 0, _visibleLevelRowCount);
            ApplyLevelSelectHighlight();
        }

        private void ApplyMainMenuHighlight()
        {
            if (_mainButtons == null) return;
            for (int i = 0; i < _mainButtons.Length; i++)
            {
                Button btn = _mainButtons[i];
                if (btn == null) continue;
                bool selected = (i == _mainMenuIndex);

                Image border = GetButtonBorder(btn);
                if (border != null)
                    border.color = selected ? RetroPalette.AmberBright : _mainButtonBaseBorders[i];

                ColorBlock cb = btn.colors;
                cb.normalColor = selected ? RetroPalette.PhosphorDark : RetroPalette.BgCodeDim;
                cb.highlightedColor = RetroPalette.PhosphorDark;
                cb.selectedColor = RetroPalette.PhosphorDark;
                cb.pressedColor = RetroPalette.PhosphorMain;
                cb.fadeDuration = 0.06f;
                btn.colors = cb;

                Text lbl = btn.GetComponentInChildren<Text>(true);
                if (lbl != null)
                {
                    string baseTxt = _mainButtonBaseLabels[i];
                    lbl.text = selected ? CursorPrefix + baseTxt : baseTxt;
                    lbl.color = selected ? RetroPalette.AmberBright : _mainButtonBaseTextColors[i];
                }
            }
        }

        private void ApplyLevelSelectHighlight()
        {
            if (_levelRows != null)
            {
                int pageStart = _currentPage * RowsPerPage;
                for (int slot = 0; slot < _levelRows.Length; slot++)
                {
                    LevelRowWidgets row = _levelRows[slot];
                    if (row == null) continue;
                    int sectorIdx = pageStart + slot;
                    if (slot >= _visibleLevelRowCount || sectorIdx >= LevelProgressManager.TotalSectors) continue;

                    bool unlocked = LevelProgressManager.IsSectorUnlocked(sectorIdx);
                    bool selected = (slot == _levelSelectIndex);
                    string shortName = SectorBuilder.GetStaticSectorShortName(sectorIdx);
                    string baseTitle = $"{(sectorIdx + 1):00} {shortName}";

                    if (row.RowButton != null)
                    {
                        row.RowButton.interactable = true;
                        ColorBlock cb = row.RowButton.colors;
                        if (selected)
                        {
                            cb.normalColor = RetroPalette.PhosphorDark;
                            cb.highlightedColor = RetroPalette.PhosphorDark;
                            cb.selectedColor = RetroPalette.PhosphorDark;
                            cb.pressedColor = unlocked ? RetroPalette.PhosphorMain : LockedPressedColor;
                        }
                        else if (unlocked)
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

                    if (row.BorderImage != null)
                    {
                        row.BorderImage.color = selected
                            ? RetroPalette.AmberBright
                            : (unlocked ? RetroPalette.PhosphorMain : RetroPalette.PhosphorDark);
                    }

                    if (row.IconImage != null)
                    {
                        row.IconImage.color = selected
                            ? RetroPalette.AmberBright
                            : (unlocked ? RetroPalette.PhosphorBright : RetroPalette.AmberAccent);
                    }

                    if (row.TitleText != null)
                    {
                        row.TitleText.text = baseTitle;
                        row.TitleText.color = selected
                            ? RetroPalette.AmberBright
                            : (unlocked ? RetroPalette.PhosphorBright : RetroPalette.PhosphorDark);
                    }
                }
            }

            if (_levelBackButton != null)
            {
                bool backSelected = (_levelSelectIndex == _visibleLevelRowCount);
                Image backBorder = GetButtonBorder(_levelBackButton);
                if (backBorder != null)
                    backBorder.color = backSelected ? RetroPalette.AmberBright : RetroPalette.PhosphorDark;

                ColorBlock bcb = _levelBackButton.colors;
                bcb.normalColor = backSelected ? RetroPalette.PhosphorDark : RetroPalette.BgCodeDim;
                bcb.highlightedColor = RetroPalette.PhosphorDark;
                bcb.selectedColor = RetroPalette.PhosphorDark;
                bcb.pressedColor = RetroPalette.PhosphorMain;
                bcb.fadeDuration = 0.06f;
                _levelBackButton.colors = bcb;

                if (_levelBackLabel != null)
                {
                    _levelBackLabel.text = backSelected ? CursorPrefix + _levelBackBaseLabel : _levelBackBaseLabel;
                    _levelBackLabel.color = backSelected ? RetroPalette.AmberBright : RetroPalette.PhosphorBright;
                }
            }
        }

        private void ApplySettingsHighlight()
        {
            ApplySliderHighlight(_musicLabel, _musicValueText, _musicFillImage, "音乐", _settingsIndex == 0);
            ApplySliderHighlight(_sfxLabel, _sfxValueText, _sfxFillImage, "音效", _settingsIndex == 1);

            ApplySettingsButtonHighlight(_crtToggleButton, _crtToggleLabel, _settingsIndex == 2,
                GameSettings.CrtEffectEnabled ? RetroPalette.PhosphorBright : RetroPalette.AmberAccent);

            ApplySettingsButtonHighlight(_shakeToggleButton, _shakeToggleLabel, _settingsIndex == 3,
                GameSettings.ScreenShakeEnabled ? RetroPalette.PhosphorBright : RetroPalette.AmberAccent);

            ApplySettingsButtonHighlight(_unlockAllButton, _unlockAllLabel, _settingsIndex == 4,
                _unlockCompletedNotice ? RetroPalette.PhosphorBright : RetroPalette.PhosphorMain);

            Color resetColor = _resetCompletedNotice
                ? RetroPalette.AmberBright
                : (_resetConfirmPending ? RetroPalette.CrimsonHazard : RetroPalette.AmberAccent);
            ApplySettingsButtonHighlight(_resetProgressButton, _resetProgressLabel, _settingsIndex == 5, resetColor);

            ApplySettingsButtonHighlight(_settingsBackButton, _settingsBackLabel, _settingsIndex == 6,
                RetroPalette.PhosphorBright, _settingsBackBaseLabel);
        }

        private static void ApplySliderHighlight(Text label, Text valueText, Image fillImg, string baseName, bool selected)
        {
            if (label != null)
            {
                label.text = selected ? CursorPrefix + baseName : baseName;
                label.color = selected ? RetroPalette.AmberBright : RetroPalette.PhosphorMain;
            }
            if (valueText != null)
            {
                valueText.color = selected ? RetroPalette.AmberBright : RetroPalette.AmberAccent;
            }
            if (fillImg != null)
            {
                fillImg.color = selected ? RetroPalette.AmberAccent : RetroPalette.PhosphorMain;
            }
        }

        private static void ApplySettingsButtonHighlight(Button btn, Text lbl, bool selected, Color defaultTextColor, string forcedBaseText = null)
        {
            if (btn == null) return;
            Image border = GetButtonBorder(btn);
            if (border != null)
                border.color = selected ? RetroPalette.AmberBright : RetroPalette.PhosphorDark;

            ColorBlock cb = btn.colors;
            cb.normalColor = selected ? RetroPalette.PhosphorDark : RetroPalette.BgCodeDim;
            cb.highlightedColor = RetroPalette.PhosphorDark;
            cb.selectedColor = RetroPalette.PhosphorDark;
            cb.pressedColor = RetroPalette.PhosphorMain;
            cb.fadeDuration = 0.06f;
            btn.colors = cb;

            if (lbl != null)
            {
                string baseTxt = forcedBaseText ?? StripCursor(lbl.text);
                lbl.text = selected ? CursorPrefix + baseTxt : baseTxt;
                lbl.color = selected ? RetroPalette.AmberBright : defaultTextColor;
            }
        }

        private void OnLevelRowClicked(int rowSlot)
        {
            if (_isTransitioning) return;

            int sectorIndex = _currentPage * RowsPerPage + rowSlot;
            if (sectorIndex < 0 || sectorIndex >= LevelProgressManager.TotalSectors) return;

            if (!LevelProgressManager.IsSectorUnlocked(sectorIndex))
            {
                RetroAudioManager.Instance?.PlayLocked();
                TriggerRowShake(rowSlot);
                if (_levelFeedbackText != null)
                {
                    _levelFeedbackText.text = "未解锁 // 请先通关上一关卡";
                    _levelFeedbackText.color = RetroPalette.CrimsonHazard;
                }
                return;
            }

            StartCoroutine(LaunchSectorRoutine(sectorIndex));
        }

        private IEnumerator LaunchSectorRoutine(int sectorIndex)
        {
            _isTransitioning = true;
            RetroAudioManager.Instance?.PlayBoot();
            LevelProgressManager.LaunchInEditorMode = false;
            LevelProgressManager.PendingStartSector = sectorIndex;

            if (_fadeOverlay != null)
            {
                Color c = RetroPalette.ScreenBg;
                yield return Ease.Tween(0.24f, t =>
                {
                    _fadeOverlay.color = RetroPalette.WithAlpha(c, t);
                }, Ease.InOutQuad, true);
            }

            Time.timeScale = 1f;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            SceneManager.LoadScene("SampleScene");
        }

        private IEnumerator LaunchEditorRoutine()
        {
            _isTransitioning = true;
            RetroAudioManager.Instance?.PlayBoot();
            LevelProgressManager.LaunchInEditorMode = true;

            if (_fadeOverlay != null)
            {
                Color c = RetroPalette.ScreenBg;
                yield return Ease.Tween(0.24f, t =>
                {
                    _fadeOverlay.color = RetroPalette.WithAlpha(c, t);
                }, Ease.InOutQuad, true);
            }

            Time.timeScale = 1f;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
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
                _crtToggleLabel.text = GameSettings.CrtEffectEnabled ? "CRT特效: 开" : "CRT特效: 关";
            }

            if (_shakeToggleLabel != null)
            {
                _shakeToggleLabel.text = GameSettings.ScreenShakeEnabled ? "屏幕震动: 开" : "屏幕震动: 关";
            }

            if (_unlockAllLabel != null)
            {
                _unlockAllLabel.text = _unlockCompletedNotice ? "已解锁全部关卡!" : "解锁全部关卡";
            }

            if (_resetProgressLabel != null)
            {
                if (_resetCompletedNotice)
                    _resetProgressLabel.text = "进度已重置!";
                else if (_resetConfirmPending)
                    _resetProgressLabel.text = "确认重置?";
                else
                    _resetProgressLabel.text = "重置游戏进度";
            }

            ApplySettingsHighlight();
        }

        private void OnUnlockAllClicked()
        {
            _resetConfirmPending = false;
            _resetCompletedNotice = false;
            _unlockCompletedNotice = true;
            LevelProgressManager.UnlockAllSectors();
            RetroAudioManager.Instance?.PlayUiClick();
            SyncSettingsUi();
            RefreshProgressFooter();
        }

        private void OnResetProgressClicked()
        {
            if (!_resetConfirmPending)
            {
                _resetConfirmPending = true;
                _resetCompletedNotice = false;
                _unlockCompletedNotice = false;
                RetroAudioManager.Instance?.PlayUiClick();
                SyncSettingsUi();
                return;
            }

            _resetConfirmPending = false;
            _resetCompletedNotice = true;
            _unlockCompletedNotice = false;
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

        private static void UpdatePageButtonVisual(Button btn, bool enabled)
        {
            if (btn == null) return;
            btn.interactable = enabled;
            ColorBlock cb = btn.colors;
            cb.disabledColor = LockedFillColor;
            btn.colors = cb;

            Text lbl = btn.GetComponentInChildren<Text>();
            if (lbl != null)
            {
                lbl.color = enabled ? RetroPalette.PhosphorBright : RetroPalette.PhosphorDark;
            }
        }

        private static Image GetButtonBorder(Button btn)
        {
            if (btn == null || btn.transform.parent == null) return null;
            return btn.transform.parent.GetComponent<Image>();
        }

        private static Text FindSliderLabel(CrtSlider slider)
        {
            if (slider == null || slider.transform.parent == null) return null;
            Transform lblT = slider.transform.parent.Find("Label");
            return lblT != null ? lblT.GetComponent<Text>() : null;
        }

        private static string StripCursor(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return text.StartsWith(CursorPrefix) ? text.Substring(CursorPrefix.Length) : text;
        }

        private static void AttachHover(Component target, Action onEnter)
        {
            if (target != null) AttachHover(target.gameObject, onEnter);
        }

        private static void AttachHover(GameObject go, Action onEnter)
        {
            if (go == null) return;
            var h = go.GetComponent<MenuHoverTarget>();
            if (h == null) h = go.AddComponent<MenuHoverTarget>();
            h.Init(onEnter);
        }

        private void ClearResetConfirmIfAway(int newIndex)
        {
            if (_resetConfirmPending && newIndex != 5)
            {
                _resetConfirmPending = false;
                SyncSettingsUi();
            }
        }

        private static void ClearEventFocus()
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        private static void SetActive(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active)
                go.SetActive(active);
        }
    }
}
