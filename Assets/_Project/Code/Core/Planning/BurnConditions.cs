namespace Spatium.Core.Planning
{
    /// <summary>
    /// The conditions a node's burn is estimated under (an immutable value): the throttle limit, an optional acceleration
    /// limit, the Δv earlier nodes of the plan spend first, and the pre-burn orbit at the node (for Robbins' loss and the
    /// burn's share of the period — take them from <see cref="ManoeuvreAnchor"/>).
    /// </summary>
    public readonly struct BurnConditions
    {
        /// <param name="throttle">Throttle limit θ, (0, 1].</param>
        /// <param name="accelerationLimit">g-limit a_max, m/s²; +∞ for none.</param>
        /// <param name="deltaVBefore">Δv spent by earlier nodes before this burn, m/s (their propellant is gone).</param>
        /// <param name="angularRate">The pre-burn orbital angular rate n at the node, rad/s.</param>
        /// <param name="period">The pre-burn period, s (+∞ when open).</param>
        public BurnConditions(double throttle, double accelerationLimit, double deltaVBefore, double angularRate, double period)
        {
            Throttle = throttle;
            AccelerationLimit = accelerationLimit;
            DeltaVBefore = deltaVBefore;
            AngularRate = angularRate;
            Period = period;
        }

        /// <summary>Full throttle, no g-limit, nothing spent before, at <paramref name="anchor"/>'s orbit.</summary>
        public static BurnConditions At(in ManoeuvreAnchor anchor) =>
            new BurnConditions(1.0, double.PositiveInfinity, 0.0, anchor.AngularRate, anchor.Period);

        public double Throttle { get; }

        public double AccelerationLimit { get; }

        public double DeltaVBefore { get; }

        public double AngularRate { get; }

        public double Period { get; }

        /// <summary>These conditions with <paramref name="throttle"/>, <paramref name="accelerationLimit"/> and <paramref name="deltaVBefore"/>.</summary>
        public BurnConditions With(double throttle, double accelerationLimit, double deltaVBefore) =>
            new BurnConditions(throttle, accelerationLimit, deltaVBefore, AngularRate, Period);
    }
}
