using System.Collections.Generic;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The parts catalogue (vehicle-assembly UX §3), read-only: every part as a card, and the cards the filters leave
    /// (search, diameter chips, "fits selection"), sorted inside their groups. Poll <see cref="Revision"/>.
    /// </summary>
    public interface ICatalogueModel
    {
        /// <summary>Increments whenever the visible cards, the filters or a group's collapsed state change.</summary>
        int Revision { get; }

        /// <summary>The cards the filters leave, by group (display order) then by <see cref="Sort"/>.</summary>
        IReadOnlyList<CatalogueEntry> Visible { get; }

        /// <summary>The standard stack diameters the chips filter by, m.</summary>
        IReadOnlyList<double> StandardDiameters { get; }

        /// <summary>The search text as typed.</summary>
        string Search { get; }

        /// <summary>True when the chip for <see cref="StandardDiameters"/>[<paramref name="index"/>] is on.</summary>
        bool IsDiameterOn(int index);

        /// <summary>Only parts with a node that fits a free node of the selected part.</summary>
        bool FitsSelection { get; }

        CatalogueSort Sort { get; }

        /// <summary>True when the group's cards are hidden.</summary>
        bool IsCollapsed(CatalogueGroup group);

        /// <summary>How many visible cards the group holds (shown when collapsed too).</summary>
        int CountIn(CatalogueGroup group);

        /// <summary>The card of <paramref name="partId"/>, filtered or not.</summary>
        bool TryGet(string partId, out CatalogueEntry entry);
    }
}
