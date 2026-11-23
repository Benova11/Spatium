using Spatium.Gameplay.Cockpit;
using Spatium.Gameplay.Entry;
using Spatium.Gameplay.Sea;
using Spatium.Gameplay.Sites;
using Spatium.Gameplay.Sky;
using Spatium.Gameplay.Vehicles;
using VContainer;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The look of coming home (Sprint 5 T7): the entry plasma (its model, the presenter that draws it and keeps the glows, the camera's
    /// band for it), the sea (its waves, the ocean surface, the floating capsule, the splash), and the exposure bands in priority order.
    /// Their places in the frame order are written out in <see cref="SandboxLifetimeScope"/>.
    /// </summary>
    static class ReturnLookInstaller
    {
        public static void Register(IContainerBuilder builder, EntryEffectsSettings entry, OceanSettings ocean)
        {
            builder.RegisterInstance(entry);
            builder.Register<PlasmaModel>(Lifetime.Scoped);
            builder.Register<Incandescence>(Lifetime.Scoped);
            builder.Register<EntryLook>(Lifetime.Scoped);
            builder.Register<EntryEffectsPresenter>(Lifetime.Scoped).AsSelf().As<IEntryGlow>();
            builder.Register<EntryExposureBand>(Lifetime.Scoped);

            builder.RegisterInstance(ocean);
            builder.Register<OceanWaves>(Lifetime.Scoped);
            builder.Register<SeaViews>(Lifetime.Scoped).As<ISeaViews>();
            builder.Register<OceanPresenter>(Lifetime.Scoped).AsSelf().As<IOceanFrame>();
            builder.Register<FloatingPresenter>(Lifetime.Scoped);
            builder.Register<SplashPresenter>(Lifetime.Scoped);

            // The camera operator, and the viewpoints' say in its exposure: the cockpit first (it meters on the cabin), then the plasma,
            // then a bright plume (it stops down for it), then the floodlit pad at night (LaunchLookInstaller registers the last two).
            builder.Register<FocusSunlight>(Lifetime.Scoped).AsSelf().As<IFocusSunlight>();
            builder.Register<ExposureOperator>(Lifetime.Scoped);
            builder.Register<IExposureBand>(
                resolver => new ExposureBandChain(resolver.Resolve<CockpitExposureBand>(), resolver.Resolve<EntryExposureBand>(),
                    resolver.Resolve<PlumeExposureBand>(), resolver.Resolve<PadNightExposureBand>()),
                Lifetime.Scoped);
        }
    }
}
