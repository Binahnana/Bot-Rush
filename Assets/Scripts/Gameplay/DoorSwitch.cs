using UnityEngine;

namespace Phosphor94
{
    public class DoorSwitch : MonoBehaviour
    {
        public int Channel => _channel;
        public bool IsActivated { get; private set; }

        private int _channel;
        private Sprite _offSprite;
        private Sprite _onSprite;
        private SpriteRenderer _sr;
        private Vector3 _originLocalPos;
        private float _bobSeed;

        public void Configure(int channel, Sprite offSprite, Sprite onSprite)
        {
            _channel = channel;
            _offSprite = offSprite;
            _onSprite = onSprite;
            _originLocalPos = transform.localPosition;
            _bobSeed = Random.Range(0f, 6.28f);

            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_sr != null)
            {
                _sr.sprite = _offSprite;
                _sr.color = GetChannelBaseColor();
            }

            IsActivated = false;
        }

        private Color GetChannelBaseColor()
        {
            return _channel == 0 ? RetroPalette.AmberAccent : RetroPalette.CrimsonHazard;
        }

        private void Update()
        {
            if (IsActivated || Time.deltaTime <= 0f) return;

            float bob = Mathf.Sin(Time.time * 3.4f + _bobSeed) * 0.10f;
            transform.localPosition = _originLocalPos + new Vector3(0f, bob, 0f);

            if (_sr != null)
            {
                float pulse = (Mathf.Sin(Time.time * 5.2f + _bobSeed) + 1f) * 0.5f;
                _sr.color = Color.Lerp(GetChannelBaseColor(), RetroPalette.AmberBright, pulse);
            }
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

            IsActivated = true;
            transform.localPosition = _originLocalPos;

            if (_sr != null)
            {
                _sr.sprite = _onSprite != null ? _onSprite : _offSprite;
                _sr.color = RetroPalette.PhosphorBright;
            }

            GameManager.Instance?.OnDoorUnlocked(_channel, transform.position);
            RetroAudioManager.Instance?.PlayDoorUnlock();
            RetroVfxManager.Instance?.PlayDoorOpenBurst(transform.position);
        }
    }
}
