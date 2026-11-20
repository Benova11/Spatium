using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>The latest <see cref="ControlInput"/> per vehicle: the engine side writes, the Control phase reads.</summary>
    public interface IControlInputBuffer
    {
        /// <summary>Replaces the vehicle's latest input.</summary>
        void Write(VehicleId vehicle, in ControlInput input);

        /// <summary>The vehicle's latest input, if any was written.</summary>
        bool TryRead(VehicleId vehicle, out ControlInput input);
    }
}
