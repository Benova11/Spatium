using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// DESCENT's PDI prediction (<see cref="PdiPredictor"/>; brief §D "PDI rule": the program owns the PDI timing): when braking at
    /// the nominal throttle from a point of the coast meets the high gate, the braking solution at a state, and — with no site set —
    /// the site it picks on the ground track (UX §7.4).
    /// </summary>
    public interface IPdiPredictor
    {
        /// <summary>
        /// The PDI time: the first instant along the coast, from <paramref name="from"/> s on, at which the braking solution's
        /// downrange miss crosses from + (short) to ≤ 0; NaN when none within the scan's reach (one orbit).
        /// </summary>
        double Predict(IVehicleReader vehicle, in DescentMemory memory, double now, double from);

        /// <summary>
        /// A braking solution converged at <paramref name="state"/> (no thrust yet; the gate taken at the arrival the solution
        /// predicts, refined once) and its downrange miss (m).
        /// </summary>
        PoweredGuidanceMemory SolveAt(BodyId body, StateVector state, double time, Vector3d sensed, in DescentMemory memory, in BurnStage stage,
            PoweredGuidanceMemory warm, out double miss);

        /// <summary>No site set (UX §7.4): the point on the ground track a braking half-time past periapsis.</summary>
        GeodeticCoordinate SiteOnTrack(IVehicleReader vehicle, double now);
    }
}
