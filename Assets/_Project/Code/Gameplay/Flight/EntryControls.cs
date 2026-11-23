using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Recovery;
using Spatium.Core.Vehicles;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Flight
{
    /// <summary>The pilot's entry and recovery commands from anything that is not the keyboard (HUD, scripted runs).</summary>
    public interface IEntryPilotCommands
    {
        /// <summary>Commands bank <paramref name="bank"/> (rad, 0 lift up, + right) for the entry hold.</summary>
        void SetBank(double bank);

        /// <summary>One bank-key press: ±the step (+1 right, −1 left).</summary>
        void StepBank(int direction);

        /// <summary><c>O</c>: deploy the next parachute set (outside its envelope the first press asks again).</summary>
        void DeployNextChutes();

        /// <summary><c>Alt+O</c>: arm or disarm the parachutes' barometric switch.</summary>
        void ToggleChuteArming();
    }

    /// <summary>What the pilot's entry commands are now, read by the HUD.</summary>
    public interface IEntryPilotState
    {
        /// <summary>The pilot's commanded bank, rad.</summary>
        double BankCommand { get; }

        /// <summary>A deploy press outside the envelope waits for its second press.</summary>
        bool ChuteConfirmPending { get; }

        /// <summary>The set that press is about (its envelope's first violation and limits).</summary>
        ParachuteSetReadout ChuteConfirmSet { get; }
    }

    /// <summary>The flight-control presenter's side of the entry controls: take up a vehicle, read a frame's keys, fill the input.</summary>
    public interface IEntryControlInput
    {
        void Begin(VehicleId vehicle, bool hasInput, in ControlInput current);

        void Update(float frameSeconds, in FlightInputFrame input, bool entryHold, bool entryProgram);

        ControlInput Apply(ControlInput input);

        /// <summary>
        /// Under the ENTRY program (UX §9.3): the bank keys switch it to BANK MAN and trim the bank from the one it flew; <c>C</c> steps the mode (GUIDED → BANK MAN → BACKUP → SPIN).
        /// This program command carrying the mode and the pilot's bank; <see cref="ProgramChanged"/> says whether to send it.
        /// </summary>
        ControlInput ApplyProgram(ControlInput effective);

        /// <summary>A key this frame changed what the ENTRY program is told (mode or bank).</summary>
        bool ProgramChanged { get; }

        /// <summary><c>C</c> under ENTRY: the next mode (GUIDED → BANK MAN → BACKUP → SPIN; instead of stepping the program selection).</summary>
        void ToggleEntryMode();
    }

    /// <summary>
    /// The pilot's entry controls (UX return-and-entry §9.3, §10.1, §13): in the entry hold the bank keys (<c>Q</c>/<c>E</c>) step the
    /// commanded bank (a press ± the step, held at the rate after a delay) instead of rolling; <c>O</c> deploys the next parachute set through
    /// Core's guard (<see cref="ParachuteDeployRule"/>: outside the envelope the first press asks again for a while); <c>Alt+O</c> flips the
    /// barometric switch. The counts start from the vehicle's buffered input, so a fresh vehicle is never sent a stale request.
    /// </summary>
    public sealed class EntryControls : IEntryPilotCommands, IEntryPilotState, IEntryControlInput
    {
        readonly IParachuteReadouts _chutes;
        readonly IEntryProgramReadouts _program;
        EntryGuidanceMode? _mode;
        bool _modeToggle;
        readonly FlightControlSettings _settings;
        readonly ParachuteSetReadout[] _sets = new ParachuteSetReadout[8];
        readonly SetList _list;

        VehicleId _vehicle;
        double _bank;
        int _deploys;
        ParachuteArming _arming;
        float _confirmLeft, _heldFor;
        int _heldDirection;

        public EntryControls(IParachuteReadouts chutes, FlightControlSettings settings, IEntryProgramReadouts program)
        {
            _program = program;
            _chutes = chutes;
            _settings = settings;
            _list = new SetList(_sets);
        }

        public double BankCommand => _bank;

        public bool ChuteConfirmPending => _confirmLeft > 0;

        public ParachuteSetReadout ChuteConfirmSet { get; private set; }

        /// <summary>Takes up a newly active vehicle from what its buffered input already carries.</summary>
        public void Begin(VehicleId vehicle, bool hasInput, in ControlInput current)
        {
            _vehicle = vehicle;
            _bank = hasInput ? current.BankAngle : 0;
            _deploys = hasInput ? current.ParachuteDeployRequestCount : 0;
            _arming = ParachuteArming.None;
            _confirmLeft = 0;
            _mode = null;
        }

        /// <summary>One frame of keys: the confirmation's clock, the chute keys, and — in the entry hold — the bank keys (the roll axis).</summary>
        public bool ProgramChanged { get; private set; }

        public void ToggleEntryMode() => _modeToggle = true;

        /// <summary>
        /// The mode selector's order (UX §9.3, S5 T9): GUIDED → BANK MAN → BACKUP → SPIN → GUIDED. SPIN last, one press past the survivable
        /// BACKUP; the HUD labels it as above the crew limit.
        /// </summary>
        public static EntryGuidanceMode NextMode(EntryGuidanceMode mode)
        {
            switch (mode)
            {
                case EntryGuidanceMode.Guided: return EntryGuidanceMode.Manual;
                case EntryGuidanceMode.Manual: return EntryGuidanceMode.Backup;
                case EntryGuidanceMode.Backup: return EntryGuidanceMode.Spin;
                default: return EntryGuidanceMode.Guided;
            }
        }

        public void Update(float frameSeconds, in FlightInputFrame input, bool entryHold, bool entryProgram)
        {
            ProgramChanged = _modeToggle;
            if (_modeToggle && _program.TryGet(_vehicle, out EntryGuidanceReadout flying))
            {
                _mode = NextMode(flying.Mode);
                _bank = flying.Mode == EntryGuidanceMode.Manual ? _bank : flying.FlownBank;
            }

            _modeToggle = false;
            _confirmLeft = System.Math.Max(0f, _confirmLeft - frameSeconds);
            if (input.ChuteDeploy)
            {
                DeployNextChutes();
            }

            if (input.ChuteArmToggle)
            {
                ToggleChuteArming();
            }

            int direction = !entryHold ? 0 : input.Roll > 0.5f ? 1 : input.Roll < -0.5f ? -1 : 0;
            if (direction == 0)
            {
                _heldDirection = 0;
                _heldFor = 0;
                return;
            }

            ProgramChanged |= entryProgram;
            if (direction != _heldDirection)
            {
                _heldDirection = direction;
                _heldFor = 0;
                if (entryProgram && _program.TryGet(_vehicle, out EntryGuidanceReadout flown) && flown.Mode != EntryGuidanceMode.Manual)
                {
                    // BANK MAN from the bank the program was flying (P66 rule, UX §9.3).
                    _bank = flown.FlownBank;
                    _mode = EntryGuidanceMode.Manual;
                }

                StepBank(direction);
                return;
            }

            _heldFor += frameSeconds;
            if (_heldFor > _settings.BankHoldDelay)
            {
                SetBank(_bank + direction * _settings.BankRate * frameSeconds);
            }
        }

        /// <summary>This input carrying the pilot's bank, chute switch and deploy count.</summary>
        public ControlInput Apply(ControlInput input) =>
            input.WithBank(_bank).WithParachuteArming(_arming).WithParachuteDeployRequestCount(_deploys);

        public ControlInput ApplyProgram(ControlInput effective) =>
            Apply(effective).WithEntryMode(_mode ?? effective.EntryMode);

        public void SetBank(double bank) => _bank = MathD.WrapPi(bank);

        public void StepBank(int direction) => SetBank(_bank + System.Math.Sign(direction) * _settings.BankStep);

        public void DeployNextChutes()
        {
            int count = _chutes.Read(_vehicle, _sets, out _);
            _list.Count = System.Math.Min(count, _sets.Length);
            int next = ParachuteDeployRule.NextPacked(_list);
            ParachuteDeployDecision decision = ParachuteDeployRule.Decide(next >= 0, next >= 0 && _sets[next].InsideEnvelope, _confirmLeft > 0);
            if (decision == ParachuteDeployDecision.Deploy)
            {
                _deploys++;
                _confirmLeft = 0;
            }
            else if (decision == ParachuteDeployDecision.AskAgain)
            {
                ChuteConfirmSet = _sets[next];
                _confirmLeft = _settings.ChuteConfirmSeconds;
            }
        }

        public void ToggleChuteArming()
        {
            _chutes.Read(_vehicle, _sets, out bool armed);
            _arming = armed ? ParachuteArming.Disarm : ParachuteArming.Arm;
        }

        /// <summary>A read-only view of the first <see cref="Count"/> sets (no allocation per press).</summary>
        sealed class SetList : System.Collections.Generic.IReadOnlyList<ParachuteSetReadout>
        {
            readonly ParachuteSetReadout[] _items;

            public SetList(ParachuteSetReadout[] items)
            {
                _items = items;
            }

            public int Count { get; set; }

            public ParachuteSetReadout this[int index] => _items[index];

            public System.Collections.Generic.IEnumerator<ParachuteSetReadout> GetEnumerator()
            {
                for (int i = 0; i < Count; i++)
                {
                    yield return _items[i];
                }
            }

            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }
    }
}
