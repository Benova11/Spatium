using Spatium.Core.Contact;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>The status line BRAKING and APPROACH share (UX §6.1): the site ahead, the time to the gate and the hover time left.</summary>
    public static class DescentStatus
    {
        /// <summary><see cref="ProgramStatusKind.BrakingMargin"/>: the Δv margin over a full-thrust stop (m/s), the throttle, range to the site (m).</summary>
        public static ProgramStatus Braking(IVehicleReader vehicle, in DescentMemory memory, double now, IDescentSiteGeometry geometry, ISurfaceReadouts surface)
        {
            surface.TryGet(vehicle.Id, 0.0, out SurfaceReadout readout);
            return ProgramStatus.Running(FlightProgramId.Descent, ProgramState.Active, memory.Phase, ProgramStatusKind.BrakingMargin,
                readout.StopDeltaVMargin, memory.BrakingThrottle, geometry.SiteRange(vehicle, in memory, now), -1);
        }

        /// <summary><see cref="ProgramStatusKind.SiteAhead"/>: range to the site (m), t_go (s), hover time left (s).</summary>
        public static ProgramStatus SiteAhead(IVehicleReader vehicle, in DescentMemory memory, double now, IDescentSiteGeometry geometry, ISurfaceReadouts surface)
        {
            surface.TryGet(vehicle.Id, 0.0, out SurfaceReadout readout);
            return ProgramStatus.Running(FlightProgramId.Descent, ProgramState.Active, memory.Phase, ProgramStatusKind.SiteAhead,
                geometry.SiteRange(vehicle, in memory, now), memory.TimeToGo, readout.HoverTime, -1);
        }
    }
}
