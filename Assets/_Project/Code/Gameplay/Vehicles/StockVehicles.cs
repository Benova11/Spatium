using System;
using System.Collections.Generic;
using Spatium.Gameplay.Vehicles.Data;

namespace Spatium.Gameplay.Vehicles
{
    /// <inheritdoc cref="IStockVehicles"/>
    /// <remarks>Maps the library's blueprint assets through <see cref="VehicleDefinitionMapper"/> on first use.</remarks>
    public sealed class StockVehicles : IStockVehicles
    {
        readonly StockVehicleLibraryAsset _library;
        List<StockVehicle> _vehicles;

        public StockVehicles(StockVehicleLibraryAsset library)
        {
            _library = library ?? throw new ArgumentNullException(nameof(library));
        }

        public IReadOnlyList<StockVehicle> All => Vehicles();

        public StockVehicle Default
        {
            get
            {
                List<StockVehicle> vehicles = Vehicles();
                if (vehicles.Count == 0)
                {
                    throw new InvalidOperationException("The stock vehicle library is empty. Run Spatium/Setup/Set up project.");
                }

                return vehicles[0];
            }
        }

        public bool TryGet(string id, out StockVehicle vehicle)
        {
            List<StockVehicle> vehicles = Vehicles();
            for (int i = 0; i < vehicles.Count; i++)
            {
                if (string.Equals(vehicles[i].Id, id, StringComparison.Ordinal))
                {
                    vehicle = vehicles[i];
                    return true;
                }
            }

            vehicle = null;
            return false;
        }

        List<StockVehicle> Vehicles()
        {
            if (_vehicles == null)
            {
                _vehicles = new List<StockVehicle>(_library.Vehicles.Count);
                for (int i = 0; i < _library.Vehicles.Count; i++)
                {
                    StockVehicleLibraryAsset.Entry entry = _library.Vehicles[i];
                    _vehicles.Add(new StockVehicle(entry.id, entry.displayName, VehicleDefinitionMapper.ToBlueprint(entry.blueprint),
                        VehicleDefinitionMapper.ToAscentProgram(entry.blueprint.AscentProgram)));
                }
            }

            return _vehicles;
        }
    }
}
