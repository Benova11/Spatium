using Spatium.Core.Flight;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The entry column's guidance cues from the ENTRY program (S5 T4's <see cref="IEntryProgramReadouts"/>): reversal pending and count,
    /// crossrange and the range error (PRED, + long). None while ENTRY does not fly the vehicle. The skip cue is not predicted by guidance yet.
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
                ? new EntryGuidanceCue(readout.ReversalPending, readout.Reversals, false, readout.Crossrange, readout.RangeError, readout.RangeToGo,
                    readout.Mode, readout.PredictedPeakAcceleration)
                : EntryGuidanceCue.None;
    }
}
