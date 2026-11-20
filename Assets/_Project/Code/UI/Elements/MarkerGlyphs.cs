using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Elements
{
    /// <summary>
    /// The direction-marker glyphs (UX spec §2.2: shape carries meaning), drawn with the vector painter. One table of
    /// shapes shared by the full and mini attitude balls.
    /// </summary>
    static class MarkerGlyphs
    {
        public static void Draw(Painter2D painter, BallMarker kind, Vector2 at, float r, Color colour, float width)
        {
            painter.strokeColor = colour;
            painter.fillColor = colour;
            painter.lineWidth = width;
            painter.lineCap = LineCap.Butt;
            painter.lineJoin = LineJoin.Miter;
            switch (kind)
            {
                case BallMarker.Prograde:
                    // Circle with three ticks (left, top, right).
                    Ring(painter, at, r * 0.62f);
                    Line(painter, at + new Vector2(-r * 0.62f, 0), at + new Vector2(-r * 1.25f, 0));
                    Line(painter, at + new Vector2(r * 0.62f, 0), at + new Vector2(r * 1.25f, 0));
                    Line(painter, at + new Vector2(0, -r * 0.62f), at + new Vector2(0, -r * 1.25f));
                    Dot(painter, at, width * 0.75f);
                    break;
                case BallMarker.Retrograde:
                    // Circle with an X.
                    Ring(painter, at, r * 0.62f);
                    float x = r * 0.44f;
                    Line(painter, at + new Vector2(-x, -x), at + new Vector2(x, x));
                    Line(painter, at + new Vector2(-x, x), at + new Vector2(x, -x));
                    Line(painter, at + new Vector2(0, -r * 0.62f), at + new Vector2(0, -r * 1.2f));
                    break;
                case BallMarker.Normal:
                    Triangle(painter, at, r);
                    break;
                case BallMarker.AntiNormal:
                    Triangle(painter, at, r);
                    Dot(painter, at + new Vector2(0, r * 0.12f), width);
                    break;
                case BallMarker.RadialOut:
                    // Circle with spokes pointing outward.
                    Ring(painter, at, r * 0.5f);
                    Spokes(painter, at, r * 0.5f, r * 1.15f);
                    break;
                case BallMarker.RadialIn:
                    // Circle with spokes pointing inward.
                    Ring(painter, at, r * 0.9f);
                    Spokes(painter, at, r * 0.9f, r * 0.35f);
                    break;
                case BallMarker.Manoeuvre:
                    // Open square with a crosshair (planning UX §3.1: the node glyph is the same shape).
                    Square(painter, at, r * 0.8f);
                    Line(painter, at + new Vector2(-r * 1.25f, 0), at + new Vector2(-r * 0.35f, 0));
                    Line(painter, at + new Vector2(r * 0.35f, 0), at + new Vector2(r * 1.25f, 0));
                    Line(painter, at + new Vector2(0, -r * 1.25f), at + new Vector2(0, -r * 0.35f));
                    Line(painter, at + new Vector2(0, r * 0.35f), at + new Vector2(0, r * 1.25f));
                    break;
                case BallMarker.Target:
                    Diamond(painter, at, r);
                    break;
                case BallMarker.AntiTarget:
                    Diamond(painter, at, r);
                    float d = r * 0.4f;
                    Line(painter, at + new Vector2(-d, -d), at + new Vector2(d, d));
                    Line(painter, at + new Vector2(-d, d), at + new Vector2(d, -d));
                    break;
            }
        }

        static void Ring(Painter2D painter, Vector2 at, float radius)
        {
            painter.BeginPath();
            painter.Arc(at, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            painter.ClosePath();
            painter.Stroke();
        }

        static void Dot(Painter2D painter, Vector2 at, float radius)
        {
            painter.BeginPath();
            painter.Arc(at, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            painter.ClosePath();
            painter.Fill();
        }

        static void Line(Painter2D painter, Vector2 from, Vector2 to)
        {
            painter.BeginPath();
            painter.MoveTo(from);
            painter.LineTo(to);
            painter.Stroke();
        }

        static void Triangle(Painter2D painter, Vector2 at, float r)
        {
            painter.BeginPath();
            painter.MoveTo(at + new Vector2(0, -r * 0.85f));
            painter.LineTo(at + new Vector2(r * 0.8f, r * 0.6f));
            painter.LineTo(at + new Vector2(-r * 0.8f, r * 0.6f));
            painter.ClosePath();
            painter.Stroke();
        }

        static void Square(Painter2D painter, Vector2 at, float half)
        {
            painter.BeginPath();
            painter.MoveTo(at + new Vector2(-half, -half));
            painter.LineTo(at + new Vector2(half, -half));
            painter.LineTo(at + new Vector2(half, half));
            painter.LineTo(at + new Vector2(-half, half));
            painter.ClosePath();
            painter.Stroke();
        }

        static void Diamond(Painter2D painter, Vector2 at, float r)
        {
            painter.BeginPath();
            painter.MoveTo(at + new Vector2(0, -r));
            painter.LineTo(at + new Vector2(r, 0));
            painter.LineTo(at + new Vector2(0, r));
            painter.LineTo(at + new Vector2(-r, 0));
            painter.ClosePath();
            painter.Stroke();
        }

        static void Spokes(Painter2D painter, Vector2 at, float from, float to)
        {
            for (int i = 0; i < 4; i++)
            {
                float angle = (45f + 90f * i) * Mathf.Deg2Rad;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Line(painter, at + direction * from, at + direction * to);
            }
        }
    }
}
