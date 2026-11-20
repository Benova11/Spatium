using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// DESCENT's <see cref="IWarpEventSchedule"/> (brief §H "warp near terrain"; UX §7.5 "warp allowed to PDI − 60 s"): while the
    /// active vehicle's DESCENT is ARMED with a predicted PDI, rails jumps stop where the program starts flying its hold —
    /// PDI − <see cref="DescentTimings.ActiveLead"/> — so no jump carries it over the ignition (the program runs in fixed steps).
    /// </summary>
    public sealed class DescentWarpSchedule : IWarpEventSchedule
    {
        readonly IUniverseReader _universe;
        readonly DescentSettings _settings;

        public DescentWarpSchedule(IUniverseReader universe, DescentSettings settings)
        {
            _universe = universe;
            _settings = settings;
        }

        public bool TryGetNextEvent(double after, out double time)
        {
            time = double.PositiveInfinity;
            if (!_universe.TryGetActiveVehicle(out IVehicleReader vehicle) || vehicle.Program.Active != FlightProgramId.Descent)
            {
                return false;
            }

            DescentMemory memory = vehicle.Program.Descent;
            double stop = memory.PdiTime - _settings.Timings.ActiveLead;
            if (memory.Phase != ProgramPhase.DescentArmed || double.IsNaN(stop) || !(stop > after))
            {
                return false;
            }

            time = stop;
            return true;
        }
    }
}
