using Spatium.Core.Bodies;

namespace Spatium.Core.Atmosphere
{
    /// <summary>No air anywhere (Null Object: free-space and loop tests).</summary>
    public sealed class VacuumAtmosphere : IAtmosphereModel
    {
        public AtmosphereSample At(BodyId body, double altitude) => AtmosphereSample.Vacuum;
    }
}
