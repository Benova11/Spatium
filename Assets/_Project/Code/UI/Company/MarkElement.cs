using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Company
{
    /// <summary>
    /// The shape that goes with a tone (UX §13.5: no colour-only meaning) — ✓ fits, ◆ marginal, ✕ short, ▲ the rival's, ● yours —
    /// drawn, because the interface's faces carry only the first of them. It takes its colour from its own <c>color</c> style, so the
    /// tone's class on its parent colours the shape and the words alike. The one table from a tone to its shape.
    /// </summary>
    public sealed class MarkElement : VisualElement
    {
        Tone _tone;

        public MarkElement()
        {
            AddToClassList("mark");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
        }

        public void Set(Tone tone)
        {
            if (tone == _tone)
            {
                return;
            }

            _tone = tone;
            style.display = tone == Tone.Plain ? DisplayStyle.None : DisplayStyle.Flex;
            MarkDirtyRepaint();
        }

        void Paint(MeshGenerationContext context) => Draw(context.painter2D, _tone, contentRect.center, 0.5f * Mathf.Min(contentRect.width, contentRect.height),
            resolvedStyle.color);

        /// <summary>Draws a tone's shape about <paramref name="centre"/> (also the map's and the timeline's markers).</summary>
        public static void Draw(Painter2D painter, Tone tone, Vector2 centre, float half, Color colour)
        {
            if (half <= 0f)
            {
                return;
            }

            painter.strokeColor = colour;
            painter.fillColor = colour;
            painter.lineWidth = Mathf.Max(1.5f, half * 0.3f);
            painter.BeginPath();
            switch (tone)
            {
                case Tone.Fits:
                    painter.MoveTo(centre + new Vector2(-half, 0f));
                    painter.LineTo(centre + new Vector2(-0.3f * half, 0.7f * half));
                    painter.LineTo(centre + new Vector2(half, -0.7f * half));
                    painter.Stroke();
                    break;
                case Tone.Marginal:
                    painter.MoveTo(centre + new Vector2(0f, -half));
                    painter.LineTo(centre + new Vector2(half, 0f));
                    painter.LineTo(centre + new Vector2(0f, half));
                    painter.LineTo(centre + new Vector2(-half, 0f));
                    painter.ClosePath();
                    painter.Fill();
                    break;
                case Tone.Short:
                    painter.MoveTo(centre + new Vector2(-0.8f * half, -0.8f * half));
                    painter.LineTo(centre + new Vector2(0.8f * half, 0.8f * half));
                    painter.MoveTo(centre + new Vector2(0.8f * half, -0.8f * half));
                    painter.LineTo(centre + new Vector2(-0.8f * half, 0.8f * half));
                    painter.Stroke();
                    break;
                case Tone.Rival:
                    painter.MoveTo(centre + new Vector2(0f, -half));
                    painter.LineTo(centre + new Vector2(half, 0.8f * half));
                    painter.LineTo(centre + new Vector2(-half, 0.8f * half));
                    painter.ClosePath();
                    painter.Fill();
                    break;
                case Tone.Yours:
                    painter.Arc(centre, 0.7f * half, 0f, 360f);
                    painter.Fill();
                    break;
            }
        }
    }
}
