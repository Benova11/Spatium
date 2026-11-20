using Spatium.Services.Diagnostics;
using Spatium.Services.Rendering;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// The terrain presenter's supporting cast as one dependency (rules §1: related deps behind a facade): the view pool, the
    /// tunables, the relief bounds and maps, and how far the Sun's shadows reach (which patches cast).
    /// </summary>
    public sealed class TerrainContext
    {
        public TerrainContext(ITerrainPatchViews views, TerrainSettings settings, ITerrainRelief relief, IShadowRangeReader shadows,
            ITerrainReliefMaps reliefMaps, ILogService log)
        {
            Log = log;
            ReliefMaps = reliefMaps;
            Shadows = shadows;
            Views = views;
            Settings = settings;
            Relief = relief;
        }

        public ITerrainPatchViews Views { get; }

        public TerrainSettings Settings { get; }

        public ITerrainRelief Relief { get; }

        public IShadowRangeReader Shadows { get; }

        public ITerrainReliefMaps ReliefMaps { get; }

        /// <summary>Where a patch that cannot be built is reported.</summary>
        public ILogService Log { get; }
    }
}
