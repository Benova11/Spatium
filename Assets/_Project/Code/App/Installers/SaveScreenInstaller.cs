using Spatium.Gameplay.Session;
using Spatium.Meta.Saves;
using Spatium.Services.Input;
using Spatium.Services.Rendering;
using Spatium.UI.Hud;
using Spatium.UI.Saves;
using Spatium.UI.Settings;
using VContainer;
using VContainer.Unity;

namespace Spatium.App.Installers
{
    /// <summary>
    /// Saves and settings on screen (S6 T6b; living-vehicle UX §11–§12): in flight — <c>F5</c>/<c>F9</c>, the save indicator, the periodic
    /// autosave, the advisory after every load, the save / load and settings pages over the flight menu, a failed resume's message, and the
    /// settings applied (display, volumes, graphics quality); on the entry screen — the same pages, CONTINUE and the display settings. Their
    /// place in the sandbox's frame order is written out in <see cref="SandboxLifetimeScope"/>.
    /// </summary>
    static class SaveScreenInstaller
    {
        /// <summary>The parts both scenes share: the pages' views and presenters, the menu keys, the key reference and the save words.</summary>
        static void RegisterPages(IContainerBuilder builder, SaveScreenView saveScreen, SettingsScreenView settingsScreen)
        {
            builder.RegisterComponent(saveScreen);
            builder.RegisterComponent(settingsScreen);
            builder.Register<InputSystemMenuControls>(Lifetime.Scoped).As<IMenuInput>();
            builder.Register<InputSystemAssemblyControls>(Lifetime.Scoped).AsSelf();
            builder.Register<IKeyReference>(
                resolver => new KeyReference(resolver.Resolve<InputSystemControls>(), resolver.Resolve<InputSystemAssemblyControls>()), Lifetime.Scoped);
            builder.Register<SaveServices>(Lifetime.Scoped);
            builder.Register<SaveEntryWords>(Lifetime.Scoped);
            builder.Register<SaveScreenPresenter>(Lifetime.Scoped).As<ISaveScreens, ISaveScreenCommands>();
            builder.Register<SettingsScreenPresenter>(Lifetime.Scoped).As<ISettingsScreen>();
            builder.Register<MenuPages>(Lifetime.Scoped);
        }

        /// <summary>In flight (the sandbox scope).</summary>
        public static void RegisterFlight(IContainerBuilder builder, SaveScreenView saveScreen, SettingsScreenView settingsScreen, GraphicsQualityTier[] tiers)
        {
            RegisterPages(builder, saveScreen, settingsScreen);
            builder.Register<CatalogBodyNames>(Lifetime.Scoped).As<IBodyNames>();
            builder.Register<FlightSaveHost>(Lifetime.Scoped).As<ISaveScreenHost>();
            builder.Register<MenuPagesPresenter>(Lifetime.Scoped);
            builder.Register<FlightMenuActions>(Lifetime.Scoped);
            builder.Register<SaveKeysSources>(Lifetime.Scoped);
            builder.Register<SaveKeysPresenter>(Lifetime.Scoped).AsSelf().As<IQuickSaveKeys>();
            builder.Register<SaveIndicatorPresenter>(Lifetime.Scoped);
            builder.Register<AutosavePresenter>(Lifetime.Scoped);
            builder.Register<LoadAdvisoryPresenter>(Lifetime.Scoped);
            builder.Register<ResumeFailurePresenter>(Lifetime.Scoped);
            builder.Register<DisplaySettingsPresenter>(resolver => new DisplaySettingsPresenter(resolver.Resolve<FlightHudView>(),
                resolver.Resolve<Spatium.Services.Settings.IUserSettings>()), Lifetime.Scoped);
            builder.Register<AudioVolumePresenter>(Lifetime.Scoped);
            builder.RegisterInstance(new GraphicsQualityTiers(tiers));
            builder.Register<GraphicsQualityPresenter>(Lifetime.Scoped);
        }

        /// <summary>On the entry screen (its scope): the saves listed from disk, nothing to save or load into, CONTINUE's path for a load.</summary>
        public static void RegisterEntry(IContainerBuilder builder, SaveScreenView saveScreen, SettingsScreenView settingsScreen)
        {
            RegisterPages(builder, saveScreen, settingsScreen);
            builder.Register<InputSystemControls>(Lifetime.Scoped).AsSelf();
            builder.RegisterInstance(SaveMigrationTable.Default);
            builder.RegisterInstance(SaveInstaller.SectionTypes);
            builder.Register<Spatium.Core.Simulation.StateShape>(Lifetime.Scoped).As<Spatium.Core.Simulation.IStateShape>();
            builder.Register<FlightSaveCodec>(Lifetime.Scoped).As<IFlightSaveCodec>();
            builder.Register<ISaveStorage>(resolver => new Spatium.App.Storage.FileSaveStorage(
                new Spatium.Services.Storage.FileTextStore(resolver.Resolve<Spatium.Services.Runtime.IStoragePaths>().SaveDirectory, SaveFormat.Extension)),
                Lifetime.Scoped);
            builder.Register<SaveCatalogue>(Lifetime.Scoped).As<ISaveCatalogue, ISaveCatalogueIndex>();
            builder.Register<NullFlightSaver>(Lifetime.Scoped).As<IFlightSaver>();
            builder.Register<NullFlightLoader>(Lifetime.Scoped).As<IFlightLoader>();
            builder.Register<FlightIdentity>(Lifetime.Scoped).As<IFlightIdentity>();
            builder.Register<IdBodyNames>(Lifetime.Scoped).As<IBodyNames>();
            builder.Register<Spatium.UI.Formatting.UnitFormatter>(Lifetime.Scoped).As<Spatium.UI.Formatting.IUnitFormatter>();
            builder.Register<EntrySaveHost>(Lifetime.Scoped).As<ISaveScreenHost>();
        }
    }
}
