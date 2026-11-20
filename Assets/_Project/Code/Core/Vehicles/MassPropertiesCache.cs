namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A vehicle's cached mass properties (derived, not saved). Invalidated whenever mass or the part set changes;
    /// refilled by <see cref="IMassProperties"/>.
    /// </summary>
    public sealed class MassPropertiesCache
    {
        public bool Valid { get; set; }

        /// <summary>True once <see cref="Value"/> has been computed (it stays readable, stale, after invalidation).</summary>
        public bool HasValue { get; set; }

        public MassProperties Value { get; set; }
    }
}
