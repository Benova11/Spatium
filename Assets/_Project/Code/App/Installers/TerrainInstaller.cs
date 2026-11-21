using Spatium.Gameplay.Sky;
using Spatium.Gameplay.Terrain;
using VContainer;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The near-surface terrain (Sprint 4 T7, ADR-0021's local terrain patches) and the sky's body rule that hands the ground over
    /// to it: the activation rule, the quadtree, the patch builder on background threads, the view pool and the presenter. The
    /// presenter's place in the frame order (after the camera) is written out in <see cref="SandboxLifetimeScope"/>.
    /// </summary>
    static class TerrainInstaller
    {
        public static void Register(IContainerBuilder builder, TerrainSettings settings)
        {
            builder.RegisterInstance(settings);
            builder.Register<BodyTerrainRelief>(Lifetime.Scoped).As<ITerrainRelief>();
            builder.Register<TerrainActivation>(Lifetime.Scoped).As<ITerrainActivation>();
            builder.Register<SkyBodySelection>(Lifetime.Scoped).As<ISkyBodySelection>();
            builder.Register<TerrainPatchSelection>(Lifetime.Scoped).As<ITerrainPatchSelection>();
            builder.Register<HeightFieldPatchBuilder>(Lifetime.Scoped).As<ITerrainPatchBuilder>();
            builder.Register<TerrainBuildQueue>(Lifetime.Scoped).As<ITerrainBuildQueue>();
            builder.Register<TerrainReliefMaps>(Lifetime.Scoped).As<ITerrainReliefMaps>();
            builder.Register<TerrainPatchViewPool>(Lifetime.Scoped).As<ITerrainPatchViews>();
            builder.Register<TerrainContext>(Lifetime.Scoped);
            builder.Register<TerrainPresenter>(Lifetime.Scoped);
            builder.Register<RockField>(Lifetime.Scoped).As<IRockField>();
            builder.Register<RockViewPool>(Lifetime.Scoped).As<IRockViews>();
            builder.Register<RockScene>(Lifetime.Scoped);
            builder.Register<RockPresenter>(Lifetime.Scoped);
        }
    }
}
