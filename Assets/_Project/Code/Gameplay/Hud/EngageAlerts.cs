using Spatium.Core.Flight;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The engage-by caution (UX return-and-entry §4), held in the one feed (<see cref="IAlertSink"/>): the next node's engage-by has
    /// passed, EXEC is not flying it, and the burn has not begun — <c>Too late for EXEC to turn in time - 18m needed, 11m to ignition</c>.
    /// The numbers are the planning read model's (Core's engage-by).
    /// </summary>
    public sealed class EngageAlerts : IFramePresenter
    {
        readonly IPlanningReadModel _planning;
        readonly IFlightHudModel _hud;
        readonly IAlertSink _sink;

        public EngageAlerts(IPlanningReadModel planning, IFlightHudModel hud, IAlertSink sink)
        {
            _planning = planning;
            _hud = hud;
            _sink = sink;
        }

        public void Present(float frameSeconds)
        {
            BurnReadout burn = _planning.Burn;
            bool exec = _hud.Program.Program == FlightProgramId.Execute && _hud.Program.State != ProgramState.Off && _hud.Program.State != ProgramState.Done
                        && _hud.Program.State != ProgramState.Refused;
            bool late = _hud.HasVehicle && !_hud.VehicleLost && burn.HasNode && !exec && !burn.IsSensed && !burn.IsFiring
                        && burn.TimeToEngageBy < 0 && burn.TimeToIgnition > 0;
            _sink.Hold(AlertKind.EngageTooLate, AlertLevel.Caution, late, string.Empty, burn.OrientTime, burn.TimeToIgnition);
        }
    }
}
