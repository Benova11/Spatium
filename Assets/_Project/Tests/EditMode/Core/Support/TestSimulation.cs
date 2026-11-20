using System;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Gravity;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>
    /// The tests' composition root: the whole Core loop wired as the engine side will wire it
    /// (Control → Propulsion → Gravity → Integration), around one gravity model and ambient.
    /// </summary>
    public sealed class TestSimulation
    {
        public static readonly BodyId Body = new BodyId("earth");

        public TestSimulation(IGravityModel gravity, IAmbientConditions ambient)
        {
            Gravity = gravity;
            Universe = new UniverseState { Seed = 1 };
            Settings = SimulationSettings.Default;
            Parts = TestParts.Catalog();
            Events = new RecordingEventSink();
            Mass = new MassPropertiesCalculator(Parts);
            Topology = new VehicleTopology(Parts);
            Propellant = new PropellantSource(Parts, Topology);
            Separation = new SeparationService(Parts, Mass, Topology, Events);
            Staging = new StagingService(Parts, Separation, Events);
            Inputs = new ControlInputBuffer();
            Factory = new VehicleFactory(Universe, Parts, Mass, Events);
            Telemetry = new VehicleTelemetry(Universe, Parts, Mass, Topology, Propellant);
            Clock = new SimulationClock(Universe, Settings);

            var phases = new ISimulationPhase[]
            {
                new ControlPhase(Inputs, Staging, Mass, new AttitudeController(AttitudeControllerSettings.Default),
                    new AttitudeTargetTable(), new TorqueActuators(Parts)),
                new PropulsionPhase(Parts, Mass, Topology, Propellant, ambient, Events),
                new GravityPhase(gravity),
                new IntegrationPhase(gravity, Mass, new FixedInertialHold()),
            };
            Coordinator = new SimulationCoordinator(Universe, phases, Settings, Clock, new NullRailsPolicy(), Events);
        }

        public IGravityModel Gravity { get; }
        public UniverseState Universe { get; }
        public SimulationSettings Settings { get; }
        public PartCatalog Parts { get; }
        public RecordingEventSink Events { get; }
        public MassPropertiesCalculator Mass { get; }
        public VehicleTopology Topology { get; }
        public PropellantSource Propellant { get; }
        public SeparationService Separation { get; }
        public StagingService Staging { get; }
        public ControlInputBuffer Inputs { get; }
        public VehicleFactory Factory { get; }
        public VehicleTelemetry Telemetry { get; }
        public SimulationClock Clock { get; }
        public SimulationCoordinator Coordinator { get; }

        public static TestSimulation FreeSpace() => new TestSimulation(new PointMassGravity(0), new VacuumAmbient());

        public VehicleState Spawn(VehicleBlueprint blueprint, Vector3d position, Vector3d velocity, QuaternionD attitude, Situation situation) =>
            Factory.Create(blueprint, new VehiclePlacement(Body, new StateVector(position, velocity), attitude, Vector3d.Zero, situation));

        public VehicleState SpawnFlying(VehicleBlueprint blueprint) =>
            Spawn(blueprint, Vector3d.Zero, Vector3d.Zero, QuaternionD.Identity, Situation.Flying);

        /// <summary>Takes exactly <paramref name="steps"/> fixed steps (one per frame of one fixed step at ×1).</summary>
        public void Steps(int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                Coordinator.Advance(Settings.FixedStep);
                if (Coordinator.StepsLastFrame != 1)
                {
                    throw new InvalidOperationException("Expected one step per frame.");
                }
            }
        }

        /// <summary>Steps until <paramref name="done"/> holds, at most <paramref name="maxSteps"/>; returns the steps taken.</summary>
        public int StepUntil(Func<bool> done, int maxSteps)
        {
            for (int i = 0; i < maxSteps; i++)
            {
                if (done())
                {
                    return i;
                }

                Steps(1);
            }

            throw new InvalidOperationException($"Condition not reached in {maxSteps} steps.");
        }

        public void Input(VehicleState vehicle, double throttle, AttitudeMode mode, Vector3d holdDirection, int stageRequests) =>
            Inputs.Write(vehicle.Id, new ControlInput(throttle, 0, 0, 0, mode, holdDirection, stageRequests));
    }
}
