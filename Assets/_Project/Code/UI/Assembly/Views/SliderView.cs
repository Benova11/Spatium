using System;
using Spatium.UI.Elements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// A horizontal drag slider over a <see cref="GaugeElement"/> (the HUD's throttle, laid flat): press or drag sets the value,
    /// in 1 % steps (10 % with <c>Shift</c>, UX §10), raising <see cref="Dragged"/> as it moves and <see cref="Released"/> once at
    /// the end — or <see cref="Cancelled"/> instead when the pointer capture is lost mid-drag (focus change, another capture), so a
    /// preview never outlives its drag. Passive: the presenter decides what a value means.
    /// </summary>
    public sealed class SliderView
    {
        readonly GaugeElement _gauge;
        float _value;
        float _min;
        bool _dragging;

        public SliderView(string classes)
        {
            Root = UiFactory.Box("slider " + classes);
            _gauge = new GaugeElement(GaugeOrientation.Horizontal);
            _gauge.AddToClassList("slider-gauge");
            Root.Add(_gauge);
            Root.RegisterCallback<PointerDownEvent>(e =>
            {
                Root.CapturePointer(e.pointerId);
                _dragging = true;
                Move(e.localPosition, e.shiftKey);
            });
            Root.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (Root.HasPointerCapture(e.pointerId))
                {
                    Move(e.localPosition, e.shiftKey);
                }
            });
            Root.RegisterCallback<PointerUpEvent>(e =>
            {
                if (_dragging && Root.HasPointerCapture(e.pointerId))
                {
                    // The drag ends here, before the release's capture-out, so that is not read as a lost capture.
                    _dragging = false;
                    Released?.Invoke(_value);
                    Root.ReleasePointer(e.pointerId);
                }
            });
            Root.RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                if (_dragging)
                {
                    _dragging = false;
                    Cancelled?.Invoke();
                }
            });
        }

        /// <summary>The value while dragging, 0..1.</summary>
        public event Action<float> Dragged;

        /// <summary>The value at the release, 0..1.</summary>
        public event Action<float> Released;

        /// <summary>The drag ended without a release (the pointer capture was lost): whatever it previewed is abandoned.</summary>
        public event Action Cancelled;

        public VisualElement Root { get; }

        /// <summary>Shows <paramref name="value"/> (0..1) without raising anything.</summary>
        public void SetValue(float value)
        {
            _value = Mathf.Clamp(value, _min, 1f);
            _gauge.SetValues(_value, float.NaN);
        }

        /// <summary>The lowest value the slider goes to (an engine's minimum throttle).</summary>
        public void SetMinimum(float min) => _min = Mathf.Clamp01(min);

        void Move(Vector2 local, bool coarse)
        {
            float raw = local.x / Mathf.Max(1f, Root.contentRect.width);
            float step = coarse ? 0.1f : 0.01f;
            float value = Mathf.Clamp(Mathf.Round(raw / step) * step, _min, 1f);
            if (Mathf.Abs(value - _value) < 1e-4f)
            {
                return;
            }

            _value = value;
            _gauge.SetValues(value, float.NaN);
            Dragged?.Invoke(value);
        }
    }
}
