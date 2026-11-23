using Spatium.Core.Mission;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// The live <see cref="ISystemEventLog"/>: publishes every fact through the event sink and, for the mission's vehicle, keeps the
    /// ones the record holds (<see cref="MissionRecord.SystemEvents"/>: everything but eclipses and forecasts); a crew lost ends the
    /// mission (<see cref="MissionEventKind.CrewLost"/>, the end time set).
    /// </summary>
    public sealed class VehicleSystemEventLog : ISystemEventLog
    {
        readonly UniverseState _universe;
        readonly ISimulationEventSink _events;

        public VehicleSystemEventLog(UniverseState universe, ISimulationEventSink events)
        {
            _universe = universe;
            _events = events;
        }

        public void Add(in VehicleSystemEvent e)
        {
            _events.Publish(in e);
            MissionRecord record = _universe.Mission;
            if (record.Vehicle != e.Vehicle || e.Vehicle == VehicleId.None || !Recorded(e.Kind))
            {
                return;
            }

            record.SystemEvents.Add(e);
            if (e.Kind == VehicleSystemEventKind.CrewLost && !record.TryGetFirst(MissionEventKind.CrewLost, out _))
            {
                record.Events.Add(new MissionEvent(MissionEventKind.CrewLost, e.Time, default, null, e.Cause, double.NaN, double.NaN, double.NaN, double.NaN,
                    Terrain.SurfaceKind.Land));
                if (double.IsNaN(record.EndTime))
                {
                    record.EndTime = e.Time;
                }
            }
        }

        static bool Recorded(VehicleSystemEventKind kind) =>
            kind != VehicleSystemEventKind.EclipseEntered && kind != VehicleSystemEventKind.EclipseExited && kind != VehicleSystemEventKind.ConsequenceAhead;
    }
}
