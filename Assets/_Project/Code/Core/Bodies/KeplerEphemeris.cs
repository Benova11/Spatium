using Spatium.Core.Orbits;

namespace Spatium.Core.Bodies
{
    /// <summary>
    /// Bodies on fixed Kepler orbits about their parents (mean elements, no perturbations). Each relative orbit
    /// uses μ_parent + μ_body (the two-body relative motion), which is what makes the Moon's period come out
    /// at the sidereal month. Positions between bodies are summed along the hierarchy through the nearest
    /// common ancestor, so the Moon relative to the Earth never passes through heliocentric magnitudes.
    /// </summary>
    public sealed class KeplerEphemeris : IEphemeris
    {
        readonly IBodyCatalog _catalog;
        readonly IOrbitMath _orbitMath;

        public KeplerEphemeris(IBodyCatalog catalog, IOrbitMath orbitMath)
        {
            _catalog = catalog;
            _orbitMath = orbitMath;
        }

        public StateVector StateRelativeToParent(BodyId body, double time)
        {
            CelestialBodyDefinition definition = _catalog.Get(body);
            if (definition.IsRoot)
            {
                return StateVector.Zero;
            }

            double mu = _catalog.Get(definition.Parent).GravitationalParameter + definition.GravitationalParameter;
            return _orbitMath.StateFromElements(definition.Orbit, mu, time);
        }

        public StateVector StateRelativeTo(BodyId body, BodyId origin, double time)
        {
            BodyId a = body;
            BodyId b = origin;
            int depthA = Depth(a);
            int depthB = Depth(b);
            StateVector sum = StateVector.Zero;

            while (depthA > depthB)
            {
                sum = sum + StateRelativeToParent(a, time);
                a = _catalog.Get(a).Parent;
                depthA--;
            }

            while (depthB > depthA)
            {
                sum = sum - StateRelativeToParent(b, time);
                b = _catalog.Get(b).Parent;
                depthB--;
            }

            while (a != b)
            {
                sum = sum + StateRelativeToParent(a, time) - StateRelativeToParent(b, time);
                a = _catalog.Get(a).Parent;
                b = _catalog.Get(b).Parent;
            }

            return sum;
        }

        int Depth(BodyId id)
        {
            int depth = 0;
            for (CelestialBodyDefinition body = _catalog.Get(id); !body.IsRoot; body = _catalog.Get(body.Parent))
            {
                depth++;
            }

            return depth;
        }
    }
}
