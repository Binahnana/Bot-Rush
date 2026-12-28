using UnityEngine;

namespace Phosphor94
{
    public class TurretProjectile : MonoBehaviour
    {
        private Vector2 _direction = Vector2.left;
        private float _speed = 8.2f;
        private float _lifeRemaining;
        private bool _active;
        private Collider2D _ownerCollider;

        private SpriteRenderer _sr;
        private BoxCollider2D _col;
        private ContactFilter2D _groundFilter;
        private readonly Collider2D[] _hitBuffer = new Collider2D[4];
        private float _pulseTimer;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _col = GetComponent<BoxCollider2D>();
            if (_col == null)
                _col = gameObject.AddComponent<BoxCollider2D>();
            _col.isTrigger = true;
            _col.size = new Vector2(0.42f, 0.42f);

            _groundFilter = new ContactFilter2D
            {
                useTriggers = false,
                useLayerMask = true
            };
        }

        public void Initialize(Sprite sprite, int hazardLayer)
        {
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_sr == null) _sr = gameObject.AddComponent<SpriteRenderer>();
            _sr.sprite = sprite;
            _sr.sortingOrder = 8;

            gameObject.layer = hazardLayer;
            Deactivate();
        }

        public void Launch(Vector3 origin, Vector2 direction, float speed, float maxLife, LayerMask groundMask, Collider2D ownerCollider = null)
        {
            transform.position = origin;
            _direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            _speed = speed;
            _lifeRemaining = maxLife;
            _ownerCollider = ownerCollider;
            _pulseTimer = 0f;
            _active = true;

            _groundFilter.layerMask = groundMask;
            _groundFilter.useTriggers = false;
            _groundFilter.useLayerMask = true;

            float angle = Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
            transform.localScale = Vector3.one;

            if (_sr != null) _sr.color = RetroPalette.AmberBright;
            gameObject.SetActive(true);
        }

        public void Deactivate()
        {
            _active = false;
            _lifeRemaining = 0f;
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!_active) return;

            float dt = Time.deltaTime;
            _lifeRemaining -= dt;
            if (_lifeRemaining <= 0f)
            {
                Deactivate();
                return;
            }

            Vector3 nextPos = transform.position + (Vector3)(_direction * (_speed * dt));
            transform.position = nextPos;

            // Check solid ground / closed SecurityDoor collision (triggers & own turret ignored, zero GC)
            int hitCount = Physics2D.OverlapBox(
                new Vector2(nextPos.x, nextPos.y),
                new Vector2(0.32f, 0.32f),
                0f,
                _groundFilter,
                _hitBuffer);

            bool hitSolid = false;
            for (int i = 0; i < hitCount; i++)
            {
                if (_hitBuffer[i] != null && _hitBuffer[i] != _ownerCollider)
                {
                    hitSolid = true;
                    break;
                }
            }

            if (hitSolid)
            {
                RetroVfxManager.Instance?.PlayProjectileHit(nextPos);
                Deactivate();
                return;
            }

            _pulseTimer += dt;
            float s = 1f + Mathf.Sin(_pulseTimer * 28f) * 0.10f;
            transform.localScale = new Vector3(s, s, 1f);
            if (_sr != null)
            {
                bool bright = (Mathf.FloorToInt(_pulseTimer * 20f) % 2) == 0;
                _sr.color = bright ? RetroPalette.AmberBright : RetroPalette.CrimsonHazard;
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
            if (!_active) return;
            if (other.GetComponent<RetroPlayerController>() != null)
            {
                GameManager.Instance?.OnPlayerDeath();
                Deactivate();
            }
        }
    }
}
