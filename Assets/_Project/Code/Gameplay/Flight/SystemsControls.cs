using Spatium.Core.Flight;
using Spatium.Core.Vehicles;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Flight
{
    /// <summary>
    /// The living vehicle's controls (UX living-vehicle §4): <c>Alt+U</c> the solar wings, <c>Alt+H</c> the high-gain antenna, <c>Alt+B</c> the
    /// dead-band, <c>F6</c> the SYSTEMS block. The same actions serve the keys, the HUD's clicks and scripted runs.
    /// </summary>
    public interface ISystemsControls
    {
        /// <summary>The dead-band the pilot chose, rad (0: AUTO).</summary>
        double DeadBand { get; }

        /// <summary>The SYSTEMS block is expanded (F6 or a click on its header).</summary>
        bool Expanded { get; }

        void ToggleWings();
        void ToggleAntenna();
        void CycleDeadBand();
        void ToggleExpanded();

        /// <summary>The last deploy refused (its advisory names why, §4): family 0 wings / 1 antenna; changes <see cref="RefusalSerial"/>.</summary>
        int RefusalSerial { get; }
        int RefusalFamily { get; }
        DeployRefusal Refusal { get; }
        double RefusalAcceleration { get; }
        double RefusalLimit { get; }
    }

    /// <summary>The flight-control presenter's side of <see cref="ISystemsControls"/>: the frame's keys in, the pilot's choices onto the input.</summary>
    public interface ISystemsControlInput
    {
        void Begin(VehicleId vehicle);
        void Update(in FlightInputFrame input);
        ControlInput Apply(in ControlInput input);
        bool Differs(in ControlInput input);
    }

    /// <summary>No systems keys (a vehicle flown without the living vehicle's controls; tests): the input passes unchanged.</summary>
    public sealed class NullSystemsControlInput : ISystemsControlInput
    {
        public static readonly NullSystemsControlInput Instance = new NullSystemsControlInput();

        public void Begin(VehicleId vehicle)
        {
        }

        public void Update(in FlightInputFrame input)
        {
        }

        public ControlInput Apply(in ControlInput input) => input;

        public bool Differs(in ControlInput input) => false;
    }

    /// <summary>
    /// The reference <see cref="ISystemsControls"/>: reads the keys once a frame for the flight-control presenter and puts the pilot's choices on
    /// the vehicle's <see cref="ControlInput"/> — the dead-band always, a deploy / stow command until a step has moved the family's target (like the
    /// legs). A deploy the mechanisms would refuse is not sent: the refusal is kept for its advisory (the systems alerts word it) (<see cref="IAppendageReadouts"/>, Core's rule).
    /// </summary>
    public sealed class SystemsControls : ISystemsControls, ISystemsControlInput
    {
        readonly IAppendageReadouts _appendages;
        readonly IAttitudePropellantReadouts _rcs;
        readonly FlightControlSettings _settings;
        VehicleId _vehicle;
        DeployCommand _wings, _antenna;
        int _step = -1;

        public SystemsControls(IAppendageReadouts appendages, IAttitudePropellantReadouts rcs, FlightControlSettings settings)
        {
            _appendages = appendages;
            _rcs = rcs;
            _settings = settings;
        }

        public double DeadBand { get; private set; }
        public bool Expanded { get; private set; }
        public int RefusalSerial { get; private set; }
        public int RefusalFamily { get; private set; }
        public DeployRefusal Refusal { get; private set; }
        public double RefusalAcceleration { get; private set; }
        public double RefusalLimit { get; private set; }

        /// <summary>A new active vehicle (or the same after a restore): its own dead-band, no command in flight.</summary>
        public void Begin(VehicleId vehicle)
        {
            _vehicle = vehicle;
            _wings = _antenna = DeployCommand.None;
            DeadBand = _rcs.TryGet(vehicle, out AttitudePropellantReadout rcs) && !rcs.Automatic ? rcs.DeadBand : 0;
            _step = -1;
            for (int i = 0; DeadBand > 0 && i < _settings.DeadBandSteps; i++)
            {
                _step = System.Math.Abs(_settings.DeadBandStep(i) - DeadBand) < 1e-9 ? i : _step;
            }
        }

        /// <summary>This frame's keys; a command clears once the family's target is where it was sent.</summary>
        public void Update(in FlightInputFrame input)
        {
            if (input.WingsToggle) ToggleWings();
            if (input.AntennaToggle) ToggleAntenna();
            if (input.DeadBandCycle) CycleDeadBand();
            if (input.SystemsToggle) ToggleExpanded();
            if ((_wings != DeployCommand.None || _antenna != DeployCommand.None) && _appendages.TryGet(_vehicle, out AppendageReadout now))
            {
                _wings = Reached(now.Wings, _wings) ? DeployCommand.None : _wings;
                _antenna = Reached(now.Antenna, _antenna) ? DeployCommand.None : _antenna;
            }
        }

        /// <summary>The pilot's choices on <paramref name="input"/>.</summary>
        public ControlInput Apply(in ControlInput input) => input.WithDeadBand(DeadBand).WithAppendages(_wings, _antenna);

        /// <summary>True when <paramref name="input"/> lacks the pilot's choices (a program's command to write back).</summary>
        public bool Differs(in ControlInput input) => input.DeadBand != DeadBand || input.Wings != _wings || input.Antenna != _antenna;

        public void ToggleWings() => _wings = Toggle(family => family.Wings, 0);

        public void ToggleAntenna() => _antenna = Toggle(family => family.Antenna, 1);

        public void CycleDeadBand()
        {
            _step = _step + 1 >= _settings.DeadBandSteps ? -1 : _step + 1;
            DeadBand = _step < 0 ? 0 : _settings.DeadBandStep(_step);
        }

        public void ToggleExpanded() => Expanded = !Expanded;

        DeployCommand Toggle(System.Func<AppendageReadout, AppendageFamily> pick, int family)
        {
            if (!_appendages.TryGet(_vehicle, out AppendageReadout readout))
            {
                return DeployCommand.None;
            }

            AppendageFamily f = pick(readout);
            if (f.Count == 0)
            {
                return DeployCommand.None;
            }

            bool deploy = f.Target == DeployTarget.Stowed;
            // Stowing needs the bus too (Core's rule); a deploy every refusal (§4).
            DeployRefusal refusal = deploy ? f.Refusal : f.Refusal == DeployRefusal.NoPower ? DeployRefusal.NoPower : DeployRefusal.None;
            if (refusal != DeployRefusal.None)
            {
                RefusalFamily = family;
                Refusal = refusal;
                RefusalAcceleration = readout.SensedAcceleration;
                RefusalLimit = f.LoadLimit;
                RefusalSerial++;
                return DeployCommand.None;
            }

            return deploy ? DeployCommand.Deploy : DeployCommand.Stow;
        }

        static bool Reached(in AppendageFamily family, DeployCommand command) =>
            command == DeployCommand.None || family.Count == 0
            || (command == DeployCommand.Deploy ? family.Target == DeployTarget.Deployed : family.Target == DeployTarget.Stowed);
    }
}
