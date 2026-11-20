using System.Collections.Generic;
using System.Threading.Tasks;
using Spatium.Core.Terrain;
using Spatium.Services.Diagnostics;

namespace Spatium.Gameplay.Terrain
{
    /// <inheritdoc cref="ITerrainReliefMaps"/>
    /// <remarks>One background task per field (about a second for LOLA LDEM_16 with its tile); the field is immutable, so the task reads it safely.</remarks>
    public sealed class TerrainReliefMaps : ITerrainReliefMaps
    {
        /// <summary>
        /// Room for what falls between the 0.25° samples (7.6 km on the Moon): a crater that small is at most about 1.5 km deep
        /// (depth/diameter ≈ 0.2), m.
        /// </summary>
        const double Margin = 1500.0;

        readonly Dictionary<BodyHeightField, Task<TerrainReliefMap>> _maps = new Dictionary<BodyHeightField, Task<TerrainReliefMap>>();
        readonly HashSet<BodyHeightField> _reported = new HashSet<BodyHeightField>();
        readonly ILogService _log;

        public TerrainReliefMaps(ILogService log)
        {
            _log = log;
        }

        public bool TryGet(BodyHeightField field, out TerrainReliefMap map)
        {
            if (!_maps.TryGetValue(field, out Task<TerrainReliefMap> task))
            {
                task = Task.Run(() => new TerrainReliefMap(field, Margin));
                _maps.Add(field, task);
            }

            if (task.IsFaulted && _reported.Add(field))
            {
                // The culling stays on the body's global bounds (correct, only looser); kept so it is not retried.
                _log.Exception(nameof(TerrainReliefMaps), task.Exception);
            }

            map = task.Status == TaskStatus.RanToCompletion ? task.Result : null;
            return map != null;
        }
    }
}
