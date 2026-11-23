using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>A vehicle was destroyed (its situation is now <see cref="Situation.Destroyed"/>; its last state is kept).</summary>
    public readonly struct VehicleDestroyed
    {
        public VehicleDestroyed(double time, VehicleId vehicle, DestructionCause cause, double impactSpeed, double shieldAngle = double.NaN)
        {
            ShieldAngle = shieldAngle;
            Time = time;
            Vehicle = vehicle;
            Cause = cause;
            ImpactSpeed = impactSpeed;
        }

        public double Time { get; }
        public VehicleId Vehicle { get; }
        public DestructionCause Cause { get; }

        /// <summary>Speed relative to the surface at impact, m/s (0 when the cause is not an impact).</summary>
        public double ImpactSpeed { get; }

        /// <summary>
        /// For a part burned up in the air on a vehicle carrying a heat shield that faced away from the flow (beyond its wake angle, so its wake
        /// covered nothing): the shield's angle off the airflow at that step, rad (π apex first; the entry read-out's <c>ShieldAngle</c>) — what
        /// says it entered apex-first (UX gate B8). NaN otherwise.
        /// </summary>
        public double ShieldAngle { get; }

        /// <summary>Burned up with its heat shield off the airflow (<see cref="ShieldAngle"/> known): the capsule entered apex-first.</summary>
        public bool ApexFirst => Cause == DestructionCause.Overheated && !double.IsNaN(ShieldAngle);
    }
}
