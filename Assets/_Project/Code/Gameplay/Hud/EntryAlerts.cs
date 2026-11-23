using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Recovery;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The way home's alert lines (UX return-and-entry §7.4, §8.2, §9.2, §10.2, §10.3, §12), raised into the one feed (<see cref="IAlertSink"/>)
    /// from the entry read model: the current path entering outside the corridor, the stage still covering the shield before and at the
    /// interface, the shield off the airflow, the chutes disarmed, the crew over its limit (and the exceedance once it ends), a torn set,
    /// mains held or not out, a skip-out, and the splashdown / landing report. Every number is Core's. Runs after
    /// <see cref="EntryHudModel"/> and before <see cref="AlertFeed"/> ranks the line.
    /// </summary>
    public sealed class EntryAlerts : IFramePresenter
    {
        readonly IEntryHudModel _entry;
        readonly IFlightHudModel _hud;
        readonly IAlertSink _sink;
        readonly HudSettings _settings;
        readonly bool[] _torn = new bool[8];
        int _exceedances = -1, _splashSerial = -1;
        bool _inside, _sawCapture, _wasEntry;
        int _restores;

        readonly Spatium.Core.Simulation.ISimulationCheckpoints _checkpoints;

        public EntryAlerts(IEntryHudModel entry, IFlightHudModel hud, IAlertSink sink, HudSettings settings,
            Spatium.Core.Simulation.ISimulationCheckpoints checkpoints)
        {
            _checkpoints = checkpoints;
            _entry = entry;
            _hud = hud;
            _sink = sink;
            _settings = settings;
        }

        public void Present(float frameSeconds)
        {
            bool entry = _hud.HasVehicle && !_hud.VehicleLost && _entry.Column == HudColumn.Entry;
            string body = _entry.BodyName;
            if (entry != _wasEntry || _checkpoints.RestoreCount != _restores)
            {
                // A new regime, another vehicle or a checkpoint restore (same vehicle id): the latches start again from the state.
                _restores = _checkpoints.RestoreCount;
                _sawCapture = false;
                _inside = false;
                // A new entry regime (or another vehicle): no event from before it is news.
                _wasEntry = entry;
                _exceedances = _entry.Crew.Exceedances;
                _splashSerial = _entry.SplashSerial;
                System.Array.Clear(_torn, 0, _torn.Length);
                MarkTorn(false);
            }

            Corridor(entry, body);
            Prep(entry, body);
            Crew(entry, body);
            Chutes(entry, body);
            SkipCue(entry, body);
            SkipOut(entry, body);
            Splashdown(entry, body);
        }

        /// <summary>
        /// §9.2 (S5 T8): climbing in the air, guidance's predictions — the bank flown, held, leaves the air (warning, with the exit speed and the
        /// next entry), else lift up would (the skip cue, caution, quoting guidance's bank).
        /// </summary>
        void SkipCue(bool entry, string body)
        {
            EntryGuidanceCue cue = _entry.Guidance;
            bool flying = entry && _hud.InAir && !_entry.Down && _hud.VerticalSpeed > 0;
            _sink.Hold(AlertKind.ExitPredicted, AlertLevel.Warning, flying && cue.ExitPredicted, body, cue.ExitSpeed, cue.NextEntryIn);
            _sink.Hold(AlertKind.SkipCue, AlertLevel.Caution, flying && cue.SkipPredicted && !cue.ExitPredicted, body, cue.BankCommand, double.NaN);
        }

        /// <summary>§7.4: the current path enters outside the corridor (before the interface; a sub-circular capture is no skip-out).</summary>
        void Corridor(bool entry, string body)
        {
            EntryPrediction p = _entry.Prediction;
            EntryCorridor corridor = _entry.Corridor;
            bool outside = entry && p.HasEntry && _entry.TimeToInterface > 0 && (p.Fit == EntryCorridorFit.TooSteep || p.Fit == EntryCorridorFit.TooShallow);
            double limit = p.Fit == EntryCorridorFit.TooSteep ? corridor.SteepLimit : corridor.ShallowLimit;
            // The fit (the code) names which side.
            _sink.Hold(AlertKind.EntryOutsideCorridor, AlertLevel.Caution, outside, body, p.FlightPathAngle, limit, (int)p.Fit);
        }

        /// <summary>§8.2: the stage over the shield (before and at the interface), the shield's attitude, the chutes' switch.</summary>
        void Prep(bool entry, string body)
        {
            string stage = CurrentStage();
            bool attachedSoon = entry && _entry.StageAttached && _entry.TimeToInterface > 0 && _entry.TimeToInterface < _settings.StageAttachedWarningSeconds;
            _sink.Hold(AlertKind.StageAttached, AlertLevel.Warning, attachedSoon, stage, _entry.TimeToInterface, double.NaN);

            bool inside = entry && !(_entry.TimeToInterface > 0) && _hud.InAir;
            if (inside && !_inside && _entry.StageAttached)
            {
                _sink.Raise(AlertKind.EnteringStageAttached, AlertLevel.Warning, stage, string.Empty, double.NaN, double.NaN, 0);
            }

            _inside = inside;
            // §8.2 (gate B8): the q gate is the rule — in the air with q over 100 Pa, whether or not a path to the interface is predicted.
            bool offAirflow = entry && _hud.InAir && _entry.HasShield && !_entry.StageAttached && _hud.DynamicPressure > _settings.ShieldAttitudeDynamicPressure
                              && _entry.ShieldAngle > _settings.ShieldAttitudeAngle && !_entry.Down;
            _sink.Hold(AlertKind.ShieldOffAirflow, AlertLevel.Warning, offAirflow, body, _entry.ShieldAngle, double.NaN);

            bool disarmed = inside && _entry.Chutes.Count > 0 && !_entry.ChutesArmed && !_entry.StageAttached && !_entry.Down && !AnyOut();
            _sink.Hold(AlertKind.ChutesDisarmed, AlertLevel.Caution, disarmed, body, double.NaN, double.NaN);
        }

        /// <summary>§12: a warning while over the crew limit; the exceedance (peak, duration) once the run ends.</summary>
        void Crew(bool entry, string body)
        {
            bool over = entry && _entry.AccelerationLevel == ReadoutLevel.Warning;
            _sink.Hold(AlertKind.CrewLimitHigh, AlertLevel.Warning, over, body, _entry.Acceleration, _entry.CrewLimit);
            CrewLoadReadout crew = _entry.Crew;
            if (entry && crew.Exceedances > _exceedances && _exceedances >= 0)
            {
                _sink.Raise(AlertKind.CrewLimitExceeded, AlertLevel.Warning, body, string.Empty, crew.LastExceedancePeak, crew.LastExceedanceDuration, 0,
                    crew.Limit.Acceleration);
            }

            _exceedances = crew.Exceedances;
        }

        /// <summary>§10.2: a set torn (once), mains held by the q limit, mains still packed below their band.</summary>
        void Chutes(bool entry, string body)
        {
            if (entry)
            {
                MarkTorn(true);
            }

            // The mains are the last set in deployment order (Core's order); the sets before them must be out first.
            int count = _entry.Chutes.Count;
            bool hasMains = count > 0;
            ParachuteSetReadout mains = hasMains ? _entry.Chutes[count - 1] : default;
            bool earlierOut = true;
            for (int i = 0; i < count - 1; i++)
            {
                ParachuteCanopyState state = _entry.Chutes[i].State;
                earlierOut &= state != ParachuteCanopyState.Packed && state != ParachuteCanopyState.Torn;
            }

            bool flying = entry && !_entry.Down && _hud.InAir && !_entry.StageAttached && _hud.VerticalSpeed < 0;
            bool packed = hasMains && mains.State == ParachuteCanopyState.Packed;
            bool held = flying && packed && _entry.ChutesArmed && earlierOut
                        && _hud.Altitude <= mains.AutoDeployAltitude && mains.FirstViolation == ParachuteLimit.DynamicPressure;
            _sink.Hold(AlertKind.MainsHeld, AlertLevel.Caution, held, body, _hud.DynamicPressure, hasMains ? mains.Limits.MaxDynamicPressure : double.NaN, 0,
                mains.TimeToInside);
            bool notOut = flying && packed && _hud.Altitude < mains.Limits.MinAltitude;
            _sink.Hold(AlertKind.MainsNotDeployed, AlertLevel.Warning, notOut, body, hasMains ? mains.Limits.MinAltitude : double.NaN, double.NaN);
        }

        /// <summary>Raises a set's tear once (<paramref name="raise"/>), or only notes the sets already torn.</summary>
        void MarkTorn(bool raise)
        {
            for (int i = 0; i < _entry.Chutes.Count && i < _torn.Length; i++)
            {
                ParachuteSetReadout set = _entry.Chutes[i];
                bool torn = set.State == ParachuteCanopyState.Torn;
                if (torn && !_torn[i] && raise)
                {
                    // The code: the sets after it still packed (the line says whether a parachute is left to come).
                    int toCome = 0;
                    for (int k = i + 1; k < _entry.Chutes.Count; k++)
                    {
                        toCome += _entry.Chutes[k].State == ParachuteCanopyState.Packed ? 1 : 0;
                    }

                    _sink.Raise(AlertKind.ChuteTorn, AlertLevel.Warning, set.Name, string.Empty, set.Shape.DeployDynamicPressure,
                        set.Limits.MaxDynamicPressure, toCome);
                }

                _torn[i] = torn;
            }
        }

        /// <summary>§12 skip-out: back above the interface and climbing after the air had taken hold of the capsule.</summary>
        void SkipOut(bool entry, string body)
        {
            // The capture of this entry (the model's latch inside the interface), never the flight's peak g (an ascent's would count).
            _sawCapture |= entry && _entry.Captured;
            EntryCorridor corridor = _entry.Corridor;
            bool skipped = _sawCapture && _hud.HasVehicle && !_hud.VehicleLost && corridor.Exists && _hud.Altitude > corridor.InterfaceAltitude
                           && _hud.VerticalSpeed > 0;
            // Worded once the path shows the next entry (or the capsule is well clear of the air with none).
            bool known = _entry.TimeToInterface > 0 || _hud.Altitude > corridor.InterfaceAltitude + _settings.SkipWordingMargin;
            if (skipped && known)
            {
                _sink.Raise(AlertKind.SkippedOut, AlertLevel.Advisory, body, string.Empty, _hud.ApoapsisAltitude, _entry.TimeToInterface, 0);
                _sawCapture = false;
            }
        }

        /// <summary>§10.3: the splashdown or landing, judged against the hull's limits in Core's report.</summary>
        void Splashdown(bool entry, string body)
        {
            if (_entry.SplashSerial == _splashSerial)
            {
                return;
            }

            _splashSerial = _entry.SplashSerial;
            TouchdownReport report = _entry.Splash;
            if (!entry || report == null || report.Outcome == TouchdownOutcome.Destroyed)
            {
                // A destruction is the vehicle-lost line.
                return;
            }

            bool within = report.Outcome == TouchdownOutcome.Landed;
            AlertLevel level = within ? AlertLevel.Advisory : AlertLevel.Caution;
            double second = within && report.Surface == Spatium.Core.Terrain.SurfaceKind.Water ? report.PeakAcceleration
                : within ? report.HullDestructionSpeed : report.HullHardSpeed;
            _sink.Raise(AlertKind.Splashdown, level, body, string.Empty, report.SinkRate, second, (int)report.Outcome * 10 + (int)report.Surface,
                report.Location.Latitude, report.Location.Longitude);
        }

        bool AnyOut()
        {
            for (int i = 0; i < _entry.Chutes.Count; i++)
            {
                if (_entry.Chutes[i].State != ParachuteCanopyState.Packed)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The stage that covers the shield: the stack's current (lowest) stage.</summary>
        string CurrentStage()
        {
            for (int i = 0; i < _hud.Stages.Count; i++)
            {
                if (_hud.Stages[i].Current)
                {
                    return _hud.Stages[i].Label;
                }
            }

            return "The return stage";
        }
    }
}
