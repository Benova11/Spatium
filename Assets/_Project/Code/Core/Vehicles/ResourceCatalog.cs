using System;
using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>A lookup over resource definitions (lookups only; never iterated by key in a step).</summary>
    public sealed class ResourceCatalog : IResourceCatalog
    {
        readonly ResourceDefinition[] _resources;
        readonly Dictionary<ResourceId, ResourceDefinition> _byId = new Dictionary<ResourceId, ResourceDefinition>();

        public ResourceCatalog(IReadOnlyList<ResourceDefinition> resources)
        {
            _resources = new ResourceDefinition[resources.Count];
            for (int i = 0; i < resources.Count; i++)
            {
                ResourceDefinition r = resources[i];
                if (_byId.ContainsKey(r.Id))
                {
                    throw new ArgumentException($"Duplicate resource id '{r.Id}'.", nameof(resources));
                }

                _byId.Add(r.Id, r);
                _resources[i] = r;
            }
        }

        public IReadOnlyList<ResourceDefinition> Resources => _resources;

        public ResourceDefinition Get(ResourceId id) =>
            _byId.TryGetValue(id, out ResourceDefinition r) ? r : throw new KeyNotFoundException($"Unknown resource '{id}'.");

        public bool TryGet(ResourceId id, out ResourceDefinition definition) => _byId.TryGetValue(id, out definition);
    }
}
