using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.UI.Elements;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The corridor gauge's one formatter (UX return-and-entry §7.2), shared by every place the gauge shows — the node panel's RESULT, the
    /// entry column and the cockpit's display page: Core's γ at the interface, its corridor fit and the body's corridor (limits and target
    /// are Core data, never UI constants) in; a <see cref="CorridorGaugeState"/> for <see cref="CorridorGaugeElement.SetState"/> out. The
    /// scale is fixed (−4° … −9°) so the eye learns it. Rebuilds strings only when a shown value changes.
    /// </summary>
    public sealed class CorridorGaugeText
    {
        /// <summary>The gauge's fixed scale, deg (UX §7.2: "fixed, so the eye learns it").</summary>
        public const float ScaleShallow = -4f, ScaleSteep = -9f;

        readonly IUnitFormatter _format;
        readonly FormattedValue _gamma = new FormattedValue(), _shallow = new FormattedValue(), _steep = new FormattedValue();
        readonly FormattedValue _target = new FormattedValue();
        CorridorSide _side = (CorridorSide)(-1);
        long _wasKey = long.MaxValue;

        public CorridorGaugeText(IUnitFormatter format)
        {
            _format = format;
        }

        /// <summary>The value's text as the gauge shows it (<c>−6.38</c>), with unit for rows that quote it (<c>−6.38 deg</c>).</summary>
        public string Value => _gamma.Text;

        public string ValueWithUnit => AlertText.WithUnit(_gamma);

        /// <summary>
        /// The state for γ <paramref name="gamma"/> (rad; NaN: no entry) fitting <paramref name="fit"/> in <paramref name="corridor"/>, with
        /// <paramref name="was"/> the γ before a drag (rad; NaN: none). True when anything shown changed.
        /// </summary>
        public bool Update(double gamma, EntryCorridorFit fit, EntryCorridor corridor, double was, out CorridorGaugeState state)
        {
            bool changed = _format.FlightPathAngle(gamma, _gamma) | _format.Degrees(corridor.ShallowLimit, _shallow) | _format.Degrees(corridor.SteepLimit, _steep)
                           | _format.Degrees(corridor.Target, _target);
            CorridorSide side = double.IsNaN(gamma) || fit == EntryCorridorFit.None ? CorridorSide.None
                : fit == EntryCorridorFit.TooSteep ? CorridorSide.Steep
                : fit == EntryCorridorFit.TooShallow ? CorridorSide.Shallow
                : CorridorSide.Inside;
            // The side and the pre-drag diamond change the drawing without changing a shown number (S5 review).
            long wasKey = double.IsNaN(was) ? long.MinValue : (long)System.Math.Round(was * MathD.RadiansToDegrees * 100);
            changed |= side != _side || wasKey != _wasKey;
            _side = side;
            _wasKey = wasKey;
            const double Deg = MathD.RadiansToDegrees;
            state = new CorridorGaugeState(ScaleShallow, ScaleSteep, (float)(corridor.ShallowLimit * Deg), (float)(corridor.SteepLimit * Deg),
                (float)(corridor.Target * Deg), (float)(gamma * Deg), (float)(was * Deg), side, _shallow.Text, _steep.Text, _target.Text, _gamma.Text,
                side == CorridorSide.Shallow ? "SHALLOW - skips out" : "SHALLOW", side == CorridorSide.Steep ? "STEEP - overload" : "STEEP");
            return changed;
        }

        /// <summary>The verdict words for a fit (UX §7.1 node panel row): <c>IN CORRIDOR</c>, <c>TOO SHALLOW - skips out</c>, …</summary>
        public static string Verdict(EntryCorridorFit fit) => fit switch
        {
            EntryCorridorFit.InCorridor => "IN CORRIDOR",
            EntryCorridorFit.Captures => "IN CORRIDOR - captured",
            EntryCorridorFit.TooShallow => "TOO SHALLOW - skips out",
            EntryCorridorFit.TooSteep => "TOO STEEP - overload",
            _ => "MISSES - Pe above the atmosphere",
        };
    }
}
