using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Cockpit;
using Spatium.UI.Cockpit;
using VContainer;
using VContainer.Unity;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The cockpit view (Sprint 5 T6; return UX §11): the interiors and the seat, the flight camera's view table (CHASE → COCKPIT →
    /// DOWN), the interior on screen, its instruments and panel lighting, the displays' registered pages and the HUD overlay. Their
    /// places in the frame order and the start order are written out in <see cref="SandboxLifetimeScope"/>.
    /// </summary>
    static class CockpitInstaller
    {
        public static void Register(IContainerBuilder builder, CockpitSettings settings, CockpitPanelView panel)
        {
            builder.RegisterInstance(settings);

            // Gameplay: interiors (a startup step), the seat on the active vehicle, the interior on screen, its instruments.
            builder.Register<CockpitInteriorLibrary>(Lifetime.Scoped).AsSelf().As<ICockpitInteriorLibrary>();
            builder.Register<CockpitInteriorFactory>(Lifetime.Scoped).As<ICockpitInteriorFactory>();
            builder.Register<WarmCockpitInteriorsCommand>(Lifetime.Scoped);
            builder.Register<CockpitSeat>(Lifetime.Scoped).AsSelf().As<ICockpitSeat>();
            builder.Register<CockpitInteriorPresenter>(Lifetime.Scoped).AsSelf().As<ICockpitInterior>();
            builder.Register<PanelLighting>(Lifetime.Scoped).As<IPanelLighting, IPanelLightingCommands>();
            // The cockpit's exposure band: first in the camera's chain (ReturnLookInstaller writes the chain out).
            builder.Register<CockpitExposureBand>(Lifetime.Scoped);
            // The Sun's nearest shadow cascades hold the cabin while it is on screen (Sprint 5 T10).
            builder.Register<CockpitShadowFocus>(Lifetime.Scoped).As<Spatium.Gameplay.Sky.IShadowFocus>();
            builder.Register<CockpitInstrumentSources>(Lifetime.Scoped);
            builder.Register<CockpitInstrumentsPresenter>(Lifetime.Scoped);
            // The player's viewing options (reduce motion, the overlay): defaults until a settings screen carries the player's choice.
            builder.Register<DefaultViewPreferences>(Lifetime.Scoped).As<IViewPreferences>();
            // The cabin's light: the daylight bounce through the windows, the entry plasma through them (Sprint 5 T7).
            builder.Register<CockpitDaylightPresenter>(Lifetime.Scoped);
            builder.Register<CockpitPlasmaLightPresenter>(Lifetime.Scoped);

            // UI: the display panels and their pages, one table (the entry pages register here when they land), the HUD overlay.
            builder.RegisterComponent(panel);
            builder.Register<CockpitDisplaySources>(Lifetime.Scoped);
            builder.Register<OrbitDisplayPage>(Lifetime.Scoped);
            builder.Register<AttitudeDisplayPage>(Lifetime.Scoped);
            builder.Register<TelemetryDisplayPage>(Lifetime.Scoped);
            builder.Register<SystemsDisplayPage>(Lifetime.Scoped);
            // The entry pages (S5 T5): the HUD's corridor gauge, bank indicator and entry read-outs.
            builder.Register<EntryCorridorDisplayPage>(Lifetime.Scoped);
            builder.Register<EntryBankDisplayPage>(Lifetime.Scoped);
            builder.Register<EntryTelemetryDisplayPage>(Lifetime.Scoped);
            builder.Register(
                resolver => new CockpitDisplayPageTable(
                    resolver.Resolve<Spatium.Gameplay.Hud.ISystemsReadModel>(),
                    resolver.Resolve<OrbitDisplayPage>(),
                    resolver.Resolve<AttitudeDisplayPage>(),
                    resolver.Resolve<TelemetryDisplayPage>(),
                    resolver.Resolve<EntryCorridorDisplayPage>(),
                    resolver.Resolve<EntryBankDisplayPage>(),
                    resolver.Resolve<EntryTelemetryDisplayPage>(),
                    resolver.Resolve<SystemsDisplayPage>()),
                Lifetime.Scoped);
            builder.Register<CockpitDisplaysPresenter>(Lifetime.Scoped);
            builder.Register<CockpitOverlayPresenter>(Lifetime.Scoped);
        }

        /// <summary>The flight camera: its views as registered strategies, the <c>V</c> cycle's order written out once.</summary>
        public static void RegisterCamera(IContainerBuilder builder)
        {
            builder.Register<ChaseOrbit>(Lifetime.Scoped);
            builder.Register<GroundFrame>(Lifetime.Scoped);
            builder.Register<ChaseCameraMode>(Lifetime.Scoped);
            builder.Register<CockpitCameraMode>(Lifetime.Scoped).AsSelf().As<ICockpitLookCommands>();
            builder.Register<DownCameraMode>(Lifetime.Scoped);
            builder.Register<SplashCameraMode>(Lifetime.Scoped);
            builder.Register<SplashCameraCue>(Lifetime.Scoped);
            // Return UX §11.1: CHASE → (FREE → ORBIT, when they exist) → COCKPIT → DOWN; absent views are skipped.
            builder.Register(
                resolver => new CameraModeTable(
                    resolver.Resolve<ChaseCameraMode>(),
                    resolver.Resolve<CockpitCameraMode>(),
                    resolver.Resolve<DownCameraMode>(),
                    // Gate B9: offered only while the splashdown moment runs (the cue cuts to it).
                    resolver.Resolve<SplashCameraMode>()),
                Lifetime.Scoped);
            builder.Register<OrbitCameraPresenter>(Lifetime.Scoped).AsSelf()
                .As(typeof(ICameraCommands), typeof(ICameraPose), typeof(ICameraModeReader), typeof(ICameraModeCommands), typeof(ICameraProjection));
        }
    }
}
