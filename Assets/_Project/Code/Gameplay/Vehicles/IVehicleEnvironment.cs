using Spatium.Core.Bodies;
using Spatium.Gameplay.Space;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// What vehicle views need to know about their surroundings: how far local space reaches, how much air there is (for
    /// smoke) and how far body-fixed content moved against the scene origin this frame. One dependency for the vehicles presenter.
    /// </summary>
    public interface IVehicleEnvironment
    {
        /// <summary>The scene origin's moves relative to the rotating body (smoke follows them).</summary>
        IOriginShift OriginShift { get; }

        /// <summary>Beyond this distance from the origin a vehicle is not drawn in local space, m.</summary>
        double LocalRange { get; }

        /// <summary>1 at the surface of a body with an atmosphere, falling to 0 in space; 0 on airless bodies.</summary>
        float AirFraction(BodyId body, double radius);
    }
}
