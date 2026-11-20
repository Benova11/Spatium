using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>The reference <see cref="IAdapterQuery"/>: catalog parts with stack nodes of both diameters.</summary>
    public sealed class AdapterQuery : IAdapterQuery
    {
        readonly IPartCatalog _parts;
        readonly NodeKindTable _kinds;
        readonly AssemblySettings _settings;

        public AdapterQuery(IPartCatalog parts, NodeKindTable kinds, AssemblySettings settings)
        {
            _parts = parts;
            _kinds = kinds;
            _settings = settings;
        }

        public IReadOnlyList<string> AdaptersBetween(double diameterA, double diameterB)
        {
            var adapters = new List<string>();
            if (System.Math.Abs(diameterA - diameterB) <= _settings.DiameterTolerance)
            {
                return adapters;
            }

            for (int i = 0; i < _parts.Parts.Count; i++)
            {
                PartDefinition part = _parts.Parts[i];
                bool hasA = false, hasB = false;
                for (int k = 0; k < part.AttachNodes.Count; k++)
                {
                    AttachNodeDefinition node = part.AttachNodes[k];
                    if (_kinds.KindOf(node) != NodeKind.Stack)
                    {
                        continue;
                    }

                    hasA |= System.Math.Abs(node.Size - diameterA) <= _settings.DiameterTolerance;
                    hasB |= System.Math.Abs(node.Size - diameterB) <= _settings.DiameterTolerance;
                }

                if (hasA && hasB)
                {
                    adapters.Add(part.Id);
                }
            }

            return adapters;
        }
    }
}
