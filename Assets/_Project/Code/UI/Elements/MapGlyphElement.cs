using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Elements
{
    /// <summary>Map marker shapes (UX spec §3.3).</summary>
    public enum MapGlyph
    {
        None,
        Vehicle,
        Apoapsis,
        Periapsis,
        Impact,
        PatchPoint,
    }

    /// <summary>
    /// One map marker's glyph, drawn with the vector painter in the colour <c>--glyph-color</c> (set by the marker's USS
    /// class). Anchored at its centre; constant screen size at every zoom.
    /// </summary>
    public sealed class MapGlyphElement : VisualElement
    {
        static readonly CustomStyleProperty<Color> ColourProperty = new CustomStyleProperty<Color>("--glyph-color");

        Color _colour = new Color(0.847f, 0.871f, 0.894f);
        MapGlyph _glyph;

        public MapGlyphElement()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(e =>
            {
                e.customStyle.TryGetValue(ColourProperty, out _colour);
                MarkDirtyRepaint();
            });
        }

        public void SetGlyph(MapGlyph glyph)
        {
            if (glyph != _glyph)
            {
                _glyph = glyph;
                MarkDirtyRepaint();
            }
        }

        void Draw(MeshGenerationContext context)
        {
            Rect r = contentRect;
            Vector2 c = r.center;
            float s = Mathf.Min(r.width, r.height) * 0.5f;
            Painter2D p = context.painter2D;
            p.strokeColor = _colour;
            p.fillColor = _colour;
            p.lineWidth = 1.5f;
            p.lineJoin = LineJoin.Miter;
            switch (_glyph)
            {
                case MapGlyph.Vehicle:
                    // A chevron, filled, the one accent.
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(0, -s));
                    p.LineTo(c + new Vector2(s * 0.8f, s * 0.8f));
                    p.LineTo(c + new Vector2(0, s * 0.35f));
                    p.LineTo(c + new Vector2(-s * 0.8f, s * 0.8f));
                    p.ClosePath();
                    p.Fill();
                    break;
                case MapGlyph.Apoapsis:
                case MapGlyph.Periapsis:
                    // A flag on a short staff: up for apoapsis (away from the body), down for periapsis.
                    float dir = _glyph == MapGlyph.Apoapsis ? -1f : 1f;
                    p.BeginPath();
                    p.MoveTo(c);
                    p.LineTo(c + new Vector2(0, dir * s));
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(0, dir * s));
                    p.LineTo(c + new Vector2(s * 0.85f, dir * s * 0.7f));
                    p.LineTo(c + new Vector2(0, dir * s * 0.4f));
                    p.ClosePath();
                    p.Fill();
                    p.BeginPath();
                    p.Arc(c, 2f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Fill();
                    break;
                case MapGlyph.Impact:
                    p.lineWidth = 2f;
                    p.BeginPath();
                    p.Arc(c, s * 0.8f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.ClosePath();
                    p.Stroke();
                    float x = s * 0.45f;
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-x, -x));
                    p.LineTo(c + new Vector2(x, x));
                    p.MoveTo(c + new Vector2(-x, x));
                    p.LineTo(c + new Vector2(x, -x));
                    p.Stroke();
                    break;
                case MapGlyph.PatchPoint:
                    p.BeginPath();
                    p.Arc(c, s * 0.45f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.ClosePath();
                    p.Stroke();
                    break;
            }
        }
    }
}
