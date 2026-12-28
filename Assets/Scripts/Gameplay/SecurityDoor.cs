using System.Collections;
using UnityEngine;

namespace Phosphor94
{
    public class SecurityDoor : MonoBehaviour
    {
        public int Channel { get; private set; }
        public bool IsOpen { get; private set; }

        private bool _vertical = true;
        private int _tileLength = 3;
        private BoxCollider2D _col;
        private SpriteRenderer[] _renderers;
        private Vector3 _closedScale = Vector3.one;
        private Vector3 _closedLocalPos;
        private Coroutine _openCoroutine;

        public void Configure(int channel, bool vertical, int tileLength, Sprite doorTileSprite)
        {
            Channel = channel;
            _vertical = vertical;
            _tileLength = Mathf.Max(1, tileLength);
            _closedLocalPos = transform.localPosition;
            _closedScale = Vector3.one;

            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            float halfSpan = (_tileLength - 1) * 0.5f;
            _renderers = new SpriteRenderer[_tileLength];
            Color tint = channel == 0 ? RetroPalette.AmberAccent : RetroPalette.CrimsonHazard;

            for (int i = 0; i < _tileLength; i++)
            {
                float offset = -halfSpan + i;
                GameObject tile = new GameObject($"DoorTile_{i}");
                tile.transform.SetParent(transform, false);
                tile.layer = gameObject.layer;
                tile.transform.localPosition = _vertical
                    ? new Vector3(0f, offset, 0f)
                    : new Vector3(offset, 0f, 0f);

                SpriteRenderer sr = tile.AddComponent<SpriteRenderer>();
                sr.sprite = doorTileSprite;
                sr.sortingOrder = 3;
                sr.color = tint;
                _renderers[i] = sr;
            }

            _col = GetComponent<BoxCollider2D>();
            if (_col == null)
                _col = gameObject.AddComponent<BoxCollider2D>();
            _col.isTrigger = false;
            _col.offset = Vector2.zero;
            _col.size = _vertical
                ? new Vector2(0.96f, _tileLength)
                : new Vector2(_tileLength, 0.96f);

            ResetDoor();
        }

        public void OpenDoor()
        {
            if (IsOpen) return;
            IsOpen = true;

            if (_col != null)
                _col.enabled = false;

            RetroVfxManager.Instance?.PlayDoorOpenBurst(transform.position);

            if (_openCoroutine != null)
                StopCoroutine(_openCoroutine);
            _openCoroutine = StartCoroutine(OpenRoutine());
        }

        private IEnumerator OpenRoutine()
        {
            const float duration = 0.28f;
            Vector3 startPos = _closedLocalPos;
            float shiftDist = _tileLength * 0.5f;
            Vector3 endPos = _vertical
                ? startPos + new Vector3(0f, shiftDist, 0f)
                : startPos + new Vector3(shiftDist, 0f, 0f);

            Color baseTint = Channel == 0 ? RetroPalette.AmberAccent : RetroPalette.CrimsonHazard;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = Ease.OutCubic(t);

                transform.localPosition = Vector3.Lerp(startPos, endPos, eased);
                transform.localScale = _vertical
                    ? new Vector3(1f, Mathf.Lerp(1f, 0.02f, eased), 1f)
                    : new Vector3(Mathf.Lerp(1f, 0.02f, eased), 1f, 1f);

                if (_renderers != null)
                {
                    Color c = Color.Lerp(RetroPalette.PhosphorBright, RetroPalette.WithAlpha(baseTint, 0f), t);
                    for (int i = 0; i < _renderers.Length; i++)
                    {
                        if (_renderers[i] != null)
                            _renderers[i].color = c;
                    }
                }
                yield return null;
            }

            if (_renderers != null)
            {
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_renderers[i] != null)
                        _renderers[i].enabled = false;
                }
            }
            _openCoroutine = null;
        }

        public void ResetDoor()
        {
            if (_openCoroutine != null)
            {
                StopCoroutine(_openCoroutine);
                _openCoroutine = null;
            }

            IsOpen = false;
            transform.localPosition = _closedLocalPos;
            transform.localScale = _closedScale;

            if (_col != null)
                _col.enabled = true;

            Color tint = Channel == 0 ? RetroPalette.AmberAccent : RetroPalette.CrimsonHazard;
            if (_renderers != null)
            {
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_renderers[i] != null)
                    {
                        _renderers[i].enabled = true;
                        _renderers[i].color = tint;
                    }
                }
            }
        }
    }
}
