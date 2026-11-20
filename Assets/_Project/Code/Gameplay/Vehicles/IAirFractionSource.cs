using Spatium.Core.Bodies;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// How much air surrounds a vehicle: the one question smoke, sound and the engine plumes ask, answered from Core's
    /// atmosphere model (the same air the simulation's flight conditions are made of).
    /// </summary>
    public interface IAirFractionSource
    {
        /// <summary>Air density over the body's sea-level density, 0..1: 1 at the datum, 0 in vacuum and on airless bodies.</summary>
        /// <param name="body">The body the vehicle is over.</param>
        /// <param name="radius">Distance from the body's centre, m.</param>
        float AirFraction(BodyId body, double radius);

        /// <summary>Static pressure over the body's sea-level pressure, 0..1: 1 at the datum, 0 in vacuum and on airless bodies.</summary>
        /// <param name="body">The body the vehicle is over.</param>
        /// <param name="radius">Distance from the body's centre, m.</param>
        float PressureFraction(BodyId body, double radius);
    }
}
