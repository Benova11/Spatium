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

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>
    /// The tests' composition root: the whole Core loop wired as the engine side will wire it, around one body catalog
    /// (<see cref="TestBodies"/>), gravity model, atmosphere, ambient and terrain. The phase order, written out once:
    /// Checkpoint → Guidance → Control → RailsHandoff → Propulsion → Aerodynamics → Parachutes → Gravity → Contact → Structure → (test observer) →
    /// Integration → Thermal → Coast → ReferenceFrame → MissionRecorder.
    /// <see cref="Earth"/> is the real thing (patched conics, the 1976 standard atmosphere, spherical terrain with the Cape
    /// pad); the other factories
    /// swap in test doubles for loop and free-space tests.
    /// </summary>
    public sealed class TestSimulation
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
        {
            LandSea = landSea ?? new LandSeaMaskRegistry();
            Gravity = gravity;
            Atmosphere = atmosphere;
            Terrain = terrain;
            Universe = new UniverseState { Seed = 1 };
            Settings = settings ?? SimulationSettings.Default;
            Catalog = catalog ?? TestBodies.CreateCatalog();
            OrbitMath = new KeplerOrbitMath();
            Frames = new BodyFrames(Catalog);
            Parts = parts ?? new PartCatalog(Concat(Concat(TestParts.Definitions(), TestVehicles.Definitions()), TestVehicles.Lv1Definitions()));
            Events = new RecordingEventSink();
            Mass = new MassPropertiesCalculator(Parts);
            UniverseReader = new UniverseReader(Universe, Mass);
            Modules = new VehicleModuleQuery(Parts);
            Topology = new VehicleTopology(Parts);
            Extents = new VehicleExtents(Parts);
            Propellant = new PropellantSource(Parts, Topology);
            Hold = new SurfaceHold(Frames, Mass);
            Support = new VehicleSupport(Modules, Extents);
            Gear = new LandingGear(Parts);
            ContactGeometry = new ContactGeometry(Gear, Extents, Parts);
            Stability = new StaticStability(Gear, Mass, Catalog);
            Recentring = new StatePointRecentring(Mass);
            Separation = new SeparationService(Parts, Mass, Topology, Events, Hold, Support, Recentring);
            Staging = new StagingService(Parts, Separation, Modules, Events);
            Inputs = new ControlInputBuffer();
            Factory = new VehicleFactory(Universe, Parts, Mass, Events);
            Pads = new PadPlacement(Frames, Extents);
            Telemetry = new VehicleTelemetry(Universe, Parts, Mass, Topology, Propellant, Modules);
            Readouts = new SurfaceReadouts(Universe, Frames, terrain, ContactGeometry, Mass, Telemetry, Stability);
            Touchdowns = new TouchdownReader(Universe);
            Conditions = new FlightConditionsCalculator(Catalog, Frames, atmosphere);
            Shadowing = new StackShadowing(Parts);
            Wake = new HeatShieldWake(Parts);
            Aerodynamics = new AerodynamicsPhase(Parts, Mass, Shadowing, Conditions, Wake);
            Parachutes = new ParachutePhase(Parts, Mass, Conditions, Shadowing);
            ParachuteReadouts = new ParachuteReadouts(Universe, Parts, Conditions, atmosphere, Mass);
            EntryReadouts = new EntryReadouts(Universe, Parts, Conditions);
            Orbits = new OrbitReader(UniverseReader, Catalog, Frames, OrbitMath, Conditions);
            Stages = new StageStack(Universe, Parts, Topology);
            CutOff = new CutOffForecaster(Universe, Parts, Mass, ambient);
            Insertion = new AscentInsertion(new PoweredExplicitGuidance(gravity), Stages, Catalog, CutOff, Frames);
            Guidance = new GravityTurnGuidance(UniverseReader, Orbits, Telemetry, Frames, Modules, Stages, Insertion);
            Departing = new DepartingStage(Universe, Stages, Parts, Catalog);
            StagingRules = new StagingRules(Universe, Staging, Stages, Stages, Modules, Departing, StagingSettings.Default);
            Roles = new StageRoles(Universe, Parts, Topology);
            Clock = new SimulationClock(Universe, Settings);

            Ephemeris = new KeplerEphemeris(Catalog, OrbitMath);
            Stay = new SurfaceStay(Universe, Frames, Ephemeris, Catalog, terrain);
            PredictionSettings = PredictionSettings.Default;
            Planning = PlanningSettings.Default;
            Predictor = new TrajectoryPredictor(gravity, OrbitMath, Catalog, Ephemeris, new ImpactSearch(Catalog, Frames, terrain, OrbitMath, PredictionSettings),
                new ClosestApproachSearch(Catalog, Ephemeris, OrbitMath, PredictionSettings), PredictionSettings);
            Anchoring = new ManoeuvreAnchoring(Universe, Predictor, OrbitMath, Catalog, PredictionSettings);
            PlanEditor = new FlightPlanEditor(Universe, Anchoring, Planning);
            PlanReader = new FlightPlanReader(Universe);
            Burns = new NodeBurnCalculator(Stages, Planning);
            BurnTiming = new NodeBurnTiming(UniverseReader, PlanReader, Burns, Planning, NodeExecutionSettings.Default.MaxAcceleration);
            Power = new VehiclePower();
            SystemLog = new VehicleSystemEventLog(Universe, Events);
            Supply = new ThrusterSupply(Parts, Power, AttitudePropellantSettings.Default);
            Actuators = new TorqueActuators(Parts, Supply, SystemLog);
            Authority = new AttitudeAuthority(Universe, Parts, Mass, Actuators, AttitudeControllerSettings.Default, Supply);
            EngageTiming = new NodeEngageTiming(UniverseReader, PlanReader, Anchoring, BurnTiming, Authority, NodeExecutionSettings.Default);
            ExecSettings = NodeExecutionSettings.Default;
            var programServices = new ProgramVehicleServices(Telemetry, Modules, CutOff, Authority, EngageTiming);
            Exec = new NodeExecutionProgram(UniverseReader, PlanReader, PlanEditor, Anchoring, BurnTiming, programServices, ExecSettings);
            ExecStatus = new NodeExecutionStatus(UniverseReader, Telemetry, ExecSettings, Burns);
            DescentSettings = DescentSettings.Default;
            var descentWorld = new DescentEnvironment(gravity, Frames, Catalog, terrain, Readouts, Touchdowns, Gear, Stages, OrbitMath);
            BrakingGuidance = new BrakingGuidance(new PoweredExplicitGuidance(gravity), Catalog, DescentSettings);
            DescentThrust = new DescentThrust(Stages, programServices);
            DescentGeometry = new DescentSiteGeometry(descentWorld, DescentSettings);
            Pdi = new PdiPredictor(descentWorld, BrakingGuidance, DescentGeometry, DescentThrust, DescentSettings);
            DescentPhases = new DescentPhaseTable(new IDescentPhase[]
            {
                new DescentArmedPhase(Pdi, BrakingGuidance, DescentGeometry, DescentThrust, descentWorld, DescentSettings),
                new DescentBrakingPhase(BrakingGuidance, DescentGeometry, DescentThrust, Readouts, DescentSettings),
                new DescentApproachPhase(descentWorld, DescentGeometry, DescentThrust, DescentSettings),
                new DescentTerminalPhase(descentWorld, DescentGeometry, DescentThrust, DescentSettings),
                new DescentContactPhase(descentWorld, DescentGeometry),
                new DescentLandedPhase(),
            });
            var engagement = new DescentEngagement(PlanReader, DescentGeometry, Pdi, descentWorld, DescentSettings);
            Sunlight = new Sunlight(Catalog, Ephemeris, PowerSettings.Default);
            Descent = new DescentProgram(UniverseReader,
                new DescentAvailability(PlanReader, descentWorld, programServices, DescentThrust, DescentGeometry, engagement, DescentSettings),
                engagement, DescentPhases, DescentThrust, new LandingAzimuth(Sunlight, DescentSettings), DescentSettings);
            EntryPredictor = new EntryPredictor(Catalog, OrbitMath, Frames, terrain, Corridor);
            ReturnSettings = ReturnPlanningSettings.Default;
            Asymptote = new ReturnAsymptote(Catalog, Ephemeris, ReturnSettings);
            ReturnPlanner = new ReturnPlanner(Predictor, Catalog, OrbitMath, Asymptote, ReturnSettings);
            SurfaceAscentSettings = SurfaceAscentSettings.Default;
            LiftOff = new LiftOffStageReader(Stages);
            PlaneRule = new AscentPlaneRule(Asymptote, Frames, ReturnSettings, SurfaceAscentSettings);
            var surfaceGuidance = new SurfaceAscentGuidance(new PoweredExplicitGuidance(gravity), Catalog, LiftOff, CutOff, SurfaceAscentSettings);
            SurfaceAscent = new SurfaceAscentProgram(LiftOff, Catalog, Authority, Departing, new ISurfaceAscentPhase[]
            {
                new SurfaceLiftOffPhase(LiftOff, PlaneRule, Departing, StagingSettings.Default), new SurfaceRisePhase(surfaceGuidance, SurfaceAscentSettings),
                new SurfacePitchPhase(surfaceGuidance, SurfaceAscentSettings), new SurfaceGuidedPhase(surfaceGuidance),
                new SurfaceCutOffPhase(LiftOff, PlanEditor, OrbitMath, Catalog),
            }, StagingSettings.Default, SurfaceAscentSettings);
            SurfaceWindow = new SurfaceLaunchWindow(PlaneRule, Asymptote, Frames, Catalog, Ephemeris, SurfaceAscentSettings, ReturnSettings);
            ReturnReadouts = new ReturnReadouts(Universe, EntryPredictor, Ephemeris, Frames, Catalog, new EntryMass(Stages, Parts), ReturnBudget.From(
                Spatium.Core.Assembly.MissionTargetCatalog.For(Catalog.Get(TestBodies.Earth), TestVehicles.Cape, 0.5 * System.Math.PI, 200e3).LunarLandingAndReturn));
            EntrySettings = EntryGuidanceSettings.Default;
            EntryModel = new EntryTrajectoryModel(Catalog, atmosphere, EntrySettings);
            EntryGuidance = new EntryGuidance(EntryModel, EntrySettings);
            EntryProgramReadouts = new EntryProgramReadouts(UniverseReader);
            var estimator = new EntryEstimator(EntrySettings);
            Entry = new EntryProgram(new EntryEngagement(Predictor, EntryPredictor, PlanReader, Catalog, OrbitMath, EntryReadouts, Authority),
                new EntryNavigation(Conditions, Frames, Catalog), Catalog, new IEntryPhase[]
                {
                    new EntryPrepPhase(ParachuteReadouts, EntrySettings), new EntryArmedPhase(EntrySettings), new EntryCapturePhase(estimator, EntryModel, EntrySettings),
                    new EntryGuidedPhase(EntryGuidance, estimator, EntrySettings, Catalog, OrbitMath), new EntryFinalPhase(ParachuteReadouts), new EntryChutesPhase(),
                    new EntrySplashdownPhase(EntryReadouts),
                }, new EntryModeTable(new IEntryMode[]
                {
                    new EntryGuidedMode(EntrySettings), new EntryManualMode(EntrySettings), new EntrySpinMode(EntrySettings), new EntryBackupMode(EntrySettings),
                }), Corridor, EntrySettings);
            Programs = new FlightProgramTable(new IFlightProgram[] { new AscentProgram(Guidance), Exec, Descent, SurfaceAscent, Entry });
            Targets = new TargetEditor(Universe, Catalog);
            SiteReadouts = new LandingSiteReadouts(Catalog, Ephemeris, Frames, terrain, UniverseReader, PlanReader, 5.5);
            DescentCommands = new DescentCommands(UniverseReader, Targets, PlanReader, Readouts, Telemetry, DescentGeometry, DescentSettings);
            Computer = new FlightComputer(Programs, Inputs, UniverseReader, PlanReader);
            Encounters = new EncounterAnalysis(Catalog, Ephemeris, OrbitMath, Frames, terrain, Corridor);

            var targets = new AttitudeTargetTable(Conditions, Mass, Universe, Sunlight);
            PowerModel = new PowerModel(Parts, new LoadConditions(Parts, Catalog), PowerSettings.Default);
            LifeSupport = new LifeSupportModel(Parts, Power, LifeSupportSettings.Default);
            Links = new LinkModel(Parts, Catalog, Ephemeris, Frames, Power, CommsSettings.Default);
            HoldRule = new AttitudeHoldRule(Parts, Mass, Supply, Inputs, AttitudePropellantSettings.Default);
            Mechanisms = new VehicleMechanisms(Gear, Parts, Power, Shadowing);
            Systems = new Spatium.Core.VehicleSystems.VehicleSystems(new VehicleSystemRules(
                    new PowerRule(PowerModel, Sunlight, PowerSettings.Default, SystemsForecastSettings.Default),
                    new LifeSupportRule(LifeSupport),
                    HoldRule,
                    new CommsRule(Links, Parts, CommsSettings.Default, SystemsForecastSettings.Default),
                    new MechanismsRule(Inputs, Mechanisms),
                    new DeadBandLatchRule(Inputs)),
                new VehiclePaths(gravity, Frames, Hold), SystemLog, SystemsForecastSettings.Default);
            PowerReadouts = new PowerReadouts(Universe, PowerModel, Sunlight, Systems, new VehiclePaths(gravity, Frames, Hold), PowerSettings.Default,
                SystemsForecastSettings.Default);
            LifeSupportReadouts = new LifeSupportReadouts(Universe, LifeSupport);
            RcsReadouts = new AttitudePropellantReadouts(Universe, Parts, Supply, HoldRule);
            CommsReadouts = new CommsReadouts(Universe, Links, new VehiclePaths(gravity, Frames, Hold), Parts, CommsSettings.Default, SystemsForecastSettings.Default);
            Floor = new RailsFloor(Catalog, terrain, RailsSettings.Default);
            Handoff = new RailsHandoff(Inputs, targets, Modules, Floor, Hold, Events, RailsSettings.Default);
            ReferenceFrames = new ReferenceFrameHandoff(gravity, Mass, Events);
            Rails = new RailsPolicy(Handoff, ReferenceFrames, gravity, OrbitMath, Catalog, Hold, new RailsEvents(new WarpEventSchedules(new IWarpEventSchedule[]
            {
                new PlanWarpSchedule(UniverseReader, PlanReader, BurnTiming), new DescentWarpSchedule(UniverseReader, DescentSettings),
            }), Systems));
            WarpLimits = new WarpLimits(Universe, Handoff, Settings, new DescentWarpCeiling(Readouts, DescentSettings));
            StructuralModel = new RigidStructuralModel(Parts, Mass, Mass, Topology, Hold, Support);
            StructureReader = new StructureReader(Universe);

            BurnRecorder = new NodeBurnRecorder(BurnTiming, Telemetry, Planning);
            Restore = new SimulationRestore(new object[] { Universe, Inputs }, new StateCopier(new StateShape()), Clock,
                new ICheckpointRestoreListener[] { BurnRecorder, EngageTiming });
            Checkpoints = new SimulationCheckpoints(Restore);
            var phases = new List<ISimulationPhase> { new CheckpointPhase(Checkpoints, Catalog) };
            if (heightFields != null)
            {
                phases.Add(new HeightFieldCommitPhase(heightFields, terrain, Frames, Catalog, HeightFieldCommitPhase.DefaultClearance));
            }

            phases.AddRange(new ISimulationPhase[]
            {
                new VehicleSystemsPhase(Systems, new AppendageLoads(Parts, new PartLoss(Separation, Events), SystemLog)),
                new GuidancePhase(Inputs, UniverseReader, Programs, BurnRecorder, Power),
                new ControlPhase(Inputs, StagingRules, new AttitudeControl(Mass, new AttitudeController(AttitudeControllerSettings.Default, new AttitudeSlewLimiter()), targets, Actuators),
                    Mechanisms, Power),
                new RailsHandoffPhase(Handoff),
                new PropulsionPhase(Parts, Mass, Topology, Propellant, ambient, Events, Recentring),
                Aerodynamics,
                Parachutes,
                new GravityPhase(gravity),
                new ContactPhase(Frames, terrain, ContactGeometry, Mass, Stability, Events, contact ?? ContactSettings.Default),
                new StructurePhase(StructuralModel, Separation, Mass, Events),
                Observer,
                new IntegrationPhase(gravity, Mass, Hold),
                Thermal = new ThermalPhase(Parts, Shadowing, Wake, Conditions, Heating = new StagnationHeating(Catalog, ThermalSettings.Default), new PartLoss(Separation, Events),
                    ThermalSettings.Default),
                new CoastPhase(ReferenceFrames),
                new ReferenceFramePhase(ReferenceFrames),
                new Spatium.Core.Mission.MissionRecorderPhase(Catalog, Frames, ParachuteReadouts, new Spatium.Core.Mission.MissionLegRules(), OrbitMath,
                    new Spatium.Core.Mission.MissionVehicleFacts(Stages, Roles, Parts, SiteReadouts)),
                new Spatium.Core.Mission.MissionSystemsRecorderPhase(PowerModel, LifeSupport, Supply, Parts),
            });
            Coordinator = new SimulationCoordinator(Universe, phases.ToArray(), Settings, Clock, Rails, WarpLimits, Events);
        }

        public IGravityModel Gravity { get; }

        // The vehicle systems (M6).
        public VehiclePower Power { get; }
        public VehicleSystemEventLog SystemLog { get; }
        public ThrusterSupply Supply { get; }
        public PowerModel PowerModel { get; }
        public Sunlight Sunlight { get; }
        public LifeSupportModel LifeSupport { get; }
        public LinkModel Links { get; }
        public AttitudeHoldRule HoldRule { get; }
        public VehicleMechanisms Mechanisms { get; }
        public PowerReadouts PowerReadouts { get; }
        public LifeSupportReadouts LifeSupportReadouts { get; }
        public AttitudePropellantReadouts RcsReadouts { get; }
        public CommsReadouts CommsReadouts { get; }
        public Spatium.Core.VehicleSystems.VehicleSystems Systems { get; }
        public KeplerEphemeris Ephemeris { get; }

        /// <summary>A landed vehicle's stay read-out (the SURFACE block).</summary>
        public SurfaceStay Stay { get; }
        public PredictionSettings PredictionSettings { get; }
        public PlanningSettings Planning { get; }
        public TrajectoryPredictor Predictor { get; }
        public ManoeuvreAnchoring Anchoring { get; }
        public FlightPlanEditor PlanEditor { get; }
        public FlightPlanReader PlanReader { get; }
        public NodeBurnCalculator Burns { get; }
        public NodeBurnTiming BurnTiming { get; }
        public CutOffForecaster CutOff { get; }
        public AttitudeAuthority Authority { get; }
        public TorqueActuators Actuators { get; }

        /// <summary>A node's engage-by (EXEC's turn time and margin).</summary>
        public NodeEngageTiming EngageTiming { get; }
        public NodeExecutionSettings ExecSettings { get; }
        public NodeExecutionProgram Exec { get; }
        public NodeExecutionStatus ExecStatus { get; }
        public FlightProgramTable Programs { get; }
        public FlightComputer Computer { get; }
        public DescentSettings DescentSettings { get; }
        public DescentProgram Descent { get; }
        public BrakingGuidance BrakingGuidance { get; }
        public DescentThrust DescentThrust { get; }
        public DescentSiteGeometry DescentGeometry { get; }
        public PdiPredictor Pdi { get; }
        public DescentPhaseTable DescentPhases { get; }
        public TargetEditor Targets { get; }
        public LandingSiteReadouts SiteReadouts { get; }
        public DescentCommands DescentCommands { get; }
        public EncounterAnalysis Encounters { get; }
        public EntryPredictor EntryPredictor { get; }

        /// <summary>The entry-corridor rule.</summary>
        public EntryFitRule Corridor { get; } = new EntryFitRule();
        public ReturnPlanningSettings ReturnSettings { get; }
        public ReturnAsymptote Asymptote { get; }
        public ReturnPlanner ReturnPlanner { get; }
        public SurfaceAscentSettings SurfaceAscentSettings { get; }
        public LiftOffStageReader LiftOff { get; }
        public AscentPlaneRule PlaneRule { get; }
        public SurfaceAscentProgram SurfaceAscent { get; }
        public EntryGuidanceSettings EntrySettings { get; }
        public EntryTrajectoryModel EntryModel { get; }
        public EntryGuidance EntryGuidance { get; }
        public EntryProgram Entry { get; }
        public EntryProgramReadouts EntryProgramReadouts { get; }
        public SimulationCheckpoints Checkpoints { get; }

        /// <summary>The one snapshot/restore path (checkpoints and loaded saves; S6 T5).</summary>
        public SimulationRestore Restore { get; }

        /// <summary>The node burn recorder (a checkpoint-restore listener).</summary>
        public NodeBurnRecorder BurnRecorder { get; }
        public SurfaceLaunchWindow SurfaceWindow { get; }

        /// <summary>The return read-outs, with the catalogue's TEI and return-correction lines (<c>MissionTargetCatalog</c>'s).</summary>
        public ReturnReadouts ReturnReadouts { get; }
        public ParachutePhase Parachutes { get; }
        public ParachuteReadouts ParachuteReadouts { get; }
        public EntryReadouts EntryReadouts { get; }
        public ThermalPhase Thermal { get; private set; }

        /// <summary>The stagnation heating (convective + radiative).</summary>
        public StagnationHeating Heating { get; private set; }
        public LandSeaMaskRegistry LandSea { get; }

        /// <summary>Runs right before Integration each step (test instrumentation; no-op unless set).</summary>
        public ObserverPhase Observer { get; } = new ObserverPhase();
        public IAtmosphereModel Atmosphere { get; }
        public FlightConditionsCalculator Conditions { get; }
        public StackShadowing Shadowing { get; }
        public HeatShieldWake Wake { get; }
        public AerodynamicsPhase Aerodynamics { get; }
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
        public VehicleSupport Support { get; }
        public LandingGear Gear { get; }
        public ContactGeometry ContactGeometry { get; }
        public StaticStability Stability { get; }
        public SurfaceReadouts Readouts { get; }
        public TouchdownReader Touchdowns { get; }
        public PropellantSource Propellant { get; }
        public StatePointRecentring Recentring { get; }
        public SeparationService Separation { get; }
        public StagingService Staging { get; }

        /// <summary>The staging rules (pair, lock-out, confirm-to-drop) and the next-request read model.</summary>
        public StagingRules StagingRules { get; }

        /// <summary>The departing stage of a surface lift-off (release T/W, engines held).</summary>
        public DepartingStage Departing { get; }

        public StageRoles Roles { get; }
        public ControlInputBuffer Inputs { get; }
        public VehicleFactory Factory { get; }
        public PadPlacement Pads { get; }
        public VehicleTelemetry Telemetry { get; }
        public OrbitReader Orbits { get; }
        public GravityTurnGuidance Guidance { get; }
        public AscentInsertion Insertion { get; }
        public SimulationClock Clock { get; }
        public SurfaceHold Hold { get; }
        public RailsHandoff Handoff { get; }
        public ReferenceFrameHandoff ReferenceFrames { get; }
        public RailsPolicy Rails { get; }
        public WarpLimits WarpLimits { get; }
        public SimulationCoordinator Coordinator { get; }
        public RigidStructuralModel StructuralModel { get; }
        public StructureReader StructureReader { get; }

        /// <summary>The read-only view of <paramref name="vehicle"/> (mass-derived figures through <see cref="Mass"/>).</summary>
        public IVehicleReader Reader(VehicleState vehicle)
        {
            UniverseReader.TryGetVehicle(vehicle.Id, out IVehicleReader reader);
            return reader;
        }

        /// <summary>The real composition: patched conics over the test catalog, the 1976 standard atmosphere, spherical terrain (0 m) with the Cape pad.</summary>
        public static TestSimulation Earth() => Earth(catalog => new LayeredAtmosphereModel(catalog), null);

        /// <summary>The real composition flying the parts of <paramref name="parts"/> (e.g. the shipping assets, mapped).</summary>
        public static TestSimulation Earth(PartCatalog parts) => Earth(catalog => new LayeredAtmosphereModel(catalog), parts);

        /// <summary>The real composition flying <paramref name="parts"/> at another fixed step (step-size checks).</summary>
        public static TestSimulation Earth(PartCatalog parts, SimulationSettings settings) => Earth(catalog => new LayeredAtmosphereModel(catalog), parts, settings);

        /// <summary>The real composition with the air taken away (tests whose analytic answer is a vacuum one).</summary>
        public static TestSimulation EarthWithoutAir() => Earth(_ => new VacuumAtmosphere(), null);

        /// <summary>The real composition with the air taken away, flying <paramref name="parts"/>.</summary>
        public static TestSimulation EarthWithoutAir(PartCatalog parts) => Earth(_ => new VacuumAtmosphere(), parts);

        static TestSimulation Earth(Func<BodyCatalog, IAtmosphereModel> air, PartCatalog parts, SimulationSettings settings = null)
        {
            BodyCatalog catalog = TestBodies.CreateCatalog();
            var orbitMath = new KeplerOrbitMath();
            var gravity = new PatchedConicsGravityModel(catalog, new KeplerEphemeris(catalog, orbitMath), orbitMath);
            var landSea = new LandSeaMaskRegistry();
            var terrain = new LandSeaTerrain(new SphericalTerrain(catalog,
                new[] { new BodySurfaceHeight(TestBodies.Earth, 0), new BodySurfaceHeight(TestBodies.Moon, 0) }, new ILaunchSite[] { TestVehicles.Cape }, 200.0), landSea);
            IAtmosphereModel atmosphere = air(catalog);
            return new TestSimulation(gravity, atmosphere, new AtmosphericAmbient(catalog, atmosphere), terrain, parts, null, null, null, landSea, settings);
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

        static PartDefinition[] Concat(PartDefinition[] a, PartDefinition[] b)
        {
            var all = new List<PartDefinition>(a);
            all.AddRange(b);
            return all.ToArray();
        }
    }
}
