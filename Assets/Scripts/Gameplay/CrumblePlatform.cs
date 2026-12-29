using UnityEngine;

namespace Phosphor94
{
    public class CrumblePlatform : MonoBehaviour
    {
        [SerializeField] private Sprite _normalSprite;
        [SerializeField] private Sprite _warnSprite;
        [SerializeField] private float _shakeDelay = 0.45f;
        [SerializeField] private float _respawnDelay = 2.4f;

        private SpriteRenderer _sr;
        private BoxCollider2D _col;
        private Vector3 _originPos;
        private bool _triggered;
        private bool _broken;
        private bool _silentCrumble;
        private float _timer;
        private float _tickTimer;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _col = GetComponent<BoxCollider2D>();
            _originPos = transform.localPosition;
        }

        public void Configure(Sprite normal, Sprite warn)
        {
            _normalSprite = normal;
            _warnSprite = warn;
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_sr != null) _sr.sprite = _normalSprite;
        }

        public void ResetImmediate()
        {
            _triggered = false;
            _broken = false;
            _silentCrumble = false;
            _timer = 0f;
            _tickTimer = 0f;
            transform.localPosition = _originPos;
            if (_col != null) _col.enabled = true;
            if (_sr != null)
            {
                _sr.enabled = true;
                _sr.sprite = _normalSprite;
                _sr.color = Color.white;
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            TryTriggerFromCollision(collision);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            TryTriggerFromCollision(collision);
        }

        private void TryTriggerFromCollision(Collision2D collision)
        {
            if (_triggered || _broken || _col == null) return;
            if (collision.collider == null) return;
            var player = collision.collider.GetComponent<RetroPlayerController>();
            if (player == null || !player.IsControlEnabled) return;
            Bounds pb = collision.collider.bounds;
            float padX = 0f;
            float padY = 0f;
            if (collision.collider is BoxCollider2D box && box.edgeRadius > 0f)
            {
                Vector3 scale = box.transform.lossyScale;
                padX = Mathf.Max(0f, (box.size.x * 0.5f + box.edgeRadius) * Mathf.Abs(scale.x) - pb.extents.x);
                padY = Mathf.Max(0f, (box.size.y * 0.5f + box.edgeRadius) * Mathf.Abs(scale.y) - pb.extents.y);
            }
            float playerMinX = pb.min.x - padX;
            float playerMaxX = pb.max.x + padX;
            float playerMinY = pb.min.y - padY;
            Bounds tb = _col.bounds;
            if (playerMaxX <= tb.min.x || playerMinX >= tb.max.x) return;
            if (playerMinY < tb.max.y - 0.14f) return;

            for (int i = 0; i < collision.contactCount; i++)
            {
                ContactPoint2D cp = collision.GetContact(i);
                if (cp.point.y >= tb.max.y - 0.06f && Mathf.Abs(cp.normal.y) > 0.5f)
                {
                    TriggerCrumble();
                    break;
                }
            }
        }

        public void TriggerCrumble(float customDelay = -1f, bool silent = false)
        {
            if (_triggered || _broken) return;
            _triggered = true;
            _silentCrumble = silent;
            _timer = customDelay >= 0f ? customDelay : _shakeDelay;
            _tickTimer = 0f;
            if (_sr != null && _warnSprite != null) _sr.sprite = _warnSprite;
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f) return;
            if (_triggered)
            {
                _timer -= Time.deltaTime;
                _tickTimer -= Time.deltaTime;
                if (_tickTimer <= 0f)
                {
                    _tickTimer = 0.11f;
                    if (!_silentCrumble)
                        RetroAudioManager.Instance?.PlayCrumbleTick();
                }

                float j = 0.08f;
                transform.localPosition = _originPos + new Vector3(Random.Range(-j, j), Random.Range(-j * 0.5f, j * 0.5f), 0f);
                if (_sr != null)
                {
                    _sr.color = (Mathf.FloorToInt(Time.time * 22f) % 2 == 0)
                        ? RetroPalette.AmberAccent
                        : RetroPalette.CrimsonHazard;
                }

                if (_timer <= 0f)
                {
                    _triggered = false;
                    _broken = true;
                    _timer = _respawnDelay;
                    transform.localPosition = _originPos;
                    if (_col != null) _col.enabled = false;
                    if (_sr != null) _sr.enabled = false;
                    if (!_silentCrumble)
                        RetroAudioManager.Instance?.PlayCrumbleBreak();
                    RetroVfxManager.Instance?.PlayCrumbleBreak(transform.position);
                }
            }
            else if (_broken)
            {
                _timer -= Time.deltaTime;
                if (_timer <= 0f)
                {
                    ResetImmediate();
                }
            }
        }
    }
}
