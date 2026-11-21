using Spatium.Gameplay.Bodies;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>The rock presenter's supporting cast as one dependency (rules §1): the renderer pool, the tunables and the bodies' rock looks.</summary>
    public sealed class RockScene
    {
        public RockScene(IRockViews views, TerrainSettings settings, IBodyPresentationCatalog bodies)
        {
            Views = views;
            Settings = settings;
            Bodies = bodies;
        }

        /// <summary>The rock renderers.</summary>
        public IRockViews Views { get; }

        /// <summary>The rock tunables (the terrain's settings).</summary>
        public TerrainSettings Settings { get; }

        /// <summary>Each body's rock meshes and material (its sky profile).</summary>
        public IBodyPresentationCatalog Bodies { get; }
    }
}
