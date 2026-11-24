namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A state the vehicle-system rules change (energy, stores, propellant, the cabin): written to and read back from a scratch buffer,
    /// so a forecast can run the rules ahead and leave the state as it was (<c>VehicleSystems.VehicleSystems.Forecast</c>).
    /// </summary>
    public interface ISystemStateCapture
    {
        /// <summary>How many numbers <see cref="Capture"/> writes (the forecast sizes its buffer by it).</summary>
        int CaptureLength { get; }

        /// <summary>Writes its numbers from <paramref name="at"/>; returns the next free index.</summary>
        int Capture(double[] buffer, int at);

        /// <summary>Reads them back from <paramref name="at"/>; returns the next index.</summary>
        int Restore(double[] buffer, int at);
    }
}
