namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A vehicle's cached mass properties (derived, not saved). Invalidated whenever mass or the part set changes;
    /// refilled by <see cref="IMassProperties"/>.
    /// </summary>
    public sealed class MassPropertiesCache
    {
        public bool Valid { get; set; }
        public MassProperties Value { get; set; }
    }
}
