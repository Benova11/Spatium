using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>Holds the latest input per vehicle (keyed lookups only, never iterated).</summary>
    public sealed class ControlInputBuffer : IControlInputBuffer
    {
        readonly Dictionary<VehicleId, ControlInput> _inputs = new Dictionary<VehicleId, ControlInput>();

        public void Write(VehicleId vehicle, in ControlInput input)
        {
            _inputs[vehicle] = input;
        }

        public bool TryRead(VehicleId vehicle, out ControlInput input) => _inputs.TryGetValue(vehicle, out input);
    }
}
