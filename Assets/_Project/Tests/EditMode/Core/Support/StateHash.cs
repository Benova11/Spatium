using Spatium.Core.Simulation;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>The tests' name for Core's <see cref="UniverseStateHash"/> (the in-game missions print the same hash per leg).</summary>
    public static class StateHash
    {
        public static ulong Of(UniverseState universe) => UniverseStateHash.Of(universe);
    }
}
