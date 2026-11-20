namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="ILaunchReadiness"/>: the design analysed with no target (no blocker depends on one) and judged
    /// by the checklist, or judged from a checklist the caller already has. The last verdict is kept per design value, so
    /// asking again about the same design costs nothing. Main thread only, like the analysis.
    /// </summary>
    public sealed class LaunchReadiness : ILaunchReadiness
    {
        readonly IDesignAnalysis _analysis;
        readonly IDesignChecklist _checklist;
        VehicleDesign _lastDesign;
        LaunchVerdict _lastVerdict;

        public LaunchReadiness(IDesignAnalysis analysis, IDesignChecklist checklist)
        {
            _analysis = analysis;
            _checklist = checklist;
        }

        public LaunchVerdict Check(VehicleDesign design)
        {
            if (design != null && ReferenceEquals(design, _lastDesign))
            {
                return _lastVerdict;
            }

            if (design == null || design.RootInstanceId < 0)
            {
                return Remember(design, new LaunchVerdict(LaunchRefusal.EmptyHall, null));
            }

            return Check(design, _checklist.Evaluate(_analysis.Analyse(design, MissionTargetDefinition.None)));
        }

        public LaunchVerdict Check(VehicleDesign design, DesignChecklist checklist)
        {
            if (design == null || design.RootInstanceId < 0)
            {
                return Remember(design, new LaunchVerdict(LaunchRefusal.EmptyHall, null));
            }

            if (checklist == null)
            {
                // No checklist to judge: analyse rather than remember a refusal.
                _lastDesign = null;
                return Check(design);
            }

            return Remember(design, new LaunchVerdict(checklist.CanLaunch ? LaunchRefusal.None : LaunchRefusal.Blockers, checklist));
        }

        LaunchVerdict Remember(VehicleDesign design, LaunchVerdict verdict)
        {
            _lastDesign = design;
            _lastVerdict = verdict;
            return verdict;
        }
    }
}
