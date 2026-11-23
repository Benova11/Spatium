using System;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Structure;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Session;
using VContainer;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The ground, contact, rails and warp in Core (S5 T8 split of <see cref="SandboxLifetimeScope"/>, review E8): each body's terrain (its DEM
    /// once loaded, else the sphere with the launch pad) and sea mask, the surface queries, contact and touchdowns, the rails handoff and
    /// policy, the warp schedules and limits, the structure — with their step phases. Tunables from the simulation settings asset; the
    /// phase order is the scope's.
    /// </summary>
    static class ContactInstaller
    {
        public static void Register(IContainerBuilder builder, SimulationSettingsAsset simulation)
        {
            RegisterGround(builder, simulation);

            builder.RegisterInstance(simulation.ToRailsSettings());
            builder.RegisterInstance(simulation.ToContactSettings());
            builder.Register<SurfaceHold>(Lifetime.Scoped).As<IVehicleHold>();
            builder.Register<LandingGear>(Lifetime.Scoped).As<ILandingGearReader, ILandingGearCommands>();
            builder.Register<ContactGeometry>(Lifetime.Scoped).As<IContactGeometry>();
            builder.Register<StaticStability>(Lifetime.Scoped).As<IStaticStability>();
            builder.Register<SurfaceReadouts>(Lifetime.Scoped).As<ISurfaceReadouts>();
            builder.Register<SurfaceStay>(Lifetime.Scoped).As<ISurfaceStay>();
            builder.Register<TouchdownReader>(Lifetime.Scoped).As<ITouchdownReader>();
            builder.Register<RailsFloor>(Lifetime.Scoped).As<IRailsFloor>();
            builder.Register<RailsHandoff>(Lifetime.Scoped).As<IRailsHandoff>();
            builder.Register<ReferenceFrameHandoff>(Lifetime.Scoped).As<IReferenceFrameHandoff>();

            // Warp to the next event: one schedule per source, consulted together (the plan's nodes, DESCENT's phases).
            builder.Register<PlanWarpSchedule>(Lifetime.Scoped);
            builder.Register<DescentWarpSchedule>(Lifetime.Scoped);
            builder.Register<IWarpEventSchedule>(resolver => new WarpEventSchedules(new IWarpEventSchedule[]
            {
                resolver.Resolve<PlanWarpSchedule>(), resolver.Resolve<DescentWarpSchedule>(),
            }), Lifetime.Scoped);
            // A jump's stops and its vehicle systems (M6 Finding 1): the schedules above and the systems' forecast.
            builder.Register<Spatium.Core.VehicleSystems.RailsEvents>(Lifetime.Scoped).As<IRailsEvents>();
            builder.Register<RailsPolicy>(Lifetime.Scoped).As<IRailsPolicy>();
            // Warp ceilings, lowest wins: DESCENT near the ground (×1), an appendage moving (physics warp; UX living-vehicle §7).
            builder.Register<DescentWarpCeiling>(Lifetime.Scoped);
            builder.Register<AppendageWarpCeiling>(Lifetime.Scoped);
            builder.Register<IWarpCeiling>(resolver => new WarpCeilings(new IWarpCeiling[]
            {
                resolver.Resolve<DescentWarpCeiling>(), resolver.Resolve<AppendageWarpCeiling>(),
            }), Lifetime.Scoped);
            builder.Register<WarpLimits>(Lifetime.Scoped).As<IWarpLimits>();
            builder.Register<RigidStructuralModel>(Lifetime.Scoped).As<IStructuralModel>();
            builder.Register<StructureReader>(Lifetime.Scoped).As<IStructureReader>();

            builder.Register(
                resolver => new HeightFieldCommitPhase(resolver.Resolve<IHeightFieldRegistry>(), resolver.Resolve<ITerrainModel>(), resolver.Resolve<IBodyFrames>(),
                    resolver.Resolve<IBodyCatalog>(), simulation.TerrainCommitClearance),
                Lifetime.Scoped);
            builder.Register<RailsHandoffPhase>(Lifetime.Scoped);
            builder.Register<ContactPhase>(Lifetime.Scoped);
            builder.Register<StructurePhase>(Lifetime.Scoped);
            builder.Register<CoastPhase>(Lifetime.Scoped);
            builder.Register<ReferenceFramePhase>(Lifetime.Scoped);
        }

        /// <summary>
        /// The ground: each body's DEM where it has one and it has loaded (TerrainLoader: the launch body at start, the rest when first
        /// reached), else the analytic sphere with the launch pad (the Earth); the sea where a body has a land/sea mask (M5 brief §G).
        /// </summary>
        static void RegisterGround(IContainerBuilder builder, SimulationSettingsAsset simulation)
        {
            builder.Register<HeightFieldRegistry>(Lifetime.Scoped).As<IHeightFieldSource, IHeightFieldRegistry>();
            builder.Register<HeightGridDecoder>(Lifetime.Scoped).As<IHeightGridDecoder>();
            builder.Register<LandSeaMaskRegistry>(Lifetime.Scoped).As<ILandSeaMaskSource, ILandSeaMaskRegistry>();
            builder.Register<LandSeaMaskDecoder>(Lifetime.Scoped).As<ILandSeaMaskDecoder>();
            builder.Register<TerrainLoader>(Lifetime.Scoped).As<ITerrainLoader>();
            builder.Register<ITerrainModel>(
                resolver => new LandSeaTerrain(
                    new HeightFieldTerrain(resolver.Resolve<IBodyCatalog>(), resolver.Resolve<IHeightFieldSource>(),
                        new SphericalTerrain(resolver.Resolve<IBodyCatalog>(), Array.Empty<BodySurfaceHeight>(),
                            new[] { resolver.Resolve<ILaunchSite>() }, simulation.PadRadius)),
                    resolver.Resolve<ILandSeaMaskSource>()),
                Lifetime.Scoped);
            builder.Register<SurfaceQuery>(Lifetime.Scoped).As<ISurfaceQuery>();
            builder.Register<VehicleExtents>(Lifetime.Scoped).As<IVehicleExtents>();
            builder.Register<VehicleSupport>(Lifetime.Scoped).As<IVehicleSupport>();
            builder.Register<PadPlacement>(Lifetime.Scoped).As<IPadPlacement>();
        }
    }
}
