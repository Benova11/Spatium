using System;

namespace Spatium.Core.Bodies
{
    /// <summary>A stable, string-backed celestial-body id ("sun", "earth", "moon"). <see cref="None"/> is the empty id.</summary>
    public readonly struct BodyId : IEquatable<BodyId>
    {
        readonly string _value;

        public BodyId(string value)
        {
            _value = value ?? string.Empty;
        }

        /// <summary>No body (the parent of the root).</summary>
        public static BodyId None => default;

        /// <summary>The id text; empty for <see cref="None"/>.</summary>
        public string Value => _value ?? string.Empty;

        /// <summary>True for <see cref="None"/>.</summary>
        public bool IsNone => string.IsNullOrEmpty(_value);

        public bool Equals(BodyId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is BodyId other && Equals(other);
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);
        public static bool operator ==(BodyId a, BodyId b) => a.Equals(b);
        public static bool operator !=(BodyId a, BodyId b) => !a.Equals(b);
        public override string ToString() => IsNone ? "<none>" : Value;
    }
}
