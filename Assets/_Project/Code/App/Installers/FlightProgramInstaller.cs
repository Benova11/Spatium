using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Propulsion;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Gameplay.Flight;
using VContainer;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The flight programs in Core (S5 T8 split of <see cref="SandboxLifetimeScope"/>, review E8): the Earth ascent, node execution and DESCENT
    /// (engage checks, site frame, PDI prediction, one strategy per phase in its table; S4 T11), the program services they share, the site
    /// read-outs, and the one table of programs with the flight computer that runs it (one program flies a vehicle at a time). The way
    /// home's programs come from <see cref="ReturnInstaller"/>; this table lists them.
    /// </summary>
    static class FlightProgramInstaller
    {
        public static void Register(IContainerBuilder builder, FlightControlSettings flight)
        {
            builder.Register<PoweredExplicitGuidance>(Lifetime.Scoped).As<IPoweredGuidance>();
            builder.Register<AscentInsertion>(Lifetime.Scoped).As<IAscentInsertion>();
            builder.Register<GravityTurnGuidance>(Lifetime.Scoped).As<IAscentGuidance>();
            builder.Register<AscentProgram>(Lifetime.Scoped);

            builder.RegisterInstance(flight.NodeExecution);
            builder.RegisterInstance(flight.Descent);
            builder.Register<CutOffForecaster>(Lifetime.Scoped).As<ICutOffForecast>();
            builder.Register<AttitudeAuthority>(Lifetime.Scoped).As<IAttitudeAuthority>();
            builder.Register<ProgramVehicleServices>(Lifetime.Scoped);
            builder.Register<DescentEnvironment>(Lifetime.Scoped);
            builder.Register<BrakingGuidance>(Lifetime.Scoped).As<IBrakingGuidance>();
            builder.Register<NodeExecutionProgram>(Lifetime.Scoped);
            builder.Register<NodeBurnRecorder>(Lifetime.Scoped).As<INodeBurnRecorder, ICheckpointRestoreListener>();

            builder.Register<DescentThrust>(Lifetime.Scoped).As<IDescentThrust>();
            builder.Register<DescentSiteGeometry>(Lifetime.Scoped).As<IDescentSiteGeometry>();
            builder.Register<PdiPredictor>(Lifetime.Scoped).As<IPdiPredictor>();
            builder.Register<DescentAvailability>(Lifetime.Scoped).As<IDescentAvailability>();
            builder.Register<DescentEngagement>(Lifetime.Scoped).As<IDescentEngagement>();
            builder.Register<DescentArmedPhase>(Lifetime.Scoped);
            builder.Register<DescentBrakingPhase>(Lifetime.Scoped);
            builder.Register<DescentApproachPhase>(Lifetime.Scoped);
            builder.Register<DescentTerminalPhase>(Lifetime.Scoped);
            builder.Register<DescentContactPhase>(Lifetime.Scoped);
            builder.Register<DescentLandedPhase>(Lifetime.Scoped);
            builder.Register<IDescentPhaseTable>(
                resolver => new DescentPhaseTable(new IDescentPhase[]
                {
                    resolver.Resolve<DescentArmedPhase>(), resolver.Resolve<DescentBrakingPhase>(), resolver.Resolve<DescentApproachPhase>(),
                    resolver.Resolve<DescentTerminalPhase>(), resolver.Resolve<DescentContactPhase>(), resolver.Resolve<DescentLandedPhase>(),
                }),
                Lifetime.Scoped);
            builder.Register<LandingAzimuth>(Lifetime.Scoped).As<ILandingAzimuth>();
            builder.Register<DescentProgram>(Lifetime.Scoped);
            builder.Register<DescentCommands>(Lifetime.Scoped).As<IDescentCommands>();
            builder.Register<ILandingSiteReadouts>(resolver => new LandingSiteReadouts(resolver.Resolve<IBodyCatalog>(), resolver.Resolve<IEphemeris>(),
                resolver.Resolve<IBodyFrames>(), resolver.Resolve<ITerrainModel>(), resolver.Resolve<IUniverseReader>(), resolver.Resolve<IFlightPlanReader>(),
                flight.SiteFootprintRadius), Lifetime.Scoped);
        }

        /// <summary>The one table of flight programs (Sprint 4 T4; S5 T4 adds ASCENT from a surface and ENTRY) and the computer that runs it.</summary>
        public static void RegisterProgramTable(IContainerBuilder builder)
        {
            builder.Register<IFlightProgramTable>(
                resolver => new FlightProgramTable(new IFlightProgram[]
                {
                    resolver.Resolve<AscentProgram>(), resolver.Resolve<NodeExecutionProgram>(), resolver.Resolve<DescentProgram>(),
                    resolver.Resolve<SurfaceAscentProgram>(), resolver.Resolve<EntryProgram>(),
                }),
                Lifetime.Scoped);
            builder.Register<FlightComputer>(Lifetime.Scoped).As<IFlightComputer>();
            builder.RegisterInstance<IProgramTakeoverRules>(ProgramTakeoverRules.Default);
        }
    }
}
