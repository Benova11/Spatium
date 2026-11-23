using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Elements
{
    /// <summary>
    /// The entry bank indicator (UX return-and-entry §9.2), in place of the ADI ball from capture to drogue: a dial seen from behind the
    /// capsule — its outline and the local vertical's tick at the top (lift up, 0) and bottom (lift down, 180) — the lift arrow at the bank
    /// now (accent), guidance's command as an open triangle on the rim and, when a reversal is due, the mirrored command dashed. Angles in
    /// degrees, 0 up, + right (clockwise). Passive; colours from USS (<c>--bank-dial</c>, <c>--bank-lift</c>, <c>--bank-command</c>,
    /// <c>--bank-cue</c>). Repaints only when an angle moves by more than a tenth of a degree.
    /// </summary>
    public sealed class BankIndicatorElement : VisualElement
    {
        static readonly CustomStyleProperty<Color> DialProperty = new CustomStyleProperty<Color>("--bank-dial");
        static readonly CustomStyleProperty<Color> LiftProperty = new CustomStyleProperty<Color>("--bank-lift");
        static readonly CustomStyleProperty<Color> CommandProperty = new CustomStyleProperty<Color>("--bank-command");
        static readonly CustomStyleProperty<Color> CueProperty = new CustomStyleProperty<Color>("--bank-cue");

        Color _dial = new Color(0.604f, 0.647f, 0.694f), _lift = new Color(0.357f, 0.761f, 0.812f);
        Color _command = new Color(0.902f, 0.918f, 0.933f), _cue = new Color(0.89f, 0.651f, 0.231f);
        float _bank = float.NaN, _commanded = float.NaN;
        bool _reversal;

        public BankIndicatorElement()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(OnStyle);
        }

        /// <summary>The bank now and commanded (deg, NaN: none), and whether a reversal is due.</summary>
        public void SetBank(float bank, float commanded, bool reversalDue)
        {
            if (Same(bank, _bank) && Same(commanded, _commanded) && reversalDue == _reversal)
            {
                return;
            }

            _bank = bank;
            _commanded = commanded;
            _reversal = reversalDue;
            MarkDirtyRepaint();
        }

        static bool Same(float a, float b) => float.IsNaN(a) ? float.IsNaN(b) : !float.IsNaN(b) && Mathf.Abs(a - b) < 0.1f;

        void OnStyle(CustomStyleResolvedEvent e)
        {
            e.customStyle.TryGetValue(DialProperty, out _dial);
            e.customStyle.TryGetValue(LiftProperty, out _lift);
            e.customStyle.TryGetValue(CommandProperty, out _command);
            e.customStyle.TryGetValue(CueProperty, out _cue);
            MarkDirtyRepaint();
        }

        /// <summary>The unit direction on screen for a bank (deg): 0 up, + clockwise.</summary>
        static Vector2 Direction(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
        }

        void Draw(MeshGenerationContext context)
        {
            Rect r = contentRect;
            float radius = Mathf.Min(r.width, r.height) * 0.42f;
            if (radius < 8f)
            {
                return;
            }

            Vector2 c = r.center;
            Painter2D p = context.painter2D;

            // The dial, its 30° ticks, the lift-up and lift-down marks.
            p.strokeColor = _dial;
            p.lineWidth = 1.5f;
            p.BeginPath();
            p.Arc(c, radius, 0f, 360f);
            p.Stroke();
            p.lineWidth = 1f;
            p.BeginPath();
            for (int deg = 0; deg < 360; deg += 30)
            {
                Vector2 d = Direction(deg);
                float inner = deg % 90 == 0 ? 0.82f : 0.9f;
                p.MoveTo(c + d * radius * inner);
                p.LineTo(c + d * radius);
            }

            p.Stroke();

            // The capsule seen from behind: a small disc with its apex.
            p.strokeColor = _dial;
            p.lineWidth = 1.5f;
            p.BeginPath();
            p.Arc(c, radius * 0.22f, 0f, 360f);
            p.Stroke();

            if (_reversal && !float.IsNaN(_commanded))
            {
                // The reversal cue: the command mirrored across lift-up, dashed.
                p.strokeColor = _cue;
                p.lineWidth = 2f;
                Vector2 d = Direction(-_commanded);
                p.BeginPath();
                for (float t = 0.25f; t < 0.95f; t += 0.16f)
                {
                    p.MoveTo(c + d * radius * t);
                    p.LineTo(c + d * radius * (t + 0.08f));
                }

                p.Stroke();
            }

            if (!float.IsNaN(_commanded))
            {
                // Guidance's command: an open triangle on the rim, pointing in.
                Vector2 d = Direction(_commanded);
                Vector2 side = new Vector2(-d.y, d.x);
                Vector2 tip = c + d * radius * 0.9f;
                p.strokeColor = _command;
                p.lineWidth = 1.5f;
                p.BeginPath();
                p.MoveTo(tip);
                p.LineTo(c + d * radius * 1.12f + side * 6f);
                p.LineTo(c + d * radius * 1.12f - side * 6f);
                p.ClosePath();
                p.Stroke();
            }

            if (!float.IsNaN(_bank))
            {
                // The lift arrow.
                Vector2 d = Direction(_bank);
                Vector2 side = new Vector2(-d.y, d.x);
                Vector2 tip = c + d * radius * 0.86f;
                p.strokeColor = _lift;
                p.fillColor = _lift;
                p.lineWidth = 3f;
                p.BeginPath();
                p.MoveTo(c + d * radius * 0.22f);
                p.LineTo(tip - d * 8f);
                p.Stroke();
                p.BeginPath();
                p.MoveTo(tip);
                p.LineTo(tip - d * 11f + side * 6f);
                p.LineTo(tip - d * 11f - side * 6f);
                p.ClosePath();
                p.Fill();
            }
        }
    }
}
