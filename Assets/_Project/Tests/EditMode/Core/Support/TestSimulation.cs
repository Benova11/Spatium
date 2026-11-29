using System;
using System.Collections.Generic;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Gravity;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Propulsion;
using Spatium.Core.Recovery;
using Spatium.Core.Simulation;
using Spatium.Core.Structure;
using Spatium.Core.Terrain;
using Spatium.Core.Thermal;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;
using Spatium.Core.Power;
using Spatium.Core.LifeSupport;
using Spatium.Core.Comms;
using Spatium.Core.Headless;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>
    /// The tests' world: Core's <see cref="HeadlessWorld"/> (the one headless composition of the step, the order written out there) around
    /// one body catalog (<see cref="TestBodies"/>, home the Cape), gravity model, atmosphere, ambient and terrain, with the tests' event
    /// recorder and step observer, and the tests' stepping helpers. <see cref="Earth()"/> is the real thing (patched conics, the 1976 standard
    /// atmosphere, spherical terrain with the Cape pad); the other factories swap in test doubles for loop and free-space tests.
    /// </summary>
    public sealed class TestSimulation : HeadlessWorld
    {
        public static readonly BodyId Body = TestBodies.Earth;

        /// <param name="parts">The part catalog; the test parts and both launchers' mirrors when null.</param>
        /// <param name="contact">The contact tunables; <see cref="ContactSettings.Default"/> when null.</param>
        /// <param name="catalog">The body catalog the gravity model was built on; <see cref="TestBodies"/>' when null.</param>
        /// <param name="heightFields">
        /// The height-field registry behind <paramref name="terrain"/> when its staged fields are to be applied as the game applies
        /// them (<see cref="HeightFieldCommitPhase"/> first in the step, the default clearance); none (fields committed by hand) when null.
        /// </param>
        /// <param name="landSea">The land/sea masks behind <paramref name="terrain"/> (when it is a <see cref="LandSeaTerrain"/>); a fresh empty registry when null.</param>
        public TestSimulation(IGravityModel gravity, IAtmosphereModel atmosphere, IAmbientConditions ambient, ITerrainModel terrain, PartCatalog parts = null,
            ContactSettings contact = null, BodyCatalog catalog = null, IHeightFieldRegistry heightFields = null, LandSeaMaskRegistry landSea = null,
            SimulationSettings settings = null)
            : this(new ObserverPhase(), new RecordingEventSink(), gravity, atmosphere, ambient, terrain, parts, contact, catalog, heightFields, landSea, settings)
        {
        }

        TestSimulation(ObserverPhase observer, RecordingEventSink events, IGravityModel gravity, IAtmosphereModel atmosphere, IAmbientConditions ambient,
            ITerrainModel terrain, PartCatalog parts, ContactSettings contact, BodyCatalog catalog, IHeightFieldRegistry heightFields, LandSeaMaskRegistry landSea,
            SimulationSettings settings)
            : base(new HeadlessWorldInputs(gravity, atmosphere, ambient, terrain,
                parts ?? DefaultParts(),
                catalog ?? TestBodies.CreateCatalog(), TestBodies.Earth, TestVehicles.Cape, Tunables(settings, contact), heightFields, landSea, events, observer))
        {
            Observer = observer;
            Events = events;
        }

        /// <summary>Runs right before Integration each step (test instrumentation; no-op unless set): the world's step probe.</summary>
        public ObserverPhase Observer { get; }

        /// <summary>Every event of the step, in order (the world's event sink).</summary>
        public RecordingEventSink Events { get; }
        /// <summary>The real composition (Core's <see cref="HeadlessEarthFactory"/>): patched conics over the test catalog, the 1976 standard atmosphere, spherical terrain (0 m) with the Cape pad.</summary>
        public static TestSimulation Earth() => Earth(null, null);

        /// <summary>The real composition flying the parts of <paramref name="parts"/> (e.g. the shipping assets, mapped).</summary>
        public static TestSimulation Earth(PartCatalog parts) => Earth(parts, null);

        /// <summary>The real composition flying <paramref name="parts"/> at another fixed step (step-size checks).</summary>
        public static TestSimulation Earth(PartCatalog parts, SimulationSettings settings)
        {
            HeadlessWorldInputs real = EarthFactory(settings).Inputs(parts ?? DefaultParts(), NullStepProbe.Instance, null);
            return new TestSimulation(real.Gravity, real.Atmosphere, real.Ambient, real.Terrain, parts, null, real.Catalog, null, real.LandSea, settings);
        }

        /// <summary>The proofs' world source over the test catalog and the Cape (the world <see cref="Earth()"/> builds).</summary>
        public static HeadlessEarthFactory EarthFactory(SimulationSettings settings = null) =>
            new HeadlessEarthFactory(TestBodies.CreateCatalog(), TestVehicles.Cape, new ILaunchSite[] { TestVehicles.Cape }, Tunables(settings, null));

        /// <summary>Core's default settings bundle (what the headless world flies unless told otherwise), with a test's own step or contact settings.</summary>
        static HeadlessWorldSettings Tunables(SimulationSettings settings, ContactSettings contact)
        {
            HeadlessWorldSettings tunables = HeadlessWorldSettings.Default;
            tunables = settings == null ? tunables : tunables.With(settings);
            return contact == null ? tunables : tunables.With(contact);
        }

        /// <summary>The real composition with the air taken away (tests whose analytic answer is a vacuum one).</summary>
        public static TestSimulation EarthWithoutAir() => EarthWithoutAir(null);

        /// <summary>The real composition with the air taken away, flying <paramref name="parts"/>.</summary>
        public static TestSimulation EarthWithoutAir(PartCatalog parts)
        {
            BodyCatalog catalog = TestBodies.CreateCatalog();
            var orbitMath = new KeplerOrbitMath();
            var gravity = new PatchedConicsGravityModel(catalog, new KeplerEphemeris(catalog, orbitMath), orbitMath);
            var landSea = new LandSeaMaskRegistry();
            var terrain = new LandSeaTerrain(new SphericalTerrain(catalog,
                new[] { new BodySurfaceHeight(TestBodies.Earth, 0), new BodySurfaceHeight(TestBodies.Moon, 0) }, new ILaunchSite[] { TestVehicles.Cape }, 200.0), landSea);
            var vacuum = new VacuumAtmosphere();
            return new TestSimulation(gravity, vacuum, new AtmosphericAmbient(catalog, vacuum), terrain, parts, null, null, null, landSea);
        }

        /// <summary>
        /// The real gravity (patched conics over the test catalog) without air, over <paramref name="terrain"/> (or the flat
        /// spherical ground with the Cape pad), flying <paramref name="parts"/>: contact tests on the Moon.
        /// </summary>
        public static TestSimulation OverTerrain(ITerrainModel terrain, PartCatalog parts, ContactSettings contact = null)
        {
            BodyCatalog catalog = TestBodies.CreateCatalog();
            var orbitMath = new KeplerOrbitMath();
            var gravity = new PatchedConicsGravityModel(catalog, new KeplerEphemeris(catalog, orbitMath), orbitMath);
            return new TestSimulation(gravity, new VacuumAtmosphere(), new VacuumAmbient(), terrain, parts, contact);
        }

        /// <summary>
        /// The whole world of a mission from the pad to the Moon: patched conics over the test catalog, the 1976 standard atmosphere,
        /// the Earth's flat ground with the Cape pad (water where a land/sea mask registered in <see cref="LandSea"/> says), and the Moon's ground from <paramref name="heightFields"/> (the analytic sphere
        /// until a field is committed; staged fields are applied by <see cref="HeightFieldCommitPhase"/>, as in the game).
        /// </summary>
        public static TestSimulation EarthAndMoon(PartCatalog parts, HeightFieldRegistry heightFields)
        {
            BodyCatalog catalog = TestBodies.CreateCatalog();
            var orbitMath = new KeplerOrbitMath();
            var gravity = new PatchedConicsGravityModel(catalog, new KeplerEphemeris(catalog, orbitMath), orbitMath);
            var landSea = new LandSeaMaskRegistry();
            var terrain = new HeightFieldTerrain(catalog, heightFields, new LandSeaTerrain(
                new SphericalTerrain(catalog, new[] { new BodySurfaceHeight(TestBodies.Earth, 0) }, new ILaunchSite[] { TestVehicles.Cape }, 200.0), landSea));
            var atmosphere = new LayeredAtmosphereModel(catalog);
            return new TestSimulation(gravity, atmosphere, new AtmosphericAmbient(catalog, atmosphere), terrain, parts, null, catalog, heightFields, landSea);
        }

        /// <summary>
        /// The M4 brief's planar Earth–Moon catalog (<see cref="PlanarTestBodies"/>: e = i = 0) with patched conics, no air, flat
        /// spherical ground: the translunar missions.
        /// </summary>
        public static TestSimulation PlanarVacuum(PartCatalog parts)
        {
            BodyCatalog catalog = PlanarTestBodies.CreateCatalog();
            var orbitMath = new KeplerOrbitMath();
            var gravity = new PatchedConicsGravityModel(catalog, new KeplerEphemeris(catalog, orbitMath), orbitMath);
            var terrain = new SphericalTerrain(catalog, null, null, 0.0);
            return new TestSimulation(gravity, new VacuumAtmosphere(), new VacuumAmbient(), terrain, parts, null, catalog);
        }

        /// <summary>The flat spherical ground of <see cref="Earth()"/> (0 m on the Earth and the Moon, the Cape pad).</summary>
        public static ITerrainModel FlatGround() => new SphericalTerrain(TestBodies.CreateCatalog(),
            new[] { new BodySurfaceHeight(TestBodies.Earth, 0), new BodySurfaceHeight(TestBodies.Moon, 0) }, new ILaunchSite[] { TestVehicles.Cape }, 200.0);

        /// <summary>One point mass at every frame's origin, no ground (loop tests).</summary>
        public static TestSimulation PointMass(double mu) => new TestSimulation(new PointMassGravity(mu), new VacuumAtmosphere(), new VacuumAmbient(), new NoTerrain());

        public static TestSimulation FreeSpace() => PointMass(0);

        public VehicleState Spawn(VehicleBlueprint blueprint, Vector3d position, Vector3d velocity, QuaternionD attitude, Situation situation) =>
            Factory.Create(blueprint, new VehiclePlacement(Body, new StateVector(position, velocity), attitude, Vector3d.Zero, situation));

        public VehicleState SpawnFlying(VehicleBlueprint blueprint) =>
            Spawn(blueprint, Vector3d.Zero, Vector3d.Zero, QuaternionD.Identity, Situation.Flying);

        /// <summary>Builds <paramref name="blueprint"/> standing on <paramref name="site"/>'s pad now.</summary>
        public VehicleState SpawnOnPad(VehicleBlueprint blueprint, ILaunchSite site) =>
            Factory.Create(blueprint, Pads.OnPad(blueprint, site, Universe.Time));

        /// <summary>Runs between frames, after each frame's <c>Advance</c> in the frame-driven missions (S6 T5: a save point); no-op unless set.</summary>
        public Action AfterFrame { get; set; }

        /// <summary>A frame-driven mission's frame has ended (between frames: where a save is taken).</summary>
        public void FrameDone() => AfterFrame?.Invoke();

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

        /// <summary>
        /// As <see cref="Input"/>, with the stage requests a program's (exempt from the pilot's staging rules: one activation per step) —
        /// for scenarios about what staging does, not about the pilot's rules.
        /// </summary>
        public void ProgramInput(VehicleState vehicle, double throttle, AttitudeMode mode, Vector3d holdDirection, int stageRequests) =>
            Inputs.Write(vehicle.Id, new ControlInput(throttle, 0, 0, 0, mode, holdDirection, stageRequests).StagedByProgram());

        /// <summary>
        /// The pilot presses SPACE once with <paramref name="throttle"/> commanded: waits out any lock-out first (at most 10 s), then
        /// one more stage request and one step.
        /// </summary>
        public void Press(VehicleState vehicle, double throttle, AttitudeMode mode = AttitudeMode.StabilityAssist)
        {
            for (int i = 0; i < 500 && StagingRules.Next(vehicle.Id).Locked; i++)
            {
                Input(vehicle, throttle, mode, Vector3d.Zero, vehicle.Commands.LastStageRequestCount);
                Steps(1);
            }

            Input(vehicle, throttle, mode, Vector3d.Zero, vehicle.Commands.LastStageRequestCount + 1);
            Steps(1);
        }

        /// <summary>A barely-there roll command: keeps a vehicle off rails (integrated) without disturbing its path.</summary>
        public void KeepOffRails(VehicleState vehicle) =>
            Inputs.Write(vehicle.Id, new ControlInput(0, 0, 0, 1e-12, AttitudeMode.Free, Vector3d.Zero, vehicle.Commands.LastStageRequestCount));

        /// <summary>The test parts and both launchers' mirrors.</summary>
        public static PartCatalog DefaultParts() => new PartCatalog(Concat(Concat(TestParts.Definitions(), TestVehicles.Definitions()), TestVehicles.Lv1Definitions()));

        static PartDefinition[] Concat(PartDefinition[] a, PartDefinition[] b)
        {
            var all = new List<PartDefinition>(a);
            all.AddRange(b);
            return all.ToArray();
        }
    }
}
