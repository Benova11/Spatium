using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// The live simulation (rules §9): plain, serializable data. Vehicles are a list iterated in index order; ids are
    /// allocated from <see cref="NextVehicleId"/> so a loaded save continues the same sequence.
    /// </summary>
    public sealed class UniverseState
    {
        /// <summary>Simulation time, s since J2000 (TT).</summary>
        public double Time { get; set; }

        /// <summary>Fixed steps (and rails jumps) taken so far.</summary>
        public long StepCount { get; set; }

        /// <summary>The save's root seed for <c>RandomStreams</c>.</summary>
        public int Seed { get; set; }

        /// <summary>Every vehicle in the universe, in creation order.</summary>
        public List<VehicleState> Vehicles { get; set; } = new List<VehicleState>();

        /// <summary>The vehicle the player controls; <see cref="VehicleId.None"/> for none.</summary>
        public VehicleId ActiveVehicleId { get; set; }

        /// <summary>The value the next vehicle id takes.</summary>
        public int NextVehicleId { get; set; } = 1;

        /// <summary>Hands out the next vehicle id.</summary>
        public VehicleId AllocateVehicleId()
        {
            var id = new VehicleId(NextVehicleId);
            NextVehicleId++;
            return id;
        }

        /// <summary>Finds a vehicle by id (linear, in index order).</summary>
        public bool TryGetVehicle(VehicleId id, out VehicleState vehicle)
        {
            for (int i = 0; i < Vehicles.Count; i++)
            {
                if (Vehicles[i].Id == id)
                {
                    vehicle = Vehicles[i];
                    return true;
                }
            }

            vehicle = null;
            return false;
        }
    }
}
