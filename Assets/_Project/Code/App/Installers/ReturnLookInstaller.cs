using Spatium.Gameplay.Entry;
using Spatium.Gameplay.Sea;
using VContainer;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The look of coming home (Sprint 5 T7): the entry plasma (its model, the presenter that draws it and keeps the glows, the camera's
    /// band for it), the sea (its waves, the ocean surface, the floating capsule, the splash). The camera operator and its bands are
    /// <see cref="ExposureInstaller"/>'s.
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
        }
    }
}
