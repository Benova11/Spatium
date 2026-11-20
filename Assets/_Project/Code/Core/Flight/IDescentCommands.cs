using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// DESCENT's commands and footprint read-out (brief §D APPROACH, UX §7.3 "Reachable footprint", §7.5 redesignation): the site
    /// moves within the reachable footprint while the program is in APPROACH above the floor; the move edits the vehicle's target
    /// (saved state), which the program follows.
    /// </summary>
    public interface IDescentCommands
    {
        /// <summary>
        /// The reachable footprint's half-width now, m (the map's dashed ellipse, as a circle): min(the redesignation limit,
        /// a_spare·t_go²/6) — with a_spare = (1 − throttle)·F/m the thrust left, a shift Δ of the target changes the law's
        /// acceleration by 6Δ/t_go² — in APPROACH above the floor; 0 otherwise.
        /// </summary>
        double ReachableRange(VehicleId vehicle);

        /// <summary>Moves <paramref name="vehicle"/>'s site <paramref name="downrange"/> m along the approach and <paramref name="crossrange"/> m to its left.</summary>
        RedesignationResult Redesignate(VehicleId vehicle, double downrange, double crossrange);
    }
}
