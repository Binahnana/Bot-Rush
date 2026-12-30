using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Phosphor94
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class MonitorBezelController : MonoBehaviour
    {
        [SerializeField] private RawImage _crtScreenImage;
        [SerializeField] private Material _crtMaterial;
        [SerializeField] private Image _powerLed;
        [SerializeField] private Image _powerLedGlow;
        [SerializeField] private Button _degaussButton;
        [SerializeField] private Text _keyHintNoteText;

        private static readonly int BootExpandId = Shader.PropertyToID("_BootExpand");
        private static readonly int GlitchId = Shader.PropertyToID("_GlitchIntensity");
        private static readonly int RedFlashId = Shader.PropertyToID("_RedFlash");
        private static readonly int DegaussId = Shader.PropertyToID("_Degauss");
        private static readonly int CurvatureId = Shader.PropertyToID("_Curvature");
        private static readonly int ScanlineStrengthId = Shader.PropertyToID("_ScanlineStrength");
        private static readonly int PhosphorMaskId = Shader.PropertyToID("_PhosphorMask");
        private static readonly int GlowStrengthId = Shader.PropertyToID("_GlowStrength");
        private static readonly int VignetteStrengthId = Shader.PropertyToID("_VignetteStrength");
        private static readonly int GlassGlareId = Shader.PropertyToID("_GlassGlare");

        public float ActiveCurvature => GameSettings.CrtEffectEnabled ? 0.055f : 0f;

        private Material _runtimeCrtMat;
        private GameState _ledState = GameState.Title;
        private float _glitchTimer;
        private float _glitchDuration = 0.35f;
        private float _crashLedTimer;
        private Coroutine _bootCoroutine;
        private Coroutine _degaussCoroutine;

        private void Awake()
        {
            if (_crtMaterial != null)
            {
                _runtimeCrtMat = new Material(_crtMaterial)
                {
                    name = "CRTMonitorScreen_RuntimeInstance"
                };
                if (_crtScreenImage != null)
                {
                    _crtScreenImage.material = _runtimeCrtMat;
                }

                _runtimeCrtMat.SetFloat(BootExpandId, 1f);
                _runtimeCrtMat.SetFloat(GlitchId, 0f);
                _runtimeCrtMat.SetFloat(RedFlashId, 0f);
                _runtimeCrtMat.SetFloat(DegaussId, 0f);
                ApplyCrtSettings();
            }

            if (_degaussButton != null)
            {
                _degaussButton.onClick.AddListener(TriggerDegauss);
            }

            EnforcePointFontFiltering();
            Font.textureRebuilt -= HandleFontTextureRebuilt;
            Font.textureRebuilt += HandleFontTextureRebuilt;
        }

        private static void HandleFontTextureRebuilt(Font font)
        {
            if (font != null && font.dynamic && font.material != null && font.material.mainTexture != null)
            {
                font.material.mainTexture.filterMode = FilterMode.Point;
            }
        }

        private static void EnforcePointFontFiltering()
        {
            var texts = FindObjectsByType<Text>(FindObjectsInactive.Include);
            for (int i = 0; i < texts.Length; i++)
            {
                Font f = texts[i] != null ? texts[i].font : null;
                if (f != null && f.dynamic && f.material != null && f.material.mainTexture != null)
                    f.material.mainTexture.filterMode = FilterMode.Point;
            }
        }

        private void OnEnable()
        {
            GameSettings.OnSettingsChanged += ApplyCrtSettings;
            ApplyCrtSettings();
        }

        private void Start()
        {
            ApplyCrtSettings();
        }

        public void ApplyCrtSettings()
        {
            if (_runtimeCrtMat == null) return;
            if (GameSettings.CrtEffectEnabled)
            {
                _runtimeCrtMat.SetFloat(CurvatureId, 0.055f);
                _runtimeCrtMat.SetFloat(ScanlineStrengthId, 0.24f);
                _runtimeCrtMat.SetFloat(PhosphorMaskId, 0.07f);
                _runtimeCrtMat.SetFloat(GlowStrengthId, 0.28f);
                _runtimeCrtMat.SetFloat(VignetteStrengthId, 0.24f);
                _runtimeCrtMat.SetFloat(GlassGlareId, 0.028f);
            }
            else
            {
                _runtimeCrtMat.SetFloat(CurvatureId, 0f);
                _runtimeCrtMat.SetFloat(ScanlineStrengthId, 0f);
                _runtimeCrtMat.SetFloat(PhosphorMaskId, 0f);
                _runtimeCrtMat.SetFloat(GlowStrengthId, 0f);
                _runtimeCrtMat.SetFloat(VignetteStrengthId, 0.06f);
                _runtimeCrtMat.SetFloat(GlassGlareId, 0f);
            }
        }

        private void OnDestroy()
        {
            GameSettings.OnSettingsChanged -= ApplyCrtSettings;
            Font.textureRebuilt -= HandleFontTextureRebuilt;
            if (_runtimeCrtMat != null)
            {
                Destroy(_runtimeCrtMat);
                _runtimeCrtMat = null;
            }
        }

        public void SetPowerLedState(GameState state)
        {
            _ledState = state;
        }

        public void SetKeyHintText(string note)
        {
            if (_keyHintNoteText != null)
                _keyHintNoteText.text = note ?? string.Empty;
        }

        public void PlayBootAnimation()
        {
            if (_runtimeCrtMat == null) return;
            if (_bootCoroutine != null) StopCoroutine(_bootCoroutine);
            _bootCoroutine = StartCoroutine(BootRoutine());
        }

        private IEnumerator BootRoutine()
        {
            _runtimeCrtMat.SetFloat(BootExpandId, 0.02f);
            yield return Ease.Tween(0.42f, t =>
            {
                if (_runtimeCrtMat != null)
                    _runtimeCrtMat.SetFloat(BootExpandId, Mathf.Lerp(0.02f, 1f, t));
            }, Ease.OutCubic, true);
            if (_runtimeCrtMat != null) _runtimeCrtMat.SetFloat(BootExpandId, 1f);
            _bootCoroutine = null;
        }

        public void TriggerCrashGlitch(float duration)
        {
            _glitchDuration = Mathf.Max(0.1f, duration);
            _glitchTimer = _glitchDuration;
            _crashLedTimer = duration;
        }

        public void TriggerDegauss()
        {
            if (_runtimeCrtMat == null) return;
            RetroAudioManager.Instance?.PlayDegauss();
            if (_degaussCoroutine != null) StopCoroutine(_degaussCoroutine);
            _degaussCoroutine = StartCoroutine(DegaussRoutine());
        }

        private IEnumerator DegaussRoutine()
        {
            yield return Ease.Tween(0.55f, t =>
            {
                float wave = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.4f);
                if (_runtimeCrtMat != null)
                    _runtimeCrtMat.SetFloat(DegaussId, wave);
            }, Ease.Linear, true);
            if (_runtimeCrtMat != null) _runtimeCrtMat.SetFloat(DegaussId, 0f);
            _degaussCoroutine = null;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (_glitchTimer > 0f && _runtimeCrtMat != null)
            {
                _glitchTimer -= dt;
                float k = Mathf.Clamp01(_glitchTimer / _glitchDuration);
                _runtimeCrtMat.SetFloat(GlitchId, k * 0.92f);
                _runtimeCrtMat.SetFloat(RedFlashId, k * 0.78f);
                if (_glitchTimer <= 0f)
                {
                    _runtimeCrtMat.SetFloat(GlitchId, 0f);
                    _runtimeCrtMat.SetFloat(RedFlashId, 0f);
                }
            }

            if (_crashLedTimer > 0f)
            {
                _crashLedTimer -= dt;
                SetLedColor(RetroPalette.CrimsonHazard, 1.0f);
                return;
            }

            switch (_ledState)
            {
                case GameState.Paused:
                    SetLedColor(RetroPalette.AmberAccent, 0.85f);
                    break;
                case GameState.Editing:
                {
                    float editPulse = 0.78f + 0.22f * Mathf.Sin(Time.unscaledTime * 1.8f);
                    SetLedColor(RetroPalette.AmberAccent, editPulse);
                    break;
                }
                case GameState.Ended:
                {
                    float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 5.0f);
                    SetLedColor(RetroPalette.PhosphorBright, pulse);
                    break;
                }
                default:
                {
                    float breath = 0.68f + 0.32f * Mathf.Sin(Time.unscaledTime * 2.2f);
                    SetLedColor(RetroPalette.PhosphorMain, breath);
                    break;
                }
            }
        }

        private void SetLedColor(Color baseCol, float intensity)
        {
            if (_powerLed != null)
            {
                _powerLed.color = Color.Lerp(RetroPalette.BezelRecess, baseCol, intensity);
            }
            if (_powerLedGlow != null)
            {
                _powerLedGlow.color = RetroPalette.WithAlpha(baseCol, intensity * 0.42f);
            }
        }

        private void OnDisable()
        {
            GameSettings.OnSettingsChanged -= ApplyCrtSettings;
            if (_bootCoroutine != null)
            {
                StopCoroutine(_bootCoroutine);
                _bootCoroutine = null;
            }
            if (_degaussCoroutine != null)
            {
                StopCoroutine(_degaussCoroutine);
                _degaussCoroutine = null;
            }
            _glitchTimer = 0f;
            _crashLedTimer = 0f;
            if (_runtimeCrtMat != null)
            {
                _runtimeCrtMat.SetFloat(BootExpandId, 1f);
                _runtimeCrtMat.SetFloat(GlitchId, 0f);
                _runtimeCrtMat.SetFloat(RedFlashId, 0f);
                _runtimeCrtMat.SetFloat(DegaussId, 0f);
            }
        }
    }
}
