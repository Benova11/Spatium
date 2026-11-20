using System;

namespace Spatium.Core.Vehicles
{
    /// <summary>A vehicle's stable id, allocated by <c>UniverseState.AllocateVehicleId</c>; 0 is <see cref="None"/>.</summary>
    public readonly struct VehicleId : IEquatable<VehicleId>
    {
        public VehicleId(int value)
        {
            Value = value;
        }

        public int Value { get; }

        public static VehicleId None => default;

        public bool IsNone => Value == 0;

        public bool Equals(VehicleId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is VehicleId other && Equals(other);
        public override int GetHashCode() => Value;
        public static bool operator ==(VehicleId a, VehicleId b) => a.Value == b.Value;
        public static bool operator !=(VehicleId a, VehicleId b) => a.Value != b.Value;
        public override string ToString() => IsNone ? "vehicle(none)" : $"vehicle({Value})";
    }
}
