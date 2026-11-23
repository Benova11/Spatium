using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>The Null Object <see cref="INodeEngageTiming"/>: no engage-by is known (nothing refuses, warp stops at the ignition as before).</summary>
    public sealed class NullNodeEngageTiming : INodeEngageTiming
    {
        public static readonly NullNodeEngageTiming Instance = new NullNodeEngageTiming();

        public NodeEngage Engage(VehicleId vehicle, int nodeIndex) => NodeEngage.Unknown;
    }
}
