using Spatium.Core.Bodies;
using Spatium.Gameplay.Space;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// What vehicle views need to know about their surroundings: how far local space reaches, how much air there is (for
    /// smoke) and whether the scene origin re-anchored this frame. One dependency for the vehicles presenter.
    /// </summary>
    public sealed class VehicleEnvironment : IAirFractionSource
    {
        readonly IBodyCatalog _bodies;
        readonly ScenePresentationSettings _settings;

        public VehicleEnvironment(IBodyCatalog bodies, IOriginShift originShift, ScenePresentationSettings settings)
        {
            _bodies = bodies;
            _settings = settings;
            OriginShift = originShift;
        }

        public IOriginShift OriginShift { get; }

        /// <summary>Beyond this distance from the origin a vehicle is not drawn in local space, m.</summary>
        public double LocalRange => _settings.VehicleRange;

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

            return Mathf.Clamp01((float)System.Math.Exp(-altitude / _settings.SmokeScaleHeight));
        }
    }
}
