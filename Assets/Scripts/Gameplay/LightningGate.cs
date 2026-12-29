using UnityEngine;

namespace Phosphor94
{
    public class LightningGate : MonoBehaviour
    {
        private enum GateState
        {
            Off,
            Warning,
            Active
        }

        [SerializeField] private float _offDuration = 1.50f;
        [SerializeField] private float _warnDuration = 0.55f;
        [SerializeField] private float _activeDuration = 1.20f;
        [SerializeField] private float _audibleRange = 14f;

        private bool _vertical = true;
        private int _tileLength = 3;
        private bool _phaseB;
        private Sprite _emitterSprite;
        private Sprite _beam0;
        private Sprite _beam1;
        private Sprite _warnSprite;

        private SpriteRenderer _emitterA;
        private SpriteRenderer _emitterB;
        private SpriteRenderer[] _beamRenderers;
        private Vector3[] _beamBaseLocalPositions;
        private BoxCollider2D _col;

        private GateState _state = GateState.Off;
        private float _stateTimer;
        private float _animTimer;
        private bool _isActive;

        public void Configure(
            bool vertical,
            int tileLength,
            bool phaseB,
            Sprite emitterSprite,
            Sprite beam0,
            Sprite beam1,
            Sprite warnSprite,
            int hazardLayer)
        {
            _vertical = vertical;
            _tileLength = Mathf.Max(1, tileLength);
            _phaseB = phaseB;
            _emitterSprite = emitterSprite;
            _beam0 = beam0;
            _beam1 = beam1;
            _warnSprite = warnSprite;

            gameObject.layer = hazardLayer;
            BuildChildren(hazardLayer);
            ResetImmediate();
        }

        private void BuildChildren(int hazardLayer)
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            float halfSpan = (_tileLength - 1) * 0.5f;
            Quaternion horizRot = _vertical ? Quaternion.identity : Quaternion.Euler(0f, 0f, 90f);

            // End emitters slightly tucked toward the beam edges
            _emitterA = CreateChildSr("EmitterA", _emitterSprite, hazardLayer, 5);
            _emitterB = CreateChildSr("EmitterB", _emitterSprite, hazardLayer, 5);

            if (_vertical)
            {
                _emitterA.transform.localPosition = new Vector3(0f, halfSpan + 0.36f, 0f);
                _emitterA.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);
                _emitterB.transform.localPosition = new Vector3(0f, -halfSpan - 0.36f, 0f);
                _emitterB.transform.localRotation = Quaternion.identity;
            }
            else
            {
                _emitterA.transform.localPosition = new Vector3(-halfSpan - 0.36f, 0f, 0f);
                _emitterA.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
                _emitterB.transform.localPosition = new Vector3(halfSpan + 0.36f, 0f, 0f);
                _emitterB.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }

            _beamRenderers = new SpriteRenderer[_tileLength];
            _beamBaseLocalPositions = new Vector3[_tileLength];
            for (int i = 0; i < _tileLength; i++)
            {
                float offset = -halfSpan + i;
                Vector3 localPos = _vertical ? new Vector3(0f, offset, 0f) : new Vector3(offset, 0f, 0f);
                SpriteRenderer sr = CreateChildSr($"Beam_{i}", _beam0, hazardLayer, 4);
                sr.transform.localPosition = localPos;
                sr.transform.localRotation = horizRot;
                _beamRenderers[i] = sr;
                _beamBaseLocalPositions[i] = localPos;
            }

            _col = GetComponent<BoxCollider2D>();
            if (_col == null)
                _col = gameObject.AddComponent<BoxCollider2D>();
            _col.isTrigger = true;
            _col.offset = Vector2.zero;
            _col.size = _vertical
                ? new Vector2(0.40f, Mathf.Max(0.2f, _tileLength - 0.12f))
                : new Vector2(Mathf.Max(0.2f, _tileLength - 0.12f), 0.40f);
        }

        private SpriteRenderer CreateChildSr(string name, Sprite sprite, int layer, int sortingOrder)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.layer = layer;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
            return sr;
        }

        public void ResetImmediate()
        {
            float cycle = _offDuration + _warnDuration + _activeDuration;
            float phase = _phaseB ? cycle * 0.5f : 0f;
            phase = Mathf.Repeat(phase, cycle);
            _animTimer = 0f;

            if (phase < _offDuration)
            {
                EnterState(GateState.Off, _offDuration - phase, playSound: false);
            }
            else if (phase < _offDuration + _warnDuration)
            {
                EnterState(GateState.Warning, (_offDuration + _warnDuration) - phase, playSound: false);
            }
            else
            {
                EnterState(GateState.Active, cycle - phase, playSound: false);
            }
        }

        private void EnterState(GateState next, float duration, bool playSound)
        {
            _state = next;
            _stateTimer = duration;
            _isActive = (next == GateState.Active);

            if (_col != null)
                _col.enabled = _isActive;

            ApplyVisuals();

            if (playSound && next == GateState.Active)
            {
                Camera cam = Camera.main;
                if (cam != null)
                {
                    Vector2 diff = (Vector2)transform.position - (Vector2)cam.transform.position;
                    if (diff.sqrMagnitude <= _audibleRange * _audibleRange)
                    {
                        RetroAudioManager.Instance?.PlayLightningZap();
                    }
                }
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _stateTimer -= dt;
            _animTimer += dt;

            if (_stateTimer <= 0f)
            {
                if (_state == GateState.Off)
                    EnterState(GateState.Warning, _warnDuration, playSound: false);
                else if (_state == GateState.Warning)
                    EnterState(GateState.Active, _activeDuration, playSound: true);
                else
                    EnterState(GateState.Off, _offDuration, playSound: false);
                return;
            }

            ApplyVisuals();
        }

        private void ApplyVisuals()
        {
            if (_beamRenderers == null) return;

            if (_state == GateState.Off)
            {
                if (_emitterA != null) _emitterA.color = RetroPalette.PhosphorDark;
                if (_emitterB != null) _emitterB.color = RetroPalette.PhosphorDark;
                for (int i = 0; i < _beamRenderers.Length; i++)
                {
                    if (_beamRenderers[i] != null)
                    {
                        _beamRenderers[i].enabled = false;
                        _beamRenderers[i].transform.localPosition = _beamBaseLocalPositions[i];
                    }
                }
            }
            else if (_state == GateState.Warning)
            {
                bool bright = (Mathf.FloorToInt(_animTimer * 14f) % 2) == 0;
                Color beamCol = bright ? RetroPalette.AmberBright : RetroPalette.AmberAccent;
                if (_emitterA != null) _emitterA.color = RetroPalette.AmberBright;
                if (_emitterB != null) _emitterB.color = RetroPalette.AmberBright;

                for (int i = 0; i < _beamRenderers.Length; i++)
                {
                    SpriteRenderer sr = _beamRenderers[i];
                    if (sr == null) continue;
                    sr.enabled = true;
                    sr.sprite = _warnSprite != null ? _warnSprite : _beam0;
                    sr.color = RetroPalette.WithAlpha(beamCol, bright ? 0.92f : 0.42f);
                    sr.transform.localPosition = _beamBaseLocalPositions[i];
                }
            }
            else // Active (strictly AmberBright & CrimsonHazard — NO cyan!)
            {
                int frame = Mathf.FloorToInt(_animTimer * 18f);
                bool alt = (frame % 2) == 1;
                Color beamCol = alt ? RetroPalette.CrimsonHazard : RetroPalette.AmberBright;
                Color emitterCol = alt ? RetroPalette.AmberBright : RetroPalette.CrimsonHazard;

                if (_emitterA != null) _emitterA.color = emitterCol;
                if (_emitterB != null) _emitterB.color = emitterCol;

                for (int i = 0; i < _beamRenderers.Length; i++)
                {
                    SpriteRenderer sr = _beamRenderers[i];
                    if (sr == null) continue;
                    sr.enabled = true;
                    sr.sprite = ((frame + i) % 2 == 0) ? _beam0 : _beam1;
                    sr.color = beamCol;

                    float jitter = Random.Range(-0.045f, 0.045f);
                    Vector3 offset = _vertical ? new Vector3(jitter, 0f, 0f) : new Vector3(0f, jitter, 0f);
                    sr.transform.localPosition = _beamBaseLocalPositions[i] + offset;
                }
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryKillPlayer(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryKillPlayer(other);
        }

        private void TryKillPlayer(Collider2D other)
        {
            if (!_isActive) return;
            if (other.GetComponent<RetroPlayerController>() != null)
            {
                GameManager.Instance?.OnPlayerDeath();
            }
        }
    }
}
