using Spatium.Core.Flight;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// What the HUD model reads about the vehicle beyond its state, as one dependency: the module query (engine output), the
    /// Δv budget, the part query (engine condition, restarts), the structural seam, the stage roles, the staging rules' read model and the ascent program's data (its max-Q
    /// bucket, to name the throttle's reason).
    /// </summary>
    public sealed class HudVehicleSources
    {
        public HudVehicleSources(IVehicleModuleQuery modules, IDeltaVBudget deltaV, IHudPartQuery parts, IStructuralReadout structure,
            IAscentProgramSource ascentProgram, IStageRoles roles, IStagingReadout staging)
        {
            Roles = roles;
            Staging = staging;
            Modules = modules;
            DeltaV = deltaV;
            Parts = parts;
            Structure = structure;
            _ascentProgram = ascentProgram;
        }

        readonly IAscentProgramSource _ascentProgram;

        public IVehicleModuleQuery Modules { get; }
        public IDeltaVBudget DeltaV { get; }
        public IHudPartQuery Parts { get; }
        public IStructuralReadout Structure { get; }

        /// <summary>Each stage's role label (Core's one home: authored, else derived from the parts).</summary>
        public IStageRoles Roles { get; }

        /// <summary>What the next stage request does (Core's staging rules).</summary>
        public IStagingReadout Staging { get; }

        /// <summary>The ascent program's parameters (its dynamic-pressure limit).</summary>
        public AscentParameters AscentProgram => _ascentProgram.Program;
    }
}
