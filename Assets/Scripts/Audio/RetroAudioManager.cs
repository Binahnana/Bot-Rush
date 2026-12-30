using System.Collections.Generic;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

namespace Phosphor94
{
    /// <summary>
    /// Procedural 90s PC-speaker / square-wave retro synthesizer + subtle 60Hz CRT hum + arpeggiated terminal bass BGM.
    /// Every synthesized clip has a 5ms fade-in/out envelope to prevent clicks/pops.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class RetroAudioManager : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            _prefsLoaded = false;
            _prefsDirty = false;
        }

        public static RetroAudioManager Instance { get; private set; }

        public static float MusicVolume
        {
            get
            {
                EnsurePrefsLoaded();
                return _musicVolume;
            }
            set
            {
                _prefsLoaded = true;
                _musicVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat("Phosphor94_MusicVol", _musicVolume);
                _prefsDirty = true;
                if (Instance != null) Instance.ApplyVolumes();
            }
        }

        public static float SfxVolume
        {
            get
            {
                EnsurePrefsLoaded();
                return _sfxVolume;
            }
            set
            {
                _prefsLoaded = true;
                _sfxVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat("Phosphor94_SfxVol", _sfxVolume);
                _prefsDirty = true;
                if (Instance != null) Instance.ApplyVolumes();
            }
        }

        private static bool _prefsLoaded;
        private static bool _prefsDirty;
        private static float _musicVolume = 0.55f;
        private static float _sfxVolume = 0.72f;

        private static void FlushPrefsIfDirty()
        {
            if (!_prefsDirty) return;
            _prefsDirty = false;
            PlayerPrefs.Save();
        }

        private static void EnsurePrefsLoaded()
        {
            if (_prefsLoaded) return;
            _musicVolume = PlayerPrefs.GetFloat("Phosphor94_MusicVol", 0.55f);
            _sfxVolume = PlayerPrefs.GetFloat("Phosphor94_SfxVol", 0.72f);
            _prefsLoaded = true;
        }

        private const int SampleRate = 22050;
        private const int SfxPoolSize = 8;
        private const float BaseMusicGain = 0.24f;
        private const float BaseHumGain = 0.045f;
        private const float DuckMultiplier = 0.5f; // -6 dB when paused

        private AudioSource[] _sfxPool;
        private int _sfxPoolCursor;
        private AudioSource _musicSource;
        private AudioSource _humSource;
        private readonly List<AudioClip> _createdClips = new List<AudioClip>();

        private bool _isDucked;
#if UNITY_WEBGL && !UNITY_EDITOR
        private bool _webAudioUnlocked;
#endif
        private float _lastTerrainCrushTime = -10f;
        private float _lastBossStepTime = -10f;
        private float _lastCrumbleTickTime = -10f;
        private float _lastCrumbleBreakTime = -10f;

        private AudioClip _sfxJump;
        private AudioClip _sfxLand;
        private AudioClip _sfxWallJump;
        private AudioClip _sfxDash;
        private AudioClip _sfxBounce;
        private AudioClip _sfxDashRefresh;
        private AudioClip _sfxCrumbleTick;
        private AudioClip _sfxCrumbleBreak;
        private AudioClip _sfxCheckpoint;
        private AudioClip _sfxDeath;
        private AudioClip _sfxSectorClear;
        private AudioClip _sfxUiClick;
        private AudioClip _sfxLocked;
        private AudioClip _sfxBoot;
        private AudioClip _sfxDegauss;
        private AudioClip _sfxTurretShoot;
        private AudioClip _sfxLightningZap;
        private AudioClip _sfxDoorUnlock;
        private AudioClip _sfxStarCollect;
        private AudioClip _sfxBossAlarm;
        private AudioClip _sfxBossStep;
        private AudioClip _sfxPowerBreaker;
        private AudioClip _sfxBossPowerDown;
        private AudioClip _sfxBossShutdownThud;
        private AudioClip _sfxTerrainCrush;
        private AudioClip _sfxLaserCharge;
        private AudioClip _sfxBossLaserFire;
        private AudioClip _bgmLoop;
        private AudioClip _crtHumLoop;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            _prefsLoaded = false;
            EnsurePrefsLoaded();

            _sfxPool = new AudioSource[SfxPoolSize];
            for (int i = 0; i < SfxPoolSize; i++)
                _sfxPool[i] = CreateSource($"SFX_Source_{i}", false);
            _musicSource = CreateSource("BGM_Source", true);
            _humSource = CreateSource("CRT_Hum_Source", true);

            BuildAllClips();

            _musicSource.clip = _bgmLoop;
            _humSource.clip = _crtHumLoop;
            ApplyVolumes();
            _musicSource.Play();
            _humSource.Play();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
                FlushPrefsIfDirty();
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        private void Update()
        {
            if (_webAudioUnlocked) return;

            bool interacted = false;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame)
                interacted = true;

            Mouse mouse = Mouse.current;
            if (!interacted && mouse != null &&
                (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame))
                interacted = true;

            Touchscreen touch = Touchscreen.current;
            if (!interacted && touch != null && touch.primaryTouch.press.wasPressedThisFrame)
                interacted = true;

            if (interacted)
            {
                _webAudioUnlocked = true;
                EnsureAmbientLoopsPlaying();
            }
        }

        private void EnsureAmbientLoopsPlaying()
        {
            if (_musicSource != null && _bgmLoop != null && !_musicSource.isPlaying)
                _musicSource.Play();
            if (_humSource != null && _crtHumLoop != null && !_humSource.isPlaying)
                _humSource.Play();
            ApplyVolumes();
        }
#endif

        private void OnApplicationQuit()
        {
            FlushPrefsIfDirty();
        }

        private void OnDestroy()
        {
            FlushPrefsIfDirty();

            if (_musicSource != null) _musicSource.Stop();
            if (_humSource != null) _humSource.Stop();
            if (_sfxPool != null)
            {
                for (int i = 0; i < _sfxPool.Length; i++)
                {
                    if (_sfxPool[i] != null)
                        _sfxPool[i].Stop();
                }
            }

            for (int i = 0; i < _createdClips.Count; i++)
            {
                if (_createdClips[i] != null)
                    Destroy(_createdClips[i]);
            }
            _createdClips.Clear();

            if (Instance == this)
                Instance = null;
        }

        private AudioSource CreateSource(string name, bool loop)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.ignoreListenerPause = true;
            return src;
        }

        public void SetPausedDuck(bool paused)
        {
            _isDucked = paused;
            ApplyVolumes();
        }

        public void ApplyVolumes()
        {
            float duck = _isDucked ? DuckMultiplier : 1f;
            if (_musicSource != null)
                _musicSource.volume = BaseMusicGain * _musicVolume * duck;
            if (_humSource != null)
                _humSource.volume = BaseHumGain * _musicVolume * duck;
            if (_sfxPool != null)
            {
                for (int i = 0; i < _sfxPool.Length; i++)
                {
                    if (_sfxPool[i] != null)
                        _sfxPool[i].volume = _sfxVolume;
                }
            }
        }

        public void PlayJump() => PlayOneShot(_sfxJump, 0.72f, Random.Range(0.96f, 1.05f));
        public void PlayLand() => PlayOneShot(_sfxLand, 0.50f, Random.Range(0.92f, 1.06f));
        public void PlayWallJump() => PlayOneShot(_sfxWallJump, 0.74f, Random.Range(0.98f, 1.07f));
        public void PlayDash() => PlayOneShot(_sfxDash, 0.85f, Random.Range(0.95f, 1.05f));
        public void PlayBounce() => PlayOneShot(_sfxBounce, 0.85f, 1f);
        public void PlayDashRefresh() => PlayOneShot(_sfxDashRefresh, 0.76f, Random.Range(0.98f, 1.06f));
        public void PlayCrumbleTick()
        {
            if (Time.unscaledTime - _lastCrumbleTickTime < 0.08f) return;
            _lastCrumbleTickTime = Time.unscaledTime;
            PlayOneShot(_sfxCrumbleTick, 0.42f, Random.Range(0.95f, 1.1f));
        }

        public void PlayCrumbleBreak()
        {
            if (Time.unscaledTime - _lastCrumbleBreakTime < 0.10f) return;
            _lastCrumbleBreakTime = Time.unscaledTime;
            PlayOneShot(_sfxCrumbleBreak, 0.62f, Random.Range(0.9f, 1.05f));
        }
        public void PlayCheckpoint() => PlayOneShot(_sfxCheckpoint, 0.78f, 1f);
        public void PlayDeath() => PlayOneShot(_sfxDeath, 0.92f, 1f);
        public void PlaySectorClear() => PlayOneShot(_sfxSectorClear, 0.90f, 1f);
        public void PlayUiClick() => PlayOneShot(_sfxUiClick, 0.65f, 1f);
        public void PlayLocked() => PlayOneShot(_sfxLocked, 0.78f, 1f);
        public void PlayBoot() => PlayOneShot(_sfxBoot, 0.78f, 1f);
        public void PlayDegauss() => PlayOneShot(_sfxDegauss, 0.75f, 1f);
        public void PlayTurretShoot() => PlayOneShot(_sfxTurretShoot, 0.62f, Random.Range(0.95f, 1.06f));
        public void PlayLightningZap() => PlayOneShot(_sfxLightningZap, 0.52f, Random.Range(0.92f, 1.08f));
        public void PlayDoorUnlock() => PlayOneShot(_sfxDoorUnlock, 0.85f, 1f);
        public void PlayStarCollect() => PlayOneShot(_sfxStarCollect, 0.86f, 1f);
        public void PlayBossAlarm() => PlayOneShot(_sfxBossAlarm, 0.52f, 1f);
        public void PlayBossStep(float volumeScale = 1f)
        {
            if (volumeScale <= 0.02f || Time.unscaledTime - _lastBossStepTime < 0.16f) return;
            _lastBossStepTime = Time.unscaledTime;
            PlayOneShot(_sfxBossStep, 0.38f * Mathf.Clamp01(volumeScale), Random.Range(0.90f, 1.02f));
        }
        public void PlayPowerBreaker() => PlayOneShot(_sfxPowerBreaker, 0.68f, 1f);
        public void PlayBossPowerDown() => PlayOneShot(_sfxBossPowerDown, 0.65f, 1f);
        public void PlayBossShutdownThud() => PlayOneShot(_sfxBossShutdownThud, 0.70f, 1f);
        public void PlayTerrainCrush(float volumeScale = 1f)
        {
            if (volumeScale <= 0.02f || Time.unscaledTime - _lastTerrainCrushTime < 0.22f) return;
            _lastTerrainCrushTime = Time.unscaledTime;
            PlayOneShot(_sfxTerrainCrush, 0.40f * Mathf.Clamp01(volumeScale), Random.Range(0.86f, 1.04f));
        }
        public void PlayLaserCharge(float volumeScale = 1f)
        {
            if (volumeScale <= 0.02f) return;
            PlayOneShot(_sfxLaserCharge, 0.50f * Mathf.Clamp01(volumeScale), 1f);
        }
        public void PlayBossLaserFire(float volumeScale = 1f)
        {
            if (volumeScale <= 0.02f) return;
            PlayOneShot(_sfxBossLaserFire, 0.56f * Mathf.Clamp01(volumeScale), 1f);
        }

        private void PlayOneShot(AudioClip clip, float scale, float pitch)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            EnsureAmbientLoopsPlaying();
#endif
            if (clip == null || _sfxPool == null || _sfxPool.Length == 0 || _sfxVolume <= 0.001f)
                return;

            AudioSource chosen = null;
            for (int i = 0; i < _sfxPool.Length; i++)
            {
                int idx = (_sfxPoolCursor + i) % _sfxPool.Length;
                AudioSource candidate = _sfxPool[idx];
                if (candidate != null && !candidate.isPlaying)
                {
                    chosen = candidate;
                    _sfxPoolCursor = (idx + 1) % _sfxPool.Length;
                    break;
                }
            }

            if (chosen == null)
            {
                chosen = _sfxPool[_sfxPoolCursor];
                _sfxPoolCursor = (_sfxPoolCursor + 1) % _sfxPool.Length;
            }

            if (chosen == null) return;
            chosen.pitch = pitch;
            chosen.PlayOneShot(clip, scale);
        }

        private AudioClip RegisterClip(AudioClip clip)
        {
            if (clip != null)
                _createdClips.Add(clip);
            return clip;
        }

        private void BuildAllClips()
        {
            _sfxJump = RegisterClip(CreateSweep("SFX_Jump", 0.11f, 220f, 540f, WaveType.Square, 0.45f, 0.0f));
            _sfxLand = RegisterClip(CreateSweep("SFX_Land", 0.065f, 140f, 65f, WaveType.Triangle, 0.50f, 0.18f));
            _sfxWallJump = RegisterClip(CreateSweep("SFX_WallJump", 0.12f, 300f, 680f, WaveType.Square, 0.44f, 0.05f));
            _sfxDash = RegisterClip(CreateSweep("SFX_Dash", 0.14f, 520f, 110f, WaveType.NoiseMix, 0.52f, 0.55f));
            _sfxBounce = RegisterClip(CreateBounceClip("SFX_Bounce"));
            _sfxDashRefresh = RegisterClip(CreateTwoTone("SFX_DashRefresh", 587.33f, 880f, 0.065f, 0.095f, WaveType.Square, 0.38f));
            _sfxCrumbleTick = RegisterClip(CreateSweep("SFX_CrumbleTick", 0.032f, 380f, 280f, WaveType.Square, 0.28f, 0.15f));
            _sfxCrumbleBreak = RegisterClip(CreateSweep("SFX_CrumbleBreak", 0.18f, 210f, 48f, WaveType.NoiseMix, 0.48f, 0.72f));
            _sfxCheckpoint = RegisterClip(CreateArpClip("SFX_Checkpoint", new[] { 440f, 554.37f, 659.25f }, 0.065f, 0.38f));
            _sfxDeath = RegisterClip(CreateDeathClip("SFX_Death"));
            _sfxSectorClear = RegisterClip(CreateArpClip("SFX_SectorClear", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.11f, 0.44f));
            _sfxUiClick = RegisterClip(CreateSweep("SFX_UiClick", 0.035f, 880f, 660f, WaveType.Square, 0.32f, 0f));
            _sfxLocked = RegisterClip(CreateTwoTone("SFX_Locked", 185f, 138f, 0.065f, 0.11f, WaveType.Square, 0.36f));
            _sfxBoot = RegisterClip(CreateBootClip("SFX_Boot"));
            _sfxDegauss = RegisterClip(CreateDegaussClip("SFX_Degauss"));
            _sfxTurretShoot = RegisterClip(CreateSweep("SFX_TurretShoot", 0.09f, 760f, 160f, WaveType.Pulse25, 0.36f, 0.14f));
            _sfxLightningZap = RegisterClip(CreateSweep("SFX_LightningZap", 0.12f, 1180f, 240f, WaveType.NoiseMix, 0.36f, 0.78f));
            _sfxDoorUnlock = RegisterClip(CreateDoorUnlockClip("SFX_DoorUnlock"));
            _sfxStarCollect = RegisterClip(CreateArpClip("SFX_StarCollect", new[] { 659.25f, 880f, 1318.51f }, 0.075f, 0.44f));
            _sfxBossAlarm = RegisterClip(CreateBossAlarmClip("SFX_BossAlarm"));
            _sfxBossStep = RegisterClip(CreateBossStepClip("SFX_BossStep"));
            _sfxPowerBreaker = RegisterClip(CreatePowerBreakerClip("SFX_PowerBreaker"));
            _sfxBossPowerDown = RegisterClip(CreateBossPowerDownClip("SFX_BossPowerDown"));
            _sfxBossShutdownThud = RegisterClip(CreateBossShutdownThudClip("SFX_BossShutdownThud"));
            _sfxTerrainCrush = RegisterClip(CreateTerrainCrushClip("SFX_TerrainCrush"));
            _sfxLaserCharge = RegisterClip(CreateLaserChargeClip("SFX_LaserCharge"));
            _sfxBossLaserFire = RegisterClip(CreateBossLaserFireClip("SFX_BossLaserFire"));
            _crtHumLoop = RegisterClip(CreateHumLoop("CRT_Hum"));
            _bgmLoop = RegisterClip(CreateTerminalBgmLoop("BGM_TerminalArp"));
        }

        private enum WaveType { Square, Triangle, Pulse25, NoiseMix }

        private static float SampleWave(WaveType type, float phase, float noiseAmount, System.Random rng)
        {
            float s;
            switch (type)
            {
                case WaveType.Square:
                    s = Mathf.Sin(phase * Mathf.PI * 2f) >= 0f ? 1f : -1f;
                    break;
                case WaveType.Pulse25:
                    s = (phase % 1f) < 0.25f ? 1f : -1f;
                    break;
                case WaveType.Triangle:
                    s = Mathf.PingPong(phase * 4f, 2f) - 1f;
                    break;
                default:
                    s = Mathf.Sin(phase * Mathf.PI * 2f) >= 0f ? 1f : -1f;
                    break;
            }

            if (noiseAmount > 0.001f)
            {
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                s = Mathf.Lerp(s, n, noiseAmount);
            }
            return s;
        }

        private static void ApplyLowPass(float[] data, float cutoffHz)
        {
            if (data == null || data.Length == 0) return;
            float rc = 1f / (2f * Mathf.PI * Mathf.Max(20f, cutoffHz));
            float dt = 1f / SampleRate;
            float alpha = dt / (rc + dt);
            float y = data[0];
            for (int i = 1; i < data.Length; i++)
            {
                y += alpha * (data[i] - y);
                data[i] = y;
            }
        }

        private static void ApplyFade(float[] data, float fadeSeconds = 0.005f)
        {
            int fadeSamples = Mathf.Min(data.Length / 2, Mathf.Max(1, Mathf.RoundToInt(fadeSeconds * SampleRate)));
            for (int i = 0; i < fadeSamples; i++)
            {
                float w = (float)i / fadeSamples;
                data[i] *= w;
                data[data.Length - 1 - i] *= w;
            }
        }

        private static AudioClip CreateSweep(string name, float duration, float startHz, float endHz, WaveType type, float gain, float noiseAmount)
        {
            int count = Mathf.Max(16, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[count];
            float phase = 0f;
            var rng = new System.Random(name.GetHashCode());

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(startHz, endHz, t);
                phase += freq / SampleRate;
                float env = (1f - t * 0.85f);
                data[i] = SampleWave(type, phase, noiseAmount, rng) * env * gain;
            }
            ApplyFade(data);
            return MakeClip(name, data);
        }

        private static AudioClip CreateTwoTone(string name, float f1, float f2, float d1, float d2, WaveType type, float gain)
        {
            int c1 = Mathf.RoundToInt(d1 * SampleRate);
            int c2 = Mathf.RoundToInt(d2 * SampleRate);
            float[] data = new float[c1 + c2];
            float phase = 0f;
            var rng = new System.Random(name.GetHashCode());

            for (int i = 0; i < data.Length; i++)
            {
                float freq = i < c1 ? f1 : f2;
                float localT = i < c1 ? (float)i / c1 : (float)(i - c1) / c2;
                phase += freq / SampleRate;
                data[i] = SampleWave(type, phase, 0f, rng) * (1f - localT * 0.55f) * gain;
            }
            ApplyFade(data);
            return MakeClip(name, data);
        }

        private static AudioClip CreateBounceClip(string name)
        {
            float duration = 0.20f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[count];
            float phase = 0f;
            var rng = new System.Random(42);
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = 180f + Mathf.Pow(t, 0.7f) * 620f + Mathf.Sin(t * 28f) * 40f;
                phase += freq / SampleRate;
                data[i] = SampleWave(WaveType.Square, phase, 0f, rng) * (1f - t * 0.7f) * 0.44f;
            }
            ApplyFade(data);
            return MakeClip(name, data);
        }

        private static AudioClip CreateArpClip(string name, float[] notes, float noteDur, float gain)
        {
            int perNote = Mathf.RoundToInt(noteDur * SampleRate);
            float[] data = new float[perNote * notes.Length];
            float phase = 0f;
            var rng = new System.Random(name.GetHashCode());

            for (int n = 0; n < notes.Length; n++)
            {
                for (int i = 0; i < perNote; i++)
                {
                    float localT = (float)i / perNote;
                    phase += notes[n] / SampleRate;
                    float env = n == notes.Length - 1 ? (1f - localT * 0.65f) : (1f - localT * 0.25f);
                    data[n * perNote + i] = SampleWave(WaveType.Pulse25, phase, 0f, rng) * env * gain;
                }
            }
            ApplyFade(data);
            return MakeClip(name, data);
        }

        private static AudioClip CreateDeathClip(string name)
        {
            float duration = 0.34f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[count];
            float phase = 0f;
            var rng = new System.Random(94);
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float step = Mathf.Floor(t * 10f) / 10f;
                float freq = Mathf.Lerp(320f, 52f, step);
                phase += freq / SampleRate;
                float noiseMix = Mathf.Lerp(0.18f, 0.78f, t);
                data[i] = SampleWave(WaveType.Square, phase, noiseMix, rng) * (1f - t * 0.6f) * 0.50f;
            }
            ApplyFade(data);
            return MakeClip(name, data);
        }

        private static AudioClip CreateBootClip(string name)
        {
            float duration = 0.42f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[count];
            float phase = 0f;
            var rng = new System.Random(1994);
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = t < 0.18f ? 1046.5f : (t < 0.24f ? 0f : Mathf.Lerp(120f, 523.25f, (t - 0.24f) / 0.76f));
                if (freq > 1f)
                {
                    phase += freq / SampleRate;
                    data[i] = SampleWave(WaveType.Pulse25, phase, 0.05f, rng) * (1f - t * 0.5f) * 0.35f;
                }
            }
            ApplyFade(data);
            return MakeClip(name, data);
        }

        private static AudioClip CreateDoorUnlockClip(string name)
        {
            float duration = 0.24f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[count];
            float phase = 0f;
            var rng = new System.Random(name.GetHashCode());

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                if (t < 0.22f)
                {
                    phase += 523.25f / SampleRate;
                    data[i] = SampleWave(WaveType.Square, phase, 0f, rng) * 0.38f;
                }
                else if (t < 0.44f)
                {
                    phase += 783.99f / SampleRate;
                    data[i] = SampleWave(WaveType.Square, phase, 0f, rng) * 0.40f;
                }
                else
                {
                    float st = (t - 0.44f) / 0.56f;
                    float freq = Mathf.Lerp(260f, 92f, st);
                    phase += freq / SampleRate;
                    data[i] = SampleWave(WaveType.NoiseMix, phase, 0.42f, rng) * (1f - st * 0.6f) * 0.38f;
                }
            }
            ApplyFade(data);
            return MakeClip(name, data);
        }

        private static AudioClip CreateDegaussClip(string name)
        {
            float duration = 0.45f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = 58f + Mathf.Sin(t * Mathf.PI * 10f) * 18f * (1f - t);
                phase += freq / SampleRate;
                float env = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.3f);
                data[i] = Mathf.Clamp(Mathf.Sin(phase * Mathf.PI * 2f) * 1.8f, -1f, 1f) * env * 0.45f;
            }
            ApplyFade(data);
            return MakeClip(name, data);
        }

        private static AudioClip CreateBossStepClip(string name)
        {
            float duration = 0.13f;
            int count = Mathf.Max(16, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[count];
            float phase = 0f;
            var rng = new System.Random(name.GetHashCode());

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(96f, 36f, t);
                phase += freq / SampleRate;
                float env = 1f - t * 0.85f;
                data[i] = SampleWave(WaveType.Triangle, phase, 0.10f, rng) * env * 0.48f;
            }
            ApplyLowPass(data, 480f);
            ApplyFade(data);
            return MakeClip(name, data);
        }

        private static AudioClip CreateBossAlarmClip(string name)
        {
            float duration = 0.44f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[count];
            float phase = 0f;
            var rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float pulseT = (t < 0.46f) ? (t / 0.46f) : (t < 0.54f ? -1f : (t - 0.54f) / 0.46f);
                if (pulseT < 0f)
                {
                    data[i] = 0f;
                    continue;
                }
                float freq = Mathf.Lerp(420f, 660f, pulseT);
                phase += freq / SampleRate;
                float sq = SampleWave(WaveType.Square, phase, 0f, rng);
                float tri = SampleWave(WaveType.Triangle, phase, 0f, rng);
                float env = (1f - pulseT * 0.25f) * 0.34f;
                data[i] = (sq * 0.55f + tri * 0.45f) * env;
            }
            ApplyLowPass(data, 1400f);
            ApplyFade(data);
            return MakeClip(name, data);
        }

        private static AudioClip CreatePowerBreakerClip(string name)
        {
            float duration = 0.34f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[count];
            float phase = 0f;
            var rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                if (t < 0.14f)
                {
                    // Heavy mechanical lever clunk
                    float lt = t / 0.14f;
                    float freq = Mathf.Lerp(320f, 88f, lt);
                    phase += freq / SampleRate;
                    data[i] = SampleWave(WaveType.Square, phase, 0.48f, rng) * (1f - lt * 0.35f) * 0.62f;
                }
                else
                {
                    // High-voltage relay disconnect arc snap
                    float lt = (t - 0.14f) / 0.86f;
                    float freq = Mathf.Lerp(1180f, 180f, lt * lt);
                    phase += freq / SampleRate;
                    float crackle = ((i / 180) % 5 == 0) ? 0.72f : 0.30f;
                    data[i] = SampleWave(WaveType.Pulse25, phase, crackle, rng) * (1f - lt * 0.82f) * 0.50f;
                }
            }
            ApplyFade(data);
            return MakeClip(name, data);
        }

        private static AudioClip CreateBossPowerDownClip(string name)
        {
            float duration = 1.50f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[count];
            float phase = 0f;
            var rng = new System.Random(808);
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                // Exponential turbine / capacitor whine dropping from 460Hz down to 38Hz
                float freq = 460f * Mathf.Pow(38f / 460f, t);
                // Slight voltage stutter wobble
                freq *= 1f + Mathf.Sin(t * Mathf.PI * 22f) * 0.045f * (1f - t);
                phase += freq / SampleRate;

                float sq = SampleWave(WaveType.Square, phase, 0f, rng);
                float tri = SampleWave(WaveType.Triangle, phase, 0f, rng);
                float s = sq * 0.55f + tri * 0.45f;

                // Intermittent electric arc crackles ("kzzzt")
                bool burst = (t > 0.04f && t < 0.10f) ||
                             (t > 0.25f && t < 0.31f) ||
                             (t > 0.50f && t < 0.57f) ||
                             (t > 0.74f && t < 0.82f) ||
                             (t > 0.88f && t < 0.93f);
                if (burst)
                {
                    float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                    s = Mathf.Lerp(s, n, 0.72f);
                }

                float env = Mathf.Pow(1f - t * 0.78f, 1.15f);
                if (t > 0.90f) env *= 1f - (t - 0.90f) / 0.10f;
                data[i] = Mathf.Clamp(s * env * 0.52f, -0.95f, 0.95f);
            }
            ApplyLowPass(data, 1800f);
            ApplyFade(data);
            return MakeClip(name, data);
        }

        private static AudioClip CreateBossShutdownThudClip(string name)
        {
            float duration = 0.28f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[count];
            float phase = 0f;
            var rng = new System.Random(1998);
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(135f, 34f, Mathf.Pow(t, 0.55f));
                phase += freq / SampleRate;
                float body = SampleWave(WaveType.Triangle, phase, 0f, rng);
                float impactNoise = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 14f);
                float env = Mathf.Exp(-t * 6.5f);
                data[i] = Mathf.Clamp((body * 0.72f + impactNoise * 0.65f) * env * 0.82f, -0.95f, 0.95f);
            }
            ApplyFade(data);
            return MakeClip(name, data);
        }

        private static AudioClip CreateTerrainCrushClip(string name)
        {
            float duration = 0.11f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[count];
            float phase = 0f;
            var rng = new System.Random(199401);
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(130f, 38f, Mathf.Pow(t, 0.55f));
                phase += freq / SampleRate;
                float tri = SampleWave(WaveType.Triangle, phase, 0f, rng);
                float sq = SampleWave(WaveType.Square, phase, 0f, rng);
                float grit = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Coarse crunchy rock/metal grain envelope
                float grainMask = ((i / 110) % 3 == 0) ? 0.92f : 0.58f;
                float s = tri * 0.55f + sq * 0.20f + grit * 0.38f * grainMask;
                float env = Mathf.Pow(1f - t * 0.85f, 0.9f);
                data[i] = Mathf.Clamp(s * env * 0.40f, -0.95f, 0.95f);
            }
            ApplyLowPass(data, 750f);
            ApplyFade(data, 0.006f);
            return MakeClip(name, data);
        }

        private static AudioClip CreateLaserChargeClip(string name)
        {
            float duration = 0.50f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[count];
            float phase = 0f;
            var rng = new System.Random(199402);
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(220f, 720f, Mathf.Pow(t, 1.35f));
                float mod = 1f + Mathf.Sin(t * Mathf.PI * 30f) * (0.04f + 0.05f * t);
                phase += (freq * mod) / SampleRate;
                float pulse = SampleWave(WaveType.Pulse25, phase, 0f, rng);
                float tri = SampleWave(WaveType.Triangle, phase * 0.5f, 0f, rng);
                // Rising urgent warning pulse gate toward lock release
                float gate = 0.72f + 0.28f * Mathf.Sin(t * Mathf.PI * Mathf.Lerp(10f, 28f, t));
                float env = Mathf.Lerp(0.32f, 0.95f, t) * gate;
                data[i] = Mathf.Clamp((pulse * 0.45f + tri * 0.55f) * env * 0.40f, -0.95f, 0.95f);
            }
            ApplyLowPass(data, 1500f);
            ApplyFade(data, 0.006f);
            return MakeClip(name, data);
        }

        private static AudioClip CreateBossLaserFireClip(string name)
        {
            float duration = 0.48f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[count];
            float subPhase = 0f;
            float sawPhase = 0f;
            var rng = new System.Random(199403);
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float subFreq = Mathf.Lerp(118f, 48f, Mathf.Pow(t, 0.65f));
                float sawFreq = Mathf.Lerp(640f, 145f, Mathf.Pow(t, 0.55f));
                subPhase += subFreq / SampleRate;
                sawPhase += sawFreq / SampleRate;

                float sub = SampleWave(WaveType.Triangle, subPhase, 0f, rng);
                float saw = ((sawPhase % 1f) * 2f - 1f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float punch = Mathf.Exp(-t * 10f);
                float sustain = Mathf.Pow(1f - t * 0.72f, 0.85f);
                float env = Mathf.Max(punch * 0.95f, sustain * 0.76f);
                float s = sub * 0.56f + saw * 0.22f + noise * (0.24f + punch * 0.12f);
                data[i] = Mathf.Clamp(s * env * 0.48f, -0.95f, 0.95f);
            }
            ApplyLowPass(data, 1200f);
            ApplyFade(data, 0.006f);
            return MakeClip(name, data);
        }

        private static AudioClip CreateHumLoop(string name)
        {
            // Exactly 1 second so 60Hz cycles loop seamlessly
            int count = SampleRate;
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float s = Mathf.Sin(t * 60f * Mathf.PI * 2f) * 0.65f
                        + Mathf.Sin(t * 120f * Mathf.PI * 2f) * 0.22f
                        + Mathf.Sin(t * 180f * Mathf.PI * 2f) * 0.08f;
                data[i] = s * 0.32f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip CreateTerminalBgmLoop(string name)
        {
            // 16-step hypnotic 90s terminal bassline / arpeggio at 120 BPM (8th notes = 0.25s, 4.0s loop)
            float stepDur = 0.25f;
            int steps = 16;
            int perStep = Mathf.RoundToInt(stepDur * SampleRate);
            float[] data = new float[perStep * steps];

            float[] bassHz =
            {
                110.00f, 110.00f, 130.81f, 110.00f,
                146.83f, 110.00f, 130.81f, 98.00f,
                110.00f, 110.00f, 164.81f, 146.83f,
                130.81f, 110.00f, 98.00f,  123.47f
            };

            float[] arpHz =
            {
                440.00f, 523.25f, 659.25f, 523.25f,
                587.33f, 440.00f, 523.25f, 392.00f,
                440.00f, 523.25f, 659.25f, 783.99f,
                659.25f, 523.25f, 493.88f, 392.00f
            };

            float bassPhase = 0f;
            float arpPhase = 0f;

            for (int step = 0; step < steps; step++)
            {
                float bFreq = bassHz[step];
                float aFreq = arpHz[step];
                for (int i = 0; i < perStep; i++)
                {
                    float localT = (float)i / perStep;
                    bassPhase += bFreq / SampleRate;
                    arpPhase += aFreq / SampleRate;

                    float bassEnv = Mathf.Exp(-localT * 4.2f);
                    float arpEnv = (step % 2 == 0) ? Mathf.Exp(-localT * 7.5f) * 0.42f : Mathf.Exp(-localT * 9.0f) * 0.24f;

                    float bass = (Mathf.PingPong(bassPhase * 4f, 2f) - 1f) * 0.65f
                               + ((bassPhase % 1f) < 0.25f ? 0.25f : -0.25f);
                    float arp = (arpPhase % 1f) < 0.18f ? 1f : -1f;

                    float sample = bass * bassEnv * 0.34f + arp * arpEnv * 0.16f;
                    data[step * perStep + i] = Mathf.Clamp(sample, -0.9f, 0.9f);
                }
            }

            ApplyFade(data, 0.008f);
            return MakeClip(name, data);
        }

        private static AudioClip MakeClip(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
