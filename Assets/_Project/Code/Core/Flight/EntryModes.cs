using System;
using System.Collections.Generic;
using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// One of ENTRY's modes (<see cref="EntryGuidanceMode"/>; UX §9.3, S5 T9 review A2/C7): what is flown in the phases where the pilot's
    /// mode governs the bank (<see cref="IEntryPhase.FliesBank"/>), from the phase's own command (the entry attitude at the guidance's bank).
    /// </summary>
    public interface IEntryMode
    {
        EntryGuidanceMode Mode { get; }

        /// <summary>The command flown this step; writes <see cref="EntryMemory.FlownBank"/>.</summary>
        ControlInput Fly(in EntryStep step, in ControlInput command, ref EntryMemory memory);
    }

    /// <summary>The entry modes by id (data: one strategy per <see cref="EntryGuidanceMode"/>).</summary>
    public interface IEntryModeTable
    {
        /// <summary>The strategy of <paramref name="mode"/>; GUIDED's for an id with none.</summary>
        IEntryMode For(EntryGuidanceMode mode);
    }

    /// <summary>The reference <see cref="IEntryModeTable"/>: one strategy per mode, given once.</summary>
    public sealed class EntryModeTable : IEntryModeTable
    {
        readonly IEntryMode[] _modes;
        readonly IEntryMode _guided;

        public EntryModeTable(IReadOnlyList<IEntryMode> modes)
        {
            if (modes == null) throw new ArgumentNullException(nameof(modes));
            int size = 0;
            for (int i = 0; i < modes.Count; i++)
            {
                size = System.Math.Max(size, (int)modes[i].Mode + 1);
            }

            _modes = new IEntryMode[size];
            for (int i = 0; i < modes.Count; i++)
            {
                if (_modes[(int)modes[i].Mode] != null) throw new ArgumentException($"{modes[i].Mode} is given twice", nameof(modes));
                _modes[(int)modes[i].Mode] = modes[i];
            }

            _guided = (int)EntryGuidanceMode.Guided < size ? _modes[(int)EntryGuidanceMode.Guided] : null;
            if (_guided == null) throw new ArgumentException("GUIDED has no strategy", nameof(modes));
        }

        public IEntryMode For(EntryGuidanceMode mode)
        {
            int index = (int)mode;
            return index >= 0 && index < _modes.Length && _modes[index] != null ? _modes[index] : _guided;
        }
    }

    /// <summary>
    /// The flown bank's rate limit, one home (S5 T9, review C7): every change of the bank actually commanded — a mode switch, an engage, the
    /// phases that fly lift up — moves at most <see cref="EntryGuidanceSettings.BankRate"/> a second, along the shorter way round. Once GUIDED
    /// has caught its own command it follows it (<see cref="EntryMemory.FollowingGuidance"/>): the guidance's command is already rate-limited
    /// in magnitude, and its reversals are commanded rolls the controller flies at the vehicle's authority (slowing them costs range).
    /// </summary>
    public static class EntryFlownBank
    {
        /// <summary>Moves <see cref="EntryMemory.FlownBank"/> toward <paramref name="target"/> (rad) by at most the bank rate over <paramref name="dt"/>; returns it.</summary>
        public static double Toward(ref EntryMemory memory, double target, double dt, EntryGuidanceSettings settings)
        {
            double step = settings.BankRate * dt;
            double error = MathD.WrapPi(target - memory.FlownBank);
            memory.FlownBank = System.Math.Abs(error) <= step ? target : MathD.WrapPi(memory.FlownBank + System.Math.Sign(error) * step);
            memory.FollowingGuidance = false;
            return memory.FlownBank;
        }
    }

    /// <summary>GUIDED: the guidance's bank (<see cref="EntryMemory.BankCommand"/>), flown at the bank rate.</summary>
    public sealed class EntryGuidedMode : IEntryMode
    {
        readonly EntryGuidanceSettings _settings;

        public EntryGuidedMode(EntryGuidanceSettings settings)
        {
            _settings = settings;
        }

        public EntryGuidanceMode Mode => EntryGuidanceMode.Guided;

        public ControlInput Fly(in EntryStep step, in ControlInput command, ref EntryMemory memory)
        {
            if (memory.FollowingGuidance)
            {
                // Following: the guidance's own command, its magnitude already at the bank rate; a reversal is its commanded roll.
                memory.FlownBank = memory.BankCommand;
                return command.WithBank(memory.FlownBank);
            }

            double flown = EntryFlownBank.Toward(ref memory, memory.BankCommand, step.Context.DeltaTime, _settings);
            memory.FollowingGuidance = flown == memory.BankCommand;
            return command.WithBank(flown);
        }
    }

    /// <summary>BANK MAN: the pilot's <see cref="ControlInput.BankAngle"/>, flown at the bank rate; the guidance's command stays on show.</summary>
    public sealed class EntryManualMode : IEntryMode
    {
        readonly EntryGuidanceSettings _settings;

        public EntryManualMode(EntryGuidanceSettings settings)
        {
            _settings = settings;
        }

        public EntryGuidanceMode Mode => EntryGuidanceMode.Manual;

        public ControlInput Fly(in EntryStep step, in ControlInput command, ref EntryMemory memory) =>
            command.WithBank(EntryFlownBank.Toward(ref memory, step.Input.BankAngle, step.Context.DeltaTime, _settings));
    }

    /// <summary>
    /// SPIN (A2a): from ARMED on, the body-axis roll rate <see cref="EntryGuidanceSettings.SpinRate"/> (<see cref="AttitudeMode.EntrySpin"/>;
    /// PREP has pointed the shield, and the spin holds it there until the air takes over), the flown bank read back from the flow so a
    /// switch out of it starts where the lift is. Honest about what it buys: ≈ 14.6 g at lunar return.
    /// </summary>
    public sealed class EntrySpinMode : IEntryMode
    {
        readonly EntryGuidanceSettings _settings;

        public EntrySpinMode(EntryGuidanceSettings settings)
        {
            _settings = settings;
        }

        public EntryGuidanceMode Mode => EntryGuidanceMode.Spin;

        public ControlInput Fly(in EntryStep step, in ControlInput command, ref EntryMemory memory)
        {
            EntryNavigationState nav = step.Navigation;
            memory.FlownBank = double.IsNaN(nav.Bank) ? memory.FlownBank : nav.Bank;
            return command.Commanded(0.0, AttitudeMode.EntrySpin, Vector3d.Zero).WithRollRate(_settings.SpinRate).WithBank(memory.FlownBank).HoldingActively();
        }
    }

    /// <summary>
    /// BACKUP (A2b, the constant-bank EMS procedure): lift up until the air captures (ARMED, the 0.05 g mark); then
    /// <see cref="EntryGuidanceSettings.NominalBank"/> on the side the guidance last chose; lift up whenever the sensed acceleration is over
    /// <see cref="EntryGuidanceSettings.AccelerationLimit"/>; lift down while climbing above <see cref="EntryGuidanceSettings.BackupSkipSpeed"/>
    /// (no skip-out). Flown at the bank rate. No target: what it buys is survivable g, near the constant-65° references (8.0 g at −6.5°,
    /// 11.9 g at −7.0°, the g-limit taking the steep one under 12 g). Stated: holding lift up through the whole first dive instead (to the
    /// first climb) flies gentler (≈ 5.5 / 7.8 g) and ≈ 250 km short — a trade the producer may still choose.
    /// </summary>
    public sealed class EntryBackupMode : IEntryMode
    {
        readonly EntryGuidanceSettings _settings;

        public EntryBackupMode(EntryGuidanceSettings settings)
        {
            _settings = settings;
        }

        public EntryGuidanceMode Mode => EntryGuidanceMode.Backup;

        public ControlInput Fly(in EntryStep step, in ControlInput command, ref EntryMemory memory)
        {
            EntryNavigationState nav = step.Navigation;
            bool climbing = nav.FlightPathAngle > 0;
            double magnitude = nav.Sensed > _settings.AccelerationLimit || double.IsNaN(memory.CaptureTime) ? 0.0
                : climbing && nav.AirSpeed > _settings.BackupSkipSpeed ? System.Math.PI
                : _settings.NominalBank;
            double side = memory.BankSign < 0 ? -1.0 : 1.0;
            return command.WithBank(EntryFlownBank.Toward(ref memory, side * magnitude, step.Context.DeltaTime, _settings));
        }
    }
}
