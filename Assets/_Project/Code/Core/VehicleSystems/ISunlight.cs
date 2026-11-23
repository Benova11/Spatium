using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// The Sun as a vehicle sees it (M6 brief §1): a sharp cylindrical shadow behind every body but the Sun (the cylinder edge sits
    /// mid-penumbra: &lt; 0.2 % of an orbit's energy; no refraction), the direction to the Sun, and the flux S = 1,361 (1 AU/r)² W/m².
    /// </summary>
    public interface ISunlight
    {
        /// <summary>Sunlight at <paramref name="position"/> (BCI of <paramref name="body"/>) at <paramref name="time"/>.</summary>
        SunState At(BodyId body, Vector3d position, double time);
    }

    /// <summary>What a point sees of the Sun.</summary>
    public readonly struct SunState
    {
        public SunState(bool sunlit, BodyId shadowBody, Vector3d direction, double flux)
        {
            Sunlit = sunlit;
            ShadowBody = shadowBody;
            Direction = direction;
            Flux = flux;
        }

        public bool Sunlit { get; }

        /// <summary>The body casting the shadow (<see cref="BodyId.None"/> when sunlit).</summary>
        public BodyId ShadowBody { get; }

        /// <summary>Unit vector to the Sun, inertial axes.</summary>
        public Vector3d Direction { get; }

        /// <summary>Solar flux, W/m² (also given in shadow: what returns at sunrise).</summary>
        public double Flux { get; }
    }
}
