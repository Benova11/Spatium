using System.Collections.Generic;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// Builds the catalogue's cards (UX §3): the one place a part's category maps to a catalogue group and its modules to the
    /// card's kind and two figures.
    /// </summary>
    public interface ICatalogueEntryFactory
    {
        /// <summary>One card per library part that Core knows, in library order.</summary>
        List<CatalogueEntry> Build();
    }
}
