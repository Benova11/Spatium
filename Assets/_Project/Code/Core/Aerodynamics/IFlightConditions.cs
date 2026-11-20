using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Aerodynamics
{
    /// <summary>
    /// The one home of the air-data formulas (air-relative velocity, Mach, dynamic pressure, angle of attack): the
    /// aerodynamics phase and the orbit reader both ask here.
    /// </summary>
    public interface IFlightConditions
    {
        /// <summary>The conditions for a centre of mass at <paramref name="position"/>/<paramref name="velocity"/> (BCI of <paramref name="body"/>) with nose attitude <paramref name="attitude"/>.</summary>
        FlightConditions For(BodyId body, Vector3d position, Vector3d velocity, QuaternionD attitude);
    }
}
