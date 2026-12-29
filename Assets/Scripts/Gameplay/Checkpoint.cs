using UnityEngine;

namespace Phosphor94
{
    public class Checkpoint : MonoBehaviour
    {
        [SerializeField] private Sprite _offSprite;
        [SerializeField] private Sprite _onSprite;

        public bool IsActivated { get; private set; }
        public Vector3 SpawnPosition => transform.position - Vector3.up * 0.15f;

        private SpriteRenderer _sr;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
        }

        public void Configure(Sprite offSprite, Sprite onSprite)
        {
            _offSprite = offSprite;
            _onSprite = onSprite;
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_sr != null) _sr.sprite = IsActivated ? _onSprite : _offSprite;
        }

        public void SetActivated(bool active)
        {
            IsActivated = active;
            if (_sr != null) _sr.sprite = active ? _onSprite : _offSprite;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryActivate(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryActivate(other);
        }

        private void TryActivate(Collider2D other)
        {
            if (IsActivated) return;
            var player = other.GetComponent<RetroPlayerController>();
            if (player == null || !player.IsControlEnabled) return;

            SetActivated(true);
            GameManager.Instance?.SetCheckpoint(SpawnPosition);
            RetroAudioManager.Instance?.PlayCheckpoint();
            RetroVfxManager.Instance?.PlayCheckpointBurst(transform.position);
        }
    }
}
