using Spatium.Gameplay.Sites;
using Spatium.Gameplay.Sky;
using Spatium.Gameplay.Vehicles;
using Spatium.Services.Rendering;
using VContainer;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The launch's look (Sprint 6 T2): where the pad set stands, the effects' light (the Sun through the air, the plumes, the
    /// floodlights), the deluge's cloud, and the camera's bands for the plume and the floodlit pad. Their places in the frame order and
    /// the exposure chain are written out in <see cref="SandboxLifetimeScope"/> and <see cref="ReturnLookInstaller"/>.
    /// </summary>
    static class LaunchLookInstaller
    {
        public static void Register(IContainerBuilder builder, LaunchLookSettings settings)
        {
            builder.RegisterInstance(settings);
            builder.Register<LaunchPadPlacement>(Lifetime.Scoped).As<ILaunchPadPlacement>();
            builder.Register<ShaderEffectLighting>(Lifetime.Scoped).As<IEffectLighting>();
            builder.Register<AirLightPresenter>(Lifetime.Scoped);
            builder.Register<PadLightsPresenter>(Lifetime.Scoped).AsSelf().As<IPadFloodlights>();
            builder.Register<LaunchCloudLights>(Lifetime.Scoped).As<ILaunchCloudLights>();
            builder.Register<LaunchCloudPresenter>(Lifetime.Scoped);
            builder.Register<PlumeLightPresenter>(Lifetime.Scoped).AsSelf().As<IPlumeGlow>();
            builder.Register<PlumeExposureBand>(Lifetime.Scoped);
            builder.RegisterInstance(settings.ExhaustColumn);
            builder.Register<ExhaustColumnViews>(Lifetime.Scoped).As<IExhaustColumnViews>();
            builder.Register<ExhaustColumnSources>(Lifetime.Scoped);
            builder.Register<ExhaustColumnPresenter>(Lifetime.Scoped);
            builder.Register<SiteVegetationPresenter>(Lifetime.Scoped);
            builder.Register<PadNightExposureBand>(Lifetime.Scoped);
        }
    }
}
