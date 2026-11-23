using System.Collections.Generic;
using Spatium.Core.Comms;
using Spatium.Core.Prediction;
using Spatium.Core.VehicleSystems;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// The shadow and LOS spans along the map's paths (UX living-vehicle §3), Core's <see cref="IPathSystemsSpans"/> cached per prediction: the plan
    /// (the current path, then the planned patches) and the unburnt current path. Times are absolute; a closed orbit's spans cover the coming
    /// revolution and a half (<see cref="NextVisit"/> maps a drawn point's time onto it).
    /// </summary>
    public interface IMapSystemsSpans
    {
        /// <summary>The plan's spans (shadow and LOS), in time order per kind.</summary>
        IReadOnlyList<SystemsSpan> Plan { get; }

        /// <summary>The unburnt current path's spans (empty without a node).</summary>
        IReadOnlyList<SystemsSpan> Unburnt { get; }

        /// <summary>Changes whenever the spans are searched again.</summary>
        int Version { get; }

        /// <summary>A closed orbit patch's revolution, s (the map draws one revolution from its start); +∞ for any other patch.</summary>
        double Revolution(in TrajectoryPatch patch);

        /// <summary>Where the map's state comes from now (brief §4).</summary>
        StateSource Source { get; }

        /// <summary>
        /// The time the vehicle next passes the point sampled at <paramref name="sampledTime"/>: the time itself, or on a closed orbit of
        /// <paramref name="revolution"/> s (<see cref="Revolution"/>), that time plus whole revolutions until it is not before now.
        /// </summary>
        double NextVisit(double revolution, double sampledTime);

        /// <summary>The plan's span of <paramref name="kind"/> holding <paramref name="time"/>; false when none.</summary>
        bool TryGetPlanSpan(SystemsSpanKind kind, double time, out SystemsSpan span);
    }
}
