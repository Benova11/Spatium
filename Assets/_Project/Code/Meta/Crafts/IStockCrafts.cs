using System.Collections.Generic;

namespace Spatium.Meta.Crafts
{
    /// <summary>
    /// The read-only stock vehicles (LV-1, the lunar mission vehicle), built by the engine side from their blueprint assets
    /// (<c>IDesignBlueprintConverter.FromBlueprint</c>). Each document's <see cref="CraftDocument.CraftId"/> is its stable stock id.
    /// </summary>
    public interface IStockCrafts
    {
        IReadOnlyList<CraftDocument> Stock { get; }
    }
}
