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
        private Rigidbody2D _rb;
        private ContactFilter2D _groundFilter;
        private readonly RaycastHit2D[] _castBuffer = new RaycastHit2D[8];
        private float _pulseTimer;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _col = GetComponent<BoxCollider2D>();
            if (_col == null)
                _col = gameObject.AddComponent<BoxCollider2D>();
            _col.isTrigger = true;
            _col.size = new Vector2(0.42f, 0.42f);

            _rb = GetComponent<Rigidbody2D>();
            if (_rb == null)
                _rb = gameObject.AddComponent<Rigidbody2D>();
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _rb.useFullKinematicContacts = true;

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
            if (_rb == null) _rb = GetComponent<Rigidbody2D>();
            transform.position = origin;
            if (_rb != null)
            {
                _rb.position = new Vector2(origin.x, origin.y);
                _rb.linearVelocity = Vector2.zero;
            }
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

        private void FixedUpdate()
        {
            if (!_active) return;

            float dt = Time.fixedDeltaTime;
            _lifeRemaining -= dt;
            if (_lifeRemaining <= 0f)
            {
                Deactivate();
                return;
            }

            Vector2 prevPos = _rb != null ? _rb.position : (Vector2)transform.position;
            float stepDist = _speed * dt;

            // Sweep-cast solid ground / closed SecurityDoor (triggers, own turret, and one-way platforms ignored, zero GC)
            int hitCount = Physics2D.BoxCast(
                prevPos,
                new Vector2(0.32f, 0.32f),
                0f,
                _direction,
                _groundFilter,
                _castBuffer,
                stepDist + 0.02f);

            bool hitSolid = false;
            float closestDist = float.MaxValue;
            Vector2 hitPoint = Vector2.zero;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit2D hit = _castBuffer[i];
                if (hit.collider == null || hit.collider == _ownerCollider || hit.collider.usedByEffector)
                    continue;
                if (hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    hitPoint = hit.point;
                    hitSolid = true;
                }
            }

            if (hitSolid)
            {
                RetroVfxManager.Instance?.PlayProjectileHit(hitPoint);
                Deactivate();
                return;
            }

            Vector2 nextPos = prevPos + _direction * stepDist;
            if (_rb != null)
                _rb.MovePosition(nextPos);
            else
                transform.position = new Vector3(nextPos.x, nextPos.y, transform.position.z);
        }

        private void Update()
        {
            if (!_active || Time.deltaTime <= 0f) return;

            _pulseTimer += Time.deltaTime;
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
