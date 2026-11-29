using System;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Sheets
{
    /// <summary>
    /// Reads each part's load case off the laid-out stack and has the injected <see cref="ISheetStructure"/> size it
    /// (<see cref="SheetVehicleBuilder"/>'s second step), top-down, so every load is the mass really above the part. Then the parts that
    /// are this design's own — the payload's carrier at the sheet's payload, and every part the rule changed — are named under the
    /// design's key (<see cref="SheetDesignKey"/>): the catalogue's parts keep their ids.
    /// </summary>
    sealed class SheetLoadSizer
    {
        readonly IPartCatalog _parts;
        readonly SheetPartsTable _table;
        readonly ISheetStructure _structure;

        public SheetLoadSizer(IPartCatalog parts, SheetPartsTable table, ISheetStructure structure)
        {
            _parts = parts ?? throw new ArgumentNullException(nameof(parts));
            _table = table ?? throw new ArgumentNullException(nameof(table));
            _structure = structure ?? throw new ArgumentNullException(nameof(structure));
        }

        /// <summary>Sizes every part and names the design's own (see the class).</summary>
        public void Size(IRocketSheet sheet, SheetPlan plan)
        {
            SizeTopDown(sheet, plan);
            string key = SheetDesignKey.Of(sheet, plan);
            foreach (SheetSlot slot in plan.Slots)
            {
                SheetStructureEntry sized = slot.Sized;
                if (slot.Role != SheetPartRole.Payload && sized.IsStock)
                {
                    continue;
                }

                PartDefinition part = sized.Part;
                var named = new PartDefinition(SheetDesignKey.PartId(sized.TemplateId, key, slot.Id), part.Name, part.DryMass, part.Radius, part.Length,
                    part.CentreOfMassOffset, part.AttachNodes, part.Modules, part.Aero, part.Structure, part.Thermal);
                slot.Sized = new SheetStructureEntry(sized.InstanceId, sized.Role, sized.TemplateId, named, sized.Load, sized.PeakLoad, sized.AxialLoad,
                    sized.BendingMoment, sized.DesignCompression, sized.Wall, sized.StockWall, sized.StockDryMass);
            }
        }

        /// <summary>
        /// Top-down: the payload and the fairing (they carry themselves), the adapter under them, then the stack. A part is sized under
        /// its instance's working name; <see cref="Size"/> gives it the id it flies under once the whole design is known.
        /// </summary>
        void SizeTopDown(IRocketSheet sheet, SheetPlan plan)
        {
            SheetSlot fairing = plan.Find(SheetVehicleBuilder.FairingInstance);
            double noseZ = fairing.Position.Z + 0.5 * fairing.Template.Length;
            double noseRadius = BottomRadius(fairing.Template);
            var thrust = new double[sheet.Stages.Count];
            double most = 0;
            for (int k = 0; k < thrust.Length; k++)
            {
                most = System.Math.Max(most, sheet.Stages[k].EngineCount * SheetParts.EngineOf(_parts.Get(sheet.Stages[k].EngineId)).VacuumThrust);
                thrust[k] = most;
            }

            // The vehicle's totals on the stock parts (the trimmed max-q case's lateral acceleration); its base is the booster's thrust structure.
            double vehicleMass = 0, vehicleMoment = 0, baseZ = double.PositiveInfinity;
            foreach (SheetSlot slot in plan.Slots)
            {
                double stock = (slot.Role == SheetPartRole.Payload ? System.Math.Max(Proving.PayloadPartDesign.MinimumPayload, sheet.PayloadMass) : slot.Template.DryMass)
                               + SheetParts.Contents(slot.Template);
                vehicleMass += stock;
                vehicleMoment += stock * (slot.Position.Z + slot.Template.CentreOfMassOffset.Z);
                baseZ = slot.Role == SheetPartRole.Engine ? baseZ : System.Math.Min(baseZ, slot.Position.Z);
            }

            double vehicleCentre = vehicleMoment / vehicleMass;
            double mass = 0, moment = 0, frontal = 0;
            var order = new List<SheetSlot> { plan.Find(SheetVehicleBuilder.PayloadInstance), fairing, plan.Find(SheetVehicleBuilder.AdapterInstance) };
            for (int i = 0; i < plan.Slots.Count; i++)
            {
                if (plan.Slots[i].Id >= SheetVehicleBuilder.FirstStackInstance)
                {
                    order.Add(plan.Slots[i]);
                }
            }

            foreach (SheetSlot slot in order)
            {
                PartDefinition template = slot.Role == SheetPartRole.Payload ? WithMass(slot.Template, sheet.PayloadMass) : slot.Template;
                bool carriesItself = slot.Role == SheetPartRole.Payload || slot.Role == SheetPartRole.Fairing;
                double contents = SheetParts.Contents(template);
                double centreZ = slot.Position.Z + template.CentreOfMassOffset.Z;
                // The payload rides inside the fairing: the air does not load it.
                bool inFairing = slot.Role == SheetPartRole.Payload;
                frontal = inFairing ? frontal : System.Math.Max(frontal, System.Math.Max(TopRadius(template), BottomRadius(template)));
                var load = new SheetPartLoad(carriesItself ? 0 : mass, carriesItself ? 0 : moment, contents, centreZ, JointZ(slot, template),
                    System.Math.Min(TopRadius(template), BottomRadius(template)), TopRadius(template), BottomRadius(template), template.Length, noseZ,
                    inFairing ? 0 : noseRadius, inFairing ? 0 : frontal, thrust[slot.Stage], vehicleMass, vehicleCentre, baseZ);
                slot.Sized = _structure.Size(slot.Id, slot.Role, template, template.Id + "@" + slot.Id.ToString(CultureInfo.InvariantCulture), load);
                double wet = slot.Sized.Part.DryMass + contents;
                mass += wet;
                moment += wet * centreZ;
            }
        }

        PartDefinition WithMass(PartDefinition part, double mass) => new PartDefinition(part.Id, part.Name, System.Math.Max(Proving.PayloadPartDesign.MinimumPayload, mass),
            part.Radius, part.Length, part.CentreOfMassOffset, part.AttachNodes, part.Modules, part.Aero, part.Structure, part.Thermal);

        double JointZ(SheetSlot slot, PartDefinition part) => slot.Position.Z +
            (part.TryGetAttachNode(_table.BottomNode, out AttachNodeDefinition bottom) ? bottom.Position.Z : -0.5 * part.Length);

        double TopRadius(PartDefinition part) => part.TryGetAttachNode(_table.TopNode, out AttachNodeDefinition node) ? 0.5 * node.Size : BottomRadiusOrOwn(part);

        double BottomRadius(PartDefinition part) => part.TryGetAttachNode(_table.BottomNode, out AttachNodeDefinition node) ? 0.5 * node.Size : TopRadius(part);

        double BottomRadiusOrOwn(PartDefinition part) => part.TryGetAttachNode(_table.BottomNode, out AttachNodeDefinition node) ? 0.5 * node.Size : part.Radius;
    }
}
