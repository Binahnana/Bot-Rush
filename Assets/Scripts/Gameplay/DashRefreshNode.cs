using UnityEngine;

namespace Phosphor94
{
    public class DashRefreshNode : MonoBehaviour
    {
        [SerializeField] private float _respawnDelay = 2.2f;

        private SpriteRenderer _sr;
        private Collider2D _col;
        private Vector3 _originPos;
        private float _bobSeed;
        private float _respawnTimer;
        private bool _collected;

        public bool IsAvailable => !_collected && gameObject.activeInHierarchy;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _col = GetComponent<Collider2D>();
            _originPos = transform.localPosition;
            _bobSeed = Random.Range(0f, 6.28f);
        }

        public void ResetImmediate()
        {
            _collected = false;
            _respawnTimer = 0f;
            transform.localPosition = _originPos;
            transform.localScale = Vector3.one;
            if (_sr != null) _sr.enabled = true;
            if (_col != null) _col.enabled = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryCollect(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryCollect(other);
        }

        private void TryCollect(Collider2D other)
        {
            if (_collected) return;
            var player = other.GetComponent<RetroPlayerController>();
            if (player == null || !player.IsControlEnabled || player.CanDash) return;

            _collected = true;
            _respawnTimer = _respawnDelay;
            if (_sr != null) _sr.enabled = false;
            if (_col != null) _col.enabled = false;

            player.RestoreDash();
            GameManager.Instance?.NotifyDashResetEncountered();
            GameManager.Instance?.TriggerHitstop(0.04f);
            RetroAudioManager.Instance?.PlayDashRefresh();
            RetroVfxManager.Instance?.PlayDashRefreshBurst(transform.position);
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f) return;
            if (_collected)
            {
                _respawnTimer -= Time.deltaTime;
                if (_respawnTimer <= 0f)
                {
                    ResetImmediate();
                }
                return;
            }

            float bob = Mathf.Sin(Time.time * 3.8f + _bobSeed) * 0.14f;
            transform.localPosition = _originPos + new Vector3(0f, bob, 0f);
            float pulse = 1f + Mathf.Sin(Time.time * 6.0f + _bobSeed) * 0.08f;
            transform.localScale = new Vector3(pulse, pulse, 1f);
        }
    }
}
