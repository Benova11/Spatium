using Spatium.Core.Structure;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// A part's connection to its parent failed (structure; later heat, impact): the vehicle split there. For a structural
    /// failure, the load component that exceeded its limit, the load and the limit (N or N·m).
    /// </summary>
    public readonly struct PartBroken
    {
        public PartBroken(double time, VehicleId vehicle, int partInstanceId, LoadComponent component, double load, double limit)
        {
            Time = time;
            Vehicle = vehicle;
            PartInstanceId = partInstanceId;
            Component = component;
            Load = load;
            Limit = limit;
        }

        public double Time { get; }

        /// <summary>The vehicle that broke (it keeps its id on the side with the controlling command module).</summary>
        public VehicleId Vehicle { get; }

        /// <summary>The child-side part of the failed connection.</summary>
        public int PartInstanceId { get; }

        /// <summary>The load component that exceeded its limit.</summary>
        public LoadComponent Component { get; }

        /// <summary>The load at failure, N or N·m.</summary>
        public double Load { get; }

        /// <summary>The connection's limit for <see cref="Component"/>, N or N·m.</summary>
        public double Limit { get; }
    }
}
