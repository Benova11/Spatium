using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.UI.Hud;
using Spatium.UI.Map;
using VContainer;
using VContainer.Unity;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The flight computer's UI and the landing instruments (Sprint 4 T6; planning UX §4, §6, §7): the PROG selection, the landing read
    /// model and its alerts, redesignation, the site in the world view and on the map, the camera's ground sources, and the HUD's
    /// program and landing views with their presenters. Their place in the frame order is written out in <see cref="SandboxLifetimeScope"/>.
    /// </summary>
    static class FlightComputerInstaller
    {
        public static void Register(IContainerBuilder builder, ProgramHudView programHud, LandingHudView landingHud)
        {
            // Read models and their rules (Spatium.Gameplay).
            builder.Register<ProgramSelection>(Lifetime.Scoped).As<IProgramSelection>();
            builder.Register<LandingSources>(Lifetime.Scoped);
            builder.Register<LandingHudModel>(Lifetime.Scoped).AsSelf().As<ILandingHudModel>();
            builder.Register<LandingAlerts>(Lifetime.Scoped);
            builder.Register<EngageAlerts>(Lifetime.Scoped);
            builder.Register<RedesignationPresenter>(Lifetime.Scoped).AsSelf().As<ISiteRedesignation>();
            builder.Register<WorldSiteMarker>(Lifetime.Scoped).AsSelf().As<IWorldSiteMark>();
            builder.Register<MapSiteMarker>(Lifetime.Scoped);
            builder.Register<GroundCameraSources>(Lifetime.Scoped);

            // Views and presenters (Spatium.UI).
            builder.RegisterComponent(programHud);
            builder.RegisterComponent(landingHud);
            builder.Register<TakeoverNotes>(Lifetime.Scoped).As<ITakeoverNotes>();
            builder.Register<ProgramHudSources>(Lifetime.Scoped);
            builder.Register<ProgramHudPresenter>(Lifetime.Scoped).AsSelf().As<IProgramList>();
            builder.Register<LandingHudPresenter>(Lifetime.Scoped);
            builder.Register<MapSiteCardPresenter>(Lifetime.Scoped);
        }
    }
}
