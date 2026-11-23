using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The landing azimuth DESCENT holds (S6 T11): where the vehicle's +X — the stock wings' booms — should lie on the ground, so the surface
    /// power the landing leaves is designed, not an accident of the slews before it (<see cref="DescentSettings.LandingBoomFromSun"/>).
    /// </summary>
    public interface ILandingAzimuth
    {
        /// <summary>
        /// The horizontal direction (BCI, unit) at <paramref name="position"/> over <paramref name="body"/> at <paramref name="time"/> the booms
        /// should lie along; zero when the Sun stands too near the zenith to give an azimuth.
        /// </summary>
        Vector3d BoomDirection(BodyId body, Vector3d position, double time);
    }
}
