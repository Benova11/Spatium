using System;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Watch;
using Spatium.Gameplay.Flow;
using Spatium.Services.Assets;
using Spatium.Services.Diagnostics;
using VContainer.Unity;

namespace Spatium.App
{
    /// <summary>
    /// The scope the Watch scene's own is parented to: the company scene's, handed over by that scope itself (a plain instance in its
    /// registrations, so a container built from them without the scope's own build — the resolve guard's — has it too).
    /// </summary>
    public sealed class WatchSceneParent
    {
        public WatchSceneParent(LifetimeScope scope)
        {
            Scope = scope != null ? scope : throw new ArgumentNullException(nameof(scope));
        }

        public LifetimeScope Scope { get; }
    }

    /// <summary>
    /// The Watch state's stage (S8 T6): loads the launch scene beside the company scene with its scope
    /// (<see cref="WatchLifetimeScope"/>) as a child of the company's — so the flight's scene reads the watch desk, the proofs' stream and
    /// the company's commands — turns the company scene's own picture off while it is up, and takes the scene away again. Opening and
    /// closing are queued one behind the other: a close asked for while the scene still loads waits for the load.
    /// </summary>
    public sealed class WatchSceneStage : IWatchStage, IDisposable
    {
        readonly IAdditiveScenes _scenes;
        readonly GameFlowConfig _config;
        readonly LifetimeScope _company;
        readonly CompanyBackdropView _backdrop;
        readonly ILogService _log;
        UniTask _last = UniTask.CompletedTask;
        bool _disposed;

        public WatchSceneStage(IAdditiveScenes scenes, GameFlowConfig config, WatchSceneParent company, CompanyBackdropView backdrop, ILogService log)
        {
            _scenes = scenes ?? throw new ArgumentNullException(nameof(scenes));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _company = (company ?? throw new ArgumentNullException(nameof(company))).Scope;
            _backdrop = backdrop != null ? backdrop : throw new ArgumentNullException(nameof(backdrop));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public void Open() => _last = Run(_last, true).Preserve();

        public void Close() => _last = Run(_last, false).Preserve();

        /// <summary>The company scene is going (a single-mode load takes the launch scene with it): nothing more is loaded.</summary>
        public void Dispose() => _disposed = true;

        async UniTask Run(UniTask before, bool open)
        {
            try
            {
                await before;
                if (_disposed)
                {
                    return;
                }

                if (open)
                {
                    _backdrop.SetShown(false);
                    // The scene's scope finds its parent here while it wakes (VContainer: the enqueued parent of the next scope built).
                    using (LifetimeScope.EnqueueParent(_company))
                    {
                        await _scenes.LoadAsync(_config.WatchSceneAddress);
                    }
                }
                else
                {
                    await _scenes.UnloadAsync(_config.WatchSceneAddress);
                    if (!_disposed)
                    {
                        _backdrop.SetShown(true);
                    }
                }
            }
            catch (Exception exception)
            {
                _log.Exception(nameof(WatchSceneStage), exception);
            }
        }
    }
}
