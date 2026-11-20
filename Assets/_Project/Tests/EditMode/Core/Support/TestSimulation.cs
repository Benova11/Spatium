using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Gravity;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>
    /// The tests' composition root: the whole Core loop wired as the engine side will wire it, around one body catalog
    /// (<see cref="TestBodies"/>), gravity model, ambient and terrain. The phase order, written out once:
    /// Control → RailsHandoff → Propulsion → Gravity → Contact → Integration → Coast → ReferenceFrame.
    /// <see cref="Earth"/> is the real thing (patched conics, spherical terrain with the Cape pad); the other factories
    /// swap in test doubles for loop and free-space tests.
    /// </summary>
    public sealed class TestSimulation
    {
        public static readonly BodyId Body = TestBodies.Earth;

        public TestSimulation(IGravityModel gravity, IAmbientConditions ambient, ITerrainModel terrain)
        {
            Gravity = gravity;
            Terrain = terrain;
            Universe = new UniverseState { Seed = 1 };
            Settings = SimulationSettings.Default;
            Catalog = TestBodies.CreateCatalog();
            OrbitMath = new KeplerOrbitMath();
            Frames = new BodyFrames(Catalog);
            Parts = new PartCatalog(Concat(Concat(TestParts.Definitions(), TestVehicles.Definitions()), TestVehicles.Lv1Definitions()));
            Events = new RecordingEventSink();
            Mass = new MassPropertiesCalculator(Parts);
            UniverseReader = new UniverseReader(Universe, Mass);
            Modules = new VehicleModuleQuery(Parts);
            Topology = new VehicleTopology(Parts);
            Extents = new VehicleExtents(Parts);
            Propellant = new PropellantSource(Parts, Topology);
            Separation = new SeparationService(Parts, Mass, Topology, Events);
            Staging = new StagingService(Parts, Separation, Modules, Events);
            Inputs = new ControlInputBuffer();
            Factory = new VehicleFactory(Universe, Parts, Mass, Events);
            Pads = new PadPlacement(Frames, Extents);
            Telemetry = new VehicleTelemetry(Universe, Parts, Mass, Topology, Propellant, Modules);
            Orbits = new OrbitReader(UniverseReader, Catalog, Frames, OrbitMath);
            Stages = new StageStack(Universe, Parts, Topology);
            Guidance = new GravityTurnGuidance(UniverseReader, Orbits, Telemetry, Frames, Catalog, Modules, Stages);
            Clock = new SimulationClock(Universe, Settings);

            var targets = new AttitudeTargetTable();
            Hold = new SurfaceHold(Frames, Mass);
            Floor = new RailsFloor(Catalog, terrain, RailsSettings.Default);
            Handoff = new RailsHandoff(Inputs, targets, Modules, Floor, Hold, Events, RailsSettings.Default);
            ReferenceFrames = new ReferenceFrameHandoff(gravity, Mass, Events);
            Rails = new RailsPolicy(Handoff, ReferenceFrames, gravity, OrbitMath, Catalog, Hold, new NullWarpEventSchedule());
            WarpLimits = new WarpLimits(Universe, Handoff, Settings);

            var phases = new ISimulationPhase[]
            {
                new ControlPhase(Inputs, Staging, Mass, new AttitudeController(AttitudeControllerSettings.Default), targets, new TorqueActuators(Parts)),
                new RailsHandoffPhase(Handoff),
                new PropulsionPhase(Parts, Mass, Topology, Propellant, ambient, Events),
                new GravityPhase(gravity),
                new ContactPhase(Frames, terrain, Extents, Mass, Events, ContactSettings.Default),
                new IntegrationPhase(gravity, Mass, Hold),
                new CoastPhase(ReferenceFrames),
                new ReferenceFramePhase(ReferenceFrames),
            };
            Coordinator = new SimulationCoordinator(Universe, phases, Settings, Clock, Rails, WarpLimits, Events);
        }

        public IGravityModel Gravity { get; }
        public ITerrainModel Terrain { get; }
        public UniverseState Universe { get; }
        public UniverseReader UniverseReader { get; }
        public SimulationSettings Settings { get; }
        public BodyCatalog Catalog { get; }
        public KeplerOrbitMath OrbitMath { get; }
        public BodyFrames Frames { get; }
        public PartCatalog Parts { get; }
        public RecordingEventSink Events { get; }
        public MassPropertiesCalculator Mass { get; }
        public VehicleModuleQuery Modules { get; }
        public StageStack Stages { get; }
        public RailsFloor Floor { get; }
        public VehicleTopology Topology { get; }
        public VehicleExtents Extents { get; }
        public PropellantSource Propellant { get; }
        public SeparationService Separation { get; }
        public StagingService Staging { get; }
        public ControlInputBuffer Inputs { get; }
        public VehicleFactory Factory { get; }
        public PadPlacement Pads { get; }
        public VehicleTelemetry Telemetry { get; }
        public OrbitReader Orbits { get; }
        public GravityTurnGuidance Guidance { get; }
        public SimulationClock Clock { get; }
        public SurfaceHold Hold { get; }
        public RailsHandoff Handoff { get; }
        public ReferenceFrameHandoff ReferenceFrames { get; }
        public RailsPolicy Rails { get; }
        public WarpLimits WarpLimits { get; }
        public SimulationCoordinator Coordinator { get; }

        /// <summary>The read-only view of <paramref name="vehicle"/> (mass-derived figures through <see cref="Mass"/>).</summary>
        public IVehicleReader Reader(VehicleState vehicle)
        {
            UniverseReader.TryGetVehicle(vehicle.Id, out IVehicleReader reader);
            return reader;
        }

        /// <summary>The real composition: patched conics over the test catalog, vacuum, spherical terrain (0 m) with the Cape pad.</summary>
        public static TestSimulation Earth()
        {
            BodyCatalog catalog = TestBodies.CreateCatalog();
            var orbitMath = new KeplerOrbitMath();
            var gravity = new PatchedConicsGravityModel(catalog, new KeplerEphemeris(catalog, orbitMath), orbitMath);
            var terrain = new SphericalTerrain(catalog, new[] { new BodySurfaceHeight(TestBodies.Earth, 0), new BodySurfaceHeight(TestBodies.Moon, 0) },
                new ILaunchSite[] { TestVehicles.Cape }, 200.0);
            return new TestSimulation(gravity, new VacuumAmbient(), terrain);
        }

        /// <summary>One point mass at every frame's origin, no ground (loop tests).</summary>
        public static TestSimulation PointMass(double mu) => new TestSimulation(new PointMassGravity(mu), new VacuumAmbient(), new NoTerrain());

        public static TestSimulation FreeSpace() => PointMass(0);

        public VehicleState Spawn(VehicleBlueprint blueprint, Vector3d position, Vector3d velocity, QuaternionD attitude, Situation situation) =>
            Factory.Create(blueprint, new VehiclePlacement(Body, new StateVector(position, velocity), attitude, Vector3d.Zero, situation));

        public VehicleState SpawnFlying(VehicleBlueprint blueprint) =>
            Spawn(blueprint, Vector3d.Zero, Vector3d.Zero, QuaternionD.Identity, Situation.Flying);

        /// <summary>Builds <paramref name="blueprint"/> standing on <paramref name="site"/>'s pad now.</summary>
        public VehicleState SpawnOnPad(VehicleBlueprint blueprint, ILaunchSite site) =>
            Factory.Create(blueprint, Pads.OnPad(blueprint, site, Universe.Time));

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

        /// <summary>A barely-there roll command: keeps a vehicle off rails (integrated) without disturbing its path.</summary>
        public void KeepOffRails(VehicleState vehicle) =>
            Inputs.Write(vehicle.Id, new ControlInput(0, 0, 0, 1e-12, AttitudeMode.Free, Vector3d.Zero, vehicle.Commands.LastStageRequestCount));

        static PartDefinition[] Concat(PartDefinition[] a, PartDefinition[] b)
        {
            var all = new List<PartDefinition>(a);
            all.AddRange(b);
            return all.ToArray();
        }
    }
}
