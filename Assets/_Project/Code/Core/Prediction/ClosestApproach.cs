using Spatium.Core.Orbits;

namespace Spatium.Core.Prediction
{
    /// <summary>The closest approach to a target over an arc (an immutable value). States are in the arc's reference body's BCI frame.</summary>
    public readonly struct ClosestApproach
    {
        public ClosestApproach(double time, double distance, StateVector vehicle, StateVector target)
        {
            Time = time;
            Distance = distance;
            Vehicle = vehicle;
            Target = target;
        }

        /// <summary>When, s since J2000.</summary>
        public double Time { get; }

        /// <summary>Centre-to-centre distance, m.</summary>
        public double Distance { get; }

        /// <summary>The vehicle's state then (arc body's frame).</summary>
        public StateVector Vehicle { get; }

        /// <summary>The target's state then (arc body's frame).</summary>
        public StateVector Target { get; }

        /// <summary>The vehicle relative to the target (target-centred, inertial axes).</summary>
        public StateVector Relative => Vehicle - Target;
    }
}
