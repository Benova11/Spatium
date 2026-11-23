using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Space;
using Spatium.Gameplay.Vehicles;
using Spatium.Services.Rendering;
using UnityEngine;

namespace Spatium.Gameplay.Sky
{
    /// <summary>
    /// The light the smoke and steam scatter (Sprint 6 T2; after <see cref="FocusSunlight"/>): the Sun at the focus after the air above
    /// it — reddened and dimmed low in the sky, none at night — and the sky's diffuse share (<see cref="SurfaceSunlight.InAir"/>), handed to
    /// <see cref="IEffectLighting"/>.
    /// </summary>
    public sealed class AirLightPresenter : IFramePresenter
    {
        readonly IFocusSunlight _sun;
        readonly IFloatingOrigin _origin;
        readonly IBodyCatalog _bodies;
        readonly IAirFractionSource _air;
        readonly IEffectLighting _effects;
        readonly SkySettings _settings;

        public AirLightPresenter(IFocusSunlight sun, IFloatingOrigin origin, ISolarSystem solarSystem, IAirFractionSource air, IEffectLighting effects,
            SkySettings settings)
        {
            _settings = settings;
            _sun = sun;
            _origin = origin;
            _bodies = solarSystem.Bodies;
            _air = air;
            _effects = effects;
        }

        public void Present(float frameSeconds)
        {
            BodyId body = _origin.Body;
            Vector3d position = _origin.Position;
            double radius = position.Magnitude;
            double sinElevation = Vector3d.Dot(_sun.ToSun, position / System.Math.Max(radius, 1.0));
            double pressure = body == _bodies.Root ? 0.0 : _air.PressureFraction(body, radius);
            SurfaceSunlight.InAir(sinElevation, _settings.SunIlluminance, pressure, _sun.Lit, out Vector3 sunLux, out Vector3 skyLux);
            _effects.SetAirLight(sunLux, skyLux);
        }
    }
}
