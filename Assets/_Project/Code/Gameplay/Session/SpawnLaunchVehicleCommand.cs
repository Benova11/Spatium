using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Simulation;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Vehicles.Data;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Session
{
    /// <summary>Session start: stands the launch vehicle on the pad, held by its clamps.</summary>
    public sealed class SpawnLaunchVehicleCommand : IAsyncCommand
    {
        readonly IVehicleFactory _factory;
        readonly IPadPlacement _pad;
        readonly ILaunchSite _site;
        readonly IUniverseReader _universe;
        readonly VehicleBlueprintAsset _blueprint;

        public SpawnLaunchVehicleCommand(IVehicleFactory factory, IPadPlacement pad, ILaunchSite site, IUniverseReader universe, VehicleBlueprintAsset blueprint)
        {
            _factory = factory;
            _pad = pad;
            _site = site;
            _universe = universe;
            _blueprint = blueprint;
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            VehicleBlueprint blueprint = VehicleDefinitionMapper.ToBlueprint(_blueprint);
            _factory.Create(blueprint, _pad.OnPad(blueprint, _site, _universe.Time));
            return UniTask.CompletedTask;
        }
    }
}
