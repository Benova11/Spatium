using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// DESCENT's site frame (<see cref="DescentSiteGeometry"/>; brief §D, frame: the site turning with the body, surface-relative
    /// velocity v_s = v − ω × r): where the site and the gates are at a time, the approach direction, APPROACH's arrival time and
    /// the ranges the status line and the report give. Pure; inertial vectors in the body's BCI frame.
    /// </summary>
    public interface IDescentSiteGeometry
    {
        /// <summary>The site's inertial position at <paramref name="time"/> (on the terrain), m.</summary>
        Vector3d SitePosition(in DescentMemory memory, double time);

        /// <summary>The gate's inertial position and velocity at <paramref name="time"/> (it turns with the body).</summary>
        void GateState(in DescentMemory memory, DescentGate gate, double time, out Vector3d position, out Vector3d velocity);

        /// <summary>The high gate at <paramref name="arrival"/> as BRAKING flies to it.</summary>
        BrakingGate HighGate(in DescentMemory memory, double arrival);

        /// <summary>The ground track's direction at the site (orbit normal × site up), level, body-fixed unit.</summary>
        Vector3d ApproachDirection(StateVector state, in DescentMemory memory, double time);

        /// <summary>
        /// The approach direction for an entry below the high gate (re-engaging after a take-over): level, body-fixed unit, from the
        /// point below the vehicle toward the site; with the site below the vehicle, along the horizontal surface velocity.
        /// </summary>
        Vector3d EntryDirection(IVehicleReader vehicle, in DescentMemory memory, double time);

        /// <summary>
        /// APPROACH's arrival time at the low gate from <paramref name="state"/>: the shorter of the constant-deceleration estimates on
        /// the horizontal and the vertical, at least <see cref="DescentSettings.MinimumTimeToGo"/>, s.
        /// </summary>
        double ApproachTimeToGo(StateVector state, in DescentMemory memory, double now);

        /// <summary>The straight-line distance from the vehicle to the site, m (NaN before the program has run).</summary>
        double SiteRange(IVehicleReader vehicle, in DescentMemory memory, double time);

        /// <summary>The horizontal distance from the site to the point below the vehicle, m.</summary>
        double SiteDistance(IVehicleReader vehicle, in DescentMemory memory, double time);

        /// <summary>The vehicle's surface-relative velocity v − ω × r, m/s, and its local up (unit).</summary>
        Vector3d SurfaceVelocity(IVehicleReader vehicle, out Vector3d up);
    }
}
