using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Elements
{
    /// <summary>Where the gauge's γ sits against the corridor (shape, word and colour together; UX return-and-entry §7.2).</summary>
    public enum CorridorSide
    {
        /// <summary>No entry: the band alone, no diamond.</summary>
        None,
        Inside,
        Shallow,
        Steep,
    }

    /// <summary>
    /// What the corridor gauge shows, already formatted (<see cref="Spatium.UI.Hud.CorridorGaugeText"/> is its one formatter): the fixed
    /// scale's ends (deg), the band, the target, γ now and before a drag (NaN: none), which side γ is on, and the texts at the band's ticks,
    /// the target, the value and the end words. An immutable value.
    /// </summary>
    public readonly struct CorridorGaugeState
    {
        public CorridorGaugeState(float scaleShallow, float scaleSteep, float shallow, float steep, float target, float gamma, float was, CorridorSide side,
            string shallowText, string steepText, string targetText, string valueText, string shallowWord, string steepWord)
        {
            ScaleShallow = scaleShallow;
            ScaleSteep = scaleSteep;
            Shallow = shallow;
            Steep = steep;
            Target = target;
            Gamma = gamma;
            Was = was;
            Side = side;
            ShallowText = shallowText;
            SteepText = steepText;
            TargetText = targetText;
            ValueText = valueText;
            ShallowWord = shallowWord;
            SteepWord = steepWord;
        }

        public float ScaleShallow { get; }
        public float ScaleSteep { get; }
        public float Shallow { get; }
        public float Steep { get; }
        public float Target { get; }
        public float Gamma { get; }
        public float Was { get; }
        public CorridorSide Side { get; }
        public string ShallowText { get; }
        public string SteepText { get; }
        public string TargetText { get; }
        public string ValueText { get; }
        public string ShallowWord { get; }
        public string SteepWord { get; }
    }

    /// <summary>
    /// The entry-corridor gauge (UX return-and-entry §7.2), ONE component for the node panel's RESULT, the entry column and the cockpit's
    /// display page: a fixed horizontal scale (shallow left, steep right), the corridor band filled, dotted outside it, the target tick
    /// (▲), γ as a filled diamond with its value above it and, while a node is dragged, a hollow diamond at the γ before the drag. Outside
    /// the band the diamond turns caution (shallow) or warning (steep) and that end's word lights. Passive: one setter,
    /// <see cref="SetState"/>; colours from USS (<c>--corridor-band</c>, <c>--corridor-dots</c>, <c>--corridor-diamond</c>,
    /// <c>--corridor-caution</c>, <c>--corridor-warning</c>, <c>--corridor-target</c>); its labels are styled by class
    /// (<c>corridor-label</c>, <c>corridor-word</c>, <c>corridor-value</c>, <c>corridor-word--lit-caution</c>/<c>--lit-warning</c>).
    /// </summary>
    public sealed class CorridorGaugeElement : VisualElement
    {
        static readonly CustomStyleProperty<Color> BandProperty = new CustomStyleProperty<Color>("--corridor-band");
        static readonly CustomStyleProperty<Color> DotsProperty = new CustomStyleProperty<Color>("--corridor-dots");
        static readonly CustomStyleProperty<Color> DiamondProperty = new CustomStyleProperty<Color>("--corridor-diamond");
        static readonly CustomStyleProperty<Color> CautionProperty = new CustomStyleProperty<Color>("--corridor-caution");
        static readonly CustomStyleProperty<Color> WarningProperty = new CustomStyleProperty<Color>("--corridor-warning");
        static readonly CustomStyleProperty<Color> TargetProperty = new CustomStyleProperty<Color>("--corridor-target");

        /// <summary>The bar's vertical band inside the element, as fractions of its height (labels above and below).</summary>
        const float BarTop = 0.36f, BarBottom = 0.58f;

        readonly VisualElement _bar = new VisualElement();
        readonly Label _shallowWord = new Label(), _steepWord = new Label(), _value = new Label();
        readonly Label _shallowTick = new Label(), _steepTick = new Label(), _targetTick = new Label();
        Color _band = new Color(0.353f, 0.404f, 0.459f), _dots = new Color(0.373f, 0.42f, 0.471f), _diamond = new Color(0.357f, 0.761f, 0.812f);
        Color _caution = new Color(0.89f, 0.651f, 0.231f), _warning = new Color(0.898f, 0.333f, 0.302f), _target = new Color(0.902f, 0.918f, 0.933f);
        CorridorGaugeState _state;
        bool _hasState;

        public CorridorGaugeElement()
        {
            AddToClassList("corridor-gauge");
            pickingMode = PickingMode.Ignore;
            _bar.style.position = Position.Absolute;
            _bar.style.left = 0;
            _bar.style.right = 0;
            _bar.style.top = 0;
            _bar.style.bottom = 0;
            _bar.pickingMode = PickingMode.Ignore;
            _bar.generateVisualContent += Draw;
            Add(_bar);
            Place(_shallowWord, "corridor-word", 0f, true);
            Place(_steepWord, "corridor-word", 1f, true);
            _steepWord.style.left = StyleKeyword.Auto;
            _steepWord.style.right = 0;
            Place(_value, "corridor-value", 0.5f, true);
            Place(_shallowTick, "corridor-label", 0f, false);
            Place(_steepTick, "corridor-label", 1f, false);
            Place(_targetTick, "corridor-label", 0.5f, false);
            RegisterCallback<CustomStyleResolvedEvent>(OnStyle);
            RegisterCallback<GeometryChangedEvent>(_ => Layout());
        }

        /// <summary>Shows <paramref name="state"/> (the texts are only touched when they change).</summary>
        public void SetState(in CorridorGaugeState state)
        {
            _hasState = true;
            _state = state;
            SetText(_shallowWord, state.ShallowWord);
            SetText(_steepWord, state.SteepWord);
            SetText(_value, state.ValueText);
            SetText(_shallowTick, state.ShallowText);
            SetText(_steepTick, state.SteepText);
            SetText(_targetTick, state.TargetText);
            _shallowWord.EnableInClassList("corridor-word--lit-caution", state.Side == CorridorSide.Shallow);
            _steepWord.EnableInClassList("corridor-word--lit-warning", state.Side == CorridorSide.Steep);
            _value.EnableInClassList("corridor-value--caution", state.Side == CorridorSide.Shallow);
            _value.EnableInClassList("corridor-value--warning", state.Side == CorridorSide.Steep);
            _value.style.display = state.Side == CorridorSide.None ? DisplayStyle.None : DisplayStyle.Flex;
            Layout();
            _bar.MarkDirtyRepaint();
        }

        static void SetText(Label label, string text)
        {
            if (!string.Equals(label.text, text, System.StringComparison.Ordinal))
            {
                label.text = text ?? string.Empty;
            }
        }

        void Place(Label label, string className, float fraction, bool above)
        {
            label.AddToClassList(className);
            label.pickingMode = PickingMode.Ignore;
            label.style.position = Position.Absolute;
            if (above)
            {
                label.style.top = 0;
            }
            else
            {
                label.style.bottom = 0;
            }

            Add(label);
        }

        /// <summary>The scale position of an angle (deg), 0 at the shallow end, 1 at the steep end.</summary>
        float X(float degrees) =>
            Mathf.Clamp01((_state.ScaleShallow - degrees) / Mathf.Max(1e-3f, _state.ScaleShallow - _state.ScaleSteep));

        /// <summary>Centres the tick and value labels on their scale positions (clamped inside the element).</summary>
        void Layout()
        {
            float width = contentRect.width;
            if (!_hasState || width < 1f)
            {
                return;
            }

            Centre(_shallowTick, X(_state.Shallow) * width, width);
            Centre(_steepTick, X(_state.Steep) * width, width);
            Centre(_targetTick, X(_state.Target) * width, width);
            Centre(_value, float.IsNaN(_state.Gamma) ? width * 0.5f : X(_state.Gamma) * width, width);
        }

        static void Centre(Label label, float x, float width)
        {
            float half = label.resolvedStyle.width > 0 ? label.resolvedStyle.width * 0.5f : 16f;
            label.style.left = Mathf.Clamp(x - half, 0f, Mathf.Max(0f, width - 2f * half));
        }

        void OnStyle(CustomStyleResolvedEvent e)
        {
            e.customStyle.TryGetValue(BandProperty, out _band);
            e.customStyle.TryGetValue(DotsProperty, out _dots);
            e.customStyle.TryGetValue(DiamondProperty, out _diamond);
            e.customStyle.TryGetValue(CautionProperty, out _caution);
            e.customStyle.TryGetValue(WarningProperty, out _warning);
            e.customStyle.TryGetValue(TargetProperty, out _target);
            _bar.MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            Rect r = _bar.contentRect;
            if (!_hasState || r.width < 8f || r.height < 8f)
            {
                return;
            }

            Painter2D p = context.painter2D;
            float top = r.y + r.height * BarTop, bottom = r.y + r.height * BarBottom, mid = 0.5f * (top + bottom);
            float a = X(_state.Shallow) * r.width, b = X(_state.Steep) * r.width;

            // Outside the corridor: dotted.
            p.fillColor = _dots;
            for (float x = 1f; x < r.width; x += 5f)
            {
                if (x < a - 2f || x > b + 2f)
                {
                    p.BeginPath();
                    p.Arc(new Vector2(r.x + x, mid), 1f, 0f, 360f);
                    p.Fill();
                }
            }

            // The band, with its edges.
            p.fillColor = _band;
            Box(p, new Rect(r.x + a, top + 2f, b - a, bottom - top - 4f));
            p.strokeColor = _target;
            p.lineWidth = 1.5f;
            p.BeginPath();
            p.MoveTo(new Vector2(r.x + a, top - 2f));
            p.LineTo(new Vector2(r.x + a, bottom + 2f));
            p.MoveTo(new Vector2(r.x + b, top - 2f));
            p.LineTo(new Vector2(r.x + b, bottom + 2f));
            p.Stroke();

            // The target: an upward triangle under the bar.
            float t = r.x + X(_state.Target) * r.width;
            p.fillColor = _target;
            p.BeginPath();
            p.MoveTo(new Vector2(t, bottom + 1f));
            p.LineTo(new Vector2(t - 4f, bottom + 7f));
            p.LineTo(new Vector2(t + 4f, bottom + 7f));
            p.ClosePath();
            p.Fill();

            float size = Mathf.Min(7f, 0.5f * (bottom - top) + 3f);
            if (!float.IsNaN(_state.Was))
            {
                p.strokeColor = _diamond;
                p.lineWidth = 1.5f;
                Diamond(p, new Vector2(r.x + X(_state.Was) * r.width, mid), size);
                p.Stroke();
            }

            if (_state.Side != CorridorSide.None && !float.IsNaN(_state.Gamma))
            {
                p.fillColor = _state.Side == CorridorSide.Steep ? _warning : _state.Side == CorridorSide.Shallow ? _caution : _diamond;
                Diamond(p, new Vector2(r.x + X(_state.Gamma) * r.width, mid), size);
                p.Fill();
            }
        }

        static void Diamond(Painter2D p, Vector2 c, float s)
        {
            p.BeginPath();
            p.MoveTo(c + new Vector2(0f, -s));
            p.LineTo(c + new Vector2(s, 0f));
            p.LineTo(c + new Vector2(0f, s));
            p.LineTo(c + new Vector2(-s, 0f));
            p.ClosePath();
        }

        static void Box(Painter2D p, Rect rect)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(rect.xMin, rect.yMin));
            p.LineTo(new Vector2(rect.xMax, rect.yMin));
            p.LineTo(new Vector2(rect.xMax, rect.yMax));
            p.LineTo(new Vector2(rect.xMin, rect.yMax));
            p.ClosePath();
            p.Fill();
        }
    }
}
