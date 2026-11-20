using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>Every part definition the session knows, by id.</summary>
    public interface IPartCatalog
    {
        IReadOnlyList<PartDefinition> Parts { get; }

        /// <summary>The definition with this id; throws if unknown.</summary>
        PartDefinition Get(string partId);

        bool TryGet(string partId, out PartDefinition definition);
    }
}
