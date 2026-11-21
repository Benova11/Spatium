using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// Session start, after the spawn (rules §7): when the session begins at a body the terrain patches draw (it has a height
    /// field), makes the terrain patch views and the rock renderers flight will need, so the descent does not instantiate them
    /// a few hundred at a time on its first frames near the ground. A session that starts elsewhere warms nothing (its pools grow
    /// on demand when it gets there).
    /// </summary>
    public sealed class WarmTerrainViewsCommand : IAsyncCommand
    {
        readonly IUniverseReader _universe;
        readonly IHeightFieldSource _fields;
        readonly ITerrainPatchViews _patches;
        readonly IRockViews _rocks;
        readonly TerrainSettings _settings;

        public WarmTerrainViewsCommand(IUniverseReader universe, IHeightFieldSource fields, ITerrainPatchViews patches, IRockViews rocks,
            TerrainSettings settings)
        {
            _universe = universe;
            _fields = fields;
            _patches = patches;
            _rocks = rocks;
            _settings = settings;
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            if (_universe.TryGetActiveVehicle(out IVehicleReader vehicle) && _fields.TryGet(vehicle.ReferenceBody, out BodyHeightField _))
            {
                _patches.Warm(_settings.WarmPatchViews);
                _rocks.Warm(_settings.MaxRocks);
            }

            return UniTask.CompletedTask;
        }
    }
}
