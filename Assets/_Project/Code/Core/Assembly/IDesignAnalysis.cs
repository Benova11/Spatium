namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The engineering read-outs of a design, computed without creating a vehicle in the universe and with the flight's own
    /// services (one home: <c>StageStack</c>, <c>MassPropertiesCalculator</c>, <c>AerodynamicsPhase</c>,
    /// <c>RigidStructuralModel</c>), so the numbers match what flies. Incremental: geometry-dependent work (placements, the
    /// aerodynamic forces of the two reference flows, shadowing) is cached while the attachments are unchanged, so a tweakable
    /// change redoes only masses, stages, centres and loads. <b>Main thread only</b>: the whole analysis graph holds scratch
    /// buffers and caches (spread a slow recompute over frames, not threads).
    /// </summary>
    public interface IDesignAnalysis
    {
        /// <summary>The full read-out of <paramref name="design"/>, with the Δv budget against <paramref name="target"/>.</summary>
        DesignReadout Analyse(VehicleDesign design, MissionTargetDefinition target);
    }
}
