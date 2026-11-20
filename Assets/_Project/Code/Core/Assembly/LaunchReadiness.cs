namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="ILaunchReadiness"/>: the design analysed with no target (no blocker depends on one) and judged
    /// by the checklist. Main thread only, like the analysis.
    /// </summary>
    public sealed class LaunchReadiness : ILaunchReadiness
    {
        readonly IDesignAnalysis _analysis;
        readonly IDesignChecklist _checklist;

        public LaunchReadiness(IDesignAnalysis analysis, IDesignChecklist checklist)
        {
            _analysis = analysis;
            _checklist = checklist;
        }

        public LaunchVerdict Check(VehicleDesign design)
        {
            if (design == null || design.RootInstanceId < 0)
            {
                return new LaunchVerdict(LaunchRefusal.EmptyHall, null);
            }

            DesignChecklist checklist = _checklist.Evaluate(_analysis.Analyse(design, MissionTargetDefinition.None));
            return new LaunchVerdict(checklist.CanLaunch ? LaunchRefusal.None : LaunchRefusal.Blockers, checklist);
        }
    }
}
