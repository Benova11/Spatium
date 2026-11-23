using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// What the ENTRY program's guidance tells the entry column beyond Core's read-outs (UX return-and-entry §9.1 <c>reversal 1</c>, §9.2
    /// skip cue, §17 <c>entry.reversals</c>, <c>.skip_predicted</c>, <c>.predicted_miss_m</c>, <c>.crossrange_m</c>): the seam the ENTRY
    /// program (S5 T4) fills. Until it lands, <see cref="NoEntryGuidanceCues"/> answers "nothing to cue".
    /// </summary>
    public interface IEntryGuidanceCues
    {
        /// <summary>The cues for <paramref name="vehicle"/> now.</summary>
        EntryGuidanceCue Read(VehicleId vehicle);
    }

    /// <summary>One frame's guidance cues (SI; NaN where guidance has no figure). An immutable value.</summary>
    public readonly struct EntryGuidanceCue
    {
        public EntryGuidanceCue(bool reversalDue, int reversals, bool skipPredicted, double crossrange, double predictedMiss)
        {
            ReversalDue = reversalDue;
            Reversals = reversals;
            SkipPredicted = skipPredicted;
            Crossrange = crossrange;
            PredictedMiss = predictedMiss;
        }

        public static EntryGuidanceCue None => new EntryGuidanceCue(false, 0, false, double.NaN, double.NaN);

        /// <summary>A bank reversal is due now (the bank indicator's reversal cue).</summary>
        public bool ReversalDue { get; }

        /// <summary>Bank reversals flown so far.</summary>
        public int Reversals { get; }

        /// <summary>Lift up now will carry the capsule out of the air (the skip cue).</summary>
        public bool SkipPredicted { get; }

        /// <summary><c>XR</c>: crossrange to the target, m (+ right); NaN without guidance.</summary>
        public double Crossrange { get; }

        /// <summary><c>PRED</c>: the miss at the current bank plan, m (+ long); NaN without guidance.</summary>
        public double PredictedMiss { get; }
    }

    /// <summary>The Null Object: no ENTRY program yet, nothing to cue.</summary>
    public sealed class NoEntryGuidanceCues : IEntryGuidanceCues
    {
        public EntryGuidanceCue Read(VehicleId vehicle) => EntryGuidanceCue.None;
    }
}
