using System;
using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Sheets
{
    /// <summary>
    /// The reference <see cref="ISheetVehicleBuilder"/>. The stack hangs from the payload adapter (the root), node to node, unrotated:
    /// <list type="number">
    /// <item>the fairing on the adapter's lower node, the payload on its upper; a transition under it when the top stage is of another
    /// diameter (never staged);</item>
    /// <item>each stage from the top down: its tank from the family's sections (the fewest that make the length, shorter ones above
    /// longer), then — an upper stage of a family without an upper thrust structure — the engine tank (part of the tank length) with
    /// its one engine, else the thrust structure with the engines on the pattern for their count; then the separation joint to the
    /// stage below (the family's interstage, or the transition between the two diameters), which leaves with the stage below;</item>
    /// <item>the stage list: the booster's engines, its thrust structure (the pad's release), then per upper stage the separation and
    /// the engines, with the fairing after the second stage's ignition (it goes above the program's jettison altitude).</item>
    /// </list>
    /// Then each part gets its structure from the injected <see cref="ISheetStructure"/>, top-down, so every load is the mass really
    /// above it. Which parts those are is the <see cref="SheetPartsTable"/>'s. The parts that are this design's own — the payload's
    /// carrier at the sheet's payload, and every sized part — fly under "<c>template@key-instance</c>", the key a stable hash of the
    /// sheet and of the sized masses and limits (<see cref="SheetDesignKey"/>): the same sheet gives the same ids, and no two designs
    /// share an id with different properties, so their catalogues can be merged or saved together. The catalogue's own parts are
    /// passed through untouched.
    /// </summary>
    public sealed class SheetVehicleBuilder : ISheetVehicleBuilder
    {
        /// <summary>Instance ids: the payload adapter, the payload, the fairing; the stack counts on from <see cref="FirstStackInstance"/>, top-down.</summary>
        public const int AdapterInstance = 1, PayloadInstance = 2, FairingInstance = 3, FirstStackInstance = 10;

        readonly IPartCatalog _parts;
        readonly SheetStackPlanner _planner;
        readonly SheetLoadSizer _sizer;
        readonly SheetMassTally _tally;

        public SheetVehicleBuilder(IPartCatalog parts, SheetPartsTable table, ISheetStructure structure)
        {
            _parts = parts ?? throw new ArgumentNullException(nameof(parts));
            _planner = new SheetStackPlanner(parts, table);
            _sizer = new SheetLoadSizer(parts, table, structure);
            _tally = new SheetMassTally(parts);
        }

        public bool TryBuild(IRocketSheet sheet, out SheetVehicle vehicle, out string problem)
        {
            vehicle = null;
            if (!_planner.TryPlan(sheet, out SheetPlan plan, out problem))
            {
                return false;
            }

            _sizer.Size(sheet, plan);
            vehicle = Assemble(sheet, plan);
            return true;
        }

        SheetVehicle Assemble(IRocketSheet sheet, SheetPlan plan)
        {
            var placements = new List<PartPlacement>(plan.Slots.Count);
            var structure = new List<SheetStructureEntry>(plan.Slots.Count);
            var definitions = new List<PartDefinition>(_parts.Parts.Count + plan.Slots.Count);
            PartDefinition payload = plan.Find(PayloadInstance).Sized.Part;
            for (int i = 0; i < _parts.Parts.Count; i++)
            {
                definitions.Add(_parts.Parts[i]);
            }

            foreach (SheetSlot slot in plan.Slots)
            {
                structure.Add(slot.Sized);
                if (!slot.Sized.IsStock)
                {
                    definitions.Add(slot.Sized.Part);
                }

                placements.Add(new PartPlacement(slot.Id, slot.Sized.Part.Id, slot.ParentId, slot.Node, slot.ParentNode, slot.Position, QuaternionD.Identity));
            }

            var stages = new List<BlueprintStage> { new BlueprintStage(plan.Engines[0]) };
            if (plan.BoosterMount >= 0)
            {
                stages.Add(new BlueprintStage(new[] { plan.BoosterMount }));
            }

            for (int k = 1; k < plan.Engines.Count; k++)
            {
                stages.Add(new BlueprintStage(new[] { plan.Separators[k] }));
                stages.Add(new BlueprintStage(plan.Engines[k]));
                if (k == 1)
                {
                    stages.Add(new BlueprintStage(new[] { FairingInstance }));
                }
            }

            if (plan.Engines.Count == 1)
            {
                stages.Add(new BlueprintStage(new[] { FairingInstance }));
            }

            return new SheetVehicle(sheet, new PartCatalog(definitions), new VehicleBlueprint(sheet.Name, placements, stages), payload.Id, _tally.Statement(sheet, plan), structure);
        }
    }
}
