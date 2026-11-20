using System;

namespace Spatium.Core.Bodies
{
    /// <summary>A celestial body's stable, string-backed id (e.g. "earth"); <see cref="None"/> for no body.</summary>
    public readonly struct BodyId : IEquatable<BodyId>
    {
        public BodyId(string value)
        {
            Value = value;
        }

        public string Value { get; }

        public static BodyId None => default;

        public bool IsNone => string.IsNullOrEmpty(Value);

        public bool Equals(BodyId other) => string.Equals(Value ?? string.Empty, other.Value ?? string.Empty, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is BodyId other && Equals(other);
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value ?? string.Empty);
        public static bool operator ==(BodyId a, BodyId b) => a.Equals(b);
        public static bool operator !=(BodyId a, BodyId b) => !a.Equals(b);
        public override string ToString() => IsNone ? "(none)" : Value;
    }
}
