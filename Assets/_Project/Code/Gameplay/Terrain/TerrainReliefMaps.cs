using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Spatium.Core.Terrain;
using Spatium.Services.Diagnostics;

namespace Spatium.Gameplay.Terrain
{
    /// <inheritdoc cref="ITerrainReliefMaps"/>
    /// <remarks>
    /// One background task per field (about a second for LOLA LDEM_16 with its bands); the field is immutable, so the task reads it
    /// safely. Only the field drawn now is kept: when another is asked for (the drawn body changed) the others are let go, their
    /// tasks cancelled if still running, so a body left behind does not stay in memory for the whole scope. Disposal cancels
    /// whatever is still building.
    /// </remarks>
    public sealed class TerrainReliefMaps : ITerrainReliefMaps, IDisposable
    {
        sealed class Entry
        {
            public Task<TerrainReliefMap> Task;
            public CancellationTokenSource Stop;
            public bool Reported;
        }

        readonly Dictionary<BodyHeightField, Entry> _maps = new Dictionary<BodyHeightField, Entry>();
        readonly List<BodyHeightField> _stale = new List<BodyHeightField>();
        readonly ILogService _log;
        readonly TerrainSettings _settings;

        public TerrainReliefMaps(ILogService log, TerrainSettings settings)
        {
            _log = log;
            _settings = settings;
        }

        public bool TryGet(BodyHeightField field, out TerrainReliefMap map)
        {
            if (!_maps.TryGetValue(field, out Entry entry))
            {
                ReleaseOthers(field);
                double margin = _settings.ReliefMapMargin;
                var stop = new CancellationTokenSource();
                CancellationToken token = stop.Token;
                entry = new Entry { Stop = stop, Task = Task.Run(() => new TerrainReliefMap(field, margin, token), token) };
                _maps.Add(field, entry);
            }

            if (entry.Task.IsFaulted && !entry.Reported)
            {
                // The culling stays on the body's global bounds (correct, only looser); kept so it is not retried.
                entry.Reported = true;
                _log.Exception(nameof(TerrainReliefMaps), entry.Task.Exception);
            }

            map = entry.Task.Status == TaskStatus.RanToCompletion ? entry.Task.Result : null;
            return map != null;
        }

        public void Dispose()
        {
            foreach (Entry entry in _maps.Values)
            {
                Release(entry);
            }

            _maps.Clear();
        }

        /// <summary>A new field is wanted (the drawn body changed): the maps of the others are let go.</summary>
        void ReleaseOthers(BodyHeightField wanted)
        {
            _stale.Clear();
            foreach (KeyValuePair<BodyHeightField, Entry> pair in _maps)
            {
                if (pair.Key != wanted)
                {
                    _stale.Add(pair.Key);
                }
            }

            foreach (BodyHeightField field in _stale)
            {
                Release(_maps[field]);
                _maps.Remove(field);
            }
        }

        static void Release(Entry entry)
        {
            entry.Stop.Cancel();
            // A running build sees the cancellation within a row; its source is disposed once the task has ended.
            entry.Task.ContinueWith((task, state) =>
            {
                _ = task.Exception; // observed: a map let go before its fault was reported is not news
                ((CancellationTokenSource)state).Dispose();
            }, entry.Stop, TaskScheduler.Default);
        }
    }
}
