using System;
using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The assembly scope's part catalog: the session's catalog, plus a grey placeholder definition for every part id
    /// registered as missing (no modules, no nodes, its recorded dry mass, a 0.5 m × 1 m cylinder) — the Null Object that
    /// lets a craft naming a deleted part load, draw and analyse without a crash. <see cref="Parts"/> lists only real parts.
    /// </summary>
    public sealed class PlaceholderPartCatalog : IPartCatalog, IMissingParts
    {
        /// <summary>The placeholder's bounding cylinder, m.</summary>
        public const double PlaceholderRadius = 0.5, PlaceholderLength = 1.0;

        readonly IPartCatalog _catalog;
        readonly Dictionary<string, PartDefinition> _missing = new Dictionary<string, PartDefinition>(StringComparer.Ordinal);

        public PlaceholderPartCatalog(IPartCatalog catalog)
        {
            _catalog = catalog;
        }

        public IReadOnlyList<PartDefinition> Parts => _catalog.Parts;

        public PartDefinition Get(string partId) => TryGet(partId, out PartDefinition definition) ? definition : _catalog.Get(partId);

        public bool TryGet(string partId, out PartDefinition definition)
        {
            if (_catalog.TryGet(partId, out definition))
            {
                return true;
            }

            return partId != null && _missing.TryGetValue(partId, out definition);
        }

        public bool IsMissing(string partId) => partId != null && !_catalog.TryGet(partId, out _) && _missing.ContainsKey(partId);

        public void Register(string partId, double dryMass)
        {
            if (string.IsNullOrEmpty(partId) || _catalog.TryGet(partId, out _))
            {
                return;
            }

            _missing[partId] = new PartDefinition(partId, "Missing part (" + partId + ")", dryMass > 0 ? dryMass : 1.0,
                PlaceholderRadius, PlaceholderLength, Vector3d.Zero, Array.Empty<AttachNodeDefinition>(), Array.Empty<IPartModuleDefinition>());
        }
    }
}
