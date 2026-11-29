using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Headless
{
    /// <summary>Builds a fresh world (<see cref="IFlightWorld"/>) for one flight (each call a new world: worlds share nothing but read-only catalogues).</summary>
    public interface IHeadlessWorldFactory
    {
        /// <summary>A new world flying <paramref name="parts"/>, its step watched by <paramref name="probe"/>, its events to <paramref name="events"/>.</summary>
        IFlightWorld Create(PartCatalog parts, IStepProbe probe, ISimulationEventSink events);
    }
}
