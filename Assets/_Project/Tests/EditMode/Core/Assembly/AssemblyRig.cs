using Spatium.Core.Aerodynamics;
using Spatium.Core.Assembly;
using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;

namespace Spatium.Tests.EditMode.Core.AssemblyModel
{
    /// <summary>
    /// The tests' composition root for the assembly model, wired as the engine side's assembly scope will wire it: the
    /// flight's own services (mass, topology, stage stack, aerodynamics phase on reference conditions, rigid structural model
    /// with the surface hold) over a placeholder-aware catalog of <see cref="AssemblyTestParts"/>, the test bodies and the
    /// 1976 standard atmosphere.
    /// </summary>
    public sealed class AssemblyRig
    {
        public AssemblyRig()
            : this(AssemblyTestParts.Catalog())
        {
        }

        /// <summary>The rig over <paramref name="parts"/> (e.g. the LV-9 hand copy's catalogue).</summary>
        public AssemblyRig(PartCatalog parts)
        {
            Catalog = new PlaceholderPartCatalog(parts);
            Settings = AssemblySettings.Default;
            // The hall's designs fly FlightControlSettings' defaults: 4 g, due east, 200 km (the engine side passes the asset's values).
            Cases = ReferenceLoadCases.Default.WithAscentAccelerationLimit(4 * Spatium.Core.Math.PhysicalConstants.StandardGravity);
            Kinds = NodeKindTable.Default;
            Bodies = TestBodies.CreateCatalog();
            Atmosphere = new LayeredAtmosphereModel(Bodies);
            Targets = MissionTargetCatalog.For(Bodies.Get(TestBodies.Earth), Support.TestVehicles.Cape, 0.5 * System.Math.PI, 200000);

            Mass = new MassPropertiesCalculator(Catalog);
            Topology = new VehicleTopology(Catalog);
            Extents = new VehicleExtents(Catalog);
            Modules = new VehicleModuleQuery(Catalog);
            Propellant = new PropellantSource(Catalog, Topology);
            Stack = new StageStack(new Spatium.Core.Simulation.UniverseState(), Catalog, Topology);
            Hold = new SurfaceHold(new BodyFrames(Bodies), Mass);
            Structure = new RigidStructuralModel(Catalog, Mass, Mass, Topology, Hold, new VehicleSupport(Modules, Extents));
            FlightConditions = new ReferenceFlightConditions();
            AerodynamicsPhase = new AerodynamicsPhase(Catalog, Mass, new StackShadowing(Catalog), FlightConditions, new HeatShieldWake(Catalog));

            Rules = new AttachmentRules(Catalog, Kinds, NodePairingTable.Default, Settings);
            Adapters = new AdapterQuery(Catalog, Kinds, Settings);
            Geometry = new DesignGeometryService(Catalog, Extents, Kinds, Settings);
            Actions = new StageActionTable(Catalog, Kinds);
            StagingTopology = new StagingTopologyBuilder(Catalog, Actions, Kinds);
            AutoStaging = new AutoStaging(StagingTopology, new PayloadHardware(Catalog));
            Symmetry = new SymmetryPlanner(Catalog, Kinds, Settings);
            Converter = new DesignBlueprintConverter(Catalog, Geometry, AutoStaging, Kinds, Settings, Symmetry);
            StagingOperations = new StagingOperations(AutoStaging, Actions);
            Tweakables = new TweakableRules(Catalog, Catalog);
            Operations = new DesignOperations(Catalog, Rules, StagingOperations, Symmetry,
                new DesignRerooting(Catalog, Kinds, Settings), Tweakables, Settings);
            Editor = new VehicleDesignEditor(Operations, StagingOperations, new DesignHistory(Settings));
            StagingChecks = new StagingChecks(StagingTopology, Catalog);
            Conditions = new StageConditionResolver(Bodies, Atmosphere, Settings, ReferenceAscent.Default);
            Builder = new DesignVehicleBuilder(Converter, Geometry, Catalog);
            Performance = new DesignStagePerformance(Builder, Stack, Mass, new EnginePropellantCheck(Catalog, Topology, Propellant), Conditions, Actions,
                Catalog);
            Burnouts = new StageBurnouts(Builder, Stack);
            ReferenceAerodynamics = new ReferenceAerodynamics(AerodynamicsPhase, FlightConditions, Cases);
            Thrust = new ReferenceThrust(Catalog);
            MaxQ = new MaxQTrim(ReferenceAerodynamics, Thrust, Mass, Cases);
            Centres = new DesignCentres(Builder, Mass, Burnouts, ReferenceAerodynamics, Thrust, MaxQ, Cases);
            Loads = new DesignLoads(Builder, Structure, Burnouts, Thrust, MaxQ, Mass, Cases);
            Analysis = new DesignAnalysis(Builder, Performance, Centres, Loads, new DeltaVBudgetCalculator(), Settings);
            Preview = new PlacementPreviewService(Operations, Performance);
            Checklist = new DesignChecklistService(StagingChecks, Catalog, Catalog, Settings);
        }

        public PlaceholderPartCatalog Catalog { get; }
        public AssemblySettings Settings { get; }
        public ReferenceLoadCases Cases { get; }
        public MissionTargetCatalog Targets { get; }
        public NodeKindTable Kinds { get; }
        public BodyCatalog Bodies { get; }
        public IAtmosphereModel Atmosphere { get; }
        public MassPropertiesCalculator Mass { get; }
        public VehicleTopology Topology { get; }
        public VehicleExtents Extents { get; }
        public VehicleModuleQuery Modules { get; }
        public PropellantSource Propellant { get; }
        public StageStack Stack { get; }
        public SurfaceHold Hold { get; }
        public RigidStructuralModel Structure { get; }
        public ReferenceFlightConditions FlightConditions { get; }
        public AerodynamicsPhase AerodynamicsPhase { get; }
        public AttachmentRules Rules { get; }
        public AdapterQuery Adapters { get; }
        public DesignGeometryService Geometry { get; }
        public StageActionTable Actions { get; }
        public StagingTopologyBuilder StagingTopology { get; }
        public AutoStaging AutoStaging { get; }
        public SymmetryPlanner Symmetry { get; }
        public DesignBlueprintConverter Converter { get; }
        public StagingOperations StagingOperations { get; }
        public TweakableRules Tweakables { get; }
        public DesignOperations Operations { get; }
        public VehicleDesignEditor Editor { get; }
        public StagingChecks StagingChecks { get; }
        public StageConditionResolver Conditions { get; }
        public DesignVehicleBuilder Builder { get; }
        public DesignStagePerformance Performance { get; }
        public StageBurnouts Burnouts { get; }
        public ReferenceAerodynamics ReferenceAerodynamics { get; }
        public ReferenceThrust Thrust { get; }
        public MaxQTrim MaxQ { get; }
        public DesignCentres Centres { get; }
        public DesignLoads Loads { get; }
        public DesignAnalysis Analysis { get; }
        public PlacementPreviewService Preview { get; }
        public DesignChecklistService Checklist { get; }

        /// <summary>LV-1 (the shipped blueprint mirror) as a design.</summary>
        public VehicleDesign Lv1() => Converter.FromBlueprint(Support.TestVehicles.Lv1());
    }
}
