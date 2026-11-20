namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A vehicle's derived part-tree indices (not saved): each part's parent index and decoupled section. Rebuilt by
    /// <see cref="IVehicleTopology"/> when the part set changes. Arrays are parallel to <see cref="VehicleState.Parts"/>.
    /// </summary>
    public sealed class VehicleTopologyCache
    {
        public bool Valid { get; set; }

        /// <summary>Index of each part's parent in the part list; −1 for the root.</summary>
        public int[] ParentIndex { get; set; } = System.Array.Empty<int>();

        /// <summary>Each part's section: parts joined without an unfired decoupler between them share one.</summary>
        public int[] Section { get; set; } = System.Array.Empty<int>();
    }
}
