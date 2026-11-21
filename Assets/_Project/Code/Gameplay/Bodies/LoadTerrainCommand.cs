using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Bodies;
using Spatium.Core.Terrain;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Bodies
{
    /// <summary>
    /// Session start, before anything stands on the ground (rules §3): loads the terrain of the body the session starts on — the
    /// launch site's — through <see cref="ITerrainLoader"/> and waits for it. Every other body loads when the session first
    /// needs it (<see cref="TerrainStreamingPresenter"/>), so an Earth-only session never reads the Moon's 33 MB grid. A body
    /// whose data is missing keeps its analytic sphere (logged); the start carries on. Nothing has been stepped yet, so the field
    /// is applied at once (<see cref="IHeightFieldRegistry.CommitStaged"/>); later arrivals wait for <see cref="HeightFieldCommitPhase"/>.
    /// </summary>
    public sealed class LoadTerrainCommand : IAsyncCommand
    {
        readonly ITerrainLoader _terrain;
        readonly ILaunchSite _site;
        readonly IHeightFieldRegistry _registry;

        public LoadTerrainCommand(ITerrainLoader terrain, ILaunchSite site, IHeightFieldRegistry registry)
        {
            _terrain = terrain;
            _site = site;
            _registry = registry;
        }

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            await _terrain.LoadAsync(_site.Body, cancellationToken);
            _registry.CommitStaged(_site.Body);
        }
    }
}
