using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Elements
{
    /// <summary>Map marker shapes (flight-HUD UX §3.3, planning UX §3.1–3.5).</summary>
    public enum MapGlyph
    {
        None,
        Vehicle,
        Apoapsis,
        Periapsis,
        Impact,
        PatchPoint,

        /// <summary>A manoeuvre node: open square + crosshair (the ADI's manoeuvre marker).</summary>
        Node,

        /// <summary>An imminent node: the square's centre filled.</summary>
        NodeImminent,

        /// <summary>An invalid node: an X through the square.</summary>
        NodeInvalid,

        /// <summary>Closest approach: an open diamond.</summary>
        Diamond,

        /// <summary>Relative ascending node: an open triangle up.</summary>
        TriangleUp,

        /// <summary>Relative descending node: an open triangle down.</summary>
        TriangleDown,

        /// <summary>The hovered point on a path: a ghost dot.</summary>
        Dot,

        /// <summary>A landing site (planning UX §7.3): a ring with a cross through it.</summary>
        Site,

        /// <summary>A shadow entry or exit (UX living-vehicle §3): a circle, its lower half filled.</summary>
        Eclipse,

        /// <summary>A loss or acquisition of signal (§3): a small open flag on a staff.</summary>
        SignalFlag,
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
                case MapGlyph.Node:
                case MapGlyph.NodeImminent:
                case MapGlyph.NodeInvalid:
                    float h = s * 0.55f;
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-h, -h));
                    p.LineTo(c + new Vector2(h, -h));
                    p.LineTo(c + new Vector2(h, h));
                    p.LineTo(c + new Vector2(-h, h));
                    p.ClosePath();
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-s, 0));
                    p.LineTo(c + new Vector2(-h * 0.4f, 0));
                    p.MoveTo(c + new Vector2(h * 0.4f, 0));
                    p.LineTo(c + new Vector2(s, 0));
                    p.MoveTo(c + new Vector2(0, -s));
                    p.LineTo(c + new Vector2(0, -h * 0.4f));
                    p.MoveTo(c + new Vector2(0, h * 0.4f));
                    p.LineTo(c + new Vector2(0, s));
                    p.Stroke();
                    if (_glyph == MapGlyph.NodeImminent)
                    {
                        p.BeginPath();
                        p.Arc(c, h * 0.45f, Angle.Degrees(0f), Angle.Degrees(360f));
                        p.Fill();
                    }
                    else if (_glyph == MapGlyph.NodeInvalid)
                    {
                        p.BeginPath();
                        p.MoveTo(c + new Vector2(-s, -s));
                        p.LineTo(c + new Vector2(s, s));
                        p.MoveTo(c + new Vector2(-s, s));
                        p.LineTo(c + new Vector2(s, -s));
                        p.Stroke();
                    }

                    break;
                case MapGlyph.Diamond:
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(0, -s * 0.75f));
                    p.LineTo(c + new Vector2(s * 0.75f, 0));
                    p.LineTo(c + new Vector2(0, s * 0.75f));
                    p.LineTo(c + new Vector2(-s * 0.75f, 0));
                    p.ClosePath();
                    p.Stroke();
                    break;
                case MapGlyph.TriangleUp:
                case MapGlyph.TriangleDown:
                    float t = _glyph == MapGlyph.TriangleUp ? 1f : -1f;
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(0, -t * s * 0.7f));
                    p.LineTo(c + new Vector2(s * 0.7f, t * s * 0.55f));
                    p.LineTo(c + new Vector2(-s * 0.7f, t * s * 0.55f));
                    p.ClosePath();
                    p.Stroke();
                    break;
                case MapGlyph.Dot:
                    p.BeginPath();
                    p.Arc(c, s * 0.4f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Fill();
                    break;
                case MapGlyph.Eclipse:
                    float e = s * 0.72f;
                    p.BeginPath();
                    p.Arc(c, e, Angle.Degrees(0f), Angle.Degrees(180f));
                    p.ClosePath();
                    p.Fill();
                    p.BeginPath();
                    p.Arc(c, e, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.ClosePath();
                    p.Stroke();
                    break;
                case MapGlyph.SignalFlag:
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-s * 0.5f, s));
                    p.LineTo(c + new Vector2(-s * 0.5f, -s));
                    p.LineTo(c + new Vector2(s * 0.8f, -s * 0.6f));
                    p.LineTo(c + new Vector2(-s * 0.5f, -s * 0.15f));
                    p.Stroke();
                    break;
                case MapGlyph.Site:
                    p.BeginPath();
                    p.Arc(c, s * 0.6f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.ClosePath();
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-s, 0));
                    p.LineTo(c + new Vector2(s, 0));
                    p.MoveTo(c + new Vector2(0, -s));
                    p.LineTo(c + new Vector2(0, s));
                    p.Stroke();
                    break;
            }
        }
    }
}
