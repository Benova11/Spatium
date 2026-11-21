using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Elements
{
    /// <summary>
    /// The cross-pointer over the ADI's centre (planning UX §7.2, the LM's X-pointer): a horizontal bar for the lateral surface speed and
    /// a vertical bar for the forward one, ±full scale with a square-root scale, over faint scale ticks. Values are the deflections
    /// already scaled by the presenter (−1..1); repaints only when a bar moves by more than half a percent.
    /// Colours from USS (<c>--xptr-colour</c>, <c>--xptr-scale</c>).
    /// </summary>
    public sealed class CrossPointerElement : VisualElement
    {
        static readonly CustomStyleProperty<Color> ColourProperty = new CustomStyleProperty<Color>("--xptr-colour");
        static readonly CustomStyleProperty<Color> ScaleProperty = new CustomStyleProperty<Color>("--xptr-scale");

        Color _colour = new Color(0.357f, 0.761f, 0.812f);
        Color _scale = new Color(1f, 1f, 1f, 0.35f);
        float _forward, _lateral;

        public CrossPointerElement()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(OnStyle);
        }

        /// <summary>The bars: <paramref name="forward"/> up the screen, <paramref name="lateral"/> to the right, each −1..1 of full scale.</summary>
        public void SetDeflection(float forward, float lateral)
        {
            forward = Mathf.Clamp(float.IsNaN(forward) ? 0f : forward, -1f, 1f);
            lateral = Mathf.Clamp(float.IsNaN(lateral) ? 0f : lateral, -1f, 1f);
            if (Mathf.Abs(forward - _forward) < 0.005f && Mathf.Abs(lateral - _lateral) < 0.005f)
            {
                return;
            }

            _forward = forward;
            _lateral = lateral;
            MarkDirtyRepaint();
        }

        void OnStyle(CustomStyleResolvedEvent e)
        {
            e.customStyle.TryGetValue(ColourProperty, out _colour);
            e.customStyle.TryGetValue(ScaleProperty, out _scale);
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            Rect r = contentRect;
            float half = Mathf.Min(r.width, r.height) * 0.32f;
            if (half < 4f)
            {
                return;
            }

            Vector2 c = r.center;
            Painter2D p = context.painter2D;
            p.strokeColor = _scale;
            p.lineWidth = 1f;
            p.BeginPath();
            for (int i = -2; i <= 2; i++)
            {
                if (i == 0)
                {
                    continue;
                }

                float t = half * Mathf.Sqrt(Mathf.Abs(i) / 2f) * Mathf.Sign(i);
                p.MoveTo(c + new Vector2(t, -3f));
                p.LineTo(c + new Vector2(t, 3f));
                p.MoveTo(c + new Vector2(-3f, t));
                p.LineTo(c + new Vector2(3f, t));
            }

            p.Stroke();
            p.strokeColor = _colour;
            p.lineWidth = 3f;
            p.BeginPath();
            // Lateral: a bar from the centre along x; forward: along −y (up the screen).
            p.MoveTo(c);
            p.LineTo(c + new Vector2(_lateral * half, 0f));
            p.MoveTo(c);
            p.LineTo(c + new Vector2(0f, -_forward * half));
            p.Stroke();
        }
    }
}
