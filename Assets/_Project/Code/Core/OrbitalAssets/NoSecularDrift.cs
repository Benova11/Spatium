using Spatium.Core.Bodies;
using Spatium.Core.Orbits;

namespace Spatium.Core.OrbitalAssets
{
    /// <summary>The Null Object <see cref="ISecularDrift"/>: pure two-body motion, the same orbit a vehicle on rails follows.</summary>
    public sealed class NoSecularDrift : ISecularDrift
    {
        public SecularRates RatesOf(CelestialBodyDefinition body, OrbitalElements elements) => SecularRates.None;
    }
}
