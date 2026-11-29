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
    public sealed class GameFlowService : IGameFlowService, ISessionRequestSource, IAssemblyRequestSource, ISessionRequestUpdate, ICompanyRequestSource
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

        public UniTask<bool> EnterStartScreenAsync(CancellationToken cancellationToken)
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

        public UniTask<bool> EnterEntryAsync(CancellationToken cancellationToken) =>
            _loading ? UniTask.FromResult(false) : LoadAsync(_config.EntrySceneAddress, ChangeTo<EntryFlowState>, null, cancellationToken);

        public UniTask<bool> EnterAssemblyAsync(AssemblyRequest request, CancellationToken cancellationToken)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (_loading)
            {
                return UniTask.FromResult(false);
            }

            AssemblyRequest previous = CurrentAssembly;
            CurrentAssembly = request;
            return LoadAsync(_config.AssemblySceneAddress, ChangeTo<AssemblyFlowState>, () => CurrentAssembly = previous, cancellationToken);
        }

        public UniTask<bool> EnterSandboxAsync(SessionRequest request, CancellationToken cancellationToken)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (_loading)
            {
                return UniTask.FromResult(false);
            }

            SessionRequest previous = CurrentSession;
            CurrentSession = request;
            return LoadAsync(_config.SandboxSceneAddress, ChangeTo<SandboxFlowState>, () => CurrentSession = previous, cancellationToken);
        }

        public CompanyRequest CurrentCompany { get; private set; }

        public UniTask<bool> EnterCompanyAsync(CompanyRequest request, CancellationToken cancellationToken)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (_loading)
            {
                return UniTask.FromResult(false);
            }

            CompanyRequest previous = CurrentCompany;
            CurrentCompany = request;
            return LoadAsync(_config.CompanySceneAddress, ChangeTo<CompanyFlowState>, () => CurrentCompany = previous, cancellationToken);
        }

        public void Adopt(SessionRequest launch)
        {
            if (launch != null)
            {
                CurrentSession = launch;
            }
        }

        public UniTask<bool> RestartSandboxAsync(CancellationToken cancellationToken) =>
            EnterSandboxAsync(CurrentSession ?? _requests.StockFlight(_stock.Default), cancellationToken);

        public UniTask<bool> RevertToAssemblyAsync(CancellationToken cancellationToken) =>
            EnterAssemblyAsync(CurrentSession?.ReturnToAssembly ?? _requests.LastOrNewDesign(), cancellationToken);

        void ChangeTo<TState>() where TState : IGameFlowState => _machine.ChangeTo<TState>();

        /// <summary>
        /// Loads a state's scene in single mode — the running scene is unloaded and its scope disposed — then enters the state.
        /// The request is recorded before the load (the new scene's scope reads it while it starts) and put back by
        /// <paramref name="rollBack"/> when the load fails or is cancelled, so it names the scene that runs. True once entered.
        /// </summary>
        async UniTask<bool> LoadAsync(string address, Action enter, Action rollBack, CancellationToken cancellationToken)
        {
            _loading = true;
            bool entered = false;
            try
            {
                await _assets.LoadSceneAsync(address, cancellationToken);
                enter();
                entered = true;
                return true;
            }
            finally
            {
                if (!entered)
                {
                    rollBack?.Invoke();
                }

                _loading = false;
            }
        }
    }
}
