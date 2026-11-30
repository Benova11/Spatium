using System;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Company.Flight;
using Spatium.Company.Random;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Headless;
using Spatium.Core.Proving;
using Spatium.Core.Sheets;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Company.Proving;
using Spatium.Gameplay.Company.Scenarios;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Vehicles;
using Spatium.Gameplay.Vehicles.Data;
using VContainer;

namespace Spatium.App.Installers
{
    /// <summary>The game's settings assets the company's flight side is built from, as one argument.</summary>
    readonly struct CompanyFlightAssets
    {
        public CompanyFlightAssets(UniverseAsset universe, PartLibraryAsset parts, SimulationSettingsAsset simulation, PlanningSettingsAsset planning,
            FlightControlSettings flight)
        {
            Universe = universe;
            Parts = parts;
            Simulation = simulation;
            Planning = planning;
            Flight = flight;
        }

        public UniverseAsset Universe { get; }
        public PartLibraryAsset Parts { get; }
        public SimulationSettingsAsset Simulation { get; }
        public PlanningSettingsAsset Planning { get; }
        public FlightControlSettings Flight { get; }
    }

    /// <summary>
    /// The real flight side behind the company's contracts (S8 T3; ADR-0025 — no stand-in): the simulation's hall estimate as the
    /// company's instant estimate, its Prove as the proofs, flights resolved on proven numbers, the parts' own bill. Everything is built
    /// from the game's assets, mapped as the sandbox maps them: the bodies, the launch site, the parts (with the scenario's engine
    /// variants), the ascent program the stock LV-1 flies as the trim's template, and a headless world on the game's own tunables
    /// (<see cref="HeadlessWorldSettings"/> filled here, not Core's defaults).
    /// </summary>
    static class CompanyFlightInstaller
    {
        /// <summary>Kicks either side of the fitted one that a proof's trim flies first (S8 T1: same payload as the whole grid, half the flights).</summary>
        const int SeededKickSteps = 2;

        public static void Register(IContainerBuilder builder, CompanyFlightAssets assets)
        {
            // Definitions cross into Core as plain records, built once by the mappers (rules §9).
            builder.Register<BodyCatalog>(_ => BodyDefinitionMapper.ToCatalog(assets.Universe), Lifetime.Scoped).AsSelf().As<IBodyCatalog>();
            builder.Register<ILaunchSite>(_ => BodyDefinitionMapper.ToLaunchSite(assets.Universe), Lifetime.Scoped);
            builder.Register(_ => WorldSettings(assets), Lifetime.Scoped);
            builder.Register<SheetEstimateSettings>(_ => SheetEstimateSettings.Default, Lifetime.Scoped);

            // The trim: the stock LV-1's program (the one the proofs were fitted with) as its template, searched from the fitted seed, on
            // every core but one (the frame's).
            builder.Register(resolver =>
            {
                FlightControlSettings flight = assets.Flight;
                AscentParameters template = AscentProgramSource.Build(flight.AscentProgram, flight.AscentKickReferenceThrustToWeight,
                    resolver.Resolve<IStockVehicles>().Default.AscentProgram);
                return AscentTrimSettings.Default(template, Math.Max(1, Environment.ProcessorCount - 1)).SearchedFromTheSeed(SeededKickSteps);
            }, Lifetime.Scoped);

            // The scenario in parts terms, keyed by a hash of everything a proof depends on (a proof made on other data is stale).
            builder.Register(resolver =>
            {
                ILaunchSite site = resolver.Resolve<ILaunchSite>();
                var source = new RealYearOneFlightSide(resolver.Resolve<IBodyCatalog>());
                // The table's own figures are part of the model's identity already (SheetMapping.ModelId); the id here covers what it stands on.
                CompanyFlightSide plain = source.Load(site, string.Empty);
                PartCatalog parts = PartCatalogVariants.With(VehicleDefinitionMapper.ToCatalog(assets.Parts), plain.EngineVariants);
                return new FlightSideData(source.Load(site, DataId(resolver, parts, site)), parts);
            }, Lifetime.Scoped);
            builder.Register<PartCatalog>(resolver => resolver.Resolve<FlightSideData>().Parts, Lifetime.Scoped).AsSelf().As<IPartCatalog>();
            builder.Register<SheetMappingSettings>(resolver => resolver.Resolve<FlightSideData>().Side.Mapping, Lifetime.Scoped);
            builder.Register<FlightVariationSettings>(resolver => resolver.Resolve<FlightSideData>().Side.Variation, Lifetime.Scoped);

            // The headless world and the proof (Core).
            builder.Register<IHeadlessWorldFactory>(resolver =>
            {
                ILaunchSite site = resolver.Resolve<ILaunchSite>();
                return new HeadlessEarthFactory(resolver.Resolve<BodyCatalog>(), site, new[] { site }, resolver.Resolve<HeadlessWorldSettings>());
            }, Lifetime.Scoped);
            builder.Register<AscentRunner>(Lifetime.Scoped).As<IAscentRunner>();
            builder.Register<PadReadout>(Lifetime.Scoped).As<IPadReadout>();
            builder.Register<AscentTrim>(Lifetime.Scoped).As<IAscentTrim>();
            builder.Register<FlightProof>(Lifetime.Scoped).As<IFlightProof>();

            // The sheet builder and the hall estimate (Core), sized for the program the proofs fly.
            builder.Register(_ => SheetPartsTable.Stock(), Lifetime.Scoped);
            builder.Register<ISheetStructure>(resolver => new LoadSizedStructure(Structure(resolver.Resolve<AscentTrimSettings>())), Lifetime.Scoped);
            builder.Register<SheetVehicleBuilder>(Lifetime.Scoped).As<ISheetVehicleBuilder>();
            builder.Register<ISheetEstimate>(resolver => new SheetEstimate(resolver.Resolve<IBodyCatalog>(), resolver.Resolve<SheetEstimateSettings>(),
                resolver.Resolve<AscentTrimSettings>().WeakStageThrustToWeight), Lifetime.Scoped);

            // The adapters (Spatium.Gameplay.Company: where flight adapters live, rules §12).
            builder.Register<SheetMapping>(Lifetime.Scoped).As<ISheetMapping>();
            builder.Register<SheetDesigns>(Lifetime.Scoped).As<ISheetDesigns>();
            builder.Register<FlightVariation>(Lifetime.Scoped).As<IFlightVariation>();
            builder.Register<SheetFlightEstimator>(Lifetime.Scoped);
            // The read models ask the same questions at every refresh, and a payload search costs tens of milliseconds: answers are remembered.
            builder.Register<IFlightEstimator>(resolver => new RememberedFlightEstimator(resolver.Resolve<SheetFlightEstimator>()), Lifetime.Scoped);
            builder.Register<ProvenFlightResolver>(Lifetime.Scoped).As<IFlightResolver>();
            builder.Register<SheetDesignCostInputs>(Lifetime.Scoped).As<IDesignCostInputs>();
            builder.Register<SimulationProofFlights>(Lifetime.Scoped).As<IProofFlights>();

            // A watched flight (S8 T6): its tunables, the day it flies on, the art an engine variant wears, and the planner that turns
            // the company's draw into the flight the simulation flies.
            builder.Register(_ => Spatium.Gameplay.Company.Watch.WatchSettings.Default, Lifetime.Scoped);
            builder.Register<Spatium.Gameplay.Company.Watch.IWatchCalendar>(
                resolver => new Spatium.Gameplay.Company.Watch.WatchCalendar(assets.Universe.StartTime, resolver.Resolve<Spatium.Gameplay.Company.Watch.WatchSettings>()),
                Lifetime.Scoped);
            builder.Register(resolver =>
            {
                var templates = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (EngineVariant variant in resolver.Resolve<FlightSideData>().Side.EngineVariants)
                {
                    templates[variant.PartId] = variant.BasePartId;
                }

                return new Spatium.Gameplay.Company.Watch.WatchArt(templates);
            }, Lifetime.Scoped);
            builder.Register<Spatium.Gameplay.Company.Watch.WatchPlanner>(Lifetime.Scoped).As<Spatium.Gameplay.Company.Watch.IWatchPlanner>();
        }

        /// <summary>A scenario's flight-side table and the catalogue it is flown with (its engine variants added).</summary>
        sealed class FlightSideData
        {
            public FlightSideData(CompanyFlightSide side, PartCatalog parts)
            {
                Side = side;
                Parts = parts;
            }

            public CompanyFlightSide Side { get; }
            public PartCatalog Parts { get; }
        }

        /// <summary>The sizing rule for the program the proofs fly: its acceleration limit and the trim grid's highest max-q setting.</summary>
        static SheetStructureSettings Structure(AscentTrimSettings trim)
        {
            double maxQ = 0;
            foreach (double limit in trim.DynamicPressureLimits)
            {
                maxQ = Math.Max(maxQ, limit);
            }

            return SheetStructureSettings.For(trim.Template.MaxAcceleration, maxQ);
        }

        /// <summary>
        /// The identity of the data the proofs are flown on (gate-4 S9, the composition root's half): Core's state hash over every part,
        /// the bodies, the site, the world's tunables, the trim and the estimate's settings. A change of any number in any of them makes
        /// another model, and the records made on the old one stale.
        /// </summary>
        static string DataId(IObjectResolver resolver, PartCatalog parts, ILaunchSite site)
        {
            var roots = new List<object>();
            foreach (PartDefinition part in parts.Parts)
            {
                roots.Add(part);
            }

            foreach (CelestialBodyDefinition body in resolver.Resolve<IBodyCatalog>().Bodies)
            {
                roots.Add(body);
            }

            roots.Add(site);
            roots.Add(resolver.Resolve<HeadlessWorldSettings>());
            roots.Add(resolver.Resolve<AscentTrimSettings>());
            roots.Add(resolver.Resolve<SheetEstimateSettings>());
            roots.Add(SheetPartsTable.Stock());
            return new StateHasher(new StateShape()).Hash(roots).ToString("x16", CultureInfo.InvariantCulture);
        }

        /// <summary>The game's tunables as the headless world's bundle: each record mapped from its asset as the sandbox scope maps it (one home per number).</summary>
        static HeadlessWorldSettings WorldSettings(CompanyFlightAssets assets)
        {
            SimulationSettingsAsset simulation = assets.Simulation;
            VehicleSystemsSettingsData systems = simulation.VehicleSystems;
            FlightControlSettings flight = assets.Flight;
            return new HeadlessWorldSettings(simulation.ToSimulationSettings(), simulation.ToRailsSettings(), simulation.ToContactSettings(), simulation.ToThermalSettings(),
                simulation.ToAttitudeControllerSettings(), flight.NodeExecution, flight.Descent, flight.SurfaceAscent, flight.EntryGuidance, flight.Staging,
                flight.ReturnPlanning, systems.ToPowerSettings(), systems.ToLifeSupportSettings(), systems.ToCommsSettings(), systems.ToAttitudePropellantSettings(),
                systems.ToForecastSettings(), assets.Planning.ToPredictionSettings(), assets.Planning.ToPlanningSettings(), simulation.TerrainCommitClearance,
                flight.SiteFootprintRadius, simulation.PadRadius);
        }
    }
}
