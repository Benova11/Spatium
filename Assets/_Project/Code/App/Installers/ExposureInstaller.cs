using Spatium.Gameplay.Cockpit;
using Spatium.Gameplay.Entry;
using Spatium.Gameplay.Sites;
using Spatium.Gameplay.Sky;
using Spatium.Gameplay.Vehicles;
using VContainer;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The camera operator (S6 T10: out of the return look's installer, which did not own it): the Sun as the focus sees it, the exposure
    /// operator, and the viewpoints' say in its exposure in priority order — the cockpit first (it meters on the cabin), then the entry
    /// plasma, then a bright plume (it stops down for it), then the floodlit pad at night. The bands themselves are registered by their
    /// features' installers (cockpit, return look, launch look); their place in the frame order is in <see cref="SandboxLifetimeScope"/>.
    /// </summary>
    static class ExposureInstaller
    {
        public static void Register(IContainerBuilder builder)
        {
            builder.Register<FocusSunlight>(Lifetime.Scoped).AsSelf().As<IFocusSunlight>();
            builder.Register<ExposureOperator>(Lifetime.Scoped);
            builder.Register<IExposureBand>(
                resolver => new ExposureBandChain(resolver.Resolve<CockpitExposureBand>(), resolver.Resolve<EntryExposureBand>(),
                    resolver.Resolve<PlumeExposureBand>(), resolver.Resolve<PadNightExposureBand>()),
                Lifetime.Scoped);
        }
    }
}
