using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Bodies;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Bodies
{
    /// <summary>
    /// Session start, before anything stands on the ground (rules §3): loads the terrain of the body the session starts on — the
    /// launch site's — through <see cref="ITerrainLoader"/> and waits for it. Every other body loads when the session first
    /// needs it (<see cref="TerrainStreamingPresenter"/>), so an Earth-only session never reads the Moon's 33 MB grid. A body
    /// whose data is missing keeps its analytic sphere (logged); the start carries on.
    /// </summary>
    public sealed class LoadTerrainCommand : IAsyncCommand
    {
        readonly ITerrainLoader _terrain;
        readonly ILaunchSite _site;

        public LoadTerrainCommand(ITerrainLoader terrain, ILaunchSite site)
        {
            _terrain = terrain;
            _site = site;
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default) => _terrain.LoadAsync(_site.Body, cancellationToken);
    }
}
