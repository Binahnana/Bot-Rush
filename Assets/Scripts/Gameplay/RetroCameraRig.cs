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
        private bool _editorMode;
        private bool _cinematicMode;
        private Transform _cinematicFollowTarget;
        private Vector2 _cinematicFollowOffset;
        private bool _cinematicPanning;
        private int _cinematicToken;
        private RetroPlayerController _targetController;
        private const float DefaultOrthoSize = 6.75f;
        private Vector3 _basePos;

        public bool EditorMode => _editorMode;
        public Camera Cam => _cam;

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
            _targetController = target != null ? target.GetComponent<RetroPlayerController>() : null;
        }

        public void SetLevelBounds(Bounds bounds)
        {
            _levelBounds = bounds;
            _hasBounds = true;
            if (!_editorMode && !_cinematicMode)
                SnapToTarget();
        }

        public void SetTitleMode(bool titleMode)
        {
            if (titleMode)
            {
                ClearCinematicMode(false);
                _titleMode = true;
                _titleDir = 1f;
            }
            else
            {
                _titleMode = false;
                if (!_editorMode)
                    SnapToTarget();
            }
        }

        public void SetEditorMode(bool enabled)
        {
            _editorMode = enabled;
            _cinematicToken++;
            _cinematicMode = false;
            _cinematicFollowTarget = null;
            _cinematicPanning = false;
            _shakeTimer = 0f;
            _shakeAmp = 0f;
            if (enabled)
            {
                _titleMode = false;
            }
            else
            {
                if (_cam != null) _cam.orthographicSize = DefaultOrthoSize;
                SnapToTarget();
            }
        }

        public System.Collections.IEnumerator PanAndZoomToTarget(Transform target, float targetOrthoSize, float duration, Vector2 offset = default)
        {
            if (_editorMode) yield break;

            int token = ++_cinematicToken;
            _cinematicMode = true;
            _cinematicFollowTarget = target;
            _cinematicFollowOffset = offset;
            _cinematicPanning = true;
            _titleMode = false;

            Vector3 startPos = _basePos;
            float startOrtho = _cam != null ? _cam.orthographicSize : DefaultOrthoSize;
            float elapsed = 0f;
            duration = Mathf.Max(0.05f, duration);

            while (elapsed < duration && _cinematicMode && !_editorMode && token == _cinematicToken)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / duration);
                float ease = u < 0.5f ? 2f * u * u : 1f - Mathf.Pow(-2f * u + 2f, 2f) * 0.5f;

                if (_cam != null)
                    _cam.orthographicSize = Mathf.Lerp(startOrtho, targetOrthoSize, ease);

                if (target != null)
                {
                    Vector3 goal = new Vector3(target.position.x + offset.x, target.position.y + offset.y, -10f);
                    goal = ClampToBounds(goal);
                    _basePos = Vector3.Lerp(startPos, goal, ease);
                    _basePos.z = -10f;
                }

                yield return null;
            }

            if (token == _cinematicToken && _cinematicMode && !_editorMode)
            {
                if (_cam != null)
                    _cam.orthographicSize = targetOrthoSize;
                if (target != null)
                {
                    Vector3 goal = new Vector3(target.position.x + offset.x, target.position.y + offset.y, -10f);
                    _basePos = ClampToBounds(goal);
                }
                _cinematicPanning = false;
            }
        }

        public void ClearCinematicMode(bool snapToTarget = false)
        {
            _cinematicToken++;
            _cinematicMode = false;
            _cinematicFollowTarget = null;
            _cinematicPanning = false;
            if (_cam != null && !_editorMode)
                _cam.orthographicSize = DefaultOrthoSize;
            if (snapToTarget && !_editorMode)
                SnapToTarget();
        }

        public void SetEditorView(Vector3 pos, float orthoSize)
        {
            _basePos = new Vector3(pos.x, pos.y, -10f);
            transform.position = _basePos;
            if (_cam != null)
                _cam.orthographicSize = orthoSize;
            if (RetroVfxManager.Instance != null)
                RetroVfxManager.Instance.FollowAmbientCenter(_basePos);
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
            if (_editorMode || !GameSettings.ScreenShakeEnabled) return;
            if (amplitude >= _shakeAmp || _shakeTimer <= 0f)
            {
                _shakeAmp = amplitude;
                _shakeDuration = Mathf.Max(0.05f, duration);
                _shakeTimer = _shakeDuration;
            }
        }

        private void LateUpdate()
        {
            if (_editorMode)
                return;

            float dt = Time.unscaledDeltaTime;

            if (_cinematicMode)
            {
                if (!_cinematicPanning && _cinematicFollowTarget != null)
                {
                    Vector3 desired = new Vector3(
                        _cinematicFollowTarget.position.x + _cinematicFollowOffset.x,
                        _cinematicFollowTarget.position.y + _cinematicFollowOffset.y,
                        -10f);
                    desired = ClampToBounds(desired);
                    _basePos = Vector3.Lerp(_basePos, desired, 1f - Mathf.Exp(-7.5f * dt));
                    _basePos.z = -10f;
                }
            }
            else if (_titleMode)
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
                float facing = _targetController != null ? _targetController.FacingDir : 1f;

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
