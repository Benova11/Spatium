using System;

namespace Spatium.Core.OrbitalAssets
{
    /// <summary>
    /// The stable id of an orbital asset: a positive integer issued once by <see cref="IOrbitalAssetRegistry.Reserve"/> and never reused,
    /// so a loaded save continues the same sequence. <see cref="None"/> is 0.
    /// </summary>
    public readonly struct OrbitalAssetId : IEquatable<OrbitalAssetId>, IComparable<OrbitalAssetId>
    {
        public readonly int Value;

        public OrbitalAssetId(int value)
        {
            Value = value;
        }

        public static OrbitalAssetId None => default;

        public bool IsNone => Value == 0;

        /// <summary>The id <paramref name="steps"/> after this one (a block reserved in one go is consecutive).</summary>
        public OrbitalAssetId Offset(int steps) => new OrbitalAssetId(Value + steps);

        public int CompareTo(OrbitalAssetId other) => Value.CompareTo(other.Value);
        public bool Equals(OrbitalAssetId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is OrbitalAssetId other && Equals(other);
        public override int GetHashCode() => Value;
        public static bool operator ==(OrbitalAssetId a, OrbitalAssetId b) => a.Value == b.Value;
        public static bool operator !=(OrbitalAssetId a, OrbitalAssetId b) => a.Value != b.Value;
        public override string ToString() => IsNone ? "<none>" : "asset-" + Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
