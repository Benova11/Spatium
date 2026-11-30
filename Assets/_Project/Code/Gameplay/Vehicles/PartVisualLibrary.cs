using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Vehicles.Data;
using Spatium.Services.Assets;
using Spatium.Services.Commands;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// Loads every part's prefab through <see cref="IAssetService"/> at session start and serves them by id. Releases
    /// every address it loaded when the session's scope disposes it.
    /// </summary>
    public sealed class PartVisualLibrary : IPartVisualLibrary, IAsyncCommand, IDisposable
    {
        readonly IAssetService _assets;
        readonly PartLibraryAsset _library;
        readonly Dictionary<string, GameObject> _prefabs = new Dictionary<string, GameObject>();
        readonly Dictionary<string, float> _centres = new Dictionary<string, float>();
        readonly List<string> _loaded = new List<string>();

        public PartVisualLibrary(IAssetService assets, PartLibraryAsset library)
        {
            _assets = assets;
            _library = library;
        }

        public bool TryGet(string partId, out GameObject prefab) => _prefabs.TryGetValue(partId, out prefab);

        public float CentreAbovePivot(string partId) => _centres.TryGetValue(partId, out float centre) ? centre : 0f;

        public float AxialScale(string partId) => 1f;

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            for (int i = 0; i < _library.Parts.Count; i++)
            {
                PartAsset part = _library.Parts[i];
                if (!string.IsNullOrEmpty(part.VisualAddress))
                {
                    _centres[part.Id] = (float)part.VisualCentreAbovePivot;
                    // Recorded before the await: a load cancelled half-way is released too (the service evicts it either way).
                    if (!_loaded.Contains(part.VisualAddress))
                    {
                        _loaded.Add(part.VisualAddress);
                    }

                    _prefabs[part.Id] = await _assets.LoadAsync<GameObject>(part.VisualAddress, cancellationToken);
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
