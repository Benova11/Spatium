using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Company
{
    /// <summary>
    /// Paints a <see cref="RocketOutline"/> side-on, to scale (year-one UX §4.1; S8 T5): the draft in the accent, the block as built
    /// ghosted behind it a little to the left, both standing on one ground line, with a tick every ten metres. The scale is fixed by
    /// the tallest rocket the sheet allows, so a longer tank is a taller drawing — the picture grows, it does not rescale. Vector only
    /// (Painter2D); no decisions: it draws what it is given.
    /// </summary>
    public sealed class RocketSilhouetteElement : VisualElement
    {
        /// <summary>Panel pixels kept clear above the tallest rocket and under the ground line; the ghost's offset, in body widths.</summary>
        const float TopMargin = 16f, GroundMargin = 28f, GhostOffset = 1.6f;

        /// <summary>Metres between the scale's ticks.</summary>
        const double TickMetres = 10.0;

        static readonly CustomStyleProperty<Color> AccentProperty = new CustomStyleProperty<Color>("--accent");
        static readonly CustomStyleProperty<Color> LineProperty = new CustomStyleProperty<Color>("--line-strong");
        static readonly CustomStyleProperty<Color> SubtleProperty = new CustomStyleProperty<Color>("--line-subtle");

        RocketOutline _draft, _built;
        double _tallest = 1.0;
        Color _accent = new Color(0.357f, 0.761f, 0.812f), _line = new Color(0.353f, 0.404f, 0.459f), _subtle = new Color(0.165f, 0.2f, 0.239f);

        public RocketSilhouetteElement()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
            RegisterCallback<CustomStyleResolvedEvent>(OnStyle);
        }

        /// <summary>The draft, the block as built behind it (null: none), and the tallest rocket the sheet allows, m (what the scale is fixed by).</summary>
        public void Set(RocketOutline draft, RocketOutline built, double tallestMetres)
        {
            _draft = draft;
            _built = built;
            _tallest = System.Math.Max(1.0, tallestMetres);
            MarkDirtyRepaint();
        }

        void OnStyle(CustomStyleResolvedEvent e)
        {
            if (e.customStyle.TryGetValue(AccentProperty, out Color accent)) _accent = accent;
            if (e.customStyle.TryGetValue(LineProperty, out Color line)) _line = line;
            if (e.customStyle.TryGetValue(SubtleProperty, out Color subtle)) _subtle = subtle;
            MarkDirtyRepaint();
        }

        void Paint(MeshGenerationContext context)
        {
            Rect area = contentRect;
            if (_draft == null || area.height <= TopMargin + GroundMargin || area.width <= 0)
            {
                return;
            }

            Painter2D painter = context.painter2D;
            float ground = area.yMax - GroundMargin;
            float scale = (float)((ground - area.yMin - TopMargin) / _tallest);
            float centre = area.center.x;

            // The ground, and a tick every ten metres up to the tallest the sheet allows.
            painter.lineWidth = 1f;
            painter.strokeColor = _line;
            Line(painter, new Vector2(area.xMin + 8f, ground), new Vector2(area.xMax - 8f, ground));
            painter.strokeColor = _subtle;
            for (double h = TickMetres; h <= _tallest + 0.01; h += TickMetres)
            {
                float y = ground - (float)h * scale;
                Line(painter, new Vector2(area.xMin + 8f, y), new Vector2(area.xMin + 20f, y));
            }

            if (_built != null)
            {
                Color ghost = _line;
                Draw(painter, _built, centre - GhostOffset * (float)_built.Width * scale, ground, scale, ghost, new Color(ghost.r, ghost.g, ghost.b, 0.10f), 1f);
            }

            Draw(painter, _draft, centre, ground, scale, _accent, new Color(_accent.r, _accent.g, _accent.b, 0.14f), 1.5f);
        }

        static void Draw(Painter2D painter, RocketOutline outline, float centre, float ground, float scale, Color stroke, Color fill, float width)
        {
            painter.strokeColor = stroke;
            painter.fillColor = fill;
            painter.lineWidth = width;
            foreach (OutlinePart part in outline.Parts)
            {
                float half = 0.5f * (float)part.Width * scale;
                float bottom = ground - (float)part.Bottom * scale, top = ground - (float)part.Top * scale;
                switch (part.Kind)
                {
                    case OutlinePartKind.Engines:
                        Bells(painter, part.Count, centre, half, bottom, top);
                        break;
                    case OutlinePartKind.NoseCover:
                        Nose(painter, centre, half, bottom, top);
                        break;
                    case OutlinePartKind.Interstage:
                        Box(painter, centre, half, bottom, top);
                        // A bar an engine across the ring's foot: the upper stage's engines, hidden inside it.
                        for (int i = 0; i < part.Count; i++)
                        {
                            float x = centre - half + (i + 0.5f) * 2f * half / part.Count;
                            Line(painter, new Vector2(x, bottom), new Vector2(x, 0.5f * (bottom + top)));
                        }

                        break;
                    default:
                        Box(painter, centre, half, bottom, top);
                        break;
                }
            }
        }

        static void Box(Painter2D painter, float centre, float half, float bottom, float top)
        {
            painter.BeginPath();
            painter.MoveTo(new Vector2(centre - half, bottom));
            painter.LineTo(new Vector2(centre - half, top));
            painter.LineTo(new Vector2(centre + half, top));
            painter.LineTo(new Vector2(centre + half, bottom));
            painter.ClosePath();
            painter.Fill();
            painter.Stroke();
        }

        /// <summary>One bell an engine, in a row across the stage's foot: narrow at the tank, wide at the ground.</summary>
        static void Bells(Painter2D painter, int count, float centre, float half, float bottom, float top)
        {
            if (count <= 0)
            {
                return;
            }

            float slot = 2f * half / count;
            for (int i = 0; i < count; i++)
            {
                float x = centre - half + (i + 0.5f) * slot;
                float mouth = 0.42f * slot, throat = 0.18f * slot;
                painter.BeginPath();
                painter.MoveTo(new Vector2(x - throat, top));
                painter.LineTo(new Vector2(x - mouth, bottom));
                painter.LineTo(new Vector2(x + mouth, bottom));
                painter.LineTo(new Vector2(x + throat, top));
                painter.ClosePath();
                painter.Fill();
                painter.Stroke();
            }
        }

        static void Nose(Painter2D painter, float centre, float half, float bottom, float top)
        {
            float shoulder = bottom + 0.35f * (top - bottom);
            painter.BeginPath();
            painter.MoveTo(new Vector2(centre - half, bottom));
            painter.LineTo(new Vector2(centre - half, shoulder));
            painter.QuadraticCurveTo(new Vector2(centre - half, top + 0.25f * (bottom - top)), new Vector2(centre, top));
            painter.QuadraticCurveTo(new Vector2(centre + half, top + 0.25f * (bottom - top)), new Vector2(centre + half, shoulder));
            painter.LineTo(new Vector2(centre + half, bottom));
            painter.ClosePath();
            painter.Fill();
            painter.Stroke();
        }

        static void Line(Painter2D painter, Vector2 from, Vector2 to)
        {
            painter.BeginPath();
            painter.MoveTo(from);
            painter.LineTo(to);
            painter.Stroke();
        }
    }
}
