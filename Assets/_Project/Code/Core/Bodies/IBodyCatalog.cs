using System.Collections.Generic;

namespace Spatium.Core.Bodies
{
    /// <summary>The validated set of celestial bodies, in a deterministic parents-before-children order.</summary>
    public interface IBodyCatalog
    {
        /// <summary>Every body, parents before children (root first); siblings in authoring order.</summary>
        IReadOnlyList<CelestialBodyDefinition> Bodies { get; }

        /// <summary>The root body (the one without a parent).</summary>
        BodyId Root { get; }

        /// <summary>The body with this id; throws <see cref="KeyNotFoundException"/> for an unknown id.</summary>
        CelestialBodyDefinition Get(BodyId id);

        /// <summary>True when the catalog holds a body with this id.</summary>
        bool Contains(BodyId id);

        /// <summary>The bodies orbiting <paramref name="id"/> directly, in catalog order.</summary>
        IReadOnlyList<BodyId> ChildrenOf(BodyId id);
    }
}
