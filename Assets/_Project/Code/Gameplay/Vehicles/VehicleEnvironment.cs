using Spatium.Core.Bodies;
using Spatium.Gameplay.Space;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// What vehicle effects need to know about their surroundings: how much air there is (for smoke) and
    /// whether the scene origin re-anchored this frame. One dependency for the vehicles presenter.
    /// </summary>
    public sealed class VehicleEnvironment
    {
        /// <summary>Scale height used to thin smoke with altitude until the atmosphere model lands (M2), metres.</summary>
        const double SmokeScaleHeight = 8500.0;

        readonly IBodyCatalog _bodies;

        public VehicleEnvironment(IBodyCatalog bodies, IOriginShift originShift)
        {
            _bodies = bodies;
            OriginShift = originShift;
        }

        public IOriginShift OriginShift { get; }

        /// <summary>1 at the surface of a body with an atmosphere, falling to 0 at its top; 0 on airless bodies.</summary>
        public float AirFraction(BodyId body, double radius)
        {
            CelestialBodyDefinition definition = _bodies.Get(body);
            if (!definition.Atmosphere.HasAtmosphere)
            {
                return 0f;
            }

            double altitude = radius - definition.Radius;
            if (altitude >= definition.Atmosphere.Height * 0.5)
            {
                return 0f;
            }

            return Mathf.Clamp01((float)System.Math.Exp(-altitude / SmokeScaleHeight));
        }
    }
}
