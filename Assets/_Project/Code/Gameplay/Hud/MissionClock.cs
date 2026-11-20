using System;
using MessagePipe;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>When the mission started: the first clamp release or engine ignition of the active vehicle.</summary>
    public interface IMissionClock
    {
        /// <summary>Simulation time of launch, s since J2000; NaN before it.</summary>
        double LaunchTime { get; }
    }

    /// <summary>
    /// Listens for the launch events (rules §5). Session-scoped: a loaded save will carry the launch time once saves
    /// exist (M6); until then a session starts unlaunched.
    /// </summary>
    public sealed class MissionClock : IMissionClock, IDisposable
    {
        readonly IUniverseReader _universe;
        readonly IDisposable _subscriptions;

        public MissionClock(IUniverseReader universe, ISubscriber<EngineStateChanged> engines, ISubscriber<SituationChanged> situations)
        {
            _universe = universe;
            DisposableBagBuilder bag = DisposableBag.CreateBuilder();
            engines.Subscribe(OnEngine).AddTo(bag);
            situations.Subscribe(OnSituation).AddTo(bag);
            _subscriptions = bag.Build();
        }

        public double LaunchTime { get; private set; } = double.NaN;

        public void Dispose() => _subscriptions.Dispose();

        void OnEngine(EngineStateChanged e)
        {
            if (e.Change == EngineEvent.Ignited)
            {
                Launch(e.Vehicle, e.Time);
            }
        }

        void OnSituation(SituationChanged e)
        {
            if (e.From == Situation.Prelaunch)
            {
                Launch(e.Vehicle, e.Time);
            }
        }

        void Launch(VehicleId vehicle, double time)
        {
            if (double.IsNaN(LaunchTime) && vehicle == _universe.ActiveVehicleId)
            {
                LaunchTime = time;
            }
        }
    }
}
