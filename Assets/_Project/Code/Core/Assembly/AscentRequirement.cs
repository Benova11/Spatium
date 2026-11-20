using Spatium.Core.Bodies;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The Δv an ascent to a circular orbit asks of the vehicle's stages as the assembly screen figures them (pure function):
    /// the circular speed at the target altitude, less the launch site's rotation along the launch azimuth, plus the gravity,
    /// steering and drag losses. Back-pressure is not in it: the stages that fly through the air carry their own
    /// (<see cref="StageConditionKind.Ascent"/>).
    /// <para>Δv = √(μ / (R + h)) − (2πR / T) · cos φ · sin A + losses, with μ, R, T (sidereal) the launch body's, φ the site's
    /// latitude, A the azimuth (due east = 90°) and h the target altitude.</para>
    /// </summary>
    public static class AscentRequirement
    {
        /// <summary>The ascent's Δv to a circular orbit of altitude <paramref name="altitude"/> (m), m/s.</summary>
        public static double ToCircularOrbit(CelestialBodyDefinition body, double latitude, double azimuth, double altitude, double losses)
        {
            double circular = System.Math.Sqrt(body.GravitationalParameter / (body.Radius + altitude));
            return circular - RotationCredit(body, latitude, azimuth) + losses;
        }

        /// <summary>What the body's rotation gives a launch from latitude <paramref name="latitude"/> along <paramref name="azimuth"/> (rad), m/s.</summary>
        public static double RotationCredit(CelestialBodyDefinition body, double latitude, double azimuth) =>
            2 * System.Math.PI * body.Radius / body.SiderealRotationPeriod * System.Math.Cos(latitude) * System.Math.Sin(azimuth);
    }
}
