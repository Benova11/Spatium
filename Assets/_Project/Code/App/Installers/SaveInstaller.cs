using System.Collections.Generic;
using Spatium.App.Storage;
using Spatium.Core.Bodies;
using Spatium.Core.Comms;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.LifeSupport;
using Spatium.Core.Planning;
using Spatium.Core.Power;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Thermal;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;
using Spatium.Meta.Saves;
using Spatium.Services.Runtime;
using Spatium.Services.Storage;
using VContainer;

namespace Spatium.App.Installers
{
    /// <summary>
    /// Flight saves (S6 T5; living-vehicle UX §11): the format, the saves folder, the catalogue, the saver and loader, and the checkpoints as
    /// autosaves on disk (replacing the in-memory ones); S6 T6b: the start-up listing, the session from a save and the launch section. The content a save is checked against is the session's part catalogue, bodies and
    /// the simulation's settings records, listed here by name (one list).
    /// </summary>
    static class SaveInstaller
    {
        /// <summary>
        /// The engine-side sections' value types of Spatium's own (S6 gate-4 N3; one list): with the state roots, the only types a save file may
        /// name. The hints section is a list of strings (no entry needed).
        /// </summary>
        public static SaveSectionTypes SectionTypes { get; } = new SaveSectionTypes(new[]
        {
            typeof(Spatium.Gameplay.Session.LaunchRecord),
            // S8 T3, a company save's sections: the company year (state, proofs) and the orbital asset registry.
            typeof(Spatium.Company.Session.CompanySnapshot),
            typeof(Spatium.Core.OrbitalAssets.OrbitalAssetRegistryState),
        });

        public static void Register(IContainerBuilder builder)
        {
            RegisterSaveStack(builder);
            builder.Register<ContentHasher>(Lifetime.Scoped);
            builder.Register(resolver => new SaveContentSources(resolver.Resolve<IPartCatalog>(), resolver.Resolve<IBodyCatalog>(), Settings(resolver)),
                Lifetime.Scoped);
            builder.Register<SaveContent>(Lifetime.Scoped);
            builder.Register<SaveSlotPolicy>(Lifetime.Scoped);

            builder.Register<SaveEnvironment>(Lifetime.Scoped);
            builder.Register<FlightSaveSections>(Lifetime.Scoped).As<IFlightSaveSections>();
            builder.Register<FlightSnapshots>(Lifetime.Scoped).As<IFlightSnapshots>();
            builder.Register<SaveWriter>(Lifetime.Scoped).As<IFlightSaveWriter, ISaveActivity>();
            builder.Register<FlightSaver>(Lifetime.Scoped).As<IFlightSaver>();
            builder.Register<FlightSwap>(Lifetime.Scoped).As<IFlightSwap>();
            builder.Register<FlightLoader>(Lifetime.Scoped).As<IFlightLoader, IFlightLoadNow>();
            // The checkpoint phase takes through the taker alone (no path from a step's phase to the loader and the coordinator).
            builder.Register<AutosaveTaker>(Lifetime.Scoped).As<IAutosaveTaker, ICheckpointTaker>();
            builder.Register<AutosaveCheckpoints>(Lifetime.Scoped).As<ISimulationCheckpoints>();

            // S6 T6b: the saves on disk listed before the first frame; a session from a save (CONTINUE) loads it at start, through Gameplay's
            // contract on the Meta loader; the launch rides in every save (its own section, registered as the scope is built).
            builder.Register<RefreshSaveCatalogueCommand>(Lifetime.Scoped);
            builder.Register<Spatium.App.Saves.FlightResume>(Lifetime.Scoped).As<Spatium.Gameplay.Session.IFlightResume, Spatium.UI.Saves.IResumeOutcome>();
            builder.Register<Spatium.Gameplay.Session.ResumeFlightCommand>(Lifetime.Scoped);
            builder.Register<Spatium.Gameplay.Session.LaunchSaveSection>(Lifetime.Scoped);
            builder.RegisterBuildCallback(container => container.Resolve<Spatium.Gameplay.Session.LaunchSaveSection>());
        }

        /// <summary>
        /// The saves on disk, as both scopes read them (the sandbox's and the entry screen's): the format's migrations and codec, the saves
        /// folder, the catalogue listing it, and the flight's identity. One list, so the two scopes cannot drift apart.
        /// </summary>
        public static void RegisterSaveStack(IContainerBuilder builder)
        {
            builder.RegisterInstance(SaveMigrationTable.Default);
            builder.RegisterInstance(SectionTypes);
            builder.Register<FlightSaveCodec>(Lifetime.Scoped).As<IFlightSaveCodec>();
            builder.Register<ISaveStorage>(
                resolver => new FileSaveStorage(new FileTextStore(resolver.Resolve<IStoragePaths>().SaveDirectory, SaveFormat.Extension)), Lifetime.Scoped);
            builder.Register<SaveCatalogue>(Lifetime.Scoped).As<ISaveCatalogue, ISaveCatalogueIndex>();
            builder.Register<FlightIdentity>(Lifetime.Scoped).As<IFlightIdentity>();
            // S8 T3: the company saves beside them, listed for the title screen's Continue.
            RegisterCompanyStore(builder);
            builder.Register<CompanySaveList>(Lifetime.Scoped).As<ICompanySaveList>();
        }

        /// <summary>
        /// The company scene's half of the save stack (S8 T3): the same format (migrations, allow-list, codec) and the company saves'
        /// folder view. A company save is its own kind (<see cref="CompanySaveFormat"/>): no flight catalogue, no flight identity.
        /// </summary>
        public static void RegisterCompanySaveStack(IContainerBuilder builder)
        {
            builder.RegisterInstance(SaveMigrationTable.Default);
            builder.RegisterInstance(SectionTypes);
            builder.Register<FlightSaveCodec>(Lifetime.Scoped).As<IFlightSaveCodec>();
            RegisterCompanyStore(builder);
        }

        /// <summary>The company saves on disk: the saves folder seen through the company save's extension, so neither list shows the other's files.</summary>
        static void RegisterCompanyStore(IContainerBuilder builder) => builder.Register(
            resolver => new CompanySaveStore(new FileSaveStorage(new FileTextStore(resolver.Resolve<IStoragePaths>().SaveDirectory, CompanySaveFormat.Extension))),
            Lifetime.Scoped);

        /// <summary>The settings records a flight depends on, by name (a save made under other values is ContentChanged).</summary>
        static IReadOnlyList<KeyValuePair<string, object>> Settings(IObjectResolver resolver) => new[]
        {
            Entry<SimulationSettings>(resolver), Entry<RailsSettings>(resolver), Entry<ContactSettings>(resolver), Entry<ThermalSettings>(resolver),
            Entry<AttitudeControllerSettings>(resolver), Entry<NodeExecutionSettings>(resolver), Entry<DescentSettings>(resolver),
            Entry<SurfaceAscentSettings>(resolver), Entry<EntryGuidanceSettings>(resolver), Entry<StagingSettings>(resolver), Entry<PowerSettings>(resolver),
            Entry<LifeSupportSettings>(resolver), Entry<CommsSettings>(resolver), Entry<AttitudePropellantSettings>(resolver),
            Entry<SystemsForecastSettings>(resolver), Entry<PredictionSettings>(resolver), Entry<PlanningSettings>(resolver),
        };

        static KeyValuePair<string, object> Entry<T>(IObjectResolver resolver) => new KeyValuePair<string, object>(typeof(T).Name, resolver.Resolve<T>());
    }
}
