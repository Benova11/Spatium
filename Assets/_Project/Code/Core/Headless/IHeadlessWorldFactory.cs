using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Headless
{
    /// <summary>Builds a fresh <see cref="HeadlessWorld"/> for one flight (each call a new world: worlds share nothing but read-only catalogues).</summary>
    public interface IHeadlessWorldFactory
    {
        /// <summary>A new world flying <paramref name="parts"/>, its step watched by <paramref name="probe"/>, its events to <paramref name="events"/>.</summary>
        HeadlessWorld Create(PartCatalog parts, IStepProbe probe, ISimulationEventSink events);
    }
}
