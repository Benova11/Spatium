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
    /// Listens for the launch events (rules §5); after a load or revert takes the restored mission record's launch time (S6 T6b).
    /// </summary>
    public sealed class MissionClock : IMissionClock, ICheckpointRestoreListener, IDisposable
    {
        readonly IUniverseReader _universe;
        readonly Spatium.Core.Mission.IMissionRecordReader _mission;
        readonly IDisposable _subscriptions;

        public MissionClock(IUniverseReader universe, Spatium.Core.Mission.IMissionRecordReader mission, ISubscriber<EngineStateChanged> engines,
            ISubscriber<SituationChanged> situations)
        {
            _universe = universe;
            _mission = mission;
            DisposableBagBuilder bag = DisposableBag.CreateBuilder();
            engines.Subscribe(OnEngine).AddTo(bag);
            situations.Subscribe(OnSituation).AddTo(bag);
            _subscriptions = bag.Build();
        }

        public double LaunchTime { get; private set; } = double.NaN;

        public void Dispose() => _subscriptions.Dispose();

        /// <summary>
        /// A load or revert (S6 T6b): the launch time is the restored mission record's — the saved flight's lift-off, or none back on the pad —
        /// when the record follows the active vehicle; else none (a record of another vehicle, or none: the flight before the restore is not
        /// this one, so its launch time is not kept). The events only latch a launch seen in this session.
        /// </summary>
        public void OnCheckpointRestored()
        {
            Spatium.Core.Mission.MissionRecord record = _mission.Record;
            LaunchTime = record != null && record.Vehicle == _universe.ActiveVehicleId ? record.LaunchTime : double.NaN;
        }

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
