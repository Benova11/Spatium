using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The one way to move a site DESCENT is flying (S4 T11): redesignation (<c>Flight.DescentCommands</c>), which has already checked
    /// the reachable footprint and the floor. Everything else edits targets through <see cref="ITargetEditor"/>, which refuses then.
    /// </summary>
    public interface IDescentSiteWriter
    {
        /// <summary>Moves <paramref name="vehicle"/>'s site target to <paramref name="site"/>; false for an unknown vehicle or body or an invalid site.</summary>
        bool MoveSite(VehicleId vehicle, PlanTarget site);
    }
}
