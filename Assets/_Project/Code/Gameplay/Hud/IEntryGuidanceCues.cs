using Spatium.Core.Flight;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// What the ENTRY program's guidance tells the entry column beyond Core's read-outs (UX return-and-entry §9.1 <c>reversal 1</c>, §9.2
    /// skip cue, §17 <c>entry.reversals</c>, <c>.skip_predicted</c>, <c>.predicted_miss_m</c>, <c>.crossrange_m</c>): the seam the ENTRY
    /// program (S5 T4) fills (<see cref="EntryProgramCues"/>); "nothing to cue" while ENTRY does not fly.
    /// </summary>
    public interface IEntryGuidanceCues
    {
        /// <summary>The cues for <paramref name="vehicle"/> now.</summary>
        EntryGuidanceCue Read(VehicleId vehicle);
    }

    /// <summary>One frame's guidance cues (SI; NaN where guidance has no figure). An immutable value.</summary>
    public readonly struct EntryGuidanceCue
    {
        public EntryGuidanceCue(bool reversalDue, int reversals, bool skipPredicted, double crossrange, double predictedMiss, double rangeToGo = double.NaN,
            EntryGuidanceMode? mode = null, double predictedPeak = double.NaN, bool exitPredicted = false, double exitSpeed = double.NaN,
            double nextEntryIn = double.NaN, double bankCommand = double.NaN)
        {
            ExitPredicted = exitPredicted;
            ExitSpeed = exitSpeed;
            NextEntryIn = nextEntryIn;
            BankCommand = bankCommand;
            Mode = mode;
            PredictedPeak = predictedPeak;
            RangeToGo = rangeToGo;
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

        /// <summary>The bank flown now, held, leaves the air (UX §9.2's exit warning, S5 T8).</summary>
        public bool ExitPredicted { get; }

        /// <summary>The exit's speed, m/s; NaN without one.</summary>
        public double ExitSpeed { get; }

        /// <summary>From now to the next entry after the exit (the conic back to the interface), s; NaN without one or with no return.</summary>
        public double NextEntryIn { get; }

        /// <summary>The bank guidance commands, rad (the skip cue's <c>bank to 70 deg</c>); NaN without guidance.</summary>
        public double BankCommand { get; }

        /// <summary><c>XR</c>: crossrange to the target, m (+ right); NaN without guidance.</summary>
        public double Crossrange { get; }

        /// <summary><c>PRED</c>: the miss at the current bank plan, m (+ long); NaN without guidance.</summary>
        public double PredictedMiss { get; }

        /// <summary>The mode ENTRY flies (GUIDED / MANUAL / BACKUP / SPIN, S5 T9); null while ENTRY does not fly.</summary>
        public EntryGuidanceMode? Mode { get; }

        /// <summary>Guidance's predicted peak sensed acceleration, m/s²; NaN without guidance.</summary>
        public double PredictedPeak { get; }

        /// <summary>Guidance's range to the target, m; NaN without guidance (RNG then measures to the predicted splash).</summary>
        public double RangeToGo { get; }
    }
}
