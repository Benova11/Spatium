using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Elements
{
    /// <summary>
    /// The designated landing site in the flight view (planning UX §7.3): a ring at the leg footprint's projected size (never under its
    /// minimum pixel radius) with a cross, and DESCENT's reachable footprint as a dashed ring, drawn at the site's projected panel point.
    /// The label is a child <see cref="Label"/> positioned beside it. Repaints only when the mark moves by half a pixel or a radius changes.
    /// Colours from USS (<c>--site-colour</c>, <c>--site-footprint</c>).
    /// </summary>
    public sealed class SiteMarkElement : VisualElement
    {
        const float MinimumRadius = 7f;

        static readonly CustomStyleProperty<Color> ColourProperty = new CustomStyleProperty<Color>("--site-colour");
        static readonly CustomStyleProperty<Color> FootprintProperty = new CustomStyleProperty<Color>("--site-footprint");

        readonly Label _label = new Label();
        Color _colour = new Color(0.357f, 0.761f, 0.812f);
        Color _footprint = new Color(0.6f, 0.65f, 0.7f, 0.8f);
        Vector2 _at;
        float _ring, _reach;
        bool _shown;

        public SiteMarkElement()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("site-mark-layer");
            _label.AddToClassList("site-mark-label");
            _label.pickingMode = PickingMode.Ignore;
            Add(_label);
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(OnStyle);
            SetShown(false);
        }

        /// <summary>Shows or hides the mark.</summary>
        public void SetShown(bool shown)
        {
            if (shown == _shown)
            {
                return;
            }

            _shown = shown;
            _label.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            MarkDirtyRepaint();
        }

        /// <summary>The mark at <paramref name="panel"/> (panel pixels), the site ring's and the footprint's radii (panel pixels; 0: no footprint).</summary>
        public void SetMark(Vector2 panel, float ringRadius, float reachRadius)
        {
            if ((panel - _at).sqrMagnitude < 0.25f && Mathf.Abs(ringRadius - _ring) < 0.5f && Mathf.Abs(reachRadius - _reach) < 0.5f)
            {
                return;
            }

            _at = panel;
            _ring = Mathf.Max(MinimumRadius, ringRadius);
            _reach = reachRadius;
            _label.style.left = panel.x + _ring + 6f;
            _label.style.top = panel.y - 8f;
            MarkDirtyRepaint();
        }

        /// <summary>The label beside the mark (<c>SITE 0.42 km</c>).</summary>
        public void SetLabel(string text) => _label.text = text;

        void OnStyle(CustomStyleResolvedEvent e)
        {
            e.customStyle.TryGetValue(ColourProperty, out _colour);
            e.customStyle.TryGetValue(FootprintProperty, out _footprint);
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            if (!_shown)
            {
                return;
            }

            Painter2D p = context.painter2D;
            p.strokeColor = _colour;
            p.lineWidth = 1.5f;
            p.BeginPath();
            p.Arc(_at, _ring, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
            p.Stroke();
            float arm = _ring + 5f;
            p.BeginPath();
            p.MoveTo(_at + new Vector2(-arm, 0));
            p.LineTo(_at + new Vector2(arm, 0));
            p.MoveTo(_at + new Vector2(0, -arm));
            p.LineTo(_at + new Vector2(0, arm));
            p.Stroke();

            if (_reach > _ring + 4f)
            {
                // Dashed: 24 arcs with gaps.
                p.strokeColor = _footprint;
                p.lineWidth = 1f;
                for (int i = 0; i < 24; i++)
                {
                    float from = i * 15f;
                    p.BeginPath();
                    p.Arc(_at, _reach, Angle.Degrees(from), Angle.Degrees(from + 9f));
                    p.Stroke();
                }
            }
        }
    }
}
