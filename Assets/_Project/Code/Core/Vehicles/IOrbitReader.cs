namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The one home for derived orbit and surface-relative values (rules §9): apsides, period, inclination, altitude,
    /// speeds, heading/pitch/roll and the attitude-indicator directions. Computed on demand from the live state; never
    /// cached across steps.
    /// </summary>
    public interface IOrbitReader
    {
        /// <summary>The vehicle's readout now; false if no such vehicle exists.</summary>
        bool TryGet(VehicleId vehicle, out OrbitReadout readout);
    }
}
