using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Vehicles;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// Session start: stands the requested vehicle (<see cref="SessionRequest.Vehicle"/> — a stock vehicle or a design
    /// launched from the hall) on the pad, held by its clamps. Without a request (the sandbox scene opened on its own) it
    /// stands the default stock vehicle, as the flow's stock flight would.
    /// </summary>
    public sealed class SpawnLaunchVehicleCommand : IAsyncCommand
    {
        readonly IVehicleFactory _factory;
        readonly IPadPlacement _pad;
        readonly ILaunchSite _site;
        readonly IUniverseReader _universe;
        readonly ISessionRequestSource _request;
        readonly IStockVehicles _stock;

        public SpawnLaunchVehicleCommand(IVehicleFactory factory, IPadPlacement pad, ILaunchSite site, IUniverseReader universe, ISessionRequestSource request,
            IStockVehicles stock)
        {
            _factory = factory;
            _pad = pad;
            _site = site;
            _universe = universe;
            _request = request;
            _stock = stock;
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            VehicleBlueprint blueprint = _request.CurrentSession?.Vehicle ?? _stock.Default.Blueprint;
            _factory.Create(blueprint, _pad.OnPad(blueprint, _site, _universe.Time));
            return UniTask.CompletedTask;
        }
    }
}
