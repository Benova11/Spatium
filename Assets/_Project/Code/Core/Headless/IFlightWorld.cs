using Spatium.Core.Aerodynamics;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Headless
{
    /// <summary>
    /// What flying one vehicle through a world takes (the role <c>Core.Proving</c> needs of a <see cref="HeadlessWorld"/>; gate-4 S3):
    /// put a vehicle on a pad, write its input, step, and read what happened — each collaborator by its own Core contract. One world per
    /// flight, one thread per world.
    /// </summary>
    public interface IFlightWorld
    {
        /// <summary>The world's state: its time, its vehicles.</summary>
        UniverseState Universe { get; }

        /// <summary>The fixed step the world advances by, s (<see cref="ISimulationCoordinator.Advance"/> of exactly this takes one step).</summary>
        double FixedStep { get; }

        ISimulationCoordinator Coordinator { get; }

        IVehicleFactory Factory { get; }

        IPadPlacement Pads { get; }

        IControlInputBuffer Inputs { get; }

        /// <summary>Where the step's events go (a shutdown commanded between steps reports there too).</summary>
        ISimulationEventSink EventSink { get; }

        IPartCatalog Parts { get; }

        IBodyCatalog Catalog { get; }

        IBodyFrames Frames { get; }

        IMassProperties Mass { get; }

        IStageStack Stages { get; }

        IOrbitReader Orbits { get; }

        IFlightConditions Conditions { get; }

        /// <summary>The ambient pressure the engines feel (a pad's lift-off thrust).</summary>
        IAmbientConditions Ambient { get; }

        /// <summary>The ascent guidance the world's ascent program flies (has it reached its orbit?).</summary>
        IAscentGuidance Guidance { get; }

        /// <summary>The read-only view of <paramref name="vehicle"/>.</summary>
        IVehicleReader Reader(VehicleState vehicle);
    }
}
