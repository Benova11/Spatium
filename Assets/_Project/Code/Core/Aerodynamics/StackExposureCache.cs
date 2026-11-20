namespace Spatium.Core.Aerodynamics
{
    /// <summary>
    /// A vehicle's cached <see cref="IStackShadowing"/> result (derived, not saved): one <see cref="PartExposure"/> per part,
    /// parallel to <c>VehicleState.Parts</c>. Shadowing is pure geometry of the part placements, so it is computed once
    /// per part set and invalidated with it (<c>VehicleState.InvalidatePartSet</c>, next to the topology).
    /// </summary>
    public sealed class StackExposureCache
    {
        /// <summary>False until computed, and again whenever the part set changes.</summary>
        public bool Valid { get; set; }

        /// <summary>Per part, what the air reaches; at least the part count long while <see cref="Valid"/>.</summary>
        public PartExposure[] Parts { get; set; } = System.Array.Empty<PartExposure>();
    }
}
