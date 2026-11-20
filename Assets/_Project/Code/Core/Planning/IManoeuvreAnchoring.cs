using Spatium.Core.Prediction;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// Where a node at a given time sits on a vehicle's path (brief §B): predicts the vehicle from now through
    /// <paramref name="plan"/>'s nodes earlier than the time and reads the pre-burn state there. The editor anchors adds and
    /// moves with it; the map's gizmo reads its basis. Keeps its own cached prediction (prefix reuse while a node is dragged).
    /// </summary>
    public interface IManoeuvreAnchoring
    {
        /// <summary>
        /// The anchor at <paramref name="time"/> for <paramref name="vehicle"/> flying <paramref name="plan"/> (nodes at or
        /// after <paramref name="time"/> are ignored). False when the vehicle has no trajectory (landed, held, destroyed), the
        /// time is before now, or the path ends before it.
        /// </summary>
        bool TryAnchor(VehicleId vehicle, FlightPlan plan, double time, PredictionPrecision precision, out ManoeuvreAnchor anchor);
    }
}
