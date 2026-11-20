using Spatium.Core.Bodies;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// The coasting floor of each body (part of the rails rule, <see cref="IRailsHandoff"/>): below it nothing coasts
    /// analytically — the top of the atmosphere, or <see cref="RailsSettings.SurfaceMargin"/> above the highest ground of an
    /// airless body.
    /// </summary>
    public interface IRailsFloor
    {
        /// <summary>The floor radius about <paramref name="body"/>, m from its centre.</summary>
        double Radius(BodyId body);

        /// <summary>
        /// What the floor says about <paramref name="vehicle"/>: <see cref="WarpLimitReason.InAtmosphere"/> or
        /// <see cref="WarpLimitReason.NearSurface"/> at or below it (or descending within
        /// <see cref="RailsSettings.BoundaryTolerance"/> above it), else <see cref="WarpLimitReason.None"/>.
        /// </summary>
        WarpLimitReason Below(VehicleState vehicle);
    }
}
