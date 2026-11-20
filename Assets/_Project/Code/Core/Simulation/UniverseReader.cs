using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// The read-only view over the session's <see cref="UniverseState"/>. Vehicles are served as <see cref="VehicleReader"/>s
    /// (mass-derived figures through <see cref="IMassProperties"/>), one per vehicle state, kept in step with the universe's
    /// list on each read; a reader is allocated only when a vehicle appears.
    /// </summary>
    public sealed class UniverseReader : IUniverseReader
    {
        readonly UniverseState _universe;
        readonly IMassProperties _mass;
        readonly List<IVehicleReader> _readers = new List<IVehicleReader>();

        public UniverseReader(UniverseState universe, IMassProperties mass)
        {
            _universe = universe;
            _mass = mass;
        }

        public double Time => _universe.Time;

        public IReadOnlyList<IVehicleReader> Vehicles
        {
            get
            {
                Sync();
                return _readers;
            }
        }

        public VehicleId ActiveVehicleId => _universe.ActiveVehicleId;

        public bool TryGetActiveVehicle(out IVehicleReader vehicle) => TryGetVehicle(_universe.ActiveVehicleId, out vehicle);

        public bool TryGetVehicle(VehicleId id, out IVehicleReader vehicle)
        {
            Sync();
            for (int i = 0; i < _readers.Count; i++)
            {
                if (_readers[i].Id == id)
                {
                    vehicle = _readers[i];
                    return true;
                }
            }

            vehicle = null;
            return false;
        }

        /// <summary>Matches the reader list to the universe's vehicle list, by reference and in order.</summary>
        void Sync()
        {
            List<VehicleState> vehicles = _universe.Vehicles;
            for (int i = 0; i < vehicles.Count; i++)
            {
                if (i < _readers.Count && ((VehicleReader)_readers[i]).Vehicle == vehicles[i])
                {
                    continue;
                }

                VehicleReader reader = FindFrom(i, vehicles[i]) ?? new VehicleReader(vehicles[i], _mass);
                if (i < _readers.Count)
                {
                    _readers[i] = reader;
                }
                else
                {
                    _readers.Add(reader);
                }
            }

            if (_readers.Count > vehicles.Count)
            {
                _readers.RemoveRange(vehicles.Count, _readers.Count - vehicles.Count);
            }
        }

        /// <summary>An existing reader for <paramref name="vehicle"/> further down the list (a vehicle was removed before it).</summary>
        VehicleReader FindFrom(int start, VehicleState vehicle)
        {
            for (int i = start; i < _readers.Count; i++)
            {
                var reader = (VehicleReader)_readers[i];
                if (reader.Vehicle == vehicle)
                {
                    return reader;
                }
            }

            return null;
        }
    }
}
