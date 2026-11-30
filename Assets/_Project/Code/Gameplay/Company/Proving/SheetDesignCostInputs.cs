using System;
using System.Collections.Generic;
using Spatium.Company.Flight;
using Spatium.Core.Sheets;

namespace Spatium.Gameplay.Company.Proving
{
    /// <summary>
    /// The physical bill of a company sheet from the simulation's parts (S8 T3; the real implementation behind
    /// <see cref="IDesignCostInputs"/>): the engines by type in first-use order, and each stage's tanks — the propellant the drawn
    /// vehicle holds (<see cref="ISheetDesigns"/>: the vehicle the estimate and the proof use) and the tank length its step stands for
    /// (<see cref="ISheetMapping"/>). A sheet the parts cannot build is billed for its engines and no tanks (it is never built).
    /// </summary>
    public sealed class SheetDesignCostInputs : IDesignCostInputs
    {
        readonly ISheetMapping _mapping;
        readonly ISheetDesigns _designs;

        public SheetDesignCostInputs(ISheetMapping mapping, ISheetDesigns designs)
        {
            _mapping = mapping ?? throw new ArgumentNullException(nameof(mapping));
            _designs = designs ?? throw new ArgumentNullException(nameof(designs));
        }

        public DesignBill Bill(FlightSheet sheet)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            bool drawn = _designs.TryDraw(sheet, out SheetVehicle vehicle, out _);
            var engines = new List<EngineTally>();
            var stages = new StageTanks[sheet.Stages.Count];
            for (int i = 0; i < stages.Length; i++)
            {
                StageSheet s = sheet.Stages[i];
                double length = 0, diameter = 0;
                if (i < _mapping.Settings.Stages.Count)
                {
                    _mapping.Settings.Stages[i].TryTankLength(s.TankSteps, out length);
                    diameter = _mapping.Settings.Stages[i].Diameter;
                }

                stages[i] = new StageTanks(drawn && i < vehicle.Mass.Stages.Count ? vehicle.Mass.Stages[i].Propellant : 0, length, diameter);
                int found = engines.FindIndex(e => e.EngineId == s.EngineId);
                if (found < 0)
                {
                    engines.Add(new EngineTally(s.EngineId, s.EngineCount));
                }
                else
                {
                    engines[found] = new EngineTally(s.EngineId, engines[found].Count + s.EngineCount);
                }
            }

            return new DesignBill(engines, stages, sheet.FairingId);
        }
    }
}
