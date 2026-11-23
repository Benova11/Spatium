using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Space;

namespace Spatium.Gameplay.Sky
{
    /// <summary>The Sun as the focus sees it this frame, read-only: one home for the direction and the planet's shadow (rules §9).</summary>
    public interface IFocusSunlight
    {
        /// <summary>Unit direction from the focus to the Sun, Core axes.</summary>
        Vector3d ToSun { get; }

        /// <summary>
        /// How much of the Sun the focus sees, 0 (in the planet's shadow) … 1: the sun-ray's clearance above the origin body's surface over
        /// the twilight band (<see cref="SkySettings.TwilightDepth"/>; over an airless body, the Sun's disc setting behind the limb).
        /// </summary>
        double Lit { get; }

        /// <summary>The Sun's illuminance on a surface square to it at the focus, lux (above the air; in shadow, 0).</summary>
        double Illuminance { get; }
    }

    /// <inheritdoc cref="IFocusSunlight"/>
    public sealed class FocusSunlight : IFramePresenter, IFocusSunlight
    {
        readonly IFloatingOrigin _origin;
        readonly IBodyCatalog _bodies;
        readonly SkySettings _settings;

        public FocusSunlight(IFloatingOrigin origin, ISolarSystem solarSystem, SkySettings settings)
        {
            _origin = origin;
            _bodies = solarSystem.Bodies;
            _settings = settings;
        }

        public Vector3d ToSun { get; private set; } = Vector3d.UnitZ;

        public double Lit { get; private set; } = 1.0;

        public double Illuminance => _settings.SunIlluminance * Lit;

        public void Present(float frameSeconds)
        {
            BodyId body = _origin.Body;
            Vector3d sunOffset = _origin.OffsetTo(_bodies.Root, Vector3d.Zero);
            double sunDistance = sunOffset.Magnitude;
            Vector3d toSun = sunOffset.Normalized;
            Vector3d position = _origin.Position;
            double along = Vector3d.Dot(position, toSun);
            // The light source never shadows itself: only a body between the focus and the Sun does.
            double clearance = along >= 0 || body == _bodies.Root ? double.MaxValue : (position - toSun * along).Magnitude - _bodies.Get(body).Radius;
            ToSun = toSun;
            // An atmosphere's twilight spreads the shadow edge over tens of kilometres; an airless body's edge is only the Sun's own
            // disc setting behind its limb — its angular radius times the distance to the limb (a kilometre from 15 km up, metres on
            // the ground). The twilight band there kept a focus whose Sun stood plainly above the Moon's horizon "half lit" (S6 T9: the
            // exposure opened five stops and blew every lit slope at the terminator to white).
            double depth = _settings.TwilightDepth;
            if (body != _bodies.Root && !_bodies.Get(body).Atmosphere.HasAtmosphere)
            {
                double radius = _bodies.Get(body).Radius;
                double altitude = System.Math.Max(1.0, position.Magnitude - radius);
                double sunAngularRadius = _bodies.Get(_bodies.Root).Radius / System.Math.Max(1.0, sunDistance);
                depth = System.Math.Max(1.0, sunAngularRadius * System.Math.Sqrt(2.0 * radius * altitude));
            }

            Lit = MathD.Clamp01((clearance + depth) / (2.0 * depth));
        }
    }
}
