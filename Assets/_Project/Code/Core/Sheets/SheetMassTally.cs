using System;
using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Sheets
{
    /// <summary>Writes a sized plan's <see cref="SheetMassStatement"/> (<see cref="SheetVehicleBuilder"/>'s third step).</summary>
    sealed class SheetMassTally
    {
        readonly IPartCatalog _parts;

        public SheetMassTally(IPartCatalog parts)
        {
            _parts = parts ?? throw new ArgumentNullException(nameof(parts));
        }

        /// <summary>The mass statement: per stage what its engines burn of what its tanks hold, and everything else that rides with it.</summary>
        public SheetMassStatement Statement(IRocketSheet sheet, SheetPlan plan)
        {
            var stages = new List<SheetStageMass>(sheet.Stages.Count);
            for (int k = 0; k < sheet.Stages.Count; k++)
            {
                EngineModuleDefinition engine = SheetParts.EngineOf(_parts.Get(sheet.Stages[k].EngineId));
                double total = 0;
                var held = new double[engine.Propellants.Count];
                foreach (SheetSlot slot in plan.Slots)
                {
                    if (slot.Stage != k || slot.Role == SheetPartRole.Payload || slot.Role == SheetPartRole.Fairing)
                    {
                        continue;
                    }

                    PartDefinition part = slot.Sized.Part;
                    total += part.DryMass;
                    for (int m = 0; m < part.Modules.Count; m++)
                    {
                        if (part.Modules[m] is TankModuleDefinition tank)
                        {
                            total += tank.Capacity;
                            for (int p = 0; p < held.Length; p++)
                            {
                                if (engine.Propellants[p].Resource == tank.Resource)
                                {
                                    held[p] += tank.Capacity;
                                }
                            }
                        }
                    }
                }

                // The mixture's scarcest propellant ends the burn. A listed propellant the engine draws none of limits nothing (the
                // planner has refused an engine that draws none at all, so the burnable mass is finite).
                double burnable = double.PositiveInfinity;
                for (int p = 0; p < held.Length; p++)
                {
                    if (engine.Propellants[p].MassFraction > 0)
                    {
                        burnable = System.Math.Min(burnable, held[p] / engine.Propellants[p].MassFraction);
                    }
                }

                int count = sheet.Stages[k].EngineCount;
                stages.Add(new SheetStageMass(total - burnable, burnable, count, count * engine.VacuumThrust, engine.VacuumIsp, engine.SeaLevelIsp));
            }

            return new SheetMassStatement(stages, plan.Find(SheetVehicleBuilder.PayloadInstance).Sized.Part.DryMass, plan.Find(SheetVehicleBuilder.FairingInstance).Sized.Part.DryMass);
        }
    }
}
