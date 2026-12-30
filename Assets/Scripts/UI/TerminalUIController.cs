using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Phosphor94
{
    public class TerminalUIController : MonoBehaviour
    {
        [Header("Root Panels")]
        [SerializeField] private GameObject _titlePanel;
        [SerializeField] private GameObject _hudPanel;
        [SerializeField] private GameObject _pausePanel;
        [SerializeField] private GameObject _endedPanel;

        [Header("Title Elements")]
        [SerializeField] private Text _titlePromptText;
        [SerializeField] private Button _titleStartButton;

        [Header("HUD Elements")]
        [SerializeField] private Text _hudSectorText;
        [SerializeField] private Image _hudStarIcon;
        [SerializeField] private Text _hudStarText;
        [SerializeField] private Text _hudTimeText;
        [SerializeField] private Text _hudStatusText;
        [SerializeField] private Button _hudSettingsButton;

        [Header("Banner & Overlay")]
        [SerializeField] private GameObject _bannerRoot;
        [SerializeField] private Image _bannerBorderImage;
        [SerializeField] private Text _bannerText;
        [SerializeField] private Image _fadeOverlay;

        [Header("Pause Elements")]
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _restartSectorButton;
        [SerializeField] private Button _pauseTitleButton;
        [SerializeField] private Slider _musicSlider;
        [SerializeField] private Slider _sfxSlider;
        [SerializeField] private Text _musicValueText;
        [SerializeField] private Text _sfxValueText;
        [SerializeField] private Button _crtToggleButton;
        [SerializeField] private Text _crtToggleLabel;
        [SerializeField] private Button _shakeToggleButton;
        [SerializeField] private Text _shakeToggleLabel;

        [Header("Ended Elements")]
        [SerializeField] private Text _endedHeaderText;
        [SerializeField] private Text _endedStatsText;
        [SerializeField] private Text _endedBestText;
        [SerializeField] private Text _endedRankText;
        [SerializeField] private Button _playAgainButton;
        [SerializeField] private Text _playAgainButtonLabel;
        [SerializeField] private Button _endedTitleButton;

        private struct TutorialTipRequest
        {
            public string Message;
            public Sprite Icon;
            public Color AccentColor;
            public float Duration;
            public float IconOffsetY;
        }

        private readonly Queue<TutorialTipRequest> _tutorialQueue = new Queue<TutorialTipRequest>();
        private GameObject _tutorialTipRoot;
        private RectTransform _tutorialTipRect;
        private Image _tutorialTipBorderImage;
        private Image _tutorialTipInnerImage;
        private Image _tutorialTipIcon;
        private RectTransform _tutorialTipIconRect;
        private Text _tutorialTipText;
        private RectTransform _tutorialTipTextRect;
        private Coroutine _tutorialCoroutine;

        private Coroutine _bannerCoroutine;
        private Coroutine _overlayCoroutine;
        private int _overlayToken;

        private void Awake()
        {
            if (_endedHeaderText == null && _endedPanel != null)
            {
                var texts = _endedPanel.GetComponentsInChildren<Text>(true);
                for (int i = 0; i < texts.Length; i++)
                {
                    if (texts[i].gameObject.name == "EndedHeader")
                    {
                        _endedHeaderText = texts[i];
                        break;
                    }
                }
            }
            if (_playAgainButtonLabel == null && _playAgainButton != null)
            {
                _playAgainButtonLabel = _playAgainButton.GetComponentInChildren<Text>(true);
            }

            DisableAutoNavigationRecursive();
            WireListeners();
            SyncSliders();
            if (_bannerRoot != null) _bannerRoot.SetActive(false);
            if (_fadeOverlay != null) _fadeOverlay.color = RetroPalette.WithAlpha(RetroPalette.ScreenBg, 0f);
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

        private void WireListeners()
        {
            if (_titleStartButton != null)
                _titleStartButton.onClick.AddListener(() => GameManager.Instance?.StartNewGame());
            if (_hudSettingsButton != null)
                _hudSettingsButton.onClick.AddListener(() => GameManager.Instance?.PauseGame());
            if (_resumeButton != null)
                _resumeButton.onClick.AddListener(() =>
                {
                    GameManager.Instance?.ResumeGame();
                    ClearSelection();
                });
            if (_restartSectorButton != null)
                _restartSectorButton.onClick.AddListener(() =>
                {
                    GameManager.Instance?.RestartCurrentSector();
                    ClearSelection();
                });
            if (_pauseTitleButton != null)
                _pauseTitleButton.onClick.AddListener(() =>
                {
                    GameManager.Instance?.ReturnToMainMenu();
                    ClearSelection();
                });
            if (_playAgainButton != null)
                _playAgainButton.onClick.AddListener(() => GameManager.Instance?.RetryRun());
            if (_endedTitleButton != null)
                _endedTitleButton.onClick.AddListener(() => GameManager.Instance?.ReturnToMainMenu());

            if (_musicSlider != null)
            {
                _musicSlider.onValueChanged.AddListener(val =>
                {
                    GameSettings.MusicVolume = val;
                    if (_musicValueText != null) _musicValueText.text = $"{Mathf.RoundToInt(val * 100f)}%";
                });
            }

            if (_sfxSlider != null)
            {
                _sfxSlider.onValueChanged.AddListener(val =>
                {
                    GameSettings.SfxVolume = val;
                    if (_sfxValueText != null) _sfxValueText.text = $"{Mathf.RoundToInt(val * 100f)}%";
                });
            }

            if (_crtToggleButton != null)
            {
                _crtToggleButton.onClick.AddListener(() =>
                {
                    GameSettings.CrtEffectEnabled = !GameSettings.CrtEffectEnabled;
                    RetroAudioManager.Instance?.PlayUiClick();
                    SyncSliders();
                    ClearSelection();
                });
            }

            if (_shakeToggleButton != null)
            {
                _shakeToggleButton.onClick.AddListener(() =>
                {
                    GameSettings.ScreenShakeEnabled = !GameSettings.ScreenShakeEnabled;
                    RetroAudioManager.Instance?.PlayUiClick();
                    SyncSliders();
                    ClearSelection();
                });
            }
        }

        private void SyncSliders()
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
                _crtToggleLabel.text = on ? "CRT特效: 开" : "CRT特效: 关";
                _crtToggleLabel.color = on ? RetroPalette.PhosphorBright : RetroPalette.AmberAccent;
            }
            if (_shakeToggleLabel != null)
            {
                bool on = GameSettings.ScreenShakeEnabled;
                _shakeToggleLabel.text = on ? "屏幕震动: 开" : "屏幕震动: 关";
                _shakeToggleLabel.color = on ? RetroPalette.PhosphorBright : RetroPalette.AmberAccent;
            }
        }

        private void Update()
        {
            if (_titlePanel != null && _titlePanel.activeSelf && _titlePromptText != null)
            {
                float alpha = Mathf.Lerp(0.45f, 1.0f, (Mathf.Sin(Time.unscaledTime * 4.5f) + 1f) * 0.5f);
                _titlePromptText.color = RetroPalette.WithAlpha(RetroPalette.AmberAccent, alpha);
                string cursor = (Mathf.FloorToInt(Time.unscaledTime * 2.5f) % 2 == 0) ? "_" : " ";
                _titlePromptText.text = $"> 按 [空格] 启动系统 {cursor}";
            }
        }

        private void OnDisable()
        {
            StopTutorialTip(true);
        }

        public void ShowTitle()
        {
            StopBanner();
            StopTutorialTip(true);
            SetActive(_titlePanel, true);
            SetActive(_hudPanel, false);
            SetActive(_pausePanel, false);
            SetActive(_endedPanel, false);
            ClearSelection();
        }

        public void ShowHud()
        {
            SetActive(_titlePanel, false);
            SetActive(_hudPanel, true);
            SetActive(_pausePanel, false);
            SetActive(_endedPanel, false);
            ClearSelection();
        }

        public void HideAllForEditor()
        {
            StopBanner();
            StopTutorialTip(true);
            StopOverlayCoroutine();
            if (_fadeOverlay != null)
                _fadeOverlay.color = RetroPalette.WithAlpha(RetroPalette.ScreenBg, 0f);
            SetActive(_titlePanel, false);
            SetActive(_hudPanel, false);
            SetActive(_pausePanel, false);
            SetActive(_endedPanel, false);
            ClearSelection();
        }

        public void ShowPause()
        {
            SyncSliders();
            SetActive(_pausePanel, true);
            ClearSelection();
        }

        public void HidePause()
        {
            SetActive(_pausePanel, false);
            ClearSelection();
            PlayerPrefs.Save();
        }

        public void ShowEnded(
            float time,
            int crashes,
            int starsCollected,
            int starsTotal,
            float bestTime,
            string rank,
            bool isNewBest,
            bool isFullRun = true,
            int runStartSector = 0,
            int totalSectors = 8)
        {
            StopBanner();
            StopTutorialTip(true);
            SetActive(_titlePanel, false);
            SetActive(_hudPanel, false);
            SetActive(_pausePanel, false);
            SetActive(_endedPanel, true);

            if (_endedHeaderText != null)
            {
                if (isFullRun)
                {
                    _endedHeaderText.text = "=== 全程执行完成 ===";
                    _endedHeaderText.color = RetroPalette.PhosphorBright;
                }
                else
                {
                    _endedHeaderText.text = runStartSector >= totalSectors - 1
                        ? $"=== 第{(runStartSector + 1):00}关通关 // 非全程 ==="
                        : $"=== 第{(runStartSector + 1):00}-{totalSectors:00}关 // 非全程 ===";
                    _endedHeaderText.color = RetroPalette.AmberBright;
                }
            }

            if (_endedStatsText != null)
            {
                _endedStatsText.text =
                    $"用时 : {GameManager.FormatTime(time)}\n" +
                    $"星星 : {starsCollected}/{starsTotal}\n" +
                    $"失误 : {crashes:000}";
            }

            if (_endedBestText != null)
            {
                if (isFullRun)
                {
                    if (bestTime >= 0f)
                    {
                        string tag = isNewBest ? " [新纪录!]" : "";
                        _endedBestText.text = $"最佳 : {GameManager.FormatTime(bestTime)}{tag}";
                    }
                    else
                    {
                        _endedBestText.text = "最佳 : --:--.--";
                    }
                    _endedBestText.color = isNewBest ? RetroPalette.AmberBright : RetroPalette.PhosphorMain;
                }
                else
                {
                    if (bestTime >= 0f)
                    {
                        _endedBestText.text = $"全程最佳 : {GameManager.FormatTime(bestTime)}";
                        _endedBestText.color = RetroPalette.PhosphorMain;
                    }
                    else
                    {
                        _endedBestText.text = "全程最佳 : --:--.-- (需从第1关开始)";
                        _endedBestText.color = RetroPalette.AmberAccent;
                    }
                }
            }

            if (_endedRankText != null)
            {
                if (isFullRun)
                {
                    _endedRankText.text = $"评级: {rank}";
                    _endedRankText.color = rank.StartsWith("S") ? RetroPalette.AmberBright : RetroPalette.PhosphorBright;
                }
                else
                {
                    _endedRankText.text = "评级: -- (非全程)";
                    _endedRankText.color = RetroPalette.AmberAccent;
                }
            }

            if (_playAgainButtonLabel != null)
            {
                _playAgainButtonLabel.text = isFullRun
                    ? "[空格] 再来一次"
                    : $"[空格] 重玩第{(runStartSector + 1):00}关";
            }

            ClearSelection();
        }

        public void UpdateHud(int sectorNum, int sectorTotal, int starsCollected, int starsTotal, float runTime, int crashes, bool canDash, string sectorLabelOverride = null)
        {
            if (_hudSectorText != null)
                _hudSectorText.text = string.IsNullOrEmpty(sectorLabelOverride)
                    ? $"第{sectorNum:00}/{sectorTotal:00}关"
                    : sectorLabelOverride;

            if (_hudStarText != null)
            {
                bool allStars = starsTotal > 0 && starsCollected >= starsTotal;
                Color starCol = allStars ? RetroPalette.AmberBright : RetroPalette.AmberAccent;
                _hudStarText.text = $"{starsCollected}/{starsTotal}";
                _hudStarText.color = starCol;
                if (_hudStarIcon != null)
                    _hudStarIcon.color = starCol;
            }

            if (_hudTimeText != null)
                _hudTimeText.text = GameManager.FormatTime(runTime);

            if (_hudStatusText != null)
            {
                string dashStr = canDash ? "就绪" : "冷却";
                _hudStatusText.text = $"失误:{crashes:000} 冲刺:{dashStr}";
                _hudStatusText.color = canDash ? RetroPalette.PhosphorMain : RetroPalette.AmberAccent;
            }
        }

        public void ShowBanner(string message, Color color, float duration)
        {
            if (_bannerRoot == null || _bannerText == null) return;
            if (_bannerCoroutine != null) StopCoroutine(_bannerCoroutine);
            _bannerCoroutine = StartCoroutine(BannerRoutine(message, color, duration));
        }

        private IEnumerator BannerRoutine(string message, Color color, float duration)
        {
            _bannerRoot.SetActive(true);
            _bannerText.text = message;
            _bannerText.color = color;
            if (_bannerBorderImage != null)
                _bannerBorderImage.color = color;

            RectTransform rt = _bannerRoot.GetComponent<RectTransform>();
            Vector3 startScale = new Vector3(0.85f, 1.15f, 1f);
            yield return Ease.Tween(0.16f, t =>
            {
                if (rt != null) rt.localScale = Vector3.LerpUnclamped(startScale, Vector3.one, t);
            }, Ease.OutBack, true);

            yield return new WaitForSecondsRealtime(duration);

            yield return Ease.Tween(0.16f, t =>
            {
                _bannerText.color = RetroPalette.WithAlpha(color, 1f - t);
                if (_bannerBorderImage != null)
                    _bannerBorderImage.color = RetroPalette.WithAlpha(color, 1f - t);
            }, Ease.OutCubic, true);

            _bannerRoot.SetActive(false);
            _bannerCoroutine = null;
        }

        private void StopBanner()
        {
            if (_bannerCoroutine != null)
            {
                StopCoroutine(_bannerCoroutine);
                _bannerCoroutine = null;
            }
            if (_bannerRoot != null)
            {
                _bannerRoot.SetActive(false);
                _bannerRoot.transform.localScale = Vector3.one;
            }
        }

        private void EnsureTutorialTipBuilt()
        {
            if (_tutorialTipRoot != null) return;

            int uiLayer = gameObject.layer;

            _tutorialTipRoot = new GameObject("TutorialTipRoot", typeof(RectTransform));
            _tutorialTipRoot.layer = uiLayer;
            _tutorialTipRect = _tutorialTipRoot.GetComponent<RectTransform>();
            _tutorialTipRect.SetParent(transform, false);
            if (_bannerRoot != null && _bannerRoot.transform.parent == transform)
                _tutorialTipRect.SetSiblingIndex(_bannerRoot.transform.GetSiblingIndex() + 1);
            _tutorialTipRect.anchorMin = new Vector2(0.5f, 0f);
            _tutorialTipRect.anchorMax = new Vector2(0.5f, 0f);
            _tutorialTipRect.pivot = new Vector2(0.5f, 0f);
            _tutorialTipRect.anchoredPosition = new Vector2(0f, 14f);
            _tutorialTipRect.sizeDelta = new Vector2(480f, 34f);

            _tutorialTipBorderImage = _tutorialTipRoot.AddComponent<Image>();
            if (_bannerBorderImage != null)
            {
                _tutorialTipBorderImage.sprite = _bannerBorderImage.sprite;
                _tutorialTipBorderImage.type = _bannerBorderImage.type;
                _tutorialTipBorderImage.pixelsPerUnitMultiplier = _bannerBorderImage.pixelsPerUnitMultiplier;
            }
            _tutorialTipBorderImage.color = RetroPalette.PhosphorBright;
            _tutorialTipBorderImage.raycastTarget = false;

            GameObject innerGo = new GameObject("TutorialTipInner", typeof(RectTransform));
            innerGo.layer = uiLayer;
            RectTransform innerRect = innerGo.GetComponent<RectTransform>();
            innerRect.SetParent(_tutorialTipRect, false);
            innerRect.anchorMin = Vector2.zero;
            innerRect.anchorMax = Vector2.one;
            innerRect.offsetMin = new Vector2(2f, 2f);
            innerRect.offsetMax = new Vector2(-2f, -2f);
            _tutorialTipInnerImage = innerGo.AddComponent<Image>();
            if (_bannerBorderImage != null)
                _tutorialTipInnerImage.sprite = _bannerBorderImage.sprite;
            _tutorialTipInnerImage.color = RetroPalette.PanelBackdrop;
            _tutorialTipInnerImage.raycastTarget = false;

            GameObject iconGo = new GameObject("TutorialTipIcon", typeof(RectTransform));
            iconGo.layer = uiLayer;
            _tutorialTipIconRect = iconGo.GetComponent<RectTransform>();
            _tutorialTipIconRect.SetParent(_tutorialTipRect, false);
            _tutorialTipIconRect.anchorMin = new Vector2(0f, 0.5f);
            _tutorialTipIconRect.anchorMax = new Vector2(0f, 0.5f);
            _tutorialTipIconRect.pivot = new Vector2(0f, 0.5f);
            _tutorialTipIconRect.anchoredPosition = new Vector2(10f, 0f);
            _tutorialTipIconRect.sizeDelta = new Vector2(18f, 18f);
            _tutorialTipIcon = iconGo.AddComponent<Image>();
            _tutorialTipIcon.preserveAspect = true;
            _tutorialTipIcon.raycastTarget = false;
            iconGo.SetActive(false);

            GameObject textGo = new GameObject("TutorialTipText", typeof(RectTransform));
            textGo.layer = uiLayer;
            _tutorialTipTextRect = textGo.GetComponent<RectTransform>();
            _tutorialTipTextRect.SetParent(_tutorialTipRect, false);
            _tutorialTipTextRect.anchorMin = Vector2.zero;
            _tutorialTipTextRect.anchorMax = Vector2.one;
            _tutorialTipTextRect.offsetMin = new Vector2(10f, 0f);
            _tutorialTipTextRect.offsetMax = new Vector2(-10f, 0f);
            _tutorialTipText = textGo.AddComponent<Text>();
            if (_bannerText != null && _bannerText.font != null)
                _tutorialTipText.font = _bannerText.font;
            else
                _tutorialTipText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _tutorialTipText.fontSize = 12;
            _tutorialTipText.supportRichText = false;
            _tutorialTipText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _tutorialTipText.verticalOverflow = VerticalWrapMode.Overflow;
            _tutorialTipText.alignment = TextAnchor.MiddleCenter;
            _tutorialTipText.color = RetroPalette.PhosphorBright;
            _tutorialTipText.raycastTarget = false;

            _tutorialTipRoot.SetActive(false);
        }

        public void ShowTutorialTip(string message, Sprite icon, Color accentColor, float duration = 4.0f, float iconOffsetY = 0f)
        {
            if (string.IsNullOrEmpty(message)) return;
            EnsureTutorialTipBuilt();
            _tutorialQueue.Enqueue(new TutorialTipRequest
            {
                Message = message,
                Icon = icon,
                AccentColor = accentColor,
                Duration = Mathf.Max(0.5f, duration),
                IconOffsetY = iconOffsetY
            });

            if (_tutorialCoroutine == null && isActiveAndEnabled)
            {
                _tutorialCoroutine = StartCoroutine(TutorialTipQueueRoutine());
            }
        }

        public void StopTutorialTip(bool clearQueue = true)
        {
            if (_tutorialCoroutine != null)
            {
                StopCoroutine(_tutorialCoroutine);
                _tutorialCoroutine = null;
            }
            if (clearQueue)
                _tutorialQueue.Clear();
            if (_tutorialTipRoot != null)
            {
                _tutorialTipRoot.SetActive(false);
                _tutorialTipRoot.transform.localScale = Vector3.one;
            }
        }

        private IEnumerator TutorialTipQueueRoutine()
        {
            Vector3 startScale = new Vector3(0.88f, 1.12f, 1f);
            Color innerBaseColor = RetroPalette.PanelBackdrop;

            while (_tutorialQueue.Count > 0)
            {
                TutorialTipRequest req = _tutorialQueue.Dequeue();
                bool hasIcon = req.Icon != null;

                _tutorialTipRoot.SetActive(true);
                _tutorialTipRect.localScale = startScale;
                _tutorialTipBorderImage.color = req.AccentColor;
                _tutorialTipInnerImage.color = innerBaseColor;
                _tutorialTipText.text = req.Message;
                _tutorialTipText.color = req.AccentColor;

                if (hasIcon)
                {
                    _tutorialTipIcon.gameObject.SetActive(true);
                    _tutorialTipIcon.sprite = req.Icon;
                    _tutorialTipIcon.color = Color.white;
                    if (_tutorialTipIconRect != null)
                        _tutorialTipIconRect.anchoredPosition = new Vector2(10f, req.IconOffsetY);
                    _tutorialTipTextRect.offsetMin = new Vector2(36f, 0f);
                    _tutorialTipTextRect.offsetMax = new Vector2(-12f, 0f);
                    _tutorialTipText.alignment = TextAnchor.MiddleLeft;
                }
                else
                {
                    _tutorialTipIcon.gameObject.SetActive(false);
                    _tutorialTipIcon.sprite = null;
                    _tutorialTipTextRect.offsetMin = new Vector2(12f, 0f);
                    _tutorialTipTextRect.offsetMax = new Vector2(-12f, 0f);
                    _tutorialTipText.alignment = TextAnchor.MiddleCenter;
                }

                float desiredWidth = Mathf.Clamp(
                    Mathf.Ceil(_tutorialTipText.preferredWidth) + (hasIcon ? 50f : 28f),
                    240f,
                    560f);
                _tutorialTipRect.sizeDelta = new Vector2(desiredWidth, 34f);

                yield return Ease.Tween(0.16f, t =>
                {
                    if (_tutorialTipRect != null)
                        _tutorialTipRect.localScale = Vector3.LerpUnclamped(startScale, Vector3.one, t);
                }, Ease.OutBack, false);

                float hold = 0f;
                while (hold < req.Duration)
                {
                    hold += Time.deltaTime;
                    yield return null;
                }

                yield return Ease.Tween(0.20f, t =>
                {
                    float alphaFactor = 1f - t;
                    if (_tutorialTipText != null)
                        _tutorialTipText.color = RetroPalette.WithAlpha(req.AccentColor, req.AccentColor.a * alphaFactor);
                    if (_tutorialTipBorderImage != null)
                        _tutorialTipBorderImage.color = RetroPalette.WithAlpha(req.AccentColor, req.AccentColor.a * alphaFactor);
                    if (_tutorialTipInnerImage != null)
                        _tutorialTipInnerImage.color = RetroPalette.WithAlpha(innerBaseColor, innerBaseColor.a * alphaFactor);
                    if (hasIcon && _tutorialTipIcon != null)
                        _tutorialTipIcon.color = RetroPalette.WithAlpha(Color.white, alphaFactor);
                }, Ease.OutCubic, false);

                _tutorialTipRoot.SetActive(false);
                _tutorialTipRect.localScale = Vector3.one;

                if (_tutorialQueue.Count > 0)
                {
                    float gap = 0f;
                    while (gap < 0.15f)
                    {
                        gap += Time.deltaTime;
                        yield return null;
                    }
                }
            }

            _tutorialCoroutine = null;
        }

        private void StopOverlayCoroutine()
        {
            _overlayToken++;
            if (_overlayCoroutine != null)
            {
                StopCoroutine(_overlayCoroutine);
                _overlayCoroutine = null;
            }
        }

        public IEnumerator FadeRoutine(float fromAlpha, float toAlpha, float duration)
        {
            StopOverlayCoroutine();
            int token = ++_overlayToken;
            if (_fadeOverlay == null) yield break;
            Color c = RetroPalette.ScreenBg;
            yield return Ease.Tween(duration, t =>
            {
                if (token != _overlayToken) return;
                float a = Mathf.Lerp(fromAlpha, toAlpha, t);
                _fadeOverlay.color = RetroPalette.WithAlpha(c, a);
            }, Ease.InOutQuad, true);
        }

        public void FlashColor(Color color, float duration)
        {
            if (_fadeOverlay == null) return;
            StopOverlayCoroutine();
            _overlayToken++;
            _overlayCoroutine = StartCoroutine(FlashRoutine(color, duration));
        }

        private IEnumerator FlashRoutine(Color color, float duration)
        {
            int token = _overlayToken;
            float baseAlpha = color.a;
            yield return Ease.Tween(duration, t =>
            {
                if (token != _overlayToken) return;
                _fadeOverlay.color = RetroPalette.WithAlpha(color, Mathf.Lerp(baseAlpha, 0f, t));
            }, Ease.OutCubic, true);
            if (token == _overlayToken)
                _overlayCoroutine = null;
        }

        private static void SetActive(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active)
                go.SetActive(active);
        }

        private static void ClearSelection()
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }
    }
}
