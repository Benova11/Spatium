using Spatium.Core.Math;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>Where and how an exhaust blows dust off the ground (<see cref="IVehicleEnvironment.TryGetDustGround"/>).</summary>
    public readonly struct DustGround
    {
        public DustGround(Vector3d ground, Vector3d up, float strength, float gravity, float sunlight)
        {
            Ground = ground;
            Up = up;
            Strength = strength;
            Gravity = gravity;
            Sunlight = sunlight;
        }

        /// <summary>The ground point under the nozzles, BCI, m.</summary>
        public Vector3d Ground { get; }

        /// <summary>The ground's up there, BCI unit.</summary>
        public Vector3d Up { get; }

        /// <summary>How strongly the exhaust blows dust, 0–1 (full on the ground, none from the onset height up).</summary>
        public float Strength { get; }

        /// <summary>The body's gravity at the ground, m/s².</summary>
        public float Gravity { get; }

        /// <summary>How sunlit the grains are: 0 with the Sun below the horizon, 1 in full sunlight, more seen toward the Sun (forward scattering).</summary>
        public float Sunlight { get; }
    }
}
