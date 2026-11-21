using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Elements
{
    /// <summary>
    /// The LEGS row's glyphs in plan view (planning UX §7.2): one glyph per leg at its bearing around the vehicle's axis, by shape (never
    /// colour alone). A fixed pool of slots set by index; repaints only when a slot changes. Colours from USS (<c>--legs-colour</c>,
    /// <c>--legs-loaded</c>, <c>--legs-bad</c>).
    /// </summary>
    public sealed class LegGlyphsElement : VisualElement
    {
        const int MaxLegs = 8;

        static readonly CustomStyleProperty<Color> ColourProperty = new CustomStyleProperty<Color>("--legs-colour");
        static readonly CustomStyleProperty<Color> LoadedProperty = new CustomStyleProperty<Color>("--legs-loaded");
        static readonly CustomStyleProperty<Color> BadProperty = new CustomStyleProperty<Color>("--legs-bad");

        readonly LegGlyph[] _glyphs = new LegGlyph[MaxLegs];
        readonly float[] _azimuths = new float[MaxLegs];
        readonly float[] _fractions = new float[MaxLegs];
        int _count;
        Color _colour = new Color(0.9f, 0.92f, 0.94f);
        Color _loaded = new Color(0.49f, 0.733f, 0.58f);
        Color _bad = new Color(0.898f, 0.333f, 0.302f);

        public LegGlyphsElement()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(OnStyle);
        }

        /// <summary>Shows <paramref name="count"/> legs (at most eight).</summary>
        public void SetCount(int count)
        {
            count = Mathf.Clamp(count, 0, MaxLegs);
            if (count != _count)
            {
                _count = count;
                MarkDirtyRepaint();
            }
        }

        /// <summary>Leg <paramref name="index"/>: its glyph, bearing (rad from +X toward +Y) and travel fraction (0..1, moving glyphs).</summary>
        public void SetLeg(int index, LegGlyph glyph, float azimuth, float fraction)
        {
            if (index < 0 || index >= MaxLegs)
            {
                return;
            }

            if (_glyphs[index] == glyph && Mathf.Abs(_azimuths[index] - azimuth) < 0.01f && Mathf.Abs(_fractions[index] - fraction) < 0.05f)
            {
                return;
            }

            _glyphs[index] = glyph;
            _azimuths[index] = azimuth;
            _fractions[index] = fraction;
            MarkDirtyRepaint();
        }

        void OnStyle(CustomStyleResolvedEvent e)
        {
            e.customStyle.TryGetValue(ColourProperty, out _colour);
            e.customStyle.TryGetValue(LoadedProperty, out _loaded);
            e.customStyle.TryGetValue(BadProperty, out _bad);
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            Rect r = contentRect;
            if (r.width < 4f || _count == 0)
            {
                return;
            }

            Painter2D p = context.painter2D;
            p.lineWidth = 1.2f;
            Vector2 centre = r.center;
            float g = 2.4f;
            float spread = Mathf.Min(r.width, r.height) * 0.5f - g - 1f;
            for (int i = 0; i < _count; i++)
            {
                // Plan view seen from above: +X right, +Y (forward) up the screen.
                Vector2 c = centre + new Vector2(Mathf.Cos(_azimuths[i]), -Mathf.Sin(_azimuths[i])) * spread;
                switch (_glyphs[i])
                {
                    case LegGlyph.Stowed:
                        p.strokeColor = _colour;
                        p.BeginPath();
                        p.MoveTo(c - new Vector2(g * 0.7f, 0));
                        p.LineTo(c + new Vector2(g * 0.7f, 0));
                        p.Stroke();
                        break;
                    case LegGlyph.Moving:
                        p.strokeColor = _colour;
                        p.BeginPath();
                        p.Arc(c, g, Angle.Degrees(-90f), Angle.Degrees(-90f + 360f * Mathf.Max(0.05f, _fractions[i])));
                        p.Stroke();
                        break;
                    case LegGlyph.Down:
                        p.strokeColor = _colour;
                        p.BeginPath();
                        p.Arc(c, g, Angle.Degrees(0f), Angle.Degrees(360f));
                        p.ClosePath();
                        p.Stroke();
                        break;
                    case LegGlyph.Loaded:
                        p.fillColor = _loaded;
                        p.BeginPath();
                        p.Arc(c, g, Angle.Degrees(0f), Angle.Degrees(360f));
                        p.Fill();
                        break;
                    case LegGlyph.Bottomed:
                        p.strokeColor = _bad;
                        p.BeginPath();
                        p.MoveTo(c + new Vector2(-g, -g));
                        p.LineTo(c + new Vector2(g, g));
                        p.MoveTo(c + new Vector2(-g, g));
                        p.LineTo(c + new Vector2(g, -g));
                        p.Stroke();
                        break;
                }
            }
        }
    }
}
