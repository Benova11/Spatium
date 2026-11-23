using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Elements
{
    /// <summary>
    /// A horizontal meter with a limit tick and a peak-hold needle (the entry G meter, UX return-and-entry §9.2: 0–15 g, the crew limit, the
    /// flight's peak). Values are fractions of full scale (NaN hides the tick or needle). Passive; colours from USS (<c>--meter-track</c>,
    /// <c>--meter-fill</c>, <c>--meter-limit</c>, <c>--meter-peak</c>; the fill follows the level classes <c>meter--caution</c>/
    /// <c>meter--warning</c> in USS). Repaints only on a change over a quarter percent.
    /// </summary>
    public sealed class PeakMeterElement : VisualElement
    {
        static readonly CustomStyleProperty<Color> TrackProperty = new CustomStyleProperty<Color>("--meter-track");
        static readonly CustomStyleProperty<Color> FillProperty = new CustomStyleProperty<Color>("--meter-fill");
        static readonly CustomStyleProperty<Color> LimitProperty = new CustomStyleProperty<Color>("--meter-limit");
        static readonly CustomStyleProperty<Color> PeakProperty = new CustomStyleProperty<Color>("--meter-peak");

        Color _track = new Color(0.165f, 0.2f, 0.239f), _fill = new Color(0.604f, 0.647f, 0.694f);
        Color _limit = new Color(0.898f, 0.333f, 0.302f), _peak = new Color(0.902f, 0.918f, 0.933f);
        float _value, _limitValue = float.NaN, _peakValue = float.NaN;

        public PeakMeterElement()
        {
            AddToClassList("peak-meter");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(OnStyle);
        }

        public void SetValues(float value, float limit, float peak)
        {
            value = Mathf.Clamp01(float.IsNaN(value) ? 0f : value);
            limit = float.IsNaN(limit) ? float.NaN : Mathf.Clamp01(limit);
            peak = float.IsNaN(peak) ? float.NaN : Mathf.Clamp01(peak);
            if (Mathf.Abs(value - _value) < 0.0025f && Same(limit, _limitValue) && Same(peak, _peakValue))
            {
                return;
            }

            _value = value;
            _limitValue = limit;
            _peakValue = peak;
            MarkDirtyRepaint();
        }

        static bool Same(float a, float b) => float.IsNaN(a) ? float.IsNaN(b) : !float.IsNaN(b) && Mathf.Abs(a - b) < 0.0025f;

        void OnStyle(CustomStyleResolvedEvent e)
        {
            e.customStyle.TryGetValue(TrackProperty, out _track);
            e.customStyle.TryGetValue(FillProperty, out _fill);
            e.customStyle.TryGetValue(LimitProperty, out _limit);
            e.customStyle.TryGetValue(PeakProperty, out _peak);
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            Rect r = contentRect;
            if (r.width < 2f || r.height < 2f)
            {
                return;
            }

            Painter2D p = context.painter2D;
            float bar = r.height * 0.6f, top = r.y + 0.5f * (r.height - bar);
            Box(p, new Rect(r.x, top, r.width, bar), _track);
            Box(p, new Rect(r.x, top, r.width * _value, bar), _fill);
            Tick(p, r, _limitValue, _limit, 2f);
            Tick(p, r, _peakValue, _peak, 1.5f);
        }

        static void Tick(Painter2D p, Rect r, float fraction, Color colour, float width)
        {
            if (float.IsNaN(fraction))
            {
                return;
            }

            float x = r.x + r.width * fraction;
            p.strokeColor = colour;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(new Vector2(x, r.yMin));
            p.LineTo(new Vector2(x, r.yMax));
            p.Stroke();
        }

        static void Box(Painter2D p, Rect rect, Color colour)
        {
            if (rect.width <= 0f)
            {
                return;
            }

            p.fillColor = colour;
            p.BeginPath();
            p.MoveTo(new Vector2(rect.xMin, rect.yMin));
            p.LineTo(new Vector2(rect.xMax, rect.yMin));
            p.LineTo(new Vector2(rect.xMax, rect.yMax));
            p.LineTo(new Vector2(rect.xMin, rect.yMax));
            p.ClosePath();
            p.Fill();
        }
    }
}
