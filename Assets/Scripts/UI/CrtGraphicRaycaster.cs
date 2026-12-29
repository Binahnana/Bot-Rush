using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Phosphor94
{
    /// <summary>
    /// Maps pointer coordinates from the outer MonitorBezelCanvas CRT glass quad
    /// through the CRT barrel distortion curve into InScreenCanvas (768x432) pixel space.
    /// </summary>
    public class CrtGraphicRaycaster : GraphicRaycaster
    {
        [SerializeField] private RectTransform _crtScreenRect;
        [SerializeField] private Camera _displayCamera;
        [SerializeField] private MonitorBezelController _bezelController;

        public bool TryMapScreenPointToCrt(Vector2 screenPoint, out Vector2 crtPoint)
        {
            return MapScreenPointToCrt(screenPoint, false, out crtPoint);
        }

        public bool TryMapScreenPointToCrtClamped(Vector2 screenPoint, out Vector2 crtPoint)
        {
            return MapScreenPointToCrt(screenPoint, true, out crtPoint);
        }

        private bool MapScreenPointToCrt(Vector2 screenPoint, bool clampToScreen, out Vector2 crtPoint)
        {
            crtPoint = Vector2.zero;
            if (_crtScreenRect == null)
                return false;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _crtScreenRect, screenPoint, _displayCamera, out Vector2 localPt))
                return false;

            Rect r = _crtScreenRect.rect;
            if (r.width <= 0.001f || r.height <= 0.001f)
                return false;

            Vector2 rawUv = new Vector2(
                (localPt.x - r.xMin) / r.width,
                (localPt.y - r.yMin) / r.height);

            if (clampToScreen)
            {
                rawUv.x = Mathf.Clamp01(rawUv.x);
                rawUv.y = Mathf.Clamp01(rawUv.y);
            }
            else if (rawUv.x < 0f || rawUv.x > 1f || rawUv.y < 0f || rawUv.y > 1f)
            {
                return false;
            }

            float k = _bezelController != null
                ? _bezelController.ActiveCurvature
                : (GameSettings.CrtEffectEnabled ? 0.055f : 0f);

            Vector2 uv = rawUv;
            if (k > 0.0001f)
            {
                Vector2 c = rawUv * 2f - Vector2.one;
                float r2 = Vector2.Dot(c, c);
                c *= 1f + k * r2 * 0.72f + (k * k) * r2 * r2 * 0.12f;
                uv = c * 0.5f + new Vector2(0.5f, 0.5f);
            }

            if (clampToScreen)
            {
                uv.x = Mathf.Clamp01(uv.x);
                uv.y = Mathf.Clamp01(uv.y);
            }
            else if (uv.x < 0f || uv.x > 1f || uv.y < 0f || uv.y > 1f)
            {
                return false;
            }

            Rect pr = eventCamera != null ? eventCamera.pixelRect : new Rect(0f, 0f, Screen.width, Screen.height);
            crtPoint = new Vector2(pr.x + uv.x * pr.width, pr.y + uv.y * pr.height);
            return true;
        }

        public override void Raycast(PointerEventData eventData, List<RaycastResult> resultAppendList)
        {
            if (eventData == null) return;
            if (!TryMapScreenPointToCrt(eventData.position, out Vector2 crtPos))
                return;

            Vector2 origPos = eventData.position;
            eventData.position = crtPos;
            try
            {
                base.Raycast(eventData, resultAppendList);
            }
            finally
            {
                eventData.position = origPos;
            }
        }
    }
}
