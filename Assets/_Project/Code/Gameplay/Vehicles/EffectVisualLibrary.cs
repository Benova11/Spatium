using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Vehicles.Data;
using Spatium.Services.Assets;
using Spatium.Services.Commands;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// Loads the shared vehicle effect prefabs through <see cref="IAssetService"/> at session start and serves them. Releases
    /// what it loaded when the session's scope disposes it.
    /// </summary>
    public sealed class EffectVisualLibrary : IEffectVisualLibrary, IAsyncCommand, IDisposable
    {
        readonly IAssetService _assets;
        readonly VehicleEffectsAsset _effects;
        string _loaded;
        string _loadedDust;
        string _loadedParachute;
        string _loadedSea;

        public EffectVisualLibrary(IAssetService assets, VehicleEffectsAsset effects)
        {
            _assets = assets;
            _effects = effects;
        }

        public ExhaustTrailView ExhaustTrail { get; private set; }

        public SurfaceDustView SurfaceDust { get; private set; }

        public ParachuteCanopyView Parachute { get; private set; }

        public SeaPatchView SeaPatch { get; private set; }

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            string address = _effects.ExhaustTrailAddress;
            // Recorded before the await: a load cancelled half-way is released too.
            _loaded = address;
            GameObject prefab = await _assets.LoadAsync<GameObject>(address, cancellationToken);
            if (!prefab.TryGetComponent(out ExhaustTrailView trail))
            {
                throw new InvalidOperationException($"'{address}' has no {nameof(ExhaustTrailView)} at its root. Re-run the art import.");
            }

            ExhaustTrail = trail;

            string dust = _effects.SurfaceDustAddress;
            _loadedDust = dust;
            GameObject dustPrefab = await _assets.LoadAsync<GameObject>(dust, cancellationToken);
            if (!dustPrefab.TryGetComponent(out SurfaceDustView dustView))
            {
                throw new InvalidOperationException($"'{dust}' has no {nameof(SurfaceDustView)} at its root. Re-run the art import.");
            }

            SurfaceDust = dustView;

            _loadedParachute = _effects.ParachuteAddress;
            Parachute = await Load<ParachuteCanopyView>(_loadedParachute, cancellationToken);
            _loadedSea = _effects.SeaPatchAddress;
            SeaPatch = await Load<SeaPatchView>(_loadedSea, cancellationToken);
        }

        async UniTask<T> Load<T>(string address, CancellationToken cancellationToken) where T : Component
        {
            GameObject prefab = await _assets.LoadAsync<GameObject>(address, cancellationToken);
            if (!prefab.TryGetComponent(out T view))
            {
                throw new InvalidOperationException($"'{address}' has no {typeof(T).Name} at its root. Re-run the art import.");
            }

            return view;
        }

        public void Dispose()
        {
            if (_loaded != null)
            {
                _assets.Release(_loaded);
                _loaded = null;
            }

            if (_loadedDust != null)
            {
                _assets.Release(_loadedDust);
                _loadedDust = null;
            }

            foreach (string loaded in new[] { _loadedParachute, _loadedSea })
            {
                if (loaded != null)
                {
                    _assets.Release(loaded);
                }
            }

            _loadedParachute = _loadedSea = null;
            Parachute = null;
            SeaPatch = null;
            ExhaustTrail = null;
            SurfaceDust = null;
        }
    }
}
