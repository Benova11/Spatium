using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Bodies;
using Spatium.Core.Terrain;
using Spatium.Services.Assets;
using Spatium.Services.Diagnostics;
using UnityEngine;

namespace Spatium.Gameplay.Bodies
{
    /// <summary>
    /// The reference <see cref="ITerrainLoader"/> (rules §3, §8): a body's grids (<see cref="CelestialBodyAsset.HeightGridAddresses"/>,
    /// TextAssets of SHG1 bytes) load through <see cref="IAssetService"/> — each address released in a <c>finally</c>, so a throw or
    /// a cancellation never leaks its handle — and decode on the thread pool (the main thread only copies the bytes; ≈ 1.3 s
    /// for LDEM_16); back on the main thread the blended field (<see cref="BodyHeightField"/>: the first grid global, the rest
    /// regional tiles over it) is registered with Core. A missing or bad address is logged through <see cref="ILogService"/> and
    /// the body keeps its analytic sphere; the session carries on. A body's land/sea mask (<see cref="CelestialBodyAsset.LandSeaMaskAddress"/>,
    /// SLM1 bytes) loads the same way: decoded on the thread pool, registered with Core on the main thread (M5 brief §G); a missing
    /// mask leaves the body all land. One load per body per session; loads still running when the session's scope ends are cancelled.
    /// </summary>
    public sealed class TerrainLoader : ITerrainLoader, IDisposable
    {
        const string Source = "Terrain";

        readonly IAssetService _assets;
        readonly IBodyPresentationCatalog _bodies;
        readonly IHeightGridDecoder _decoder;
        readonly IHeightFieldRegistry _registry;
        readonly ILandSeaMaskDecoder _maskDecoder;
        readonly ILandSeaMaskRegistry _masks;
        readonly ILogService _log;
        readonly Dictionary<BodyId, UniTask> _loads = new Dictionary<BodyId, UniTask>();
        readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        bool _disposed;

        public TerrainLoader(IAssetService assets, IBodyPresentationCatalog bodies, IHeightGridDecoder decoder, IHeightFieldRegistry registry,
            ILandSeaMaskDecoder maskDecoder, ILandSeaMaskRegistry masks, ILogService log)
        {
            _maskDecoder = maskDecoder;
            _masks = masks;
            _assets = assets;
            _bodies = bodies;
            _decoder = decoder;
            _registry = registry;
            _log = log;
        }

        public void Request(BodyId body)
        {
            if (!body.IsNone && !_disposed && !_loads.ContainsKey(body))
            {
                Start(body).Forget();
            }
        }

        public UniTask LoadAsync(BodyId body, CancellationToken cancellationToken)
        {
            if (body.IsNone || _disposed)
            {
                return UniTask.CompletedTask;
            }

            UniTask load = _loads.TryGetValue(body, out UniTask started) ? started : Start(body);
            return load.AttachExternalCancellation(cancellationToken);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _lifetime.Cancel();
            _lifetime.Dispose();
        }

        UniTask Start(BodyId body)
        {
            CelestialBodyAsset asset = _bodies.Get(body);
            UniTask load = asset == null || (asset.HeightGridAddresses.Count == 0 && asset.LandSeaMaskAddress.Length == 0)
                ? UniTask.CompletedTask
                : Load(body, asset, _lifetime.Token).Preserve();
            _loads[body] = load;
            return load;
        }

        async UniTask Load(BodyId id, CelestialBodyAsset body, CancellationToken cancellationToken)
        {
            await LoadMask(id, body, cancellationToken);
            IReadOnlyList<string> addresses = body.HeightGridAddresses;
            if (addresses.Count == 0)
            {
                return;
            }

            try
            {
                var grids = new HeightGrid[addresses.Count];
                for (int i = 0; i < addresses.Count; i++)
                {
                    byte[] bytes;
                    try
                    {
                        TextAsset data = await _assets.LoadAsync<TextAsset>(addresses[i], cancellationToken);
                        bytes = data != null ? data.bytes : throw new InvalidOperationException($"'{addresses[i]}' loaded as nothing");
                    }
                    finally
                    {
                        _assets.Release(addresses[i]);
                    }

                    double radius = body.Radius;
                    grids[i] = await UniTask.RunOnThreadPool(() => _decoder.Decode(bytes, radius), cancellationToken: cancellationToken);
                }

                var details = new HeightGrid[grids.Length - 1];
                Array.Copy(grids, 1, details, 0, details.Length);
                _registry.Register(id, new BodyHeightField(grids[0], details, body.HeightGridBlendCells));
            }
            catch (OperationCanceledException)
            {
                // The session ended first: nothing to register, nothing to report.
            }
            catch (Exception exception)
            {
                _log.Error(Source, $"{body.DisplayName} keeps its analytic sphere: its height data did not load ({exception.Message}).");
            }
        }

        async UniTask LoadMask(BodyId id, CelestialBodyAsset body, CancellationToken cancellationToken)
        {
            string address = body.LandSeaMaskAddress;
            if (address.Length == 0)
            {
                return;
            }

            try
            {
                byte[] bytes;
                try
                {
                    TextAsset data = await _assets.LoadAsync<TextAsset>(address, cancellationToken);
                    bytes = data != null ? data.bytes : throw new InvalidOperationException("'" + address + "' loaded as nothing");
                }
                finally
                {
                    _assets.Release(address);
                }

                LandSeaMask mask = await UniTask.RunOnThreadPool(() => _maskDecoder.Decode(bytes), cancellationToken: cancellationToken);
                _masks.Register(id, mask);
            }
            catch (OperationCanceledException)
            {
                // The session ended first.
            }
            catch (Exception exception)
            {
                _log.Error(Source, body.DisplayName + " is all land: its land/sea mask did not load (" + exception.Message + ").");
            }
        }
    }
}
