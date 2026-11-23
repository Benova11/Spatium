using Spatium.Core.Flight;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The entry column's guidance cues from the ENTRY program (S5 T4's <see cref="IEntryProgramReadouts"/>): reversal pending and count,
    /// crossrange and the range error (PRED, + long), and (S5 T8) the skip cue and the exit warning with the next entry — all Core's
    /// (<see cref="EntryExit"/>). None while ENTRY does not fly the vehicle.
    /// </summary>
    public sealed class EntryProgramCues : IEntryGuidanceCues
    {
        readonly IEntryProgramReadouts _program;

        public EntryProgramCues(IEntryProgramReadouts program)
        {
            _program = program;
        }

        public EntryGuidanceCue Read(VehicleId vehicle) =>
            _program.TryGet(vehicle, out EntryGuidanceReadout readout)
                ? new EntryGuidanceCue(readout.ReversalPending, readout.Reversals, readout.SkipPredicted, readout.Crossrange, readout.RangeError, readout.RangeToGo,
                    readout.Mode, readout.PredictedPeakAcceleration, readout.ExitPredicted, readout.ExitSpeed, readout.NextEntryIn, readout.BankCommand)
                : EntryGuidanceCue.None;
    }
}
