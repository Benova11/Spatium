using Spatium.Core.Bodies;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>The highest warp rate allowed now, and why (the first vehicle holding it down, the active one first).</summary>
    public readonly struct WarpLimit
    {
        public WarpLimit(double maxRate, WarpLimitReason reason, VehicleId vehicle, BodyId body)
        {
            MaxRate = maxRate;
            Reason = reason;
            Vehicle = vehicle;
            Body = body;
        }

        /// <summary>The highest rate the coordinator will run at.</summary>
        public double MaxRate { get; }

        /// <summary><see cref="WarpLimitReason.None"/> when only the ladder's top limits.</summary>
        public WarpLimitReason Reason { get; }

        /// <summary>The vehicle that limits; <see cref="VehicleId.None"/> when none does.</summary>
        public VehicleId Vehicle { get; }

        /// <summary>That vehicle's reference body (e.g. whose atmosphere); <see cref="BodyId.None"/> when none limits.</summary>
        public BodyId Body { get; }
    }
}
