using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Sky;
using Spatium.Gameplay.Space;
using UnityEngine;

namespace Spatium.Gameplay.Cockpit
{
    /// <summary>
    /// The cabin's bounce light (return UX §11.4; the honest cheap fill HDRP's real-time lighting lacks inside a moving vehicle): the
    /// direct sunlight and the planet's light come in through the windows and HDRP draws them with real shadows; what the room then
    /// reflects is one fill light inside each window whose flux is the cabin's reflectance × what enters that window —
    /// <list type="bullet">
    /// <item>the Sun: E·τ·max(0, n·L)·A, E the Sun's illuminance (<see cref="SkySettings"/>), zero in the planet's shadow (a twilight
    /// band at its edge);</item>
    /// <item>the planet (earthshine): its lit disc at luminance p·E/π (p its geometric albedo) over the solid angle it fills, times the
    /// lit share of the disc the window sees and its cosine to the window;</item>
    /// <item>the sky, low in an atmosphere: a bright dome of a tenth of the sunlight.</item>
    /// </list>
    /// Warm for sunlight, blue for the planet's light. Runs while the interior is shown.
    /// </summary>
    public sealed class CockpitDaylightPresenter : IFramePresenter
    {
        static readonly Color SunColour = new Color(1f, 0.96f, 0.9f);
        static readonly Color PlanetColour = new Color(0.72f, 0.84f, 1f);

        readonly ICockpitInterior _interior;
        readonly IFloatingOrigin _origin;
        readonly IBodyCatalog _bodies;
        readonly IBodyPresentationCatalog _presentation;
        readonly SkySettings _sky;
        readonly CockpitSettings _settings;

        public CockpitDaylightPresenter(ICockpitInterior interior, IFloatingOrigin origin, ISolarSystem solarSystem, IBodyPresentationCatalog presentation,
            SkySettings sky, CockpitSettings settings)
        {
            _interior = interior;
            _origin = origin;
            _bodies = solarSystem.Bodies;
            _presentation = presentation;
            _sky = sky;
            _settings = settings;
        }

        public void Present(float frameSeconds)
        {
            if (!_interior.Shown)
            {
                return;
            }

            BodyId body = _origin.Body;
            Vector3d position = _origin.Position;
            double r = position.Magnitude;
            double radius = _bodies.Get(body).Radius;
            Vector3d toSun = _origin.OffsetTo(_bodies.Root, Vector3d.Zero).Normalized;
            Vector3d up = position / r;
            double along = Vector3d.Dot(position, toSun);
            double clearance = along >= 0 || body == _bodies.Root ? double.MaxValue : (position - toSun * along).Magnitude - radius;
            double lit = MathD.Clamp01((clearance + _sky.TwilightDepth) / (2.0 * _sky.TwilightDepth));
            double sun = _sky.SunIlluminance * lit;

            // The planet's disc: its solid angle, the lit share of it seen from here, its luminance.
            double sinRadius = MathD.Clamp(radius / r, 0.0, 1.0);
            double solidAngle = 2.0 * System.Math.PI * (1.0 - System.Math.Sqrt(1.0 - sinRadius * sinRadius));
            double litShare = 0.5 * (1.0 + Vector3d.Dot(up, toSun));
            var profile = _presentation.Get(body).SkyProfile;
            double planet = profile.GeometricAlbedo * _sky.SunIlluminance / System.Math.PI * litShare;
            double altitude = r - radius;
            double sky = profile.AirDensity > 0f && altitude < 40000.0
                ? 0.1 * _sky.SunIlluminance / System.Math.PI * System.Math.Sqrt(System.Math.Max(0.0, Vector3d.Dot(up, toSun))) * (1.0 - altitude / 40000.0)
                : 0.0;

            Vector3 sunScene = SceneSpace.ToScene(toSun);
            Vector3 downScene = -SceneSpace.ToScene(up);
            CockpitInteriorView view = _interior.View;
            float keep = _settings.CabinReflectance * _settings.WindowTransmittance;
            for (int i = 0; i < view.WindowCount; i++)
            {
                Vector3 outward = -view.WindowInward(i);
                float area = view.WindowArea(i);
                float sunFlux = (float)(sun * Mathf.Max(0f, Vector3.Dot(outward, sunScene))) * area;
                // The planet fills up to a hemisphere below; its cosine to the window, capped at the hemisphere's π.
                float down = Mathf.Max(0f, Vector3.Dot(outward, downScene));
                float planetFlux = (float)(planet * System.Math.Min(System.Math.PI, solidAngle * (0.35 + 0.65 * down)) * down) * area;
                float skyFlux = (float)(sky * System.Math.PI * 0.5 * (1.0 - down)) * area;
                float total = sunFlux + planetFlux + skyFlux;
                Color colour = total > 0f ? (SunColour * (sunFlux + skyFlux) + PlanetColour * planetFlux) / total : SunColour;
                view.SetWindowFill(i, colour, keep * total);
            }
        }
    }
}
