using System;
using MessagePipe;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>The simulation channels the alert feed listens to, as one dependency (rules §5).</summary>
    public sealed class AlertChannels
    {
        public AlertChannels(ISubscriber<EngineStateChanged> engines, ISubscriber<StageSeparated> separations,
            ISubscriber<VehicleDestroyed> destroyed, ISubscriber<ReferenceBodyChanged> referenceChanges, ISubscriber<WarpRateChanged> warp)
        {
            Engines = engines;
            Separations = separations;
            Destroyed = destroyed;
            ReferenceChanges = referenceChanges;
            Warp = warp;
        }

        public ISubscriber<EngineStateChanged> Engines { get; }
        public ISubscriber<StageSeparated> Separations { get; }
        public ISubscriber<VehicleDestroyed> Destroyed { get; }
        public ISubscriber<ReferenceBodyChanged> ReferenceChanges { get; }
        public ISubscriber<WarpRateChanged> Warp { get; }
    }

    /// <summary>
    /// Keeps the active alerts: raised by simulation events (MessagePipe) and by per-frame conditions read from the HUD
    /// model. Advisories expire, event cautions expire or clear when their stage separates, condition alerts hold while
    /// true, the loss warning is sticky. Fixed capacity, allocation-free except when an event names a new subject.
    /// Runs after <see cref="FlightHudModel"/> in the presenter order.
    /// </summary>
    public sealed class AlertFeed : IFramePresenter, IAlertFeed, IDisposable
    {
        const int Capacity = 12;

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
        readonly IUniverseReader _universe;
        readonly IStageStack _stages;
        readonly ISimulationClockControl _clock;
        readonly IBodyPresentationCatalog _bodies;
        readonly HudSettings _settings;
        readonly IDisposable _subscriptions;
        readonly Slot[] _slots = new Slot[Capacity];

        int _nextSerial = 1;
        double _lastSurfaceSpeed = double.NaN;
        double _lastRequestedWarp = 1;
        bool _checkWarpRefusal;
        bool _ascentEngaged;

        public AlertFeed(IFlightHudModel model, IUniverseReader universe, IStageStack stages, ISimulationClockControl clock,
            IBodyPresentationCatalog bodies, HudSettings settings, AlertChannels channels)
        {
            _model = model;
            _universe = universe;
            _stages = stages;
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
            _subscriptions = bag.Build();
        }

        public bool HasAlert { get; private set; }
        public HudAlert Current { get; private set; }
        public int OthersCount { get; private set; }
        public AlertLevel HighestLevel { get; private set; }

        public void Dispose() => _subscriptions.Dispose();

        public void Present(float frameSeconds)
        {
            Expire(frameSeconds);
            EvaluateConditions();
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
            Hold(AlertKind.ImpactPredicted, AlertLevel.Warning, impact, body, periapsis, _model.TimeToImpact);

            bool atmosphere = inFlight && !impact && _model.AtmosphereHeight > 0 && periapsis >= 0
                              && periapsis < _model.AtmosphereHeight && _model.Altitude > _model.AtmosphereHeight;
            Hold(AlertKind.PeriapsisInAtmosphere, AlertLevel.Caution, atmosphere, body, periapsis, double.NaN);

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
            if (_model.AscentEngaged == _ascentEngaged)
            {
                return;
            }

            _ascentEngaged = _model.AscentEngaged;
            ClearKind(AlertKind.AscentEngaged);
            ClearKind(AlertKind.AscentDisengaged);
            ClearKind(AlertKind.AscentComplete);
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
            else
            {
                Raise(AlertKind.AscentDisengaged, AlertLevel.Advisory, false, string.Empty, string.Empty, 0, 0, _settings.AdvisorySeconds);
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

        /// <summary>A condition alert: present while <paramref name="active"/>, values refreshed each frame.</summary>
        void Hold(AlertKind kind, AlertLevel level, bool active, string subject, double value, double value2)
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
                Raise(kind, level, false, subject, string.Empty, value, value2, float.PositiveInfinity);
                return;
            }

            slot.Subject = subject;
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
            if (e.Change != EngineEvent.FlamedOut || e.Vehicle != _universe.ActiveVehicleId)
            {
                return;
            }

            int activation = _stages.ActivationOf(e.Vehicle, e.PartInstanceId);
            string stage = activation >= 0 ? "S" + (activation + 1) : "Engine";
            if (Find(AlertKind.PropellantDepleted, stage) == null)
            {
                Raise(AlertKind.PropellantDepleted, AlertLevel.Caution, false, stage, string.Empty, _model.Thrust, 0, _settings.CautionSeconds);
            }
        }

        void OnSeparated(StageSeparated e)
        {
            if (e.Vehicle != _universe.ActiveVehicleId)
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
        }

        void OnDestroyed(VehicleDestroyed e)
        {
            if (e.Vehicle == _universe.ActiveVehicleId)
            {
                Raise(AlertKind.VehicleDestroyed, AlertLevel.Warning, true, _model.ReferenceBodyName, string.Empty, _lastSurfaceSpeed, 0, 0);
            }
        }

        void OnReferenceChanged(ReferenceBodyChanged e)
        {
            if (e.Vehicle != _universe.ActiveVehicleId)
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
