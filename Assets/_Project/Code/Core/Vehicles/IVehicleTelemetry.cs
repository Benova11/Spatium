namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The one home for derived vehicle figures (mass, thrust, TWR, stage Δv, burn time, acceleration). Orbit figures
    /// (apoapsis, periapsis) come from the orbit reader, not here.
    /// </summary>
    public interface IVehicleTelemetry
    {
        /// <summary>The vehicle's figures now; false if no such vehicle exists.</summary>
        bool TryGet(VehicleId vehicle, out VehicleTelemetrySnapshot telemetry);
    }
}
