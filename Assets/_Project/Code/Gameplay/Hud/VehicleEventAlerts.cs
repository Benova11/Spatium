using System;
using MessagePipe;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Bodies;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The alert feed's simulation events about the active vehicle (split from <see cref="AlertFeed"/>, gate-4 size leftover): engine
    /// shutdowns, relights and refused restarts (queued, worded after the model has read the engines' new state), propellant depleted,
    /// jettisons, structural failures and sphere-of-influence changes, raised into the feed's board. Allocation-free except when an event
    /// names a new subject.
    /// </summary>
    sealed class VehicleEventAlerts : IDisposable
    {
        const int PendingCapacity = 16;

        readonly AlertBoard _board;
        readonly IFlightHudModel _model;
        readonly AlertVehicleSources _vehicles;
        readonly IBodyPresentationCatalog _bodies;
        readonly HudSettings _settings;
        readonly IDisposable _subscriptions;
        readonly int[] _pendingPart = new int[PendingCapacity];
        readonly EngineEvent[] _pendingChange = new EngineEvent[PendingCapacity];
        int _pendingCount;

        public VehicleEventAlerts(AlertBoard board, IFlightHudModel model, AlertVehicleSources vehicles, IBodyPresentationCatalog bodies, HudSettings settings,
            AlertChannels channels)
        {
            _board = board;
            _model = model;
            _vehicles = vehicles;
            _bodies = bodies;
            _settings = settings;

            DisposableBagBuilder bag = DisposableBag.CreateBuilder();
            channels.Engines.Subscribe(OnEngine).AddTo(bag);
            channels.Separations.Subscribe(OnSeparated).AddTo(bag);
            channels.ReferenceChanges.Subscribe(OnReferenceChanged).AddTo(bag);
            channels.Broken.Subscribe(OnBroken).AddTo(bag);
            _subscriptions = bag.Build();
        }

        /// <summary>When the active vehicle last broke (simulation time, s; NaN for never) and the broken part's label.</summary>
        public double LastBreakTime { get; private set; } = double.NaN;

        public string LastBreakLabel { get; private set; } = string.Empty;

        IUniverseReader Universe => _vehicles.Universe;

        public void Dispose() => _subscriptions.Dispose();

        /// <summary>A checkpoint restore: the queued engine events are not of the restored state.</summary>
        public void Reset() => _pendingCount = 0;

        /// <summary>Words the queued engine events now that the model has read the engines' new state.</summary>
        public void Evaluate()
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
                    _board.Raise(AlertKind.EngineShutdown, AlertLevel.Advisory, false, stage, string.Empty, engine.RestartsLeft, 0, _settings.AdvisorySeconds);
                    break;
                case EngineEvent.Ignited when engine.Ignitions > 1:
                    _board.ClearKind(AlertKind.EngineShutdown);
                    _board.Raise(AlertKind.EngineRelit, AlertLevel.Advisory, false, stage, string.Empty, engine.RestartsLeft, 0, _settings.AdvisorySeconds);
                    break;
                case EngineEvent.RestartUnavailable:
                    _board.Raise(AlertKind.EngineRestartUnavailable, AlertLevel.Caution, false, stage, string.Empty, 0, 0, _settings.CautionSeconds);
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

        void OnEngine(EngineStateChanged e)
        {
            if (e.Vehicle != Universe.ActiveVehicleId)
            {
                return;
            }

            if (e.Change == EngineEvent.FlamedOut)
            {
                string stage = StageName(e.Vehicle, e.PartInstanceId);
                if (!_board.IsActive(AlertKind.PropellantDepleted, stage))
                {
                    _board.Raise(AlertKind.PropellantDepleted, AlertLevel.Caution, false, stage, string.Empty, _model.Thrust, 0, _settings.CautionSeconds);
                }

                return;
            }

            // Shutdown, relight, restart refused: worded after the model has read the engines (Evaluate).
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
            _board.ClearKind(AlertKind.PropellantDepleted);

            // A piece without engines going away on purpose is a jettison (a fairing); a break-up says so itself.
            if (e.Time == LastBreakTime || !Universe.TryGetVehicle(e.Separated, out IVehicleReader piece) || HasEngine(piece))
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
                _board.Raise(AlertKind.Jettisoned, AlertLevel.Advisory, false, _vehicles.Parts.Name(part), string.Empty, 0, 0, _settings.AdvisorySeconds);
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

            LastBreakTime = e.Time;
            IPartReader part = FindPartAnywhere(e.Vehicle, e.PartInstanceId);
            LastBreakLabel = part != null ? _vehicles.Parts.Label(part) : "structure";
            _board.Raise(AlertKind.StructuralFailure, AlertLevel.Warning, false, LastBreakLabel, LoadComponentLabels.For(e.Component), 0, 0,
                _settings.EventWarningSeconds);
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

        void OnReferenceChanged(ReferenceBodyChanged e)
        {
            if (e.Vehicle != Universe.ActiveVehicleId)
            {
                return;
            }

            CelestialBodyAsset to = _bodies.Get(e.To);
            CelestialBodyAsset from = _bodies.Get(e.From);
            bool entered = to.Parent == from;
            _board.Raise(entered ? AlertKind.SphereOfInfluenceEntered : AlertKind.SphereOfInfluenceLeft, AlertLevel.Advisory, false,
                to.DisplayName, from.DisplayName, 0, 0, _settings.AdvisorySeconds);
        }
    }
}
