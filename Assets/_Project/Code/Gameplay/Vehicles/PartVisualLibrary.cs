using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Vehicles.Data;
using Spatium.Services.Assets;
using Spatium.Services.Commands;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>Loads every part's prefab through <see cref="IAssetService"/> at session start and serves them by id.</summary>
    public sealed class PartVisualLibrary : IPartVisualLibrary, IAsyncCommand
    {
        readonly IAssetService _assets;
        readonly PartLibraryAsset _library;
        readonly Dictionary<string, GameObject> _prefabs = new Dictionary<string, GameObject>();
        readonly Dictionary<string, float> _centres = new Dictionary<string, float>();

        public PartVisualLibrary(IAssetService assets, PartLibraryAsset library)
        {
            _assets = assets;
            _library = library;
        }

        public bool TryGet(string partId, out GameObject prefab) => _prefabs.TryGetValue(partId, out prefab);

        public float CentreAbovePivot(string partId) => _centres.TryGetValue(partId, out float centre) ? centre : 0f;

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            for (int i = 0; i < _library.Parts.Count; i++)
            {
                PartAsset part = _library.Parts[i];
                if (!string.IsNullOrEmpty(part.VisualAddress))
                {
                    _centres[part.Id] = (float)part.VisualCentreAbovePivot;
                    _prefabs[part.Id] = await _assets.LoadAsync<GameObject>(part.VisualAddress, cancellationToken);
                }
            }
        }
    }
}
