using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>"Show adapters": which catalog parts join two stack diameters.</summary>
    public interface IAdapterQuery
    {
        /// <summary>
        /// The ids of the parts (catalog order) that have one stack node of <paramref name="diameterA"/> and another of
        /// <paramref name="diameterB"/> (within the diameter tolerance), so they connect a node of one size to a part of the other.
        /// </summary>
        IReadOnlyList<string> AdaptersBetween(double diameterA, double diameterB);
    }
}
