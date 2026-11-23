namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// Where a rule reports what happened over its advance: live, to the event sink and the mission record
    /// (<see cref="VehicleSystemEventLog"/>); in a forecast, to the forecast's list of stops.
    /// </summary>
    public interface ISystemEventLog
    {
        void Add(in VehicleSystemEvent e);
    }
}
