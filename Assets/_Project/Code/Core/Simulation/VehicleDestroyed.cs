using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>A vehicle was destroyed (its situation is now <see cref="Situation.Destroyed"/>; its last state is kept).</summary>
    public readonly struct VehicleDestroyed
    {
        public VehicleDestroyed(double time, VehicleId vehicle, DestructionCause cause, double impactSpeed)
        {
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
    }
}
