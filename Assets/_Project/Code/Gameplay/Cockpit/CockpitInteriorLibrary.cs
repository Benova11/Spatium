using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Services.Assets;
using Spatium.Services.Commands;
using Spatium.Services.Diagnostics;
using UnityEngine;

namespace Spatium.Gameplay.Cockpit
{
    /// <summary>The loaded cockpit interior prefabs, by the id of the part they belong in.</summary>
    public interface ICockpitInteriorLibrary
    {
        bool TryGet(string partId, out CockpitInteriorView prefab);
    }

    /// <summary>
    /// Loads every interior the cockpit settings list through <see cref="IAssetService"/> at session start (a startup step, rules §3);
    /// releases them with the session's scope. An entry whose prefab lacks its view is skipped with a warning, not fatal.
    /// </summary>
    public sealed class CockpitInteriorLibrary : ICockpitInteriorLibrary, IAsyncCommand, IDisposable
    {
        readonly IAssetService _assets;
        readonly CockpitSettings _settings;
        readonly ILogService _log;
        readonly Dictionary<string, CockpitInteriorView> _prefabs = new Dictionary<string, CockpitInteriorView>();
        readonly List<string> _loaded = new List<string>();

        public CockpitInteriorLibrary(IAssetService assets, CockpitSettings settings, ILogService log)
        {
            _log = log;
            _assets = assets;
            _settings = settings;
        }

        public bool TryGet(string partId, out CockpitInteriorView prefab) => _prefabs.TryGetValue(partId, out prefab);

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            IReadOnlyList<CockpitInteriorEntry> entries = _settings.Interiors;
            for (int i = 0; i < entries.Count; i++)
            {
                CockpitInteriorEntry entry = entries[i];
                if (string.IsNullOrEmpty(entry.partId) || string.IsNullOrEmpty(entry.address))
                {
                    continue;
                }

                if (!_loaded.Contains(entry.address))
                {
                    _loaded.Add(entry.address);
                }

                GameObject prefab = await _assets.LoadAsync<GameObject>(entry.address, cancellationToken);
                if (prefab != null && prefab.TryGetComponent(out CockpitInteriorView view))
                {
                    _prefabs[entry.partId] = view;
                }
                else
                {
                    _log.Warning(nameof(CockpitInteriorLibrary), $"'{entry.address}' has no {nameof(CockpitInteriorView)}: no cockpit for '{entry.partId}'.");
                }
            }
        }

        public void Dispose()
        {
            for (int i = 0; i < _loaded.Count; i++)
            {
                _assets.Release(_loaded[i]);
            }

            _loaded.Clear();
            _prefabs.Clear();
        }
    }
}
