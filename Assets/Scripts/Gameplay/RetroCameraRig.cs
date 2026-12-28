using UnityEngine;

namespace Phosphor94
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class RetroCameraRig : MonoBehaviour
    {
        public static RetroCameraRig Instance { get; private set; }

        [SerializeField] private Camera _cam;
        [SerializeField] private Transform _target;
        [SerializeField] private float _smoothSpeed = 8.5f;
        [SerializeField] private float _lookAhead = 1.4f;
        [SerializeField] private float _lookAheadLerp = 4.8f;
        [SerializeField] private float _titleCruiseSpeed = 0.8f;

        private Bounds _levelBounds = new Bounds(new Vector3(22f, 7.5f, 0f), new Vector3(44f, 15f, 10f));
        private bool _hasBounds;
        private float _currentLookAhead;
        private float _shakeAmp;
        private float _shakeDuration;
        private float _shakeTimer;
        private float _titleDir = 1f;
        private bool _titleMode = true;
        private Vector3 _basePos;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (_cam == null) _cam = GetComponent<Camera>();
            _basePos = transform.position;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void SetTarget(Transform target)
        {
            _target = target;
        }

        public void SetLevelBounds(Bounds bounds)
        {
            _levelBounds = bounds;
            _hasBounds = true;
            SnapToTarget();
        }

        public void SetTitleMode(bool titleMode)
        {
            _titleMode = titleMode;
            if (titleMode)
            {
                _titleDir = 1f;
            }
            else
            {
                SnapToTarget();
            }
        }

        public void SnapToTarget()
        {
            if (_target == null) return;
            _currentLookAhead = 0f;
            Vector3 desired = new Vector3(_target.position.x, _target.position.y + 0.6f, -10f);
            _basePos = ClampToBounds(desired);
            transform.position = _basePos;
        }

        public void Shake(float amplitude, float duration = 0.16f)
        {
            if (!GameSettings.ScreenShakeEnabled) return;
            if (amplitude >= _shakeAmp || _shakeTimer <= 0f)
            {
                _shakeAmp = amplitude;
                _shakeDuration = Mathf.Max(0.05f, duration);
                _shakeTimer = _shakeDuration;
            }
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;

            if (_titleMode)
            {
                float halfW = _cam != null ? _cam.orthographicSize * _cam.aspect : 10f;
                float minX = _levelBounds.min.x + halfW;
                float maxX = _levelBounds.max.x - halfW;
                if (minX > maxX)
                {
                    _basePos.x = _levelBounds.center.x;
                }
                else
                {
                    _basePos.x += _titleDir * _titleCruiseSpeed * dt;
                    if (_basePos.x >= maxX)
                    {
                        _basePos.x = maxX;
                        _titleDir = -1f;
                    }
                    else if (_basePos.x <= minX)
                    {
                        _basePos.x = minX;
                        _titleDir = 1f;
                    }
                }
                _basePos.y = _levelBounds.center.y;
                _basePos.z = -10f;
                _basePos = ClampToBounds(_basePos);
            }
            else if (_target != null)
            {
                float facing = 1f;
                var pc = _target.GetComponent<RetroPlayerController>();
                if (pc != null) facing = pc.FacingDir;

                _currentLookAhead = Mathf.Lerp(_currentLookAhead, facing * _lookAhead, 1f - Mathf.Exp(-_lookAheadLerp * Time.deltaTime));
                Vector3 desired = new Vector3(_target.position.x + _currentLookAhead, _target.position.y + 0.55f, -10f);
                desired = ClampToBounds(desired);

                // Subtle deadzone to keep pixel camera stable during tiny idle oscillations
                float dx = desired.x - _basePos.x;
                float dy = desired.y - _basePos.y;
                if (Mathf.Abs(dx) > 0.08f)
                    _basePos.x = Mathf.Lerp(_basePos.x, desired.x, 1f - Mathf.Exp(-_smoothSpeed * Time.deltaTime));
                if (Mathf.Abs(dy) > 0.14f)
                    _basePos.y = Mathf.Lerp(_basePos.y, desired.y, 1f - Mathf.Exp(-(_smoothSpeed * 0.85f) * Time.deltaTime));

                _basePos.z = -10f;
                _basePos = ClampToBounds(_basePos);
            }

            Vector3 shakeOffset = Vector3.zero;
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= dt;
                float k = Mathf.Clamp01(_shakeTimer / Mathf.Max(0.01f, _shakeDuration));
                float amp = _shakeAmp * k;
                shakeOffset = new Vector3(Random.Range(-amp, amp), Random.Range(-amp, amp), 0f);
                if (_shakeTimer <= 0f) _shakeAmp = 0f;
            }

            transform.position = _basePos + shakeOffset;

            if (RetroVfxManager.Instance != null)
            {
                RetroVfxManager.Instance.FollowAmbientCenter(_basePos);
            }
        }

        private Vector3 ClampToBounds(Vector3 pos)
        {
            if (!_hasBounds || _cam == null) return pos;

            float halfH = _cam.orthographicSize;
            float halfW = halfH * _cam.aspect;

            if (_levelBounds.size.x <= halfW * 2f)
                pos.x = _levelBounds.center.x;
            else
                pos.x = Mathf.Clamp(pos.x, _levelBounds.min.x + halfW, _levelBounds.max.x - halfW);

            if (_levelBounds.size.y <= halfH * 2f)
                pos.y = _levelBounds.center.y;
            else
                pos.y = Mathf.Clamp(pos.y, _levelBounds.min.y + halfH, _levelBounds.max.y - halfH);

            return pos;
        }
    }
}
