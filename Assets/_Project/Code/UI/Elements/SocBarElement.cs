using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Elements
{
    /// <summary>
    /// The state-of-charge bar (UX living-vehicle §2.3): an 80 px track, the fill, and two ticks — the floor (the bus fails there: "empty" is the
    /// floor, not 0) and the restart level. Repaints only when a value moves by more than a quarter percent.
    /// </summary>
    public sealed class SocBarElement : VisualElement
    {
        static readonly Color Track = new Color(0.165f, 0.2f, 0.239f);
        static readonly Color Fill = new Color(0.604f, 0.647f, 0.694f);
        static readonly Color Tick = new Color(0.902f, 0.925f, 0.945f);
        float _fill, _floor = float.NaN, _restart = float.NaN;

        public SocBarElement()
        {
            generateVisualContent += Draw;
        }

        public void SetValues(float fill, float floor, float restart)
        {
            fill = Mathf.Clamp01(float.IsNaN(fill) ? 0f : fill);
            if (Mathf.Abs(fill - _fill) < 0.0025f && Same(floor, _floor) && Same(restart, _restart))
            {
                return;
            }

            _fill = fill;
            _floor = floor;
            _restart = restart;
            MarkDirtyRepaint();
        }

        static bool Same(float a, float b) => float.IsNaN(a) ? float.IsNaN(b) : !float.IsNaN(b) && Mathf.Abs(a - b) < 0.0025f;

        void Draw(MeshGenerationContext context)
        {
            Rect r = contentRect;
            if (r.width < 1f || r.height < 1f)
            {
                return;
            }

            Painter2D painter = context.painter2D;
            Box(painter, r, Track);
            Box(painter, new Rect(r.x, r.y, r.width * _fill, r.height), Fill);
            TickAt(painter, r, _floor);
            TickAt(painter, r, _restart);
        }

        static void TickAt(Painter2D painter, Rect r, float at)
        {
            if (float.IsNaN(at))
            {
                return;
            }

            float x = Mathf.Clamp(r.x + r.width * Mathf.Clamp01(at), r.xMin + 1f, r.xMax - 1f);
            Box(painter, new Rect(x - 0.75f, r.y - 2f, 1.5f, r.height + 4f), Tick);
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
