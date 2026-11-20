using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The Δv budget strip's bars (vehicle-assembly UX §8), drawn with the vector painter: the target's legs on the top row,
    /// the stages under them, and the gap left short hatched in caution. Geometry arrives as fractions of the strip (the read
    /// model decides it); labels are the view's child labels. Repaints only when given new geometry.
    /// </summary>
    public sealed class BudgetStripElement : VisualElement
    {
        static readonly Color Line = new Color(0.353f, 0.404f, 0.459f);
        static readonly Color Subtle = new Color(0.165f, 0.2f, 0.239f);
        static readonly Color Accent = new Color(0.357f, 0.761f, 0.812f);
        static readonly Color AccentWash = new Color(0.357f, 0.761f, 0.812f, 0.22f);
        static readonly Color Caution = new Color(0.89f, 0.651f, 0.231f);

        readonly List<Vector2> _legs = new List<Vector2>();
        readonly List<Vector2> _stages = new List<Vector2>();
        float _availableEnd, _requiredEnd;

        public BudgetStripElement()
        {
            AddToClassList("budget-strip");
            generateVisualContent += Draw;
        }

        /// <summary>Starts a new layout.</summary>
        public void Clear(float availableEnd, float requiredEnd)
        {
            _legs.Clear();
            _stages.Clear();
            _availableEnd = availableEnd;
            _requiredEnd = requiredEnd;
        }

        public void AddLeg(float start, float width) => _legs.Add(new Vector2(start, width));

        public void AddStage(float start, float width) => _stages.Add(new Vector2(start, width));

        public void Commit() => MarkDirtyRepaint();

        void Draw(MeshGenerationContext context)
        {
            Rect rect = contentRect;
            if (rect.width < 2f || rect.height < 4f)
            {
                return;
            }

            float row = Mathf.Floor(rect.height * 0.5f) - 1f;
            Painter2D p = context.painter2D;
            p.lineWidth = 1f;

            for (int i = 0; i < _legs.Count; i++)
            {
                Box(p, rect.x + _legs[i].x * rect.width, rect.y, _legs[i].y * rect.width, row, Subtle, Line);
            }

            float stagesTop = rect.y + row + 2f;
            for (int i = 0; i < _stages.Count; i++)
            {
                Box(p, rect.x + _stages[i].x * rect.width, stagesTop, _stages[i].y * rect.width, row, AccentWash, Accent);
            }

            if (_requiredEnd > _availableEnd + 1e-4f)
            {
                float x0 = rect.x + _availableEnd * rect.width, x1 = rect.x + _requiredEnd * rect.width;
                p.strokeColor = Caution;
                p.BeginPath();
                p.MoveTo(new Vector2(x0, stagesTop));
                p.LineTo(new Vector2(x1, stagesTop));
                p.LineTo(new Vector2(x1, stagesTop + row));
                p.LineTo(new Vector2(x0, stagesTop + row));
                p.ClosePath();
                p.Stroke();
                p.BeginPath();
                for (float x = x0 - row; x < x1; x += 6f)
                {
                    float a = Mathf.Max(x, x0), b = Mathf.Min(x + row, x1);
                    if (b <= a)
                    {
                        continue;
                    }

                    p.MoveTo(new Vector2(a, stagesTop + row - (a - x)));
                    p.LineTo(new Vector2(b, stagesTop + row - (b - x)));
                }

                p.Stroke();
            }
        }

        static void Box(Painter2D p, float x, float y, float w, float h, Color fill, Color stroke)
        {
            if (w < 0.5f)
            {
                return;
            }

            p.fillColor = fill;
            p.strokeColor = stroke;
            p.BeginPath();
            p.MoveTo(new Vector2(x, y));
            p.LineTo(new Vector2(x + w, y));
            p.LineTo(new Vector2(x + w, y + h));
            p.LineTo(new Vector2(x, y + h));
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }
    }
}
