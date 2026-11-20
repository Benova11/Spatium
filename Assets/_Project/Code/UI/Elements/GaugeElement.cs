using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Elements
{
    /// <summary>Which way a gauge fills.</summary>
    public enum GaugeOrientation
    {
        /// <summary>Fills left to right (propellant bars).</summary>
        Horizontal,

        /// <summary>Fills bottom to top, with a caret on the left (the throttle).</summary>
        Vertical,
    }

    /// <summary>
    /// A bar gauge drawn with the vector painter: a track, a fill (the actual value) and an optional caret (the commanded
    /// value on a vertical gauge; a fixed mark such as the load bar's design limit — a tick across the bar — on a horizontal
    /// one). Square ends (spec §6: radius 0 on bars). Colours from USS (<c>--gauge-track</c>, <c>--gauge-fill</c>,
    /// <c>--gauge-caret</c>). Repaints only when a value moves by more than a quarter percent.
    /// </summary>
    public sealed class GaugeElement : VisualElement
    {
        static readonly CustomStyleProperty<Color> TrackProperty = new CustomStyleProperty<Color>("--gauge-track");
        static readonly CustomStyleProperty<Color> FillProperty = new CustomStyleProperty<Color>("--gauge-fill");
        static readonly CustomStyleProperty<Color> CaretProperty = new CustomStyleProperty<Color>("--gauge-caret");

        readonly GaugeOrientation _orientation;
        Color _track = new Color(0.165f, 0.2f, 0.239f);
        Color _fill = new Color(0.604f, 0.647f, 0.694f);
        Color _caret = new Color(0.357f, 0.761f, 0.812f);
        float _value;
        float _caretValue = float.NaN;

        public GaugeElement(GaugeOrientation orientation)
        {
            _orientation = orientation;
            AddToClassList("gauge");
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(OnStyle);
        }

        /// <summary>Sets the fill and caret, 0..1 each; NaN hides the caret.</summary>
        public void SetValues(float value, float caret)
        {
            value = Mathf.Clamp01(float.IsNaN(value) ? 0f : value);
            caret = float.IsNaN(caret) ? float.NaN : Mathf.Clamp01(caret);
            bool caretSame = float.IsNaN(caret) ? float.IsNaN(_caretValue) : !float.IsNaN(_caretValue) && Mathf.Abs(caret - _caretValue) < 0.0025f;
            if (Mathf.Abs(value - _value) < 0.0025f && caretSame)
            {
                return;
            }

            _value = value;
            _caretValue = caret;
            MarkDirtyRepaint();
        }

        void OnStyle(CustomStyleResolvedEvent e)
        {
            e.customStyle.TryGetValue(TrackProperty, out _track);
            e.customStyle.TryGetValue(FillProperty, out _fill);
            e.customStyle.TryGetValue(CaretProperty, out _caret);
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            Rect r = contentRect;
            if (r.width < 1f || r.height < 1f)
            {
                return;
            }

            Painter2D painter = context.painter2D;
            if (_orientation == GaugeOrientation.Horizontal)
            {
                Box(painter, r, _track);
                Box(painter, new Rect(r.x, r.y, r.width * _value, r.height), _fill);
                if (!float.IsNaN(_caretValue))
                {
                    float x = Mathf.Clamp(r.x + r.width * _caretValue, r.xMin + 1f, r.xMax - 1f);
                    Box(painter, new Rect(x - 1f, r.y, 2f, r.height), _caret);
                }

                return;
            }

            // Vertical: the bar sits right of a caret lane a third of the width wide.
            float lane = r.width * 0.4f;
            var bar = new Rect(r.x + lane, r.y, r.width - lane, r.height);
            Box(painter, bar, _track);
            float filled = bar.height * _value;
            Box(painter, new Rect(bar.x, bar.yMax - filled, bar.width, filled), _fill);
            if (!float.IsNaN(_caretValue))
            {
                float y = bar.yMax - bar.height * _caretValue;
                float half = Mathf.Min(lane * 0.5f, 4.5f);
                painter.fillColor = _caret;
                painter.BeginPath();
                painter.MoveTo(new Vector2(bar.x - 1f, y));
                painter.LineTo(new Vector2(bar.x - 1f - lane * 0.9f, y - half));
                painter.LineTo(new Vector2(bar.x - 1f - lane * 0.9f, y + half));
                painter.ClosePath();
                painter.Fill();
                painter.strokeColor = _caret;
                painter.lineWidth = 1.5f;
                painter.BeginPath();
                painter.MoveTo(new Vector2(bar.x, y));
                painter.LineTo(new Vector2(bar.xMax, y));
                painter.Stroke();
            }
        }

        static void Box(Painter2D painter, Rect r, Color colour)
        {
            if (r.width <= 0f || r.height <= 0f)
            {
                return;
            }

            painter.fillColor = colour;
            painter.BeginPath();
            painter.MoveTo(new Vector2(r.xMin, r.yMin));
            painter.LineTo(new Vector2(r.xMax, r.yMin));
            painter.LineTo(new Vector2(r.xMax, r.yMax));
            painter.LineTo(new Vector2(r.xMin, r.yMax));
            painter.ClosePath();
            painter.Fill();
        }
    }
}
