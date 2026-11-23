using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Power;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// The reference <see cref="ISunlight"/>: for every body B but the root (the Sun), the point is in B's shadow when it lies behind B
    /// along the Sun line, (r − p_B)·ŝ_B &lt; 0, within B's radius of that line, ŝ_B the unit vector from B to the Sun (Vallado 4th ed.
    /// §5.3 SHADOW, cylindrical). Body positions from the ephemeris (bodies on rails). The flux and the Sun's direction are taken from the
    /// reference body's centre, so they are constant around an orbit (the brief's "ŝ constant within a segment").
    /// </summary>
    public sealed class Sunlight : ISunlight
    {
        readonly IBodyCatalog _catalog;
        readonly IEphemeris _ephemeris;
        readonly PowerSettings _settings;

        public Sunlight(IBodyCatalog catalog, IEphemeris ephemeris, PowerSettings settings)
        {
            _catalog = catalog;
            _ephemeris = ephemeris;
            _settings = settings;
        }

        public SunState At(BodyId body, Vector3d position, double time)
        {
            BodyId root = _catalog.Root;
            Vector3d sun = body == root ? Vector3d.Zero : _ephemeris.StateRelativeTo(root, body, time).Position;
            // Flux and direction from the reference body's centre (constant around an orbit: the vehicle's parallax is ≤ 4e-5 rad and 9e-5 of
            // the flux in LEO, ≤ 2.6e-3 rad and 0.5 % on a translunar coast, stated); the shadow from the vehicle's own position.
            double distance = sun.Magnitude;
            Vector3d direction = distance > 0 ? sun / distance : Vector3d.UnitX;
            double flux = _settings.FluxAt(distance);
            var bodies = _catalog.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                CelestialBodyDefinition b = bodies[i];
                if (b.IsRoot)
                {
                    continue;
                }

                Vector3d centre = b.Id == body ? Vector3d.Zero : _ephemeris.StateRelativeTo(b.Id, body, time).Position;
                Vector3d axis = (sun - centre).Normalized;
                Vector3d d = position - centre;
                double along = Vector3d.Dot(d, axis);
                if (along < 0 && (d - axis * along).SqrMagnitude < b.Radius * b.Radius)
                {
                    return new SunState(false, b.Id, direction, flux);
                }
            }

            return new SunState(true, BodyId.None, direction, flux);
        }
    }
}
