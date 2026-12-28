using UnityEngine;

namespace Phosphor94
{
    [DefaultExecutionOrder(-10)]
    public class MovingPlatform : MonoBehaviour
    {
        public Vector2 StepDelta { get; private set; }
        public Vector2 PlatformVelocity { get; private set; }

        private Rigidbody2D _rb;
        private BoxCollider2D _col;
        private Vector3 _pointA;
        private Vector3 _pointB;
        private float _speed = 2.6f;
        private float _endPause = 0.25f;
        private float _travelDuration = 1f;
        private float _elapsed;

        public void Configure(Vector3 pointA, Vector3 pointB, int tileLength, Sprite tileSprite, float speed = 2.6f)
        {
            _pointA = pointA;
            _pointB = pointB;
            _speed = Mathf.Max(0.25f, speed);
            int len = Mathf.Max(1, tileLength);

            float dist = Vector3.Distance(_pointA, _pointB);
            _travelDuration = dist > 0.01f ? dist / _speed : 0.5f;

            _rb = GetComponent<Rigidbody2D>();
            if (_rb == null)
                _rb = gameObject.AddComponent<Rigidbody2D>();
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rb.useFullKinematicContacts = true;

            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            float halfSpan = (len - 1) * 0.5f;
            for (int i = 0; i < len; i++)
            {
                GameObject tile = new GameObject($"PlatformTile_{i}");
                tile.transform.SetParent(transform, false);
                tile.layer = gameObject.layer;
                tile.transform.localPosition = new Vector3(-halfSpan + i, 0f, 0f);

                SpriteRenderer sr = tile.AddComponent<SpriteRenderer>();
                sr.sprite = tileSprite;
                sr.sortingOrder = 2;
            }

            _col = GetComponent<BoxCollider2D>();
            if (_col == null)
                _col = gameObject.AddComponent<BoxCollider2D>();
            _col.isTrigger = false;
            _col.size = new Vector2(len, 0.62f);
            _col.offset = new Vector2(0f, 0.19f);

            ResetImmediate();
        }

        public void ResetImmediate()
        {
            _elapsed = 0f;
            StepDelta = Vector2.zero;
            PlatformVelocity = Vector2.zero;
            transform.position = _pointA;
            if (_rb != null)
            {
                _rb.position = _pointA;
                _rb.linearVelocity = Vector2.zero;
            }
        }

        private void FixedUpdate()
        {
            if (_rb == null) return;

            float dt = Time.fixedDeltaTime;
            _elapsed += dt;

            Vector2 prevPos = _rb.position;
            Vector2 nextPos = _pointA;

            float halfCycle = _travelDuration + _endPause;
            float fullCycle = halfCycle * 2f;
            if (fullCycle > 0.001f && Vector3.SqrMagnitude(_pointB - _pointA) > 0.0001f)
            {
                float tCycle = Mathf.Repeat(_elapsed, fullCycle);
                float u;
                if (tCycle < _travelDuration)
                {
                    u = tCycle / _travelDuration;
                }
                else if (tCycle < halfCycle)
                {
                    u = 1f;
                }
                else if (tCycle < halfCycle + _travelDuration)
                {
                    u = 1f - (tCycle - halfCycle) / _travelDuration;
                }
                else
                {
                    u = 0f;
                }

                float eased = Ease.InOutQuad(u);
                nextPos = Vector2.Lerp(_pointA, _pointB, eased);
            }

            StepDelta = nextPos - prevPos;
            PlatformVelocity = dt > 0f ? StepDelta / dt : Vector2.zero;
            _rb.MovePosition(nextPos);
        }
    }
}
