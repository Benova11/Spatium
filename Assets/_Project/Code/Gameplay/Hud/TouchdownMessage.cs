using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// What a finished touchdown says on the alert line (planning UX §7.6), an immutable value chosen by
    /// <see cref="TouchdownMessages.Select"/>: the outcome, the first cause (a <see cref="TouchdownLimit"/> flag) with its measured value
    /// and the limit it broke (both from Core: the report and <c>TouchdownLimits</c>, never copied), and the leg it names.
    /// </summary>
    public readonly struct TouchdownMessage
    {
        public TouchdownMessage(TouchdownOutcome outcome, TouchdownLimit cause, double value, double limit, int leg, TouchdownLimit legCause)
        {
            Outcome = outcome;
            Cause = cause;
            Value = value;
            Limit = limit;
            Leg = leg;
            LegCause = legCause;
        }

        public TouchdownOutcome Outcome { get; }

        /// <summary>The cause named first (<see cref="TouchdownLimit.None"/> within limits or tipped).</summary>
        public TouchdownLimit Cause { get; }

        /// <summary>
        /// The measured value of <see cref="Cause"/> (sink or horizontal speed m/s, slope rad); for a tip-over the settled tilt (rad);
        /// for a destruction the sink rate at contact (m/s).
        /// </summary>
        public double Value { get; }

        /// <summary>The limit <see cref="Value"/> broke (same unit): the leg limit, or the tip angle; NaN when none applies.</summary>
        public double Limit { get; }

        /// <summary>The 1-based leg a bottomed or overloaded stroke names (in part order); 0 when none.</summary>
        public int Leg { get; }

        /// <summary>What happened to <see cref="Leg"/>: <see cref="TouchdownLimit.LegBottomed"/> or <see cref="TouchdownLimit.LegOverloaded"/>.</summary>
        public TouchdownLimit LegCause { get; }
    }
}
