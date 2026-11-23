namespace Spatium.Core.VehicleSystems
{
    /// <summary>Which leads a consequence stops warp at (UX living-vehicle §7).</summary>
    public enum WarpStop
    {
        /// <summary>Passes through (eclipse, LOS/AOS, food).</summary>
        None = 0,

        /// <summary>Stops when it happens.</summary>
        At = 1,

        /// <summary>Stops at the short lead (1 h) before it, and when it happens.</summary>
        ShortLead = 2,

        /// <summary>Stops at every lead (24 h, 1 h) before it, and when it happens.</summary>
        AllLeads = 3,
    }

    /// <summary>The one table of how each vehicle-system event treats warp (UX living-vehicle §7 "Stops").</summary>
    public static class SystemEventTable
    {
        public static WarpStop StopFor(VehicleSystemEventKind kind)
        {
            switch (kind)
            {
                case VehicleSystemEventKind.BusDead:
                case VehicleSystemEventKind.OxygenSupplyExhausted:
                case VehicleSystemEventKind.WaterExhausted:
                case VehicleSystemEventKind.LithiumHydroxideExhausted:
                    return WarpStop.AllLeads;
                case VehicleSystemEventKind.CrewLost:
                    return WarpStop.ShortLead;
                case VehicleSystemEventKind.BusRestored:
                case VehicleSystemEventKind.CarbonDioxideLevel:
                case VehicleSystemEventKind.CabinOxygenLow:
                case VehicleSystemEventKind.CrewImpaired:
                case VehicleSystemEventKind.RcsLow:
                case VehicleSystemEventKind.RcsEmpty:
                case VehicleSystemEventKind.AppendageLost:
                case VehicleSystemEventKind.ReserveOpened:
                case VehicleSystemEventKind.CarbonDioxideRemovalStopped:
                    return WarpStop.At;
                default:
                    return WarpStop.None;
            }
        }
    }
}
