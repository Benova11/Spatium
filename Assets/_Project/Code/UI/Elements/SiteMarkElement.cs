using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Elements
{
    /// <summary>
    /// The designated landing site in the flight view (planning UX §7.3; UX return-and-entry §16, review N11): a 2 px ring at the leg
    /// footprint's projected size (never under 24 px across) with a cross, each over a 2 px dark halo either side so it reads on bright
    /// regolith; DESCENT's reachable footprint as a dashed ring; low over the ground a drop line from a point above the site down to it.
    /// The label is a child <see cref="Label"/> on a panel plate (USS), placed beside the mark and kept inside the bounds the presenter gives
    /// (clear of the HUD's blocks). Repaints only when something moves by half a pixel. Colours from USS (<c>--site-colour</c>,
    /// <c>--site-footprint</c>, <c>--site-halo</c>).
    /// </summary>
    public sealed class SiteMarkElement : VisualElement
    {
        const float MinimumRadius = 12f, RingWidth = 2f, HaloWidth = 6f, LabelGap = 6f, LabelHeight = 18f, LabelWidthGuess = 140f, EdgeMargin = 4f;

        static readonly CustomStyleProperty<Color> ColourProperty = new CustomStyleProperty<Color>("--site-colour");
        static readonly CustomStyleProperty<Color> FootprintProperty = new CustomStyleProperty<Color>("--site-footprint");
        static readonly CustomStyleProperty<Color> HaloProperty = new CustomStyleProperty<Color>("--site-halo");

        readonly Label _label = new Label();
        Color _colour = new Color(0.357f, 0.761f, 0.812f);
        Color _footprint = new Color(0.6f, 0.65f, 0.7f, 0.8f);
        Color _halo = new Color(0.043f, 0.059f, 0.078f, 0.7f);
        Vector2 _at, _dropTop;
        float _ring, _reach, _right = float.PositiveInfinity, _bottom = float.PositiveInfinity;
        bool _shown, _drop;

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
            PlaceLabel();
            MarkDirtyRepaint();
        }

        /// <summary>The drop line from <paramref name="top"/> (panel pixels) down to the mark, or none.</summary>
        public void SetDropLine(bool shown, Vector2 top)
        {
            if (shown == _drop && (top - _dropTop).sqrMagnitude < 0.25f)
            {
                return;
            }

            _drop = shown;
            _dropTop = top;
            MarkDirtyRepaint();
        }

        /// <summary>The label stays left of <paramref name="right"/> and above <paramref name="bottom"/> (panel pixels).</summary>
        public void SetLabelBounds(float right, float bottom)
        {
            if (Mathf.Abs(right - _right) < 0.5f && Mathf.Abs(bottom - _bottom) < 0.5f)
            {
                return;
            }

            _right = right;
            _bottom = bottom;
            PlaceLabel();
        }

        /// <summary>The label beside the mark (<c>SITE 0.42 km</c>).</summary>
        public void SetLabel(string text) => _label.text = text;

        /// <summary>Right of the mark, flipped to its left past the right bound, lifted above the bottom bound, and kept on screen.</summary>
        void PlaceLabel()
        {
            float width = _label.resolvedStyle.width > 0 ? _label.resolvedStyle.width : LabelWidthGuess;
            float x = _at.x + _ring + LabelGap;
            if (x + width > _right)
            {
                x = _at.x - _ring - LabelGap - width;
            }

            // Review N3: never clipped by the screen edge — with the mark near or past an edge, the label slides back inside it.
            x = Mathf.Max(EdgeMargin, Mathf.Min(x, _right - width));
            float y = Mathf.Max(EdgeMargin, Mathf.Min(_at.y - 0.5f * LabelHeight, _bottom - LabelHeight));
            _label.style.left = x;
            _label.style.top = y;
        }

        void OnStyle(CustomStyleResolvedEvent e)
        {
            e.customStyle.TryGetValue(ColourProperty, out _colour);
            e.customStyle.TryGetValue(FootprintProperty, out _footprint);
            e.customStyle.TryGetValue(HaloProperty, out _halo);
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            if (!_shown)
            {
                return;
            }

            Painter2D p = context.painter2D;
            float arm = _ring + 5f;
            // The halo first, then the mark over it.
            Mark(p, _halo, HaloWidth, arm);
            Mark(p, _colour, RingWidth, arm);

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

        void Mark(Painter2D p, Color colour, float width, float arm)
        {
            p.strokeColor = colour;
            p.lineWidth = width;
            p.BeginPath();
            p.Arc(_at, _ring, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
            p.Stroke();
            p.BeginPath();
            p.MoveTo(_at + new Vector2(-arm, 0));
            p.LineTo(_at + new Vector2(arm, 0));
            p.MoveTo(_at + new Vector2(0, -arm));
            p.LineTo(_at + new Vector2(0, arm));
            if (_drop && (_dropTop - _at).sqrMagnitude > _ring * _ring)
            {
                Vector2 down = (_at - _dropTop).normalized;
                p.MoveTo(_dropTop);
                p.LineTo(_at - down * _ring);
            }

            p.Stroke();
        }
    }
}
