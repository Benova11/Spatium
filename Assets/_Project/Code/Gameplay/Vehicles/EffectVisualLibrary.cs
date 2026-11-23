using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Entry;
using Spatium.Gameplay.Sea;
using Spatium.Gameplay.Vehicles.Data;
using Spatium.Services.Assets;
using Spatium.Services.Commands;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// Loads the shared vehicle effect prefabs through <see cref="IAssetService"/> at session start and serves them: the exhaust smoke,
    /// the surface dust, the entry plasma, the splash, the ocean surface, the parachute set and the exhaust column. Releases what it loaded when the session's scope disposes it.
    /// </summary>
    public sealed class EffectVisualLibrary : IEffectVisualLibrary, IAsyncCommand, IDisposable
    {
        readonly IAssetService _assets;
        readonly VehicleEffectsAsset _effects;
        readonly List<string> _loaded = new List<string>();

        public EffectVisualLibrary(IAssetService assets, VehicleEffectsAsset effects)
        {
            _assets = assets;
            _effects = effects;
        }

        public ExhaustTrailView ExhaustTrail { get; private set; }

        public SurfaceDustView SurfaceDust { get; private set; }

        public EntryEffectsView EntryEffects { get; private set; }

        public SplashView Splash { get; private set; }

        public OceanSurfaceView Ocean { get; private set; }

        public ParachuteCanopyView Parachute { get; private set; }

        public ExhaustColumnView ExhaustColumn { get; private set; }

        public Material PartPlaceholder { get; private set; }

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            ExhaustTrail = await Load<ExhaustTrailView>(_effects.ExhaustTrailAddress, cancellationToken);
            SurfaceDust = await Load<SurfaceDustView>(_effects.SurfaceDustAddress, cancellationToken);
            EntryEffects = await Load<EntryEffectsView>(_effects.EntryEffectsAddress, cancellationToken);
            Splash = await Load<SplashView>(_effects.SplashAddress, cancellationToken);
            Ocean = await Load<OceanSurfaceView>(_effects.OceanAddress, cancellationToken);
            Parachute = await Load<ParachuteCanopyView>(_effects.ParachuteAddress, cancellationToken);
            ExhaustColumn = await Load<ExhaustColumnView>(_effects.ExhaustColumnAddress, cancellationToken);
            _loaded.Add(_effects.PartPlaceholderAddress);
            PartPlaceholder = await _assets.LoadAsync<Material>(_effects.PartPlaceholderAddress, cancellationToken);
        }

        async UniTask<T> Load<T>(string address, CancellationToken cancellationToken) where T : Component
        {
            // Recorded before the await: a load cancelled half-way is released too.
            _loaded.Add(address);
            GameObject prefab = await _assets.LoadAsync<GameObject>(address, cancellationToken);
            if (!prefab.TryGetComponent(out T view))
            {
                throw new InvalidOperationException($"'{address}' has no {typeof(T).Name} at its root. Re-run the content setup.");
            }

            return view;
        }

        public void Dispose()
        {
            for (int i = 0; i < _loaded.Count; i++)
            {
                _assets.Release(_loaded[i]);
            }

            _loaded.Clear();
            ExhaustTrail = null;
            SurfaceDust = null;
            EntryEffects = null;
            Splash = null;
            Ocean = null;
            Parachute = null;
            ExhaustColumn = null;
            PartPlaceholder = null;
        }
    }
}
