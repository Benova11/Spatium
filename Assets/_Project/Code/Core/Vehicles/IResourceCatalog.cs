using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>Every resource the session knows.</summary>
    public interface IResourceCatalog
    {
        IReadOnlyList<ResourceDefinition> Resources { get; }

        /// <summary>The definition of <paramref name="id"/>; throws if unknown.</summary>
        ResourceDefinition Get(ResourceId id);

        bool TryGet(ResourceId id, out ResourceDefinition definition);
    }
}
