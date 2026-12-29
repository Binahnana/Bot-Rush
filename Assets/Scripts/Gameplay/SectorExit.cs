using UnityEngine;

namespace Phosphor94
{
    public class SectorExit : MonoBehaviour
    {
        private bool _triggered;
        private bool _isPowerBreaker;
        private Sprite _breakerOffSprite;
        private Sprite _breakerOnSprite;
        private SpriteRenderer _sr;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
        }

        public void ConfigureAsPowerBreaker(Sprite offSprite, Sprite onSprite)
        {
            _isPowerBreaker = true;
            _breakerOffSprite = offSprite;
            _breakerOnSprite = onSprite;
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_sr != null && _breakerOffSprite != null)
            {
                _sr.sprite = _breakerOffSprite;
                _sr.color = Color.white;
            }
        }

        public void ResetGate()
        {
            _triggered = false;
            if (_isPowerBreaker && _sr != null && _breakerOffSprite != null)
            {
                _sr.sprite = _breakerOffSprite;
                _sr.color = Color.white;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_triggered) return;
            if (other.GetComponent<RetroPlayerController>() == null) return;

            bool accepted = GameManager.Instance != null && GameManager.Instance.OnSectorCleared(transform.position);
            if (!accepted) return;

            _triggered = true;
            if (_isPowerBreaker && _sr != null)
            {
                if (_breakerOnSprite != null) _sr.sprite = _breakerOnSprite;
                _sr.color = Color.white;
            }
            RetroVfxManager.Instance?.PlaySectorClearBurst(transform.position);
        }

        private void Update()
        {
            if (_sr == null) return;

            if (_isPowerBreaker)
            {
                if (!_triggered)
                {
                    float pulse = 0.5f + Mathf.Sin(Time.time * 10.0f) * 0.5f;
                    _sr.color = Color.Lerp(Color.white, RetroPalette.AmberBright, pulse * 0.35f);
                }
                else
                {
                    _sr.color = Color.white;
                }
                return;
            }

            float p = 0.88f + Mathf.Sin(Time.time * 5.2f) * 0.12f;
            _sr.color = Color.Lerp(RetroPalette.PhosphorMain, RetroPalette.PhosphorBright, p - 0.76f);
        }
    }
}
