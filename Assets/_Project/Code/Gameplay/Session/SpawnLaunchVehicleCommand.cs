using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flow;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// Session start: stands the requested vehicle (<see cref="SessionRequest.Vehicle"/> — a stock vehicle or a design
    /// launched from the hall) on the pad, held by its clamps.
    /// </summary>
    public sealed class SpawnLaunchVehicleCommand : IAsyncCommand
    {
        readonly IVehicleFactory _factory;
        readonly IPadPlacement _pad;
        readonly ILaunchSite _site;
        readonly IUniverseReader _universe;
        readonly ISessionRequestSource _request;

        public SpawnLaunchVehicleCommand(IVehicleFactory factory, IPadPlacement pad, ILaunchSite site, IUniverseReader universe, ISessionRequestSource request)
        {
            _factory = factory;
            _pad = pad;
            _site = site;
            _universe = universe;
            _request = request;
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            VehicleBlueprint blueprint = _request.CurrentSession.Vehicle;
            _factory.Create(blueprint, _pad.OnPad(blueprint, _site, _universe.Time));
            return UniTask.CompletedTask;
        }
    }
}
