using Spatium.Core.Bodies;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// The coasting floor about each body (part of the rails rule, <see cref="IRailsHandoff"/>): below it nothing coasts
    /// analytically — the top of the atmosphere, or <see cref="RailsSettings.SurfaceMargin"/> above the highest ground <b>in
    /// the latitude band the orbit covers</b> (brief §E Blocker 2: floor(i) = R + MaxHeightInBand(|lat| ≤ i) + margin, i the
    /// orbit's inclination to the body's equator; <see cref="OrbitLatitudeBand"/>), whichever is higher.
    /// </summary>
    public interface IRailsFloor
    {
        /// <summary>The floor radius, m from <paramref name="body"/>'s centre, for the conic through <paramref name="state"/> (BCI).</summary>
        double Radius(BodyId body, StateVector state);

        /// <summary>
        /// What the floor says about <paramref name="vehicle"/>: <see cref="WarpLimitReason.InAtmosphere"/> or
        /// <see cref="WarpLimitReason.NearSurface"/> at or below it (or descending within
        /// <see cref="RailsSettings.BoundaryTolerance"/> above it), else <see cref="WarpLimitReason.None"/>.
        /// </summary>
        WarpLimitReason Below(VehicleState vehicle);
    }
}
