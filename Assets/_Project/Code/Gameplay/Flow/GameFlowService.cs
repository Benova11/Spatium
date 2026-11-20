using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Vehicles;
using Spatium.Services.Assets;
using Spatium.Services.Runtime;

namespace Spatium.Gameplay.Flow
{
    /// <inheritdoc cref="IGameFlowService"/>
    /// <remarks>
    /// Holds the current session and assembly requests (plain data) that the next scene's scope reads through
    /// <see cref="ISessionRequestSource"/> / <see cref="IAssemblyRequestSource"/>. The start screen's switch lives here only.
    /// </remarks>
    public sealed class GameFlowService : IGameFlowService, ISessionRequestSource, IAssemblyRequestSource
    {
        readonly IGameFlowStateMachine _machine;
        readonly IAssetService _assets;
        readonly GameFlowConfig _config;
        readonly IStartupOptions _options;
        readonly IStockVehicles _stock;
        readonly IFlowRequests _requests;
        bool _loading;

        public GameFlowService(IGameFlowStateMachine machine, IAssetService assets, GameFlowConfig config, IStartupOptions options,
            IStockVehicles stock, IFlowRequests requests)
        {
            _machine = machine ?? throw new ArgumentNullException(nameof(machine));
            _assets = assets ?? throw new ArgumentNullException(nameof(assets));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _stock = stock ?? throw new ArgumentNullException(nameof(stock));
            _requests = requests ?? throw new ArgumentNullException(nameof(requests));
        }

        public SessionRequest CurrentSession { get; private set; }

        public AssemblyRequest CurrentAssembly { get; private set; }

        public UniTask EnterStartScreenAsync(CancellationToken cancellationToken)
        {
            switch (_options.StartAt)
            {
                case StartScreen.Assembly:
                    return EnterAssemblyAsync(_requests.LastOrNewDesign(), cancellationToken);
                case StartScreen.Sandbox:
                    return EnterSandboxAsync(_requests.StockFlight(_stock.Default), cancellationToken);
                default:
                    return EnterEntryAsync(cancellationToken);
            }
        }

        public UniTask EnterEntryAsync(CancellationToken cancellationToken) =>
            LoadAsync(_config.EntrySceneAddress, ChangeTo<EntryFlowState>, cancellationToken);

        public UniTask EnterAssemblyAsync(AssemblyRequest request, CancellationToken cancellationToken)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (_loading)
            {
                return UniTask.CompletedTask;
            }

            CurrentAssembly = request;
            return LoadAsync(_config.AssemblySceneAddress, ChangeTo<AssemblyFlowState>, cancellationToken);
        }

        public UniTask EnterSandboxAsync(SessionRequest request, CancellationToken cancellationToken)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (_loading)
            {
                return UniTask.CompletedTask;
            }

            CurrentSession = request;
            return LoadAsync(_config.SandboxSceneAddress, ChangeTo<SandboxFlowState>, cancellationToken);
        }

        public UniTask RestartSandboxAsync(CancellationToken cancellationToken) =>
            EnterSandboxAsync(CurrentSession ?? _requests.StockFlight(_stock.Default), cancellationToken);

        public UniTask RevertToAssemblyAsync(CancellationToken cancellationToken) =>
            EnterAssemblyAsync(CurrentSession?.ReturnToAssembly ?? _requests.LastOrNewDesign(), cancellationToken);

        void ChangeTo<TState>() where TState : IGameFlowState => _machine.ChangeTo<TState>();

        /// <summary>
        /// Loads a state's scene in single mode — the running scene is unloaded and its scope disposed — then enters the state.
        /// One load at a time; a request during a load is ignored.
        /// </summary>
        async UniTask LoadAsync(string address, Action enter, CancellationToken cancellationToken)
        {
            if (_loading)
            {
                return;
            }

            _loading = true;
            try
            {
                await _assets.LoadSceneAsync(address, cancellationToken);
                enter();
            }
            finally
            {
                _loading = false;
            }
        }
    }
}
