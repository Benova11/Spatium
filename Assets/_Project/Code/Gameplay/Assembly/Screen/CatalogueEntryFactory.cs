using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Spatium.Core.Assembly;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Vehicles.Data;

namespace Spatium.Gameplay.Assembly
{
    /// <inheritdoc cref="ICatalogueEntryFactory"/>
    /// <remarks>From the part library (names, categories) and Core's definitions (nodes, modules, limits).</remarks>
    public sealed class CatalogueEntryFactory : ICatalogueEntryFactory
    {
        readonly PartLibraryAsset _library;
        readonly IPartCatalog _parts;
        readonly IAttachmentRules _rules;

        public CatalogueEntryFactory(PartLibraryAsset library, IPartCatalog parts, IAttachmentRules rules)
        {
            _library = library;
            _parts = parts;
            _rules = rules;
        }

        /// <summary>One card per library part that Core knows, in library order.</summary>
        public List<CatalogueEntry> Build()
        {
            var entries = new List<CatalogueEntry>(_library.Parts.Count);
            for (int i = 0; i < _library.Parts.Count; i++)
            {
                PartAsset asset = _library.Parts[i];
                if (asset != null && _parts.TryGet(asset.Id, out PartDefinition definition))
                {
                    entries.Add(Entry(asset, definition));
                }
            }

            return entries;
        }

        /// <summary>The part data's category → the catalogue group (UX §3); unknown categories file under Structure.</summary>
        public static CatalogueGroup GroupOf(string category)
        {
            switch (category)
            {
                case "command": return CatalogueGroup.Command;
                case "engine": return CatalogueGroup.Propulsion;
                case "tank": return CatalogueGroup.Tanks;
                case "payload":
                case "aero": return CatalogueGroup.PayloadAndAero;
                case "descent":
                case "lander": return CatalogueGroup.Descent;
                case "control": return CatalogueGroup.Control;
                case "power":
                case "comms": return CatalogueGroup.PowerAndComms;
                case "ground": return CatalogueGroup.Ground;
                default: return CatalogueGroup.Structure;
            }
        }

        CatalogueEntry Entry(PartAsset asset, PartDefinition part)
        {
            var diameters = new List<double>(2);
            bool stack = false, radial = false;
            for (int n = 0; n < part.AttachNodes.Count; n++)
            {
                AttachNodeDefinition node = part.AttachNodes[n];
                NodeKind nodeKind = _rules.KindOf(node.Id);
                if (nodeKind == NodeKind.Stack)
                {
                    stack = true;
                    AddDistinct(diameters, node.Size);
                }
                else if (nodeKind == NodeKind.Radial)
                {
                    radial = true;
                }
            }

            diameters.Sort((a, b) => b.CompareTo(a));

            var search = new StringBuilder();
            search.Append(asset.DisplayName).Append(' ').Append(asset.Id).Append(' ').Append(asset.Category).Append(' ').Append(GroupOf(asset.Category));
            for (int d = 0; d < diameters.Count; d++)
            {
                search.Append(' ').Append(diameters[d].ToString("0.##", CultureInfo.InvariantCulture));
            }

            CatalogueCardKind kind = CatalogueCardKind.Other;
            double wet = part.DryMass, thrust = 0, isp = 0;
            int seats = 0;
            for (int m = 0; m < part.Modules.Count; m++)
            {
                switch (part.Modules[m])
                {
                    case EngineModuleDefinition engine:
                        kind = CatalogueCardKind.Engine;
                        thrust += engine.VacuumThrust;
                        isp = System.Math.Max(isp, engine.VacuumIsp);
                        for (int p = 0; p < engine.Propellants.Count; p++)
                        {
                            search.Append(' ').Append(engine.Propellants[p].Resource.Value);
                        }

                        break;
                    case TankModuleDefinition tank:
                        if (kind == CatalogueCardKind.Other)
                        {
                            kind = CatalogueCardKind.Tank;
                        }

                        wet += tank.Capacity;
                        search.Append(' ').Append(tank.Resource.Value);
                        break;
                    case DecouplerModuleDefinition _:
                        kind = CatalogueCardKind.Decoupler;
                        break;
                    case CommandModuleDefinition command:
                        kind = kind == CatalogueCardKind.Engine ? kind : CatalogueCardKind.Command;
                        seats += command.CrewSeats;
                        break;
                }
            }

            Figures(kind, part.DryMass, wet, thrust, isp, part.Structure.MaxCompression, seats, out CardFigure first, out CardFigure second);
            return new CatalogueEntry(asset.Id, asset.DisplayName, asset.Category, GroupOf(asset.Category), diameters, radial && !stack, kind,
                part.DryMass, wet, thrust, isp, part.Structure.MaxCompression, seats, first, second, search.ToString().ToLowerInvariant());
        }

        /// <summary>The card's two figures by its kind (UX §3) — the one table of them.</summary>
        static void Figures(CatalogueCardKind kind, double dry, double wet, double thrust, double isp, double axialLimit, int seats,
            out CardFigure first, out CardFigure second)
        {
            switch (kind)
            {
                case CatalogueCardKind.Engine:
                    first = new CardFigure(CardFigureQuantity.Thrust, thrust, CardFigureQualifier.Vacuum);
                    second = new CardFigure(CardFigureQuantity.Isp, isp, CardFigureQualifier.Vacuum);
                    break;
                case CatalogueCardKind.Tank:
                    first = new CardFigure(CardFigureQuantity.Mass, wet, CardFigureQualifier.Wet);
                    second = new CardFigure(CardFigureQuantity.Mass, dry, CardFigureQualifier.Dry);
                    break;
                case CatalogueCardKind.Decoupler:
                    first = new CardFigure(CardFigureQuantity.Mass, dry, CardFigureQualifier.None);
                    second = new CardFigure(CardFigureQuantity.Thrust, axialLimit, CardFigureQualifier.Axial);
                    break;
                case CatalogueCardKind.Command:
                    first = new CardFigure(CardFigureQuantity.Mass, dry, CardFigureQualifier.None);
                    second = new CardFigure(CardFigureQuantity.Seats, seats, CardFigureQualifier.None);
                    break;
                default:
                    first = new CardFigure(CardFigureQuantity.Mass, wet, CardFigureQualifier.None);
                    second = CardFigure.None;
                    break;
            }
        }

        static void AddDistinct(List<double> values, double value)
        {
            if (!(value > 0))
            {
                return;
            }

            for (int i = 0; i < values.Count; i++)
            {
                if (System.Math.Abs(values[i] - value) < 0.01)
                {
                    return;
                }
            }

            values.Add(value);
        }
    }
}
