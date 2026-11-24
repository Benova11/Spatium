#if SPATIUM_SMOKE
using System;
using Spatium.Diagnostics.Smoke;
using VContainer;
using VContainer.Unity;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The player smoke flight (S6 T7; rules §12: diagnostics in their own assembly, out of shipping builds). Compiled only in the smoke build
    /// variant (<c>tools/player/build-player.sh --smoke</c> sets <c>SPATIUM_SMOKE</c>, the define <c>Spatium.Diagnostics</c> is constrained
    /// to), so a shipping build has neither this installer nor the assembly. The command line is read once, here (rules §10).
    /// </summary>
    static class SmokeInstaller
    {
        public static void RegisterRoot(IContainerBuilder builder)
        {
            builder.Register<ISmokeOptions>(_ => SmokeOptionsParser.Parse(Environment.GetCommandLineArgs()), Lifetime.Singleton);
            builder.Register<SmokeScenes>(Lifetime.Singleton).As<ISmokeScenes, ISmokeSceneSink>();
            builder.Register<SmokeOutput>(Lifetime.Singleton).As<ISmokeOutput>();
            builder.Register<SmokeWatchdog>(Lifetime.Singleton).As<ISmokeWatchdog>();
            builder.RegisterEntryPoint<SmokeFlight>();
        }

        public static void RegisterEntry(IContainerBuilder builder) => builder.RegisterEntryPoint<EntrySmokeHandle>();

        public static void RegisterSandbox(IContainerBuilder builder)
        {
            builder.Register<SmokeFlightControls>(Lifetime.Scoped);
            builder.Register<SmokeFlightReadouts>(Lifetime.Scoped);
            builder.Register<SmokeFlightSaves>(Lifetime.Scoped);
            builder.RegisterEntryPoint<SandboxSmokeHandle>();
        }
    }
}
#endif
