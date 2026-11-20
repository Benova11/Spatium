using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;

namespace Spatium.Core.Atmosphere
{
    /// <summary>
    /// The real <see cref="IAmbientConditions"/>: static pressure from the <see cref="IAtmosphereModel"/> at the position's
    /// altitude above the body's reference radius (vacuum above the atmosphere and on airless bodies).
    /// </summary>
    public sealed class AtmosphericAmbient : IAmbientConditions
    {
        readonly IBodyCatalog _catalog;
        readonly IAtmosphereModel _atmosphere;

        public AtmosphericAmbient(IBodyCatalog catalog, IAtmosphereModel atmosphere)
        {
            _catalog = catalog;
            _atmosphere = atmosphere;
        }

        public double PressureAt(BodyId referenceBody, Vector3d position, double time) =>
            _atmosphere.At(referenceBody, position.Magnitude - _catalog.Get(referenceBody).Radius).Pressure;
    }
}
