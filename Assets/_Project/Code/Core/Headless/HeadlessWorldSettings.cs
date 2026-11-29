using Spatium.Core.Comms;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.LifeSupport;
using Spatium.Core.Planning;
using Spatium.Core.Power;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Thermal;
using Spatium.Core.VehicleSystems;

namespace Spatium.Core.Headless
{
    /// <summary>
    /// Every tunable a <see cref="HeadlessWorld"/> flies on, in one bundle (immutable; gate-4 S2): the settings records the sandbox scope
    /// registers from its assets (<c>SimulationSettingsAsset</c>, <c>PlanningSettingsAsset</c>, <c>FlightControlSettings</c>) plus the three
    /// numbers it passes by hand. The composition that builds a world fills it — the game's values when the game builds one;
    /// <see cref="Default"/> is Core's own <c>*.Default</c>s, which the tests and the proofs have always flown. The assets must equal
    /// <see cref="Default"/> until App passes its own (<c>HeadlessSettingsGuardTests</c>, Unity side). A record of records: its one
    /// constructor is long because the step has that many tunable rules.
    /// </summary>
    public sealed class HeadlessWorldSettings
    {
        /// <summary>The landing-site footprint radius Core's tests have always flown, m (the game's: <c>FlightControlSettings.SiteFootprintRadius</c>).</summary>
        public const double DefaultSiteFootprintRadius = 5.5;

        public HeadlessWorldSettings(SimulationSettings simulation, RailsSettings rails, ContactSettings contact, ThermalSettings thermal,
            AttitudeControllerSettings attitudeController, NodeExecutionSettings nodeExecution, DescentSettings descent, SurfaceAscentSettings surfaceAscent,
            EntryGuidanceSettings entryGuidance, StagingSettings staging, ReturnPlanningSettings returnPlanning, PowerSettings power,
            LifeSupportSettings lifeSupport, CommsSettings comms, AttitudePropellantSettings attitudePropellant, SystemsForecastSettings forecast,
            PredictionSettings prediction, PlanningSettings planning, double terrainCommitClearance, double siteFootprintRadius, double padRadius)
        {
            Simulation = simulation;
            Rails = rails;
            Contact = contact;
            Thermal = thermal;
            AttitudeController = attitudeController;
            NodeExecution = nodeExecution;
            Descent = descent;
            SurfaceAscent = surfaceAscent;
            EntryGuidance = entryGuidance;
            Staging = staging;
            ReturnPlanning = returnPlanning;
            Power = power;
            LifeSupport = lifeSupport;
            Comms = comms;
            AttitudePropellant = attitudePropellant;
            Forecast = forecast;
            Prediction = prediction;
            Planning = planning;
            TerrainCommitClearance = terrainCommitClearance;
            SiteFootprintRadius = siteFootprintRadius;
            PadRadius = padRadius;
        }

        /// <summary>Core's defaults throughout (a new bundle each call; the records are immutable).</summary>
        public static HeadlessWorldSettings Default => new HeadlessWorldSettings(SimulationSettings.Default, RailsSettings.Default, ContactSettings.Default,
            ThermalSettings.Default, AttitudeControllerSettings.Default, NodeExecutionSettings.Default, DescentSettings.Default, SurfaceAscentSettings.Default,
            EntryGuidanceSettings.Default, StagingSettings.Default, ReturnPlanningSettings.Default, PowerSettings.Default, LifeSupportSettings.Default,
            CommsSettings.Default, AttitudePropellantSettings.Default, SystemsForecastSettings.Default, PredictionSettings.Default, PlanningSettings.Default,
            HeightFieldCommitPhase.DefaultClearance, DefaultSiteFootprintRadius, HeadlessEarthFactory.PadRadius);

        public SimulationSettings Simulation { get; }
        public RailsSettings Rails { get; }
        public ContactSettings Contact { get; }
        public ThermalSettings Thermal { get; }
        public AttitudeControllerSettings AttitudeController { get; }
        public NodeExecutionSettings NodeExecution { get; }
        public DescentSettings Descent { get; }
        public SurfaceAscentSettings SurfaceAscent { get; }
        public EntryGuidanceSettings EntryGuidance { get; }
        public StagingSettings Staging { get; }
        public ReturnPlanningSettings ReturnPlanning { get; }
        public PowerSettings Power { get; }
        public LifeSupportSettings LifeSupport { get; }
        public CommsSettings Comms { get; }
        public AttitudePropellantSettings AttitudePropellant { get; }
        public SystemsForecastSettings Forecast { get; }
        public PredictionSettings Prediction { get; }
        public PlanningSettings Planning { get; }

        /// <summary>The height-field commit clearance (<see cref="HeightFieldCommitPhase"/>), m.</summary>
        public double TerrainCommitClearance { get; }

        /// <summary>The landing-site read-outs' footprint radius, m.</summary>
        public double SiteFootprintRadius { get; }

        /// <summary>Radius of the pad's flat ground around each launch site, m (the world factory's terrain).</summary>
        public double PadRadius { get; }

        /// <summary>This bundle stepped on other step settings (step-size checks).</summary>
        public HeadlessWorldSettings With(SimulationSettings simulation) => new HeadlessWorldSettings(simulation, Rails, Contact, Thermal, AttitudeController,
            NodeExecution, Descent, SurfaceAscent, EntryGuidance, Staging, ReturnPlanning, Power, LifeSupport, Comms, AttitudePropellant, Forecast, Prediction,
            Planning, TerrainCommitClearance, SiteFootprintRadius, PadRadius);

        /// <summary>This bundle with other contact settings (contact-law checks).</summary>
        public HeadlessWorldSettings With(ContactSettings contact) => new HeadlessWorldSettings(Simulation, Rails, contact, Thermal, AttitudeController,
            NodeExecution, Descent, SurfaceAscent, EntryGuidance, Staging, ReturnPlanning, Power, LifeSupport, Comms, AttitudePropellant, Forecast, Prediction,
            Planning, TerrainCommitClearance, SiteFootprintRadius, PadRadius);
    }
}
