using System;
using MessagePipe;
using Spatium.Core.VehicleSystems;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>The SYSTEMS block's rows (UX living-vehicle §2.3).</summary>
    public enum SystemsRow
    {
        Power = 0,
        Source = 1,
        Cabin = 2,
        Pools = 3,
        Rcs = 4,
        Comms = 5,
    }

    /// <summary>Which SYSTEMS rows show under the collapsed line (UX living-vehicle §2.4, §2.5), and whether the block shows in the cockpit.</summary>
    public interface ISystemsPins
    {
        /// <summary>The row shows: expanded, or pinned.</summary>
        bool Shows(SystemsRow row);

        /// <summary>The block is expanded (F6 / the header).</summary>
        bool Expanded { get; }

        /// <summary>Shown even where the block hides (the cockpit): the bus dead or a warning on a row (§2.5).</summary>
        bool Forced { get; }

        /// <summary>Changes whenever a row's visibility does.</summary>
        int Revision { get; }

        /// <summary>At or above the orbit-minimum warp the PWR row reads the per-orbit minimum (no strobing, §2.3).</summary>
        bool OrbitMinimum { get; }
    }

    /// <summary>
    /// The pinning rule (UX living-vehicle §2.4): collapsed by default; a row pins while it is at caution or warning (never recedes), for
    /// <see cref="HudSettings.SystemsPinSeconds"/> after a shadow entry / exit (the source row) or a LOS / AOS (the COMMS row) at warp up to
    /// <see cref="HudSettings.SystemsPinMaxWarp"/>, while the wings (source) or the antenna (COMMS) move, and for the pin time after a dead-band
    /// change (RCS). <c>F6</c> expands all; collapsing leaves the pins. A dead bus pins PWR and CABIN. Inside the entry a graded row pins too
    /// (its grade already relevance-filtered); on the pad nothing does.
    /// </summary>
    public sealed class SystemsPins : ISystemsPins, IFramePresenter, IDisposable
    {
        const int Rows = 6;

        readonly ISystemsReadModel _model;
        readonly ISystemsControls _controls;
        readonly IFlightHudModel _hud;
        readonly HudSettings _settings;
        readonly IDisposable _subscription;
        readonly float[] _timers = new float[Rows];
        readonly bool[] _shown = new bool[Rows];
        double _deadBand = double.NaN;
        bool _deadBandAuto, _occulted;

        public SystemsPins(ISystemsReadModel model, ISystemsControls controls, IFlightHudModel hud, HudSettings settings, ISubscriber<VehicleSystemEvent> events)
        {
            _model = model;
            _controls = controls;
            _hud = hud;
            _settings = settings;
            _subscription = events.Subscribe(OnEvent);
        }

        public bool Expanded => _controls.Expanded;
        public bool Forced { get; private set; }
        public int Revision { get; private set; }
        public bool OrbitMinimum => _hud.WarpEffective >= _settings.SystemsOrbitMinimumWarp;

        public bool Shows(SystemsRow row) => _shown[(int)row];

        public void Present(float frameSeconds)
        {
            for (int i = 0; i < Rows; i++)
            {
                _timers[i] = Math.Max(0f, _timers[i] - frameSeconds);
            }

            TrackDeadBand();
            SystemsRegime regime = _model.Regime;
            bool on = _model.HasVehicle && regime != SystemsRegime.Pad && regime != SystemsRegime.None;
            bool entry = regime == SystemsRegime.Entry;
            SystemsLevels levels = _model.Levels;
            bool dead = _model.BusDead;
            Forced = on && (dead || levels.Worst == ReadoutLevel.Warning);
            bool moving = _model.HasAppendages && _model.Appendages.Wings.Moving;
            bool dishMoving = _model.HasAppendages && _model.Appendages.Antenna.Moving;
            bool expanded = on && !entry && _controls.Expanded;
            Set(SystemsRow.Power, expanded || (on && (Pin(levels.Power) || dead)));
            Set(SystemsRow.Source, expanded || (on && !entry && (_timers[(int)SystemsRow.Source] > 0 || moving)));
            Set(SystemsRow.Cabin, expanded || (on && (Pin(levels.Cabin) || dead)));
            Set(SystemsRow.Pools, expanded || (on && Pin(levels.Pools)));
            Set(SystemsRow.Rcs, expanded || (on && (Pin(levels.Rcs) || (!entry && _timers[(int)SystemsRow.Rcs] > 0))));
            Set(SystemsRow.Comms, expanded || (on && !entry && (_timers[(int)SystemsRow.Comms] > 0 || dishMoving)));
        }

        public void Dispose() => _subscription.Dispose();

        /// <summary>
        /// A graded row pins, inside the entry too (UX gate S6 should-fix 8: a caution is never colour alone). What is not relevant there — a
        /// consequence after splashdown plus the recovery wait — is graded neutral by the read model, so it does not pin.
        /// </summary>
        static bool Pin(ReadoutLevel level) => level != ReadoutLevel.None;

        void Set(SystemsRow row, bool shown)
        {
            if (_shown[(int)row] != shown)
            {
                _shown[(int)row] = shown;
                Revision++;
            }
        }

        void TrackDeadBand()
        {
            if (!_model.HasRcs)
            {
                _deadBand = double.NaN;
                return;
            }

            double deadBand = _model.Rcs.DeadBand;
            bool auto = _model.Rcs.Automatic;
            // The pilot's change only: AUTO moving between its coasting and pointing bands is not news.
            if (!double.IsNaN(_deadBand) && (auto != _deadBandAuto || (!auto && Math.Abs(deadBand - _deadBand) > 1e-9)))
            {
                _timers[(int)SystemsRow.Rcs] = _settings.SystemsPinSeconds;
            }

            _deadBand = deadBand;
            _deadBandAuto = auto;
        }

        void OnEvent(VehicleSystemEvent e)
        {
            if (_hud.WarpEffective > _settings.SystemsPinMaxWarp)
            {
                return;
            }

            switch (e.Kind)
            {
                case VehicleSystemEventKind.EclipseEntered:
                case VehicleSystemEventKind.EclipseExited:
                    _timers[(int)SystemsRow.Source] = _settings.SystemsPinSeconds;
                    break;
                case VehicleSystemEventKind.SignalLost:
                    // S6 UX gate SF3: only an occultation (a body between the vehicle and the stations) pins LOS; no station in view (Earth
                    // orbit, the ascent) is the network's coverage and stays in the collapsed line, unpinned.
                    _occulted = !e.Body.IsNone;
                    if (_occulted)
                    {
                        _timers[(int)SystemsRow.Comms] = _settings.SystemsPinSeconds;
                    }

                    break;
                case VehicleSystemEventKind.SignalAcquired:
                    if (_occulted)
                    {
                        _timers[(int)SystemsRow.Comms] = _settings.SystemsPinSeconds;
                    }

                    _occulted = false;
                    break;
            }
        }
    }
}
