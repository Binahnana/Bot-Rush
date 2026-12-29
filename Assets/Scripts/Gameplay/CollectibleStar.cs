using UnityEngine;

namespace Phosphor94
{
    public class CollectibleStar : MonoBehaviour
    {
        public int StarIndex => _starIndex;
        public bool IsCollected { get; private set; }

        private int _starIndex;
        private SpriteRenderer _sr;
        private Collider2D _col;
        private Vector3 _originLocalPos;
        private float _bobSeed;

        public void Configure(int starIndex, Sprite starSprite)
        {
            _starIndex = starIndex;
            _originLocalPos = transform.localPosition;
            _bobSeed = starIndex * 1.37f;

            _sr = GetComponent<SpriteRenderer>();
            _col = GetComponent<Collider2D>();
            if (_sr != null)
            {
                _sr.sprite = starSprite;
                _sr.color = RetroPalette.AmberBright;
            }

            SetCollectedImmediate(false);
        }

        public void SetCollectedImmediate(bool collected)
        {
            IsCollected = collected;
            if (_sr != null) _sr.enabled = !collected;
            if (_col != null) _col.enabled = !collected;
            if (!collected)
            {
                transform.localPosition = _originLocalPos;
                transform.localScale = Vector3.one;
            }
        }

        private void Update()
        {
            if (IsCollected || Time.deltaTime <= 0f) return;

            float t = Time.time + _bobSeed;
            float bob = Mathf.Sin(t * 3.6f) * 0.14f;
            transform.localPosition = _originLocalPos + new Vector3(0f, bob, 0f);

            float pulse = 1f + Mathf.Sin(t * 5.8f) * 0.09f;
            transform.localScale = new Vector3(pulse, pulse, 1f);

            if (_sr != null)
            {
                bool sparkle = Mathf.Sin(t * 9.5f) > 0.85f;
                _sr.color = sparkle ? RetroPalette.PhosphorBright : RetroPalette.AmberBright;
            }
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
            if (IsCollected) return;
            var player = other.GetComponent<RetroPlayerController>();
            if (player == null || !player.IsControlEnabled) return;

            if (GameManager.Instance != null && !GameManager.Instance.OnStarCollected(_starIndex, transform.position))
                return;

            SetCollectedImmediate(true);
            RetroAudioManager.Instance?.PlayStarCollect();
            RetroVfxManager.Instance?.PlayStarCollectBurst(transform.position);
            GameManager.Instance?.TriggerHitstop(0.03f);
        }
    }
}
