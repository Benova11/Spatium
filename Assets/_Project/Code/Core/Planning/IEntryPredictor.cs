using Spatium.Core.Prediction;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// Reads the entry off a prediction (M5 brief finding 3 and §B; UX §7.1–7.3 and §17 <c>entry_pred.*</c>): the first inbound
    /// crossing of an entry interface on <b>any</b> patch about a body with a corridor — a Moon → Earth return with no encounter as
    /// much as a free return or a deorbit from Earth orbit — and its fit, landing point and footprint. Model-agnostic: it reads the
    /// predicted patches only. Allocation-free: fills a caller-owned read-out.
    /// </summary>
    public interface IEntryPredictor
    {
        /// <summary>The entry on the whole of <paramref name="prediction"/> (the plan or the current path).</summary>
        void Predict(TrajectoryPrediction prediction, EntryPrediction into);

        /// <summary>The entry on patches [<paramref name="firstPatch"/>, <paramref name="endPatch"/>) only.</summary>
        void Predict(TrajectoryPrediction prediction, int firstPatch, int endPatch, EntryPrediction into);
    }
}
