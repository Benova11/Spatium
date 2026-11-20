using System;

namespace Spatium.Core.Vehicles
{
    /// <summary>A named resource ("lox", "rp1", "electric_charge", …). Amounts in Core are kg (charge: J).</summary>
    public readonly struct ResourceId : IEquatable<ResourceId>
    {
        public ResourceId(string value)
        {
            Value = value;
        }

        public string Value { get; }

        public bool Equals(ResourceId other) => string.Equals(Value ?? string.Empty, other.Value ?? string.Empty, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is ResourceId other && Equals(other);
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value ?? string.Empty);
        public static bool operator ==(ResourceId a, ResourceId b) => a.Equals(b);
        public static bool operator !=(ResourceId a, ResourceId b) => !a.Equals(b);
        public override string ToString() => Value ?? string.Empty;
    }
}
