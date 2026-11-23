using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Elements
{
    /// <summary>
    /// Scales one element to fill its container at a UI scale (living-vehicle UX §12: HUD scale; S6 T6b) without touching the shared panel
    /// asset: the element is laid out at the container's size (less its inset) divided by the scale, then scaled about its top-left corner,
    /// so its edge-anchored contents land where they would at 100 %, only larger or smaller. Follows the container's size; at 1 the
    /// element's own style sheet applies again.
    /// </summary>
    public sealed class ScaledBox
    {
        readonly VisualElement _element;
        readonly VisualElement _container;
        readonly float _inset;
        float _scale = 1f;

        /// <param name="inset">The element's distance from each container edge at 100 % (its style sheet's), panel pixels.</param>
        public ScaledBox(VisualElement element, VisualElement container, float inset)
        {
            _element = element;
            _container = container;
            _inset = inset;
            _container.RegisterCallback<GeometryChangedEvent>(_ => Apply());
        }

        public void SetScale(float scale)
        {
            _scale = Mathf.Clamp(scale, 0.5f, 2f);
            Apply();
        }

        void Apply()
        {
            if (Mathf.Approximately(_scale, 1f))
            {
                _element.style.left = StyleKeyword.Null;
                _element.style.top = StyleKeyword.Null;
                _element.style.width = StyleKeyword.Null;
                _element.style.height = StyleKeyword.Null;
                _element.style.right = StyleKeyword.Null;
                _element.style.bottom = StyleKeyword.Null;
                _element.style.scale = StyleKeyword.Null;
                return;
            }

            float width = _container.resolvedStyle.width, height = _container.resolvedStyle.height;
            if (float.IsNaN(width) || float.IsNaN(height) || width <= 0 || height <= 0)
            {
                return;
            }

            _element.style.left = _inset;
            _element.style.top = _inset;
            _element.style.right = StyleKeyword.Auto;
            _element.style.bottom = StyleKeyword.Auto;
            _element.style.width = (width - 2 * _inset) / _scale;
            _element.style.height = (height - 2 * _inset) / _scale;
            _element.style.transformOrigin = new TransformOrigin(0, 0);
            _element.style.scale = new Scale(new Vector2(_scale, _scale));
        }
    }
}
