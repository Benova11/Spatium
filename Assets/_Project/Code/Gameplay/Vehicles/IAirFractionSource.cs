using Spatium.Core.Bodies;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// How much air surrounds a vehicle: the one question smoke and sound both ask. Interim altitude model today; the
    /// atmosphere model replaces the implementation without touching its consumers.
    /// </summary>
    public interface IAirFractionSource
    {
        /// <summary>1 at the surface of a body with an atmosphere, falling to 0 in space; 0 on airless bodies.</summary>
        /// <param name="body">The body the vehicle is over.</param>
        /// <param name="radius">Distance from the body's centre, m.</param>
        float AirFraction(BodyId body, double radius);
    }
}
