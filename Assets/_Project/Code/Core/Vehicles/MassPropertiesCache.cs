namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A vehicle's recorded mass properties (state: hashed, checkpointed and saved like the rest of the vehicle): the ones its state point
    /// was last built on (<see cref="IMassProperties.AsBuilt"/>) and whether they are still current. Marked stale whenever mass or the
    /// part set changes; written only by the step, through <see cref="IMassPropertiesRecorder.Record"/> — a read never refills it
    /// (S6 fix-batch gate-4 S1).
    /// </summary>
    public sealed class MassPropertiesCache
    {
        public bool Valid { get; set; }

        /// <summary>True once <see cref="Value"/> has been computed (it stays readable, stale, after invalidation).</summary>
        public bool HasValue { get; set; }

        public MassProperties Value { get; set; }

        /// <summary>Takes <paramref name="other"/>'s three fields, bit for bit (a forecast puts the cache back as it found it).</summary>
        public void CopyFrom(MassPropertiesCache other)
        {
            Valid = other.Valid;
            HasValue = other.HasValue;
            Value = other.Value;
        }
    }
}
