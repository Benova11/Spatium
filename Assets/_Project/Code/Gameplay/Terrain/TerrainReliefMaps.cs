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
        readonly Dictionary<BodyHeightField, Task<TerrainReliefMap>> _maps = new Dictionary<BodyHeightField, Task<TerrainReliefMap>>();
        readonly HashSet<BodyHeightField> _reported = new HashSet<BodyHeightField>();
        readonly ILogService _log;
        readonly TerrainSettings _settings;

        public TerrainReliefMaps(ILogService log, TerrainSettings settings)
        {
            _log = log;
            _settings = settings;
        }

        public bool TryGet(BodyHeightField field, out TerrainReliefMap map)
        {
            if (!_maps.TryGetValue(field, out Task<TerrainReliefMap> task))
            {
                double margin = _settings.ReliefMapMargin;
                task = Task.Run(() => new TerrainReliefMap(field, margin));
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
