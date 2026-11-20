using System;
using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>A lookup over part definitions (keyed lookups only; never iterated by key in a step).</summary>
    public sealed class PartCatalog : IPartCatalog
    {
        readonly PartDefinition[] _parts;
        readonly Dictionary<string, PartDefinition> _byId = new Dictionary<string, PartDefinition>(StringComparer.Ordinal);

        public PartCatalog(IReadOnlyList<PartDefinition> parts)
        {
            _parts = new PartDefinition[parts.Count];
            for (int i = 0; i < parts.Count; i++)
            {
                PartDefinition p = parts[i];
                if (_byId.ContainsKey(p.Id))
                {
                    throw new ArgumentException($"Duplicate part id '{p.Id}'.", nameof(parts));
                }

                _byId.Add(p.Id, p);
                _parts[i] = p;
            }
        }

        public IReadOnlyList<PartDefinition> Parts => _parts;

        public PartDefinition Get(string partId) =>
            partId != null && _byId.TryGetValue(partId, out PartDefinition p) ? p : throw new KeyNotFoundException($"Unknown part '{partId}'.");

        public bool TryGet(string partId, out PartDefinition definition)
        {
            if (partId == null)
            {
                definition = null;
                return false;
            }

            return _byId.TryGetValue(partId, out definition);
        }
    }
}
