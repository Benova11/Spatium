using Spatium.Core.Prediction;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// Reads encounters off a prediction (brief §C read-outs, UX §3.4 RESULT and §12 "Encounter"). The encounter is the first
    /// entry into the target's region on the analysed patches (with no target: into any body's region); with none, the
    /// closest approach event to the target (the prediction must have been requested with the same target). Inside the
    /// region: periapsis of the arrival conic (datum and terrain altitude, speed), inclination to the body's equator and to
    /// its orbit plane, retrograde sense, v∞ = √(2ε); on leaving back into the origin body, the return periapsis and the
    /// free-return flag (below the origin's atmosphere ceiling), and the entry flight-path angle at the entry interface.
    /// Allocation-free: fills caller-owned read-outs.
    /// </summary>
    public interface IEncounterAnalysis
    {
        /// <summary>The encounter on the whole of <paramref name="prediction"/> (the HUD/map rows for the plan or the current path).</summary>
        void Analyse(TrajectoryPrediction prediction, PlanTarget target, EncounterReadout into);

        /// <summary>The encounter on patches [<paramref name="firstPatch"/>, <paramref name="endPatch"/>) only.</summary>
        void Analyse(TrajectoryPrediction prediction, int firstPatch, int endPatch, PlanTarget target, EncounterReadout into);

        /// <summary>
        /// What node <paramref name="nodeIndex"/> (index into <c>prediction.Nodes</c>) leads to: the post-burn conic and the
        /// encounter on the patches between it and the next node (UX §3.4: "each evaluates on the path left by the previous ones").
        /// </summary>
        void ResultOf(TrajectoryPrediction prediction, int nodeIndex, PlanTarget target, NodeResult into);
    }
}
