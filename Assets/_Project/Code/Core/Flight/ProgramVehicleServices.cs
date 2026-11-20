using Spatium.Core.Propulsion;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The vehicle questions the burn programs share (rules §1: related dependencies behind one facade): figures
    /// (<see cref="Telemetry"/>), engine states (<see cref="Modules"/>), the cut-off forecast (<see cref="CutOff"/>) and attitude
    /// control (<see cref="Authority"/>). Immutable.
    /// </summary>
    public sealed class ProgramVehicleServices
    {
        public ProgramVehicleServices(IVehicleTelemetry telemetry, IVehicleModuleQuery modules, ICutOffForecast cutOff, IAttitudeAuthority authority)
        {
            Telemetry = telemetry;
            Modules = modules;
            CutOff = cutOff;
            Authority = authority;
        }

        public IVehicleTelemetry Telemetry { get; }
        public IVehicleModuleQuery Modules { get; }
        public ICutOffForecast CutOff { get; }
        public IAttitudeAuthority Authority { get; }
    }
}
