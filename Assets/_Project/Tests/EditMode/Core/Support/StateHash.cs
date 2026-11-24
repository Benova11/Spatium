using System.Collections.Generic;
using Spatium.Core.Simulation;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>
    /// The tests' continuity hash: Core's <see cref="StateHasher"/> over the whole state graph (the in-game missions print the same hash
    /// per leg) — of the universe state, or of the restore's roots (the universe and the control inputs).
    /// </summary>
    public static class StateHash
    {
        static readonly IStateHasher Hasher = new StateHasher(new StateShape());

        public static ulong Of(UniverseState universe) => Hasher.Hash(universe);

        public static ulong Of(IReadOnlyList<object> roots) => Hasher.Hash(roots);
    }
}
