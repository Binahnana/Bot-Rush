using UnityEngine;

namespace Phosphor94
{
    public class PlayerAfterimage : MonoBehaviour
    {
        private SpriteRenderer _sr;
        private float _life;
        private float _duration;
        private Color _startColor;
        private bool _active;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            if (_sr == null)
                _sr = gameObject.AddComponent<SpriteRenderer>();
            _sr.sortingOrder = 14;
            gameObject.SetActive(false);
        }

        public void Show(Sprite sprite, Vector3 pos, bool flipX, Vector3 scale, Color color, float duration)
        {
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            transform.position = pos;
            transform.localScale = scale;
            _sr.sprite = sprite;
            _sr.flipX = flipX;
            _startColor = color;
            _sr.color = color;
            _duration = Mathf.Max(0.05f, duration);
            _life = 0f;
            _active = true;
            gameObject.SetActive(true);
        }

        public void HideImmediate()
        {
            _active = false;
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!_active || Time.deltaTime <= 0f) return;

            _life += Time.deltaTime;
            float t = Mathf.Clamp01(_life / _duration);
            _sr.color = RetroPalette.WithAlpha(_startColor, _startColor.a * (1f - t));
            if (t >= 1f)
            {
                _active = false;
                gameObject.SetActive(false);
            }
        }
    }
}
