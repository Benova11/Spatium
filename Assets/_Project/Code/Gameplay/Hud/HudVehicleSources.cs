using Spatium.Core.Flight;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// What the HUD model reads about the vehicle beyond its state, as one dependency: the module query (engine output), the
    /// Δv budget, the part query (engine condition, restarts), the structural seam and the ascent program's data (its max-Q
    /// bucket, to name the throttle's reason).
    /// </summary>
    public sealed class HudVehicleSources
    {
        public HudVehicleSources(IVehicleModuleQuery modules, IDeltaVBudget deltaV, IHudPartQuery parts, IStructuralReadout structure,
            FlightControlSettings flightControl)
        {
            Modules = modules;
            DeltaV = deltaV;
            Parts = parts;
            Structure = structure;
            // Built once: the settings build a new record on each read.
            AscentProgram = flightControl.AscentProgram;
        }

        public IVehicleModuleQuery Modules { get; }
        public IDeltaVBudget DeltaV { get; }
        public IHudPartQuery Parts { get; }
        public IStructuralReadout Structure { get; }

        /// <summary>The ascent program's parameters (its dynamic-pressure limit).</summary>
        public AscentParameters AscentProgram { get; }
    }
}
