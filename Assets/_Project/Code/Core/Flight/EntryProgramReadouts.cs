using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The ENTRY program's instruments (UX §9.2/§9.3, §17 <c>entry.bank_cmd_rad</c>, <c>.bank_mode</c>, <c>.reversals</c>,
    /// <c>.range_to_target_m</c>, <c>.crossrange_m</c>, <c>.predicted_miss_m</c>; <c>entry_prep.steps[]</c>): an immutable value read off the
    /// saved memory. SI; rad; bank 0 lift up, + right.
    /// </summary>
    public readonly struct EntryGuidanceReadout
    {
        public EntryGuidanceReadout(in EntryMemory memory)
        {
            Phase = memory.Phase;
            Mode = memory.Mode;
            BankCommand = memory.BankCommand;
            FlownBank = memory.FlownBank;
            Reversals = memory.Reversals;
            ReversalPending = memory.ReversalPending;
            RangeToGo = memory.RangeToGo;
            RangeError = memory.RangeError;
            Crossrange = memory.Crossrange;
            PredictedPeakAcceleration = memory.PredictedPeakAcceleration;
            PredictedLatitude = memory.PredictedLatitude;
            PredictedLongitude = memory.PredictedLongitude;
            TargetLatitude = memory.TargetLatitude;
            TargetLongitude = memory.TargetLongitude;
            PrepMissing = memory.PrepMissing;
            InterfaceTime = memory.InterfaceTime;
            LiftToDrag = memory.LiftToDrag;
            BallisticCoefficient = memory.BallisticCoefficient;
            SkipPredicted = memory.SkipPredicted;
            ExitPredicted = memory.ExitPredicted;
            ExitSpeed = memory.ExitSpeed;
            ExitFlightPathAngle = memory.ExitFlightPathAngle;
            ExitIn = memory.ExitIn;
            NextEntryIn = memory.NextEntryIn;
        }

        /// <summary>From now to the next entry after the predicted exit, s (NaN with no return).</summary>
        public double NextEntryIn { get; }

        /// <summary>Climbing, lift up would skip out (the skip cue, UX §9.2).</summary>
        public bool SkipPredicted { get; }

        /// <summary>Climbing, the bank flown now held leaves the air: at this speed (m/s) and angle (rad), this long from now (s).</summary>
        public bool ExitPredicted { get; }

        public double ExitSpeed { get; }
        public double ExitFlightPathAngle { get; }
        public double ExitIn { get; }

        public ProgramPhase Phase { get; }
        public EntryGuidanceMode Mode { get; }

        /// <summary>The bank the guidance commands (flown in GUIDED; the triangle in BANK MAN), rad.</summary>
        public double BankCommand { get; }

        /// <summary>The bank commanded to the vehicle this step, rad.</summary>
        public double FlownBank { get; }

        public int Reversals { get; }

        /// <summary>A reversal in progress (the measured bank still on the old side).</summary>
        public bool ReversalPending { get; }

        /// <summary>The range to the target, m.</summary>
        public double RangeToGo { get; }

        /// <summary>The predicted range less the range to go at the current bank plan, m (+ long): the PRED read-out.</summary>
        public double RangeError { get; }

        /// <summary>The target's cross-track distance, m (+ right).</summary>
        public double Crossrange { get; }

        /// <summary>The predicted peak sensed acceleration, m/s².</summary>
        public double PredictedPeakAcceleration { get; }

        /// <summary>The predicted landing point (body-fixed, rad); NaN before the first solve.</summary>
        public double PredictedLatitude { get; }

        public double PredictedLongitude { get; }

        /// <summary>The target (body-fixed, rad).</summary>
        public double TargetLatitude { get; }

        public double TargetLongitude { get; }

        /// <summary>PREP: the first checklist step not done.</summary>
        public EntryPrepStep PrepMissing { get; }

        /// <summary>The predicted interface time at engagement, s.</summary>
        public double InterfaceTime { get; }

        /// <summary>The guidance's estimates: L/D and β (kg/m²).</summary>
        public double LiftToDrag { get; }

        public double BallisticCoefficient { get; }
    }

    /// <summary>The ENTRY program's read model for the UI (the entry column, the PREP checklist): false when ENTRY is not engaged on the vehicle.</summary>
    public interface IEntryProgramReadouts
    {
        bool TryGet(VehicleId vehicle, out EntryGuidanceReadout readout);
    }

    /// <summary>The reference <see cref="IEntryProgramReadouts"/>, off the vehicle's saved program state.</summary>
    public sealed class EntryProgramReadouts : IEntryProgramReadouts
    {
        readonly IUniverseReader _universe;

        public EntryProgramReadouts(IUniverseReader universe)
        {
            _universe = universe;
        }

        public bool TryGet(VehicleId vehicle, out EntryGuidanceReadout readout)
        {
            if (!_universe.TryGetVehicle(vehicle, out IVehicleReader reader) || reader.Program.Active != FlightProgramId.Entry)
            {
                readout = default;
                return false;
            }

            EntryMemory memory = reader.Program.Entry;
            readout = new EntryGuidanceReadout(in memory);
            return true;
        }
    }
}
