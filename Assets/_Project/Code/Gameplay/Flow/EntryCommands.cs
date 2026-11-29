using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Vehicles;
using Spatium.Services.Diagnostics;
using Spatium.Services.Runtime;

namespace Spatium.Gameplay.Flow
{
    /// <inheritdoc cref="IEntryCommands"/>
    /// <remarks>
    /// The moves go through <see cref="IGameFlowService"/> with <see cref="CancellationToken.None"/>: loading the next scene
    /// destroys the entry scope, and the load must still complete.
    /// </remarks>
    public sealed class EntryCommands : IEntryCommands
    {
        readonly IGameFlowService _flow;
        readonly IFlowRequests _requests;
        readonly IStockVehicles _stock;
        readonly IApplicationLifetime _application;
        readonly ILogService _log;
        readonly GameFlowConfig _config;

        public EntryCommands(IGameFlowService flow, IFlowRequests requests, IStockVehicles stock, IApplicationLifetime application, ILogService log,
            GameFlowConfig config)
        {
            _config = config;
            _flow = flow;
            _requests = requests;
            _stock = stock;
            _application = application;
            _log = log;
        }

        public IReadOnlyList<StockVehicle> StockVehicles => _stock.All;

        public bool TryGetMissionVehicle(out StockVehicle vehicle) => _stock.TryGet(_config.MissionVehicleId, out vehicle);

        public void FlyMission()
        {
            if (!TryGetMissionVehicle(out StockVehicle vehicle))
            {
                _log.Warning(nameof(EntryCommands), $"No mission vehicle '{_config.MissionVehicleId}'.");
                return;
            }

            Move(_flow.EnterSandboxAsync(_requests.MissionFlight(vehicle, new Spatium.Core.Bodies.BodyId(_config.MissionTargetBody)), CancellationToken.None)).Forget();
        }

        public async UniTask<bool> ResumeAsync(string slotId)
        {
            if (string.IsNullOrEmpty(slotId))
            {
                return false;
            }

            try
            {
                // The default stock vehicle stands on the pad until the save replaces the flight, before the first frame.
                return await _flow.EnterSandboxAsync(_requests.StockFlight(_stock.Default).Resuming(slotId), CancellationToken.None);
            }
            catch (Exception exception)
            {
                _log.Exception(nameof(EntryCommands), exception);
                return false;
            }
        }

        public void Assemble() => Move(_flow.EnterAssemblyAsync(_requests.LastOrNewDesign(), CancellationToken.None)).Forget();

        public void FlyStock(string stockVehicleId)
        {
            if (!_stock.TryGet(stockVehicleId, out StockVehicle vehicle))
            {
                _log.Warning(nameof(EntryCommands), $"No stock vehicle '{stockVehicleId}'.");
                return;
            }

            Move(_flow.EnterSandboxAsync(_requests.StockFlight(vehicle), CancellationToken.None)).Forget();
        }

        public void NewCompany() => Move(_flow.EnterCompanyAsync(_requests.NewCompany(), CancellationToken.None)).Forget();

        public void ContinueCompany(string slotId)
        {
            if (!string.IsNullOrEmpty(slotId))
            {
                Move(_flow.EnterCompanyAsync(CompanyRequest.Resume(slotId), CancellationToken.None)).Forget();
            }
        }

        public void Quit() => _application.Quit();

        async UniTaskVoid Move(UniTask move)
        {
            try
            {
                await move;
            }
            catch (Exception exception)
            {
                _log.Exception(nameof(EntryCommands), exception);
            }
        }
    }
}
