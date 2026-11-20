using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Vehicles.Data;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// Session start, after the spawn (rules §3/§7): builds a view for every vehicle standing in the universe — its part
    /// views and exhaust trail — plus empty vehicle shells (with trails) for the vehicles staging will make, one per stage of
    /// the launch vehicle and one spare, and returns them all to the factory's pools, so neither the first frame nor a
    /// separation in flight instantiates.
    /// </summary>
    public sealed class WarmVehicleViewsCommand : IAsyncCommand
    {
        readonly IUniverseReader _universe;
        readonly IVehicleViewFactory _factory;
        readonly VehicleBlueprintAsset _launchVehicle;

        public WarmVehicleViewsCommand(IUniverseReader universe, IVehicleViewFactory factory, VehicleBlueprintAsset launchVehicle)
        {
            _universe = universe;
            _factory = factory;
            _launchVehicle = launchVehicle;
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

            // Each separation makes a new vehicle (the dropped section); with the vehicles standing now, that is at most one
            // per stage and a spare.
            int shells = _launchVehicle.Stages.Count + 1;
            while (views.Count < shells)
            {
                views.Add(_factory.CreateVehicle("Pooled vehicle"));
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
