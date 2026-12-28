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
            if (_triggered || _broken) return;
            if (collision.collider.GetComponent<RetroPlayerController>() == null) return;

            // Trigger when player stands on top surface
            if (collision.transform.position.y > transform.position.y + 0.2f)
            {
                _triggered = true;
                _timer = _shakeDelay;
                _tickTimer = 0f;
                if (_sr != null && _warnSprite != null) _sr.sprite = _warnSprite;
            }
        }

        private void Update()
        {
            if (_triggered)
            {
                _timer -= Time.deltaTime;
                _tickTimer -= Time.deltaTime;
                if (_tickTimer <= 0f)
                {
                    _tickTimer = 0.11f;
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
