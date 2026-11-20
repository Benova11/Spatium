using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Terrain;
using Spatium.Services.Assets;
using Spatium.Services.Commands;
using UnityEngine;

namespace Spatium.Gameplay.Bodies
{
    /// <summary>
    /// Session start, before anything stands on the ground (rules §3, §8): for every body with height data
    /// (<see cref="CelestialBodyAsset.HeightGridAddresses"/>) loads its grids through <see cref="IAssetService"/> (TextAssets of
    /// SHG1 bytes), decodes them on the thread pool (the main thread only copies the bytes) into Core's <see cref="HeightGrid"/>s against the body's radius, registers the blended field
    /// (<see cref="BodyHeightField"/>: the first grid global, the rest regional tiles over it) and releases the assets — the
    /// samples live on in Core. Bodies without height data keep the analytic ground (the Earth: flat with its pad).
    /// </summary>
    public sealed class LoadTerrainCommand : IAsyncCommand
    {
        readonly IAssetService _assets;
        readonly UniverseAsset _universe;
        readonly IHeightGridDecoder _decoder;
        readonly IHeightFieldRegistry _registry;

        public LoadTerrainCommand(IAssetService assets, UniverseAsset universe, IHeightGridDecoder decoder, IHeightFieldRegistry registry)
        {
            _assets = assets;
            _universe = universe;
            _decoder = decoder;
            _registry = registry;
        }

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            IReadOnlyList<CelestialBodyAsset> bodies = _universe.Bodies;
            for (int b = 0; b < bodies.Count; b++)
            {
                CelestialBodyAsset body = bodies[b];
                IReadOnlyList<string> addresses = body.HeightGridAddresses;
                if (addresses.Count == 0)
                {
                    continue;
                }

                var grids = new HeightGrid[addresses.Count];
                for (int i = 0; i < addresses.Count; i++)
                {
                    TextAsset data = await _assets.LoadAsync<TextAsset>(addresses[i], cancellationToken);
                    byte[] bytes = data.bytes;
                    _assets.Release(addresses[i]);
                    // Decoding and the band table (≈ 1.3 s for LDEM_16) run on the thread pool: a pure transform of the bytes.
                    double radius = body.Radius;
                    grids[i] = await UniTask.RunOnThreadPool(() => _decoder.Decode(bytes, radius), cancellationToken: cancellationToken);
                }

                var details = new HeightGrid[grids.Length - 1];
                for (int i = 1; i < grids.Length; i++)
                {
                    details[i - 1] = grids[i];
                }

                _registry.Register(BodyDefinitionMapper.IdOf(body), new BodyHeightField(grids[0], details, body.HeightGridBlendCells));
            }
        }
    }
}
