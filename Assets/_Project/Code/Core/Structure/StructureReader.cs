using System;
using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Structure
{
    /// <summary>
    /// Serves the structure phase's per-vehicle results (<see cref="VehicleState.Structure"/>,
    /// <see cref="VehicleState.MaxStructuralLoad"/>) read-only. Nothing is recomputed here; allocation-free.
    /// </summary>
    public sealed class StructureReader : IStructureReader
    {
        readonly UniverseState _universe;

        public StructureReader(UniverseState universe)
        {
            _universe = universe;
        }

        public bool TryGet(VehicleId vehicle, out StructureReadout readout)
        {
            if (!_universe.TryGetVehicle(vehicle, out VehicleState state))
            {
                readout = default;
                return false;
            }

            StructuralLoads loads = state.Structure;
            bool loaded = loads.IsLoaded && loads.Count > 0;
            readout = new StructureReadout(loaded, loaded ? loads.Worst : default, loaded ? loads.Count : 0, state.MaxStructuralLoad);
            return true;
        }

        public IReadOnlyList<ConnectionLoad> Connections(VehicleId vehicle)
        {
            return _universe.TryGetVehicle(vehicle, out VehicleState state) && state.Structure.IsLoaded
                ? state.Structure
                : (IReadOnlyList<ConnectionLoad>)Array.Empty<ConnectionLoad>();
        }
    }
}
