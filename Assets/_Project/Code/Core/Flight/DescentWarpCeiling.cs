using Spatium.Core.Contact;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// DESCENT's warp ceiling (brief §H "warp near terrain"): while the program flies the vehicle below
    /// <see cref="DescentSettings.RealTimeBelow"/> radar altitude, time runs at ×1 — the end of the approach, the terminal descent
    /// and the touchdown are seen as they happen.
    /// </summary>
    public sealed class DescentWarpCeiling : IWarpCeiling
    {
        readonly ISurfaceReadouts _surface;
        readonly DescentSettings _settings;

        public DescentWarpCeiling(ISurfaceReadouts surface, DescentSettings settings)
        {
            _surface = surface;
            _settings = settings;
        }

        public bool TryGetCeiling(VehicleState vehicle, out double maxRate, out WarpLimitReason reason)
        {
            maxRate = double.PositiveInfinity;
            reason = WarpLimitReason.None;
            ProgramPhase phase = vehicle.Program.Descent.Phase;
            if (vehicle.Program.Active != FlightProgramId.Descent || phase == ProgramPhase.DescentArmed || phase == ProgramPhase.None
                || !_surface.TryGet(vehicle.Id, 0.0, out SurfaceReadout surface) || !(surface.RadarAltitude < _settings.RealTimeBelow))
            {
                return false;
            }

            maxRate = 1.0;
            reason = WarpLimitReason.Landing;
            return true;
        }
    }
}
