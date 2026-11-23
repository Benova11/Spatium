using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flow;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// Session start, after the spawn (rules §3/§7): builds a view for every vehicle standing in the universe — its part
    /// views and exhaust trail — plus empty vehicle shells (with trails) for the vehicles separations and break-ups can
    /// make, up to one per part of the launch vehicle (the most it can come apart into), and returns them all to the
    /// factory's pools, so neither the first frame nor a separation or break-up in flight instantiates. Past that bound
    /// the factory grows its pool on demand (<see cref="IVehicleViewFactory.CreateVehicle"/> builds a new shell when the
    /// pool is empty).
    /// </summary>
    public sealed class WarmVehicleViewsCommand : IAsyncCommand
    {
        readonly IUniverseReader _universe;
        readonly IVehicleViewFactory _factory;
        readonly ISessionRequestSource _request;
        readonly IExhaustColumnViews _column;

        public WarmVehicleViewsCommand(IUniverseReader universe, IVehicleViewFactory factory, ISessionRequestSource request, IExhaustColumnViews column)
        {
            _universe = universe;
            _factory = factory;
            _request = request;
            _column = column;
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

            // Each separation or structural break cuts one connection and makes one new vehicle, so one launch vehicle of n parts
            // becomes at most n vehicles (a full break-up into single parts) — the exact bound, which covers staging's
            // stages + 1 as well. Beyond it (more launches in one session) the factory builds a shell on demand.
            int shells = _request.CurrentSession?.Vehicle.Parts.Count ?? PartsStanding(vehicles);
            while (views.Count < shells)
            {
                views.Add(_factory.CreateVehicle("Pooled vehicle"));
            }

            // Released only once all are built, so each vehicle gets its own pooled view and parts.
            for (int i = 0; i < views.Count; i++)
            {
                _factory.Release(views[i]);
            }

            // The session's one exhaust column view, made now rather than on the first frame of flight.
            _column.Warm();
            return UniTask.CompletedTask;
        }

        /// <summary>The parts of every vehicle standing (the spawned launch vehicle when the scene runs without a flow request).</summary>
        static int PartsStanding(IReadOnlyList<IVehicleReader> vehicles)
        {
            int parts = 0;
            for (int i = 0; i < vehicles.Count; i++)
            {
                parts += vehicles[i].Parts.Count;
            }

            return parts;
        }
    }
}
