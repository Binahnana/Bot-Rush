using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Phosphor94
{
    /// <summary>
    /// Slider subclass that translates pointer drag/click coordinates through CrtGraphicRaycaster
    /// so dragging volume sliders inside the curved CRT screen feels pixel-accurate.
    /// </summary>
    public class CrtSlider : Slider
    {
        private CrtGraphicRaycaster _crtRaycaster;

        protected override void Awake()
        {
            base.Awake();
            _crtRaycaster = GetComponentInParent<CrtGraphicRaycaster>();
        }

        public override void OnPointerDown(PointerEventData eventData)
        {
            if (_crtRaycaster == null)
                _crtRaycaster = GetComponentInParent<CrtGraphicRaycaster>();

            if (_crtRaycaster != null)
            {
                if (!_crtRaycaster.TryMapScreenPointToCrt(eventData.position, out Vector2 crtPos))
                    return;

                Vector2 origPos = eventData.position;
                eventData.position = crtPos;
                try
                {
                    base.OnPointerDown(eventData);
                }
                finally
                {
                    eventData.position = origPos;
                }
                return;
            }

            base.OnPointerDown(eventData);
        }

        public override void OnDrag(PointerEventData eventData)
        {
            if (_crtRaycaster == null)
                _crtRaycaster = GetComponentInParent<CrtGraphicRaycaster>();

            if (_crtRaycaster != null)
            {
                if (!_crtRaycaster.TryMapScreenPointToCrtClamped(eventData.position, out Vector2 crtPos))
                    return;

                Vector2 origPos = eventData.position;
                eventData.position = crtPos;
                try
                {
                    base.OnDrag(eventData);
                }
                finally
                {
                    eventData.position = origPos;
                }
                return;
            }

            base.OnDrag(eventData);
        }
    }
}
