using UnityEngine;

namespace Phosphor94
{
    public class PulseTurret : MonoBehaviour
    {
        private enum TurretState
        {
            Cooldown,
            Charging
        }

        [SerializeField] private float _cooldownDuration = 1.45f;
        [SerializeField] private float _chargeDuration = 0.55f;
        [SerializeField] private float _projectileSpeed = 8.2f;
        [SerializeField] private float _projectileMaxLife = 4.5f;
        [SerializeField] private float _audibleRange = 16f;

        private const int PoolSize = 4;

        private Vector2 _fireDir = Vector2.left;
        private Sprite _idleSprite;
        private Sprite _warnSprite;
        private Sprite _projectileSprite;
        private int _hazardLayer;
        private LayerMask _groundMask;
        private float _phaseOffset;

        private SpriteRenderer _visualSr;
        private Transform _visualTransform;
        private Collider2D _ownCollider;
        private TurretProjectile[] _pool;
        private int _poolCursor;
        private readonly RaycastHit2D[] _muzzleHits = new RaycastHit2D[4];

        private TurretState _state = TurretState.Cooldown;
        private float _stateTimer;

        public void Configure(
            Vector2 fireDir,
            Sprite idleSprite,
            Sprite warnSprite,
            Sprite projectileSprite,
            int hazardLayer,
            LayerMask groundMask,
            float phaseOffset = 0f)
        {
            _fireDir = fireDir.sqrMagnitude > 0.0001f ? fireDir.normalized : Vector2.left;
            _idleSprite = idleSprite;
            _warnSprite = warnSprite;
            _projectileSprite = projectileSprite;
            _hazardLayer = hazardLayer;
            _groundMask = groundMask;
            _phaseOffset = phaseOffset;

            EnsureVisual();
            _ownCollider = GetComponent<Collider2D>();
            EnsurePool();

            float angle = Mathf.Atan2(_fireDir.y, _fireDir.x) * Mathf.Rad2Deg;
            _visualTransform.localRotation = Quaternion.Euler(0f, 0f, angle);

            ResetImmediate();
        }

        private void EnsureVisual()
        {
            if (_visualSr != null && _visualTransform != null) return;

            Transform existing = transform.Find("Visual");
            if (existing != null)
            {
                _visualTransform = existing;
                _visualSr = existing.GetComponent<SpriteRenderer>();
            }
            else
            {
                GameObject vis = new GameObject("Visual");
                vis.transform.SetParent(transform, false);
                vis.layer = gameObject.layer;
                _visualTransform = vis.transform;
                _visualSr = vis.AddComponent<SpriteRenderer>();
                _visualSr.sortingOrder = 4;
            }
        }

        private void EnsurePool()
        {
            if (_pool != null && _pool.Length == PoolSize) return;

            Transform poolParent = transform.parent != null ? transform.parent : transform;
            _pool = new TurretProjectile[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                GameObject go = new GameObject($"TurretBullet_{name}_{i}");
                go.transform.SetParent(poolParent, false);
                TurretProjectile proj = go.AddComponent<TurretProjectile>();
                proj.Initialize(_projectileSprite, _hazardLayer);
                _pool[i] = proj;
            }
            _poolCursor = 0;
        }

        public void ResetImmediate()
        {
            if (_pool != null)
            {
                for (int i = 0; i < _pool.Length; i++)
                {
                    if (_pool[i] != null)
                        _pool[i].Deactivate();
                }
            }

            float cycle = _cooldownDuration + _chargeDuration;
            float phase = cycle > 0.01f ? Mathf.Repeat(_phaseOffset, cycle) : 0f;

            if (phase < _cooldownDuration)
            {
                _state = TurretState.Cooldown;
                _stateTimer = _cooldownDuration - phase;
                SetIdleVisual();
            }
            else
            {
                _state = TurretState.Charging;
                _stateTimer = cycle - phase;
                SetChargeVisual(0f);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _stateTimer -= dt;

            if (_state == TurretState.Cooldown)
            {
                if (_stateTimer <= 0f)
                {
                    _state = TurretState.Charging;
                    _stateTimer = _chargeDuration;
                }
            }
            else // Charging
            {
                float progress = 1f - Mathf.Clamp01(_stateTimer / Mathf.Max(0.01f, _chargeDuration));
                SetChargeVisual(progress);

                if (_stateTimer <= 0f)
                {
                    FireProjectile();
                    _state = TurretState.Cooldown;
                    _stateTimer = _cooldownDuration;
                    SetIdleVisual();
                }
            }
        }

        private void SetIdleVisual()
        {
            if (_visualSr != null)
            {
                _visualSr.sprite = _idleSprite;
                _visualSr.color = Color.white;
            }
            if (_visualTransform != null)
            {
                _visualTransform.localScale = Vector3.one;
            }
        }

        private void SetChargeVisual(float progress)
        {
            if (_visualSr != null)
            {
                _visualSr.sprite = _warnSprite != null ? _warnSprite : _idleSprite;
                bool flashBright = (Mathf.FloorToInt(Time.time * 18f) % 2) == 0;
                _visualSr.color = flashBright ? RetroPalette.AmberBright : RetroPalette.CrimsonHazard;
            }
            if (_visualTransform != null)
            {
                float swell = 1f + progress * 0.14f;
                _visualTransform.localScale = new Vector3(1f - progress * 0.06f, swell, 1f);
            }
        }

        private void FireProjectile()
        {
            if (_pool == null || _pool.Length == 0) return;

            const float muzzleOffset = 0.72f;
            ContactFilter2D filter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = _groundMask,
                useTriggers = false
            };

            int hitCount = Physics2D.BoxCast(
                transform.position,
                new Vector2(0.32f, 0.32f),
                0f,
                _fireDir,
                filter,
                _muzzleHits,
                muzzleOffset);

            bool blocked = false;
            float closestDist = float.MaxValue;
            Vector2 hitPoint = Vector2.zero;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit2D hit = _muzzleHits[i];
                if (hit.collider == null || hit.collider == _ownCollider || hit.collider.usedByEffector)
                    continue;
                if (hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    hitPoint = hit.point;
                    blocked = true;
                }
            }

            if (blocked)
            {
                RetroVfxManager.Instance?.PlayProjectileHit(hitPoint);
                return;
            }

            TurretProjectile proj = _pool[_poolCursor];
            _poolCursor = (_poolCursor + 1) % _pool.Length;
            if (proj == null) return;

            Vector3 muzzlePos = transform.position + (Vector3)(_fireDir * muzzleOffset);
            proj.Launch(muzzlePos, _fireDir, _projectileSpeed, _projectileMaxLife, _groundMask, _ownCollider);
            RetroVfxManager.Instance?.PlayTurretMuzzle(muzzlePos, _fireDir);

            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector2 diff = (Vector2)transform.position - (Vector2)cam.transform.position;
                if (diff.sqrMagnitude <= _audibleRange * _audibleRange)
                {
                    RetroAudioManager.Instance?.PlayTurretShoot();
                }
            }
        }
    }
}
