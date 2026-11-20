using System.Collections.Generic;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// One part card of the catalogue (UX §14 <c>catalogue[]</c>): identity, group, the stack diameters it joins (an adapter
    /// has two), whether it mounts radially, and the figures its card shows. Immutable; SI.
    /// </summary>
    public sealed class CatalogueEntry
    {
        public CatalogueEntry(string partId, string name, string category, CatalogueGroup group, IReadOnlyList<double> diameters, bool isRadial,
            CatalogueCardKind kind, double dryMass, double wetMass, double vacuumThrust, double vacuumIsp, double axialLimit, int seats,
            CardFigure firstFigure, CardFigure secondFigure, string searchText)
        {
            PartId = partId;
            Name = name;
            Category = category;
            Group = group;
            Diameters = diameters;
            IsRadial = isRadial;
            Kind = kind;
            DryMass = dryMass;
            WetMass = wetMass;
            VacuumThrust = vacuumThrust;
            VacuumIsp = vacuumIsp;
            AxialLimit = axialLimit;
            Seats = seats;
            FirstFigure = firstFigure;
            SecondFigure = secondFigure;
            SearchText = searchText;
        }

        public string PartId { get; }
        public string Name { get; }

        /// <summary>The part data's category id (<c>engine</c>, <c>tank</c>…).</summary>
        public string Category { get; }

        public CatalogueGroup Group { get; }

        /// <summary>Distinct stack-node diameters, largest first, m (two for an adapter; empty for a radial or engine-only part).</summary>
        public IReadOnlyList<double> Diameters { get; }

        /// <summary>True when the part attaches by a radial node only.</summary>
        public bool IsRadial { get; }

        public bool IsAdapter => Diameters.Count > 1;

        public CatalogueCardKind Kind { get; }

        /// <summary>kg.</summary>
        public double DryMass { get; }

        /// <summary>kg (tanks full).</summary>
        public double WetMass { get; }

        /// <summary>N (engines).</summary>
        public double VacuumThrust { get; }

        /// <summary>s (engines).</summary>
        public double VacuumIsp { get; }

        /// <summary>Axial compression limit, N (decouplers).</summary>
        public double AxialLimit { get; }

        /// <summary>Crew seats (command parts).</summary>
        public int Seats { get; }

        /// <summary>The card's first figure (by <see cref="Kind"/>, from the factory's table).</summary>
        public CardFigure FirstFigure { get; }

        /// <summary>The card's second figure; <see cref="CardFigure.None"/> when it shows one.</summary>
        public CardFigure SecondFigure { get; }

        /// <summary>Lower-case text the search matches: name, id, category, propellants, diameters.</summary>
        public string SearchText { get; }
    }
}
