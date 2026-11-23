using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Space;
using Spatium.Services.Rendering;

namespace Spatium.Gameplay.Sky
{
    /// <summary>
    /// The camera operator (runs after <see cref="SkyPresenter"/>): exposes for sunlight when the focus is lit and opens up in the planet's
    /// shadow. The lit fraction falls off over the last kilometres before the sun-ray grazes the surface (twilight). Over an airless
    /// body it meters on the sunlit ground under the focus (no sky adds light; the ground is what the picture is about) — but never opens
    /// up so far that ground squarely facing the Sun clips (near the terminator the flat ground is dark and the lit peaks bright: the
    /// peaks keep their detail and the flat ground falls toward black, as on film) — and sets that ground's light into the shadows as
    /// the bounce fill. A viewpoint's band (<see cref="IExposureBand"/>: the cockpit, the entry plasma) has the last say.
    /// </summary>
    public sealed class ExposureOperator : IFramePresenter
    {
        readonly ISkyRenderer _sky;
        readonly SkySettings _settings;
        readonly IExposureBand _band;
        readonly IFloatingOrigin _origin;
        readonly IBodyCatalog _bodies;
        readonly ISkyPlanet _planet;
        readonly IFocusSunlight _sunlight;
        double _exposure;
        bool _adapted;

        public ExposureOperator(ISkyRenderer sky, SkySettings settings, IExposureBand band, IFloatingOrigin origin, ISolarSystem solarSystem, ISkyPlanet planet,
            IFocusSunlight sunlight)
        {
            _sunlight = sunlight;
            _sky = sky;
            _settings = settings;
            _band = band;
            _origin = origin;
            _bodies = solarSystem.Bodies;
            _planet = planet;
        }

        public void Present(float frameSeconds)
        {
            if (_planet.Changed)
            {
                _adapted = false;
            }

            BodyId planet = _planet.Planet;
            if (planet.IsNone)
            {
                return;
            }

            Vector3d toSun = _sunlight.ToSun;
            Vector3d position = _origin.Position;
            double radius = _bodies.Get(planet).Radius;
            double lit = _sunlight.Lit;
            double sunlit = _settings.SunlitExposure;
            float bounce = 0f;
            Vector3d up = position.Normalized;
            if (_planet.Airless)
            {
                // Metered on the sunlit ground under the focus: L = ρ·E·g/π with the lunar-Lambert gain g = 2μ0/(μ0 + μ), exposed
                // so it lands on the target value: multiplier 1/(1.2·2^EV) (HDRP's fixed exposure) → EV = log2(L / (1.2·target)).
                double incidence = System.Math.Max(_settings.AirlessMeterMinimumIncidence, Vector3d.Dot(up, toSun));
                double gain = 2.0 * incidence / (incidence + _settings.AirlessMeterViewCosine);
                double ground = _settings.AirlessGroundReflectance * _settings.SunIlluminance * gain / System.Math.PI;
                double metered = System.Math.Log(ground / (1.2 * _settings.AirlessMeterTarget), 2.0);
                // The highlight floor: the brightest ground squarely facing the Sun (μ0 = 1) stays below the tonemapper's white.
                // The worst case: lunar-Lambert's gain 2μ0/(μ0 + μ) tends to 2 for a sun-facing slope seen at grazing view (μ → 0).
                double highlightGain = 2.0;
                // With the Sun low no ground faces it squarely: the brightest is the steepest slope turned to it, μ0 = sin(e + slope)
                // (S6 T9: metering a terminator for μ0 = 1 left every lit slope near black). From 10° up the floor is as before.
                double elevation = System.Math.Asin(MathD.Clamp(Vector3d.Dot(up, toSun), -1.0, 1.0));
                double steepest = System.Math.Min(1.0, System.Math.Sin(System.Math.Max(0.0, elevation + _settings.AirlessSteepestSlope * MathD.DegreesToRadians)));
                double high = MathD.Clamp01((elevation * MathD.RadiansToDegrees - 5.0) / 5.0);
                double brightest = MathD.Lerp(System.Math.Max(steepest, 0.05), 1.0, high * high * (3.0 - 2.0 * high));
                double highlight = _settings.AirlessHighlightReflectance * _settings.SunIlluminance * highlightGain * brightest / System.Math.PI;
                metered = System.Math.Max(metered, System.Math.Log(highlight / (1.2 * _settings.AirlessHighlightTarget), 2.0));
                // The meter stays on the ground under the focus at every altitude while the Sun is up there (the same sunlit
                // ground reads the same grey from orbit to the pads); only once the Sun has set under the focus — the ground
                // dark, the focus itself perhaps still sunlit high over the night side — does it blend to plain sunlight.
                double groundLit = MathD.Clamp01(1.0 + Vector3d.Dot(up, toSun) / _settings.AirlessMeterTerminatorWidth);
                sunlit = MathD.Lerp(_settings.SunlitExposure, metered, groundLit);

                // The sunlit ground is the shadows' fill: irradiance ρ·E·g × the fraction of view it fills (half on the surface;
                // aloft, the disc's sin²) — arriving from the ground on the side away from the Sun, up and toward it.
                double disc = MathD.Clamp(radius / position.Magnitude, 0.0, 1.0);
                double view = _settings.GroundBounceViewFraction * disc * disc;
                // Only sunlit ground bounces: its true incidence, not the meter's floor (over the night side there is none).
                double sunUp = System.Math.Max(0.0, Vector3d.Dot(up, toSun));
                double bounceGain = 2.0 * sunUp / (sunUp + _settings.AirlessMeterViewCosine);
                bounce = (float)(lit * _settings.AirlessGroundReflectance * _settings.SunIlluminance * bounceGain * view);
            }

            Vector3d sunAcross = toSun - up * Vector3d.Dot(toSun, up);
            Vector3d travel = (up + (sunAcross.SqrMagnitude > 1e-12 ? sunAcross.Normalized : Vector3d.Zero)).Normalized;
            _sky.SetGroundBounce(SceneSpace.ToScene(travel), bounce);

            // In an atmosphere's night the eye adapts further the lower it is (the night side seen from orbit keeps the shadow exposure).
            double altitude = position.Magnitude - radius;
            double low = MathD.Clamp01((altitude - _settings.NightLowAltitude) / System.Math.Max(1.0, _settings.NightLowAltitude));
            double shadow = _planet.Airless ? _settings.AirlessShadowExposure : MathD.Lerp(_settings.NightLowExposure, _settings.ShadowExposure, low);
            double target = MathD.Lerp(shadow, sunlit, lit);
            if (_band.Active)
            {
                target = MathD.Clamp(target, _band.Min, _band.Max);
            }

            double blend = 1.0 - System.Math.Exp(-frameSeconds / System.Math.Max(1e-3, _settings.AdaptationSeconds));
            // A new planet starts at its target; after that the eye adapts (EV may be negative on an airless night side).
            _exposure = _adapted ? MathD.Lerp(_exposure, target, blend) : target;
            _adapted = true;
            _sky.SetExposure((float)_exposure);
        }
    }
}
