using System.Collections.Generic;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Gravity;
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

namespace Spatium.Core.Headless
{
    /// <summary>
    /// The simulation without the engine: the whole Core step wired as the sandbox scope wires it (<c>SandboxLifetimeScope</c>, the
    /// game's composition root, keeps its own registration), around the models and catalogues of a <see cref="HeadlessWorldInputs"/>.
    /// The phase order, written out once here and guarded against the scope's (<c>HeadlessPhaseOrderGuardTests</c>):
    /// Checkpoint → HeightFieldCommit → VehicleSystems → Guidance → Control → RailsHandoff → Propulsion → Aerodynamics → Parachutes →
    /// Gravity → Contact → Structure → (step probe) → Integration → Thermal → Coast → ReferenceFrame → MissionRecorder →
    /// MissionSystemsRecorder. The step probe (<see cref="StepProbePhase"/>) is the headless order's one extra phase: it only looks.
    /// <para>A composition root, not a service: plain construction of Core's reference implementations on the inputs' one settings bundle
    /// (<see cref="HeadlessWorldSettings"/>: Core's <c>*.Default</c>s unless the composition fills in the game's), no container. It is long because the step is; it decides
    /// nothing. One world per flight; a world is single-threaded, separate worlds share nothing and may run on separate threads
    /// (the catalogues it is given are read-only). The tests' <c>TestSimulation</c> derives from it.</para>
    /// </summary>
    public class HeadlessWorld : IFlightWorld
    {
        public HeadlessWorld(HeadlessWorldInputs inputs)
        {
            Definition = inputs;
            LandSea = inputs.LandSea;
            IGravityModel gravity = Gravity = inputs.Gravity;
            IAtmosphereModel atmosphere = Atmosphere = inputs.Atmosphere;
            IAmbientConditions ambient = inputs.Ambient;
            ITerrainModel terrain = Terrain = inputs.Terrain;
            IHeightFieldRegistry heightFields = inputs.HeightFields;
            // The seed the sandbox scope gives a new universe (SandboxLifetimeScope.RegisterSimulation: Seed = 1), kept the same on purpose so
            // a headless flight draws what the game's would; every world of a proof starts from it, which is what makes flights repeatable.
            Universe = new UniverseState { Seed = 1 };
            HeadlessWorldSettings tunables = inputs.Settings;
            Settings = tunables.Simulation;
            Catalog = inputs.Catalog;
            OrbitMath = new KeplerOrbitMath();
            Frames = new BodyFrames(Catalog);
            Parts = inputs.Parts;
            ISimulationEventSink Events = EventSink = inputs.Events;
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
            StagingRules = new StagingRules(Universe, Staging, Stages, Stages, Modules, Departing, tunables.Staging);
            Roles = new StageRoles(Universe, Parts, Topology);
            Clock = new SimulationClock(Universe, Settings);

            Ephemeris = new KeplerEphemeris(Catalog, OrbitMath);
            Stay = new SurfaceStay(Universe, Frames, Ephemeris, Catalog, terrain);
            PredictionSettings = tunables.Prediction;
            Planning = tunables.Planning;
            Predictor = new TrajectoryPredictor(gravity, OrbitMath, Catalog, Ephemeris, new ImpactSearch(Catalog, Frames, terrain, OrbitMath, PredictionSettings),
                new ClosestApproachSearch(Catalog, Ephemeris, OrbitMath, PredictionSettings), PredictionSettings);
            Anchoring = new ManoeuvreAnchoring(Universe, Predictor, OrbitMath, Catalog, PredictionSettings);
            PlanEditor = new FlightPlanEditor(Universe, Anchoring, Planning);
            PlanReader = new FlightPlanReader(Universe);
            Burns = new NodeBurnCalculator(Stages, Planning);
            BurnTiming = new NodeBurnTiming(UniverseReader, PlanReader, Burns, Planning, tunables.NodeExecution.MaxAcceleration);
            Power = new VehiclePower();
            SystemLog = new VehicleSystemEventLog(Universe, Events);
            Supply = new ThrusterSupply(Parts, Power, tunables.AttitudePropellant);
            Actuators = new TorqueActuators(Parts, Supply, SystemLog);
            Authority = new AttitudeAuthority(Universe, Parts, Mass, Actuators, tunables.AttitudeController, Supply);
            EngageTiming = new NodeEngageTiming(UniverseReader, PlanReader, Anchoring, BurnTiming, Authority, tunables.NodeExecution);
            ExecSettings = tunables.NodeExecution;
            var programServices = new ProgramVehicleServices(Telemetry, Modules, CutOff, Authority, EngageTiming);
            Exec = new NodeExecutionProgram(UniverseReader, PlanReader, PlanEditor, Anchoring, BurnTiming, programServices, ExecSettings);
            ExecStatus = new NodeExecutionStatus(UniverseReader, Telemetry, ExecSettings, Burns);
            DescentSettings = tunables.Descent;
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
            Sunlight = new Sunlight(Catalog, Ephemeris, tunables.Power);
            Descent = new DescentProgram(UniverseReader,
                new DescentAvailability(PlanReader, descentWorld, programServices, DescentThrust, DescentGeometry, engagement, DescentSettings),
                engagement, DescentPhases, DescentThrust, new LandingAzimuth(Sunlight, DescentSettings), DescentSettings);
            EntryPredictor = new EntryPredictor(Catalog, OrbitMath, Frames, terrain, Corridor);
            ReturnSettings = tunables.ReturnPlanning;
            Asymptote = new ReturnAsymptote(Catalog, Ephemeris, ReturnSettings);
            ReturnPlanner = new ReturnPlanner(Predictor, Catalog, OrbitMath, Asymptote, ReturnSettings);
            SurfaceAscentSettings = tunables.SurfaceAscent;
            LiftOff = new LiftOffStageReader(Stages);
            PlaneRule = new AscentPlaneRule(Asymptote, Frames, ReturnSettings, SurfaceAscentSettings);
            var surfaceGuidance = new SurfaceAscentGuidance(new PoweredExplicitGuidance(gravity), Catalog, LiftOff, CutOff, SurfaceAscentSettings);
            SurfaceAscent = new SurfaceAscentProgram(LiftOff, Catalog, Authority, Departing, new ISurfaceAscentPhase[]
            {
                new SurfaceLiftOffPhase(LiftOff, PlaneRule, Departing, tunables.Staging), new SurfaceRisePhase(surfaceGuidance, SurfaceAscentSettings),
                new SurfacePitchPhase(surfaceGuidance, SurfaceAscentSettings), new SurfaceGuidedPhase(surfaceGuidance),
                new SurfaceCutOffPhase(LiftOff, PlanEditor, OrbitMath, Catalog),
            }, tunables.Staging, SurfaceAscentSettings);
            SurfaceWindow = new SurfaceLaunchWindow(PlaneRule, Asymptote, Frames, Catalog, Ephemeris, SurfaceAscentSettings, ReturnSettings);
            ReturnReadouts = new ReturnReadouts(Universe, EntryPredictor, Ephemeris, Frames, Catalog, new EntryMass(Stages, Parts), ReturnBudget.From(
                Spatium.Core.Assembly.MissionTargetCatalog.For(Catalog.Get(inputs.HomeBody), inputs.HomeSite, 0.5 * System.Math.PI, 200e3).LunarLandingAndReturn));
            EntrySettings = tunables.EntryGuidance;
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
            SiteReadouts = new LandingSiteReadouts(Catalog, Ephemeris, Frames, terrain, UniverseReader, PlanReader, tunables.SiteFootprintRadius);
            DescentCommands = new DescentCommands(UniverseReader, Targets, PlanReader, Readouts, Telemetry, DescentGeometry, DescentSettings);
            Computer = new FlightComputer(Programs, Inputs, UniverseReader, PlanReader);
            Encounters = new EncounterAnalysis(Catalog, Ephemeris, OrbitMath, Frames, terrain, Corridor);

            var targets = new AttitudeTargetTable(Conditions, Mass, Universe, Sunlight);
            PowerModel = new PowerModel(Parts, new LoadConditions(Parts, Catalog), tunables.Power);
            LifeSupport = new LifeSupportModel(Parts, Power, tunables.LifeSupport);
            Links = new LinkModel(Parts, Catalog, Ephemeris, Frames, Power, tunables.Comms);
            HoldRule = new AttitudeHoldRule(Parts, Mass, Supply, Inputs, tunables.AttitudePropellant);
            Mechanisms = new VehicleMechanisms(Gear, Parts, Power, Shadowing);
            Systems = new Spatium.Core.VehicleSystems.VehicleSystems(new VehicleSystemRules(
                    new PowerRule(PowerModel, Sunlight, tunables.Power, tunables.Forecast),
                    new LifeSupportRule(LifeSupport),
                    HoldRule,
                    new CommsRule(Links, Parts, tunables.Comms, tunables.Forecast),
                    new MechanismsRule(Inputs, Mechanisms),
                    new DeadBandLatchRule(Inputs)),
                new VehiclePaths(gravity, Frames, Hold), SystemLog, tunables.Forecast);
            PowerReadouts = new PowerReadouts(Universe, PowerModel, Sunlight, Systems, new VehiclePaths(gravity, Frames, Hold), tunables.Power,
                tunables.Forecast);
            LifeSupportReadouts = new LifeSupportReadouts(Universe, LifeSupport);
            RcsReadouts = new AttitudePropellantReadouts(Universe, Parts, Supply, HoldRule);
            CommsReadouts = new CommsReadouts(Universe, Links, new VehiclePaths(gravity, Frames, Hold), Parts, tunables.Comms, tunables.Forecast);
            Floor = new RailsFloor(Catalog, terrain, tunables.Rails);
            Handoff = new RailsHandoff(Inputs, targets, Modules, Floor, Hold, Events, tunables.Rails);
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
            Phases = new ISimulationPhase[]
            {
                new CheckpointPhase(Checkpoints, Catalog),
                new HeightFieldCommitPhase(heightFields, terrain, Frames, Catalog, tunables.TerrainCommitClearance),
                new VehicleSystemsPhase(Systems, new AppendageLoads(Parts, new PartLoss(Separation, Events), SystemLog)),
                new GuidancePhase(Inputs, UniverseReader, Programs, BurnRecorder, Power),
                new ControlPhase(Inputs, StagingRules, new AttitudeControl(Mass, new AttitudeController(tunables.AttitudeController, new AttitudeSlewLimiter()), targets, Actuators),
                    Mechanisms, Power),
                new RailsHandoffPhase(Handoff),
                new PropulsionPhase(Parts, Mass, Topology, Propellant, ambient, Events, Recentring),
                Aerodynamics,
                Parachutes,
                new GravityPhase(gravity),
                new ContactPhase(Frames, terrain, ContactGeometry, Mass, Stability, Events, tunables.Contact),
                new StructurePhase(StructuralModel, Separation, Mass, Events),
                new StepProbePhase(inputs.Probe),
                new IntegrationPhase(gravity, Mass, Hold),
                Thermal = new ThermalPhase(Parts, Shadowing, Wake, Conditions, Heating = new StagnationHeating(Catalog, tunables.Thermal), new PartLoss(Separation, Events),
                    tunables.Thermal),
                new CoastPhase(ReferenceFrames),
                new ReferenceFramePhase(ReferenceFrames),
                new Spatium.Core.Mission.MissionRecorderPhase(Catalog, Frames, ParachuteReadouts, new Spatium.Core.Mission.MissionLegRules(), OrbitMath,
                    new Spatium.Core.Mission.MissionVehicleFacts(Stages, Roles, Parts, SiteReadouts)),
                new Spatium.Core.Mission.MissionSystemsRecorderPhase(PowerModel, LifeSupport, Supply, Parts),
            };
            Coordinator = new SimulationCoordinator(Universe, Phases, Settings, Clock, Rails, WarpLimits, Events);
        }

        /// <summary>What the world was built around.</summary>
        public HeadlessWorldInputs Definition { get; }

        /// <summary>The step's phases, first to last, as the coordinator runs them.</summary>
        public IReadOnlyList<ISimulationPhase> Phases { get; }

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
        public ThermalPhase Thermal { get; }

        /// <summary>The stagnation heating (convective + radiative).</summary>
        public StagnationHeating Heating { get; }
        public LandSeaMaskRegistry LandSea { get; }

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
        /// <summary>Where the step's events go (the inputs').</summary>
        public ISimulationEventSink EventSink { get; }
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

        // IFlightWorld: the same collaborators by their contracts (the properties above keep their concrete types for the tests).
        double IFlightWorld.FixedStep => Settings.FixedStep;
        ISimulationCoordinator IFlightWorld.Coordinator => Coordinator;
        IVehicleFactory IFlightWorld.Factory => Factory;
        Spatium.Core.Contact.IPadPlacement IFlightWorld.Pads => Pads;
        IControlInputBuffer IFlightWorld.Inputs => Inputs;
        IPartCatalog IFlightWorld.Parts => Parts;
        IBodyCatalog IFlightWorld.Catalog => Catalog;
        IBodyFrames IFlightWorld.Frames => Frames;
        IMassProperties IFlightWorld.Mass => Mass;
        IStageStack IFlightWorld.Stages => Stages;
        IOrbitReader IFlightWorld.Orbits => Orbits;
        IFlightConditions IFlightWorld.Conditions => Conditions;
        IAmbientConditions IFlightWorld.Ambient => Definition.Ambient;
        IAscentGuidance IFlightWorld.Guidance => Guidance;

        /// <summary>The read-only view of <paramref name="vehicle"/> (mass-derived figures through <see cref="Mass"/>).</summary>
        public IVehicleReader Reader(VehicleState vehicle)
        {
            UniverseReader.TryGetVehicle(vehicle.Id, out IVehicleReader reader);
            return reader;
        }
    }
}
