using System;
using MessagePipe;
using Spatium.Core.Flight;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// Keeps the active alerts: raised by simulation events (MessagePipe) and by per-frame conditions read from the HUD
    /// model. Advisories expire, event cautions expire or clear when their stage separates, condition alerts hold while
    /// true, the loss warning is sticky. Engine events are queued and worded in <see cref="Present"/>, after the model, so
    /// they quote the engine's state after the event. Fixed capacity, allocation-free except when an event names a new subject.
    /// Runs after <see cref="FlightHudModel"/> in the presenter order.
    /// </summary>
    public sealed class AlertFeed : IFramePresenter, IAlertFeed, IAlertSink, IDisposable
    {
        const int Capacity = 16;
        const int PendingCapacity = 16;

        sealed class Slot
        {
            public bool Active;
            public int Serial;
            public AlertKind Kind;
            public AlertLevel Level;
            public bool Sticky;
            public string Subject;
            public string Subject2;
            public double Value;
            public double Value2;
            public int Code;
            public float Remaining;
        }

        readonly IFlightHudModel _model;
        readonly AlertVehicleSources _vehicles;
        readonly ISimulationClockControl _clock;
        readonly IBodyPresentationCatalog _bodies;
        readonly HudSettings _settings;
        readonly IDisposable _subscriptions;
        readonly Slot[] _slots = new Slot[Capacity];
        readonly int[] _pendingPart = new int[PendingCapacity];
        readonly EngineEvent[] _pendingChange = new EngineEvent[PendingCapacity];

        int _pendingCount;
        int _nextSerial = 1;
        double _lastSurfaceSpeed = double.NaN;
        double _lastRequestedWarp = 1;
        double _lastBreakTime = double.NaN;
        string _lastBreakLabel = string.Empty;
        bool _checkWarpRefusal;
        bool _ascentEngaged;
        bool _programRunning;
        FlightProgramId _programShown;
        ProgramState _programState;
        bool _aeroLoad;

        public AlertFeed(IFlightHudModel model, AlertVehicleSources vehicles, ISimulationClockControl clock, IBodyPresentationCatalog bodies,
            HudSettings settings, AlertChannels channels)
        {
            _model = model;
            _vehicles = vehicles;
            _clock = clock;
            _bodies = bodies;
            _settings = settings;
            for (int i = 0; i < Capacity; i++)
            {
                _slots[i] = new Slot();
            }

            DisposableBagBuilder bag = DisposableBag.CreateBuilder();
            channels.Engines.Subscribe(OnEngine).AddTo(bag);
            channels.Separations.Subscribe(OnSeparated).AddTo(bag);
            channels.Destroyed.Subscribe(OnDestroyed).AddTo(bag);
            channels.ReferenceChanges.Subscribe(OnReferenceChanged).AddTo(bag);
            channels.Warp.Subscribe(OnWarp).AddTo(bag);
            channels.Broken.Subscribe(OnBroken).AddTo(bag);
            _subscriptions = bag.Build();
        }

        public bool HasAlert { get; private set; }
        public HudAlert Current { get; private set; }
        public int OthersCount { get; private set; }
        public AlertLevel HighestLevel { get; private set; }

        IUniverseReader Universe => _vehicles.Universe;

        public void Dispose() => _subscriptions.Dispose();

        public bool IsActive(AlertKind kind) => Find(kind, null) != null;

        void IAlertSink.Raise(AlertKind kind, AlertLevel level, string subject, string subject2, double value, double value2, int code) =>
            Raise(kind, level, false, subject, subject2, value, value2,
                level == AlertLevel.Warning ? _settings.EventWarningSeconds : level == AlertLevel.Caution ? _settings.CautionSeconds : _settings.AdvisorySeconds,
                code);

        void IAlertSink.Hold(AlertKind kind, AlertLevel level, bool active, string subject, double value, double value2) =>
            Hold(kind, level, active, subject, string.Empty, value, value2);

        bool IAlertSink.TryTakeStructuralFailure(double since, out string part)
        {
            part = _lastBreakLabel;
            if (!(_lastBreakTime >= since))
            {
                return false;
            }

            for (Slot slot = Find(AlertKind.StructuralFailure, null); slot != null; slot = Find(AlertKind.StructuralFailure, null))
            {
                slot.Active = false;
            }

            return true;
        }

        public void Present(float frameSeconds)
        {
            Expire(frameSeconds);
            EvaluateConditions();
            EvaluateAtmosphere();
            EvaluateStructure();
            EvaluateEngineEvents();
            EvaluateWarpRefusal();
            EvaluateAscent();
            if (_model.HasVehicle && !_model.VehicleLost && !double.IsNaN(_model.SpeedSurface))
            {
                _lastSurfaceSpeed = _model.SpeedSurface;
            }

            SelectCurrent();
        }

        void Expire(float frameSeconds)
        {
            for (int i = 0; i < Capacity; i++)
            {
                Slot slot = _slots[i];
                if (slot.Active && !float.IsPositiveInfinity(slot.Remaining))
                {
                    slot.Remaining -= frameSeconds;
                    slot.Active = slot.Remaining > 0;
                }
            }
        }

        void EvaluateConditions()
        {
            string body = _model.ReferenceBodyName;
            // Not on the ground, and not while climbing under thrust below the surface-frame ceiling (the model's rule).
            bool inFlight = _model.HasVehicle && !_model.VehicleLost && _model.TrajectoryAlertsArmed;
            double periapsis = _model.PeriapsisAltitude;

            bool impact = inFlight && periapsis < 0 && !double.IsNaN(_model.TimeToImpact);
            Hold(AlertKind.ImpactPredicted, AlertLevel.Warning, impact, body, string.Empty, periapsis, _model.TimeToImpact);

            bool atmosphere = inFlight && !impact && _model.AtmosphereHeight > 0 && periapsis >= 0
                              && periapsis < _model.AtmosphereHeight && _model.Altitude > _model.AtmosphereHeight;
            Hold(AlertKind.PeriapsisInAtmosphere, AlertLevel.Caution, atmosphere, body, string.Empty, periapsis, double.NaN);

            if (_model.HasVehicle && _model.FrameChanged)
            {
                Raise(AlertKind.SpeedFrameSwitched, AlertLevel.Advisory, false, _model.Frame == SpeedFrame.Surface ? "SRF" : "ORB",
                    body, 0, 0, _settings.AdvisorySeconds);
            }

            // The depletion caution quotes the thrust now.
            for (int i = 0; i < Capacity; i++)
            {
                if (_slots[i].Active && _slots[i].Kind == AlertKind.PropellantDepleted)
                {
                    _slots[i].Value = _model.Thrust;
                }
            }
        }

        /// <summary>The air's alerts (spec §2.7): the q·α caution while it holds, and max-Q passed once, with the marker.</summary>
        void EvaluateAtmosphere()
        {
            bool live = _model.HasVehicle && !_model.VehicleLost && _model.InAir;
            _aeroLoad = live && AerodynamicLoadRule.Caution(_aeroLoad, _model.QAlpha, _settings.QAlphaCaution, _settings.QAlphaClearFraction);
            Hold(AlertKind.AerodynamicLoad, AlertLevel.Caution, _aeroLoad, _model.ReferenceBodyName, string.Empty, _model.DynamicPressure,
                _model.AngleOfAttack);

            if (_model.MaxQPassedThisFrame)
            {
                Raise(AlertKind.MaxQPassed, AlertLevel.Advisory, false, _model.ReferenceBodyName, string.Empty, _model.MaxDynamicPressure, 0,
                    _settings.AdvisorySeconds);
            }
        }

        /// <summary>The load margin's alert at the model's grade (<see cref="IFlightHudModel.LoadLevel"/>), naming where and what.</summary>
        void EvaluateStructure()
        {
            StructuralLoadLevel grade = _model.LoadLevel;
            bool active = _model.HasVehicle && !_model.VehicleLost && grade != StructuralLoadLevel.None;
            AlertLevel level = grade == StructuralLoadLevel.Warning ? AlertLevel.Warning : AlertLevel.Caution;
            Hold(AlertKind.StructuralLoad, level, active, _model.LoadConnection, _model.LoadComponent, _model.StructuralLoad, double.NaN);
        }

        /// <summary>Words the queued engine events now that the model has read the engines' new state.</summary>
        void EvaluateEngineEvents()
        {
            if (_pendingCount == 0)
            {
                return;
            }

            if (Universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                for (int i = 0; i < _pendingCount; i++)
                {
                    WordEngineEvent(vehicle, _pendingPart[i], _pendingChange[i]);
                }
            }

            _pendingCount = 0;
        }

        void WordEngineEvent(IVehicleReader vehicle, int partInstanceId, EngineEvent change)
        {
            IPartReader part = FindPart(vehicle, partInstanceId);
            if (part == null)
            {
                // The engine left with a separated stage: its shutdown is not news.
                return;
            }

            EngineStatus engine = _vehicles.Parts.Engine(part);
            string stage = StageName(vehicle.Id, partInstanceId);
            switch (change)
            {
                case EngineEvent.Shutdown:
                    Raise(AlertKind.EngineShutdown, AlertLevel.Advisory, false, stage, string.Empty, engine.RestartsLeft, 0, _settings.AdvisorySeconds);
                    break;
                case EngineEvent.Ignited when engine.Ignitions > 1:
                    ClearKind(AlertKind.EngineShutdown);
                    Raise(AlertKind.EngineRelit, AlertLevel.Advisory, false, stage, string.Empty, engine.RestartsLeft, 0, _settings.AdvisorySeconds);
                    break;
                case EngineEvent.RestartUnavailable:
                    Raise(AlertKind.EngineRestartUnavailable, AlertLevel.Caution, false, stage, string.Empty, 0, 0, _settings.CautionSeconds);
                    break;
            }
        }

        string StageName(VehicleId vehicle, int partInstanceId)
        {
            int activation = _vehicles.Stages.ActivationOf(vehicle, partInstanceId);
            return activation >= 0 ? "S" + (activation + 1) : "Engine";
        }

        static IPartReader FindPart(IVehicleReader vehicle, int partInstanceId)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (vehicle.Parts[i].InstanceId == partInstanceId)
                {
                    return vehicle.Parts[i];
                }
            }

            return null;
        }

        void EvaluateWarpRefusal()
        {
            // A press is judged a frame later, once the coordinator has applied (or capped) it.
            if (_checkWarpRefusal)
            {
                _checkWarpRefusal = false;
                if (_clock.RequestedWarpRate > _clock.WarpRate && _clock.WarpRate > 0)
                {
                    RaiseWarpLimited(_clock.WarpRate);
                }
            }

            if (_clock.RequestedWarpRate != _lastRequestedWarp)
            {
                _lastRequestedWarp = _clock.RequestedWarpRate;
                _checkWarpRefusal = true;
            }
        }

        /// <summary>"Warp limited to …", worded from the same limit the ladder shows (Core's <c>IWarpLimits</c>).</summary>
        void RaiseWarpLimited(double rate)
        {
            Raise(AlertKind.WarpLimited, AlertLevel.Advisory, false, _model.WarpLimitBody, string.Empty, rate, _model.WarpLimitAltitude,
                _settings.AdvisorySeconds, (int)_model.WarpLimitReason);
        }

        void EvaluateAscent()
        {
            EvaluateProgram();
            if (_model.AscentEngaged == _ascentEngaged)
            {
                return;
            }

            _ascentEngaged = _model.AscentEngaged;
            ClearKind(AlertKind.AscentEngaged);
            ClearKind(AlertKind.AscentDisengaged);
            ClearKind(AlertKind.AscentComplete);
            ClearKind(AlertKind.AscentStagesSpent);
            ClearKind(AlertKind.AscentOrbitMissed);
            if (_ascentEngaged)
            {
                Raise(AlertKind.AscentEngaged, AlertLevel.Advisory, false, string.Empty, string.Empty, 0, 0, _settings.AdvisorySeconds);
            }
            else if (_model.AscentCompleted)
            {
                // The program finished on its own: quote the orbit it left the vehicle on.
                Raise(AlertKind.AscentComplete, AlertLevel.Advisory, false, _model.ReferenceBodyName, string.Empty,
                    _model.ApoapsisAltitude, _model.PeriapsisAltitude, _settings.AdvisorySeconds);
            }
            else if (_model.Program.Outcome == ProgramOutcome.AscentStagesSpent || _model.Program.Outcome == ProgramOutcome.OrbitMissed)
            {
                // It let go short of its orbit: a caution quoting the orbit the vehicle is left on.
                AlertKind kind = _model.Program.Outcome == ProgramOutcome.AscentStagesSpent ? AlertKind.AscentStagesSpent : AlertKind.AscentOrbitMissed;
                Raise(kind, AlertLevel.Caution, false, _model.ReferenceBodyName, string.Empty, _model.ApoapsisAltitude, _model.PeriapsisAltitude,
                    _settings.CautionSeconds);
            }
            else if (_model.Program.Outcome == ProgramOutcome.InterruptedByPilot || _model.Program.Outcome == ProgramOutcome.None)
            {
                Raise(AlertKind.AscentDisengaged, AlertLevel.Advisory, false, string.Empty, string.Empty, 0, 0, _settings.AdvisorySeconds);
            }
        }

        /// <summary>
        /// The flight computer's other lines (planning UX §6.2, §4.4, §7.6): EXEC/DESCENT engaged, any program's ending the ascent
        /// alerts do not word, and refusals — raised once per change of the program's state, as Core's ids with their numbers.
        /// </summary>
        void EvaluateProgram()
        {
            ProgramStatus status = _model.Program;
            bool running = status.State == ProgramState.Armed || status.State == ProgramState.Active || status.State == ProgramState.Hold;
            FlightProgramId program = status.Program;
            if (running == _programRunning && program == _programShown && status.State == _programState)
            {
                return;
            }

            bool started = running && (!_programRunning || program != _programShown);
            bool ended = !running && (_programRunning || status.State == ProgramState.Refused) && status.State != _programState;
            _programRunning = running;
            _programShown = program;
            _programState = status.State;
            if (started && program != FlightProgramId.Ascent)
            {
                ClearKind(AlertKind.ProgramEnded);
                ClearKind(AlertKind.ProgramRefused);
                Raise(AlertKind.ProgramEngaged, AlertLevel.Advisory, false, string.Empty, string.Empty, 0, 0, _settings.AdvisorySeconds, (int)program);
                return;
            }

            if (!ended)
            {
                return;
            }

            if (status.State == ProgramState.Refused)
            {
                Raise(AlertKind.ProgramRefused, AlertLevel.Advisory, false, _model.ReferenceBodyName, status.Refusal.Index.ToString(),
                    status.Refusal.Value1, status.Refusal.Value2, _settings.AdvisorySeconds, (int)program * 1000 + (int)status.Refusal.Kind);
                return;
            }

            // The ascent's completion, stages-spent and orbit-missed have their own lines (EvaluateAscent).
            bool ascentWorded = program == FlightProgramId.Ascent && (status.Outcome == ProgramOutcome.Completed
                || status.Outcome == ProgramOutcome.AscentStagesSpent || status.Outcome == ProgramOutcome.OrbitMissed
                || status.Outcome == ProgramOutcome.InterruptedByPilot);
            if (!ascentWorded && status.Outcome != ProgramOutcome.None)
            {
                bool caution = status.Outcome != ProgramOutcome.Completed && status.Outcome != ProgramOutcome.Landed
                               && status.Outcome != ProgramOutcome.InterruptedByPilot;
                Raise(AlertKind.ProgramEnded, caution ? AlertLevel.Caution : AlertLevel.Advisory, false, _model.ReferenceBodyName, string.Empty,
                    status.Report.Value1, status.Report.Value2, caution ? _settings.CautionSeconds : _settings.AdvisorySeconds,
                    (int)program * 1000 + (int)status.Outcome);
            }
        }

        void ClearKind(AlertKind kind)
        {
            for (int i = 0; i < Capacity; i++)
            {
                if (_slots[i].Active && _slots[i].Kind == kind)
                {
                    _slots[i].Active = false;
                }
            }
        }

        void SelectCurrent()
        {
            Slot best = null;
            int active = 0;
            for (int i = 0; i < Capacity; i++)
            {
                Slot slot = _slots[i];
                if (!slot.Active)
                {
                    continue;
                }

                active++;
                if (best == null || slot.Level > best.Level || (slot.Level == best.Level && slot.Serial > best.Serial))
                {
                    best = slot;
                }
            }

            HasAlert = best != null;
            OthersCount = System.Math.Max(0, active - 1);
            if (best != null)
            {
                HighestLevel = best.Level;
                Current = new HudAlert(best.Serial, best.Kind, best.Level, best.Sticky, best.Subject, best.Subject2, best.Value, best.Value2, best.Code);
            }
        }

        /// <summary>A condition alert: present while <paramref name="active"/>, its level, subjects and values refreshed each frame.</summary>
        void Hold(AlertKind kind, AlertLevel level, bool active, string subject, string subject2, double value, double value2)
        {
            Slot slot = Find(kind, null);
            if (!active)
            {
                if (slot != null)
                {
                    slot.Active = false;
                }

                return;
            }

            if (slot == null)
            {
                Raise(kind, level, false, subject, subject2, value, value2, float.PositiveInfinity);
                return;
            }

            if (slot.Level != level)
            {
                // A change of level is a new alert on the line (it may now outrank another).
                slot.Level = level;
                slot.Serial = _nextSerial++;
            }

            slot.Subject = subject ?? string.Empty;
            slot.Subject2 = subject2 ?? string.Empty;
            slot.Value = value;
            slot.Value2 = value2;
        }

        void Raise(AlertKind kind, AlertLevel level, bool sticky, string subject, string subject2, double value, double value2, float lifetime, int code = 0)
        {
            Slot slot = Find(kind, subject) ?? Free();
            bool fresh = !slot.Active || slot.Kind != kind;
            slot.Active = true;
            slot.Kind = kind;
            slot.Level = level;
            slot.Sticky = sticky;
            slot.Subject = subject ?? string.Empty;
            slot.Subject2 = subject2 ?? string.Empty;
            slot.Value = value;
            slot.Value2 = value2;
            slot.Code = code;
            slot.Remaining = sticky ? float.PositiveInfinity : lifetime;
            if (fresh)
            {
                slot.Serial = _nextSerial++;
            }
        }

        /// <summary>The active slot of this kind (and subject, unless null).</summary>
        Slot Find(AlertKind kind, string subject)
        {
            for (int i = 0; i < Capacity; i++)
            {
                Slot slot = _slots[i];
                if (slot.Active && slot.Kind == kind && (subject == null || string.Equals(slot.Subject, subject, StringComparison.Ordinal)))
                {
                    return slot;
                }
            }

            return null;
        }

        /// <summary>A free slot, or the oldest non-sticky one when all are in use.</summary>
        Slot Free()
        {
            Slot oldest = null;
            for (int i = 0; i < Capacity; i++)
            {
                Slot slot = _slots[i];
                if (!slot.Active)
                {
                    return slot;
                }

                if (!slot.Sticky && (oldest == null || slot.Serial < oldest.Serial))
                {
                    oldest = slot;
                }
            }

            return oldest ?? _slots[0];
        }

        void OnEngine(EngineStateChanged e)
        {
            if (e.Vehicle != Universe.ActiveVehicleId)
            {
                return;
            }

            if (e.Change == EngineEvent.FlamedOut)
            {
                int activation = _vehicles.Stages.ActivationOf(e.Vehicle, e.PartInstanceId);
                string stage = activation >= 0 ? "S" + (activation + 1) : "Engine";
                if (Find(AlertKind.PropellantDepleted, stage) == null)
                {
                    Raise(AlertKind.PropellantDepleted, AlertLevel.Caution, false, stage, string.Empty, _model.Thrust, 0, _settings.CautionSeconds);
                }

                return;
            }

            // Shutdown, relight, restart refused: worded after the model has read the engines (Present).
            if (_pendingCount < PendingCapacity)
            {
                _pendingPart[_pendingCount] = e.PartInstanceId;
                _pendingChange[_pendingCount] = e.Change;
                _pendingCount++;
            }
        }

        void OnSeparated(StageSeparated e)
        {
            if (e.Vehicle != Universe.ActiveVehicleId)
            {
                return;
            }

            // A spent stage gone is the depletion resolved.
            for (int i = 0; i < Capacity; i++)
            {
                if (_slots[i].Active && _slots[i].Kind == AlertKind.PropellantDepleted)
                {
                    _slots[i].Active = false;
                }
            }

            // A piece without engines going away on purpose is a jettison (a fairing); a break-up says so itself.
            if (e.Time == _lastBreakTime || !Universe.TryGetVehicle(e.Separated, out IVehicleReader piece) || HasEngine(piece))
            {
                return;
            }

            IPartReader part = FindPart(piece, e.PartInstanceId);
            if (part == null && piece.Parts.Count > 0)
            {
                part = piece.Parts[0];
            }

            if (part != null)
            {
                Raise(AlertKind.Jettisoned, AlertLevel.Advisory, false, _vehicles.Parts.Name(part), string.Empty, 0, 0, _settings.AdvisorySeconds);
            }
        }

        bool HasEngine(IVehicleReader vehicle)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (_vehicles.Parts.Engine(vehicle.Parts[i]).HasEngine)
                {
                    return true;
                }
            }

            return false;
        }

        void OnBroken(PartBroken e)
        {
            if (e.Vehicle != Universe.ActiveVehicleId)
            {
                return;
            }

            _lastBreakTime = e.Time;
            IPartReader part = FindPartAnywhere(e.Vehicle, e.PartInstanceId);
            string label = part != null ? _vehicles.Parts.Label(part) : "structure";
            _lastBreakLabel = label;
            Raise(AlertKind.StructuralFailure, AlertLevel.Warning, false, label, LoadComponentLabels.For(e.Component), 0, 0, _settings.EventWarningSeconds);
        }

        /// <summary>The part on the vehicle that broke, or (once the pieces have separated) on whichever vehicle holds it now.</summary>
        IPartReader FindPartAnywhere(VehicleId vehicle, int partInstanceId)
        {
            if (Universe.TryGetVehicle(vehicle, out IVehicleReader owner))
            {
                IPartReader part = FindPart(owner, partInstanceId);
                if (part != null)
                {
                    return part;
                }
            }

            System.Collections.Generic.IReadOnlyList<IVehicleReader> vehicles = Universe.Vehicles;
            for (int i = 0; i < vehicles.Count; i++)
            {
                IPartReader part = FindPart(vehicles[i], partInstanceId);
                if (part != null)
                {
                    return part;
                }
            }

            return null;
        }

        void OnDestroyed(VehicleDestroyed e)
        {
            if (e.Vehicle == Universe.ActiveVehicleId)
            {
                Raise(AlertKind.VehicleDestroyed, AlertLevel.Warning, true, _model.ReferenceBodyName, string.Empty, _lastSurfaceSpeed, 0, 0);
            }
        }

        void OnReferenceChanged(ReferenceBodyChanged e)
        {
            if (e.Vehicle != Universe.ActiveVehicleId)
            {
                return;
            }

            CelestialBodyAsset to = _bodies.Get(e.To);
            CelestialBodyAsset from = _bodies.Get(e.From);
            bool entered = to.Parent == from;
            Raise(entered ? AlertKind.SphereOfInfluenceEntered : AlertKind.SphereOfInfluenceLeft, AlertLevel.Advisory, false,
                to.DisplayName, from.DisplayName, 0, 0, _settings.AdvisorySeconds);
        }

        void OnWarp(WarpRateChanged e)
        {
            if (e.To > 0 && e.To < _clock.RequestedWarpRate)
            {
                RaiseWarpLimited(e.To);
            }
        }
    }
}
