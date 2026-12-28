using UnityEngine;

namespace Phosphor94
{
    public class SectorExit : MonoBehaviour
    {
        private bool _triggered;
        private SpriteRenderer _sr;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
        }

        public void ResetGate()
        {
            _triggered = false;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_triggered) return;
            if (other.GetComponent<RetroPlayerController>() == null) return;

            _triggered = true;
            RetroVfxManager.Instance?.PlaySectorClearBurst(transform.position);
            GameManager.Instance?.OnSectorCleared();
        }

        private void Update()
        {
            if (_sr != null)
            {
                float pulse = 0.88f + Mathf.Sin(Time.time * 5.2f) * 0.12f;
                _sr.color = Color.Lerp(RetroPalette.PhosphorMain, RetroPalette.PhosphorBright, pulse - 0.76f);
            }
        }
    }
}
