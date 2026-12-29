using UnityEngine;

namespace Phosphor94
{
    public class PatrolSaw : MonoBehaviour
    {
        [SerializeField] private float _speed = 3.2f;
        [SerializeField] private float _endPause = 0.15f;
        [SerializeField] private float _spinSpeed = -360f;

        private Vector3 _pointA;
        private Vector3 _pointB;
        private float _travelDuration = 1f;
        private float _elapsed;
        private Rigidbody2D _rb;

        private void EnsureRigidbody()
        {
            if (_rb == null) _rb = GetComponent<Rigidbody2D>();
            if (_rb == null) _rb = gameObject.AddComponent<Rigidbody2D>();
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rb.useFullKinematicContacts = true;
        }

        public void Configure(Vector3 pointA, Vector3 pointB, float speed = 3.2f)
        {
            _pointA = pointA;
            _pointB = pointB;
            _speed = Mathf.Max(0.25f, speed);

            float dist = Vector3.Distance(_pointA, _pointB);
            _travelDuration = dist > 0.01f ? dist / _speed : 0.5f;

            EnsureRigidbody();
            ResetImmediate();
        }

        public void ResetImmediate()
        {
            _elapsed = 0f;
            transform.position = _pointA;
            transform.localRotation = Quaternion.identity;
            if (_rb != null)
            {
                _rb.position = new Vector2(_pointA.x, _pointA.y);
                _rb.rotation = 0f;
                _rb.linearVelocity = Vector2.zero;
            }
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            _elapsed += dt;

            float halfCycle = _travelDuration + _endPause;
            float fullCycle = halfCycle * 2f;
            if (fullCycle > 0.001f)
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
                Vector3 nextPos = Vector3.Lerp(_pointA, _pointB, eased);
                if (_rb != null)
                    _rb.MovePosition(new Vector2(nextPos.x, nextPos.y));
                else
                    transform.position = nextPos;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            transform.Rotate(0f, 0f, _spinSpeed * dt);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryKillPlayer(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryKillPlayer(other);
        }

        private static void TryKillPlayer(Collider2D other)
        {
            if (other.GetComponent<RetroPlayerController>() != null)
            {
                GameManager.Instance?.OnPlayerDeath();
            }
        }
    }
}
