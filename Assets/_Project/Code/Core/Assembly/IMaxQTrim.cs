using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The max-Q reference case (<see cref="ReferenceLoadCases.MaxQ"/>): the aerodynamic forces on the lift-off mass state,
    /// the lift-off engines at full thrust at the case's static pressure, and the gimbal deflection that holds attitude (the
    /// pitch moment about the CoM nulled, as the flight's attitude control would), clamped to the gimbal range.
    /// </summary>
    public interface IMaxQTrim
    {
        /// <summary>The case on <paramref name="liftOff"/> (placements of <paramref name="geometryVersion"/>), its engines those of activation <paramref name="liftOffStage"/>.</summary>
        MaxQState Solve(VehicleState liftOff, int geometryVersion, int liftOffStage);
    }
}
