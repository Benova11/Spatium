using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Spatium.Core.Simulation
{
    /// <summary>Object identity as an equality: the state walkers' identity maps (an object reachable twice is handled once).</summary>
    public sealed class ReferenceIdentity : IEqualityComparer<object>
    {
        /// <summary>The one instance (stateless).</summary>
        public static readonly ReferenceIdentity Instance = new ReferenceIdentity();

        ReferenceIdentity()
        {
        }

        public new bool Equals(object x, object y) => ReferenceEquals(x, y);

        public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
    }
}
