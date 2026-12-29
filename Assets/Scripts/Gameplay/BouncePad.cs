using UnityEngine;

namespace Phosphor94
{
    public class BouncePad : MonoBehaviour
    {
        [SerializeField] private Sprite _idleSprite;
        [SerializeField] private Sprite _pressedSprite;
        [SerializeField] private float _bounceVelocity = 19.6f; // Crisp ~4.65-tile launch (clears Sector 01 4-tile ledge comfortably)

        private SpriteRenderer _sr;
        private float _animTimer;
        private Vector3 _baseScale = Vector3.one;
        private float _cooldown;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _baseScale = transform.localScale;
        }

        public void Configure(Sprite idle, Sprite pressed)
        {
            _idleSprite = idle;
            _pressedSprite = pressed;
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_sr != null) _sr.sprite = _idleSprite;
        }

        public void ResetImmediate()
        {
            _cooldown = 0f;
            _animTimer = 0f;
            transform.localScale = _baseScale;
            if (_sr != null && _idleSprite != null) _sr.sprite = _idleSprite;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryBounce(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryBounce(other);
        }

        private void TryBounce(Collider2D other)
        {
            if (_cooldown > 0f) return;
            var player = other.GetComponent<RetroPlayerController>();
            if (player == null || !player.IsControlEnabled || player.Velocity.y >= _bounceVelocity * 0.85f) return;

            _cooldown = 0.16f;
            _animTimer = 0.24f;
            player.ApplyBounce(_bounceVelocity);
            if (_sr != null && _pressedSprite != null) _sr.sprite = _pressedSprite;
            transform.localScale = new Vector3(_baseScale.x * 1.28f, _baseScale.y * 0.65f, 1f);
            RetroCameraRig.Instance?.Shake(0.14f, 0.12f);
            RetroAudioManager.Instance?.PlayBounce();
            RetroVfxManager.Instance?.PlayBounceBurst(transform.position);
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f) return;
            if (_cooldown > 0f) _cooldown -= Time.deltaTime;
            if (_animTimer > 0f)
            {
                _animTimer -= Time.deltaTime;
                transform.localScale = Vector3.Lerp(transform.localScale, _baseScale, 1f - Mathf.Exp(-18f * Time.deltaTime));
                if (_animTimer <= 0f)
                {
                    transform.localScale = _baseScale;
                    if (_sr != null && _idleSprite != null) _sr.sprite = _idleSprite;
                }
            }
        }
    }
}
