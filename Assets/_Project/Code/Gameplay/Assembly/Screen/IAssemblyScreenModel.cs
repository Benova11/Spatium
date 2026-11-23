using System.Collections.Generic;
using Spatium.Core.Assembly;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The assembly screen's engineering read model (vehicle-assembly UX §14), read-only: the design, its analysis, the live
    /// stage figures, the checklist and what it means for Launch, the target and its Δv budget strip, and the last edit made
    /// through the screen. Polled by revision: <see cref="Revision"/> increments whenever anything here changes. The full
    /// analysis runs only when the design's revision or the target changes; while a tweakable is being dragged only the cheap
    /// stage figures follow it (<see cref="IsPreviewing"/>).
    /// </summary>
    public interface IAssemblyScreenModel
    {
        /// <summary>Increments whenever any of the read-outs below changes.</summary>
        int Revision { get; }

        /// <summary>The design being edited (the committed one; a tweak preview does not change it).</summary>
        VehicleDesign Design { get; }

        /// <summary>True when the hall holds a vehicle (a root part); else every read-out shows <c>—</c>.</summary>
        bool HasVehicle { get; }

        /// <summary>The analysis of <see cref="Design"/> against <see cref="Target"/>.</summary>
        DesignReadout Readout { get; }

        /// <summary>The stage figures shown: the preview's while a tweakable is dragged, else the analysis's.</summary>
        StagePerformance Stages { get; }

        /// <summary>True while a tweakable drag previews its effect (figures outside the stage stack are the committed design's).</summary>
        bool IsPreviewing { get; }

        /// <summary>Launch readiness of <see cref="Design"/>.</summary>
        DesignChecklist Checklist { get; }

        /// <summary>Core's launch verdict on <see cref="Design"/> (<c>ILaunchReadiness</c>, the one home of the rule).</summary>
        LaunchVerdict LaunchVerdict { get; }

        /// <summary>True when the verdict allows Launch (a vehicle, no blocker; UX §9: blockers disable Launch).</summary>
        bool CanLaunch { get; }

        /// <summary>The first blocker (it names the Launch button's reason); null when none.</summary>
        ChecklistItem FirstBlocker { get; }

        /// <summary>The selected mission target.</summary>
        MissionTargetDefinition Target { get; }

        /// <summary>The targets the selector offers (a custom target is made on demand).</summary>
        IReadOnlyList<MissionTargetDefinition> Targets { get; }

        /// <summary>The target a design without one opens on (the game's mission).</summary>
        MissionTargetDefinition DefaultTarget { get; }

        /// <summary>The Δv budget strip against <see cref="Target"/>: legs to scale and the stages under them.</summary>
        BudgetStrip Budget { get; }

        /// <summary>The last edit made through <see cref="IAssemblyScreenCommands"/> (default before the first).</summary>
        EditResult LastEdit { get; }

        /// <summary>Increments with every edit made through <see cref="IAssemblyScreenCommands"/>.</summary>
        int LastEditRevision { get; }

        /// <summary>How many full analyses have run (diagnostics; the analysis is the expensive step).</summary>
        int AnalysisCount { get; }
    }
}
