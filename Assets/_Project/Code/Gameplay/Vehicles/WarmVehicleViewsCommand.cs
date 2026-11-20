using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// Session start, after the spawn (rules §3/§7): builds a view for every vehicle standing in the universe — its part
    /// views and exhaust trail — and returns them to the factory's pools, so the first presented frame takes them from
    /// the pools instead of instantiating.
    /// </summary>
    public sealed class WarmVehicleViewsCommand : IAsyncCommand
    {
        readonly IUniverseReader _universe;
        readonly IVehicleViewFactory _factory;

        public WarmVehicleViewsCommand(IUniverseReader universe, IVehicleViewFactory factory)
        {
            _universe = universe;
            _factory = factory;
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            IReadOnlyList<IVehicleReader> vehicles = _universe.Vehicles;
            var views = new List<VehicleView>(vehicles.Count);
            for (int i = 0; i < vehicles.Count; i++)
            {
                IVehicleReader vehicle = vehicles[i];
                VehicleView view = _factory.CreateVehicle(vehicle.Name);
                for (int p = 0; p < vehicle.Parts.Count; p++)
                {
                    view.Add(_factory.AcquirePart(vehicle.Parts[p].DefinitionId, vehicle.Parts[p].InstanceId));
                }

                views.Add(view);
            }

            // Released only once all are built, so each vehicle gets its own pooled view and parts.
            for (int i = 0; i < views.Count; i++)
            {
                _factory.Release(views[i]);
            }

            return UniTask.CompletedTask;
        }
    }
}
