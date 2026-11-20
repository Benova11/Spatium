using Spatium.Core.Bodies;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// The one place that decides each vehicle's regime (rules §11.3) and performs the handoff both ways:
    /// <see cref="Situation.Flying"/> (off rails, integrated) ↔ <see cref="Situation.Coasting"/> (on rails, analytic).
    /// The handoff itself never changes the state vector, attitude or rates — only the label — so it is exact.
    /// <para>
    /// The rule. A free vehicle may be on rails when: no ignited engine has a throttle (commanded, requested or spooled)
    /// above zero; the pilot commands no rotation and no stage; it is above its reference body's coasting floor
    /// (<see cref="FloorRadius"/>: the top of the atmosphere, or <see cref="RailsSettings.SurfaceMargin"/> above the highest
    /// ground, in the latitude band the orbit covers, of an airless body); and, only to go <i>onto</i> rails, a pointing hold (any mode with a target) is within
    /// <see cref="RailsSettings.AttitudeTolerance"/> of its target and turning slower than
    /// <see cref="RailsSettings.AngularRateTolerance"/>; and no flight program asks for its hold to be flown
    /// (<c>ControlInput.RequiresActiveControl</c>: that keeps it off rails either way). Once on rails the attitude hold is not tracked (simplification):
    /// the vehicle turns torque-free — Euler's equations with zero torque, integrated over the coast
    /// (<see cref="IReferenceFrameHandoff.Coast"/>) — so a tumbling body (debris, which has no target and may go on rails
    /// at any rate) keeps its inertial angular momentum and rotational energy; at rest it stays inertially fixed. A held vehicle
    /// (pad, landed) is on rails while no engine fires; its situation is not changed here.
    /// </para>
    /// </summary>
    public interface IRailsHandoff
    {
        /// <summary>What keeps <paramref name="vehicle"/> off rails now; <see cref="WarpLimitReason.None"/> if it may be on rails.</summary>
        WarpLimitReason Assess(VehicleState vehicle);

        /// <summary>
        /// Moves every free vehicle to the regime <see cref="Assess"/> allows and publishes <see cref="SituationChanged"/>
        /// at <paramref name="time"/> for each change.
        /// </summary>
        void Update(UniverseState universe, double time);

        /// <summary>
        /// The radius (m, from the body's centre) below which the conic through <paramref name="state"/> (BCI) does not coast
        /// analytically around <paramref name="body"/> (<see cref="IRailsFloor.Radius"/>).
        /// </summary>
        double FloorRadius(BodyId body, StateVector state);
    }
}
